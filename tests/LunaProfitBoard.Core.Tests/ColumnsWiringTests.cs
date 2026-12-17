using System.Text.RegularExpressions;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The window cannot run under test, so this is a text guard on the Show columns wiring: columns are hidden with ImGui's own
/// table visibility (so every column keeps its index), the tick and Crafts columns cannot be hidden, the choice is saved through
/// Core and read back from ImGui's heading menu, a hidden cell is skipped, a header sort is taken only through Core's rule, and
/// no drawn text carries an ImGui id tag. Lines that are only a comment do not count.
/// </summary>
public class ColumnsWiringTests
{
    private static string Read(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src"))))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Regex.Replace(File.ReadAllText(Path.Combine([dir.FullName, .. parts])), @"^\s*//[^\r\n]*", "", RegexOptions.Multiline);
    }

    private static string Board() => Read("src", "LunaProfitBoard", "Windows", "BoardWindow.cs");

    [Theory]
    [InlineData("ImGuiTableFlags.Hideable")]
    // Superseded 2026-12-16 (the board table moved to the library's SortableTable): was "ImGui.TableSetColumnEnabled(", the
    // window's own push. The saved choice now goes to the library table, which enables the columns itself.
    [InlineData("table.SetColumnHidden(BoardTable.IndexOf(column), hiddenColumns.Contains(column));")]
    // Superseded 2026-12-16: was "ImGuiTableColumnFlags.IsEnabled", the window's own read-back. The library reads ImGui back and
    // reports a header-menu change; the window takes it after the draw.
    [InlineData("HiddenChanged = hidden => menuHidden = hidden.ToArray()")]
    [InlineData("BoardTable.HiddenIn(flags)")]
    [InlineData("BoardTable.HiddenDiffers(hiddenColumns, table.Hidden)")]
    [InlineData("BoardColumns.Hidden(config.HiddenColumns)")]
    [InlineData("config.HiddenColumns = BoardColumns.Names(")]
    // Retired 2026-12-16: "BoardColumns.TakeHeaderSpec(". The library holds back ImGui's own sort moves for two frames after a
    // visibility change and never reports a hidden column, so the window has no header spec to judge.
    [InlineData("BoardColumns.Normalize(")]
    [InlineData("BoardColumns.Toggle(")]
    [InlineData("BoardColumns.ButtonText(")]
    [InlineData("BoardColumns.ListHeading")]
    [InlineData("BoardColumns.ButtonTooltip")]
    [InlineData("BoardColumns.ShowAll")]
    [InlineData("ThemeStyle.PushOutline(Palette)")]
    [InlineData("if (!ImGui.TableNextColumn()) continue;")]
    // Superseded 2026-12-14 (OI-20): was "!hiddenColumns.Contains(sortKeys[0].Column)", the window's own test, which did not
    // wait for a pending visibility change. The rule is now in BoardColumns and this pins the call with all it is given.
    // Superseded 2026-12-16: was "if (BoardColumns.SyncHeaderSortNow(syncHeaderSort, pushColumns, hiddenColumns, sortKeys[0].Column))".
    // The wait while the Sort by column is hidden is in BoardTable.LevelsToPush; the wait for a pending list choice is the call
    // running after the table has drawn (SortableTableWiringTests).
    [InlineData("if (BoardTable.LevelsToPush(sortKeys, table.Hidden, table.Levels) is { } levels)")]
    public void The_board_window_wires_the_columns_choice(string needle)
    {
        Assert.Contains(needle, Board());
    }

    // Superseded 2026-12-16: was a match of TableSetupColumn("Export", ...NoHide) and TableSetupColumn("Crafts", ...NoHide) in the
    // window. The columns are now BoardTable.Columns(), drawn by the library table, and the flags are read off the real list.
    [Fact]
    public void The_tick_and_Crafts_columns_cannot_be_hidden()
    {
        Assert.Contains("new SortableTable<BoardRow>(BoardTable.Id, BoardTable.Columns()", Board());
        var columns = LunaProfitBoard.Core.Services.BoardTable.Columns();
        Assert.Equal(("Export", true), (columns[0].Title, columns[0].NoHide));
        Assert.Equal(("Crafts", true), (columns[^1].Title, columns[^1].NoHide));
    }

    [Fact]
    public void Hidden_columns_are_saved_as_a_list_of_names()
    {
        var text = Read("src", "LunaProfitBoard", "Configuration.cs");

        Assert.Contains("public List<string> HiddenColumns", text);
        Assert.Contains("HiddenColumns ??= new();", text);
    }

    // ImGui hides everything after "##" in a label, so a drawn text holding one would be cut short; widget ids may hold it.
    [Fact]
    public void No_drawn_text_in_the_board_window_holds_an_id_tag()
    {
        var hits = Regex.Matches(Board(), @"(?:AddText|TextUnformatted|TextDisabled|SetTooltip|CalcTextSize)\([^;]*""[^""]*##")
            .Select(m => m.Value)
            .ToList();

        Assert.True(hits.Count == 0, string.Join(Environment.NewLine, hits));
    }
}
