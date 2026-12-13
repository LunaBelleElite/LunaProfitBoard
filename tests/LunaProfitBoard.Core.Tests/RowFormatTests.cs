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

    // The colour of a money cell follows the figure the cell shows: a cell reading 0 is zero.
    [Theory]
    [InlineData(549.5, 57.84, 1, 1)]
    [InlineData(-12.0, -3.2, -1, -1)]
    [InlineData(0.0, 0.0, 0, 0)]
    [InlineData(0.4, 0.04, 0, 0)]
    [InlineData(-0.4, -0.04, 0, 0)]
    [InlineData(0.5, 0.05, 1, 1)]
    [InlineData(-0.5, -0.05, -1, -1)]
    [InlineData(null, null, 0, 0)]
    [InlineData(100.0, null, 1, 0)]
    public void Money_sign_follows_what_the_profit_and_margin_cells_show(double? profit, double? margin, int profitSign, int marginSign)
    {
        var row = TestRows.Full() with { Profit = (decimal?)profit, MarginPercent = (decimal?)margin };

        Assert.Equal(profitSign, RowFormat.MoneySign(row, BoardColumn.Profit));
        Assert.Equal(marginSign, RowFormat.MoneySign(row, BoardColumn.Margin));
    }

    // Profit 0.4 reads 0 in its own cell but 1 in Profit/day at 2.5 sales a day; the colour goes by each cell's own figure.
    [Theory]
    [InlineData(549.5, 2.5, 1)]
    [InlineData(-12.0, 2.5, -1)]
    [InlineData(0.0, 2.5, 0)]
    [InlineData(0.4, 1.0, 0)]
    [InlineData(-0.4, 1.0, 0)]
    [InlineData(0.4, 2.5, 1)]
    [InlineData(-0.4, 2.5, -1)]
    [InlineData(100.0, 0.0, 0)]
    [InlineData(null, 2.5, 0)]
    [InlineData(100.0, null, 0)]
    [InlineData(100.0, double.NaN, 0)]
    public void Money_sign_follows_what_the_profit_per_day_cell_shows(double? profit, double? salesPerDay, int sign)
    {
        var row = TestRows.Full() with { Profit = (decimal?)profit, HomeSalesPerDay = salesPerDay };

        Assert.Equal(sign, RowFormat.MoneySign(row, BoardColumn.ProfitPerDay));
    }

    [Theory]
    [InlineData(BoardColumn.Name)]
    [InlineData(BoardColumn.Sell)]
    [InlineData(BoardColumn.Net)]
    [InlineData(BoardColumn.Cost)]
    [InlineData(BoardColumn.HomeSalesPerDay)]
    // Superseded 2026-12-12 (Profit/day takes a money colour too). Before, the name was
    // Only_profit_and_margin_carry_a_money_colour.
    public void Only_profit_margin_and_profit_per_day_carry_a_money_colour(BoardColumn column)
        => Assert.Equal(0, RowFormat.MoneySign(TestRows.Full(), column));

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
            "Item", "Quality", "Sell", "Tax", "Net", "Cost", "Profit", "Margin %", "Profit/day", "Home sales/day", "DC sales/day",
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
            "Iron Ingot", "HQ", "1,000", "50", "950", "401", "550", "57.8", "1,374", "2.5", "12.3", "1,100", "4", "3", "Blacksmith", "70", "5h", "Stale",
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
    public void Profit_per_day_cell_is_blank_when_either_figure_is_unknown_and_keeps_a_loss()
    {
        var r = TestRows.Full();
        Assert.Equal("", RowFormat.Cell(r with { Profit = null }, BoardColumn.ProfitPerDay));
        Assert.Equal("", RowFormat.Cell(r with { HomeSalesPerDay = null }, BoardColumn.ProfitPerDay));
        Assert.Equal("", RowFormat.Cell(r with { HomeSalesPerDay = double.NaN }, BoardColumn.ProfitPerDay));
        Assert.Equal("-1,374", RowFormat.Cell(r with { Profit = -549.5m }, BoardColumn.ProfitPerDay));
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
        Assert.Equal("Unit price", RowFormat.FlagText(RowFlags.UnitPriceFallback));
        Assert.Equal("Short supply", RowFormat.FlagText(RowFlags.ShortSupply));
        Assert.Equal("Cost unknown, Unit price, Short supply", RowFormat.FlagText(RowFlags.ShortSupply | RowFlags.UnitPriceFallback | RowFlags.CostUnknown));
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
        Assert.Equal("Unit price: a material's listings could not be fetched, so it was priced at its single cheapest listing. The cost may be too low.", RowFormat.FlagTooltip(RowFlags.UnitPriceFallback));
        Assert.Equal("Short supply: fewer of a material are listed than one craft needs. The missing ones are priced at the highest listing.", RowFormat.FlagTooltip(RowFlags.ShortSupply));
        Assert.Equal(
            "Thin sales: fewer than 0.5 sales a day on the home world.\nStale: the home world data is over 24 hours old, or missing.",
            RowFormat.FlagTooltip(RowFlags.Stale | RowFlags.ThinSales));
        Assert.Equal(
            "Unit price: a material's listings could not be fetched, so it was priced at its single cheapest listing. The cost may be too low.\nShort supply: fewer of a material are listed than one craft needs. The missing ones are priced at the highest listing.",
            RowFormat.FlagTooltip(RowFlags.ShortSupply | RowFlags.UnitPriceFallback));
    }

    private static PlayerCrafting Owner(params uint[] books) => new(
        new Dictionary<string, int> { ["Blacksmith"] = 90 }, books.ToHashSet(), null, 1);

    private static BoardRow BookRow(bool expert = false) => TestRows.Full() with
    {
        IsMasterBook = true, MasterBookId = 3, MasterBookName = "Master Blacksmith I", IsExpert = expert,
    };

    [Fact]
    public void An_owned_book_shows_no_marker() => Assert.Equal("Iron Ingot", RowFormat.ItemLabel(BookRow(), Owner(3)));

    [Fact]
    public void An_unowned_book_is_marked_not_owned() => Assert.Equal("Iron Ingot [book not owned]", RowFormat.ItemLabel(BookRow(), Owner()));

    [Fact]
    public void Without_player_data_the_old_marker_shows() => Assert.Equal("Iron Ingot [master book]", RowFormat.ItemLabel(BookRow(), null));

    [Fact]
    public void The_expert_marker_stays_last() => Assert.Equal("Iron Ingot [book not owned] [expert]", RowFormat.ItemLabel(BookRow(expert: true), Owner()));

    [Fact]
    public void The_name_cell_uses_the_player_aware_label() => Assert.Equal("Iron Ingot", RowFormat.Cell(BookRow(), BoardColumn.Name, Owner(3)));

    [Fact]
    public void Name_tooltip_names_an_unowned_book()
        => Assert.Equal("Needs Master Blacksmith I, which this character does not have.", RowFormat.NameTooltip(BookRow(), Owner()));

    [Fact]
    public void Name_tooltip_names_the_book_when_ownership_is_unknown()
        => Assert.Equal("Needs a master recipe book: Master Blacksmith I.", RowFormat.NameTooltip(BookRow(), null));

    [Fact]
    public void Name_tooltip_is_empty_for_an_owned_book_and_nothing_else()
        => Assert.Null(RowFormat.NameTooltip(BookRow(), Owner(3)));

    [Fact]
    public void Name_tooltip_explains_a_level_too_low()
    {
        var row = TestRows.Full() with { Level = 95 };
        Assert.Equal("Your Blacksmith level is 90; this recipe needs 95.", RowFormat.NameTooltip(row, Owner()));
    }

    [Fact]
    public void Name_tooltip_explains_a_recipe_not_in_the_list()
    {
        var player = Owner() with { LearnedRecipeIds = new HashSet<uint>() };
        Assert.Equal("This recipe is not in your recipe list yet.", RowFormat.NameTooltip(TestRows.Full(), player));
    }

    [Fact]
    public void Name_tooltip_joins_book_and_expert_lines()
        => Assert.Equal("Needs Master Blacksmith I, which this character does not have.\nAn expert recipe.", RowFormat.NameTooltip(BookRow(expert: true), Owner()));

    [Fact]
    public void Name_tooltip_says_nothing_about_an_unknown_job()
        => Assert.Null(RowFormat.NameTooltip(TestRows.Full() with { CraftJob = "Nothing" }, Owner()));

    [Fact]
    public void Name_tooltip_still_names_an_unowned_book_behind_a_level_block()
        => Assert.Equal(
            "Your Blacksmith level is 90; this recipe needs 95.\nNeeds Master Blacksmith I, which this character does not have.",
            RowFormat.NameTooltip(BookRow() with { Level = 95 }, Owner()));
}
