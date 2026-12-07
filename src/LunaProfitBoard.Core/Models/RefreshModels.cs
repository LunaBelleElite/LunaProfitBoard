namespace LunaProfitBoard.Core.Models;

/// <summary>What the caller supplies to refresh the board. The first four have no default: the caller reads them from the game.</summary>
/// <param name="Filter">Which recipes are candidates.</param>
/// <param name="WorldName">The world name used as the market query scope.</param>
/// <param name="HomeWorldId">The player's home world id.</param>
/// <param name="Now">The current time. It is also the clock for price reuse, so tests pass a fixed value.</param>
/// <param name="FetchCap">The most ids to fetch in total (items plus the ingredients and sub-parts they need; ids fresh in the cache do not count): items are kept highest recipe level first while they fit, stopping at the first that does not, but at least one is always kept. <see cref="DefaultFetchCap"/> by default, <see cref="FetchAll"/> for no cap. Below 1 counts as 1.</param>
/// <param name="ForceRefresh">True to fetch everything again instead of reusing prices fetched within <see cref="Services.MarketCache.ReuseWindow"/>.</param>
/// <param name="MaterialScope">Where materials may be bought. <see cref="MaterialScope.MyRegion"/> (default) prices them from the home data center only; <see cref="MaterialScope.AllDataCenters"/> also asks the data centers from <see cref="Services.MaterialScopes"/>. Selling prices always stay on the home world.</param>
/// <param name="HomeDataCenter">The player's data center name (the Universalis data center name); picks the extra data centers for <see cref="MaterialScope.AllDataCenters"/>. Blank counts as unknown.</param>
public sealed record RefreshRequest(
    CandidateFilter Filter,
    string WorldName,
    uint HomeWorldId,
    DateTimeOffset Now,
    int FetchCap = RefreshRequest.DefaultFetchCap,
    bool ForceRefresh = false,
    MaterialScope MaterialScope = MaterialScope.MyRegion,
    string HomeDataCenter = "")
{
    /// <summary>The default fetch cap: 100 ids, which is one request.</summary>
    public const int DefaultFetchCap = 100;

    /// <summary>A fetch cap meaning no cap.</summary>
    public const int FetchAll = int.MaxValue;
}

/// <summary>What a search will do, worked out offline before anything is fetched.</summary>
/// <param name="MatchingItems">Distinct items matching the filter.</param>
/// <param name="PricedItems">How many of those the cap lets through (the items kept, not counting their ingredients).</param>
/// <param name="ItemsToFetch">Ids the capped fetch asks Universalis for: priced items and their ingredients, less reused prices. At most the cap, except when the first item alone is bigger.</param>
/// <param name="RequestCount">Requests the capped fetch takes.</param>
/// <param name="ReusedItems">Items of the capped fetch served from recent prices.</param>
/// <param name="ItemsToFetchAll">Items fetching every match asks for, less reused prices.</param>
/// <param name="RequestCountAll">Requests fetching every match takes.</param>
/// <param name="ReusedItemsAll">Items of the fetch-everything case served from recent prices.</param>
public sealed record SearchSummary(
    int MatchingItems,
    int PricedItems,
    int ItemsToFetch,
    int RequestCount,
    int ReusedItems,
    int ItemsToFetchAll,
    int RequestCountAll,
    int ReusedItemsAll)
{
    /// <summary>True when nothing matches the filters, so no fetch is worth offering.</summary>
    public bool NothingMatches => MatchingItems == 0;

    /// <summary>True when the cap leaves some matching items unpriced.</summary>
    public bool IsCapped => PricedItems < MatchingItems;
}

/// <summary>What a refresh will do, known before anything is fetched.</summary>
/// <param name="Candidates">The recipes to evaluate and the items to price.</param>
/// <param name="ItemCount">How many items will be fetched (recent prices excluded).</param>
/// <param name="RequestCount">How many market requests that takes.</param>
/// <param name="Summary">The pre-search summary, including the fetch-everything figures.</param>
public sealed record RefreshPreparation(CandidateSet Candidates, int ItemCount, int RequestCount, SearchSummary? Summary = null);

/// <summary>What a finished refresh produced.</summary>
/// <param name="Rows">Board rows for the items that were priced.</param>
/// <param name="FailedItemIds">Requested items that did not come back with data.</param>
/// <param name="ItemCount">How many items were requested.</param>
/// <param name="RequestCount">How many market requests that took.</param>
/// <param name="HistoryWarning">A problem reading the stored price history, or null.</param>
/// <param name="ReusedItemCount">Items priced from recent prices instead of being fetched.</param>
public sealed record RefreshResult(
    IReadOnlyList<BoardRow> Rows,
    IReadOnlyList<uint> FailedItemIds,
    int ItemCount,
    int RequestCount,
    string? HistoryWarning,
    int ReusedItemCount = 0);
