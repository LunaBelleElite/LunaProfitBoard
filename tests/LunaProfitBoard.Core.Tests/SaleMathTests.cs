using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class SaleMathTests
{
    [Fact]
    public void TaxPercent_IsFive() => Assert.Equal(5, SaleMath.TaxPercent);

    [Theory]
    [InlineData(0L, 0L)]
    [InlineData(1L, 1L)]
    [InlineData(19L, 1L)]
    [InlineData(20L, 1L)]
    [InlineData(21L, 2L)]
    [InlineData(100L, 5L)]
    [InlineData(101L, 6L)]
    [InlineData(1000L, 50L)]
    [InlineData(-5L, 0L)]
    public void SellTax_RoundsUp(long gross, long expected) => Assert.Equal(expected, SaleMath.SellTax(gross));

    [Fact]
    public void SellTax_DoesNotOverflowOnHugePrices() => Assert.Equal(230584300921369396L, SaleMath.SellTax(long.MaxValue / 2));

    [Theory]
    [InlineData(10L, 9L)]
    [InlineData(2L, 1L)]
    [InlineData(1L, 0L)]
    [InlineData(0L, 0L)]
    [InlineData(-3L, 0L)]
    public void Undercut_IsOneBelow_NeverNegative(long lowest, long expected) => Assert.Equal(expected, SaleMath.Undercut(lowest));

    [Theory]
    [InlineData(10.9, 10L)]
    [InlineData(10.0, 10L)]
    [InlineData(0.5, 0L)]
    [InlineData(0.0, 0L)]
    [InlineData(-3.2, 0L)]
    [InlineData(double.NaN, 0L)]
    public void FromAverage_FloorsAndNeverGoesBelowZero(double average, long expected) => Assert.Equal(expected, SaleMath.FromAverage(average));

    [Theory]
    [InlineData(100L, 105.0)]
    [InlineData(1L, 1.05)]
    [InlineData(0L, 0.0)]
    public void BuyUnitCost_AddsFivePercent_NoRounding(long listed, double expected) => Assert.Equal((decimal)expected, SaleMath.BuyUnitCost(listed));

    [Theory]
    [InlineData(50, 200L, 25)]
    [InlineData(-50, 200L, -25)]
    [InlineData(0, 200L, 0)]
    [InlineData(300, 100L, 300)]
    public void MarginPercent_IsProfitOverNetTimesHundred(int profit, long net, int expected) => Assert.Equal((decimal)expected, SaleMath.MarginPercent(profit, net));

    [Fact]
    public void MarginPercent_KeepsFractions() => Assert.Equal(33.3333333333333333333333333333m, SaleMath.MarginPercent(1m, 3L));

    [Theory]
    [InlineData(0L)]
    [InlineData(-10L)]
    public void MarginPercent_IsNull_WhenNetIsNotPositive(long net) => Assert.Null(SaleMath.MarginPercent(50m, net));

    [Theory]
    [InlineData(550, 2.5, 1375)]
    [InlineData(-550, 2.5, -1375)]
    [InlineData(550, 0.0, 0)]
    public void ProfitPerDay_is_profit_times_sales_per_day(int profit, double sales, int expected)
        => Assert.Equal((decimal)expected, SaleMath.ProfitPerDay(profit, sales));

    [Fact]
    public void ProfitPerDay_is_null_when_either_figure_is_unknown()
    {
        Assert.Null(SaleMath.ProfitPerDay(null, 2.5));
        Assert.Null(SaleMath.ProfitPerDay(550m, null));
        Assert.Null(SaleMath.ProfitPerDay(null, null));
    }

    // A profit of 1 so the product of the two 1e27 rows would still fit in a decimal: only the guard can refuse them.
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(1e27)]
    [InlineData(-1e27)]
    public void ProfitPerDay_is_null_for_a_sales_figure_that_is_not_usable(double sales)
        => Assert.Null(SaleMath.ProfitPerDay(1m, sales));

    [Fact]
    public void ProfitPerDay_is_null_when_the_product_does_not_fit()
        => Assert.Null(SaleMath.ProfitPerDay(decimal.MaxValue, 2.0));
}
