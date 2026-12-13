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
        BoardColumn.ProfitPerDay => "Profit/day",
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
        BoardColumn.Name => "The item the recipe makes. [book not owned] means it needs a master recipe book this character does not have ([master book] when no character is loaded), and [expert] means it is an expert recipe. Hover the name for details. Right-click a row for more options.",
        BoardColumn.Quality => "NQ or HQ. An item that can be high quality gets a second row priced from HQ sales; both rows use the same material cost.",
        BoardColumn.Sell => "The price you would list at: one gil under the cheapest listing of this quality on your home world. With no listing, the home world's average sale price is used instead.",
        BoardColumn.Tax => $"The {SaleMath.TaxPercent}% market tax taken from the sale, rounded up to a whole gil.",
        BoardColumn.Net => "What you keep from one sale: Sell minus Tax.",
        BoardColumn.Cost => "What it costs to make one. Each material is priced for the amount one craft needs, starting from its cheapest NQ or HQ listing and moving up to the next ones, in your data center or wherever Buy materials from allows, "
            + $"plus the {SaleMath.TaxPercent}% buyer's tax, or crafted instead when that is cheaper. A recipe that makes more than one is divided by the amount it makes.",
        BoardColumn.Profit => "Net minus Cost: what you earn on each one sold. Red when you would lose gil.",
        BoardColumn.Margin => "Profit as a percent of Net, the gil you keep after tax. Red when you would lose gil.",
        BoardColumn.ProfitPerDay => "Profit times Home sales/day, which counts units: about what this row would earn in a day if you made every one of your home world's sales. Blank when either is unknown. Red when you would lose gil.",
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
    public const string ExportHeaderTooltip = "Tick a row to include it in Copy Teamcraft link or the Gil Tracker ticked add, and to set how many to craft.";

    /// <summary>Hover text of the Crafts column header.</summary>
    public const string CraftsHeaderTooltip = "How many times to craft a ticked row. Copy Teamcraft link and Luna Shopping List use this, times the amount the recipe makes.";

    /// <summary>A whole-gil amount with thousands separators, or blank when unknown.</summary>
    /// <param name="value">The amount.</param>
    public static string Gil(long? value) => value is { } v ? v.ToString("N0", Inv) : "";

    /// <summary>A whole-gil amount rounded half away from zero, or blank when unknown.</summary>
    /// <param name="value">The amount.</param>
    public static string Gil(decimal? value)
        => ShownWhole(value) is { } v ? v.ToString("N0", Inv) : "";

    /// <summary>A margin with one decimal (half away from zero), or blank when unknown.</summary>
    /// <param name="value">The margin in percent.</param>
    public static string Percent(decimal? value)
        => ShownTenths(value) is { } v ? v.ToString("N1", Inv) : "";

    /// <summary>A per-day figure with one decimal, or blank when unknown.</summary>
    /// <param name="value">The figure.</param>
    public static string PerDay(double? value)
        => ShownTenths(value) is { } v ? v.ToString("N1", Inv) : "";

    // The rounded figures the cells show. BoardSort compares these, so two rows that read the same tie and the next sort key
    // orders them; null is exactly when the cell is blank.
    internal static decimal? ShownWhole(decimal? value) => value is { } v ? Math.Round(v, 0, MidpointRounding.AwayFromZero) : null;
    internal static decimal? ShownWhole(double? value) => ShownWhole(ToDecimal(value));
    internal static decimal? ShownTenths(decimal? value) => value is { } v ? Math.Round(v, 1, MidpointRounding.AwayFromZero) : null;
    internal static decimal? ShownTenths(double? value) => ShownTenths(ToDecimal(value));

    // Not a number, infinite or beyond what a decimal holds reads as unknown rather than throwing inside the draw.
    private static decimal? ToDecimal(double? value)
        => value is { } v && double.IsFinite(v) && Math.Abs(v) < 1e27 ? (decimal)v : null;

    /// <summary>
    /// Whether a Profit, Margin or Profit/day cell reads as a gain (1), a loss (-1) or neither (0: zero, blank or any other column).
    /// It goes by the figure the cell shows, so a cell reading 0 is neither.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="column">The column.</param>
    public static int MoneySign(BoardRow row, BoardColumn column) => column switch
    {
        BoardColumn.Profit => Math.Sign(ShownWhole(row.Profit) ?? 0m),
        BoardColumn.Margin => Math.Sign(ShownTenths(row.MarginPercent) ?? 0m),
        BoardColumn.ProfitPerDay => Math.Sign(ShownWhole(SaleMath.ProfitPerDay(row.Profit, row.HomeSalesPerDay)) ?? 0m),
        _ => 0,
    };

    /// <summary>A whole-number count, or blank when unknown.</summary>
    /// <param name="value">The count.</param>
    public static string Count(int? value) => value is { } v ? v.ToString(Inv) : "";

    /// <summary>The age in whole minutes under an hour, whole hours under two days, then whole days; "unknown" when null; a negative age shows as 0m.</summary>
    /// <param name="age">The age.</param>
    public static string Age(TimeSpan? age)
    {
        if (age is not { } a) return "unknown";
        var (amount, unit) = AgeParts(a);
        return amount.ToString(Inv) + unit;
    }

    // The age as the cell shows it, cut to its whole minutes, hours or days; what BoardSort compares.
    internal static TimeSpan ShownAge(TimeSpan age)
    {
        var (amount, unit) = AgeParts(age);
        return unit switch
        {
            'm' => TimeSpan.FromMinutes(amount),
            'h' => TimeSpan.FromHours(amount),
            _ => TimeSpan.FromDays(amount),
        };
    }

    private static (int Amount, char Unit) AgeParts(TimeSpan a)
    {
        if (a < TimeSpan.FromHours(1)) return ((int)Math.Max(0, a.TotalMinutes), 'm');
        if (a < TimeSpan.FromHours(48)) return ((int)a.TotalHours, 'h');
        return ((int)a.TotalDays, 'd');
    }

    /// <summary>NQ or HQ.</summary>
    /// <param name="quality">The quality.</param>
    public static string QualityText(Quality quality) => quality == Quality.Hq ? "HQ" : "NQ";

    /// <summary>The item name, with a marker for a master-book or expert recipe (book marker as when no character is loaded).</summary>
    /// <param name="row">The row.</param>
    public static string ItemLabel(BoardRow row) => ItemLabel(row, null);

    /// <summary>
    /// The item name with markers: no book marker when the character owns the book, "[book not owned]" when not,
    /// "[master book]" when no character data is available; then "[expert]".
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="player">The character's crafting reading, or null when none is loaded.</param>
    public static string ItemLabel(BoardRow row, PlayerCrafting? player)
        => row.Name + BookMarker(row, player) + (row.IsExpert ? " [expert]" : "");

    private static string BookMarker(BoardRow row, PlayerCrafting? player)
        => !row.IsMasterBook ? ""
         : player is null ? " [master book]"
         : CraftAbility.OwnsBook(player, row.MasterBookId) ? ""
         : " [book not owned]";

    /// <summary>Hover text of the item name: the book (named), why the character cannot craft it, and the expert note; null when there is nothing to say.</summary>
    /// <param name="row">The row.</param>
    /// <param name="player">The character's crafting reading, or null when none is loaded.</param>
    public static string? NameTooltip(BoardRow row, PlayerCrafting? player)
    {
        var lines = new List<string>();
        var book = row.MasterBookName.Length > 0 ? row.MasterBookName : "a master recipe book";
        if (row.IsMasterBook && player is null)
            lines.Add(row.MasterBookName.Length > 0 ? $"Needs a master recipe book: {row.MasterBookName}." : "Needs a master recipe book.");
        if (player is not null)
        {
            var block = CraftAbility.Check(player, row);
            switch (block)
            {
                case CraftBlock.LevelTooLow:
                    lines.Add($"Your {row.CraftJob} level is {Count(player.LevelByJob[row.CraftJob])}; this recipe needs {Count(row.Level)}.");
                    break;
                case CraftBlock.BookNotOwned:
                    lines.Add($"Needs {book}, which this character does not have.");
                    break;
                case CraftBlock.NotLearned:
                    lines.Add("This recipe is not in your recipe list yet.");
                    break;
            }
            // A level block hides a missing book in Check's order; still name the book.
            if (row.IsMasterBook && !CraftAbility.OwnsBook(player, row.MasterBookId) && block != CraftBlock.BookNotOwned)
                lines.Add($"Needs {book}, which this character does not have.");
        }
        if (row.IsExpert) lines.Add("An expert recipe.");
        return lines.Count == 0 ? null : string.Join("\n", lines);
    }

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
        BoardColumn.ProfitPerDay => Gil(SaleMath.ProfitPerDay(row.Profit, row.HomeSalesPerDay)),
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

    /// <summary>The cell text, with the Name column using the player-aware label.</summary>
    /// <param name="row">The row.</param>
    /// <param name="column">The column.</param>
    /// <param name="player">The character's crafting reading, or null when none is loaded.</param>
    public static string Cell(BoardRow row, BoardColumn column, PlayerCrafting? player)
        => column == BoardColumn.Name ? ItemLabel(row, player) : Cell(row, column);

    private static readonly (RowFlags Flag, string Text)[] FlagWords =
    [
        (RowFlags.ThinSales, "Thin sales"),
        (RowFlags.Stale, "Stale"),
        (RowFlags.Spike, "Price spike"),
        (RowFlags.SellFromAverage, "Sell from average"),
        (RowFlags.CostUnknown, "Cost unknown"),
        (RowFlags.NoSellPrice, "No sell price"),
        (RowFlags.UnitPriceFallback, "Unit price"),
        (RowFlags.ShortSupply, "Short supply"),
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
        RowFlags.UnitPriceFallback => "Unit price: a material's listings could not be fetched, so it was priced at its single cheapest listing. The cost may be too low.",
        RowFlags.ShortSupply => "Short supply: fewer of a material are listed than one craft needs. The missing ones are priced at the highest listing.",
        _ => "",
    };
}
