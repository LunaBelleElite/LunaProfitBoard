using System.Text.RegularExpressions;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// Every window of the plugin must be themed, and only ThemeStyle may push style. The window code cannot run under test, so this
/// is a text guard over the plugin source, with comments removed so that a commented-out call does not count.
/// </summary>
public class WindowThemeTests
{
    private const string Theming = "ThemeStyle.cs";

    // A class whose base is Dalamud's Window: plain, generic, with a primary constructor, or with the base name qualified.
    private const string WindowClass =
        @"\bclass\s+\w+(?:\s*<[^>{};]*>)?(?:\s*\([^{};]*?\))?\s*:\s*(?:global::)?(?:Dalamud\.Interface\.Windowing\.)?Window\b";

    private static string PluginDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src"))))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "src", "LunaProfitBoard");
    }

    private static string WithoutComments(string text) => Regex.Replace(
        text, @"(""(?:\\.|[^""\\\r\n])*"")|//[^\r\n]*|/\*.*?\*/", m => m.Groups[1].Success ? m.Value : " ", RegexOptions.Singleline);

    // The library's copy (src/LunaProfitBoard/Shared, written by its sync script, never edited here) draws its own settings
    // window and widgets with their own pushes and colours. Three guards leave it out; LibraryCopyTests proves nothing else
    // is in that folder, and SettingsLookWiringTests guards how Profit Board styles the library's window.
    private static bool IsLibraryCopy(string file) =>
        Path.GetRelativePath(PluginDir(), file).StartsWith("Shared" + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    private static List<(string Name, string Code)> Sources(bool libraryCopy = true)
    {
        var sep = Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(PluginDir(), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}bin{sep}") && !f.Contains($"{sep}obj{sep}"))
            .Where(f => libraryCopy || !IsLibraryCopy(f))
            .Select(f => (Path.GetFileName(f), WithoutComments(File.ReadAllText(f))))
            .ToList();
    }

    private static string Source(string name) => Sources().Single(s => s.Name == name).Code;

    /// <summary>The bodies, braced or expression-bodied, of every method whose declaration matches.</summary>
    private static List<string> Bodies(string code, string declaration)
    {
        var bodies = new List<string>();
        foreach (Match m in Regex.Matches(code, declaration))
        {
            var i = m.Index + m.Length;
            while (i < code.Length && code[i] != '{' && !(code[i] == '=' && code[i + 1] == '>'))
                i++;
            var braced = code[i] == '{';
            var depth = 0;
            var end = i;
            for (; end < code.Length; end++)
            {
                if (code[end] == '{') depth++;
                else if (code[end] == '}' && --depth == 0 && braced) break;
                else if (code[end] == ';' && depth == 0 && !braced) break;
            }

            bodies.Add(code[i..(end + 1)]);
        }

        return bodies;
    }

    private static void NoHits(string pattern, string why, bool libraryCopy = true)
    {
        var hits = Sources(libraryCopy)
            .Where(s => s.Name != Theming)
            .SelectMany(s => Regex.Matches(s.Code, pattern).Select(m => $"{s.Name}: {m.Value.Trim()}"))
            .ToList();

        Assert.True(hits.Count == 0, why + Environment.NewLine + string.Join(Environment.NewLine, hits));
    }

    // Renamed 2026-12-15 (ver-1.3.0.0), was The_theme_guard_finds_both_windows: SettingsWindow.cs is deleted and the library's
    // LunaSettingsWindow draws the settings. The guard must still see the board window, must not find a Profit Board settings
    // window of its own, and the library's window may be found only inside the Shared copy (SettingsLookWiringTests guards
    // how it is styled).
    [Fact]
    public void The_theme_guard_finds_the_board_window_and_leaves_the_library_window_to_its_look()
    {
        var windows = Sources().Where(s => Regex.IsMatch(s.Code, WindowClass)).Select(s => s.Name).ToList();
        var outsideTheCopy = Sources(libraryCopy: false).Where(s => Regex.IsMatch(s.Code, WindowClass)).Select(s => s.Name).ToList();

        Assert.Contains("BoardWindow.cs", windows);
        Assert.DoesNotContain("SettingsWindow.cs", windows);
        Assert.Contains("LunaSettingsWindow.cs", windows);
        Assert.DoesNotContain("LunaSettingsWindow.cs", outsideTheCopy);
    }

    [Fact]
    public void Every_window_pushes_the_theme_in_PreDraw_pops_it_in_PostDraw_and_draws_in_body_text()
    {
        foreach (var (name, code) in Sources(libraryCopy: false))
        {
            var count = Regex.Matches(code, WindowClass).Count;
            if (count == 0)
                continue;

            var preDraw = Bodies(code, @"\boverride\s+void\s+PreDraw\s*\(\s*\)");
            var postDraw = Bodies(code, @"\boverride\s+void\s+PostDraw\s*\(\s*\)");
            var draw = Bodies(code, @"\boverride\s+void\s+Draw\s*\(\s*\)");

            // One of each per window class, so a second class in a themed file cannot hide behind the first.
            Assert.True(preDraw.Count(b => b.Contains("ThemeStyle.PushWindow(")) == count, name + " has a window whose PreDraw does not push the theme");
            Assert.True(postDraw.Count(b => Regex.IsMatch(b, @"\bstyle\??\.Dispose\(\)")) == count, name + " has a window whose PostDraw does not pop the theme");
            // Before the first ImGui call, so nothing is drawn in the title bar's text colour, and in a using, so it pops.
            Assert.True(
                draw.Count(b => Regex.IsMatch(b, @"^\{(?:(?!ImGui\.|\breturn\b)[\s\S])*?\busing\s+var\s+\w+\s*=\s*style!?\??\.PushBody\(\)\s*;")) == count,
                name + " has a window whose Draw does not start with a using of PushBody");
        }
    }

    [Fact]
    public void Only_ThemeStyle_pushes_or_pops_style()
    {
        NoHits(@"\b(?:Push|Pop)Style(?:Color|Var)\w*|\bImRaii\s*\.\s*\w*(?:Color|Style)\w*",
            "Push and pop style only through ThemeStyle:", libraryCopy: false);
    }

    [Fact]
    public void No_plugin_source_outside_ThemeStyle_holds_a_colour_of_its_own()
    {
        NoHits(@"\bVector4\b|\bImGuiColors\b|\b0x(?=[0-9A-Fa-f_]*[A-Fa-f0-9]{6})[0-9A-Fa-f_]{6,}[uU]?\b",
            "Take colours from the palette, through ThemeStyle:", libraryCopy: false);
        // Also catches a colour written without naming its type, such as TextColored(new(1, 0, 0, 1), ...).
        NoHits(@"\bTextColored\s*\((?!\s*ThemeStyle\.ToVector\()[^;]*", "TextColored takes a palette colour through ThemeStyle.ToVector:", libraryCopy: false);
    }

    [Fact]
    public void No_plugin_source_opens_a_window_of_its_own()
    {
        // A window begun by hand, or drawn from another window base class, would not be seen by the checks above.
        NoHits(@"\bImGui\s*\.\s*Begin\s*\(", "Draw windows as Window subclasses, so they are themed:");
    }

    [Fact]
    public void The_header_row_scope_pops_as_many_colours_as_it_pushes()
    {
        var body = Assert.Single(Bodies(Source(Theming), @"\bIDisposable\s+PushHeaderRow\s*\([^)]*\)"));

        var pushed = Regex.Matches(body, @"\bImGui\.PushStyleColor\(").Count;
        var popped = int.Parse(Regex.Match(body, @"new ColourScope\((\d+)\)").Groups[1].Value);
        Assert.Equal(pushed, popped);
    }

    [Fact]
    public void The_outline_scope_pops_what_it_pushes()
    {
        var code = Source(Theming);
        var body = Assert.Single(Bodies(code, @"\bIDisposable\s+PushOutline\s*\([^)]*\)"));

        Assert.Single(Regex.Matches(body, @"\bImGui\.PushStyleColor\("));
        Assert.Single(Regex.Matches(body, @"\bImGui\.PushStyleVar\("));
        Assert.Contains("new OutlineScope()", body);
        var scope = Assert.Single(Bodies(code, @"\bclass\s+OutlineScope\b[^{]*"));
        Assert.Contains("ImGui.PopStyleVar(1);", scope);
        Assert.Contains("ImGui.PopStyleColor(1);", scope);
    }

    [Fact]
    public void The_window_scope_counts_every_colour_and_variable_it_pushes()
    {
        var code = Source(Theming);
        var body = Assert.Single(Bodies(code, @"\bWindowScope\s+PushWindow\s*\([^)]*\)"));

        // The list, plus one more Text push for the title bar.
        Assert.Equal(2, Regex.Matches(body, @"\bPushStyleColor\(").Count);
        Assert.Single(Regex.Matches(body, @"\bPushStyleVar\("));
        Assert.Contains("new WindowScope(p, colours.Length + 1, vars.Length)", body);
        Assert.Contains("ImGui.PopStyleVar(vars);", code);
        Assert.Contains("ImGui.PopStyleColor(colours);", code);
        // The body text colour is either popped by its own scope or added to the window scope's count, never dropped.
        Assert.Matches(@"IsPopupOpen\(DalamudWindowMenu\)\)\s*window\.colours\+\+;\s*else\s*ImGui\.PopStyleColor\(1\);", code);
    }

    [Fact]
    public void The_installer_settings_button_is_hooked_and_unhooked_and_opens_settings()
    {
        var code = Source("Plugin.cs");

        var added = Assert.Single(Regex.Matches(code, @"UiBuilder\.OpenConfigUi\s*\+=\s*(\w+)\s*;")).Groups[1].Value;
        var removed = Assert.Single(Regex.Matches(code, @"UiBuilder\.OpenConfigUi\s*-=\s*(\w+)\s*;")).Groups[1].Value;
        Assert.Equal(added, removed);
        Assert.Equal("OpenSettings", added);
        Assert.Matches(@"void\s+OpenSettings\(\)\s*=>\s*settingsWindow\.IsOpen\s*=\s*true\s*;", code);
        Assert.Contains("windowSystem.AddWindow(settingsWindow);", code);
    }
}
