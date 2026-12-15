using System.Text.RegularExpressions;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The settings window is the library's now, and it saves, loads and deletes themes itself (the library's own suite tests
/// that). What stays Profit Board's is where the themes live: the plugin uses the folder shared by every Luna plugin, and
/// copies its old themes folder into it. The window cannot run under test, so these are text guards on Plugin.cs. A line that
/// is only a comment does not count.
/// </summary>
// Superseded 2026-12-15 (ver-1.3.0.0): the six guards on Windows/SettingsWindow.cs (uses_the_theme_library, relists,
// disarms on save, disarms on close, copy_and_paste, no id tag) and The_plugin_passes_the_themes_folder (the literal
// "themes" folder) described code that no longer exists; SettingsWindow.cs is deleted and the library draws My themes.
public class MyThemesWiringTests
{
    private static string Plugin()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src"))))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Regex.Replace(File.ReadAllText(Path.Combine(dir.FullName, "src", "LunaProfitBoard", "Plugin.cs")), @"^\s*//[^\r\n]*", "", RegexOptions.Multiline);
    }

    [Fact]
    public void The_plugin_uses_the_themes_folder_shared_by_every_Luna_plugin()
        => Assert.Contains("ThemeLibrary.SharedFolder(PluginInterface.GetPluginConfigDirectory())", Plugin());

    [Fact]
    public void The_plugin_copies_its_old_themes_folder_into_the_shared_one()
    {
        var text = Plugin();
        Assert.Matches(@"\.ImportFrom\(\s*Path\.Combine\([^;]*BoardLook\.OldThemesFolderName\)\s*,\s*BoardLook\.ImportLabel\)", text);
        // The old folder is never written to or deleted by the plugin.
        Assert.DoesNotContain("Directory.Delete", text);
    }

    [Fact]
    public void The_plugin_passes_the_shared_folder_to_the_settings_look()
        => Assert.Matches(@"SettingsLook\.Build\(configuration,\s*themesFolder\)", Plugin());

    [Fact]
    public void A_failed_theme_step_is_logged_by_its_kind_and_never_by_its_message()
    {
        var text = Plugin();
        Assert.Contains("Log.Warning(\"Themes: the {Step} step failed ({Kind})\", step, ex.GetType().Name)", text);
        Assert.DoesNotMatch(@"Themes: [^;]*ex\.Message", text);
    }
}
