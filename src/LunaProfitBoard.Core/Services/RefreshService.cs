using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Runs one refresh: pick candidates, fetch prices, work out costs, build rows, record history.</summary>
/// <param name="game">Game data.</param>
/// <param name="client">The market client.</param>
/// <param name="store">Where the price history is kept.</param>
/// <param name="cache">Recent prices to reuse; share one between services so a repeat search skips what is fresh. A private one is made when null.</param>
/// <param name="listings">The listings client; null keeps today's single-unit material pricing, exactly.</param>
/// <param name="listingCache">Recent listings to reuse, shared the same way as <paramref name="cache"/>. A private one is made when null.</param>
public sealed class RefreshService(IGameData game, IAggregatedClient client, IHistoryStore store, MarketCache? cache = null, IListingsClient? listings = null, ListingCache? listingCache = null)
{
    /// <summary>The item UI category id of crystals, as seen in game by the Shopping List project.</summary>
    public const uint CrystalUiCategoryId = 59;

    private readonly MarketCache marketCache = cache ?? new MarketCache();
    private readonly IListingsClient? listingsClient = listings;
    private readonly ListingCache listingStore = listingCache ?? new ListingCache();

    /// <summary>
    /// Works out what a search will do, without fetching anything: the matches, the items under the fetch cap, and the request
    /// counts for the capped fetch and for fetching every match. Prices fetched within the reuse window are left out of the
    /// counts (unless the request forces a refresh), so they are exact, not upper bounds. With a sales minimum the selling-price
    /// counts stay exact, but the totals count the materials of every kept item, as if all of them passed: upper bounds.
    /// </summary>
    /// <param name="request">The refresh request.</param>
    public RefreshPreparation Prepare(RefreshRequest request)
    {
        var all = CandidateSelector.Select(game, request.Filter);
        var cap = Math.Max(1, request.FetchCap);
        var capped = cap == RefreshRequest.FetchAll ? all : CandidateSelector.Select(game, request.Filter, cap, id => IsFresh(request, id));

        var extras = MaterialScopes.Extras(request.MaterialScope, request.HomeDataCenter);
        var subRecipes = extras.Count == 0 && listingsClient is null && request.MinSalesPerDay is null ? null : CandidateSelector.SubRecipeLookup(game, request.Filter);
        if (request.MinSalesPerDay is { } minSales) return PrepareSalesFirst(request, all, capped, extras, subRecipes!, minSales);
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
        if (request.MinSalesPerDay is { } minSales) return await RunSalesFirstAsync(request, prep, minSales, progress, ct);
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
        var ingredientIds = extras.Count == 0 && listingsClient is null ? [] : CandidateSelector.IngredientIds(subRecipes, prep.Candidates);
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

        // Listings (only with a listings client): the home scope, then each extra data center, each reusing what the cache holds fresh.
        var homeListings = new Dictionary<uint, IReadOnlyList<MaterialListing>>();
        var homeListingsFailed = new HashSet<uint>();
        var homeListingsToFetch = new List<uint>();
        var extraListings = new List<Dictionary<uint, IReadOnlyList<MaterialListing>>>();
        var extraListingsToFetch = new List<List<uint>>();
        string homeScopeName = "";
        if (listingsClient is not null)
        {
            var homeKey = HomeListingKey(request);
            foreach (var id in ingredientIds)
            {
                if (!request.ForceRefresh && listingStore.TryGetFresh(homeKey, id, request.Now, out var cached))
                {
                    homeListings[id] = cached.Listings;
                    reused++;
                }
                else
                {
                    homeListingsToFetch.Add(id);
                }
            }

            // The name is only needed to ask; resolving it is the one data-centers request, not counted (it is cached for hours by the client).
            if (homeListingsToFetch.Count > 0)
            {
                homeScopeName = await HomeScopeNameAsync(listingsClient, request, ct);
                ct.ThrowIfCancellationRequested();
            }

            foreach (var dc in extras)
            {
                var have = new Dictionary<uint, IReadOnlyList<MaterialListing>>();
                var need = new List<uint>();
                foreach (var id in ingredientIds)
                {
                    if (!request.ForceRefresh && listingStore.TryGetFresh(dc, id, request.Now, out var cached))
                    {
                        have[id] = cached.Listings;
                        reused++;
                    }
                    else
                    {
                        need.Add(id);
                    }
                }

                extraListings.Add(have);
                extraListingsToFetch.Add(need);
            }
        }

        // One progress line across every request of the search, so the window's "request n of m" keeps counting.
        var homeListingRequests = homeScopeName.Length == 0 ? 0 : ListingsClient.RequestCount(homeListingsToFetch.Count);
        var totalRequests = AggregatedClient.RequestCount(toFetch.Count)
            + extraToFetch.Sum(l => AggregatedClient.RequestCount(l.Count))
            + homeListingRequests
            + extraListingsToFetch.Sum(l => ListingsClient.RequestCount(l.Count));
        var done = 0;
        var scopedProgress = (extras.Count == 0 && listingsClient is null) || progress is null ? progress : new OffsetProgress(progress, () => done, totalRequests);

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

        if (listingsClient is not null)
        {
            if (homeListingsToFetch.Count > 0)
            {
                if (homeScopeName.Length == 0)
                {
                    // No data center name to ask: these ids are priced by the unit price instead, flagged.
                    homeListingsFailed.UnionWith(homeListingsToFetch);
                }
                else
                {
                    var response = await listingsClient.GetAsync(homeListingsToFetch, homeScopeName, scopedProgress, ct);
                    ct.ThrowIfCancellationRequested();
                    foreach (var m in response.Items.GroupBy(m => m.ItemId).Select(g => g.Last())) homeListings[m.ItemId] = m.Listings;
                    listingStore.Store(HomeListingKey(request), response.Items, request.Now);
                    homeListingsFailed.UnionWith(response.FailedItemIds);
                    done += ListingsClient.RequestCount(homeListingsToFetch.Count);
                }
            }

            for (var i = 0; i < extras.Count; i++)
            {
                if (extraListingsToFetch[i].Count == 0) continue;
                // An extra scope that fails only leaves its listings out; the home ladder still stands.
                var response = await listingsClient.GetAsync(extraListingsToFetch[i], extras[i], scopedProgress, ct);
                ct.ThrowIfCancellationRequested();
                foreach (var m in response.Items.GroupBy(m => m.ItemId).Select(g => g.Last())) extraListings[i][m.ItemId] = m.Listings;
                listingStore.Store(extras[i], response.Items, request.Now);
                done += ListingsClient.RequestCount(extraListingsToFetch[i].Count);
            }
        }

        Func<uint, bool> isCrystal = id => game.GetItem(id)?.UiCategoryId == CrystalUiCategoryId;
        var plan = listingsClient is null
            ? CraftCostPlanner.Plan(prep.Candidates.RootRecipes, subRecipes, id => BuyCost(markets, extraMarkets, id), isCrystal)
            : CraftCostPlanner.Plan(
                prep.Candidates.RootRecipes,
                subRecipes,
                (id, quantity) => ListingQuote(markets, extraMarkets, homeListings, homeListingsFailed, extraListings, id, quantity),
                isCrystal);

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

    // Prepare with a sales minimum: the same capped and all-items sets (the cap rule is unchanged), counted sales first.
    private RefreshPreparation PrepareSalesFirst(RefreshRequest request, CandidateSet all, CandidateSet capped, IReadOnlyList<string> extras, Func<uint, IReadOnlyList<GameRecipe>> subRecipes, double minSales)
    {
        var c = CountSalesFirst(request, capped, extras, subRecipes);
        var a = ReferenceEquals(capped, all) ? c : CountSalesFirst(request, all, extras, subRecipes);
        var priced = capped.RootRecipes.Select(r => r.ResultItemId).Distinct().Count();
        var summary = new SearchSummary(
            all.MatchingItemCount,
            priced,
            c.Ids,
            c.Requests,
            c.Reused,
            a.Ids,
            a.Requests,
            a.Reused,
            SalesFirst: true,
            MinSalesPerDay: minSales,
            SellItemsToFetch: c.SellIds,
            SellRequestCount: c.SellRequests,
            SellItemsToFetchAll: a.SellIds,
            SellRequestCountAll: a.SellRequests);
        return new RefreshPreparation(capped, c.Ids, c.Requests, summary);
    }

    // Sales first: the root items' selling prices (exact), then the home materials chunked on their own, then extras and listings
    // as Count does. The material figures assume every root passes, so the totals are upper bounds.
    private (int SellIds, int SellRequests, int Ids, int Requests, int Reused) CountSalesFirst(RefreshRequest request, CandidateSet set, IReadOnlyList<string> extras, Func<uint, IReadOnlyList<GameRecipe>> subRecipes)
    {
        var rootIds = set.RootRecipes.Select(r => r.ResultItemId).ToHashSet();
        var sellIds = rootIds.Count(id => !IsFresh(request, id));
        var sellRequests = AggregatedClient.RequestCount(sellIds);
        var ids = sellIds;
        var requests = sellRequests;
        var reused = rootIds.Count - sellIds;

        var ingredients = CandidateSelector.IngredientIds(subRecipes, set);
        var homeMaterials = ingredients.Where(id => !rootIds.Contains(id)).ToList();
        var homeToFetch = homeMaterials.Count(id => !IsFresh(request, id));
        ids += homeToFetch;
        requests += AggregatedClient.RequestCount(homeToFetch);
        reused += homeMaterials.Count - homeToFetch;

        foreach (var dc in extras)
        {
            var n = ingredients.Count(id => !IsFresh(request, dc, id));
            ids += n;
            requests += AggregatedClient.RequestCount(n);
            reused += ingredients.Count - n;
        }

        if (listingsClient is not null)
        {
            foreach (var scope in new[] { HomeListingKey(request) }.Concat(extras))
            {
                var n = ingredients.Count(id => request.ForceRefresh || !listingStore.TryGetFresh(scope, id, request.Now, out _));
                ids += n;
                requests += ListingsClient.RequestCount(n);
                reused += ingredients.Count - n;
            }
        }

        return (sellIds, sellRequests, ids, requests, reused);
    }

    // RunAsync with a sales minimum. The selling prices of the root items come first; the items that do not sell enough are
    // dropped; only then are materials (home, extra scopes, listings) fetched, for the items left. Counts in the result are
    // what really happened. A cancel anywhere throws before the history is written.
    private async Task<RefreshResult> RunSalesFirstAsync(RefreshRequest request, RefreshPreparation prep, double minSales, IProgress<FetchProgress>? progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var markets = new Dictionary<uint, ItemMarket>();
        var reused = 0;
        var sent = 0;
        var requestsMade = 0;
        var failed = new List<uint>();

        // The progress total starts at the preparation's upper bound and drops to the exact count after the cut.
        var done = 0;
        var total = prep.RequestCount;
        var scopedProgress = progress is null ? null : new OffsetProgress(progress, () => done, () => total);

        // 1. Selling prices: the root items only, less what is fresh.
        var rootIds = prep.Candidates.RootRecipes.Select(r => r.ResultItemId).Distinct().ToList();
        var sellToFetch = new List<uint>();
        foreach (var id in rootIds)
        {
            if (!request.ForceRefresh && marketCache.TryGetFresh(request.WorldName, id, request.Now, out var cached))
            {
                markets[id] = cached;
                reused++;
            }
            else
            {
                sellToFetch.Add(id);
            }
        }

        if (sellToFetch.Count > 0)
        {
            var response = await client.GetAsync(sellToFetch, request.WorldName, request.HomeWorldId, scopedProgress, ct);
            ct.ThrowIfCancellationRequested();
            foreach (var m in response.Items.GroupBy(m => m.ItemId).Select(g => g.Last())) markets[m.ItemId] = m;
            marketCache.Store(request.WorldName, response.Items, request.Now);
            failed.AddRange(response.FailedItemIds);
            sent += sellToFetch.Count;
            done += AggregatedClient.RequestCount(sellToFetch.Count);
            requestsMade += AggregatedClient.RequestCount(sellToFetch.Count);
        }

        // 2. The cut: an item stays when its NQ sales, or its HQ sales when it can be HQ, meet the minimum as shown.
        var surviving = new HashSet<uint>();
        var dropped = new List<(uint Id, GameItem? Item)>();
        foreach (var id in rootIds)
        {
            if (!markets.TryGetValue(id, out var market)) continue;
            var item = game.GetItem(id);
            if (item is not null && MinimumFilter.ItemPasses(market, item.CanBeHq, minSales)) surviving.Add(id);
            else dropped.Add((id, item));
        }

        var survivorRoots = prep.Candidates.RootRecipes.Where(r => surviving.Contains(r.ResultItemId)).ToList();
        var survivorSet = new CandidateSet(survivorRoots, prep.Candidates.MarketItemIds, prep.Candidates.MatchingItemCount);
        var subRecipes = CandidateSelector.SubRecipeLookup(game, request.Filter);
        var ingredientIds = CandidateSelector.IngredientIds(subRecipes, survivorSet);

        // 3. Home materials: never a root id again (it was asked for in step 1, whether it came back or failed).
        var rootSet = rootIds.ToHashSet();
        var homeToFetch = new List<uint>();
        foreach (var id in ingredientIds)
        {
            if (rootSet.Contains(id)) continue;
            if (!request.ForceRefresh && marketCache.TryGetFresh(request.WorldName, id, request.Now, out var cached))
            {
                markets[id] = cached;
                reused++;
            }
            else
            {
                homeToFetch.Add(id);
            }
        }

        var extras = MaterialScopes.Extras(request.MaterialScope, request.HomeDataCenter);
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

        var homeListings = new Dictionary<uint, IReadOnlyList<MaterialListing>>();
        var homeListingsFailed = new HashSet<uint>();
        var homeListingsToFetch = new List<uint>();
        var extraListings = new List<Dictionary<uint, IReadOnlyList<MaterialListing>>>();
        var extraListingsToFetch = new List<List<uint>>();
        string homeScopeName = "";
        if (listingsClient is not null)
        {
            var homeKey = HomeListingKey(request);
            foreach (var id in ingredientIds)
            {
                if (!request.ForceRefresh && listingStore.TryGetFresh(homeKey, id, request.Now, out var cached))
                {
                    homeListings[id] = cached.Listings;
                    reused++;
                }
                else
                {
                    homeListingsToFetch.Add(id);
                }
            }

            if (homeListingsToFetch.Count > 0)
            {
                homeScopeName = await HomeScopeNameAsync(listingsClient, request, ct);
                ct.ThrowIfCancellationRequested();
            }

            foreach (var dc in extras)
            {
                var have = new Dictionary<uint, IReadOnlyList<MaterialListing>>();
                var need = new List<uint>();
                foreach (var id in ingredientIds)
                {
                    if (!request.ForceRefresh && listingStore.TryGetFresh(dc, id, request.Now, out var cached))
                    {
                        have[id] = cached.Listings;
                        reused++;
                    }
                    else
                    {
                        need.Add(id);
                    }
                }

                extraListings.Add(have);
                extraListingsToFetch.Add(need);
            }
        }

        // The exact requests left; the total only ever drops, and the window hears the new total at once.
        var homeListingRequests = homeScopeName.Length == 0 ? 0 : ListingsClient.RequestCount(homeListingsToFetch.Count);
        var remaining = AggregatedClient.RequestCount(homeToFetch.Count)
            + extraToFetch.Sum(l => AggregatedClient.RequestCount(l.Count))
            + homeListingRequests
            + extraListingsToFetch.Sum(l => ListingsClient.RequestCount(l.Count));
        total = Math.Min(total, done + remaining);
        progress?.Report(new FetchProgress(done, total));

        if (homeToFetch.Count > 0)
        {
            var response = await client.GetAsync(homeToFetch, request.WorldName, request.HomeWorldId, scopedProgress, ct);
            ct.ThrowIfCancellationRequested();
            foreach (var m in response.Items.GroupBy(m => m.ItemId).Select(g => g.Last())) markets[m.ItemId] = m;
            marketCache.Store(request.WorldName, response.Items, request.Now);
            failed.AddRange(response.FailedItemIds);
            sent += homeToFetch.Count;
            done += AggregatedClient.RequestCount(homeToFetch.Count);
            requestsMade += AggregatedClient.RequestCount(homeToFetch.Count);
        }

        for (var i = 0; i < extras.Count; i++)
        {
            if (extraToFetch[i].Count == 0) continue;
            var response = await client.GetAsync(extraToFetch[i], extras[i], request.HomeWorldId, scopedProgress, ct);
            ct.ThrowIfCancellationRequested();
            foreach (var m in response.Items.GroupBy(m => m.ItemId).Select(g => g.Last())) extraMarkets[i][m.ItemId] = m;
            marketCache.Store(extras[i], response.Items, request.Now);
            sent += extraToFetch[i].Count;
            done += AggregatedClient.RequestCount(extraToFetch[i].Count);
            requestsMade += AggregatedClient.RequestCount(extraToFetch[i].Count);
        }

        if (listingsClient is not null)
        {
            if (homeListingsToFetch.Count > 0)
            {
                if (homeScopeName.Length == 0)
                {
                    homeListingsFailed.UnionWith(homeListingsToFetch);
                }
                else
                {
                    var response = await listingsClient.GetAsync(homeListingsToFetch, homeScopeName, scopedProgress, ct);
                    ct.ThrowIfCancellationRequested();
                    foreach (var m in response.Items.GroupBy(m => m.ItemId).Select(g => g.Last())) homeListings[m.ItemId] = m.Listings;
                    listingStore.Store(HomeListingKey(request), response.Items, request.Now);
                    homeListingsFailed.UnionWith(response.FailedItemIds);
                    sent += homeListingsToFetch.Count;
                    done += ListingsClient.RequestCount(homeListingsToFetch.Count);
                    requestsMade += ListingsClient.RequestCount(homeListingsToFetch.Count);
                }
            }

            for (var i = 0; i < extras.Count; i++)
            {
                if (extraListingsToFetch[i].Count == 0) continue;
                var response = await listingsClient.GetAsync(extraListingsToFetch[i], extras[i], scopedProgress, ct);
                ct.ThrowIfCancellationRequested();
                foreach (var m in response.Items.GroupBy(m => m.ItemId).Select(g => g.Last())) extraListings[i][m.ItemId] = m.Listings;
                listingStore.Store(extras[i], response.Items, request.Now);
                sent += extraListingsToFetch[i].Count;
                done += ListingsClient.RequestCount(extraListingsToFetch[i].Count);
                requestsMade += ListingsClient.RequestCount(extraListingsToFetch[i].Count);
            }
        }

        Func<uint, bool> isCrystal = id => game.GetItem(id)?.UiCategoryId == CrystalUiCategoryId;
        var plan = listingsClient is null
            ? CraftCostPlanner.Plan(survivorRoots, subRecipes, id => BuyCost(markets, extraMarkets, id), isCrystal)
            : CraftCostPlanner.Plan(
                survivorRoots,
                subRecipes,
                (id, quantity) => ListingQuote(markets, extraMarkets, homeListings, homeListingsFailed, extraListings, id, quantity),
                isCrystal);

        var history = PriceHistory.Load(store.Read());
        var today = DateOnly.FromDateTime(request.Now.DateTime);
        var rows = BoardCalculator.Build(
            survivorRoots,
            plan,
            id => markets.GetValueOrDefault(id),
            game.GetItem,
            (id, quality) => history.EarlierMedian(id, quality, today),
            request.Now);

        // Dropped items were really priced, so their figures still feed the history (NQ, plus HQ when the item can be HQ).
        history.Record(Snapshots(rows, markets, today).Concat(DroppedSnapshots(dropped, markets, today)));
        history.Prune(today);
        store.Write(history.Serialize());

        return new RefreshResult(rows, failed, sent, requestsMade, history.LoadError, reused, dropped.Count, request.MinSalesPerDay);
    }

    private static IEnumerable<PriceSnapshot> DroppedSnapshots(List<(uint Id, GameItem? Item)> dropped, Dictionary<uint, ItemMarket> markets, DateOnly today)
    {
        foreach (var (id, item) in dropped)
        {
            if (item is null) continue;
            foreach (var quality in item.CanBeHq ? new[] { Quality.Nq, Quality.Hq } : [Quality.Nq])
            {
                var figures = markets[id].For(quality);
                yield return new PriceSnapshot(today, id, quality, figures.MinListing.World, figures.AverageSale.World, figures.SalesPerDay.World);
            }
        }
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
        if (extras.Count > 0 || listingsClient is not null)
        {
            var ingredients = CandidateSelector.IngredientIds(subRecipes!, set);
            foreach (var dc in extras)
            {
                var n = ingredients.Count(id => !IsFresh(request, dc, id));
                ids += n;
                requests += AggregatedClient.RequestCount(n);
                reused += ingredients.Count - n;
            }

            if (listingsClient is not null)
            {
                // Listings: the home scope (keyed by world name, as the data center name is only resolved when running), then each extra.
                foreach (var scope in new[] { HomeListingKey(request) }.Concat(extras))
                {
                    var n = ingredients.Count(id => request.ForceRefresh || !listingStore.TryGetFresh(scope, id, request.Now, out _));
                    ids += n;
                    requests += ListingsClient.RequestCount(n);
                    reused += ingredients.Count - n;
                }
            }
        }

        return (ids, requests, reused);
    }

    // The home scope's key in the listing cache. The data center name is resolved only when running, so this is keyed by the world.
    private static string HomeListingKey(RefreshRequest request) => "home:" + request.WorldName;

    // The data center to ask for home listings: the one holding the home world, else the request's own name, else none (blank).
    private static async Task<string> HomeScopeNameAsync(IListingsClient client, RefreshRequest request, CancellationToken ct)
    {
        try
        {
            var dcs = await client.GetDataCentersAsync(ct);
            var found = dcs.FirstOrDefault(d => d.WorldIds.Contains(request.HomeWorldId));
            if (found is not null && !string.IsNullOrWhiteSpace(found.Name)) return found.Name;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // Fall through to the request's own data center name.
        }

        return request.HomeDataCenter?.Trim() ?? "";
    }

    // The quote for a quantity: priced from the pooled ladder of every scope that answered, else the unit price, noted.
    private static BuyQuote? ListingQuote(
        Dictionary<uint, ItemMarket> markets,
        List<Dictionary<uint, ItemMarket>> extraMarkets,
        Dictionary<uint, IReadOnlyList<MaterialListing>> homeListings,
        HashSet<uint> homeListingsFailed,
        List<Dictionary<uint, IReadOnlyList<MaterialListing>>> extraListings,
        uint itemId,
        int quantity)
    {
        if (!homeListingsFailed.Contains(itemId))
        {
            var ladder = new List<MaterialListing>();
            if (homeListings.TryGetValue(itemId, out var home)) ladder.AddRange(home);
            foreach (var extra in extraListings)
            {
                if (extra.TryGetValue(itemId, out var l)) ladder.AddRange(l);
            }

            if (ListingPricer.Quote(ladder, quantity) is { } quote) return quote;
        }

        return BuyCost(markets, extraMarkets, itemId) is { } price ? new BuyQuote(price, BuyNote.UnitPriceFallback) : null;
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
    // The total is read at each report, so the sales-first path can lower it after the cut; a fixed total keeps today's behaviour.
    private sealed class OffsetProgress(IProgress<FetchProgress> inner, Func<int> doneBefore, Func<int> total) : IProgress<FetchProgress>
    {
        public OffsetProgress(IProgress<FetchProgress> inner, Func<int> doneBefore, int total) : this(inner, doneBefore, () => total)
        {
        }

        public void Report(FetchProgress value) => inner.Report(new FetchProgress(doneBefore() + value.RequestsDone, total()));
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
