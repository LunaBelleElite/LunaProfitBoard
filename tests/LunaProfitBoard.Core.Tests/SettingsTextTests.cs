using LunaPluginsLibrary.Theme;
using LunaProfitBoard.Core.Services;
using LunaProfitBoard.Core.Theme;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// Profit Board's own wording in the settings window. The colour sentences are pinned against what ThemePalette does
/// with each editable slot.
/// Deleted 2026-12-15 (ver-1.3.0.0, library adoption, owner decision Q1 = A: the library's words for the shared
/// controls): the pins of SettingsText.WindowTitle and Appearance, Preset_reset_copy_paste_and_failure_wording,
/// Editor_labels, My_themes_texts_are_pinned and ThemeLibraryText_has_no_id_tags, together with the constants and
/// Profit Board's ThemeLibraryText, because nothing shows them any more.
/// </summary>
public class SettingsTextTests
{
    [Fact]
    // Renamed 2026-12-15 from Window_button_and_intro_wording: the WindowTitle ("Luna Profit Board: settings") and
    // Appearance ("Appearance") pins went with their constants (Q1 = A; the library window draws its own title and tab).
    public void Button_and_intro_wording()
    {
        Assert.Equal("Settings", SettingsText.Button);
        Assert.Equal("Opens the settings window, where you choose how the plugin looks.", SettingsText.ButtonTooltip);
        Assert.Equal("Choose how Luna Profit Board looks. Changes show straight away.", SettingsText.Intro);
    }

    [Theory]
    [InlineData(ThemeSlotGroup.Surfaces, "Surfaces")]
    [InlineData(ThemeSlotGroup.Text, "Text")]
    [InlineData(ThemeSlotGroup.Accents, "Accents")]
    [InlineData(ThemeSlotGroup.GainLoss, "Gain, loss and warning")]
    public void Each_group_has_its_title(ThemeSlotGroup group, string expected)
        => Assert.Equal(expected, SettingsText.GroupTitle(group));

    [Theory]
    [InlineData(ThemeSlot.Page, "Colours the background of the plugin's windows. The panel colour is used instead if text could not be read on this one.")]
    [InlineData(ThemeSlot.Panel, "Colours the table, menus and hover text.")]
    [InlineData(ThemeSlot.PanelAlt, "Colours buttons, boxes and striped table rows.")]
    [InlineData(ThemeSlot.Rule, "Colours the thin separator and table lines.")]
    [InlineData(ThemeSlot.Border, "Colours the outlines of windows and boxes.")]
    // Superseded 2026-12-14 (ver-1.2.0.0): was "Colours the title bar and the table header."
    [InlineData(ThemeSlot.HeaderBg, "Colours the title bar and the table header. Light themes pale it so dark text shows.")]
    [InlineData(ThemeSlot.Text, "Colours body text.")]
    [InlineData(ThemeSlot.TextMuted, "Colours secondary, dimmed text.")]
    // Superseded 2026-12-14 (ver-1.2.0.0): was "Colours text on the title bar and the table header."
    [InlineData(ThemeSlot.HeaderText, "Colours text on the title bar and the table header. Light themes use the body text colour there instead.")]
    [InlineData(ThemeSlot.Accent, "Colours tick marks, the progress bar and the tint on buttons under the pointer.")]
    [InlineData(ThemeSlot.ScrollGrab, "Colours the draggable part of a scrollbar.")]
    [InlineData(ThemeSlot.ScrollGrabHover, "Colours the scrollbar grab under the pointer.")]
    [InlineData(ThemeSlot.Selection, "Colours the highlight on chosen menu entries and selected text.")]
    [InlineData(ThemeSlot.Gain, "Colours a profit above zero.")]
    [InlineData(ThemeSlot.Loss, "Colours a loss and error messages.")]
    [InlineData(ThemeSlot.Warning, "Colours warnings.")]
    // Superseded 2026-12-12 (owner ruling: hide Button hover and Button pressed from the editor). Before-values:
    // ButtonHover "Changes nothing here. A button under the pointer is tinted from Accent."
    // ButtonActive "Colours a slider handle while you drag it. A pressed button is tinted from Accent instead."
    public void Each_colour_explains_itself(ThemeSlot slot, string expected)
        => Assert.Equal(expected, SettingsText.SlotTooltip(slot));

    [Fact]
    // Superseded 2026-12-12: was every slot (ThemeSlots.All, 18); now every editable slot (16), same owner ruling.
    // Superseded 2026-12-15 (ver-1.3.0.0): was ThemeSlots.Editable (deleted with Profit Board's ThemeSlot); now
    // BoardLook.Profile.Slots, the same 16 slots (pinned in ThemeEditorSlotTests).
    public void Every_editable_colour_has_its_own_non_empty_tooltip()
    {
        var texts = BoardLook.Profile.Slots.Select(SettingsText.SlotTooltip).ToList();

        Assert.Equal(16, texts.Count);
        Assert.All(texts, t => Assert.False(string.IsNullOrWhiteSpace(t)));
        Assert.Equal(texts.Count, texts.Distinct().Count());
    }
}
