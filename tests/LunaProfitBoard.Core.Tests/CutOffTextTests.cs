using System.Text.RegularExpressions;
using LunaPluginsLibrary.Tables;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>When table text counts as cut off and what hovering it shows, plus a text guard on the window that uses the rules.</summary>
public class CutOffTextTests
{
    [Fact]
    public void Wider_than_the_column_is_cut()
    {
        Assert.True(CutOffText.IsCut(textWidth: 101, available: 100, itemRight: 150, visibleRight: 500));
    }

    [Fact]
    public void Half_a_pixel_over_is_not_cut()
    {
        Assert.False(CutOffText.IsCut(100.5f, 100, 150, 500));
    }

    [Fact]
    public void Running_past_the_visible_edge_is_cut()
    {
        Assert.True(CutOffText.IsCut(50, 100, 501, 500));
    }

    [Fact]
    public void Text_that_fits_is_not_cut()
    {
        Assert.False(CutOffText.IsCut(50, 100, 150, 500));
    }

    [Theory]
    [InlineData("Iron Ingot [expert]", true, null, "Iron Ingot [expert]")]
    [InlineData("A", true, "Note", "A\nNote")]
    [InlineData("A", false, "Note", "Note")]
    [InlineData("A", false, null, null)]
    public void Hover_text(string text, bool cut, string? note, string? expected)
    {
        Assert.Equal(expected, CutOffText.Hover(text, cut, note));
    }

    // Superseded 2026-12-16: was CutOffText.WithName, with the same two cases. The board's headings are drawn by the library
    // table now, so the rule pinned is the library's (TableHeaderText.Tooltip), which CutOffText.WithName was removed for.
    [Fact]
    public void A_cut_heading_names_its_column_first()
    {
        Assert.Equal("Home average sale\nTip.", TableHeaderText.Tooltip("Home average sale", "Tip.", cut: true));
        Assert.Equal("Tip.", TableHeaderText.Tooltip("Home average sale", "Tip.", cut: false));
    }

    // The widths ImGui 1.88 was measured to reserve beside a sortable heading (13 px font, frame padding 4 and 9).
    // Superseded 2026-12-16: was CutOffText.SortArrowWidth, with the same measured cases; it is the library's width now.
    [Theory]
    [InlineData(13f, 4f, 12f)]
    [InlineData(13f, 9f, 17f)]
    public void The_sort_arrow_takes_what_ImGui_reserves(float fontSize, float framePaddingX, float expected)
    {
        Assert.Equal(expected, TableHeaderText.SortArrowWidth(fontSize, framePaddingX));
    }

    // The window cannot run under test, so this is a text guard. Lines that are only a comment do not count.
    private static string Board()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src"))))
            dir = dir.Parent;
        Assert.NotNull(dir);
        var text = File.ReadAllText(Path.Combine(dir.FullName, "src", "LunaProfitBoard", "Windows", "BoardWindow.cs"));
        return Regex.Replace(text, @"^\s*//[^\r\n]*", "", RegexOptions.Multiline);
    }

    [Theory]
    [InlineData("CutOffText.IsCut(ImGui.GetItemRectSize().X, available, ImGui.GetItemRectMax().X,")]
    [InlineData("var available = ImGui.GetContentRegionAvail().X;")]
    [InlineData("nameCut = CutNow(available);")]
    [InlineData("CutOffText.Hover(RowFormat.Cell(row, BoardColumn.Name, player), nameCut, note) is { } text) ShowFullText(text);")]
    [InlineData("else if (hovered && CutNow(available))")]
    [InlineData("ImGui.SetTooltip(RowFormat.FlagTooltip(row.Flags));")]
    // Superseded 2026-12-16 (the board table moved to the library's SortableTable): five heading rows were here,
    // "CutOffText.WithName(", "var arrow = i >= FirstDataColumn && i - FirstDataColumn < Columns.Length",
    // "CutOffText.SortArrowWidth(ImGui.GetFontSize(), metrics.FramePadding.X)",
    // "CutOffText.IsCut(nameWidth + arrow, available + metrics.CellPadding.X," and
    // "ImGui.GetCursorScreenPos().X + nameWidth, VisibleRight());". The library draws the headings and, with this option, names a
    // cut-off heading's column first with the same arrow room (TableHeaderText; the two tests below now pin it).
    [InlineData("CutHeaderText = true,")]
    public void The_board_window_uses_the_cut_off_rules(string needle)
    {
        Assert.Contains(needle, Board());
    }

    // Item and job names are game text: drawn unformatted, so a percent sign is only a percent sign.
    [Fact]
    public void The_full_text_hover_is_wrapped_and_never_formatted()
    {
        var body = Regex.Match(Board(), @"void ShowFullText\(string text\)\s*\{(?<body>[^}]*)\}").Groups["body"].Value;

        Assert.Contains("ImGui.BeginTooltip();", body);
        Assert.Contains("ImGui.PushTextWrapPos(360f * ImGuiHelpers.GlobalScale);", body);
        Assert.Contains("ImGui.TextUnformatted(text);", body);
        Assert.Contains("ImGui.PopTextWrapPos();", body);
        Assert.Contains("ImGui.EndTooltip();", body);
        Assert.DoesNotContain("SetTooltip", body);
    }
}
