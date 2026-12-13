using LunaProfitBoard.Core.Services;
using LunaProfitBoard.Core.Theme;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The wording of the settings window. The colour sentences are pinned against what ThemePalette does with each
/// editable slot.
/// </summary>
public class SettingsTextTests
{
    [Fact]
    public void Window_button_and_intro_wording()
    {
        Assert.Equal("Luna Profit Board: settings", SettingsText.WindowTitle);
        Assert.Equal("Settings", SettingsText.Button);
        Assert.Equal("Opens the settings window, where you choose how the plugin looks.", SettingsText.ButtonTooltip);
        Assert.Equal("Choose how Luna Profit Board looks. Changes show straight away.", SettingsText.Intro);
        Assert.Equal("Appearance", SettingsText.Appearance);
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
    [InlineData(ThemeSlot.HeaderBg, "Colours the title bar and the table header.")]
    [InlineData(ThemeSlot.Text, "Colours body text.")]
    [InlineData(ThemeSlot.TextMuted, "Colours secondary, dimmed text.")]
    [InlineData(ThemeSlot.HeaderText, "Colours text on the title bar and the table header.")]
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
    public void Every_editable_colour_has_its_own_non_empty_tooltip()
    {
        var texts = ThemeSlots.Editable.Select(SettingsText.SlotTooltip).ToList();

        Assert.All(texts, t => Assert.False(string.IsNullOrWhiteSpace(t)));
        Assert.Equal(texts.Count, texts.Distinct().Count());
    }

    [Fact]
    public void Preset_reset_copy_paste_and_failure_wording()
    {
        Assert.Equal("Picks the starting colours. Colours you changed yourself are kept.", SettingsText.PresetTooltip);
        Assert.Equal("Removes every colour you changed and goes back to the chosen preset.", SettingsText.ResetToPresetTooltip);
        Assert.Equal("Puts this colour back to the one the preset uses.", SettingsText.SlotResetTooltip);
        Assert.Equal("Copies this theme to the clipboard as text, so you can share it or keep a backup.", SettingsText.CopyThemeTooltip);
        Assert.Equal("Applies a theme you copied from this window. Your current colours are replaced.", SettingsText.PasteThemeTooltip);
        Assert.Equal("That isn't a theme. Copy one from this window.", SettingsText.PasteFailed);
    }

    [Fact]
    public void Editor_labels()
    {
        Assert.Equal("Preset", SettingsText.PresetLabel);
        Assert.Equal("Preview", SettingsText.PreviewLabel);
        Assert.Equal("Reset", SettingsText.SlotReset);
        Assert.Equal("Reset to preset", SettingsText.ResetToPreset);
        Assert.Equal("Copy theme as text", SettingsText.CopyTheme);
        Assert.Equal("Paste theme", SettingsText.PasteTheme);
    }
}
