using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Tests;

/// <summary>Board row builders shared by the window helper tests.</summary>
internal static class TestRows
{
    /// <summary>A fully filled row; every number differs from the others so a mixed-up column shows.</summary>
    public static BoardRow Full(uint item = 1, string name = "Iron Ingot") => new(
        item, name, Quality.Nq, 10, "Blacksmith", 70, false, false,
        Sell: 1000, Tax: 50, Net: 950, Cost: 400.5m, Profit: 549.5m, MarginPercent: 57.84m,
        HomeSalesPerDay: 2.5, DcSalesPerDay: 12.25, HomeAverageSale: 1100.4,
        Ingredients: 4, Steps: 3, DataAge: TimeSpan.FromHours(5), Flags: RowFlags.None);
}
