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
            return "Listings in your own data center, enough for one craft.";
        var names = MaterialScopes.ExtraDataCenters(homeDataCenter);
        return "Also checks the data centers you can travel to (needs Data Center Travel): "
            + (names.Count == 0 ? "none for your data center" : string.Join(", ", names)) + ".";
    }

    /// <summary>Hover text of the closed category dropdown.</summary>
    public const string CategoryTooltip = "Which market board category to search. " + AnyCategoryText;

    private const string AnyCategoryText = "Any category searches every craftable item that can be sold on the market board.";

    /// <summary>Hover text of the closed job dropdown.</summary>
    public const string JobTooltip = "Only recipes for this job, at every level. Parts are crafted only with recipes your character can craft now (any job); the rest are bought. Any job allows every job, which can make the search much bigger.";

    /// <summary>Hover text of the "Any job" entry.</summary>
    public const string AnyJobTooltip = "Recipes for every crafting job. Parts are crafted only with recipes your character can craft now. This can make the search much bigger.";

    /// <summary>A Job dropdown entry: the job name, with the character's level when known.</summary>
    /// <param name="job">The job name.</param>
    /// <param name="player">The character's crafting reading, or null when none is loaded.</param>
    public static string JobChoiceLabel(string job, PlayerCrafting? player)
        => player is not null && player.LevelByJob.TryGetValue(job, out var level) ? $"{job} (Lv {N(level)})" : job;

    /// <summary>Hover text of the show-top dropdown.</summary>
    public const string ShowTopTooltip = "How many rows the table shows, from the top of the current sort. It does not change what is searched.";

    /// <summary>Hover text of the "+ Add filter" button.</summary>
    public const string AddFilterTooltip = "Add another filter: a recipe level range, part of the item name, a minimum for sales a day, profit or margin, hiding master-book or expert recipes, hiding books you do not own, only what you can craft now, or ignoring recent prices.";

    /// <summary>Hover text of the x that removes an added filter.</summary>
    public const string RemoveFilterTooltip = "Remove this filter and clear what you typed.";

    /// <summary>Hover text of the fetch-all button.</summary>
    public const string FetchAllTooltip = "Price every matching item, not just the top ones. You are asked to confirm first, since it can take many requests.";

    /// <summary>Hover text of the Copy Teamcraft link button.</summary>
    public const string CopyTeamcraftTooltip = "Copies a Teamcraft list link with the ticked items, using each row's Crafts amount. Only the ticked items go in, not their materials.";

    /// <summary>Hover text of the Untick all button.</summary>
    public const string UntickAllTooltip = "Clears every tick.";

    /// <summary>The label before the first sort level's dropdown.</summary>
    public const string SortByLabel = "Sort by";

    /// <summary>The label before each later sort level's dropdown.</summary>
    public const string ThenByLabel = "then by";

    /// <summary>The sort level dropdown entry (and preview) for no sorting at that level.</summary>
    public const string NoSortLevel = "(none)";

    /// <summary>Hover text of the "Sort by" dropdown.</summary>
    public const string SortByTooltip = "The column the table is sorted by first. Clicking another column's header sets this and clears the then-by columns; clicking this column's header flips its direction.";

    /// <summary>Hover text of a "then by" dropdown.</summary>
    public const string ThenByTooltip = "Orders rows that are equal in every column before this one. (none) adds no more sorting. Rows with no value in this column go last.";

    /// <summary>Hover text of a sort level's direction arrow.</summary>
    /// <param name="descending">The level's current direction.</param>
    public static string SortDirectionTooltip(bool descending) => descending
        ? "Highest first, or Z to A for names. Click for lowest first."
        : "Lowest first, or A to Z for names. Click for highest first.";

    /// <summary>
    /// Hover text of a sort level's dropdown: the chosen column's full name on its own line (the dropdown may be too narrow to
    /// show it), then what the level does.
    /// </summary>
    /// <param name="level">0 for "Sort by", 1 to 3 for "then by".</param>
    /// <param name="column">The level's column, or null for "(none)".</param>
    public static string SortLevelTooltip(int level, BoardColumn? column)
    {
        var what = level == 0 ? SortByTooltip : ThenByTooltip;
        return column is { } c ? RowFormat.Header(c) + "\n" + what : what;
    }

    private static string ReuseMinutes => N((int)MarketCache.ReuseWindow.TotalMinutes);

    /// <summary>Hover text of the Search prices button.</summary>
    /// <param name="fetchCap">The most ids a normal search fetches (materials included; recently fetched ones do not count).</param>
    public static string SearchButtonTooltip(int fetchCap)
        => $"Gets current prices from Universalis for the matching items and their materials. Up to {N(fetchCap)} prices per search, materials included, highest recipe level first; prices fetched in the last {ReuseMinutes} minutes are reused and do not count.";

    private const string BeforeTheLimit = "They are left out before choosing what to price, so the price limit is not spent on them.";

    /// <summary>Hover text of an optional filter, in the add menu and on its row.</summary>
    /// <param name="filter">The filter.</param>
    public static string FilterTooltip(OptionalFilter filter) => filter switch
    {
        OptionalFilter.LevelRange => "Only recipes whose level is between these two numbers, both included.",
        OptionalFilter.NameContains => "Only items whose name contains this text. Capital letters do not matter.",
        OptionalFilter.HideMasterBook => "Leaves out recipes that need a master recipe book. " + BeforeTheLimit,
        OptionalFilter.HideExpert => "Leaves out expert recipes. " + BeforeTheLimit,
        OptionalFilter.HideBookNotOwned => "Leaves out recipes that need a master recipe book this character does not have. " + BeforeTheLimit,
        OptionalFilter.OnlyCanCraft => "Only recipes this character can craft now: the job level is high enough, any master recipe book is owned, and the recipe is in the recipe list. " + BeforeTheLimit,
        OptionalFilter.MinSalesPerDay => "Only rows that sell at least this many a day on your home world, for their quality. Items below it are dropped as soon as their selling prices arrive, so their materials are never fetched. A row with no sales figure is left out.",
        OptionalFilter.MinProfit => "Only rows whose Profit is at least this many gil. A row whose cost is unknown is left out. Profit is only known after the materials are priced, so this does not make the search smaller.",
        OptionalFilter.MinMargin => "Only rows whose Margin % is at least this. A row whose cost is unknown is left out. Margin is only known after the materials are priced, so this does not make the search smaller.",
        OptionalFilter.ForceRefresh => $"Fetches every price fresh instead of reusing prices from the last {ReuseMinutes} minutes. This can mean more requests to Universalis.",
        _ => "",
    };

    /// <summary>Hover text of one category dropdown entry: what "Any category" covers, the market categories a preset searches, or the one category.</summary>
    /// <param name="choice">The entry, from <see cref="SearchBuilder.CategoryChoices"/>.</param>
    /// <param name="available">The categories the game data offers.</param>
    public static string CategoryChoiceTooltip(CategoryChoice choice, IReadOnlyList<CategoryOption> available)
    {
        if (choice.Key == SearchBuilder.AnyCategoryKey)
            return "Every craftable item that can be sold on the market board.";
        if (choice.Key.StartsWith(SearchBuilder.PresetPrefix, StringComparison.Ordinal)
            && Enum.TryParse<Preset>(choice.Key[SearchBuilder.PresetPrefix.Length..], out var preset))
        {
            var text = "Searches these market categories: " + string.Join(", ", PresetTable.NamesFor(preset)) + ".";
            return PresetTable.CategoryIds(preset, available).Count == 0
                ? text + " None of them were found in the game data, so this finds nothing."
                : text;
        }

        return $"Only items in the {choice.Label} market category.";
    }

    /// <summary>The home world line at the top of the window.</summary>
    /// <param name="home">The home world, or null when not logged in.</param>
    public static string WorldLine(WorldInfo? home)
        => home is null ? "World: not detected, log in to a character" : "World: " + home.Name;

    /// <summary>What a normal search will do, from the offline summary. With a sales minimum it gives the selling prices exactly and the materials as "at most".</summary>
    /// <param name="summary">The summary for the current controls.</param>
    public static string SummaryLine(SearchSummary summary)
    {
        if (summary.NothingMatches)
            return NothingMatches;

        var what = summary.IsCapped
            ? $"the top {N(summary.PricedItems)} of {N(summary.MatchingItems)} matching {Items(summary.MatchingItems)}"
            : summary.MatchingItems == 1 ? "the 1 matching item" : $"all {N(summary.MatchingItems)} matching items";
        if (summary.SalesFirst)
            return SalesFirstLine(summary, what);

        var fetch = summary.ItemsToFetch == 0
            ? "nothing new to fetch"
            : $"{N(summary.ItemsToFetch)} ids, {N(summary.RequestCount)} {Requests(summary.RequestCount)}";
        var text = $"Will price {what} ({fetch}).";
        if (summary.ReusedItems > 0)
            text += $" {N(summary.ReusedItems)} {Items(summary.ReusedItems)} reused from the last 15 minutes.";
        return text;
    }

    private static string SalesFirstLine(SearchSummary summary, string what)
    {
        var sell = summary.SellItemsToFetch == 0
            ? "nothing new to fetch"
            : $"{N(summary.SellItemsToFetch)} ids, {N(summary.SellRequestCount)} {Requests(summary.SellRequestCount)}";
        var materials = summary.ItemsToFetch - summary.SellItemsToFetch;
        var materialRequests = summary.RequestCount - summary.SellRequestCount;
        var mat = materials == 0
            ? "nothing new to fetch"
            : $"at most {N(materials)} more ids, {N(materialRequests)} {Requests(materialRequests)}";
        var text = $"Will price {what}: selling prices first ({sell}), then materials only for items selling at least {RowFormat.PerDay(summary.MinSalesPerDay)} a day ({mat}).";
        if (summary.ReusedItems > 0)
            text += $" Up to {N(summary.ReusedItems)} {Items(summary.ReusedItems)} reused from the last 15 minutes.";
        return text;
    }

    /// <summary>The label of the button that fetches every match.</summary>
    /// <param name="summary">The summary for the current controls.</param>
    public static string FetchAllLabel(SearchSummary summary)
        => $"Fetch all {N(summary.MatchingItems)} ({(summary.SalesFirst ? "at most " : "")}{N(summary.RequestCountAll)} {Requests(summary.RequestCountAll)})...";

    /// <summary>The question asked before fetching every match.</summary>
    /// <param name="summary">The summary for the current controls.</param>
    public static string FetchAllConfirm(SearchSummary summary)
    {
        if (!summary.SalesFirst)
            return $"Fetch all {N(summary.MatchingItems)} matching items? This asks Universalis for {N(summary.ItemsToFetchAll)} ids in {N(summary.RequestCountAll)} {Requests(summary.RequestCountAll)}, and takes longer the more there are.";

        var materials = summary.ItemsToFetchAll - summary.SellItemsToFetchAll;
        var materialRequests = summary.RequestCountAll - summary.SellRequestCountAll;
        return $"Fetch all {N(summary.MatchingItems)} matching items? This asks Universalis for {N(summary.SellItemsToFetchAll)} selling prices in {N(summary.SellRequestCountAll)} {Requests(summary.SellRequestCountAll)}, then for the materials of items selling at least {RowFormat.PerDay(summary.MinSalesPerDay)} a day: at most {N(materials)} more ids in {N(materialRequests)} {Requests(materialRequests)}. It takes longer the more there are.";
    }

    /// <summary>What the progress line says while prices are being fetched.</summary>
    /// <param name="requestsDone">Requests finished.</param>
    /// <param name="requestCount">Requests in all.</param>
    public static string ProgressText(int requestsDone, int requestCount)
        => requestCount <= 0 ? "Fetching prices..." : $"Fetching prices... request {Math.Min(requestsDone + 1, requestCount)} of {requestCount}";

    /// <summary>
    /// What the last search did, with the items left out by a sales minimum when it had one. The first sentence's numbers use the
    /// machine's culture, as the window's own line did; the added sentence is invariant like the rest of this wording.
    /// </summary>
    /// <param name="result">The finished search.</param>
    public static string ResultLine(RefreshResult result)
    {
        var text = $"Last search: {result.Rows.Count:N0} priced rows from {result.ItemCount:N0} fetched items in {result.RequestCount:N0} requests; {result.ReusedItemCount:N0} items reused; {result.FailedItemIds.Count:N0} items came back without data.";
        if (result.MinSalesPerDay is not { } minimum)
            return text;

        var dropped = result.SalesDroppedItems;
        return text + $" {N(dropped)} {Items(dropped)} sold under {RowFormat.PerDay(minimum)} a day, so {(dropped == 1 ? "its" : "their")} materials were not fetched.";
    }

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
