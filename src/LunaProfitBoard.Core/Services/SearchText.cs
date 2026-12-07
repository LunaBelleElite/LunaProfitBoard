using System.Globalization;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>The wording the board window shows around a search.</summary>
public static class SearchText
{
    /// <summary>Shown in place of the summary while it is being worked out.</summary>
    public const string Counting = "Counting...";

    /// <summary>Shown when no item matches the filters.</summary>
    public const string NothingMatches = "Nothing matches these filters. Try widening them.";

    /// <summary>The label of the material scope dropdown.</summary>
    public const string BuyMaterialsFrom = "Buy materials from";

    /// <summary>The dropdown entry for a material scope.</summary>
    /// <param name="scope">The scope.</param>
    public static string MaterialScopeLabel(MaterialScope scope)
        => scope == MaterialScope.AllDataCenters ? "All data centers" : "My region";

    /// <summary>The hover text for a material scope; the all-data-centers one names the data centers added for the player's own.</summary>
    /// <param name="scope">The scope.</param>
    /// <param name="homeDataCenter">The player's data center name.</param>
    public static string MaterialScopeTooltip(MaterialScope scope, string? homeDataCenter)
    {
        if (scope != MaterialScope.AllDataCenters)
            return "Cheapest listing in your own data center.";
        var names = MaterialScopes.ExtraDataCenters(homeDataCenter);
        return "Also checks the data centers you can travel to (needs Data Center Travel): "
            + (names.Count == 0 ? "none for your data center" : string.Join(", ", names)) + ".";
    }

    /// <summary>The home world line at the top of the window.</summary>
    /// <param name="home">The home world, or null when not logged in.</param>
    public static string WorldLine(WorldInfo? home)
        => home is null ? "World: not detected, log in to a character" : "World: " + home.Name;

    /// <summary>What a normal search will do, from the offline summary.</summary>
    /// <param name="summary">The summary for the current controls.</param>
    public static string SummaryLine(SearchSummary summary)
    {
        if (summary.NothingMatches)
            return NothingMatches;

        var what = summary.IsCapped
            ? $"the top {N(summary.PricedItems)} of {N(summary.MatchingItems)} matching {Items(summary.MatchingItems)}"
            : summary.MatchingItems == 1 ? "the 1 matching item" : $"all {N(summary.MatchingItems)} matching items";
        var fetch = summary.ItemsToFetch == 0
            ? "nothing new to fetch"
            : $"{N(summary.ItemsToFetch)} ids, {N(summary.RequestCount)} {Requests(summary.RequestCount)}";
        var text = $"Will price {what} ({fetch}).";
        if (summary.ReusedItems > 0)
            text += $" {N(summary.ReusedItems)} {Items(summary.ReusedItems)} reused from the last 15 minutes.";
        return text;
    }

    /// <summary>The label of the button that fetches every match.</summary>
    /// <param name="summary">The summary for the current controls.</param>
    public static string FetchAllLabel(SearchSummary summary)
        => $"Fetch all {N(summary.MatchingItems)} ({N(summary.RequestCountAll)} {Requests(summary.RequestCountAll)})...";

    /// <summary>The question asked before fetching every match.</summary>
    /// <param name="summary">The summary for the current controls.</param>
    public static string FetchAllConfirm(SearchSummary summary)
        => $"Fetch all {N(summary.MatchingItems)} matching items? This asks Universalis for {N(summary.ItemsToFetchAll)} ids in {N(summary.RequestCountAll)} {Requests(summary.RequestCountAll)}, and takes longer the more there are.";

    /// <summary>What the progress line says while prices are being fetched.</summary>
    /// <param name="requestsDone">Requests finished.</param>
    /// <param name="requestCount">Requests in all.</param>
    public static string ProgressText(int requestsDone, int requestCount)
        => requestCount <= 0 ? "Fetching prices..." : $"Fetching prices... request {Math.Min(requestsDone + 1, requestCount)} of {requestCount}";

    /// <summary>The line above the table.</summary>
    /// <param name="shown">Rows in the table.</param>
    /// <param name="total">Priced rows before the top cut.</param>
    public static string ShownLine(int shown, int total)
        => total <= 0 ? "No priced items to show."
         : total == 1 ? "Showing 1 priced item"
         : shown >= total ? $"Showing all {N(total)} priced items"
         : $"Showing top {N(shown)} of {N(total)} priced items";

    private static string N(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private static string Items(int count) => count == 1 ? "item" : "items";

    private static string Requests(int count) => count == 1 ? "request" : "requests";
}
