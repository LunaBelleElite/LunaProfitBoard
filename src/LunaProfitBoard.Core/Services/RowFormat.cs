using System.Globalization;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Text for the board cells. Invariant culture, so a number reads the same on every machine.</summary>
public static class RowFormat
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Column header text.</summary>
    /// <param name="column">The column.</param>
    public static string Header(BoardColumn column) => column switch
    {
        BoardColumn.Name => "Item",
        BoardColumn.Quality => "Quality",
        BoardColumn.Sell => "Sell",
        BoardColumn.Tax => "Tax",
        BoardColumn.Net => "Net",
        BoardColumn.Cost => "Cost",
        BoardColumn.Profit => "Profit",
        BoardColumn.Margin => "Margin %",
        BoardColumn.HomeSalesPerDay => "Home sales/day",
        BoardColumn.DcSalesPerDay => "DC sales/day",
        BoardColumn.HomeAverageSale => "Home average sale",
        BoardColumn.Ingredients => "Ingredients",
        BoardColumn.Steps => "Steps",
        BoardColumn.Job => "Job",
        BoardColumn.Level => "Level",
        BoardColumn.DataAge => "Data age",
        BoardColumn.Flags => "Flags",
        _ => column.ToString(),
    };

    /// <summary>Hover text of a column header.</summary>
    /// <param name="column">The column.</param>
    /// <remarks>Each sentence follows the code that computes the figure: <see cref="BoardCalculator"/>, <see cref="SaleMath"/>, <see cref="CraftCostPlanner"/> and the buy cost in <see cref="RefreshService"/>.</remarks>
    public static string HeaderTooltip(BoardColumn column) => column switch
    {
        BoardColumn.Name => "The item the recipe makes. [master book] means it needs a master recipe book, and [expert] means it is an expert recipe. Right-click a row for more options.",
        BoardColumn.Quality => "NQ or HQ. An item that can be high quality gets a second row priced from HQ sales; both rows use the same material cost.",
        BoardColumn.Sell => "The price you would list at: one gil under the cheapest listing of this quality on your home world. With no listing, the home world's average sale price is used instead.",
        BoardColumn.Tax => $"The {SaleMath.TaxPercent}% market tax taken from the sale, rounded up to a whole gil.",
        BoardColumn.Net => "What you keep from one sale: Sell minus Tax.",
        BoardColumn.Cost => "What it costs to make one. Each material is bought at its cheapest NQ or HQ listing, in your data center or wherever Buy materials from allows, "
            + $"plus the {SaleMath.TaxPercent}% buyer's tax, or crafted instead when that is cheaper. A recipe that makes more than one is divided by the amount it makes.",
        BoardColumn.Profit => "Net minus Cost: what you earn on each one sold. Red when you would lose gil.",
        BoardColumn.Margin => "Profit as a percent of Net, the gil you keep after tax. Red when you would lose gil.",
        BoardColumn.HomeSalesPerDay => "About how many of this quality sell per day on your home world.",
        BoardColumn.DcSalesPerDay => "About how many of this quality sell per day across your whole data center.",
        BoardColumn.HomeAverageSale => "The average price this quality has sold for on your home world.",
        BoardColumn.Ingredients => "How many different items you need to buy, including for parts you craft yourself. Crystals are not counted, and neither are amounts.",
        BoardColumn.Steps => "How many different recipes you craft: this one, plus each part that is crafted because that is cheaper than buying it or it cannot be bought.",
        BoardColumn.Job => "The crafting job that makes this recipe.",
        BoardColumn.Level => "The recipe's level.",
        BoardColumn.DataAge => "How long ago this item's prices on your home world were last uploaded to Universalis, as of your last search. Old data may no longer be right.",
        BoardColumn.Flags => "Warnings about this row, such as few sales, old data or a price spike. Hover a row's flags to see what each one means.",
        _ => "",
    };

    /// <summary>Hover text of the tick column header.</summary>
    public const string ExportHeaderTooltip = "Tick a row to include it in Copy Teamcraft link and to set how many to craft.";

    /// <summary>Hover text of the Crafts column header.</summary>
    public const string CraftsHeaderTooltip = "How many times to craft a ticked row. Copy Teamcraft link and Luna Shopping List use this, times the amount the recipe makes.";

    /// <summary>A whole-gil amount with thousands separators, or blank when unknown.</summary>
    /// <param name="value">The amount.</param>
    public static string Gil(long? value) => value is { } v ? v.ToString("N0", Inv) : "";

    /// <summary>A whole-gil amount rounded half away from zero, or blank when unknown.</summary>
    /// <param name="value">The amount.</param>
    public static string Gil(decimal? value)
        => value is { } v ? Math.Round(v, 0, MidpointRounding.AwayFromZero).ToString("N0", Inv) : "";

    /// <summary>A margin with one decimal (half away from zero), or blank when unknown.</summary>
    /// <param name="value">The margin in percent.</param>
    public static string Percent(decimal? value)
        => value is { } v ? Math.Round(v, 1, MidpointRounding.AwayFromZero).ToString("N1", Inv) : "";

    /// <summary>A per-day figure with one decimal, or blank when unknown.</summary>
    /// <param name="value">The figure.</param>
    public static string PerDay(double? value)
        => ToDecimal(value) is { } v ? Math.Round(v, 1, MidpointRounding.AwayFromZero).ToString("N1", Inv) : "";

    // Not a number, infinite or beyond what a decimal holds reads as unknown rather than throwing inside the draw.
    private static decimal? ToDecimal(double? value)
        => value is { } v && double.IsFinite(v) && Math.Abs(v) < 1e27 ? (decimal)v : null;

    /// <summary>A whole-number count, or blank when unknown.</summary>
    /// <param name="value">The count.</param>
    public static string Count(int? value) => value is { } v ? v.ToString(Inv) : "";

    /// <summary>The age in whole minutes under an hour, whole hours under two days, then whole days; "unknown" when null; a negative age shows as 0m.</summary>
    /// <param name="age">The age.</param>
    public static string Age(TimeSpan? age)
    {
        if (age is not { } a) return "unknown";
        if (a < TimeSpan.FromHours(1)) return ((int)Math.Max(0, a.TotalMinutes)).ToString(Inv) + "m";
        if (a < TimeSpan.FromHours(48)) return ((int)a.TotalHours).ToString(Inv) + "h";
        return ((int)a.TotalDays).ToString(Inv) + "d";
    }

    /// <summary>NQ or HQ.</summary>
    /// <param name="quality">The quality.</param>
    public static string QualityText(Quality quality) => quality == Quality.Hq ? "HQ" : "NQ";

    /// <summary>The item name, with a marker for a master-book or expert recipe.</summary>
    /// <param name="row">The row.</param>
    public static string ItemLabel(BoardRow row)
        => row.Name + (row.IsMasterBook ? " [master book]" : "") + (row.IsExpert ? " [expert]" : "");

    /// <summary>The cell text of a column.</summary>
    /// <param name="row">The row.</param>
    /// <param name="column">The column.</param>
    public static string Cell(BoardRow row, BoardColumn column) => column switch
    {
        BoardColumn.Name => ItemLabel(row),
        BoardColumn.Quality => QualityText(row.Quality),
        BoardColumn.Sell => Gil(row.Sell),
        BoardColumn.Tax => Gil(row.Tax),
        BoardColumn.Net => Gil(row.Net),
        BoardColumn.Cost => Gil(row.Cost),
        BoardColumn.Profit => Gil(row.Profit),
        BoardColumn.Margin => Percent(row.MarginPercent),
        BoardColumn.HomeSalesPerDay => PerDay(row.HomeSalesPerDay),
        BoardColumn.DcSalesPerDay => PerDay(row.DcSalesPerDay),
        BoardColumn.HomeAverageSale => Gil(ToDecimal(row.HomeAverageSale)),
        BoardColumn.Ingredients => Count(row.Ingredients),
        BoardColumn.Steps => Count(row.Steps),
        BoardColumn.Job => row.CraftJob,
        BoardColumn.Level => Count(row.Level),
        BoardColumn.DataAge => Age(row.DataAge),
        BoardColumn.Flags => FlagText(row.Flags),
        _ => "",
    };

    private static readonly (RowFlags Flag, string Text)[] FlagWords =
    [
        (RowFlags.ThinSales, "Thin sales"),
        (RowFlags.Stale, "Stale"),
        (RowFlags.Spike, "Price spike"),
        (RowFlags.SellFromAverage, "Sell from average"),
        (RowFlags.CostUnknown, "Cost unknown"),
        (RowFlags.NoSellPrice, "No sell price"),
    ];

    /// <summary>The flags as short comma separated words in flag order; blank when none.</summary>
    /// <param name="flags">The flags.</param>
    public static string FlagText(RowFlags flags)
        => string.Join(", ", FlagWords.Where(f => flags.HasFlag(f.Flag)).Select(f => f.Text));

    /// <summary>One explanatory line per flag set, separated by a line feed; blank when none.</summary>
    /// <param name="flags">The flags.</param>
    public static string FlagTooltip(RowFlags flags)
        => string.Join("\n", FlagWords.Where(f => flags.HasFlag(f.Flag)).Select(f => Explain(f.Flag)));

    private static string Num(double v) => v.ToString("0.##", Inv);

    private static string Explain(RowFlags flag) => flag switch
    {
        RowFlags.ThinSales => $"Thin sales: fewer than {Num(WarningFlags.ThinSalesPerDay)} sales a day on the home world.",
        RowFlags.Stale => $"Stale: the home world data is over {Num(WarningFlags.StaleAfter.TotalHours)} hours old, or missing.",
        RowFlags.Spike => $"Price spike: a price is at least {Num(WarningFlags.SpikeVsAverage)}x the average sale, or at least {Num(WarningFlags.SpikeVsMedian)}x the median of earlier daily snapshots.",
        RowFlags.SellFromAverage => "Sell from average: there is no home listing, so the sell price is the home average sale.",
        RowFlags.CostUnknown => "Cost unknown: a part can be neither bought nor crafted, so the cost is left blank.",
        RowFlags.NoSellPrice => "No sell price: there is no home listing and no average sale.",
        _ => "",
    };
}
