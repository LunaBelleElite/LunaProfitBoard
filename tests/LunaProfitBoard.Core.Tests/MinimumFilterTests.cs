using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>The minimum filters on finished rows: compared as the cells show the figures, and a blank figure fails.</summary>
public class MinimumFilterTests
{
    private static BoardRow Row(uint id, double? sales = 5, decimal? profit = 5000m, decimal? margin = 50m)
        => TestRows.Full(id) with { HomeSalesPerDay = sales, Profit = profit, MarginPercent = margin };

    private static uint[] Left(SearchControls controls, params BoardRow[] rows)
        => MinimumFilter.Visible(rows, controls).Select(r => r.ItemId).ToArray();

    [Fact]
    public void The_sales_minimum_compares_at_one_decimal_and_drops_a_blank_figure()
        => Assert.Equal(new uint[] { 1, 2 }, Left(new SearchControls(MinSalesOn: true, MinSalesPerDay: 2),
            Row(1, sales: 2.0), Row(2, sales: 1.95), Row(3, sales: 1.94), Row(4, sales: null)));

    [Fact]
    public void The_profit_minimum_compares_at_whole_gil_and_drops_a_blank_figure()
        => Assert.Equal(new uint[] { 1, 2 }, Left(new SearchControls(MinProfitOn: true, MinProfit: 1000),
            Row(1, profit: 1000m), Row(2, profit: 999.5m), Row(3, profit: 999.4m), Row(4, profit: null)));

    [Fact]
    public void The_margin_minimum_compares_at_one_decimal_and_drops_a_blank_figure()
        => Assert.Equal(new uint[] { 1, 2 }, Left(new SearchControls(MinMarginOn: true, MinMarginPercent: 10),
            Row(1, margin: 10m), Row(2, margin: 9.95m), Row(3, margin: 9.94m), Row(4, margin: null)));

    [Fact]
    public void A_minimum_of_zero_still_needs_a_figure()
        => Assert.Equal(new uint[] { 1 }, Left(new SearchControls(MinProfitOn: true, MinProfit: 0),
            Row(1, profit: 0m), Row(2, profit: -1m), Row(3, profit: null)));

    // The minimum is rounded the way the figure is, so a typed 2.04 means 2.0 and 9.96 means 10.0.
    [Fact]
    public void The_minimum_itself_is_rounded_to_one_decimal()
    {
        Assert.Equal(new uint[] { 1 }, Left(new SearchControls(MinSalesOn: true, MinSalesPerDay: 2.04), Row(1, sales: 2.0)));
        Assert.Equal(Array.Empty<uint>(), Left(new SearchControls(MinMarginOn: true, MinMarginPercent: 9.96), Row(1, margin: 9.9m)));
        Assert.Equal(new uint[] { 1 }, Left(new SearchControls(MinMarginOn: true, MinMarginPercent: 10.04), Row(1, margin: 10m)));
    }

    [Fact]
    public void Every_minimum_that_is_on_must_be_met()
        => Assert.Equal(new uint[] { 1 }, Left(new SearchControls(MinSalesOn: true, MinProfitOn: true, MinMarginOn: true),
            Row(1), Row(2, sales: 0.5), Row(3, profit: 10m), Row(4, margin: 1m)));

    [Fact]
    public void A_minimum_that_is_off_drops_nothing_and_the_order_is_kept()
    {
        BoardRow[] rows = [Row(3, sales: null, profit: null, margin: null), Row(1, sales: 0, profit: -5m, margin: -1m), Row(2)];

        Assert.Equal(rows, MinimumFilter.Visible(rows, new SearchControls(MinSalesPerDay: 99, MinProfit: 99999, MinMarginPercent: 99)));
    }
}
