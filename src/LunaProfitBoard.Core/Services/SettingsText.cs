using LunaPluginsLibrary.Theme;
using LunaProfitBoard.Core.Theme;

namespace LunaProfitBoard.Core.Services;

/// <summary>Profit Board's own wording in the settings window (the rest is the library's), and the board button that opens it.</summary>
public static class SettingsText
{
    /// <summary>The label of the board button that opens the settings window.</summary>
    public const string Button = "Settings";

    /// <summary>The hover text of that button.</summary>
    public const string ButtonTooltip = "Opens the settings window, where you choose how the plugin looks.";

    /// <summary>The hover text of the settings window's Appearance tab.</summary>
    public const string Intro = "Choose how Luna Profit Board looks. Changes show straight away.";

    /// <summary>The heading over a group of colours.</summary>
    /// <param name="group">The group.</param>
    public static string GroupTitle(ThemeSlotGroup group) => group switch
    {
        ThemeSlotGroup.Surfaces => "Surfaces",
        ThemeSlotGroup.Text => "Text",
        ThemeSlotGroup.Accents => "Accents",
        _ => "Gain, loss and warning",
    };

    /// <summary>The hover text of one editable colour (<see cref="BoardLook.Profile"/>). Each says what <see cref="ThemePalette"/> does with that slot.</summary>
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
