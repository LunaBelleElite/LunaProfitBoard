using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class MultiSortTests
{
    private static BoardRow R(uint id, decimal? profit, string job = "Alchemy", int level = 50)
        => TestRows.Full(id) with { Profit = profit, CraftJob = job, Level = level };

    private static uint[] Ids(IEnumerable<BoardRow> rows) => rows.Select(r => r.ItemId).ToArray();

    [Fact]
    public void Second_key_breaks_ties_of_the_first()
    {
        BoardRow[] rows = [R(1, 10, "Weaving"), R(2, 20, "Alchemy"), R(3, 10, "Alchemy")];
        var order = BoardSort.Order(rows, [new SortKey(BoardColumn.Profit, true), new SortKey(BoardColumn.Job, false)]);
        Assert.Equal([2u, 3u, 1u], Ids(order));
    }

    [Fact]
    public void Each_key_has_its_own_direction()
    {
        BoardRow[] rows = [R(1, 10, level: 30), R(2, 10, level: 90), R(3, 5, level: 60)];
        var order = BoardSort.Order(rows, [new SortKey(BoardColumn.Profit, false), new SortKey(BoardColumn.Level, true)]);
        Assert.Equal([3u, 2u, 1u], Ids(order));
    }

    [Fact]
    public void Blank_rows_go_last_at_the_first_level_in_both_directions()
    {
        BoardRow[] rows = [R(1, null), R(2, 5), R(3, 9)];
        Assert.Equal([3u, 2u, 1u], Ids(BoardSort.Order(rows, [new SortKey(BoardColumn.Profit, true)])));
        Assert.Equal([2u, 3u, 1u], Ids(BoardSort.Order(rows, [new SortKey(BoardColumn.Profit, false)])));
    }

    [Fact]
    public void Blank_rows_go_last_within_a_tie_at_a_later_level()
    {
        // All tie on Level 50; Profit is the second key, so the blank-profit row goes last among them, both directions.
        BoardRow[] rows = [R(1, null), R(2, 5), R(3, 9)];
        Assert.Equal([3u, 2u, 1u], Ids(BoardSort.Order(rows, [new SortKey(BoardColumn.Level, true), new SortKey(BoardColumn.Profit, true)])));
        Assert.Equal([2u, 3u, 1u], Ids(BoardSort.Order(rows, [new SortKey(BoardColumn.Level, true), new SortKey(BoardColumn.Profit, false)])));
    }

    [Fact]
    public void Rows_blank_in_the_first_key_are_still_ordered_by_the_next_key()
    {
        BoardRow[] rows = [R(1, null, level: 10), R(2, 7), R(3, null, level: 90)];
        var order = BoardSort.Order(rows, [new SortKey(BoardColumn.Profit, true), new SortKey(BoardColumn.Level, true)]);
        Assert.Equal([2u, 3u, 1u], Ids(order));
    }

    [Fact]
    public void Rows_tied_on_every_key_keep_their_input_order_in_both_directions()
    {
        BoardRow[] rows = [R(1, 5), R(2, 5), R(3, 5)];
        Assert.Equal([1u, 2u, 3u], Ids(BoardSort.Order(rows, [new SortKey(BoardColumn.Profit, true), new SortKey(BoardColumn.Job, true)])));
        Assert.Equal([1u, 2u, 3u], Ids(BoardSort.Order(rows, [new SortKey(BoardColumn.Profit, false), new SortKey(BoardColumn.Job, false)])));
    }

    // QA, 2026-12-08: the three-row tie test above cannot tell a stable sort from List.Sort, whose introsort only behaves stably
    // on very short lists. Swapping OrderBy for List.Sort in BoardSort.Order left all 717 tests green; this one goes red.
    [Fact]
    public void Ties_keep_their_input_order_in_a_list_long_enough_to_defeat_an_unstable_sort()
    {
        var rows = Enumerable.Range(1, 100)
            .Select(i => R((uint)i, i % 3 == 0 ? null : i % 5, i % 2 == 0 ? "Weaving" : "Alchemy"))
            .ToArray();
        // Built independently: blanks last, profit highest first, job A to Z, then input order (ids rise with input position).
        var expected = rows.OrderBy(r => r.Profit is null).ThenByDescending(r => r.Profit)
            .ThenBy(r => r.CraftJob, StringComparer.Ordinal).ThenBy(r => r.ItemId).Select(r => r.ItemId).ToArray();
        Assert.Equal(expected, Ids(BoardSort.Order(rows, [new SortKey(BoardColumn.Profit, true), new SortKey(BoardColumn.Job, false)])));
    }

    // QA, 2026-12-08: every other test uses at most two keys, so a sort that read only the first two levels would pass them.
    [Fact]
    public void A_third_and_a_fourth_key_break_ties_left_by_the_earlier_ones()
    {
        BoardRow[] rows =
        [
            R(1, 10) with { Cost = 5 },
            R(2, 10) with { Cost = 3 },
            R(3, 10, level: 60) with { Cost = 9 },
            R(4, 10) with { Cost = null },
        ];
        SortKey[] keys = [new(BoardColumn.Profit, true), new(BoardColumn.Job, false), new(BoardColumn.Level, true), new(BoardColumn.Cost, false)];
        // Level 60 first; the level-50 rows by cost lowest first, the blank cost last.
        Assert.Equal([3u, 2u, 1u, 4u], Ids(BoardSort.Order(rows, keys)));
    }

    [Fact]
    public void No_keys_keeps_the_input_order_and_the_input_is_not_changed()
    {
        BoardRow[] rows = [R(1, 1), R(2, 9)];
        Assert.Equal([1u, 2u], Ids(BoardSort.Order(rows, [])));
        BoardSort.Order(rows, [new SortKey(BoardColumn.Profit, true)]);
        Assert.Equal([1u, 2u], Ids(rows));
    }

    [Theory]
    [MemberData(nameof(BoardSortTests.ColumnPairs), MemberType = typeof(BoardSortTests))]
    public void One_key_gives_the_same_order_as_the_single_column_sort(BoardColumn column, BoardRow first, BoardRow second)
    {
        BoardRow[] rows = [second with { ItemId = 1 }, first with { ItemId = 2 }, second with { ItemId = 3 }, first with { ItemId = 4 }];
        foreach (var ascending in new[] { true, false })
            Assert.Equal(Ids(BoardSort.Order(rows, column, ascending)), Ids(BoardSort.Order(rows, [new SortKey(column, !ascending)])));
    }

    [Fact]
    public void Top_cuts_after_the_full_sort_and_a_count_below_one_gives_none()
    {
        BoardRow[] rows = [R(1, 10, "Weaving"), R(2, 20), R(3, 10, "Alchemy")];
        SortKey[] keys = [new(BoardColumn.Profit, true), new(BoardColumn.Job, false)];
        Assert.Equal([2u, 3u], Ids(BoardSort.Top(rows, keys, 2)));
        Assert.Empty(BoardSort.Top(rows, keys, 0));
    }

    // Owner ruling, 2026-12-08: sort by the shown value. Two figures that read the same in the table tie, so the next key orders them.
    [Fact]
    public void Sales_per_day_that_show_the_same_are_ordered_by_the_next_key()
    {
        // 1.04 and 0.96 both show "1.0"; the then-by margin decides.
        BoardRow[] rows =
        [
            TestRows.Full(1) with { HomeSalesPerDay = 1.04, MarginPercent = 5m },
            TestRows.Full(2) with { HomeSalesPerDay = 0.96, MarginPercent = 20m },
        ];
        Assert.Equal("1.0", RowFormat.Cell(rows[0], BoardColumn.HomeSalesPerDay));
        Assert.Equal("1.0", RowFormat.Cell(rows[1], BoardColumn.HomeSalesPerDay));
        var order = BoardSort.Order(rows, [new SortKey(BoardColumn.HomeSalesPerDay, true), new SortKey(BoardColumn.Margin, true)]);
        Assert.Equal([2u, 1u], Ids(order));
    }

    [Fact]
    public void Sales_per_day_that_show_differently_still_order_by_the_first_key()
    {
        // 1.06 shows "1.1", 1.04 shows "1.0": the first key decides even though the margin points the other way.
        BoardRow[] rows =
        [
            TestRows.Full(1) with { HomeSalesPerDay = 1.04, MarginPercent = 20m },
            TestRows.Full(2) with { HomeSalesPerDay = 1.06, MarginPercent = 5m },
        ];
        Assert.Equal("1.0", RowFormat.Cell(rows[0], BoardColumn.HomeSalesPerDay));
        Assert.Equal("1.1", RowFormat.Cell(rows[1], BoardColumn.HomeSalesPerDay));
        var order = BoardSort.Order(rows, [new SortKey(BoardColumn.HomeSalesPerDay, true), new SortKey(BoardColumn.Margin, true)]);
        Assert.Equal([2u, 1u], Ids(order));
    }

    /// <summary>
    /// For each column whose cell rounds or cuts its figure: a row with the higher raw figure, one with the lower, and the text both
    /// show. A sort on the raw figure puts them in an order the next key (Level) contradicts.
    /// </summary>
    public static IEnumerable<object[]> SameShownPairs()
    {
        var b = TestRows.Full();
        (BoardColumn, BoardRow, BoardRow, string)[] pairs =
        [
            (BoardColumn.Cost, b with { Cost = 10.4m }, b with { Cost = 9.5m }, "10"),
            (BoardColumn.Profit, b with { Profit = 10.4m }, b with { Profit = 9.5m }, "10"),
            (BoardColumn.Profit, b with { Profit = -9.5m }, b with { Profit = -10.4m }, "-10"),
            (BoardColumn.Margin, b with { MarginPercent = 12.34m }, b with { MarginPercent = 12.25m }, "12.3"),
            (BoardColumn.ProfitPerDay, b with { Profit = 10.4m, HomeSalesPerDay = 1.0 }, b with { Profit = 9.5m, HomeSalesPerDay = 1.0 }, "10"),
            (BoardColumn.HomeSalesPerDay, b with { HomeSalesPerDay = 1.04 }, b with { HomeSalesPerDay = 0.96 }, "1.0"),
            (BoardColumn.DcSalesPerDay, b with { DcSalesPerDay = 1.04 }, b with { DcSalesPerDay = 0.95 }, "1.0"),
            (BoardColumn.HomeAverageSale, b with { HomeAverageSale = 100.4 }, b with { HomeAverageSale = 99.5 }, "100"),
            (BoardColumn.DataAge, b with { DataAge = TimeSpan.FromSeconds(30 * 60 + 50) }, b with { DataAge = TimeSpan.FromSeconds(30 * 60 + 10) }, "30m"),
            (BoardColumn.DataAge, b with { DataAge = TimeSpan.FromMinutes(110) }, b with { DataAge = TimeSpan.FromMinutes(70) }, "1h"),
            (BoardColumn.DataAge, b with { DataAge = TimeSpan.FromHours(3 * 24 + 20) }, b with { DataAge = TimeSpan.FromHours(3 * 24 + 1) }, "3d"),
            (BoardColumn.DataAge, b with { DataAge = TimeSpan.FromMinutes(-5) }, b with { DataAge = TimeSpan.FromMinutes(-50) }, "0m"),
        ];
        foreach (var (c, higher, lower, shown) in pairs)
            yield return [c, higher, lower, shown];
    }

    [Theory]
    [MemberData(nameof(SameShownPairs))]
    public void Figures_that_show_the_same_tie_so_the_next_key_orders_them(BoardColumn column, BoardRow higher, BoardRow lower, string shown)
    {
        var a = higher with { ItemId = 1, Level = 10 };
        var b = lower with { ItemId = 2, Level = 90 };
        Assert.Equal(shown, RowFormat.Cell(a, column));
        Assert.Equal(shown, RowFormat.Cell(b, column));
        // Raw ascending would put 2 first; the tie hands it to Level ascending, which puts 1 first.
        Assert.Equal([1u, 2u], Ids(BoardSort.Order([a, b], [new SortKey(column, false), new SortKey(BoardColumn.Level, false)])));
        // Raw descending would put 1 first; Level descending puts 2 first.
        Assert.Equal([2u, 1u], Ids(BoardSort.Order([a, b], [new SortKey(column, true), new SortKey(BoardColumn.Level, true)])));
        // The single-column sort ties them too, so they keep their input order both ways (raw would flip each).
        Assert.Equal([1u, 2u], Ids(BoardSort.Order([a, b], column, true)));
        Assert.Equal([2u, 1u], Ids(BoardSort.Order([b, a], column, false)));
    }

    /// <summary>Pairs that show one step apart, mostly on the rounding midpoint, so rounding half to even would wrongly tie them.</summary>
    public static IEnumerable<object[]> OneStepApartPairs()
    {
        var b = TestRows.Full();
        (BoardColumn, BoardRow, BoardRow, string, string)[] pairs =
        [
            (BoardColumn.Cost, b with { Cost = 10.5m }, b with { Cost = 10.49m }, "11", "10"),
            (BoardColumn.Profit, b with { Profit = -10.49m }, b with { Profit = -10.5m }, "-10", "-11"),
            (BoardColumn.Margin, b with { MarginPercent = 12.25m }, b with { MarginPercent = 12.24m }, "12.3", "12.2"),
            (BoardColumn.ProfitPerDay, b with { Profit = 10.5m, HomeSalesPerDay = 1.0 }, b with { Profit = 10.49m, HomeSalesPerDay = 1.0 }, "11", "10"),
            (BoardColumn.HomeSalesPerDay, b with { HomeSalesPerDay = 1.06 }, b with { HomeSalesPerDay = 1.04 }, "1.1", "1.0"),
            (BoardColumn.HomeSalesPerDay, b with { HomeSalesPerDay = 0.25 }, b with { HomeSalesPerDay = 0.24 }, "0.3", "0.2"),
            (BoardColumn.DcSalesPerDay, b with { DcSalesPerDay = 0.25 }, b with { DcSalesPerDay = 0.24 }, "0.3", "0.2"),
            (BoardColumn.HomeAverageSale, b with { HomeAverageSale = 100.5 }, b with { HomeAverageSale = 100.49 }, "101", "100"),
            (BoardColumn.DataAge, b with { DataAge = TimeSpan.FromMinutes(60) }, b with { DataAge = TimeSpan.FromSeconds(59 * 60 + 59) }, "1h", "59m"),
            (BoardColumn.DataAge, b with { DataAge = TimeSpan.FromHours(48) }, b with { DataAge = TimeSpan.FromMinutes(48 * 60 - 1) }, "2d", "47h"),
        ];
        foreach (var (c, higher, lower, hiText, loText) in pairs)
            yield return [c, higher, lower, hiText, loText];
    }

    [Theory]
    [MemberData(nameof(OneStepApartPairs))]
    public void Figures_that_show_differently_order_by_that_column_whatever_the_next_key(
        BoardColumn column, BoardRow higher, BoardRow lower, string higherShown, string lowerShown)
    {
        var a = higher with { ItemId = 1, Level = 10 };
        var b = lower with { ItemId = 2, Level = 90 };
        Assert.Equal(higherShown, RowFormat.Cell(a, column));
        Assert.Equal(lowerShown, RowFormat.Cell(b, column));
        // The next key points the other way each time, so only the first key can give these orders.
        Assert.Equal([2u, 1u], Ids(BoardSort.Order([a, b], [new SortKey(column, false), new SortKey(BoardColumn.Level, false)])));
        Assert.Equal([1u, 2u], Ids(BoardSort.Order([b, a], [new SortKey(column, true), new SortKey(BoardColumn.Level, true)])));
        Assert.Equal([2u, 1u], Ids(BoardSort.Order([a, b], column, true)));
        Assert.Equal([1u, 2u], Ids(BoardSort.Order([b, a], column, false)));
    }

    /// <summary>A figure the cell shows blank (not a number, infinite, too big for a decimal) for each column read from a double.</summary>
    public static IEnumerable<object[]> ShownBlankFigures()
    {
        var b = TestRows.Full();
        foreach (var bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, 1e30, -1e30 })
        {
            yield return [BoardColumn.ProfitPerDay, b with { HomeSalesPerDay = bad }];
            yield return [BoardColumn.HomeSalesPerDay, b with { HomeSalesPerDay = bad }];
            yield return [BoardColumn.DcSalesPerDay, b with { DcSalesPerDay = bad }];
            yield return [BoardColumn.HomeAverageSale, b with { HomeAverageSale = bad }];
        }
    }

    [Theory]
    [MemberData(nameof(ShownBlankFigures))]
    public void A_figure_shown_blank_sorts_as_blank(BoardColumn column, BoardRow unusable)
    {
        var bad = unusable with { ItemId = 1, Level = 10 };
        var good = TestRows.Full(2);
        Assert.Equal("", RowFormat.Cell(bad, column));
        Assert.Equal([2u, 1u], Ids(BoardSort.Order([bad, good], column, true)));
        Assert.Equal([2u, 1u], Ids(BoardSort.Order([bad, good], column, false)));
        Assert.Equal([2u, 1u], Ids(BoardSort.Order([bad, good], [new SortKey(column, false)])));
        Assert.Equal([2u, 1u], Ids(BoardSort.Order([bad, good], [new SortKey(column, true)])));
        // Like two blank rows, it ties with a null figure at that level, so the next key orders them.
        BoardRow none = TestRows.Full(3) with { Level = 90, HomeSalesPerDay = null, DcSalesPerDay = null, HomeAverageSale = null };
        Assert.Equal([3u, 1u], Ids(BoardSort.Order([bad, none], [new SortKey(column, true), new SortKey(BoardColumn.Level, true)])));
    }

    [Fact]
    public void View_with_keys_filters_then_sorts_then_cuts_and_counts_before_the_cut()
    {
        BoardRow[] rows = [R(1, 10, "Weaving"), R(2, 20) with { IsMasterBook = true }, R(3, 10, "Alchemy"), R(4, 1)];
        var view = SearchBuilder.View(rows, new SearchControls(ShowTop: 10, HideMasterBook: true),
            [new SortKey(BoardColumn.Profit, true), new SortKey(BoardColumn.Job, false)]);
        Assert.Equal([3u, 1u, 4u], Ids(view.Rows));
        Assert.Equal(3, view.Total);
    }
}
