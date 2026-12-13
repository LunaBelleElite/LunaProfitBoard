using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>Refresh with a sales minimum: selling prices first, then materials only for the items that sell enough. Fakes only; no network.</summary>
public class RefreshSalesFirstTests
{
    private const string Cul = "Culinarian";
    private const string World = "TestWorld";
    private const uint HomeId = 77;
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 6);

    private sealed class FakeGame(IReadOnlyList<GameRecipe> recipes, IReadOnlyList<GameItem> items) : IGameData
    {
        public IReadOnlyList<GameRecipe> GetRecipes() => recipes;
        public GameItem? GetItem(uint itemId) => items.FirstOrDefault(i => i.Id == itemId);
        public uint? FindItemId(string name) => items.FirstOrDefault(i => i.Name == name)?.Id;
    }

    /// <summary>Answers from a table by scope (an id missing from the table fails) and records every call's scope and ids, in order.</summary>
    private sealed class FakeAggregated(Dictionary<string, ItemMarket[]> byScope) : IAggregatedClient
    {
        public readonly List<(string Scope, uint[] Ids)> Calls = [];
        public string[] Seen => Calls.Select(c => c.Scope + ":" + string.Join(",", c.Ids)).ToArray();
        public Action? OnCall;

        public Task<AggregatedResponse> GetAsync(IReadOnlyList<uint> itemIds, string scope, uint homeWorldId, IProgress<FetchProgress>? progress, CancellationToken ct)
        {
            Calls.Add((scope, itemIds.ToArray()));
            OnCall?.Invoke();
            progress?.Report(new FetchProgress(1, 1));
            var have = byScope.GetValueOrDefault(scope, []).Where(m => itemIds.Contains(m.ItemId)).ToList();
            return Task.FromResult(new AggregatedResponse(have, itemIds.Except(have.Select(m => m.ItemId)).ToList()));
        }
    }

    private sealed class FakeListings : IListingsClient
    {
        public readonly List<(string Scope, uint[] Ids)> Calls = [];
        public string[] Seen => Calls.Select(c => c.Scope + ":" + string.Join(",", c.Ids)).ToArray();
        public long Price = 10;
        public Dictionary<string, long> PriceByScope = [];

        public Task<ListingsResponse> GetAsync(IReadOnlyList<uint> itemIds, string scope, IProgress<FetchProgress>? progress, CancellationToken ct)
        {
            Calls.Add((scope, itemIds.ToArray()));
            progress?.Report(new FetchProgress(1, 1));
            return Task.FromResult(new ListingsResponse(itemIds.Select(id => new MaterialListings(id, [new MaterialListing(PriceByScope.GetValueOrDefault(scope, Price), 99)])).ToList(), []));
        }

        public Task<IReadOnlyList<UniversalisDataCenter>> GetDataCentersAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<UniversalisDataCenter>>([new("Aether", "North-America", [1u, 2u]), new("Primal", "North-America", [77u, 78u])]);
    }

    private sealed class Store : IHistoryStore
    {
        public string? Text;
        public int Writes;
        public string? Read() => Text;
        public void Write(string json) { Writes++; Text = json; }
    }

    private sealed class Recorder : IProgress<FetchProgress>
    {
        public readonly List<FetchProgress> Reports = [];
        public void Report(FetchProgress value) => Reports.Add(value);
    }

    private static GameItem Item(uint id, uint cat = 20, bool hq = false) => new(id, "Item" + id, cat, "Cat" + cat, 0, "Ui0", hq, false);

    private static GameRecipe Recipe(uint id, uint result, params (uint item, int amount)[] ing) =>
        new(id, result, Cul, 10, 0, 0, "", false, 1, ing.Select(i => new GameIngredient(i.item, i.amount)).ToList());

    private static QualityMarket Q(double? spd, long? minW = 100, long? minDc = 10) =>
        new(new ScopedLong(minW, minDc), new ScopedDouble(90, null), new ScopedDouble(spd, null));

    private static ItemMarket M(uint id, QualityMarket? nq = null, QualityMarket? hq = null) =>
        new(id, nq ?? QualityMarket.Empty, hq ?? QualityMarket.Empty, Now - TimeSpan.FromHours(1));

    private static RefreshRequest Req(double? min = 1.0) =>
        new(new CandidateFilter(new Dictionary<string, int> { [Cul] = 50 }, new HashSet<uint> { 10 }), World, HomeId, Now, MinSalesPerDay: min);

    // Roots 100 (from 2x 200, 1x 300) and 101 (from 1x 201, 1x 300). Roots are category 10, materials 20.
    private static FakeGame Basic(bool hq101 = false) => new(
        [Recipe(1, 100, (200, 2), (300, 1)), Recipe(2, 101, (201, 1), (300, 1))],
        [Item(100, 10), Item(101, 10, hq101), Item(200), Item(201), Item(300)]);

    // 100 sells 5 a day (passes a minimum of 1), 101 sells 0.5 (does not).
    private static ItemMarket[] Materials => [M(200, Q(null)), M(201, Q(null)), M(300, Q(null))];

    private static FakeAggregated Aggregated(params ItemMarket[] roots) =>
        new(new Dictionary<string, ItemMarket[]>
        {
            [World] = (roots.Length == 0 ? [M(100, Q(5)), M(101, Q(0.5))] : roots).Concat(Materials).ToArray(),
            ["Chaos"] = Materials,
            ["Materia"] = Materials,
        });

    private static RefreshService Svc(FakeGame g, FakeAggregated a, Store? s = null, FakeListings? l = null, MarketCache? cache = null) =>
        new(g, a, s ?? new Store(), cache, l);

    [Fact]
    public async Task Run_with_a_minimum_first_asks_for_the_root_item_ids_only()
    {
        var agg = Aggregated();
        await Svc(Basic(), agg).RunAsync(Req(), null, default);
        Assert.Equal($"{World}:100,101", agg.Seen[0]);
    }

    [Fact]
    public async Task Run_with_a_minimum_fetches_materials_only_for_items_that_sell_enough()
    {
        var agg = Aggregated();
        var result = await Svc(Basic(), agg).RunAsync(Req(), null, default);
        Assert.Equal(2, agg.Calls.Count);
        Assert.Equal($"{World}:200,300", agg.Seen[1]);
        Assert.All(result.Rows, r => Assert.Equal(100u, r.ItemId));
        Assert.NotEmpty(result.Rows);
    }

    [Fact]
    public async Task Run_with_a_minimum_keeps_an_item_whose_hq_sales_pass_when_it_can_be_hq()
    {
        var agg = Aggregated(M(100, Q(5)), M(101, Q(0.5), Q(3)));
        var result = await Svc(Basic(hq101: true), agg).RunAsync(Req(), null, default);
        Assert.Equal($"{World}:200,201,300", agg.Seen[1]);
        Assert.Contains(result.Rows, r => r.ItemId == 101);
        Assert.Equal(0, result.SalesDroppedItems);
    }

    [Fact]
    public async Task Run_with_a_minimum_ignores_hq_sales_when_the_item_cannot_be_hq()
    {
        var agg = Aggregated(M(100, Q(5)), M(101, Q(0.5), Q(3)));
        var result = await Svc(Basic(hq101: false), agg).RunAsync(Req(), null, default);
        Assert.Equal($"{World}:200,300", agg.Seen[1]);
        Assert.DoesNotContain(result.Rows, r => r.ItemId == 101);
        Assert.Equal(1, result.SalesDroppedItems);
    }

    [Fact]
    public async Task Run_with_a_minimum_of_zero_still_drops_an_item_with_no_sales_figure()
    {
        var agg = Aggregated(M(100, Q(0)), M(101, Q(null)));
        var result = await Svc(Basic(), agg).RunAsync(Req(min: 0), null, default);
        Assert.Equal($"{World}:200,300", agg.Seen[1]);
        Assert.DoesNotContain(result.Rows, r => r.ItemId == 101);
        Assert.Equal(1, result.SalesDroppedItems);
    }

    [Theory]
    [InlineData(1.95, 2.0, true)]
    [InlineData(1.94, 2.0, false)]
    [InlineData(2.0, 2.0, true)]
    [InlineData(2.06, 2.05, true)]
    [InlineData(2.04, 2.05, false)]
    [InlineData(0.0, 0.0, true)]
    [InlineData(null, 0.0, false)]
    [InlineData(null, -1.0, false)]
    [InlineData(0.0, double.NaN, true)]
    [InlineData(0.0, double.PositiveInfinity, true)]
    [InlineData(5.0, 1e300, false)]
    [InlineData(0.0, -1e300, true)]
    public void SalesPass_compares_as_the_cell_shows_and_a_blank_figure_fails(double? sales, double minimum, bool expected) =>
        Assert.Equal(expected, MinimumFilter.SalesPass(sales, minimum));

    [Fact]
    public async Task Run_when_nothing_sells_enough_asks_for_no_materials_and_progress_ends_at_its_total()
    {
        var agg = Aggregated(M(100, Q(0.1)), M(101, Q(0.2)));
        var progress = new Recorder();
        var result = await Svc(Basic(), agg).RunAsync(Req(), progress, default);
        Assert.Single(agg.Seen);
        Assert.Empty(result.Rows);
        var last = progress.Reports[^1];
        Assert.Equal(new FetchProgress(1, 1), last);
    }

    // Roots 100, 101 and 102; 102 is made from 1x 101 and 1x 200, so 101 is also a material of 102.
    private static FakeGame WithSharedRoot() => new(
        [Recipe(1, 100, (200, 2), (300, 1)), Recipe(2, 101, (201, 1), (300, 1)), Recipe(3, 102, (101, 1), (200, 1))],
        [Item(100, 10), Item(101, 10), Item(102, 10), Item(200), Item(201), Item(300)]);

    [Fact]
    public async Task Run_a_dropped_root_needed_by_a_passing_item_is_not_fetched_again_but_its_listings_are_asked()
    {
        var agg = Aggregated(M(100, Q(5)), M(101, Q(0.5)), M(102, Q(4)));
        var listings = new FakeListings();
        var result = await Svc(WithSharedRoot(), agg, l: listings).RunAsync(Req(), null, default);
        Assert.Equal($"{World}:100,101,102", agg.Seen[0]);
        Assert.Equal($"{World}:200,201,300", agg.Seen[1]);
        Assert.Equal(2, agg.Calls.Count);
        Assert.Equal("Primal:101,200,201,300", Assert.Single(listings.Seen));
        // 101's price was just fetched in the first call; it is not a reused price as well.
        Assert.Equal(0, result.ReusedItemCount);
    }

    [Fact]
    public async Task Run_with_force_refresh_a_root_is_not_fetched_again_as_a_material()
    {
        // With ForceRefresh the cache cannot hide a second request, so this needs the root ids left out on purpose.
        var agg = Aggregated(M(100, Q(5)), M(101, Q(0.5)), M(102, Q(4)));
        await Svc(WithSharedRoot(), agg).RunAsync(Req() with { ForceRefresh = true }, null, default);
        Assert.Equal([$"{World}:100,101,102", $"{World}:200,201,300"], agg.Seen);
    }

    [Fact]
    public async Task Run_a_root_that_failed_is_not_asked_for_again_as_a_material()
    {
        var agg = Aggregated(M(100, Q(5)), M(102, Q(4))); // 101 is not in the table, so it fails
        var result = await Svc(WithSharedRoot(), agg).RunAsync(Req(), null, default);
        Assert.Equal($"{World}:200,201,300", agg.Seen[1]);
        Assert.Equal([101u], result.FailedItemIds.ToArray());
        Assert.Equal(0, result.SalesDroppedItems);
    }

    [Fact]
    public async Task Run_extra_scopes_and_listings_ask_only_for_materials_of_items_that_sell_enough()
    {
        var agg = Aggregated();
        var listings = new FakeListings();
        var req = Req() with { MaterialScope = MaterialScope.AllDataCenters, HomeDataCenter = "Aether" };
        await Svc(Basic(), agg, l: listings).RunAsync(req, null, default);
        Assert.Equal(
            [$"{World}:100,101", $"{World}:200,300", "Chaos:200,300", "Materia:200,300"],
            agg.Seen);
        Assert.Equal(
            ["Primal:200,300", "Chaos:200,300", "Materia:200,300"],
            listings.Seen);
    }

    // count roots 1001.., each made from its own material 2001..
    private static FakeGame Many(int count) => new(
        Enumerable.Range(1, count).Select(i => Recipe((uint)i, (uint)(1000 + i), ((uint)(2000 + i), 1))).ToList(),
        Enumerable.Range(1, count).Select(i => Item((uint)(1000 + i), 10)).Concat(Enumerable.Range(1, count).Select(i => Item((uint)(2000 + i)))).ToList());

    [Fact]
    public void Prepare_with_a_minimum_counts_selling_prices_exactly_and_materials_as_their_own_chunk()
    {
        var svc = Svc(Many(30), Aggregated());
        var off = svc.Prepare(Req(min: null));
        Assert.Equal(1, off.RequestCount); // 60 ids in one request when the minimum is off
        Assert.False(off.Summary!.SalesFirst);

        var prep = svc.Prepare(Req());
        var s = prep.Summary!;
        Assert.True(s.SalesFirst);
        Assert.Equal(1.0, s.MinSalesPerDay);
        Assert.Equal(30, s.SellItemsToFetch);
        Assert.Equal(1, s.SellRequestCount);
        Assert.Equal(60, s.ItemsToFetch);
        Assert.Equal(2, s.RequestCount);
        Assert.Equal(30, s.SellItemsToFetchAll);
        Assert.Equal(1, s.SellRequestCountAll);
        Assert.Equal(60, s.ItemsToFetchAll);
        Assert.Equal(2, s.RequestCountAll);
        Assert.Equal(60, prep.ItemCount);
        Assert.Equal(2, prep.RequestCount);
    }

    [Fact]
    public async Task Run_progress_total_shrinks_to_the_exact_count_after_the_cut()
    {
        // 100 needs no materials and passes; 101 needs 201 and is dropped. Upper bound: 1 sell + 1 material request; exact: 1.
        var game = new FakeGame([Recipe(1, 100), Recipe(2, 101, (201, 1))], [Item(100, 10), Item(101, 10), Item(201)]);
        var agg = Aggregated();
        var svc = Svc(game, agg);
        Assert.Equal(2, svc.Prepare(Req()).RequestCount);
        var progress = new Recorder();
        await svc.RunAsync(Req(), progress, default);
        Assert.Equal(new FetchProgress(1, 2), progress.Reports[0]);
        Assert.Equal(new FetchProgress(1, 1), progress.Reports[^1]);
        for (var i = 1; i < progress.Reports.Count; i++) Assert.True(progress.Reports[i].RequestsTotal <= progress.Reports[i - 1].RequestsTotal);
    }

    [Fact]
    public async Task Run_with_a_minimum_reports_what_was_really_fetched_and_how_many_items_were_dropped()
    {
        var svc = Svc(Basic(), Aggregated());
        var prep = svc.Prepare(Req());
        Assert.Equal(5, prep.ItemCount); // upper bound: 2 roots + 200, 201, 300
        var result = await svc.RunAsync(Req(), prep, null, default);
        Assert.Equal(4, result.ItemCount); // 100, 101, then 200, 300
        Assert.Equal(2, result.RequestCount);
        Assert.Equal(0, result.ReusedItemCount);
        Assert.Equal(1, result.SalesDroppedItems);
        Assert.Equal(1.0, result.MinSalesPerDay);
        Assert.Empty(result.FailedItemIds);
    }

    [Fact]
    public async Task Run_dropped_items_get_history_snapshots_but_no_rows()
    {
        // 100 passes; 101 (can be HQ) and 102 (cannot) are dropped.
        var game = new FakeGame(
            [Recipe(1, 100, (200, 2), (300, 1)), Recipe(2, 101, (201, 1)), Recipe(3, 102, (201, 1))],
            [Item(100, 10), Item(101, 10, hq: true), Item(102, 10), Item(200), Item(201), Item(300)]);
        var agg = Aggregated(M(100, Q(5)), M(101, Q(0.5, minW: 700), Q(0.2, minW: 900)), M(102, Q(0.3, minW: 400)));
        var store = new Store();
        var result = await Svc(game, agg, store).RunAsync(Req(), null, default);

        Assert.DoesNotContain(result.Rows, r => r.ItemId is 101 or 102);
        var snaps = PriceHistory.Load(store.Text).Snapshots;
        Assert.Contains(new PriceSnapshot(Today, 101, Quality.Nq, 700, 90, 0.5), snaps);
        Assert.Contains(new PriceSnapshot(Today, 101, Quality.Hq, 900, 90, 0.2), snaps);
        Assert.Contains(new PriceSnapshot(Today, 102, Quality.Nq, 400, 90, 0.3), snaps);
        Assert.DoesNotContain(snaps, s => s.ItemId == 102 && s.Quality == Quality.Hq);
        Assert.Contains(snaps, s => s.ItemId == 100 && s.Quality == Quality.Nq);
    }

    [Fact]
    public async Task Run_cancelled_after_the_selling_price_fetch_writes_no_history()
    {
        using var cts = new CancellationTokenSource();
        var agg = Aggregated();
        agg.OnCall = cts.Cancel;
        var store = new Store();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Svc(Basic(), agg, store).RunAsync(Req(), null, cts.Token));
        Assert.Single(agg.Seen);
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public async Task Run_fetch_all_with_a_minimum_fetches_every_selling_price_then_only_passing_materials()
    {
        var game = Many(150);
        var roots = Enumerable.Range(1, 150).Select(i => M((uint)(1000 + i), Q(i % 2 == 0 ? 5 : 0))).ToArray();
        var agg = Aggregated(roots);
        var req = Req() with { FetchCap = RefreshRequest.FetchAll };
        var result = await Svc(game, agg).RunAsync(req, null, default);
        Assert.Equal(Enumerable.Range(1001, 150).Select(i => (uint)i).ToArray(), agg.Calls[0].Ids);
        Assert.Equal(Enumerable.Range(1, 75).Select(i => (uint)(2000 + 2 * i)).ToArray(), agg.Calls[1].Ids);
        Assert.Equal(75, result.SalesDroppedItems);
        Assert.Equal(75, result.Rows.Select(r => r.ItemId).Distinct().Count());
    }

    [Fact]
    public async Task Run_with_a_minimum_reuses_fresh_selling_prices_instead_of_fetching_them()
    {
        var cache = new MarketCache();
        cache.Store(World, [M(100, Q(5))], Now - TimeSpan.FromMinutes(5));
        var agg = Aggregated();
        var svc = Svc(Basic(), agg, cache: cache);
        var s = svc.Prepare(Req()).Summary!;
        Assert.Equal(1, s.SellItemsToFetch);
        Assert.Equal(1, s.ReusedItems);

        var result = await svc.RunAsync(Req(), null, default);
        Assert.Equal($"{World}:101", agg.Seen[0]);
        Assert.Equal(1, result.ReusedItemCount);
        Assert.Contains(result.Rows, r => r.ItemId == 100);
    }

    [Fact]
    public void Prepare_with_a_minimum_keeps_the_same_capped_items_as_without()
    {
        var svc = Svc(Many(150), Aggregated());
        var off = svc.Prepare(Req(min: null));
        var on = svc.Prepare(Req());
        Assert.True(off.Summary!.IsCapped);
        Assert.Equal(off.Candidates.RootRecipes.Select(r => r.Id), on.Candidates.RootRecipes.Select(r => r.Id));
        Assert.Equal(off.Candidates.MarketItemIds, on.Candidates.MarketItemIds);
        Assert.Equal(off.Summary.PricedItems, on.Summary!.PricedItems);
    }

    // The listing price (7) differs from the unit price (10) so a ladder that was dropped on reuse shows in the cost.
    [Fact]
    public async Task Run_with_a_minimum_prices_from_reused_listings_and_asks_only_for_the_new_materials()
    {
        var agg = Aggregated();
        var listings = new FakeListings { Price = 7 };
        var svc = Svc(Basic(), agg, l: listings);
        await svc.RunAsync(Req(), null, default);
        Assert.Equal(["Primal:200,300"], listings.Seen);

        // A lower minimum lets 101 through; only its own material (201) is new.
        var s = svc.Prepare(Req(min: 0.1)).Summary!;
        Assert.Equal(0, s.SellItemsToFetch);
        Assert.Equal(2, s.ItemsToFetch);
        Assert.Equal(2, s.RequestCount);
        Assert.Equal(6, s.ReusedItems);

        var result = await svc.RunAsync(Req(min: 0.1), null, default);
        Assert.Equal([$"{World}:100,101", $"{World}:200,300", $"{World}:201"], agg.Seen);
        Assert.Equal(["Primal:200,300", "Primal:201"], listings.Seen);
        Assert.Equal(2, result.ItemCount);
        Assert.Equal(2, result.RequestCount);
        Assert.Equal(6, result.ReusedItemCount);
        Assert.Equal(22.05m, Assert.Single(result.Rows, r => r.ItemId == 100).Cost);
        Assert.Equal(14.70m, Assert.Single(result.Rows, r => r.ItemId == 101).Cost);
        Assert.All(result.Rows, r => Assert.False(r.Flags.HasFlag(RowFlags.UnitPriceFallback)));
    }

    [Fact]
    public async Task Run_with_a_minimum_keeps_reused_listings_from_the_extra_data_centres()
    {
        var listings = new FakeListings { Price = 7, PriceByScope = new() { ["Chaos"] = 4 } };
        var svc = Svc(Basic(), Aggregated(), l: listings);
        var req = Req() with { MaterialScope = MaterialScope.AllDataCenters, HomeDataCenter = "Aether" };
        await svc.RunAsync(req, null, default);
        var result = await svc.RunAsync(req, null, default);

        Assert.Equal(3, listings.Calls.Count); // home, Chaos and Materia, from the first run only
        Assert.Equal(12.60m, Assert.Single(result.Rows, r => r.ItemId == 100).Cost); // 3 units at 4 plus 5% tax
    }

    // 101 is a root and a material of 102. When its selling price fails it has no home unit price on either path, so a
    // survivor that needs it must cost the same (or be just as blank) with a minimum as without one.
    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task Run_a_failed_root_leaves_the_items_needing_it_costed_as_without_a_minimum(bool withListings, bool partPriced)
    {
        async Task<(uint, Quality, decimal?, RowFlags)[]> Costs(double? min)
        {
            var table = new List<ItemMarket> { M(100, Q(5)), M(102, Q(4)), M(200, Q(null)), M(300, Q(null)) };
            if (partPriced) table.Add(M(201, Q(null)));
            var agg = new FakeAggregated(new Dictionary<string, ItemMarket[]> { [World] = table.ToArray() });
            var result = await Svc(WithSharedRoot(), agg, l: withListings ? new FakeListings { Price = 7 } : null).RunAsync(Req(min), null, default);
            Assert.Contains(101u, result.FailedItemIds);
            return result.Rows.Where(r => r.ItemId != 101).OrderBy(r => r.ItemId).Select(r => (r.ItemId, r.Quality, r.Cost, r.Flags)).ToArray();
        }

        var off = await Costs(null);
        var on = await Costs(1.0);

        Assert.Equal(off, on);
        // Not vacuous: 102 has a cost when 101 can be bought from listings or crafted from priced parts, and none otherwise.
        Assert.Equal(withListings || partPriced, on.Single(r => r.Item1 == 102).Item3 is not null);
    }
}
