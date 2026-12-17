using LunaPluginsLibrary.Tables;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The board table on the library's SortableTable: its columns, and the rules that keep the library's header sort and hidden
/// columns in step with the board's own sort levels and saved hidden columns. The table itself only draws in game.
/// </summary>
public class BoardTableTests
{
    private static readonly BoardColumn[] All = Enum.GetValues<BoardColumn>();

    private static IReadOnlyList<SortKey> Keys(params (BoardColumn Column, bool Descending)[] keys)
        => keys.Select(k => new SortKey(k.Column, k.Descending)).ToList();

    private static TableSortLevels One(int column, bool descending) => TableSortLevels.FromLegacy(new TableSortChoice(column, descending));

    private static bool[] Flags(params int[] hiddenIndexes)
    {
        var flags = new bool[20];
        foreach (var i in hiddenIndexes)
            flags[i] = true;
        return flags;
    }

    [Fact]
    public void The_table_has_the_tick_column_every_board_column_then_Crafts()
    {
        var columns = BoardTable.Columns();

        Assert.Equal(20, columns.Count);
        Assert.Equal(20, BoardTable.ColumnCount);
        Assert.Equal(19, BoardTable.CraftsColumn);
        Assert.Equal("Export", columns[0].Title);
        Assert.Equal("Crafts", columns[19].Title);
        Assert.Equal(All.Select(RowFormat.Header), columns.Skip(1).Take(18).Select(c => c.Title));
        Assert.Equal("##board", BoardTable.Id);
    }

    [Fact]
    public void Every_header_has_its_Core_tooltip()
    {
        var columns = BoardTable.Columns();

        Assert.Equal(RowFormat.ExportHeaderTooltip, columns[0].Tooltip);
        Assert.Equal(RowFormat.CraftsHeaderTooltip, columns[19].Tooltip);
        Assert.Equal(All.Select(RowFormat.HeaderTooltip), columns.Skip(1).Take(18).Select(c => c.Tooltip));
    }

    // The widths are the ones the raw table set up: Item 220 px and Crafts 90 px, both scaled by the table's WidthScale; the tick
    // column fits its content; every other board column is left to the table's fixed-fit sizing.
    [Fact]
    public void Item_and_Crafts_have_fixed_widths_and_the_rest_fit()
    {
        var columns = BoardTable.Columns();

        Assert.True(columns[0].FixedWidth);
        Assert.Equal(0f, columns[0].ColumnWidth);
        Assert.True(columns[19].FixedWidth);
        Assert.Equal(90f, columns[19].ColumnWidth);
        var name = columns[BoardTable.IndexOf(BoardColumn.Name)];
        Assert.True(name.FixedWidth);
        Assert.Equal(220f, name.ColumnWidth);
        foreach (var column in All.Where(c => c != BoardColumn.Name))
        {
            Assert.False(columns[BoardTable.IndexOf(column)].FixedWidth, column.ToString());
            Assert.Equal(0f, columns[BoardTable.IndexOf(column)].ColumnWidth);
        }
        Assert.All(columns, c => Assert.False(c.NoResize));
    }

    [Fact]
    public void Only_the_tick_and_Crafts_columns_cannot_be_hidden()
    {
        var columns = BoardTable.Columns();

        Assert.True(columns[0].NoHide);
        Assert.True(columns[19].NoHide);
        Assert.All(columns.Skip(1).Take(18), c => Assert.False(c.NoHide));
    }

    [Fact]
    public void Only_the_tick_and_Crafts_columns_do_not_sort()
    {
        Assert.Equal(new[] { 0, 19 }, BoardTable.NotSortable);
        // The library accepts the list (it throws for a bad index, a repeat, or every column).
        var mask = TableNotSortable.Mask(BoardTable.NotSortable, BoardTable.ColumnCount);
        Assert.Equal(2, mask.Count(m => m));
    }

    // A first header click starts the same way as a dropdown pick: numbers highest first, Item and Job A to Z (OI-14).
    [Fact]
    public void A_first_header_click_starts_in_the_dropdowns_direction()
    {
        var columns = BoardTable.Columns();

        foreach (var column in All)
            Assert.Equal(SortKeys.DefaultDescending(column), columns[BoardTable.IndexOf(column)].PreferDescending);
        Assert.False(columns[BoardTable.IndexOf(BoardColumn.Name)].PreferDescending);
        Assert.True(columns[BoardTable.IndexOf(BoardColumn.Profit)].PreferDescending);
    }

    [Fact]
    public void Board_columns_and_table_indexes_map_both_ways()
    {
        Assert.Equal(1, BoardTable.IndexOf(BoardColumn.Name));
        Assert.Equal(7, BoardTable.IndexOf(BoardColumn.Profit));
        Assert.Equal(18, BoardTable.IndexOf(BoardColumn.Flags));
        foreach (var column in All)
            Assert.Equal(column, BoardTable.ColumnAt(BoardTable.IndexOf(column)));
        Assert.Null(BoardTable.ColumnAt(0));
        Assert.Null(BoardTable.ColumnAt(19));
        Assert.Null(BoardTable.ColumnAt(-1));
        Assert.Null(BoardTable.ColumnAt(20));
    }

    // The table is single-level: its arrow shows the Sort by level only, as the raw table's did. The then-by levels are the
    // board's own and never reach the table.
    [Fact]
    public void The_header_shows_the_Sort_by_level_only()
    {
        var levels = BoardTable.HeaderLevels(Keys((BoardColumn.Profit, true), (BoardColumn.Name, false), (BoardColumn.Level, true)));

        Assert.Equal(One(7, true), levels);
        Assert.Equal(One(1, false), BoardTable.HeaderLevels(Keys((BoardColumn.Name, false))));
    }

    // Owner rule D9: a click on the Sort by header flips it and keeps the then-by levels; any other header becomes the only level.
    [Fact]
    public void A_click_on_the_Sort_by_header_flips_it_and_keeps_the_then_by_levels()
    {
        var current = Keys((BoardColumn.Profit, true), (BoardColumn.Name, false));

        var next = BoardTable.FromClick(current, One(7, false), hiddenChanged: false);

        Assert.Equal(Keys((BoardColumn.Profit, false), (BoardColumn.Name, false)), next);
    }

    [Fact]
    public void A_click_on_another_header_makes_it_the_only_level_in_the_reported_direction()
    {
        var current = Keys((BoardColumn.Profit, true), (BoardColumn.Name, false));

        Assert.Equal(Keys((BoardColumn.Level, true)), BoardTable.FromClick(current, One(16, true), hiddenChanged: false));
        // A then-by column clicked becomes the only level too.
        Assert.Equal(Keys((BoardColumn.Name, false)), BoardTable.FromClick(current, One(1, false), hiddenChanged: false));
    }

    [Fact]
    public void A_report_equal_to_the_Sort_by_level_changes_nothing()
    {
        var current = Keys((BoardColumn.Profit, true), (BoardColumn.Name, false));

        Assert.Equal(current, BoardTable.FromClick(current, One(7, true), hiddenChanged: false));
    }

    // The library drops the sort of a column hidden from its header menu and reports the new levels; that is not a click, and a
    // hidden column still sorts the board.
    [Fact]
    public void A_report_from_hiding_a_column_is_not_a_click()
    {
        var current = Keys((BoardColumn.Profit, true));

        Assert.Null(BoardTable.FromClick(current, One(1, false), hiddenChanged: true));
    }

    [Fact]
    public void No_report_or_a_report_naming_no_board_column_is_not_a_click()
    {
        var current = Keys((BoardColumn.Profit, true));

        Assert.Null(BoardTable.FromClick(current, null, hiddenChanged: false));
        Assert.Null(BoardTable.FromClick(current, TableSortLevels.Empty, hiddenChanged: false));
        Assert.Null(BoardTable.FromClick(current, One(0, false), hiddenChanged: false));
        Assert.Null(BoardTable.FromClick(current, One(19, true), hiddenChanged: false));
    }

    [Fact]
    public void The_header_is_moved_when_it_shows_another_sort()
    {
        var keys = Keys((BoardColumn.Profit, true), (BoardColumn.Name, false));

        Assert.Equal(One(7, true), BoardTable.LevelsToPush(keys, Flags(), One(1, false)));
        Assert.Equal(One(7, true), BoardTable.LevelsToPush(keys, Flags(), One(7, false)));
        Assert.Null(BoardTable.LevelsToPush(keys, Flags(), One(7, true)));
        // A hidden then-by column changes nothing: only the Sort by level reaches the table.
        Assert.Null(BoardTable.LevelsToPush(keys, Flags(1), One(7, true)));
    }

    // OI-20: ImGui drops the sort of a column it has disabled, so the arrow waits while the Sort by column is hidden. The board
    // keeps sorting by it meanwhile, and the table keeps whatever header it fell back to.
    [Fact]
    public void The_header_waits_while_the_Sort_by_column_is_hidden()
    {
        var keys = Keys((BoardColumn.Profit, true));

        Assert.Null(BoardTable.LevelsToPush(keys, Flags(7), One(1, false)));
        Assert.Equal(One(7, true), BoardTable.LevelsToPush(keys, Flags(3), One(1, false)));
    }

    // The library's own rule for hiding the sorted column, run on the board's header: the table falls back to the first shown
    // column that sorts (Item), the board waits, and once the column shows again the board's sort is put back.
    [Fact]
    public void Hiding_and_showing_the_Sort_by_column_ends_with_the_boards_sort_on_the_header()
    {
        var keys = Keys((BoardColumn.Profit, true), (BoardColumn.Level, false));
        var mask = TableNotSortable.Mask(BoardTable.NotSortable, BoardTable.ColumnCount);
        var header = BoardTable.HeaderLevels(keys);

        var hidden = Flags(7);
        header = TableHiddenSort.Resolve(header, hidden, mask, allowUnsorted: false);
        Assert.Equal(One(1, false), header);
        Assert.Null(BoardTable.LevelsToPush(keys, hidden, header));

        var shown = Flags();
        header = TableHiddenSort.Resolve(header, shown, mask, allowUnsorted: false);
        Assert.Equal(One(7, true), BoardTable.LevelsToPush(keys, shown, header));
    }

    [Fact]
    public void The_tables_hidden_flags_name_board_columns_only()
    {
        Assert.Equal(new HashSet<BoardColumn> { BoardColumn.Name, BoardColumn.Flags }, BoardTable.HiddenIn(Flags(1, 18)));
        // The tick and Crafts columns are not board columns, whatever the flags say.
        Assert.Empty(BoardTable.HiddenIn(Flags(0, 19)));
        Assert.Empty(BoardTable.HiddenIn(Flags()));
    }

    [Fact]
    public void The_tables_hidden_flags_are_compared_with_the_saved_choice()
    {
        var saved = new HashSet<BoardColumn> { BoardColumn.Tax };

        Assert.False(BoardTable.HiddenDiffers(saved, Flags(4)));
        Assert.True(BoardTable.HiddenDiffers(saved, Flags()));
        Assert.True(BoardTable.HiddenDiffers(saved, Flags(4, 5)));
        Assert.True(BoardTable.HiddenDiffers(new HashSet<BoardColumn>(), Flags(1)));
        Assert.False(BoardTable.HiddenDiffers(new HashSet<BoardColumn>(), Flags(0, 19)));
    }

    // The table re-orders only for a new rows list, a changed count, changed levels or Invalidate. The board hands it its own
    // cached view, which View builds as a new list each time the cache is rebuilt (a new result, a control change, a sort
    // change), so every rebuild reaches the table, and an unchanged cache hands it the same list.
    [Fact]
    public void A_rebuilt_view_is_a_new_list_so_the_table_takes_it()
    {
        var rows = new List<BoardRow> { TestRows.Full(1, "A"), TestRows.Full(2, "B") };
        var controls = new SearchControls(ShowTop: 10);
        var keys = Keys((BoardColumn.Profit, true));
        var levels = BoardTable.HeaderLevels(keys);

        var first = SearchBuilder.View(rows, controls, keys).Rows;
        var rebuilt = SearchBuilder.View(rows, controls, keys).Rows;

        Assert.NotSame(first, rebuilt);
        Assert.Equal(first, rebuilt);
        Assert.True(TableReorder.Needed(first, first.Count, levels, rebuilt, levels, invalidated: false));
        Assert.False(TableReorder.Needed(first, first.Count, levels, first, levels, invalidated: false));
    }
}
