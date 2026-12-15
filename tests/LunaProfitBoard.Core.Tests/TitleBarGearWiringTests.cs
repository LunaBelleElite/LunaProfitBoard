using System.Text.RegularExpressions;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The window cannot run under test, so this is a text guard on the settings gear in the board window's title bar: it is the
/// library's SettingsGear, with Profit Board's own words, added beside the Settings button and not instead of it. Lines that
/// are only a comment do not count.
/// </summary>
// Superseded 2026-12-15 (ver-1.3.0.0): the first four needles pinned a hand-written TitleBarButton (icon, click, tooltip);
// the library's SettingsGear owns those now, so one needle names the call and the words it is given, and a new needle
// refuses a second, hand-written button. The Settings button needle is unchanged.
public class TitleBarGearWiringTests
{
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
    [InlineData("SettingsGear.AddTo(this, openSettings, SettingsText.ButtonTooltip);")]
    [InlineData("ImGui.Button(SettingsText.Button + \"###openSettings\")")]
    public void The_board_window_has_a_settings_gear_in_its_title_bar(string needle)
    {
        Assert.Contains(needle, Board());
    }

    [Fact]
    public void The_board_window_does_not_make_a_title_bar_button_of_its_own()
    {
        Assert.DoesNotContain("new TitleBarButton", Board());
    }
}
