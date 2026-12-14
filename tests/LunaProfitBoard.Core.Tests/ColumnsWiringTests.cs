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
    [InlineData("ImGui.TableSetColumnEnabled(")]
    [InlineData("ImGuiTableColumnFlags.IsEnabled")]
    [InlineData("BoardColumns.Hidden(config.HiddenColumns)")]
    [InlineData("config.HiddenColumns = BoardColumns.Names(")]
    [InlineData("BoardColumns.TakeHeaderSpec(")]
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
    [InlineData("if (BoardColumns.SyncHeaderSortNow(syncHeaderSort, pushColumns, hiddenColumns, sortKeys[0].Column))")]
    public void The_board_window_wires_the_columns_choice(string needle)
    {
        Assert.Contains(needle, Board());
    }

    [Fact]
    public void The_tick_and_Crafts_columns_cannot_be_hidden()
    {
        var text = Board();

        Assert.Matches(@"TableSetupColumn\(""Export"",[^;]*ImGuiTableColumnFlags\.NoHide", text);
        Assert.Matches(@"TableSetupColumn\(""Crafts"",[^;]*ImGuiTableColumnFlags\.NoHide", text);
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
