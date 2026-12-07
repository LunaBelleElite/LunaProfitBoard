using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class RowFormatTests
{
    [Fact]
    public void Gil_whole_numbers_use_comma_thousands_and_blank_when_unknown()
    {
        Assert.Equal("1,234,567", RowFormat.Gil((long?)1234567));
        Assert.Equal("0", RowFormat.Gil((long?)0));
        Assert.Equal("-1,500", RowFormat.Gil((long?)-1500));
        Assert.Equal("", RowFormat.Gil((long?)null));
    }

    [Fact]
    public void Gil_decimals_round_half_away_from_zero()
    {
        Assert.Equal("106", RowFormat.Gil((decimal?)105.5m));
        Assert.Equal("105", RowFormat.Gil((decimal?)104.5m));
        Assert.Equal("105", RowFormat.Gil((decimal?)105.4m));
        Assert.Equal("-106", RowFormat.Gil((decimal?)-105.5m));
        Assert.Equal("1,000", RowFormat.Gil((decimal?)1000m));
        Assert.Equal("", RowFormat.Gil((decimal?)null));
    }

    [Fact]
    public void Percent_has_one_decimal()
    {
        Assert.Equal("12.3", RowFormat.Percent(12.34m));
        Assert.Equal("12.4", RowFormat.Percent(12.35m));
        Assert.Equal("12.3", RowFormat.Percent(12.25m));
        Assert.Equal("-5.6", RowFormat.Percent(-5.55m));
        Assert.Equal("", RowFormat.Percent(null));
    }

    [Fact]
    public void PerDay_has_one_decimal_and_thousands()
    {
        Assert.Equal("1.5", RowFormat.PerDay(1.5));
        Assert.Equal("0.0", RowFormat.PerDay(0.04));
        Assert.Equal("12.3", RowFormat.PerDay(12.34));
        Assert.Equal("1,234.6", RowFormat.PerDay(1234.56));
        Assert.Equal("", RowFormat.PerDay(null));
        Assert.Equal("12.3", RowFormat.PerDay(12.25));
    }

    [Fact]
    public void A_figure_that_is_not_a_usable_number_reads_blank_instead_of_throwing()
    {
        Assert.Equal("", RowFormat.PerDay(double.NaN));
        Assert.Equal("", RowFormat.PerDay(double.PositiveInfinity));
        Assert.Equal("", RowFormat.PerDay(1e30));
        var r = TestRows.Full() with { HomeAverageSale = double.NaN };
        Assert.Equal("", RowFormat.Cell(r, BoardColumn.HomeAverageSale));
    }

    [Fact]
    public void Count_is_a_plain_number_or_blank()
    {
        Assert.Equal("3", RowFormat.Count(3));
        Assert.Equal("", RowFormat.Count(null));
    }

    [Fact]
    public void Age_uses_minutes_under_an_hour_hours_under_two_days_then_days()
    {
        Assert.Equal("unknown", RowFormat.Age(null));
        Assert.Equal("0m", RowFormat.Age(TimeSpan.FromSeconds(20)));
        Assert.Equal("0m", RowFormat.Age(TimeSpan.FromMinutes(-5)));
        Assert.Equal("30m", RowFormat.Age(TimeSpan.FromMinutes(30)));
        Assert.Equal("59m", RowFormat.Age(TimeSpan.FromMinutes(59.9)));
        Assert.Equal("1h", RowFormat.Age(TimeSpan.FromMinutes(90)));
        Assert.Equal("47h", RowFormat.Age(TimeSpan.FromMinutes(47 * 60 + 59)));
        Assert.Equal("2d", RowFormat.Age(TimeSpan.FromHours(48)));
        Assert.Equal("4d", RowFormat.Age(TimeSpan.FromHours(100)));
    }

    [Fact]
    public void Quality_text()
    {
        Assert.Equal("NQ", RowFormat.QualityText(Quality.Nq));
        Assert.Equal("HQ", RowFormat.QualityText(Quality.Hq));
    }

    [Fact]
    public void Item_label_marks_master_book_and_expert_recipes()
    {
        var r = TestRows.Full();
        Assert.Equal("Iron Ingot", RowFormat.ItemLabel(r));
        Assert.Equal("Iron Ingot [master book]", RowFormat.ItemLabel(r with { IsMasterBook = true }));
        Assert.Equal("Iron Ingot [expert]", RowFormat.ItemLabel(r with { IsExpert = true }));
        Assert.Equal("Iron Ingot [master book] [expert]", RowFormat.ItemLabel(r with { IsMasterBook = true, IsExpert = true }));
    }

    [Fact]
    public void Headers_are_pinned_for_every_column()
    {
        string[] expected =
        [
            "Item", "Quality", "Sell", "Tax", "Net", "Cost", "Profit", "Margin %", "Home sales/day", "DC sales/day",
            "Home average sale", "Ingredients", "Steps", "Job", "Level", "Data age", "Flags",
        ];
        var columns = Enum.GetValues<BoardColumn>();
        Assert.Equal(expected.Length, columns.Length);
        Assert.Equal(expected, columns.Select(RowFormat.Header).ToArray());
    }

    [Fact]
    public void Cells_show_each_column_from_its_own_field()
    {
        var r = TestRows.Full() with { Quality = Quality.Hq, Flags = RowFlags.Stale };
        string[] expected =
        [
            "Iron Ingot", "HQ", "1,000", "50", "950", "401", "550", "57.8", "2.5", "12.3", "1,100", "4", "3", "Blacksmith", "70", "5h", "Stale",
        ];
        Assert.Equal(expected, Enum.GetValues<BoardColumn>().Select(c => RowFormat.Cell(r, c)).ToArray());
    }

    [Fact]
    public void Unknown_cost_leaves_cost_profit_and_margin_blank()
    {
        var r = TestRows.Full() with { Cost = null, Profit = null, MarginPercent = null, Ingredients = null };
        Assert.Equal("", RowFormat.Cell(r, BoardColumn.Cost));
        Assert.Equal("", RowFormat.Cell(r, BoardColumn.Profit));
        Assert.Equal("", RowFormat.Cell(r, BoardColumn.Margin));
        Assert.Equal("", RowFormat.Cell(r, BoardColumn.Ingredients));
        Assert.Equal("1,000", RowFormat.Cell(r, BoardColumn.Sell));
    }

    [Fact]
    public void Flag_text_is_blank_for_none_and_names_each_flag_in_enum_order()
    {
        Assert.Equal("", RowFormat.FlagText(RowFlags.None));
        Assert.Equal("Thin sales", RowFormat.FlagText(RowFlags.ThinSales));
        Assert.Equal("Stale", RowFormat.FlagText(RowFlags.Stale));
        Assert.Equal("Price spike", RowFormat.FlagText(RowFlags.Spike));
        Assert.Equal("Sell from average", RowFormat.FlagText(RowFlags.SellFromAverage));
        Assert.Equal("Cost unknown", RowFormat.FlagText(RowFlags.CostUnknown));
        Assert.Equal("No sell price", RowFormat.FlagText(RowFlags.NoSellPrice));
        Assert.Equal("Thin sales, Spike".Replace("Spike", "Price spike"), RowFormat.FlagText(RowFlags.Spike | RowFlags.ThinSales));
    }

    [Fact]
    public void Flag_tooltip_has_one_line_per_flag()
    {
        Assert.Equal("", RowFormat.FlagTooltip(RowFlags.None));
        Assert.Equal("Thin sales: fewer than 0.5 sales a day on the home world.", RowFormat.FlagTooltip(RowFlags.ThinSales));
        Assert.Equal("Stale: the home world data is over 24 hours old, or missing.", RowFormat.FlagTooltip(RowFlags.Stale));
        Assert.Equal("Price spike: a price is at least 2x the average sale, or at least 1.5x the median of earlier daily snapshots.", RowFormat.FlagTooltip(RowFlags.Spike));
        Assert.Equal("Sell from average: there is no home listing, so the sell price is the home average sale.", RowFormat.FlagTooltip(RowFlags.SellFromAverage));
        Assert.Equal("Cost unknown: a part can be neither bought nor crafted, so the cost is left blank.", RowFormat.FlagTooltip(RowFlags.CostUnknown));
        Assert.Equal("No sell price: there is no home listing and no average sale.", RowFormat.FlagTooltip(RowFlags.NoSellPrice));
        Assert.Equal(
            "Thin sales: fewer than 0.5 sales a day on the home world.\nStale: the home world data is over 24 hours old, or missing.",
            RowFormat.FlagTooltip(RowFlags.Stale | RowFlags.ThinSales));
    }
}
