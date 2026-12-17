using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The Show columns rules: which columns the list offers, the button and list words, how the hidden set is saved and read back,
/// and that at least one board column always shows.
/// </summary>
public class BoardColumnsTests
{
    private static readonly BoardColumn[] All = Enum.GetValues<BoardColumn>();

    [Fact]
    public void Hideable_is_every_board_column_in_order()
    {
        Assert.Equal(All, BoardColumns.Hideable);
        // The plan said 19; BoardColumn has 18 values (counted 2026-12-14). The tick and Crafts columns are not board columns.
        Assert.Equal(18, BoardColumns.Hideable.Count);
    }

    [Fact]
    public void Button_text_counts_the_shown_columns()
    {
        Assert.Equal("Show columns (all)", BoardColumns.ButtonText(0));
        Assert.Equal("Show columns (16 of 18)", BoardColumns.ButtonText(2));
        Assert.Equal("Show columns (1 of 18)", BoardColumns.ButtonText(17));
    }

    [Fact]
    public void Fixed_texts_are_pinned()
    {
        Assert.Equal("Tick the columns to show", BoardColumns.ListHeading);
        Assert.Equal("Show all", BoardColumns.ShowAll);
        Assert.Equal("Shows every column again.", BoardColumns.ShowAllTooltip);
        Assert.Equal(
            "Choose which columns the table shows. At least one stays, and the tick and Crafts columns always show. Right-clicking a column heading offers the same choice. An outline means some are hidden.",
            BoardColumns.ButtonTooltip);
    }

    [Fact]
    public void No_text_holds_an_id_tag()
    {
        for (var hidden = 0; hidden <= All.Length; hidden++)
            Assert.DoesNotContain("##", BoardColumns.ButtonText(hidden));
        Assert.DoesNotContain("##", BoardColumns.ListHeading);
        Assert.DoesNotContain("##", BoardColumns.ShowAll);
        Assert.DoesNotContain("##", BoardColumns.ShowAllTooltip);
        Assert.DoesNotContain("##", BoardColumns.ButtonTooltip);
        foreach (var column in All)
            Assert.DoesNotContain("##", RowFormat.Header(column));
    }

    [Fact]
    public void Hidden_reads_saved_names_and_ignores_unknown_ones()
    {
        Assert.Equal(
            new HashSet<BoardColumn> { BoardColumn.Tax, BoardColumn.Level },
            BoardColumns.Hidden(new[] { "Tax", "Bogus", null, "Level" }));
        Assert.Empty(BoardColumns.Hidden(null));
    }

    [Fact]
    public void A_saved_list_hiding_everything_shows_the_item()
    {
        var hidden = BoardColumns.Hidden(All.Select(c => (string?)c.ToString()));

        Assert.Equal(All.Where(c => c != BoardColumn.Name).ToHashSet(), hidden);
    }

    [Fact]
    public void Names_are_in_table_order_without_repeats()
    {
        Assert.Equal(
            new List<string> { "Tax", "Level" },
            BoardColumns.Names(new[] { BoardColumn.Level, BoardColumn.Tax, BoardColumn.Level }));
    }

    [Fact]
    public void The_last_shown_column_cannot_be_hidden()
    {
        var hidden = All.Where(c => c != BoardColumn.Profit).ToHashSet();

        var unchanged = BoardColumns.Toggle(hidden, BoardColumn.Profit, show: false);
        Assert.Equal(hidden, unchanged);
        Assert.NotSame(hidden, unchanged);

        var shown = BoardColumns.Toggle(hidden, BoardColumn.Tax, show: true);
        Assert.DoesNotContain(BoardColumn.Tax, shown);
        Assert.Equal(hidden.Count - 1, shown.Count);
        // The input is not changed.
        Assert.Contains(BoardColumn.Tax, hidden);
    }

    [Fact]
    public void A_column_can_be_hidden_while_others_stay_shown()
    {
        var next = BoardColumns.Toggle(new HashSet<BoardColumn>(), BoardColumn.Tax, show: false);

        Assert.Equal(new HashSet<BoardColumn> { BoardColumn.Tax }, next);
    }

    [Fact]
    public void From_the_table_keeps_one_shown()
    {
        Assert.Equal(All.Where(c => c != BoardColumn.Name).ToHashSet(), BoardColumns.Normalize(All));
        Assert.Equal(new HashSet<BoardColumn> { BoardColumn.Tax }, BoardColumns.Normalize(new[] { BoardColumn.Tax }));
    }

    // Retired 2026-12-16 with BoardColumns.TakeHeaderSpec and BoardColumns.SyncHeaderSortNow, when the board table moved to the
    // library's SortableTable: A_header_spec_is_taken_only_when_shown_and_settled (the library holds back ImGui's own sort moves
    // for two frames after a visibility change and never reports a hidden column) and the OI-20 theory
    // The_header_arrow_is_synced_only_once_the_table_shows_the_sorted_column, superseded by
    // BoardTableTests.The_header_waits_while_the_Sort_by_column_is_hidden and the after-draw order pinned in
    // SortableTableWiringTests.The_table_is_brought_in_step_only_after_it_has_drawn.
}
