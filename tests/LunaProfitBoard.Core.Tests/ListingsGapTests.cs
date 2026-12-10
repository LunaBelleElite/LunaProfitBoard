using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// QA gap tests for the 0.16.0.0 listings work (T10 pass, 2026-12-10): failure modes that the per-task tests
/// reach only partly. Fakes only; no network. Each test says what slipped past before.
/// </summary>
public class ListingsGapTests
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

    private sealed class FakeAggregated(params ItemMarket[] markets) : IAggregatedClient
    {
        public Task<AggregatedResponse> GetAsync(IReadOnlyList<uint> itemIds, string scope, uint homeWorldId, IProgress<FetchProgress>? progress, CancellationToken ct)
        {
            progress?.Report(new FetchProgress(1, 1));
            var have = markets.Where(m => itemIds.Contains(m.ItemId)).ToList();
            return Task.FromResult(new AggregatedResponse(have, itemIds.Except(have.Select(m => m.ItemId)).ToList()));
        }
    }

    /// <summary>Answers from a ladder table for every scope; ids in <see cref="Failed"/> come back as failed, not as empty.</summary>
    private sealed class FakeListings(Dictionary<uint, MaterialListing[]> ladders, IReadOnlyList<UniversalisDataCenter> dataCenters) : IListingsClient
    {
        public readonly List<(string Scope, uint[] Ids)> Calls = [];
        public HashSet<uint> Failed = [];
        public string? FailScope;

        public Task<ListingsResponse> GetAsync(IReadOnlyList<uint> itemIds, string scope, IProgress<FetchProgress>? progress, CancellationToken ct)
        {
            Calls.Add((scope, itemIds.ToArray()));
            progress?.Report(new FetchProgress(1, 1));
            var failed = itemIds.Where(id => scope == FailScope || Failed.Contains(id)).ToList();
            var ok = itemIds.Except(failed).Select(id => new MaterialListings(id, ladders.GetValueOrDefault(id, []))).ToList();
            return Task.FromResult(new ListingsResponse(ok, failed));
        }

        public Task<IReadOnlyList<UniversalisDataCenter>> GetDataCentersAsync(CancellationToken ct) => Task.FromResult(dataCenters);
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

    private static readonly IReadOnlyList<UniversalisDataCenter> Dcs = [new("Primal", "North-America", [77u, 78u])];

    private static GameItem Item(uint id, uint cat = 20) => new(id, "Item" + id, cat, "Cat" + cat, 0, "Ui0", false, false);

    private static GameRecipe Recipe(uint id, uint result, int level, params (uint item, int amount)[] ing) =>
        new(id, result, Cul, level, 0, 0, "", false, 1, ing.Select(i => new GameIngredient(i.item, i.amount)).ToList());

    private static QualityMarket Q(long? minDc = null) =>
        new(new ScopedLong(null, minDc), new ScopedDouble(null, null), new ScopedDouble(5, 9));

    private static ItemMarket M(uint id, QualityMarket? nq = null, QualityMarket? hq = null) =>
        new(id, nq ?? QualityMarket.Empty, hq ?? QualityMarket.Empty, Now - TimeSpan.FromHours(1));

    private static MaterialListing L(long price, int qty) => new(price, qty);

    private static RefreshRequest Req(string dc = "Primal", bool force = false) =>
        new(new CandidateFilter(new Dictionary<string, int> { [Cul] = 50 }, new HashSet<uint> { 10 }), World, 77, Now, RefreshRequest.DefaultFetchCap, force, MaterialScope.MyRegion, dc);

    // Product 100 (category 10) from 2x item 200 and 1x item 300.
    private static FakeGame Basic() => new([Recipe(1, 100, 10, (200, 2), (300, 1))], [Item(100, 10), Item(200), Item(300)]);

    private static ItemMarket Root() => M(100, Q(100));

    [Fact]
    public async Task One_item_failing_inside_a_chunk_falls_back_for_that_item_only_and_is_asked_again_next_time()
    {
        // Slipped past before: the service tests fail a whole scope or nothing; a chunk that fails some of its ids was untested.
        var listings = new FakeListings(new() { [200] = [L(10, 99)], [300] = [L(2, 1)] }, Dcs) { Failed = [200] };
        var svc = new RefreshService(Basic(), new FakeAggregated(Root(), M(200, Q(8)), M(300, Q(5))), new Store(), null, listings, new ListingCache());

        var row = Assert.Single((await svc.RunAsync(Req(), null, default)).Rows);
        // 200 falls back to its unit price 8 x 1.05 = 8.4 (x2); 300 is priced from its ladder: 2 x 1.05 = 2.1.
        Assert.Equal(16.8m + 2.1m, row.Cost);
        Assert.True(row.Flags.HasFlag(RowFlags.UnitPriceFallback));

        listings.Failed = [];
        listings.Calls.Clear();
        var again = Assert.Single((await svc.RunAsync(Req(), null, default)).Rows);
        // Only the failed item is asked for again; 300 is reused from the listing cache.
        Assert.Equal([200u], Assert.Single(listings.Calls).Ids);
        Assert.Equal(21m + 2.1m, again.Cost);
        Assert.False(again.Flags.HasFlag(RowFlags.UnitPriceFallback));
    }

    [Fact]
    public async Task A_market_with_only_high_quality_listed_is_priced_from_its_ladder_and_falls_back_to_the_hq_price()
    {
        // Slipped past before: the base fixtures always have a normal-quality price; the ladder ignores quality by design.
        var markets = new[] { Root(), M(200, QualityMarket.Empty, Q(8)), M(300, QualityMarket.Empty, Q(5)) };
        var ladders = new Dictionary<uint, MaterialListing[]> { [200] = [L(20, 2)], [300] = [L(30, 1)] };

        var withLadder = await new RefreshService(Basic(), new FakeAggregated(markets), new Store(), null, new FakeListings(ladders, Dcs), new ListingCache()).RunAsync(Req(), null, default);
        Assert.Equal(2 * 21m + 31.5m, Assert.Single(withLadder.Rows).Cost);

        var failing = new FakeListings(ladders, Dcs) { Failed = [200, 300] };
        var fallback = Assert.Single((await new RefreshService(Basic(), new FakeAggregated(markets), new Store(), null, failing, new ListingCache()).RunAsync(Req(), null, default)).Rows);
        Assert.Equal(2 * 8.4m + 5.25m, fallback.Cost);
        Assert.True(fallback.Flags.HasFlag(RowFlags.UnitPriceFallback));
    }

    [Fact]
    public async Task A_recipe_made_only_of_crystals_is_priced_from_the_ladder_for_the_whole_amount()
    {
        // Slipped past before: crystals are cheap, high-amount ingredients; nothing exercised a ladder walk for an amount above 1 on a lone ingredient.
        var game = new FakeGame([Recipe(1, 100, 10, (2, 3))], [Item(100, 10), Item(2, 58)]);
        var listings = new FakeListings(new() { [2] = [L(4, 2), L(6, 50)] }, Dcs);
        var result = await new RefreshService(game, new FakeAggregated(Root(), M(2, Q(4))), new Store(), null, listings, new ListingCache()).RunAsync(Req(), null, default);
        // 3 crystals: 2 at 4 and 1 at 6 = 14, with tax 14.7.
        Assert.Equal(14.7m, Assert.Single(result.Rows).Cost);
    }

    [Fact]
    public async Task A_material_needed_in_two_branches_is_priced_per_branch_not_pooled_known_under_count()
    {
        // Plan DL-4 (2026-12-10): each sub-part is priced for its own quantity from the start of the ladder, so a
        // material shared by two sub-parts is not charged at the deeper rungs for the second use. The cost is a
        // little low. If the planner is ever changed to pool the two branches this value becomes
        // (10 x 2 + 100 x 2) x 1.05 = 231 and this test must be re-ruled, not edited to green.
        var game = new FakeGame(
            [Recipe(1, 100, 10, (400, 1), (500, 1)), Recipe(2, 400, 15, (200, 2)), Recipe(3, 500, 15, (200, 2))],
            [Item(100, 10), Item(400), Item(500), Item(200)]);
        var listings = new FakeListings(new() { [200] = [L(10, 2), L(100, 99)] }, Dcs);
        var result = await new RefreshService(game, new FakeAggregated(Root()), new Store(), null, listings, new ListingCache()).RunAsync(Req(), null, default);
        Assert.Equal(42m, Assert.Single(result.Rows).Cost);
    }

    [Fact]
    public async Task A_forced_refresh_still_leaves_its_listings_for_the_next_normal_search()
    {
        // Slipped past before: Force asks again (covered), but whether it also refills the cache for the next search was not.
        var listings = new FakeListings(new() { [200] = [L(10, 99)], [300] = [L(5, 1)] }, Dcs);
        var svc = new RefreshService(Basic(), new FakeAggregated(Root(), M(200, Q(8)), M(300, Q(5))), new Store(), null, listings, new ListingCache());
        await svc.RunAsync(Req(force: true), null, default);
        listings.Calls.Clear();
        await svc.RunAsync(Req(), null, default);
        Assert.Empty(listings.Calls);
    }

    [Fact]
    public async Task A_listed_data_center_with_a_blank_name_falls_back_to_the_request_data_center()
    {
        // Slipped past before: the lookup finds the home world but its name is unusable.
        IReadOnlyList<UniversalisDataCenter> blank = [new(" ", "North-America", [77u])];
        var listings = new FakeListings(new() { [200] = [L(10, 99)], [300] = [L(5, 1)] }, blank);
        await new RefreshService(Basic(), new FakeAggregated(Root(), M(200, Q(8)), M(300, Q(5))), new Store(), null, listings, new ListingCache()).RunAsync(Req(dc: "Primal"), null, default);
        Assert.Equal("Primal", Assert.Single(listings.Calls).Scope);
    }

    [Fact]
    public async Task Prepare_counts_a_home_listing_request_that_run_then_skips_for_a_blank_data_center_name_known_over_count()
    {
        // OI-16 (2026-12-10): Prepare cannot know the data center name, so with no lookup answer and no game name it
        // counts one listing request that Run never makes. When the count is made exact, rule on this test; do not edit it to green.
        var listings = new FakeListings(new() { [200] = [L(10, 99)] }, []);
        var svc = new RefreshService(Basic(), new FakeAggregated(Root(), M(200, Q(8)), M(300, Q(5))), new Store(), null, listings, new ListingCache());
        var prep = svc.Prepare(Req(dc: ""));
        Assert.Equal(2, prep.RequestCount);

        var progress = new Recorder();
        await svc.RunAsync(Req(dc: ""), progress, default);
        Assert.Empty(listings.Calls);
        Assert.Equal(1, progress.Reports[^1].RequestsTotal);
    }

    [Fact]
    public async Task When_the_home_listings_fail_a_good_extra_ladder_is_ignored_and_the_row_is_flagged()
    {
        // Documented in refresh-service.md "Pricing for the planner" (the first of its two consequences). Added in the
        // T10 pass because removing the home-failure bookkeeping in RefreshService left every earlier test green.
        var listings = new FakeListings(new() { [200] = [L(3, 99)], [300] = [L(3, 99)] }, Dcs) { FailScope = "Primal" };
        var svc = new RefreshService(Basic(), new FakeAggregated(Root(), M(200, Q(8)), M(300, Q(5))), new Store(), null, listings, new ListingCache());
        var result = await svc.RunAsync(Req(dc: "Primal") with { MaterialScope = MaterialScope.AllDataCenters, HomeDataCenter = "Aether" }, null, default);
        Assert.Contains(listings.Calls, c => c.Scope != "Primal");
        var row = Assert.Single(result.Rows);
        Assert.Equal(2 * 8.4m + 5.25m, row.Cost);
        Assert.True(row.Flags.HasFlag(RowFlags.UnitPriceFallback));
    }
}
