using LunaProfitBoard.Core.Theme;

namespace LunaProfitBoard.Core.Tests.Theme;

/// <summary>
/// Which colours the editor lists. Button hover and Button pressed are hidden (owner ruling 2026-12-12) but stay in
/// the theme model, so theme text that names them still pastes.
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
            ThemeSlots.Editable.Select(s => s.ToString()));
    }

    [Fact]
    public void Each_group_lists_its_editable_colours_only()
    {
        Assert.Equal(
            new[] { ThemeSlot.Accent, ThemeSlot.ScrollGrab, ThemeSlot.ScrollGrabHover, ThemeSlot.Selection },
            ThemeSlots.EditableInGroup(ThemeSlotGroup.Accents));
        Assert.Equal(
            ThemeSlots.Editable,
            ThemeSlots.Groups.SelectMany(ThemeSlots.EditableInGroup));
    }

    [Fact]
    public void Theme_text_naming_a_hidden_colour_still_pastes()
    {
        Assert.True(ThemeText.TryParse("PresetId=parchment\nButtonHover=#112233\nButtonActive=#445566\n", out var settings));
        var theme = ThemeResolver.Resolve(settings);

        Assert.Equal(ThemeTestHelpers.Rgb("#112233"), theme.ButtonHover);
        Assert.Equal(ThemeTestHelpers.Rgb("#445566"), theme.ButtonActive);
    }
}
