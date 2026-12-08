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
