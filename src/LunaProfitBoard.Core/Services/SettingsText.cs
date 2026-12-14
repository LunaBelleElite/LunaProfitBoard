using LunaProfitBoard.Core.Theme;

namespace LunaProfitBoard.Core.Services;

/// <summary>The wording of the settings window and of the board button that opens it.</summary>
public static class SettingsText
{
    /// <summary>The settings window's title.</summary>
    public const string WindowTitle = "Luna Profit Board: settings";

    /// <summary>The label of the board button that opens the settings window.</summary>
    public const string Button = "Settings";

    /// <summary>The hover text of that button.</summary>
    public const string ButtonTooltip = "Opens the settings window, where you choose how the plugin looks.";

    /// <summary>The line at the top of the settings window.</summary>
    public const string Intro = "Choose how Luna Profit Board looks. Changes show straight away.";

    /// <summary>The heading of the appearance section.</summary>
    public const string Appearance = "Appearance";

    /// <summary>The preset dropdown.</summary>
    public const string PresetTooltip = "Picks the starting colours. Colours you changed yourself are kept.";

    /// <summary>The label of the preset dropdown.</summary>
    public const string PresetLabel = "Preset";

    /// <summary>The words beside the preview swatches.</summary>
    public const string PreviewLabel = "Preview";

    /// <summary>The label of the reset button beside a single changed colour.</summary>
    public const string SlotReset = "Reset";

    /// <summary>The label of the reset to preset button.</summary>
    public const string ResetToPreset = "Reset to preset";

    /// <summary>The label of the copy theme button.</summary>
    public const string CopyTheme = "Copy theme as text";

    /// <summary>The label of the paste theme button.</summary>
    public const string PasteTheme = "Paste theme";

    /// <summary>The reset to preset button.</summary>
    public const string ResetToPresetTooltip = "Removes every colour you changed and goes back to the chosen preset.";

    /// <summary>The reset button beside a single changed colour.</summary>
    public const string SlotResetTooltip = "Puts this colour back to the one the preset uses.";

    /// <summary>The copy theme button.</summary>
    public const string CopyThemeTooltip = "Copies this theme to the clipboard as text, so you can share it or keep a backup.";

    /// <summary>The paste theme button.</summary>
    public const string PasteThemeTooltip = "Applies a theme you copied from this window. Your current colours are replaced.";

    /// <summary>Stub.</summary>
        /// <summary>Shown when the clipboard does not hold a theme.</summary>
    public const string PasteFailed = "That isn't a theme. Copy one from this window.";

    /// <summary>The hover text of the My themes heading.</summary>
    public const string MyThemesTooltip = "Themes you save are kept as small files of their own, so a settings reset does not remove them.";

    /// <summary>The name box for saving a theme.</summary>
    public const string ThemeNameTooltip = "Name the theme you are using now, then press Save.";

    /// <summary>The label of the save button.</summary>
    public const string ThemeSave = "Save";

    /// <summary>The label of the save button when the name is already saved.</summary>
    public const string ThemeReplace = "Replace";

    /// <summary>The save button.</summary>
    public const string ThemeSaveTooltip = "Saves the current colours under this name. A theme with the same name is replaced.";

    /// <summary>The list of saved themes.</summary>
    public const string ThemeListTooltip = "Your saved themes. Theme files you put in the themes folder show here too.";

    /// <summary>The label of the load button.</summary>
    public const string ThemeLoad = "Load";

    /// <summary>The load button.</summary>
    public const string ThemeLoadTooltip = "Applies the chosen theme. Your current colours are replaced, so save them first to keep them.";

    /// <summary>The label of the delete button.</summary>
    public const string ThemeDelete = "Delete";

    /// <summary>The label of the delete button after one press.</summary>
    public const string ThemeConfirmDelete = "Confirm delete";

    /// <summary>The delete button.</summary>
    public const string ThemeDeleteTooltip = "Deletes the chosen theme file. You are asked to press it twice.";

    /// <summary>The label of the open folder button.</summary>
    public const string ThemeFolder = "Open themes folder";

    /// <summary>The open folder button.</summary>
    public const string ThemeFolderTooltip = "Opens the themes folder, to back up your theme files or send one to someone.";

    /// <summary>The heading over a group of colours.</summary>
    /// <param name="group">The group.</param>
    public static string GroupTitle(ThemeSlotGroup group) => group switch
    {
        ThemeSlotGroup.Surfaces => "Surfaces",
        ThemeSlotGroup.Text => "Text",
        ThemeSlotGroup.Accents => "Accents",
        _ => "Gain, loss and warning",
    };

    /// <summary>The hover text of one editable colour (<see cref="ThemeSlots.Editable"/>). Each says what <see cref="ThemePalette"/> does with that slot.</summary>
    /// <param name="slot">The slot.</param>
    public static string SlotTooltip(ThemeSlot slot) => slot switch
    {
        ThemeSlot.Page => "Colours the background of the plugin's windows. The panel colour is used instead if text could not be read on this one.",
        ThemeSlot.Panel => "Colours the table, menus and hover text.",
        ThemeSlot.PanelAlt => "Colours buttons, boxes and striped table rows.",
        ThemeSlot.Rule => "Colours the thin separator and table lines.",
        ThemeSlot.Border => "Colours the outlines of windows and boxes.",
        ThemeSlot.HeaderBg => "Colours the title bar and the table header. Light themes pale it so dark text shows.",
        ThemeSlot.Text => "Colours body text.",
        ThemeSlot.TextMuted => "Colours secondary, dimmed text.",
        ThemeSlot.HeaderText => "Colours text on the title bar and the table header. Light themes use the body text colour there instead.",
        ThemeSlot.Accent => "Colours tick marks, the progress bar and the tint on buttons under the pointer.",
        ThemeSlot.ScrollGrab => "Colours the draggable part of a scrollbar.",
        ThemeSlot.ScrollGrabHover => "Colours the scrollbar grab under the pointer.",
        ThemeSlot.Selection => "Colours the highlight on chosen menu entries and selected text.",
        ThemeSlot.Gain => "Colours a profit above zero.",
        ThemeSlot.Loss => "Colours a loss and error messages.",
        ThemeSlot.Warning => "Colours warnings.",
        _ => throw new ArgumentOutOfRangeException(nameof(slot)),
    };
}
