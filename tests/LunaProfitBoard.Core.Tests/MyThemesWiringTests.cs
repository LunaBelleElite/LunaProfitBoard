using System.Text.RegularExpressions;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The window cannot run under test, so this is a text guard on the My themes wiring: the settings window saves, loads and deletes
/// through the Core library, Copy and Paste theme are as before, and the plugin passes the themes folder in. A line that is only a
/// comment does not count.
/// </summary>
public class MyThemesWiringTests
{
    private static string Read(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src"))))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Regex.Replace(File.ReadAllText(Path.Combine([dir.FullName, .. parts])), @"^\s*//[^\r\n]*", "", RegexOptions.Multiline);
    }

    private static string Settings() => Read("src", "LunaProfitBoard", "Windows", "SettingsWindow.cs");

    [Fact]
    public void The_settings_window_uses_the_theme_library()
    {
        var text = Settings();
        Assert.Contains("DrawMyThemes(stored, palette);", text);
        Assert.Contains("ThemeLibraryText.Heading", text);
        Assert.Contains("ThemeLibrary.MaxNameLength", text);
        Assert.Contains("ThemeLibrary.TryCleanName(", text);
        Assert.Contains("themes.Save(name, stored)", text);
        Assert.Contains("themes!.TryLoad(themeChosen, out var loaded)", text);
        Assert.Contains("themes!.Delete(themeChosen)", text);
        Assert.Contains("SettingsText.ThemeConfirmDelete", text);
    }

    // OI-21: the list is drawn later in the same frame, and a list without the new name makes it choose the first theme, so
    // Load and Delete would act on another one.
    [Fact]
    public void A_save_relists_the_themes_before_the_list_is_drawn()
        => Assert.Matches(
            @"themes\.Save\(name, stored\);(?:(?!ImGui\.EndDisabled\(\))[\s\S])*themeNames = themes\.Names\(\);(?:(?!DrawSavedThemes)[\s\S])*ImGui\.EndDisabled\(\);",
            Settings());

    // An armed "Confirm delete" left over from earlier would delete on one later click.
    [Fact]
    public void A_save_disarms_the_delete()
        => Assert.Matches(
            @"themes\.Save\(name, stored\);(?:(?!ImGui\.EndDisabled\(\))[\s\S])*themeDeleteArmed = """";(?:(?!DrawSavedThemes)[\s\S])*ImGui\.EndDisabled\(\);",
            Settings());

    [Fact]
    public void Closing_the_window_disarms_the_delete()
        => Assert.Matches(@"override void OnClose\(\)\s*\{[^}]*themeDeleteArmed = """";", Settings());

    [Fact]
    public void Copy_and_paste_theme_are_unchanged()
    {
        var text = Settings();
        Assert.Contains("ThemeText.Serialize(stored)", text);
        Assert.Contains("ThemeText.TryParse(ImGui.GetClipboardText()", text);
    }

    [Fact]
    public void The_plugin_passes_the_themes_folder()
        => Assert.Matches(@"GetPluginConfigDirectory\(\),\s*""themes""\)", Read("src", "LunaProfitBoard", "Plugin.cs"));

    [Fact]
    public void No_drawn_text_in_the_settings_window_holds_an_id_tag()
        => Assert.DoesNotMatch(@"(?:TextUnformatted|TextDisabled|TextColored|SetTooltip|Tip)\([^;]*""[^""]*##", Settings());
}
