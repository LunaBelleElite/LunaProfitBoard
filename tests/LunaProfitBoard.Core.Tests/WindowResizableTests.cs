using System.Text.RegularExpressions;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// Every window of the plugin must be resizable by the user. The window code cannot run under test, so this is a text guard over
/// the plugin source: no flag that blocks resizing, and every Window subclass sets a first-use size and size limits.
/// </summary>
public class WindowResizableTests
{
    private static readonly string[] Blocking = ["NoResize", "AlwaysAutoResize", "NoSavedSettings"];

    private static string PluginDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src"))))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "src", "LunaProfitBoard");
    }

    private static List<string> PluginSources()
    {
        var sep = Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(PluginDir(), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}bin{sep}") && !f.Contains($"{sep}obj{sep}"))
            .ToList();
    }

    [Fact]
    public void No_plugin_source_uses_a_flag_that_stops_a_window_being_resized()
    {
        // 2026-12-16: the library copy under Shared is not ours to edit and its table uses the column flag NoResize, not a window
        // flag, so the copy is left out (as in WindowThemeTests). Its own windows are checked by the library.
        var sep = Path.DirectorySeparatorChar;
        var hits = PluginSources()
            .Where(f => !f.Contains($"{sep}Shared{sep}"))
            .SelectMany(f => Blocking.Where(t => File.ReadAllText(f).Contains(t)).Select(t => $"{Path.GetFileName(f)} contains {t}"))
            .ToList();

        Assert.True(hits.Count == 0, string.Join(Environment.NewLine, hits));
    }

    [Fact]
    public void Every_window_subclass_sets_a_first_use_size_and_a_minimum_and_maximum()
    {
        var windows = PluginSources().Where(f => Regex.IsMatch(File.ReadAllText(f), @"class\s+\w+\s*:\s*Window\b")).ToList();

        Assert.NotEmpty(windows);
        foreach (var file in windows)
        {
            var text = File.ReadAllText(file);
            var name = Path.GetFileName(file);
            Assert.True(text.Contains("SizeCondition = ImGuiCond.FirstUseEver"), name + " has no first-use size");
            Assert.True(text.Contains("MinimumSize = "), name + " has no minimum size");
            Assert.True(text.Contains("MaximumSize = "), name + " has no maximum size");
        }
    }

    [Fact]
    public void The_scan_finds_the_board_window()
    {
        Assert.Contains(PluginSources().Select(Path.GetFileName), n => n == "BoardWindow.cs");
    }
}
