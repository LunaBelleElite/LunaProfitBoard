using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Runs one refresh: pick candidates, fetch prices, work out costs, build rows, record history.</summary>
/// <param name="game">Game data.</param>
/// <param name="client">The market client.</param>
/// <param name="store">Where the price history is kept.</param>
/// <param name="cache">Recent prices to reuse; share one between services so a repeat search skips what is fresh. A private one is made when null.</param>
public sealed class RefreshService(IGameData game, IAggregatedClient client, IHistoryStore store, MarketCache? cache = null)
{
    /// <summary>The item UI category id of crystals, as seen in game by the Shopping List project.</summary>
    public const uint CrystalUiCategoryId = 59;

    private readonly MarketCache marketCache = cache ?? new MarketCache();

    /// <summary>
    /// Works out what a search will do, without fetching anything: the matches, the items under the fetch cap, and the request
    /// counts for the capped fetch and for fetching every match. Prices fetched within the reuse window are left out of the
    /// counts (unless the request forces a refresh), so they are exact, not upper bounds.
    /// </summary>
    /// <param name="request">The refresh request.</param>
    public RefreshPreparation Prepare(RefreshRequest request)
    {
        var all = CandidateSelector.Select(game, request.Filter);
        var cap = Math.Max(1, request.FetchCap);
        var capped = cap == RefreshRequest.FetchAll ? all : CandidateSelector.Select(game, request.Filter, cap, id => IsFresh(request, id));

        var extras = MaterialScopes.Extras(request.MaterialScope, request.HomeDataCenter);
        var subRecipes = extras.Count == 0 ? null : CandidateSelector.SubRecipeLookup(game, request.Filter);
        var (toFetch, requests, reused) = Count(request, capped, extras, subRecipes);
        var (toFetchAll, requestsAll, reusedAll) = ReferenceEquals(capped, all) ? (toFetch, requests, reused) : Count(request, all, extras, subRecipes);
        var priced = capped.RootRecipes.Select(r => r.ResultItemId).Distinct().Count();
        var summary = new SearchSummary(
            all.MatchingItemCount,
            priced,
            toFetch,
            requests,
            reused,
            toFetchAll,
            requestsAll,
            reusedAll);
        return new RefreshPreparation(capped, toFetch, summary.RequestCount, summary);
    }

    /// <summary>Fetches prices and builds the board. A cancelled refresh throws and writes no history.</summary>
    /// <param name="request">The refresh request.</param>
    /// <param name="progress">Receives progress after each market request, or null.</param>
    /// <param name="ct">Cancellation token.</param>
    public Task<RefreshResult> RunAsync(RefreshRequest request, IProgress<FetchProgress>? progress, CancellationToken ct)
        => RunAsync(request, Prepare(request), progress, ct);

    /// <summary>Like <see cref="RunAsync(RefreshRequest, IProgress{FetchProgress}?, CancellationToken)"/> but from a preparation the caller already made for the same request, so the game data is not scanned twice.</summary>
    /// <param name="request">The refresh request.</param>
    /// <param name="prep">The result of <see cref="Prepare"/> for this same request.</param>
    /// <param name="progress">Receives progress after each market request, or null.</param>
    /// <param name="ct">Cancellation token.</param>
    public async Task<RefreshResult> RunAsync(RefreshRequest request, RefreshPreparation prep, IProgress<FetchProgress>? progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var markets = new Dictionary<uint, ItemMarket>();
        var toFetch = ItemsToFetch(request, prep.Candidates);
        var reused = 0;
        foreach (var id in prep.Candidates.MarketItemIds)
        {
            if (!request.ForceRefresh && marketCache.TryGetFresh(request.WorldName, id, request.Now, out var cached))
            {
                markets[id] = cached;
                reused++;
            }
        }

        // The extra data centers of the material scope (none for "My region"): only the ingredient ids are asked of them.
        var extras = MaterialScopes.Extras(request.MaterialScope, request.HomeDataCenter);
        var subRecipes = CandidateSelector.SubRecipeLookup(game, request.Filter);
        var ingredientIds = extras.Count == 0 ? [] : CandidateSelector.IngredientIds(subRecipes, prep.Candidates);
        var extraMarkets = new List<Dictionary<uint, ItemMarket>>();
        var extraToFetch = new List<List<uint>>();
        foreach (var dc in extras)
        {
            var have = new Dictionary<uint, ItemMarket>();
            foreach (var id in ingredientIds)
            {
                if (!request.ForceRefresh && marketCache.TryGetFresh(dc, id, request.Now, out var cached))
                {
                    have[id] = cached;
                    reused++;
                }
            }

            extraMarkets.Add(have);
            extraToFetch.Add(ingredientIds.Where(id => !have.ContainsKey(id)).ToList());
        }

        // One progress line across every request of the search, so the window's "request n of m" keeps counting.
        var totalRequests = AggregatedClient.RequestCount(toFetch.Count) + extraToFetch.Sum(l => AggregatedClient.RequestCount(l.Count));
        var done = 0;
        var scopedProgress = extras.Count == 0 || progress is null ? progress : new OffsetProgress(progress, () => done, totalRequests);

        var failed = new List<uint>();
        if (toFetch.Count > 0)
        {
            // F2 is resolved: a world-scope query also fills the data center figures (see universalis-aggregated.md).
            var response = await client.GetAsync(toFetch, request.WorldName, request.HomeWorldId, scopedProgress, ct);
            ct.ThrowIfCancellationRequested();
            foreach (var m in response.Items.GroupBy(m => m.ItemId).Select(g => g.Last())) markets[m.ItemId] = m;
            marketCache.Store(request.WorldName, response.Items, request.Now);
            failed.AddRange(response.FailedItemIds);
            done += AggregatedClient.RequestCount(toFetch.Count);
        }

        for (var i = 0; i < extras.Count; i++)
        {
            if (extraToFetch[i].Count == 0) continue;
            // An extra scope that fails only means no cheaper price from there; the home figures still stand, so its ids are not listed as failed.
            var response = await client.GetAsync(extraToFetch[i], extras[i], request.HomeWorldId, scopedProgress, ct);
            ct.ThrowIfCancellationRequested();
            foreach (var m in response.Items.GroupBy(m => m.ItemId).Select(g => g.Last())) extraMarkets[i][m.ItemId] = m;
            marketCache.Store(extras[i], response.Items, request.Now);
            done += AggregatedClient.RequestCount(extraToFetch[i].Count);
        }

        var plan = CraftCostPlanner.Plan(
            prep.Candidates.RootRecipes,
            subRecipes,
            id => BuyCost(markets, extraMarkets, id),
            id => game.GetItem(id)?.UiCategoryId == CrystalUiCategoryId);

        var history = PriceHistory.Load(store.Read());
        var today = DateOnly.FromDateTime(request.Now.DateTime);
        var fetchedRoots = prep.Candidates.RootRecipes.Where(r => markets.ContainsKey(r.ResultItemId)).ToList();
        var rows = BoardCalculator.Build(
            fetchedRoots,
            plan,
            id => markets.GetValueOrDefault(id),
            game.GetItem,
            (id, quality) => history.EarlierMedian(id, quality, today),
            request.Now);

        history.Record(Snapshots(rows, markets, today));
        history.Prune(today);
        store.Write(history.Serialize());

        return new RefreshResult(rows, failed, prep.ItemCount, prep.RequestCount, history.LoadError, reused);
    }

    private bool IsFresh(RefreshRequest request, uint id) => IsFresh(request, request.WorldName, id);

    private bool IsFresh(RefreshRequest request, string scope, uint id) =>
        !request.ForceRefresh && marketCache.TryGetFresh(scope, id, request.Now, out _);

    // Ids to fetch, requests and reused ids over the home world and every extra data center. Each scope is chunked on its own.
    private (int Ids, int Requests, int Reused) Count(RefreshRequest request, CandidateSet set, IReadOnlyList<string> extras, Func<uint, IReadOnlyList<GameRecipe>>? subRecipes)
    {
        var ids = ItemsToFetch(request, set).Count;
        var requests = AggregatedClient.RequestCount(ids);
        var reused = set.MarketItemIds.Count - ids;
        if (extras.Count > 0)
        {
            var ingredients = CandidateSelector.IngredientIds(subRecipes!, set);
            foreach (var dc in extras)
            {
                var n = ingredients.Count(id => !IsFresh(request, dc, id));
                ids += n;
                requests += AggregatedClient.RequestCount(n);
                reused += ingredients.Count - n;
            }
        }

        return (ids, requests, reused);
    }

    // The items that need asking Universalis for: everything in the set, less what is fresh in the cache (unless forced).
    private List<uint> ItemsToFetch(RefreshRequest request, CandidateSet set) =>
        set.MarketItemIds
            .Where(id => !IsFresh(request, id))
            .ToList();

    // The cheapest unit listing (NQ or HQ) over the home data center and every extra data center, with the buyer's tax.
    private static decimal? BuyCost(Dictionary<uint, ItemMarket> markets, List<Dictionary<uint, ItemMarket>> extraMarkets, uint itemId)
    {
        long? cheapest = null;
        if (markets.TryGetValue(itemId, out var home)) cheapest = Cheapest(cheapest, home);
        foreach (var extra in extraMarkets)
        {
            if (extra.TryGetValue(itemId, out var m)) cheapest = Cheapest(cheapest, m);
        }

        return cheapest is null ? null : SaleMath.BuyUnitCost(cheapest.Value);
    }

    private static long? Cheapest(long? best, ItemMarket m)
    {
        foreach (var listing in new[] { m.Nq.MinListing.DataCenter, m.Hq.MinListing.DataCenter })
        {
            if (listing is { } v && (best is null || v < best)) best = v;
        }

        return best;
    }

    // Reports the whole search's progress: this call's own reports are shifted by the requests already done and given the search-wide total.
    private sealed class OffsetProgress(IProgress<FetchProgress> inner, Func<int> doneBefore, int total) : IProgress<FetchProgress>
    {
        public void Report(FetchProgress value) => inner.Report(new FetchProgress(doneBefore() + value.RequestsDone, total));
    }

    private static IEnumerable<PriceSnapshot> Snapshots(IReadOnlyList<BoardRow> rows, Dictionary<uint, ItemMarket> markets, DateOnly today)
    {
        foreach (var row in rows)
        {
            var figures = markets[row.ItemId].For(row.Quality);
            yield return new PriceSnapshot(today, row.ItemId, row.Quality,
                figures.MinListing.World, figures.AverageSale.World, figures.SalesPerDay.World);
        }
    }
}
