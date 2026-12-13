namespace LunaProfitBoard.Core.Models;

/// <summary>The optional filters the board window's "Add filter" menu offers.</summary>
public enum OptionalFilter
{
    /// <summary>A lowest and highest recipe level.</summary>
    LevelRange,

    /// <summary>Leave out master-book recipes.</summary>
    HideMasterBook,

    /// <summary>Leave out expert recipes.</summary>
    HideExpert,

    /// <summary>Leave out master-book recipes whose book the character does not own.</summary>
    HideBookNotOwned,

    /// <summary>Keep only recipes the character can craft now.</summary>
    OnlyCanCraft,

    /// <summary>Keep only items whose name contains some text.</summary>
    NameContains,

    /// <summary>Keep only rows that sell at least some number a day on the home world.</summary>
    MinSalesPerDay,

    /// <summary>Keep only rows whose profit is at least some amount of gil.</summary>
    MinProfit,

    /// <summary>Keep only rows whose margin is at least some percent.</summary>
    MinMargin,

    /// <summary>Fetch everything again instead of reusing prices from the last 15 minutes.</summary>
    ForceRefresh,
}

/// <summary>One entry of the category dropdown.</summary>
/// <param name="Key">The saved key: "any", "preset:Glamour" or "cat:123".</param>
/// <param name="Label">What the dropdown shows.</param>
public sealed record CategoryChoice(string Key, string Label);

/// <summary>
/// Everything the board window's search controls hold, as plain values (so two equal states compare equal).
/// Nothing is required: the defaults search every category and every job.
/// </summary>
/// <param name="CategoryKey">"any", "preset:&lt;Preset&gt;" or "cat:&lt;id&gt;". A key the game data no longer offers counts as "any".</param>
/// <param name="JobName">One crafting job, exactly as the game data adapter names it, or empty for any job.</param>
/// <param name="ShowTop">How many of the best rows to show; one of <see cref="Services.SearchBuilder.ShowTopChoices"/>.</param>
/// <param name="LevelRangeOn">True when the recipe level range filter has been added.</param>
/// <param name="MinLevel">Lowest recipe level, used when <paramref name="LevelRangeOn"/>.</param>
/// <param name="MaxLevel">Highest recipe level, used when <paramref name="LevelRangeOn"/>.</param>
/// <param name="HideMasterBook">True when the hide master-book filter has been added.</param>
/// <param name="HideExpert">True when the hide expert filter has been added.</param>
/// <param name="NameOn">True when the item name filter has been added.</param>
/// <param name="NameContains">The text the item name must contain, used when <paramref name="NameOn"/>.</param>
/// <param name="ForceRefresh">True when the ignore-recent-prices option has been added.</param>
/// <param name="MaterialScope">Where materials may be bought: <see cref="Models.MaterialScope.MyRegion"/> (default) or all the data centers the player can travel to.</param>
/// <param name="HideBookNotOwned">True when the hide-books-I-don't-own filter has been added (no effect without a character reading).</param>
/// <param name="OnlyCanCraft">True when the only-what-I-can-craft-now filter has been added (no effect without a character reading).</param>
/// <param name="MinSalesOn">True when the minimum sales a day filter has been added.</param>
/// <param name="MinSalesPerDay">The fewest home world sales a day, used when <paramref name="MinSalesOn"/>.</param>
/// <param name="MinProfitOn">True when the minimum profit filter has been added.</param>
/// <param name="MinProfit">The lowest profit in gil, used when <paramref name="MinProfitOn"/>.</param>
/// <param name="MinMarginOn">True when the minimum margin filter has been added.</param>
/// <param name="MinMarginPercent">The lowest margin in percent, used when <paramref name="MinMarginOn"/>.</param>
public sealed record SearchControls(
    string CategoryKey = "any",
    string JobName = "",
    int ShowTop = 30,
    bool LevelRangeOn = false,
    int MinLevel = 1,
    int MaxLevel = 100,
    bool HideMasterBook = false,
    bool HideExpert = false,
    bool NameOn = false,
    string NameContains = "",
    bool ForceRefresh = false,
    MaterialScope MaterialScope = MaterialScope.MyRegion,
    bool HideBookNotOwned = false,
    bool OnlyCanCraft = false,
    bool MinSalesOn = false,
    double MinSalesPerDay = 1.0,
    bool MinProfitOn = false,
    int MinProfit = 1000,
    bool MinMarginOn = false,
    double MinMarginPercent = 10.0);

/// <summary>The rows the table shows, and how many priced rows there were before the top cut.</summary>
/// <param name="Rows">The best rows in the chosen order.</param>
/// <param name="Total">How many rows were left after the hide and minimum filters, before the cut.</param>
public sealed record ResultView(IReadOnlyList<BoardRow> Rows, int Total);
