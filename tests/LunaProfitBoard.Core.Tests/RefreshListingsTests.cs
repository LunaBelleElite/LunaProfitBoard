using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>Refresh with a listings client: materials are priced for the quantity a craft needs, from real listings. Fakes only; no network.</summary>
public class RefreshListingsTests
{
    private const string Cul = "Culinarian";
    private const string World = "TestWorld";
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    private sealed class FakeGame(IReadOnlyList<GameRecipe> recipes, IReadOnlyList<GameItem> items) : IGameData
    {
        public IReadOnlyList<GameRecipe> GetRecipes() => recipes;
        public GameItem? GetItem(uint itemId) => items.FirstOrDefault(i => i.Id == itemId);
        public uint? FindItemId(string name) => items.FirstOrDefault(i => i.Name == name)?.Id;
    }

    /// <summary>Answers the aggregated request from a table by scope; a scope with no table fails every id.</summary>
    private sealed class FakeAggregated(Dictionary<string, ItemMarket[]> byScope) : IAggregatedClient
    {
        public readonly List<(string Scope, uint[] Ids)> Calls = [];

        public Task<AggregatedResponse> GetAsync(IReadOnlyList<uint> itemIds, string scope, uint homeWorldId, IProgress<FetchProgress>? progress, CancellationToken ct)
        {
            Calls.Add((scope, itemIds.ToArray()));
            progress?.Report(new FetchProgress(1, 1));
            var have = byScope.GetValueOrDefault(scope, []).Where(m => itemIds.Contains(m.ItemId)).ToList();
            return Task.FromResult(new AggregatedResponse(have, itemIds.Except(have.Select(m => m.ItemId)).ToList()));
        }
    }

    /// <summary>Answers listings from a table by scope. A scope in <see cref="FailScopes"/> fails every id; an id with no entry comes back with an empty list.</summary>
    private sealed class FakeListings(Dictionary<string, Dictionary<uint, MaterialListing[]>> byScope, IReadOnlyList<UniversalisDataCenter>? dataCenters = null) : IListingsClient
    {
        public readonly List<(string Scope, uint[] Ids)> Calls = [];
        public int DataCenterCalls;
        public bool DataCentersThrow;
        public HashSet<string> FailScopes = [];
        public Action<string>? OnCall;

        public Task<ListingsResponse> GetAsync(IReadOnlyList<uint> itemIds, string scope, IProgress<FetchProgress>? progress, CancellationToken ct)
        {
            Calls.Add((scope, itemIds.ToArray()));
            OnCall?.Invoke(scope);
            ct.ThrowIfCancellationRequested();
            progress?.Report(new FetchProgress(1, 1));
            if (FailScopes.Contains(scope)) return Task.FromResult(new ListingsResponse([], itemIds.ToList()));
            var table = byScope.GetValueOrDefault(scope, []);
            var items = itemIds.Select(id => new MaterialListings(id, table.GetValueOrDefault(id, []))).ToList();
            return Task.FromResult(new ListingsResponse(items, []));
        }

        public Task<IReadOnlyList<UniversalisDataCenter>> GetDataCentersAsync(CancellationToken ct)
        {
            DataCenterCalls++;
            if (DataCentersThrow) throw new HttpRequestException("data centers down");
            return Task.FromResult(dataCenters ?? Dcs);
        }

        public string[] Scopes => Calls.Select(c => c.Scope).ToArray();
    }

    private sealed class Store : IHistoryStore
    {
        public int Writes;
        public string? Read() => null;
        public void Write(string json) => Writes++;
    }

    private sealed class Recorder : IProgress<FetchProgress>
    {
        public readonly List<FetchProgress> Reports = [];
        public void Report(FetchProgress value) => Reports.Add(value);
    }

    private static readonly IReadOnlyList<UniversalisDataCenter> Dcs =
    [
        new("Aether", "North-America", [1u, 2u]),
        new("Primal", "North-America", [77u, 78u]),
    ];

    private static GameItem Item(uint id, uint cat = 20) => new(id, "Item" + id, cat, "Cat" + cat, 0, "Ui0", false, false);

    private static GameRecipe Recipe(uint id, uint result, int level, params (uint item, int amount)[] ing) =>
        new(id, result, Cul, level, 0, 0, "", false, 1, ing.Select(i => new GameIngredient(i.item, i.amount)).ToList());

    private static QualityMarket Q(long? minW = null, long? minDc = null) =>
        new(new ScopedLong(minW, minDc), new ScopedDouble(minW is null ? null : 90, null), new ScopedDouble(5, 9));

    private static ItemMarket M(uint id, QualityMarket? nq = null, QualityMarket? hq = null) =>
        new(id, nq ?? QualityMarket.Empty, hq ?? QualityMarket.Empty, Now - TimeSpan.FromHours(1));

    private static MaterialListing L(long price, int qty) => new(price, qty);

    // Product 100 from 2x item 200 and 1x item 300.
    private static FakeGame Basic() => new(
        [Recipe(1, 100, 10, (200, 2), (300, 1))],
        [Item(100, 10), Item(200), Item(300)]);

    // Aggregated unit prices: 200 at 8 (HQ), 300 at 5. Today's cost: 2 x 8.4 + 5.25 = 22.05.
    private static FakeAggregated Aggregated(Dictionary<string, ItemMarket[]>? extra = null)
    {
        var d = new Dictionary<string, ItemMarket[]>
        {
            [World] = [M(100, Q(minW: 100, minDc: 90)), M(200, Q(minDc: 10), Q(minDc: 8)), M(300, Q(minDc: 5))],
            ["Chaos"] = [M(200, Q(minDc: 9)), M(300, Q(minDc: 9))],
            ["Materia"] = [M(200, Q(minDc: 9)), M(300, Q(minDc: 9))],
        };
        if (extra is not null) foreach (var kv in extra) d[kv.Key] = kv.Value;
        return new FakeAggregated(d);
    }

    // Item 200 has one cheap single unit and a big dear stack; 300 has one unit at 5.
    private static Dictionary<uint, MaterialListing[]> HomeLadders() => new()
    {
        [200] = [L(10, 1), L(100, 99)],
        [300] = [L(5, 1)],
    };

    private static FakeListings Listings(Dictionary<string, Dictionary<uint, MaterialListing[]>>? byScope = null) =>
        new(byScope ?? new() { ["Primal"] = HomeLadders() });

    private static CandidateFilter Filter() => new(new Dictionary<string, int> { [Cul] = 50 }, new HashSet<uint> { 10 });

    private static RefreshRequest Req(MaterialScope scope = MaterialScope.MyRegion, string dc = "", bool force = false, DateTimeOffset? now = null) =>
        new(Filter(), World, 77, now ?? Now, RefreshRequest.DefaultFetchCap, force, scope, dc);

    private static RefreshService Svc(IAggregatedClient a, IListingsClient? l, Store? store = null, FakeGame? g = null, MarketCache? mc = null, ListingCache? lc = null) =>
        new(g ?? Basic(), a, store ?? new Store(), mc, l, lc);

    // ---- the point of the feature ----

    [Fact]
    public async Task Run_one_cheap_single_unit_listing_no_longer_sets_the_row_cost()
    {
        var result = await Svc(Aggregated(), Listings()).RunAsync(Req(), null, default);
        var row = Assert.Single(result.Rows);
        // Item 200 needs 2: the 10 unit and one of the 100 stack = 110 x 1.05 = 115.5; item 300 needs 1: 5.25. Not the unit-price 22.05.
        Assert.Equal(115.5m + 5.25m, row.Cost);
        Assert.Equal(RowFlags.None, row.Flags & (RowFlags.UnitPriceFallback | RowFlags.ShortSupply));
    }

    [Fact]
    public async Task Run_without_a_listings_client_prices_at_the_aggregated_unit_price_and_never_flags_it()
    {
        var aggregated = Aggregated();
        var result = await Svc(aggregated, null).RunAsync(Req(), null, default);
        var row = Assert.Single(result.Rows);
        Assert.Equal(22.05m, row.Cost);
        Assert.Equal(RowFlags.None, row.Flags & (RowFlags.UnitPriceFallback | RowFlags.ShortSupply));
        Assert.Equal([World], aggregated.Calls.Select(c => c.Scope).ToArray());
        Assert.Equal(3, result.ItemCount);
        Assert.Equal(1, result.RequestCount);
    }

    [Fact]
    public async Task Run_a_short_ladder_prices_the_missing_units_at_the_top_price_and_the_flag_reaches_the_row()
    {
        var ladders = new Dictionary<uint, MaterialListing[]> { [200] = [L(10, 1)], [300] = [L(5, 1)] };
        var row = Assert.Single((await Svc(Aggregated(), Listings(new() { ["Primal"] = ladders })).RunAsync(Req(dc: "Primal"), null, default)).Rows);
        // 200 needs 2 but one is listed: (10 + 10) x 1.05 = 21; 300: 5.25.
        Assert.Equal(21m + 5.25m, row.Cost);
        Assert.True(row.Flags.HasFlag(RowFlags.ShortSupply));
        Assert.False(row.Flags.HasFlag(RowFlags.UnitPriceFallback));
    }

    // ---- the home scope name ----

    [Fact]
    public async Task Home_scope_name_comes_from_the_data_center_list_by_home_world_id_not_from_the_request()
    {
        var listings = Listings();
        await Svc(Aggregated(), listings).RunAsync(Req(dc: "Aether"), null, default);
        Assert.Equal(["Primal"], listings.Scopes);
        Assert.Equal(1, listings.DataCenterCalls);
    }

    [Fact]
    public async Task Home_scope_falls_back_to_the_request_data_center_when_the_list_throws()
    {
        var listings = Listings(new() { ["Elemental"] = HomeLadders() });
        listings.DataCentersThrow = true;
        var row = Assert.Single((await Svc(Aggregated(), listings).RunAsync(Req(dc: "Elemental"), null, default)).Rows);
        Assert.Equal(["Elemental"], listings.Scopes);
        Assert.Equal(115.5m + 5.25m, row.Cost);
    }

    [Fact]
    public async Task Home_scope_falls_back_to_the_request_data_center_when_no_listed_data_center_holds_the_world()
    {
        var listings = new FakeListings(new() { ["Elemental"] = HomeLadders() }, [new UniversalisDataCenter("Aether", "North-America", [1u])]);
        await Svc(Aggregated(), listings).RunAsync(Req(dc: "Elemental"), null, default);
        Assert.Equal(["Elemental"], listings.Scopes);
    }

    [Fact]
    public async Task Home_listings_are_skipped_and_every_row_falls_back_flagged_when_no_name_can_be_found()
    {
        var listings = new FakeListings([], []);
        var result = await Svc(Aggregated(), listings).RunAsync(Req(dc: ""), null, default);
        Assert.Empty(listings.Calls);
        var row = Assert.Single(result.Rows);
        Assert.Equal(22.05m, row.Cost);
        Assert.True(row.Flags.HasFlag(RowFlags.UnitPriceFallback));
        Assert.Empty(result.FailedItemIds);
    }

    // ---- failures ----

    [Fact]
    public async Task Home_listing_failure_gives_the_unit_price_and_a_flag_but_no_failed_item_id()
    {
        var listings = Listings();
        listings.FailScopes.Add("Primal");
        var result = await Svc(Aggregated(), listings).RunAsync(Req(), null, default);
        var row = Assert.Single(result.Rows);
        Assert.Equal(22.05m, row.Cost);
        Assert.True(row.Flags.HasFlag(RowFlags.UnitPriceFallback));
        Assert.Empty(result.FailedItemIds);
    }

    [Fact]
    public async Task Extra_scope_listing_failure_is_silent_and_the_home_ladder_prices_the_row()
    {
        var listings = Listings();
        listings.FailScopes.Add("Chaos");
        var result = await Svc(Aggregated(), listings).RunAsync(Req(MaterialScope.AllDataCenters, "Aether"), null, default);
        var row = Assert.Single(result.Rows);
        Assert.Equal(115.5m + 5.25m, row.Cost);
        Assert.Equal(RowFlags.None, row.Flags & (RowFlags.UnitPriceFallback | RowFlags.ShortSupply));
        Assert.Empty(result.FailedItemIds);
    }

    [Fact]
    public async Task Extra_scope_listings_are_pooled_with_home_so_a_cheaper_extra_listing_is_used()
    {
        var listings = Listings(new()
        {
            ["Primal"] = HomeLadders(),
            ["Chaos"] = new() { [200] = [L(3, 99)] },
        });
        var row = Assert.Single((await Svc(Aggregated(), listings).RunAsync(Req(MaterialScope.AllDataCenters, "Aether"), null, default)).Rows);
        // 200: both units at 3 = 6 x 1.05 = 6.3; 300: 5.25.
        Assert.Equal(6.3m + 5.25m, row.Cost);
    }

    // ---- what is asked ----

    [Fact]
    public async Task Listing_ids_are_the_ingredients_and_never_a_root_unless_something_needs_it()
    {
        var listings = Listings();
        await Svc(Aggregated(), listings).RunAsync(Req(), null, default);
        Assert.Equal([200u, 300u], listings.Calls[0].Ids);
    }

    [Fact]
    public async Task Listing_ids_include_sub_part_ingredients_and_a_root_that_is_also_an_ingredient()
    {
        var game = new FakeGame(
            [Recipe(1, 100, 10, (200, 1), (300, 1)), Recipe(2, 200, 5, (400, 1)), Recipe(3, 300, 11, (400, 1))],
            [Item(100, 10), Item(200), Item(300, 10), Item(400)]);
        var listings = Listings();
        await Svc(Aggregated(), listings, g: game).RunAsync(Req(), null, default);
        Assert.Equal([200u, 300u, 400u], listings.Calls[0].Ids);
    }

    [Fact]
    public async Task Fetch_order_is_home_aggregated_extra_aggregated_then_home_listings_then_extra_listings()
    {
        var order = new List<string>();
        var aggregated = Aggregated();
        var listings = Listings();
        listings.OnCall = scope => order.Add("L:" + scope);
        await Svc(aggregated, listings).RunAsync(Req(MaterialScope.AllDataCenters, "Aether"), null, default);
        Assert.Equal([World, "Chaos", "Materia"], aggregated.Calls.Select(c => c.Scope).ToArray());
        Assert.Equal(["L:Primal", "L:Chaos", "L:Materia"], order);
    }

    // ---- counts ----

    [Fact]
    public void Prepare_my_region_counts_the_home_listing_ids_and_request_on_top_of_the_aggregated_ones()
    {
        var prep = Svc(Aggregated(), Listings()).Prepare(Req());
        // Aggregated 3 ids + listings 2 ids; 1 + 1 requests.
        Assert.Equal(5, prep.ItemCount);
        Assert.Equal(2, prep.RequestCount);
        Assert.Equal(5, prep.Summary!.ItemsToFetch);
        Assert.Equal(2, prep.Summary.RequestCount);
        Assert.Equal(5, prep.Summary.ItemsToFetchAll);
        Assert.Equal(2, prep.Summary.RequestCountAll);
    }

    [Fact]
    public void Prepare_all_data_centers_counts_aggregated_and_listing_requests_over_every_scope()
    {
        var prep = Svc(Aggregated(), Listings()).Prepare(Req(MaterialScope.AllDataCenters, "Aether"));
        // Aggregated: home 3, Chaos 2, Materia 2. Listings: home 2, Chaos 2, Materia 2. Six requests.
        Assert.Equal(13, prep.ItemCount);
        Assert.Equal(6, prep.RequestCount);
    }

    [Fact]
    public void Prepare_without_a_listings_client_counts_exactly_as_before()
    {
        var prep = Svc(Aggregated(), null).Prepare(Req());
        Assert.Equal(3, prep.ItemCount);
        Assert.Equal(1, prep.RequestCount);
    }

    [Fact]
    public void Prepare_touches_no_listings_client_member()
    {
        var listings = Listings();
        Svc(Aggregated(), listings).Prepare(Req(MaterialScope.AllDataCenters, "Aether"));
        Assert.Empty(listings.Calls);
        Assert.Equal(0, listings.DataCenterCalls);
    }

    [Fact]
    public void Prepare_counts_a_cache_entry_stored_under_home_colon_world_name_as_reused()
    {
        var cache = new ListingCache();
        cache.Store("home:" + World, [new MaterialListings(200, [L(10, 1)]), new MaterialListings(300, [L(5, 1)])], Now);
        var prep = Svc(Aggregated(), Listings(), lc: cache).Prepare(Req(dc: "Primal"));
        Assert.Equal(3, prep.ItemCount);
        Assert.Equal(1, prep.RequestCount);
        Assert.Equal(2, prep.Summary!.ReusedItems);
    }

    [Fact]
    public void Prepare_does_not_count_entries_stored_under_the_data_center_name_or_the_bare_world_name()
    {
        var cache = new ListingCache();
        var both = new[] { new MaterialListings(200, [L(10, 1)]), new MaterialListings(300, [L(5, 1)]) };
        cache.Store("Primal", both, Now);
        cache.Store(World, both, Now);
        var prep = Svc(Aggregated(), Listings(), lc: cache).Prepare(Req(dc: "Primal"));
        Assert.Equal(5, prep.ItemCount);
        Assert.Equal(0, prep.Summary!.ReusedItems);
    }

    [Fact]
    public async Task Run_prices_from_a_cached_home_ladder_without_asking_for_listings_or_data_centers()
    {
        var cache = new ListingCache();
        cache.Store("home:" + World, [new MaterialListings(200, [L(10, 1), L(100, 99)]), new MaterialListings(300, [L(5, 1)])], Now);
        var listings = Listings();
        var row = Assert.Single((await Svc(Aggregated(), listings, lc: cache).RunAsync(Req(), null, default)).Rows);
        Assert.Equal(115.5m + 5.25m, row.Cost);
        Assert.Empty(listings.Calls);
        Assert.Equal(0, listings.DataCenterCalls);
    }

    // ---- reuse ----

    [Fact]
    public async Task Listings_are_reused_within_fifteen_minutes_and_asked_again_at_exactly_fifteen()
    {
        var mc = new MarketCache();
        var lc = new ListingCache();
        var listings = Listings();
        await Svc(Aggregated(), listings, mc: mc, lc: lc).RunAsync(Req(), null, default);
        Assert.Single(listings.Calls);

        var later = Now + TimeSpan.FromMinutes(14);
        var again = Svc(Aggregated(), listings, mc: mc, lc: lc);
        Assert.Equal(0, again.Prepare(Req(now: later)).ItemCount);
        await again.RunAsync(Req(now: later), null, default);
        Assert.Single(listings.Calls);

        var stale = Now + MarketCache.ReuseWindow;
        Assert.Equal(5, again.Prepare(Req(now: stale)).ItemCount);
        await again.RunAsync(Req(now: stale), null, default);
        Assert.Equal(2, listings.Calls.Count);
    }

    [Fact]
    public async Task Force_refresh_asks_for_listings_again_even_when_fresh()
    {
        var mc = new MarketCache();
        var lc = new ListingCache();
        var listings = Listings();
        await Svc(Aggregated(), listings, mc: mc, lc: lc).RunAsync(Req(), null, default);
        var svc = Svc(Aggregated(), listings, mc: mc, lc: lc);
        Assert.Equal(5, svc.Prepare(Req(force: true)).ItemCount);
        await svc.RunAsync(Req(force: true), null, default);
        Assert.Equal(2, listings.Calls.Count);
    }

    [Fact]
    public async Task Failed_or_empty_listing_answers_are_not_remembered()
    {
        var lc = new ListingCache();
        var failing = Listings();
        failing.FailScopes.Add("Primal");
        await Svc(Aggregated(), failing, lc: lc).RunAsync(Req(), null, default);
        Assert.Equal(0, Svc(Aggregated(), failing, lc: lc).Prepare(Req()).Summary!.ReusedItems);

        var empty = Listings(new() { ["Primal"] = [] });
        await Svc(Aggregated(), empty, lc: lc).RunAsync(Req(), null, default);
        var prep = Svc(Aggregated(), empty, lc: lc).Prepare(Req());
        Assert.Equal(0, prep.Summary!.ReusedItems);
        Assert.Equal(5, prep.ItemCount);
    }

    // ---- progress and cancellation ----

    [Fact]
    public async Task Progress_runs_one_to_total_across_aggregated_and_listing_requests()
    {
        var rec = new Recorder();
        await Svc(Aggregated(), Listings()).RunAsync(Req(MaterialScope.AllDataCenters, "Aether"), rec, default);
        Assert.Equal(Enumerable.Range(1, 6).Select(i => new FetchProgress(i, 6)).ToList(), rec.Reports);
    }

    [Fact]
    public async Task Progress_with_listings_and_no_extras_counts_both_requests()
    {
        var rec = new Recorder();
        await Svc(Aggregated(), Listings()).RunAsync(Req(), rec, default);
        Assert.Equal([new FetchProgress(1, 2), new FetchProgress(2, 2)], rec.Reports);
    }

    [Fact]
    public async Task Progress_without_listings_and_no_extras_passes_the_clients_reports_through()
    {
        var rec = new Recorder();
        await Svc(Aggregated(), null).RunAsync(Req(), rec, default);
        Assert.Equal([new FetchProgress(1, 1)], rec.Reports);
    }

    [Fact]
    public async Task Cancel_during_the_listing_fetch_throws_and_writes_no_history_and_caches_nothing()
    {
        using var cts = new CancellationTokenSource();
        var store = new Store();
        var lc = new ListingCache();
        var listings = Listings();
        listings.OnCall = _ => cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Svc(Aggregated(), listings, store, lc: lc).RunAsync(Req(), null, cts.Token));
        Assert.Equal(0, store.Writes);
        Assert.False(lc.TryGetFresh("home:" + World, 200, Now, out _));
    }

    [Fact]
    public async Task Cancel_arriving_after_the_listing_client_returned_still_writes_no_history_and_caches_nothing()
    {
        using var cts = new CancellationTokenSource();
        var store = new Store();
        var lc = new ListingCache();
        var listings = new CancelAfterReturn(cts, Listings());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Svc(Aggregated(), listings, store, lc: lc).RunAsync(Req(), null, cts.Token));
        Assert.Equal(0, store.Writes);
        Assert.False(lc.TryGetFresh("home:" + World, 200, Now, out _));
    }

    private sealed class CancelAfterReturn(CancellationTokenSource cts, IListingsClient inner) : IListingsClient
    {
        public async Task<ListingsResponse> GetAsync(IReadOnlyList<uint> itemIds, string scope, IProgress<FetchProgress>? progress, CancellationToken ct)
        {
            var r = await inner.GetAsync(itemIds, scope, progress, ct);
            cts.Cancel();
            return r;
        }

        public Task<IReadOnlyList<UniversalisDataCenter>> GetDataCentersAsync(CancellationToken ct) => inner.GetDataCentersAsync(ct);
    }

    // ---- ListingCache itself ----

    [Fact]
    public void ListingCache_keeps_an_item_with_listings_and_forgets_one_with_none()
    {
        var cache = new ListingCache();
        cache.Store("s", [new MaterialListings(1, [L(5, 1)]), new MaterialListings(2, [])], Now);
        Assert.True(cache.TryGetFresh("s", 1, Now, out var got));
        Assert.Equal(5, got.Listings[0].PricePerUnit);
        Assert.False(cache.TryGetFresh("s", 2, Now, out _));
        Assert.False(cache.TryGetFresh("other", 1, Now, out _));
    }

    [Theory]
    [InlineData(14 * 60 + 59, true)]
    [InlineData(15 * 60, false)]
    [InlineData(-1, false)]
    public void ListingCache_is_fresh_under_fifteen_minutes_and_stale_at_fifteen_or_dated_in_the_future(int secondsAfterStore, bool fresh)
    {
        var cache = new ListingCache();
        cache.Store("s", [new MaterialListings(1, [L(5, 1)])], Now);
        Assert.Equal(fresh, cache.TryGetFresh("s", 1, Now + TimeSpan.FromSeconds(secondsAfterStore), out _));
    }
}
