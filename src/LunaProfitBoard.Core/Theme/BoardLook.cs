using LunaPluginsLibrary.Theme;

namespace LunaProfitBoard.Core.Theme;

/// <summary>What Profit Board tells the library about itself: which colours it shows, and its names.</summary>
public static class BoardLook
{
    /// <summary>
    /// The 16 colours the settings editor shows, and the six preview swatches. Button hover and Button pressed are left
    /// out (buttons are tinted from Accent here), but stay stored, pasted and resolved. No preset starts differently.
    /// </summary>
    public static ThemeProfile Profile { get; } = new(
        ThemeSlots.All.Where(s => s is not (ThemeSlot.ButtonHover or ThemeSlot.ButtonActive)).ToArray(),
        [ThemeSlot.Page, ThemeSlot.Panel, ThemeSlot.Accent, ThemeSlot.Text, ThemeSlot.Gain, ThemeSlot.Loss]);

    /// <summary>The plugin's name, shown in the settings window's title.</summary>
    public const string PluginName = "Luna Profit Board";

    /// <summary>The settings window's ImGui id, the same as before the library, so its position and size carry over.</summary>
    public const string SettingsWindowId = "LunaProfitBoardSettings";

    /// <summary>The label added to an imported theme whose name is already taken with other colours.</summary>
    public const string ImportLabel = "Profit Board";

    /// <summary>The folder, inside the plugin's config folder, where themes were saved before the shared folder.</summary>
    public const string OldThemesFolderName = "themes";
}
