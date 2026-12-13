namespace LunaProfitBoard.Core.Models;

/// <summary>The one-click category groups in the board window.</summary>
public enum Preset
{
    /// <summary>Gear pieces worn for looks.</summary>
    Glamour,

    /// <summary>Medicines.</summary>
    Potions,

    /// <summary>Meals.</summary>
    Food,

    /// <summary>Housing furnishings and fixtures.</summary>
    Housing,
}

/// <summary>A market board search category the game data knows.</summary>
/// <param name="Id">The search category id.</param>
/// <param name="Name">The category name in the client's language.</param>
public sealed record CategoryOption(uint Id, string Name);

/// <summary>A crafting job and the highest recipe level it has.</summary>
/// <param name="Name">The job name exactly as the game data adapter produces it.</param>
/// <param name="MaxLevel">The highest recipe level of any recipe of that job.</param>
public sealed record JobOption(string Name, int MaxLevel);

/// <summary>What the filter panel can offer, read from game data.</summary>
/// <param name="Jobs">Crafting jobs, ordered by name.</param>
/// <param name="Categories">Market categories that hold a craftable, tradable item, ordered by name.</param>
public sealed record FilterOptions(IReadOnlyList<JobOption> Jobs, IReadOnlyList<CategoryOption> Categories);

/// <summary>The board columns, in display order.</summary>
public enum BoardColumn
{
    /// <summary>Item name.</summary>
    Name,
    /// <summary>NQ or HQ.</summary>
    Quality,
    /// <summary>Assumed sell price.</summary>
    Sell,
    /// <summary>Sell tax.</summary>
    Tax,
    /// <summary>Sell price less tax.</summary>
    Net,
    /// <summary>Cost per unit.</summary>
    Cost,
    /// <summary>Net less cost.</summary>
    Profit,
    /// <summary>Profit as a percent of net.</summary>
    Margin,
    /// <summary>Profit times home world sales per day.</summary>
    ProfitPerDay,
    /// <summary>Home world sales per day.</summary>
    HomeSalesPerDay,
    /// <summary>Data center sales per day.</summary>
    DcSalesPerDay,
    /// <summary>Home world average sale price.</summary>
    HomeAverageSale,
    /// <summary>Bought ingredient count.</summary>
    Ingredients,
    /// <summary>Craft count.</summary>
    Steps,
    /// <summary>Crafting job.</summary>
    Job,
    /// <summary>Recipe level.</summary>
    Level,
    /// <summary>Age of the home world data.</summary>
    DataAge,
    /// <summary>Warnings.</summary>
    Flags,
}

/// <summary>One level of the board sort: a column and its direction.</summary>
/// <param name="Column">The column.</param>
/// <param name="Descending">True for highest first.</param>
public readonly record struct SortKey(BoardColumn Column, bool Descending);

/// <summary>A ticked board row and how many crafts of it to export.</summary>
/// <param name="RecipeId">The row's recipe id.</param>
/// <param name="Quantity">Crafts wanted; below 1 counts as 1.</param>
public sealed record ExportPick(uint RecipeId, int Quantity);

/// <summary>The crafts to export, and the ticked recipes that could not be found.</summary>
/// <param name="Crafts">Crafts in tick order.</param>
/// <param name="MissingRecipeIds">Picked recipe ids with no recipe, in tick order.</param>
public sealed record ExportSelectionResult(IReadOnlyList<ExportCraft> Crafts, IReadOnlyList<uint> MissingRecipeIds);
