using LunaPluginsLibrary.Theme;
using LunaProfitBoard.Core.Theme;
using LibraryTheme = LunaPluginsLibrary.Theme.ThemeSettings;
using static LunaProfitBoard.Core.Tests.Theme.ThemeTestHelpers;

namespace LunaProfitBoard.Core.Tests.Theme;

/// <summary>
/// A person can pick or paste any colours. Such a theme need not be readable, but building its palette must not fail, and every
/// derived state must still be either readable or the colour the rules fall back to.
/// </summary>
public class ThemePaletteHostileTests
{
    private const uint Black = 0xFF000000;

    private static BoardTheme Every(uint colour)
    {
        var theme = Preset("dark-ledger");
        foreach (var slot in Enum.GetValues<ThemeSlot>())
            theme = theme.With(slot, colour);
        return theme;
    }

    private static BoardTheme Random(int seed)
    {
        var random = new System.Random(seed);
        var theme = Preset("dark-ledger");
        foreach (var slot in Enum.GetValues<ThemeSlot>())
            theme = theme.With(slot, Black | (uint)random.Next(0x1000000));
        return theme;
    }

    private static void AssertRulesHold(BoardTheme theme, string what)
    {
        var p = ThemePalette.Build(theme);

        foreach (var (name, fill, surface, text) in new[]
        {
            ("button hovered", p.ButtonHovered, p.PanelAlt, p.Text),
            ("button active", p.ButtonActive, p.PanelAlt, p.Text),
            ("menu", p.Selectable, p.Panel, p.Text),
            ("menu hovered", p.SelectableHovered, p.Panel, p.Text),
            ("menu active", p.SelectableActive, p.Panel, p.Text),
            ("header hovered", p.HeaderRowHovered, p.TableHeaderBg, p.HeaderText),
            ("header active", p.HeaderRowActive, p.TableHeaderBg, p.HeaderText),
            ("progress", p.ProgressFill, p.PanelAlt, p.Text),
        })
        {
            Assert.True(fill == surface || Contrast(text, fill) >= 4.5, $"{what}: {name} hides its text");
        }

        foreach (var (name, colour) in new[] { ("muted", p.Muted), ("gain", p.Gain), ("loss", p.Loss), ("warning", p.Warning) })
            Assert.True(colour == p.Text || p.Surfaces.All(s => Contrast(colour, s) >= 4.5), $"{what}: {name} is unreadable and not the text colour");

        var popup = p.OnPopup(theme.Accent);
        Assert.True(popup == p.Text || Contrast(popup, p.Panel) >= 4.5, $"{what}: popup colour");

        // Text drawn in any of these must not be see-through.
        foreach (var colour in new[] { p.Text, p.HeaderText, p.Muted, p.Gain, p.Loss, p.Warning, p.CheckMark, popup })
            Assert.True(colour >> 24 == 0xFF, $"{what}: {ThemeColour.ToHex(colour)} is not opaque");
    }

    [Theory]
    [InlineData(0xFF000000u)]
    [InlineData(0xFFFFFFFFu)]
    [InlineData(0xFF808080u)]
    [InlineData(0xFF0000FFu)]
    public void A_theme_of_one_colour_builds(uint colour)
    {
        AssertRulesHold(Every(colour), ThemeColour.ToHex(colour));

        var p = ThemePalette.Build(Every(colour));
        // Nothing can read on itself, so every state falls back to its surface and every text slot to the text colour.
        Assert.Equal(p.PanelAlt, p.ButtonHovered);
        Assert.Equal(p.Panel, p.SelectableActive);
        Assert.Equal(p.TableHeaderBg, p.HeaderRowActive);
        Assert.Equal(p.Text, p.Warning);
    }

    [Fact]
    public void Black_text_on_black_surfaces_with_coloured_accents_builds()
    {
        var theme = Preset("dark-ledger") with
        {
            Page = Black, Panel = Black, PanelAlt = Black, Text = Black, HeaderBg = Black, HeaderText = Black,
        };

        AssertRulesHold(theme, "black on black");
    }

    [Fact]
    public void Random_themes_keep_the_palette_rules()
    {
        for (var seed = 0; seed < 2000; seed++)
            AssertRulesHold(Random(seed), "seed " + seed);
    }

    [Fact]
    public void A_stored_theme_with_junk_in_it_still_builds()
    {
        var settings = new LibraryTheme
        {
            PresetId = "no-such-preset",
            Overrides = new Dictionary<string, uint> { ["Text"] = 0u, ["Page"] = 0u, ["NoSuchSlot"] = 1u, ["12345"] = 2u },
        };

        AssertRulesHold(BoardTheme.From(ThemeResolver.Resolve(ThemeResolver.Repair(settings, out _), BoardLook.Profile)), "junk settings");
        AssertRulesHold(BoardTheme.From(ThemeResolver.Resolve(settings, BoardLook.Profile)), "junk settings, not repaired");
    }
}
