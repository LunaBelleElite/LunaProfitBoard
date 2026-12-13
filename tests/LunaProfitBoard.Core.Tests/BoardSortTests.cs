using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class BoardSortTests
{
    private static BoardRow R(uint id, long? profit) => TestRows.Full(id) with { Profit = profit };

    private static uint[] Ids(IEnumerable<BoardRow> rows) => rows.Select(r => r.ItemId).ToArray();

    [Fact]
    public void Descending_puts_the_highest_first_and_rows_without_a_value_last()
        => Assert.Equal([3u, 4u, 1u, 2u],
            Ids(BoardSort.Order([R(1, 5), R(2, null), R(3, 10), R(4, 7)], BoardColumn.Profit, false)));

    [Fact]
    public void Ascending_puts_the_lowest_first_and_rows_without_a_value_still_last()
        => Assert.Equal([1u, 4u, 3u, 2u],
            Ids(BoardSort.Order([R(1, 5), R(2, null), R(3, 10), R(4, 7)], BoardColumn.Profit, true)));

    [Fact]
    public void Several_rows_without_a_value_keep_their_order_in_both_directions()
    {
        BoardRow[] rows = [R(1, null), R(2, 3), R(3, null)];
        Assert.Equal([2u, 1u, 3u], Ids(BoardSort.Order(rows, BoardColumn.Profit, true)));
        Assert.Equal([2u, 1u, 3u], Ids(BoardSort.Order(rows, BoardColumn.Profit, false)));
    }

    [Fact]
    public void Ties_keep_their_order_in_both_directions()
    {
        BoardRow[] rows = [R(1, 5), R(2, 5), R(3, 9)];
        Assert.Equal([1u, 2u, 3u], Ids(BoardSort.Order(rows, BoardColumn.Profit, true)));
        Assert.Equal([3u, 1u, 2u], Ids(BoardSort.Order(rows, BoardColumn.Profit, false)));
    }

    [Fact]
    public void Input_list_is_not_changed()
    {
        BoardRow[] rows = [R(1, 9), R(2, 1)];
        BoardSort.Order(rows, BoardColumn.Profit, true);
        Assert.Equal([1u, 2u], Ids(rows));
    }

    /// <summary>For each column, a row that sorts first and one that sorts second, differing only in that column.</summary>
    public static IEnumerable<object[]> ColumnPairs()
    {
        var b = TestRows.Full();
        (BoardColumn, BoardRow, BoardRow)[] pairs =
        [
            (BoardColumn.Name, b with { Name = "apple" }, b with { Name = "Banana" }),
            (BoardColumn.Quality, b with { Quality = Quality.Nq }, b with { Quality = Quality.Hq }),
            (BoardColumn.Sell, b with { Sell = 10 }, b with { Sell = 20 }),
            (BoardColumn.Tax, b with { Tax = 10 }, b with { Tax = 20 }),
            (BoardColumn.Net, b with { Net = 10 }, b with { Net = 20 }),
            (BoardColumn.Cost, b with { Cost = 10m }, b with { Cost = 20m }),
            (BoardColumn.Profit, b with { Profit = 10m }, b with { Profit = 20m }),
            (BoardColumn.Margin, b with { MarginPercent = 10m }, b with { MarginPercent = 20m }),
            (BoardColumn.ProfitPerDay, b with { HomeSalesPerDay = 1.0 }, b with { HomeSalesPerDay = 2.0 }),
            (BoardColumn.HomeSalesPerDay, b with { HomeSalesPerDay = 1.0 }, b with { HomeSalesPerDay = 2.0 }),
            (BoardColumn.DcSalesPerDay, b with { DcSalesPerDay = 1.0 }, b with { DcSalesPerDay = 2.0 }),
            (BoardColumn.HomeAverageSale, b with { HomeAverageSale = 1.0 }, b with { HomeAverageSale = 2.0 }),
            (BoardColumn.Ingredients, b with { Ingredients = 1 }, b with { Ingredients = 2 }),
            (BoardColumn.Steps, b with { Steps = 1 }, b with { Steps = 2 }),
            (BoardColumn.Job, b with { CraftJob = "Alchemist" }, b with { CraftJob = "Weaver" }),
            (BoardColumn.Level, b with { Level = 10 }, b with { Level = 20 }),
            (BoardColumn.DataAge, b with { DataAge = TimeSpan.FromHours(1) }, b with { DataAge = TimeSpan.FromHours(2) }),
            (BoardColumn.Flags, b with { Flags = RowFlags.ThinSales }, b with { Flags = RowFlags.Stale }),
        ];
        foreach (var (c, lo, hi) in pairs)
            yield return [c, lo, hi];
    }

    [Theory]
    [MemberData(nameof(ColumnPairs))]
    public void Every_column_sorts_by_its_own_value(BoardColumn column, BoardRow low, BoardRow high)
    {
        // Distinct item ids so the result says which row is which; the high row is listed first on purpose.
        var lo = low with { ItemId = 1 };
        var hi = high with { ItemId = 2 };
        Assert.Equal([1u, 2u], Ids(BoardSort.Order([hi, lo], column, true)));
        Assert.Equal([2u, 1u], Ids(BoardSort.Order([lo, hi], column, false)));
    }

    public static IEnumerable<object[]> NullableColumns()
    {
        var b = TestRows.Full();
        (BoardColumn, BoardRow)[] blanks =
        [
            (BoardColumn.Sell, b with { Sell = null }),
            (BoardColumn.Tax, b with { Tax = null }),
            (BoardColumn.Net, b with { Net = null }),
            (BoardColumn.Cost, b with { Cost = null }),
            (BoardColumn.Profit, b with { Profit = null }),
            (BoardColumn.Margin, b with { MarginPercent = null }),
            (BoardColumn.ProfitPerDay, b with { Profit = null }),
            (BoardColumn.ProfitPerDay, b with { HomeSalesPerDay = null }),
            (BoardColumn.HomeSalesPerDay, b with { HomeSalesPerDay = null }),
            (BoardColumn.DcSalesPerDay, b with { DcSalesPerDay = null }),
            (BoardColumn.HomeAverageSale, b with { HomeAverageSale = null }),
            (BoardColumn.Ingredients, b with { Ingredients = null }),
            (BoardColumn.DataAge, b with { DataAge = null }),
        ];
        foreach (var (c, blank) in blanks)
            yield return [c, blank];
    }

    [Theory]
    [MemberData(nameof(NullableColumns))]
    public void A_blank_value_is_last_in_both_directions(BoardColumn column, BoardRow blank)
    {
        var none = blank with { ItemId = 1 };
        var some = TestRows.Full(2);
        Assert.Equal([2u, 1u], Ids(BoardSort.Order([none, some], column, true)));
        Assert.Equal([2u, 1u], Ids(BoardSort.Order([none, some], column, false)));
    }

    [Fact]
    public void Profit_per_day_sorts_on_the_product_of_both_figures()
    {
        // Products 1,000, 500 and 1,200. By profit alone the order would be 2, 3, 1; by sales alone 1, 3, 2.
        BoardRow[] rows =
        [
            R(1, 100) with { HomeSalesPerDay = 10 },
            R(2, 500) with { HomeSalesPerDay = 1 },
            R(3, 400) with { HomeSalesPerDay = 3 },
        ];
        Assert.Equal([3u, 1u, 2u], Ids(BoardSort.Order(rows, BoardColumn.ProfitPerDay, false)));
        Assert.Equal([2u, 1u, 3u], Ids(BoardSort.Order(rows, BoardColumn.ProfitPerDay, true)));
    }

    [Fact]
    public void ParseColumn_reads_names_ignoring_case_and_never_numbers()
    {
        Assert.Equal(BoardColumn.Profit, BoardSort.ParseColumn("Profit", BoardColumn.Name));
        Assert.Equal(BoardColumn.Margin, BoardSort.ParseColumn("margin", BoardColumn.Name));
        Assert.Equal(BoardColumn.HomeSalesPerDay, BoardSort.ParseColumn("HomeSalesPerDay", BoardColumn.Name));
        Assert.Equal(BoardColumn.Name, BoardSort.ParseColumn("bogus", BoardColumn.Name));
        Assert.Equal(BoardColumn.Name, BoardSort.ParseColumn(null, BoardColumn.Name));
        Assert.Equal(BoardColumn.Name, BoardSort.ParseColumn("", BoardColumn.Name));
        Assert.Equal(BoardColumn.Name, BoardSort.ParseColumn("6", BoardColumn.Name));
        Assert.Equal(BoardColumn.Name, BoardSort.ParseColumn("999", BoardColumn.Name));
    }

    [Fact]
    public void Top_keeps_the_first_rows_of_the_chosen_order_and_rows_without_a_value_come_after_valued_ones()
    {
        BoardRow[] rows = [R(1, 5), R(2, null), R(3, 10), R(4, 7)];
        Assert.Equal([3u, 4u], Ids(BoardSort.Top(rows, BoardColumn.Profit, false, 2)));
        Assert.Equal([1u, 4u], Ids(BoardSort.Top(rows, BoardColumn.Profit, true, 2)));
        Assert.Equal([3u, 4u, 1u, 2u], Ids(BoardSort.Top(rows, BoardColumn.Profit, false, 4)));
    }

    [Fact]
    public void Top_with_a_count_beyond_the_rows_gives_all_and_below_one_gives_none()
    {
        BoardRow[] rows = [R(1, 5), R(2, 9)];
        Assert.Equal([2u, 1u], Ids(BoardSort.Top(rows, BoardColumn.Profit, false, 100)));
        Assert.Empty(BoardSort.Top(rows, BoardColumn.Profit, false, 0));
        Assert.Empty(BoardSort.Top(rows, BoardColumn.Profit, false, -3));
        Assert.Empty(BoardSort.Top([], BoardColumn.Profit, false, 10));
    }

    [Fact]
    public void Top_leaves_the_input_untouched_and_keeps_ties_in_order()
    {
        BoardRow[] rows = [R(1, 5), R(2, 5), R(3, 5)];
        Assert.Equal([1u, 2u], Ids(BoardSort.Top(rows, BoardColumn.Profit, false, 2)));
        Assert.Equal([1u, 2u, 3u], Ids(rows));
    }
}
