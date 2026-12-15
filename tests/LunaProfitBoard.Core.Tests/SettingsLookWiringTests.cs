using System.Text.RegularExpressions;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The library's settings window is excluded from three WindowThemeTests guards, so this is what guards how Profit Board
/// styles it: the window and body pushes go through ThemeStyle, the words and error colour are Profit Board's, and the plugin
/// builds the window, adds it, and disposes it before the windows go. The window cannot run under test, so these are text
/// guards. A line that is only a comment does not count.
/// </summary>
public class SettingsLookWiringTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src"))))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir.FullName;
    }

    private static string Strip(string text) => Regex.Replace(text, @"^\s*//[^\r\n]*", "", RegexOptions.Multiline);

    private static string Plugin(string file) => Strip(File.ReadAllText(Path.Combine(Root(), "src", "LunaProfitBoard", file)));

    private static string Look() => Plugin(Path.Combine("Windows", "SettingsLook.cs"));

    [Theory]
    [InlineData("ThemeStyle.PushWindow(ThemeStyle.PaletteFor(")]
    [InlineData(".PushBody()")]
    [InlineData("SlotTip = SettingsText.SlotTooltip,")]
    [InlineData("GroupTitle = SettingsText.GroupTitle,")]
    [InlineData("AppearanceTabTip = SettingsText.Intro,")]
    [InlineData("ErrorColour = t => ThemeStyle.PaletteFor(t).Loss,")]
    [InlineData("WindowId = BoardLook.SettingsWindowId,")]
    [InlineData("PluginName = BoardLook.PluginName,")]
    [InlineData("Profile = BoardLook.Profile,")]
    [InlineData("GetTheme = () => config.Theme,")]
    public void The_settings_look_styles_and_words_the_library_window_in_Profit_Boards_own_way(string needle)
    {
        Assert.Contains(needle, Look());
    }

    [Fact]
    public void The_settings_look_leaves_every_push_to_ThemeStyle()
    {
        // The body push is the window scope's own, so it pops with it; nothing here talks to ImGui.
        Assert.DoesNotMatch(@"\bImGui\b", Look());
    }

    [Theory]
    [InlineData("settingsWindow = new LunaSettingsWindow(SettingsLook.Build(configuration, themesFolder), Log);")]
    [InlineData("windowSystem.AddWindow(settingsWindow);")]
    [InlineData("Step(\"save theme\", settingsWindow.Dispose);")]
    public void The_plugin_builds_adds_and_disposes_the_settings_window(string needle)
    {
        Assert.Contains(needle, Plugin("Plugin.cs"));
    }

    // Dispose saves a pending edit; it must run while the window system still has the window.
    [Fact]
    public void The_settings_window_is_disposed_before_the_windows_are_removed()
        => Assert.Matches(@"settingsWindow\.Dispose\);[\s\S]*Step\(""remove windows""", Plugin("Plugin.cs"));

    [Fact]
    public void The_old_settings_window_is_gone()
        => Assert.False(File.Exists(Path.Combine(Root(), "src", "LunaProfitBoard", "Windows", "SettingsWindow.cs")));

    // The palette cache and the window both read the theme object in Configuration; if another file swapped in a new
    // object the cache would still rebuild (it compares the reference), but the window would be editing a stale one.
    [Fact]
    public void Only_Configuration_assigns_the_stored_theme()
    {
        var hits = Directory.EnumerateFiles(Path.Combine(Root(), "src", "LunaProfitBoard"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}Shared{Path.DirectorySeparatorChar}") && Path.GetFileName(f) != "Configuration.cs"
                && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => Regex.IsMatch(Strip(File.ReadAllText(f)), @"\bTheme\s*=(?!=)"))
            .Select(Path.GetFileName)
            .ToList();
        Assert.True(hits.Count == 0, "Only Configuration.cs assigns Theme: " + string.Join(", ", hits));
    }
}
