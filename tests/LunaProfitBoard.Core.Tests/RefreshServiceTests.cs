using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class RefreshServiceTests
{
    private const string Cul = "Culinarian";
    private const string Bsm = "Blacksmith";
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

    private sealed class FakeClient(Func<IReadOnlyList<uint>, CancellationToken, IProgress<FetchProgress>?, AggregatedResponse> handler) : IAggregatedClient
    {
        public int Calls;
        public IReadOnlyList<uint>? Ids;
        public string? Scope;
        public uint WorldId;

        public Task<AggregatedResponse> GetAsync(IReadOnlyList<uint> itemIds, string scope, uint homeWorldId, IProgress<FetchProgress>? progress, CancellationToken ct)
        {
            Calls++;
            Ids = itemIds;
            Scope = scope;
            WorldId = homeWorldId;
            return Task.FromResult(handler(itemIds, ct, progress));
        }
    }

    private sealed class FakeStore(string? text = null) : IHistoryStore
    {
        public string? Text = text;
        public int Writes;
        public string? Read() => Text;
        public void Write(string json) { Writes++; Text = json; }
    }

    private sealed class Recorder : IProgress<FetchProgress>
    {
        public readonly List<FetchProgress> Reports = [];
        public void Report(FetchProgress value) => Reports.Add(value);
    }

    private static GameItem Item(uint id, uint cat = 20, uint ui = 0, bool hq = false) =>
        new(id, "Item" + id, cat, "Cat" + cat, ui, "Ui" + ui, hq, false);

    private static GameRecipe Recipe(uint id, uint result, string job, int level, params (uint item, int amount)[] ingredients) =>
        new(id, result, job, level, 0, 0, "", false, 1, ingredients.Select(i => new GameIngredient(i.item, i.amount)).ToList());

    private static QualityMarket Q(long? minW = null, long? minDc = null, double? avgW = null, double? spdW = null, double? spdDc = null) =>
        new(new ScopedLong(minW, minDc), new ScopedDouble(avgW, null), new ScopedDouble(spdW, spdDc));

    private static ItemMarket M(uint id, QualityMarket? nq = null, QualityMarket? hq = null, bool upload = true) =>
        new(id, nq ?? QualityMarket.Empty, hq ?? QualityMarket.Empty, upload ? Now - TimeSpan.FromHours(1) : null);

    private static AggregatedResponse Resp(IEnumerable<ItemMarket> items, params uint[] failed) => new(items.ToList(), failed);

    private static CandidateFilter Filter(int culMax = 50, int? bsmMax = null, params uint[] cats)
    {
        var jobs = new Dictionary<string, int> { [Cul] = culMax };
        if (bsmMax is int b) jobs[Bsm] = b;
        return new CandidateFilter(jobs, (cats.Length == 0 ? [10u] : cats).ToHashSet());
    }

    private static RefreshRequest Req(CandidateFilter? filter = null, DateTimeOffset? now = null) =>
        new(filter ?? Filter(), World, HomeId, now ?? Now);

    // Product 100 (category 10) made from 2x item 200 and 1x crystal 300 (UI category 59).
    private static FakeGame Basic(bool hq = false, uint crystalUi = 59) => new(
        [Recipe(1, 100, Cul, 10, (200, 2), (300, 1))],
        [Item(100, 10, hq: hq), Item(200), Item(300, ui: crystalUi)]);

    private static ItemMarket[] BasicMarkets(long? productMin = 100) =>
    [
        M(100, Q(minW: productMin, avgW: 90, spdW: 5, spdDc: 9)),
        M(200, Q(minDc: 10), Q(minDc: 8)),
        M(300, Q(minDc: 5)),
    ];

    private static FakeClient Returning(params ItemMarket[] markets) => new((_, _, _) => Resp(markets));

    private static RefreshService Svc(FakeGame g, FakeClient c, FakeStore s) => new(g, c, s);

    private static Task<RefreshResult> Run(RefreshService svc, RefreshRequest? req = null, IProgress<FetchProgress>? p = null, CancellationToken ct = default) =>
        svc.RunAsync(req ?? Req(), p, ct);

    [Fact]
    public void Prepare_ReportsCountsAndFetchesNothing()
    {
        var client = Returning();
        var store = new FakeStore();
        var prep = Svc(Basic(), client, store).Prepare(Req());
        Assert.Equal(3, prep.ItemCount);
        Assert.Equal(1, prep.RequestCount);
        Assert.Equal([100u, 200u, 300u], prep.Candidates.MarketItemIds.ToArray());
        Assert.Equal(0, client.Calls);
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public void Prepare_RequestCountIsOnePerHundredItems()
    {
        var recipes = Enumerable.Range(1, 250).Select(i => Recipe((uint)i, (uint)(1000 + i), Cul, 1)).ToList();
        var items = Enumerable.Range(1, 250).Select(i => Item((uint)(1000 + i), 10)).ToList();
        // 2026-12-06: the request now carries a fetch cap (default 100); this pin is about request math, so it asks for no cap.
        var prep = Svc(new FakeGame(recipes, items), Returning(), new FakeStore()).Prepare(Req() with { FetchCap = RefreshRequest.FetchAll });
        Assert.Equal(250, prep.ItemCount);
        Assert.Equal(3, prep.RequestCount);
    }

    [Fact]
    public async Task Run_PassesWorldNameHomeWorldIdAndItems()
    {
        var client = Returning(BasicMarkets());
        await Run(Svc(Basic(), client, new FakeStore()));
        Assert.Equal(1, client.Calls);
        Assert.Equal(World, client.Scope);
        Assert.Equal(HomeId, client.WorldId);
        Assert.Equal([100u, 200u, 300u], client.Ids!.ToArray());
    }

    [Fact]
    public async Task Run_ForwardsProgressFromTheClient()
    {
        var client = new FakeClient((_, _, p) =>
        {
            p!.Report(new FetchProgress(1, 2));
            p.Report(new FetchProgress(2, 2));
            return Resp(BasicMarkets());
        });
        var rec = new Recorder();
        await Run(Svc(Basic(), client, new FakeStore()), p: rec);
        Assert.Equal([new FetchProgress(1, 2), new FetchProgress(2, 2)], rec.Reports);
    }

    [Fact]
    public async Task Run_BuildsRowFromCheaperQualityDataCenterListingWithBuyerTax()
    {
        var result = await Run(Svc(Basic(), Returning(BasicMarkets()), new FakeStore()));
        var row = Assert.Single(result.Rows);
        // 2 x (8 * 1.05) for item 200 (HQ is cheaper), plus 5 * 1.05 for the crystal.
        Assert.Equal(22.05m, row.Cost);
        Assert.Equal(99, row.Sell);
        Assert.Equal(5, row.Tax);
        Assert.Equal(94, row.Net);
        Assert.Equal(71.95m, row.Profit);
        Assert.Equal(5.0, row.HomeSalesPerDay);
        Assert.Equal(9.0, row.DcSalesPerDay);
        Assert.Equal(Quality.Nq, row.Quality);
    }

    [Fact]
    public async Task Run_NqCheaperThanHq_UsesNq()
    {
        var markets = new[] { BasicMarkets()[0], M(200, Q(minDc: 4), Q(minDc: 9)), BasicMarkets()[2] };
        var row = Assert.Single((await Run(Svc(Basic(), Returning(markets), new FakeStore()))).Rows);
        Assert.Equal(2 * 4.2m + 5.25m, row.Cost);
    }

    [Fact]
    public async Task Run_MaterialWithOnlyOneQualityListed_UsesThatQuality()
    {
        var markets = new[] { BasicMarkets()[0], M(200, QualityMarket.Empty, Q(minDc: 8)), BasicMarkets()[2] };
        var row = Assert.Single((await Run(Svc(Basic(), Returning(markets), new FakeStore()))).Rows);
        Assert.Equal(22.05m, row.Cost);
    }

    [Fact]
    public async Task Run_MaterialWithNoDataCenterPrice_LeavesCostUnknown()
    {
        var markets = new[] { BasicMarkets()[0], M(200, Q(minW: 3)), BasicMarkets()[2] };
        var row = Assert.Single((await Run(Svc(Basic(), Returning(markets), new FakeStore()))).Rows);
        Assert.Null(row.Cost);
        Assert.True(row.Flags.HasFlag(RowFlags.CostUnknown));
    }

    [Fact]
    public async Task Run_CrystalIsUiCategory59_AndIsNotCountedAsBought()
    {
        var row = Assert.Single((await Run(Svc(Basic(), Returning(BasicMarkets()), new FakeStore()))).Rows);
        Assert.Equal(1, row.Ingredients);
    }

    [Fact]
    public async Task Run_NonCrystalCategory_IsCountedAsBought()
    {
        var row = Assert.Single((await Run(Svc(Basic(crystalUi: 58), Returning(BasicMarkets()), new FakeStore()))).Rows);
        Assert.Equal(2, row.Ingredients);
    }

    // Item 200 costs 100 to buy but can be crafted from item 400 (price 1) with a Blacksmith recipe of level 5.
    private static (FakeGame, ItemMarket[]) SubCraft() => (
        new FakeGame(
            [Recipe(1, 100, Cul, 10, (200, 1)), Recipe(2, 200, Bsm, 5, (400, 1))],
            [Item(100, 10), Item(200), Item(400)]),
        [M(100, Q(minW: 500)), M(200, Q(minDc: 100)), M(400, Q(minDc: 1))]);

    [Fact]
    public async Task Run_SubRecipeWithinJobLevel_IsCrafted()
    {
        var (game, markets) = SubCraft();
        var row = Assert.Single((await Run(Svc(game, Returning(markets), new FakeStore()), Req(Filter(50, 5)))).Rows);
        Assert.Equal(1.05m, row.Cost);
        Assert.Equal(2, row.Steps);
    }

    [Fact]
    public async Task Run_SubRecipeAboveJobLevel_IsNotUsed_AndItsIngredientsAreNotFetched()
    {
        var (game, markets) = SubCraft();
        var client = Returning(markets);
        var row = Assert.Single((await Run(Svc(game, client, new FakeStore()), Req(Filter(50, 4)))).Rows);
        Assert.Equal(105m, row.Cost);
        Assert.Equal(1, row.Steps);
        Assert.Equal([100u, 200u], client.Ids!.ToArray());
    }

    [Fact]
    public async Task Run_SubRecipeOfAJobNotInTheFilter_IsNotUsed()
    {
        var (game, markets) = SubCraft();
        var row = Assert.Single((await Run(Svc(game, Returning(markets), new FakeStore()), Req(Filter(50)))).Rows);
        Assert.Equal(105m, row.Cost);
    }

    [Fact]
    public async Task Cancel_RaisedByTheClient_ThrowsAndWritesNoHistory()
    {
        using var cts = new CancellationTokenSource();
        var client = new FakeClient((_, ct, _) => { cts.Cancel(); ct.ThrowIfCancellationRequested(); return Resp(BasicMarkets()); });
        var store = new FakeStore("[]");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(Svc(Basic(), client, store), ct: cts.Token));
        Assert.Equal(0, store.Writes);
        Assert.Equal("[]", store.Text);
    }

    [Fact]
    public async Task Cancel_ArrivingAfterTheClientReturned_ThrowsAndWritesNoHistory()
    {
        using var cts = new CancellationTokenSource();
        var client = new FakeClient((_, _, _) => { cts.Cancel(); return Resp(BasicMarkets()); });
        var store = new FakeStore("[]");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(Svc(Basic(), client, store), ct: cts.Token));
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public async Task Cancel_BeforeStart_FetchesNothing()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var client = Returning(BasicMarkets());
        var store = new FakeStore();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(Svc(Basic(), client, store), ct: cts.Token));
        Assert.Equal(0, client.Calls);
        Assert.Equal(0, store.Writes);
    }

    // Two roots: product 100 (fetched) and product 101 (failed), sharing material 200.
    private static FakeGame Two() => new(
        [Recipe(1, 100, Cul, 10, (200, 1)), Recipe(3, 101, Cul, 10, (200, 1))],
        [Item(100, 10), Item(101, 10), Item(200)]);

    [Fact]
    public async Task PartialFailure_KeepsRowsForFetchedItems_AndListsFailedIds()
    {
        var response = new FakeClient((_, _, _) => Resp([M(100, Q(minW: 100)), M(200, Q(minDc: 10))], 101));
        var store = new FakeStore();
        var result = await Run(Svc(Two(), response, store));
        Assert.Equal([100u], result.Rows.Select(r => r.ItemId).ToArray());
        Assert.Equal([101u], result.FailedItemIds.ToArray());
        var snaps = PriceHistory.Load(store.Text).Snapshots;
        Assert.Equal([100u], snaps.Select(s => s.ItemId).ToArray());
    }

    [Fact]
    public async Task PartialFailure_FailedMaterial_StillGivesRowWithUnknownCost()
    {
        var client = new FakeClient((_, _, _) => Resp([M(100, Q(minW: 100))], 200));
        var result = await Run(Svc(Basic(), client, new FakeStore()));
        var row = Assert.Single(result.Rows);
        Assert.Null(row.Cost);
        Assert.Equal([200u], result.FailedItemIds.ToArray());
    }

    [Fact]
    public async Task Result_CarriesCounts()
    {
        var result = await Run(Svc(Basic(), Returning(BasicMarkets()), new FakeStore()));
        Assert.Equal(3, result.ItemCount);
        Assert.Equal(1, result.RequestCount);
        Assert.Null(result.HistoryWarning);
    }

    [Fact]
    public async Task History_OneSnapshotPerItemQualityPerDay_NqAndHq()
    {
        var store = new FakeStore();
        var svc = Svc(Basic(hq: true), Returning(BasicMarkets()), store);
        await Run(svc);
        await Run(svc);
        var snaps = PriceHistory.Load(store.Text).Snapshots;
        Assert.Equal(2, snaps.Count);
        Assert.Equal(new[] { Quality.Hq, Quality.Nq }, snaps.Select(s => s.Quality).OrderBy(q => q).Reverse().ToArray());
        Assert.All(snaps, s => Assert.Equal(Today, s.Day));
        var nq = snaps.Single(s => s.Quality == Quality.Nq);
        Assert.Equal(100, nq.MinListing);
        Assert.Equal(90.0, nq.AverageSale);
        Assert.Equal(5.0, nq.SalesPerDay);
    }

    [Fact]
    public async Task History_NextDay_AddsASnapshot()
    {
        var store = new FakeStore();
        var svc = Svc(Basic(), Returning(BasicMarkets()), store);
        await Run(svc);
        await Run(svc, Req(now: Now.AddDays(1)));
        Assert.Equal(2, PriceHistory.Load(store.Text).Snapshots.Count);
    }

    [Fact]
    public async Task History_IsPrunedToThirtyDays()
    {
        var old = new PriceHistory();
        old.Record([new PriceSnapshot(Today.AddDays(-31), 100, Quality.Nq, 1, 1, 1), new PriceSnapshot(Today.AddDays(-30), 100, Quality.Nq, 1, 1, 1)]);
        var store = new FakeStore(old.Serialize());
        await Run(Svc(Basic(), Returning(BasicMarkets()), store));
        var days = PriceHistory.Load(store.Text).Snapshots.Select(s => s.Day).OrderBy(d => d).ToArray();
        Assert.Equal([Today.AddDays(-30), Today], days);
    }

    [Fact]
    public async Task History_ProvidesTheEarlierMedian_ForTheSpikeFlag()
    {
        var hist = new PriceHistory();
        hist.Record(Enumerable.Range(1, 3).Select(i => new PriceSnapshot(Today.AddDays(-i), 100, Quality.Nq, 50, 50, 5)));
        var withHistory = await Run(Svc(Basic(), Returning(BasicMarkets()), new FakeStore(hist.Serialize())));
        Assert.True(Assert.Single(withHistory.Rows).Flags.HasFlag(RowFlags.Spike));

        var without = await Run(Svc(Basic(), Returning(BasicMarkets()), new FakeStore()));
        Assert.False(Assert.Single(without.Rows).Flags.HasFlag(RowFlags.Spike));
    }

    [Fact]
    public async Task History_TooFewEarlierSnapshots_GivesNoSpike()
    {
        var hist = new PriceHistory();
        hist.Record(Enumerable.Range(1, 2).Select(i => new PriceSnapshot(Today.AddDays(-i), 100, Quality.Nq, 50, 50, 5)));
        var result = await Run(Svc(Basic(), Returning(BasicMarkets()), new FakeStore(hist.Serialize())));
        Assert.False(Assert.Single(result.Rows).Flags.HasFlag(RowFlags.Spike));
    }

    [Fact]
    public async Task History_Corrupt_IsReportedAndTheRefreshStillProducesRows()
    {
        var result = await Run(Svc(Basic(), Returning(BasicMarkets()), new FakeStore("not json")));
        Assert.NotNull(result.HistoryWarning);
        Assert.Single(result.Rows);
    }

    [Fact]
    public void PriceHistoryMinimumMatchesTheFlagMinimum()
    {
        // PriceHistory keeps a private copy of the minimum; its median is the only way to observe it.
        var min = WarningFlags.MinSnapshotsForMedian;
        PriceHistory With(int count)
        {
            var h = new PriceHistory();
            h.Record(Enumerable.Range(1, count).Select(i => new PriceSnapshot(Today.AddDays(-i), 1, Quality.Nq, 10, 10, 1)));
            return h;
        }

        Assert.Null(With(min - 1).EarlierMedian(1, Quality.Nq, Today));
        Assert.Equal(10, With(min).EarlierMedian(1, Quality.Nq, Today));
    }
}
