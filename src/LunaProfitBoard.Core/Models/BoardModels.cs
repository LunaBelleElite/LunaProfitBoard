namespace LunaProfitBoard.Core.Models;

/// <summary>Warnings and notes on a board row.</summary>
[Flags]
public enum RowFlags
{
    /// <summary>No warnings.</summary>
    None = 0,

    /// <summary>The product sells too rarely on the home world.</summary>
    ThinSales = 1,

    /// <summary>The home world data is old.</summary>
    Stale = 2,

    /// <summary>A price looks far above normal.</summary>
    Spike = 4,

    /// <summary>The sell price came from the average sale, not a listing.</summary>
    SellFromAverage = 8,

    /// <summary>The cost could not be worked out.</summary>
    CostUnknown = 16,

    /// <summary>There is no sell price at all.</summary>
    NoSellPrice = 32,

    /// <summary>A material was priced at its single cheapest listing because its listings could not be fetched.</summary>
    UnitPriceFallback = 64,

    /// <summary>Fewer of a material are listed than one craft needs.</summary>
    ShortSupply = 128,
}

/// <summary>The two prices compared when looking for a spike.</summary>
/// <param name="MinListing">Lowest current listing.</param>
/// <param name="AverageSale">Average sale price.</param>
public sealed record SpikeInput(long? MinListing, double? AverageSale);

/// <summary>One line of the profit board.</summary>
/// <param name="ItemId">The product's item id.</param>
/// <param name="Name">The product's name.</param>
/// <param name="Quality">Quality of the product.</param>
/// <param name="RecipeId">The recipe.</param>
/// <param name="CraftJob">The crafting job.</param>
/// <param name="Level">The recipe level.</param>
/// <param name="IsMasterBook">Whether a master book is needed.</param>
/// <param name="IsExpert">Whether it is an expert recipe.</param>
/// <param name="Sell">Assumed sell price.</param>
/// <param name="Tax">Sell tax.</param>
/// <param name="Net">Sell price less tax.</param>
/// <param name="Cost">Cost per unit.</param>
/// <param name="Profit">Net less cost.</param>
/// <param name="MarginPercent">Profit as a percent of net.</param>
/// <param name="HomeSalesPerDay">Home world sales per day.</param>
/// <param name="DcSalesPerDay">Data center sales per day.</param>
/// <param name="HomeAverageSale">Home world average sale price.</param>
/// <param name="Ingredients">Number of bought ingredients.</param>
/// <param name="Steps">Number of crafts, the recipe itself included.</param>
/// <param name="DataAge">How old the home world data is.</param>
/// <param name="Flags">Warnings.</param>
/// <param name="MasterBookId">The master recipe book the recipe needs (the SecretRecipeBook row id), or 0 for none.</param>
/// <param name="MasterBookName">That book's name, or empty.</param>
public sealed record BoardRow(
    uint ItemId,
    string Name,
    Quality Quality,
    uint RecipeId,
    string CraftJob,
    int Level,
    bool IsMasterBook,
    bool IsExpert,
    long? Sell,
    long? Tax,
    long? Net,
    decimal? Cost,
    decimal? Profit,
    decimal? MarginPercent,
    double? HomeSalesPerDay,
    double? DcSalesPerDay,
    double? HomeAverageSale,
    int? Ingredients,
    int Steps,
    TimeSpan? DataAge,
    RowFlags Flags,
    uint MasterBookId = 0,
    string MasterBookName = "");
