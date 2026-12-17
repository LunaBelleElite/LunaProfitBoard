using System.Text.RegularExpressions;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The board table is the library's SortableTable. The window cannot run under test, so these are text guards: no raw ImGui
/// table anywhere in the source outside the library's copy, the table is made with the raw table's flags and layout and the
/// board's own ordering, and the table and the board are brought in step only after the table has drawn. Lines that are only a
/// comment do not count.
/// </summary>
public class SortableTableWiringTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src"))))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir.FullName;
    }

    private static string WithoutCommentLines(string text) => Regex.Replace(text, @"^\s*//[^\r\n]*", "", RegexOptions.Multiline);

    private static string Board() => WithoutCommentLines(File.ReadAllText(Path.Combine(Root(), "src", "LunaProfitBoard", "Windows", "BoardWindow.cs")));

    // Every .cs file under src, split by whether it is in a library copy (a Shared folder, written by the library's sync script).
    private static (List<string> Own, List<string> Copy) Sources()
    {
        var sep = Path.DirectorySeparatorChar;
        var all = Directory.EnumerateFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}bin{sep}") && !f.Contains($"{sep}obj{sep}"))
            .ToList();
        var copy = all.Where(f => f.Contains($"{sep}Shared{sep}")).ToList();
        return (all.Except(copy).ToList(), copy);
    }

    // The library's rule: a plugin draws its tables through SortableTable, so every header sorts the same way. The library's
    // copy is left out because SortableTable.cs itself begins the table.
    [Fact]
    public void No_source_outside_the_library_copy_begins_a_raw_table()
    {
        var (own, copy) = Sources();

        // The scan sees the real tree, and the left-out folder is the one that holds the library's table.
        Assert.Contains(own, f => Path.GetFileName(f) == "BoardWindow.cs");
        Assert.Contains(copy, f => Path.GetFileName(f) == "SortableTable.cs");
        var offenders = own.Where(f => File.ReadAllText(f).Contains("BeginTable(")).Select(Path.GetFileName).ToList();
        Assert.True(offenders.Count == 0, "Draw tables with the library's SortableTable: " + string.Join(", ", offenders));
    }

    // The raw table's flags, outer size, frozen header and widths, and the board's own order: the rows come in already sorted and
    // cut by the board's cache, so the table keeps them as given.
    [Theory]
    [InlineData("new SortableTable<BoardRow>(BoardTable.Id, BoardTable.Columns(), options: new SortableTableOptions<BoardRow>")]
    [InlineData("TableFlags = ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollX | ImGuiTableFlags.ScrollY | ImGuiTableFlags.Resizable")]
    [InlineData("| ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.Hideable,")]
    [InlineData("OuterSizeProvider = () => new Vector2(0f, Math.Max(ImGui.GetContentRegionAvail().Y, 120f * ImGuiHelpers.GlobalScale)),")]
    [InlineData("FreezeRows = 1,")]
    [InlineData("PushHeaderStyle = _ => ThemeStyle.PushHeaderRow(Palette),")]
    [InlineData("WidthScale = () => ImGuiHelpers.GlobalScale,")]
    [InlineData("NotSortableColumns = BoardTable.NotSortable,")]
    [InlineData("OrderLevels = (rows, _) => rows,")]
    [InlineData("ChangedLevels = levels => clickedLevels = levels,")]
    [InlineData("SetSort(clicked);")]
    [InlineData("table.Draw(rows, row => DrawRow(row, snap));")]
    public void The_board_window_makes_the_library_table_like_the_raw_one(string needle)
    {
        Assert.Contains(needle, Board());
    }

    // OI-20: ImGui drops the sort of a column it still has disabled. A column shown from the Show columns list is put into the
    // table during its draw, so the arrow may only be moved after that draw (it then moves on the next one). The header click and
    // the header menu's hiding are also taken after the draw, from what the callbacks noted.
    [Fact]
    public void The_table_is_brought_in_step_only_after_it_has_drawn()
    {
        var text = Board();

        Assert.Matches(@"table\.Draw\(rows, row => DrawRow\(row, snap\)\);\s*AfterTableDraw\(\);", text);
        Assert.Single(Regex.Matches(text, @"\bAfterTableDraw\(\);"));
        Assert.Single(Regex.Matches(text, @"\btable\.SetLevels\("));
        var body = Regex.Match(text, @"void AfterTableDraw\(\)\s*\{(?<body>.*?)\n    \}", RegexOptions.Singleline).Groups["body"].Value;
        Assert.Contains("table.SetLevels(levels);", body);
        Assert.Contains("BoardTable.FromClick(sortKeys, clickedLevels, hiddenChanged)", body);
        Assert.Contains("BoardTable.HiddenIn(flags)", body);
    }

    // The library starts each row before it calls the row drawer; a second TableNextRow would put every row's cells a row down.
    [Fact]
    public void The_board_window_leaves_starting_rows_to_the_table()
    {
        Assert.DoesNotContain("TableNextRow(", Board());
    }
}
