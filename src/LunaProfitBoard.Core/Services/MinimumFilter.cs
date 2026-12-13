using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>The minimum filters, compared as the cells show the figures. A blank figure never meets a minimum.</summary>
public static class MinimumFilter
{
    /// <summary>True when a sales figure, rounded to one decimal as the cell shows it, is at least the minimum rounded the same way. Blank fails.</summary>
    /// <param name="salesPerDay">The sales a day figure, or null.</param>
    /// <param name="minimum">The minimum. Not a finite number counts as 0; one too big for a decimal is held at plus or minus 1e27, beyond any shown figure.</param>
    public static bool SalesPass(double? salesPerDay, double minimum) =>
        RowFormat.ShownTenths(salesPerDay) is { } s && s >= Tenths(minimum);

    /// <summary>The rows that meet every minimum filter that is on, in their order. Each figure is compared as its cell shows it, and a blank one fails.</summary>
    /// <param name="rows">The priced rows.</param>
    /// <param name="controls">The controls.</param>
    public static IReadOnlyList<BoardRow> Visible(IReadOnlyList<BoardRow> rows, SearchControls controls)
        => rows.Where(r => (!controls.MinSalesOn || SalesPass(r.HomeSalesPerDay, controls.MinSalesPerDay))
                && (!controls.MinProfitOn || (RowFormat.ShownWhole(r.Profit) is { } p && p >= controls.MinProfit))
                && (!controls.MinMarginOn || (RowFormat.ShownTenths(r.MarginPercent) is { } margin && margin >= Tenths(controls.MinMarginPercent))))
            .ToList();

    /// <summary>True when an item sells enough to keep: its NQ home world figure passes, or its HQ one does and the item can be HQ.</summary>
    /// <param name="market">The item's market figures.</param>
    /// <param name="canBeHq">Whether the item has an HQ version.</param>
    /// <param name="minimum">The minimum sales a day.</param>
    public static bool ItemPasses(ItemMarket market, bool canBeHq, double minimum) =>
        SalesPass(market.Nq.SalesPerDay.World, minimum) || (canBeHq && SalesPass(market.Hq.SalesPerDay.World, minimum));

    // A minimum rounded to one decimal the way a shown figure is; not finite counts as 0, and a huge one is held at 1e27.
    private static decimal Tenths(double minimum) =>
        Math.Round((decimal)Math.Clamp(double.IsFinite(minimum) ? minimum : 0, -1e27, 1e27), 1, MidpointRounding.AwayFromZero);
}
