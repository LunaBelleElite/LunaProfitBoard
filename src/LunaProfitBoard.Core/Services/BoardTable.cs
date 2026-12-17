using LunaPluginsLibrary.Tables;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>
/// The board table as the library's <see cref="TableColumn{T}"/> list, and the rules that keep the library table's header sort
/// and hidden columns in step with the board's own. <see cref="SortKeys"/> and <see cref="BoardColumns"/> stay the source of truth:
/// the table only shows the Sort by level on its header (it is single-level, as the raw table was) and never orders the rows itself.
/// </summary>
public static class BoardTable
{
    private static readonly BoardColumn[] Board = Enum.GetValues<BoardColumn>();

    /// <summary>The table's ImGui id, the raw table's, so ImGui's saved column widths and visibility carry over.</summary>
    public const string Id = "##board";

    /// <summary>The tick column.</summary>
    public const int ExportColumn = 0;

    /// <summary>The first board column; the board columns follow in <see cref="BoardColumn"/> order.</summary>
    public const int FirstDataColumn = 1;

    /// <summary>The Item column's width in pixels, before the UI scale.</summary>
    public const float NameWidth = 220f;

    /// <summary>The Crafts column's width in pixels, before the UI scale.</summary>
    public const float CraftsWidth = 90f;

    /// <summary>The Crafts quantity column, after the last board column.</summary>
    public static int CraftsColumn => FirstDataColumn + Board.Length;

    /// <summary>Every column of the table.</summary>
    public static int ColumnCount => CraftsColumn + 1;

    /// <summary>
    /// The columns: the tick column, one per board column, then Crafts. Every library column needs a sort key; the board orders
    /// its own rows (the window passes its cached view and an orderer that keeps it), so the keys only say what each column is
    /// about. The tick and Crafts columns do not sort at all (<see cref="NotSortable"/>).
    /// </summary>
    public static IReadOnlyList<TableColumn<BoardRow>> Columns()
    {
        var columns = new List<TableColumn<BoardRow>>
        {
            new("Export", r => r.Name, RowFormat.ExportHeaderTooltip, fixedWidth: true, noHide: true),
        };
        foreach (var column in Board)
        {
            var isName = column == BoardColumn.Name;
            columns.Add(new TableColumn<BoardRow>(RowFormat.Header(column), r => r.Name, RowFormat.HeaderTooltip(column),
                columnWidth: isName ? NameWidth : 0f, fixedWidth: isName, preferDescending: SortKeys.DefaultDescending(column)));
        }
        columns.Add(new TableColumn<BoardRow>("Crafts", r => r.Name, RowFormat.CraftsHeaderTooltip, columnWidth: CraftsWidth, fixedWidth: true, noHide: true));
        return columns;
    }

    /// <summary>The columns whose header does not sort: the tick and Crafts columns.</summary>
    public static IReadOnlyList<int> NotSortable => [ExportColumn, CraftsColumn];

    /// <summary>The table index of a board column.</summary>
    public static int IndexOf(BoardColumn column) => FirstDataColumn + Array.IndexOf(Board, column);

    /// <summary>The board column at a table index, or null for the tick and Crafts columns and anything out of range.</summary>
    public static BoardColumn? ColumnAt(int index)
        => index >= FirstDataColumn && index < CraftsColumn ? Board[index - FirstDataColumn] : null;

    /// <summary>The header sort the table shows for the board sort: the Sort by level only.</summary>
    public static TableSortLevels HeaderLevels(IReadOnlyList<SortKey> keys)
        => keys.Count == 0 ? TableSortLevels.Empty : TableSortLevels.FromLegacy(new TableSortChoice(IndexOf(keys[0].Column), keys[0].Descending));

    /// <summary>
    /// The board sort after a header click the table reported (its Sort by level is the clicked column and direction), through
    /// <see cref="SortKeys.FromHeader"/>. Null when there is no report, when it names no board column, or when it came in the same
    /// draw as a hiding change: the library then drops the hidden column's sort itself, which is not a click, and a hidden column
    /// still sorts the board.
    /// </summary>
    public static IReadOnlyList<SortKey>? FromClick(IReadOnlyList<SortKey> current, TableSortLevels? reported, bool hiddenChanged)
    {
        if (hiddenChanged || reported?.Primary is not { } clicked || ColumnAt(clicked.Column) is not { } column)
            return null;
        return SortKeys.FromHeader(current, column, clicked.Descending);
    }

    /// <summary>
    /// The header sort to give the table so its arrow shows the board's Sort by level, or null when it already does, or while that
    /// column is hidden: ImGui drops the sort of a column it has disabled (OI-20), so the arrow waits until the column shows.
    /// </summary>
    /// <param name="keys">The board sort.</param>
    /// <param name="hidden">The table's hidden flags, one per table column.</param>
    /// <param name="shown">The header sort the table has now.</param>
    public static TableSortLevels? LevelsToPush(IReadOnlyList<SortKey> keys, IReadOnlyList<bool> hidden, TableSortLevels shown)
    {
        var wanted = HeaderLevels(keys);
        if (wanted.Primary is not { } main || (main.Column < hidden.Count && hidden[main.Column]) || wanted.Equals(shown))
            return null;
        return wanted;
    }

    /// <summary>The board columns the table's hidden flags name; the tick and Crafts columns are not board columns.</summary>
    public static HashSet<BoardColumn> HiddenIn(IReadOnlyList<bool> hidden)
        => Board.Where(c => IndexOf(c) < hidden.Count && hidden[IndexOf(c)]).ToHashSet();

    /// <summary>True when the table's hidden flags do not match the board's hidden columns.</summary>
    public static bool HiddenDiffers(IReadOnlySet<BoardColumn> hidden, IReadOnlyList<bool> tableHidden)
        => !HiddenIn(tableHidden).SetEquals(hidden);
}
