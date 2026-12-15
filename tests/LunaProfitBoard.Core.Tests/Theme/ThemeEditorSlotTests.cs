using LunaPluginsLibrary.Theme;
using LunaProfitBoard.Core.Theme;

namespace LunaProfitBoard.Core.Tests.Theme;

/// <summary>
/// Which colours the editor lists. Button hover and Button pressed are hidden (owner ruling 2026-12-12) but stay in
/// the theme model, so theme text that names them still pastes.
/// Rewritten 2026-12-15 (ver-1.3.0.0, library adoption): the list was ThemeSlots.Editable / EditableInGroup, Profit
/// Board's own; it is now BoardLook.Profile, which the library's editor draws from. Expected values unchanged.
/// </summary>
public class ThemeEditorSlotTests
{
    [Fact]
    public void The_editor_lists_every_colour_but_the_two_button_colours_in_order()
    {
        Assert.Equal(
            new[]
            {
                "Page", "Panel", "PanelAlt", "Rule", "Border", "HeaderBg",
                "Text", "TextMuted", "HeaderText",
                "Accent", "ScrollGrab", "ScrollGrabHover", "Selection",
                "Gain", "Loss", "Warning",
            },
            BoardLook.Profile.Slots.Select(s => s.ToString()));
    }

    [Fact]
    public void Each_group_lists_its_editable_colours_only()
    {
        Assert.Equal(
            new[] { ThemeSlot.Accent, ThemeSlot.ScrollGrab, ThemeSlot.ScrollGrabHover, ThemeSlot.Selection },
            BoardLook.Profile.SlotsInGroup(ThemeSlotGroup.Accents));
        Assert.Equal(
            new[] { ThemeSlotGroup.Surfaces, ThemeSlotGroup.Text, ThemeSlotGroup.Accents, ThemeSlotGroup.GainLoss },
            BoardLook.Profile.Groups);
        Assert.Equal(
            BoardLook.Profile.Slots,
            BoardLook.Profile.Groups.SelectMany(BoardLook.Profile.SlotsInGroup));
    }

    [Fact]
    public void The_preview_shows_page_panel_accent_text_gain_and_loss()
    {
        Assert.Equal(
            new[] { ThemeSlot.Page, ThemeSlot.Panel, ThemeSlot.Accent, ThemeSlot.Text, ThemeSlot.Gain, ThemeSlot.Loss },
            BoardLook.Profile.PreviewSlots);
    }

    [Fact]
    public void No_preset_starts_differently_on_the_board()
    {
        Assert.Empty(BoardLook.Profile.PresetDefaults);
    }

    [Fact]
    public void Theme_text_naming_a_hidden_colour_still_pastes()
    {
        Assert.True(ThemeText.TryParse("PresetId=parchment\nButtonHover=#112233\nButtonActive=#445566\n", out var settings));
        var theme = BoardTheme.From(ThemeResolver.Resolve(settings, BoardLook.Profile));

        Assert.Equal(ThemeTestHelpers.Rgb("#112233"), theme.ButtonHover);
        Assert.Equal(ThemeTestHelpers.Rgb("#445566"), theme.ButtonActive);
    }
}
