namespace LunaProfitBoard.Core.Services;

/// <summary>Sale and purchase arithmetic.</summary>
public static class SaleMath
{
    /// <summary>The sell tax, in percent.</summary>
    public const int TaxPercent = 5;

    /// <summary>The sell tax on a gross price, rounded up to a whole gil.</summary>
    /// <param name="gross">The gross sale price.</param>
    public static long SellTax(long gross) => gross <= 0 ? 0 : gross / 20 + (gross % 20 > 0 ? 1 : 0);

    /// <summary>The price one gil under the lowest listing, never below zero.</summary>
    /// <param name="lowestListing">The lowest listing price.</param>
    public static long Undercut(long lowestListing) => Math.Max(0, lowestListing - 1);

    /// <summary>A sell price taken from an average, rounded down, never below zero.</summary>
    /// <param name="average">The average sale price.</param>
    public static long FromAverage(double average) => average > 0 ? (long)Math.Floor(average) : 0;

    /// <summary>The cost of buying one unit listed at this price, including the buyer's tax.</summary>
    /// <param name="listed">The listed price.</param>
    public static decimal BuyUnitCost(long listed) => listed * 1.05m;

    /// <summary>Profit as a percent of the net sale, or null when the net is not positive.</summary>
    /// <param name="profit">The profit.</param>
    /// <param name="net">The net sale after tax.</param>
    public static decimal? MarginPercent(decimal profit, long net) => net > 0 ? profit * 100m / net : null;

    /// <summary>
    /// Profit times sales per day; a loss gives a negative figure. Null when either is unknown, the sales figure is not finite
    /// or is 1e27 or more in size, or the product does not fit a decimal.
    /// </summary>
    /// <param name="profit">The profit on one sale.</param>
    /// <param name="salesPerDay">How many sell per day.</param>
    public static decimal? ProfitPerDay(decimal? profit, double? salesPerDay)
    {
        if (profit is not { } p || salesPerDay is not { } s || !double.IsFinite(s) || Math.Abs(s) >= 1e27)
            return null;
        try
        {
            return p * (decimal)s;
        }
        catch (OverflowException)
        {
            return null;
        }
    }
}
