using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>The material pricing scope: "All data centers" also asks the destination data centers for the ingredient ids.</summary>
public class RefreshMaterialScopeTests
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

    /// <summary>Answers each scope from its own table; a scope with no table answers with nothing and fails every id.</summary>
    private sealed class ScopedClient(Dictionary<string, ItemMarket[]> byScope) : IAggregatedClient
    {
        public readonly List<(string Scope, uint[] Ids)> Calls = [];
        public Func<string, bool> Throws = _ => false;

        public Task<AggregatedResponse> GetAsync(IReadOnlyList<uint> itemIds, string scope, uint homeWorldId, IProgress<FetchProgress>? progress, CancellationToken ct)
        {
            Calls.Add((scope, itemIds.ToArray()));
            progress?.Report(new FetchProgress(1, 1));
            if (Throws(scope)) return Task.FromResult(new AggregatedResponse([], itemIds.ToList()));
            var have = byScope.GetValueOrDefault(scope, []).Where(m => itemIds.Contains(m.ItemId)).ToList();
            return Task.FromResult(new AggregatedResponse(have, itemIds.Except(have.Select(m => m.ItemId)).ToList()));
        }

        public string[] Scopes => Calls.Select(c => c.Scope).ToArray();
    }

    private sealed class Store : IHistoryStore
    {
        public string? Read() => null;
        public void Write(string json) { }
    }

    private sealed class Recorder : IProgress<FetchProgress>
    {
        public readonly List<FetchProgress> Reports = [];
        public void Report(FetchProgress value) => Reports.Add(value);
    }

    private static GameItem Item(uint id, uint cat = 20) => new(id, "Item" + id, cat, "Cat" + cat, 0, "Ui0", false, false);

    private static GameRecipe Recipe(uint id, uint result, int level, params (uint item, int amount)[] ing) =>
        new(id, result, Cul, level, 0, 0, "", false, 1, ing.Select(i => new GameIngredient(i.item, i.amount)).ToList());

    private static QualityMarket Q(long? minW = null, long? minDc = null) =>
        new(new ScopedLong(minW, minDc), new ScopedDouble(minW is null ? null : 90, null), new ScopedDouble(5, 9));

    private static ItemMarket M(uint id, QualityMarket? nq = null, QualityMarket? hq = null) =>
        new(id, nq ?? QualityMarket.Empty, hq ?? QualityMarket.Empty, Now - TimeSpan.FromHours(1));

    // Product 100 from 2x item 200 and 1x item 300.
    private static FakeGame Basic() => new(
        [Recipe(1, 100, 10, (200, 2), (300, 1))],
        [Item(100, 10), Item(200), Item(300)]);

    private static ItemMarket[] HomeMarkets() =>
    [
        M(100, Q(minW: 100, minDc: 90)),
        M(200, Q(minDc: 10), Q(minDc: 8)),
        M(300, Q(minDc: 5)),
    ];

    private static CandidateFilter Filter() => new(new Dictionary<string, int> { [Cul] = 50 }, new HashSet<uint> { 10 });

    private static RefreshRequest Req(MaterialScope scope = MaterialScope.AllDataCenters, string dc = "Aether", bool force = false, DateTimeOffset? now = null, int cap = RefreshRequest.DefaultFetchCap) =>
        new(Filter(), World, 77, now ?? Now, cap, force, scope, dc);

    private static ScopedClient Client(Dictionary<string, ItemMarket[]>? extra = null)
    {
        var d = new Dictionary<string, ItemMarket[]> { [World] = HomeMarkets() };
        if (extra is not null) foreach (var kv in extra) d[kv.Key] = kv.Value;
        return new ScopedClient(d);
    }

    // Both destination data centers answer with a price for every ingredient, so each scope's answer can be cached.
    private static ScopedClient FullClient() => Client(new()
    {
        ["Chaos"] = [M(200, Q(minDc: 9)), M(300, Q(minDc: 9))],
        ["Materia"] = [M(200, Q(minDc: 9)), M(300, Q(minDc: 9))],
    });

    private static RefreshService Svc(IAggregatedClient c, MarketCache? cache = null, FakeGame? g = null) => new(g ?? Basic(), c, new Store(), cache);

    // ---- counting ----

    [Fact]
    public void Prepare_my_region_counts_only_the_home_fetch()
    {
        var prep = Svc(Client()).Prepare(Req(MaterialScope.MyRegion));
        Assert.Equal(3, prep.ItemCount);
        Assert.Equal(1, prep.RequestCount);
        Assert.Equal(3, prep.Summary!.ItemsToFetch);
    }

    [Fact]
    public void Prepare_aether_all_data_centers_adds_ingredient_ids_for_chaos_and_materia()
    {
        var prep = Svc(Client()).Prepare(Req());
        // Home 3 ids (root + two ingredients); Chaos 2 and Materia 2 (ingredients only, never the root).
        Assert.Equal(7, prep.ItemCount);
        Assert.Equal(3, prep.RequestCount);
        Assert.Equal(7, prep.Summary!.ItemsToFetch);
        Assert.Equal(3, prep.Summary.RequestCount);
        Assert.Equal(7, prep.Summary.ItemsToFetchAll);
        Assert.Equal(3, prep.Summary.RequestCountAll);
    }

    [Theory]
    [InlineData("Elemental", 5, 2)]
    [InlineData("Materia", 3, 1)]
    [InlineData("Gaia", 5, 2)]
    [InlineData("", 5, 2)]
    public void Prepare_counts_follow_the_destination_table(string dc, int ids, int requests)
    {
        var prep = Svc(Client()).Prepare(Req(dc: dc));
        Assert.Equal(ids, prep.ItemCount);
        Assert.Equal(requests, prep.RequestCount);
    }

    [Fact]
    public void Prepare_chunks_each_scope_on_its_own()
    {
        // One product from 150 ingredients: home 151 ids = 2 requests; Chaos 150 = 2; Materia 150 = 2.
        var ing = Enumerable.Range(1, 150).Select(i => ((uint)(1000 + i), 1)).ToArray();
        var game = new FakeGame(
            [Recipe(1, 100, 10, ing)],
            [Item(100, 10), .. ing.Select(i => Item(i.Item1))]);
        var prep = Svc(Client(), g: game).Prepare(Req(cap: RefreshRequest.FetchAll));
        Assert.Equal(151 + 150 + 150, prep.ItemCount);
        Assert.Equal(6, prep.RequestCount);
        Assert.Equal(451, prep.Summary!.ItemsToFetchAll);
        Assert.Equal(6, prep.Summary.RequestCountAll);
    }

    [Fact]
    public void Prepare_asks_extra_scopes_for_sub_part_ingredients_and_for_a_root_that_is_also_an_ingredient()
    {
        // 100 needs 200 and 300; 200 can be crafted from 400. 300 is also a root product (its own recipe from 400), so it is both.
        var game = new FakeGame(
            [Recipe(1, 100, 10, (200, 1), (300, 1)), Recipe(2, 200, 5, (400, 1)), Recipe(3, 300, 11, (400, 1))],
            [Item(100, 10), Item(200), Item(300, 10), Item(400)]);
        var client = Client();
        var svc = Svc(client, g: game);
        var req = Req(dc: "Elemental") with { Filter = new CandidateFilter(new Dictionary<string, int> { [Cul] = 50 }, new HashSet<uint> { 10 }) };
        var prep = svc.Prepare(req);
        // Roots 100 and 300; market ids 100,200,300,400 (home 4); Materia asked for ingredients 200,300,400 (3).
        Assert.Equal(7, prep.ItemCount);
    }

    // ---- fetching ----

    [Fact]
    public async Task Run_my_region_makes_the_single_home_request_exactly_as_before()
    {
        var client = Client();
        var result = await Svc(client).RunAsync(Req(MaterialScope.MyRegion), null, default);
        Assert.Equal([World], client.Scopes);
        Assert.Equal([100u, 200u, 300u], client.Calls[0].Ids);
        Assert.Equal(22.05m, Assert.Single(result.Rows).Cost);
    }

    [Fact]
    public async Task Run_all_data_centers_asks_each_extra_scope_for_ingredient_ids_only_after_the_home_fetch()
    {
        var client = Client();
        var result = await Svc(client).RunAsync(Req(), null, default);
        Assert.Equal([World, "Chaos", "Materia"], client.Scopes);
        Assert.Equal([100u, 200u, 300u], client.Calls[0].Ids);
        Assert.Equal([200u, 300u], client.Calls[1].Ids);
        Assert.Equal([200u, 300u], client.Calls[2].Ids);
        Assert.Equal(7, result.ItemCount);
        Assert.Equal(3, result.RequestCount);
    }

    [Fact]
    public async Task Run_uses_the_cheapest_unit_price_over_home_and_extra_data_centers_then_the_buyer_tax()
    {
        // Home: item 200 cheapest 8 (HQ), item 300 is 5. Chaos has 200 at 3 (NQ) and 300 at 9. Materia has 300 at 2.
        var client = Client(new()
        {
            ["Chaos"] = [M(200, Q(minDc: 3)), M(300, Q(minDc: 9))],
            ["Materia"] = [M(300, Q(minDc: 2))],
        });
        var row = Assert.Single((await Svc(client).RunAsync(Req(), null, default)).Rows);
        // 2 x (3 * 1.05) + 1 x (2 * 1.05).
        Assert.Equal(2 * 3.15m + 2.10m, row.Cost);
    }

    [Fact]
    public async Task Run_an_extra_data_center_that_is_dearer_changes_nothing()
    {
        var client = Client(new() { ["Chaos"] = [M(200, Q(minDc: 80)), M(300, Q(minDc: 50))] });
        var row = Assert.Single((await Svc(client).RunAsync(Req(), null, default)).Rows);
        Assert.Equal(22.05m, row.Cost);
    }

    [Fact]
    public async Task Run_an_extra_hq_listing_counts_when_cheaper_than_every_nq()
    {
        var client = Client(new() { ["Materia"] = [M(300, Q(minDc: 40), Q(minDc: 1))] });
        var row = Assert.Single((await Svc(client).RunAsync(Req(), null, default)).Rows);
        Assert.Equal(2 * 8.40m + 1.05m, row.Cost);
    }

    [Fact]
    public async Task Run_an_extra_world_figure_is_not_used_only_the_dc_figure()
    {
        // A dc-scope response has no world object; the world slot must never feed a material price.
        var client = Client(new() { ["Chaos"] = [M(200, Q(minW: 1)), M(300, Q(minW: 1))] });
        var row = Assert.Single((await Svc(client).RunAsync(Req(), null, default)).Rows);
        Assert.Equal(22.05m, row.Cost);
    }

    [Fact]
    public async Task Run_a_material_missing_at_home_is_priced_from_an_extra_data_center()
    {
        var home = HomeMarkets().Where(m => m.ItemId != 200).ToArray();
        var client = new ScopedClient(new() { [World] = home, ["Chaos"] = [M(200, Q(minDc: 4))] });
        var row = Assert.Single((await Svc(client).RunAsync(Req(), null, default)).Rows);
        Assert.Equal(2 * 4.2m + 5.25m, row.Cost);
    }

    [Fact]
    public async Task Run_selling_side_stays_on_the_home_world()
    {
        var client = Client(new() { ["Chaos"] = [M(100, Q(minW: 1, minDc: 1))] });
        var row = Assert.Single((await Svc(client).RunAsync(Req(), null, default)).Rows);
        Assert.Equal(99, row.Sell);
        Assert.DoesNotContain(client.Calls.Skip(1), c => c.Ids.Contains(100u));
    }

    [Fact]
    public async Task Run_a_failed_extra_fetch_keeps_the_home_price_and_is_not_listed_as_failed()
    {
        var client = Client();
        client.Throws = s => s == "Chaos";
        var result = await Svc(client).RunAsync(Req(), null, default);
        Assert.Equal(22.05m, Assert.Single(result.Rows).Cost);
        Assert.Empty(result.FailedItemIds);
    }

    [Fact]
    public async Task Run_sub_part_ingredients_are_asked_of_the_extra_scope_too()
    {
        var game = new FakeGame(
            [Recipe(1, 100, 10, (200, 1)), Recipe(2, 200, 5, (400, 1))],
            [Item(100, 10), Item(200), Item(400)]);
        var client = Client();
        await Svc(client, g: game).RunAsync(Req(dc: "Elemental"), null, default);
        Assert.Equal([World, "Materia"], client.Scopes);
        Assert.Equal([200u, 400u], client.Calls[1].Ids);
    }

    // ---- reuse ----

    [Fact]
    public async Task Run_twice_within_the_window_fetches_nothing_the_second_time_in_any_scope()
    {
        var client = FullClient();
        var cache = new MarketCache();
        var svc = Svc(client, cache);
        await svc.RunAsync(Req(), null, default);
        var again = Req(now: Now.AddMinutes(5));
        var prep = svc.Prepare(again);
        Assert.Equal(0, prep.ItemCount);
        Assert.Equal(0, prep.RequestCount);
        client.Calls.Clear();
        var result = await svc.RunAsync(again, null, default);
        Assert.Empty(client.Calls);
        Assert.Equal(7, result.ReusedItemCount);
        Assert.Equal(22.05m, Assert.Single(result.Rows).Cost);
    }

    [Fact]
    public async Task Run_my_region_first_then_all_data_centers_reuses_home_and_fetches_only_the_extras()
    {
        var client = FullClient();
        var cache = new MarketCache();
        var svc = Svc(client, cache);
        await svc.RunAsync(Req(MaterialScope.MyRegion), null, default);
        client.Calls.Clear();
        var req = Req(now: Now.AddMinutes(1));
        var prep = svc.Prepare(req);
        Assert.Equal(4, prep.ItemCount);
        Assert.Equal(2, prep.RequestCount);
        await svc.RunAsync(req, null, default);
        Assert.Equal(["Chaos", "Materia"], client.Scopes);
    }

    [Fact]
    public async Task Run_force_refresh_asks_every_scope_again()
    {
        var client = FullClient();
        var svc = Svc(client, new MarketCache());
        await svc.RunAsync(Req(), null, default);
        client.Calls.Clear();
        await svc.RunAsync(Req(force: true, now: Now.AddMinutes(1)), null, default);
        Assert.Equal([World, "Chaos", "Materia"], client.Scopes);
    }

    [Fact]
    public async Task Run_a_stale_extra_scope_is_fetched_again_alone()
    {
        var client = FullClient();
        var cache = new MarketCache();
        var svc = Svc(client, cache);
        await svc.RunAsync(Req(), null, default);
        // Refresh only Materia's entries, 20 minutes later, so home and Chaos are stale but Materia is fresh.
        var later = Now.AddMinutes(20);
        cache.Store("Materia", [M(200, Q(minDc: 7)), M(300, Q(minDc: 7))], later);
        client.Calls.Clear();
        await svc.RunAsync(Req(now: later), null, default);
        Assert.Equal([World, "Chaos"], client.Scopes);
    }

    // ---- progress ----

    [Fact]
    public async Task Run_progress_counts_requests_across_all_scopes()
    {
        var rec = new Recorder();
        await Svc(Client()).RunAsync(Req(), rec, default);
        Assert.Equal([new FetchProgress(1, 3), new FetchProgress(2, 3), new FetchProgress(3, 3)], rec.Reports);
    }

    [Fact]
    public async Task Run_my_region_progress_is_passed_through_unchanged()
    {
        var rec = new Recorder();
        await Svc(Client()).RunAsync(Req(MaterialScope.MyRegion), rec, default);
        Assert.Equal([new FetchProgress(1, 1)], rec.Reports);
    }

    [Fact]
    public async Task Run_cancelled_before_the_extra_fetch_throws()
    {
        using var cts = new CancellationTokenSource();
        var client = Client();
        var svc = Svc(new CancelAfterFirst(client, cts), new MarketCache());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => svc.RunAsync(Req(), null, cts.Token));
        Assert.Single(client.Calls);
    }

    private sealed class CancelAfterFirst(ScopedClient inner, CancellationTokenSource cts) : IAggregatedClient
    {
        public async Task<AggregatedResponse> GetAsync(IReadOnlyList<uint> ids, string scope, uint home, IProgress<FetchProgress>? p, CancellationToken ct)
        {
            var r = await inner.GetAsync(ids, scope, home, p, ct);
            cts.Cancel();
            return r;
        }
    }
}
