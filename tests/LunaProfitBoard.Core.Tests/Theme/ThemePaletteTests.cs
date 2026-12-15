using LunaPluginsLibrary.Theme;
using LunaProfitBoard.Core.Theme;
using static LunaProfitBoard.Core.Tests.Theme.ThemeTestHelpers;

namespace LunaProfitBoard.Core.Tests.Theme;

// Literal colours here were computed by a separate script from the plan's rules, not read back from ThemePalette.
public class ThemePaletteTests
{
    private const uint Black = 0xFF000000;
    private const uint White = 0xFFFFFFFF;

    private static ThemePalette Palette(string id) => ThemePalette.Build(Preset(id));

    private static string Hex(uint c) => ThemeColour.ToHex(c);

    private static void Readable(double min, string what, uint fg, params uint[] surfaces)
    {
        foreach (var surface in surfaces)
        {
            Assert.True(Contrast(fg, surface) >= min, $"{what}: {Hex(fg)} on {Hex(surface)} is {Contrast(fg, surface):F2}");
        }
    }

    // The 60% blend ImGui makes for a greyed control, done here rather than by the palette.
    private static uint Greyed(uint text, uint surface)
    {
        uint Channel(int shift)
        {
            var s = (double)((surface >> shift) & 0xFF);
            var t = (double)((text >> shift) & 0xFF);
            return (uint)Math.Round(s + (t - s) * 0.6, MidpointRounding.AwayFromZero) << shift;
        }

        return Black | Channel(0) | Channel(8) | Channel(16);
    }

    [Theory]
    [MemberData(nameof(PresetIdRows), MemberType = typeof(ThemeTestHelpers))]
    public void TextReadableOnEverySurfaceAndState(string id)
    {
        var p = Palette(id);
        Readable(4.5, id, p.Text, p.Body, p.Panel, p.Stripe, p.PanelAlt, p.ButtonHovered, p.ButtonActive,
            p.Selectable, p.SelectableHovered, p.SelectableActive, p.ProgressFill);
    }

    [Theory]
    [MemberData(nameof(PresetIdRows), MemberType = typeof(ThemeTestHelpers))]
    public void HeaderTextReadableOnTitleAndHeaderRowStates(string id)
    {
        var p = Palette(id);
        Readable(4.5, id, p.HeaderText, p.TitleBg, p.TableHeaderBg, p.HeaderRowHovered, p.HeaderRowActive);
    }

    [Theory]
    [MemberData(nameof(PresetIdRows), MemberType = typeof(ThemeTestHelpers))]
    public void MutedGainLossWarningReadableOnEverySurface_AndDifferFromEachOther(string id)
    {
        var p = Palette(id);
        foreach (var (name, colour) in new[] { ("muted", p.Muted), ("gain", p.Gain), ("loss", p.Loss), ("warning", p.Warning) })
        {
            Readable(4.5, id + " " + name, colour, p.Body, p.Panel, p.Stripe, p.PanelAlt);
        }

        Assert.Equal(3, new[] { p.Gain, p.Loss, p.Warning }.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(PresetIdRows), MemberType = typeof(ThemeTestHelpers))]
    public void CheckMarkStandsOutOnTheBox(string id)
    {
        var p = Palette(id);
        Readable(3.0, id, p.CheckMark, p.PanelAlt, p.ButtonHovered, p.ButtonActive, p.Panel);
    }

    [Theory]
    [MemberData(nameof(PresetIdRows), MemberType = typeof(ThemeTestHelpers))]
    public void RestHoveredAndActiveDiffer(string id)
    {
        var p = Palette(id);
        Assert.Equal(3, new[] { p.Button, p.ButtonHovered, p.ButtonActive }.Distinct().Count());
        Assert.Equal(3, new[] { p.Selectable, p.SelectableHovered, p.SelectableActive }.Distinct().Count());
        Assert.Equal(3, new[] { p.TableHeaderBg, p.HeaderRowHovered, p.HeaderRowActive }.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(PresetIdRows), MemberType = typeof(ThemeTestHelpers))]
    public void GreyedTextStaysVisible(string id)
    {
        var p = Palette(id);
        foreach (var surface in new[] { p.PanelAlt, p.Body })
        {
            var greyed = Greyed(p.Text, surface);
            Assert.True(Contrast(greyed, surface) >= 3.0, $"{id} greyed on {Hex(surface)} is {Contrast(greyed, surface):F2}");
        }
    }

    [Theory]
    [MemberData(nameof(PresetIdRows), MemberType = typeof(ThemeTestHelpers))]
    public void OnPopup_BringsWhiteOntoThePanel(string id)
    {
        var p = Palette(id);
        Readable(4.5, id, p.OnPopup(White), p.Panel);
    }

    [Theory]
    [InlineData("dark-ledger", "#221f19", "#504429", "#705d32", "#3f341f", "#504224", "#6a572c", "#4d4024", "#6e5a2e", "#d1b168", "#705d32")]
    // Superseded 2026-12-14 (ver-1.2.0.0): parchment header hovered/active were "#663f2f", "#70392d", on the unpaled band.
    [InlineData("parchment", "#f6eed5", "#dabcaa", "#c59588", "#e0c7b4", "#d6b3a2", "#c59689", "#b89886", "#b28979", "#8a2a2a", "#ba8276")]
    [InlineData("ink-blue", "#1b2740", "#394f6a", "#4b6a87", "#2a3f5a", "#354d69", "#456481", "#344d6e", "#48698a", "#9cc4e0", "#4b6a87")]
    [InlineData("forest-banker", "#1d3026", "#505537", "#62613b", "#3d462c", "#505332", "#646138", "#4b5335", "#67673c", "#d8b45a", "#62613b")]
    // Superseded 2026-12-14 (ver-1.2.0.0): burgundy-leather header hovered/active were "#744230", "#885938", on the unpaled band.
    [InlineData("burgundy-leather", "#eee2ca", "#e4d2aa", "#e1ca94", "#eedeb8", "#ebd9ac", "#e7d19a", "#c9ae8b", "#cdb07e", "#866d3a", "#dfc484")]
    [InlineData("moonlit-plum", "#262033", "#534a66", "#6b6081", "#423954", "#534967", "#6c6084", "#52466c", "#6a5d86", "#c9b6ee", "#6b6081")]
    public void DerivedColoursOfEveryPreset(string id, string stripe, string buttonHovered, string buttonActive, string selectable,
        string selectableHovered, string selectableActive, string headerHovered, string headerActive, string checkMark, string progress)
    {
        var p = Palette(id);
        Assert.Equal(stripe, Hex(p.Stripe));
        Assert.Equal(buttonHovered, Hex(p.ButtonHovered));
        Assert.Equal(buttonActive, Hex(p.ButtonActive));
        Assert.Equal(selectable, Hex(p.Selectable));
        Assert.Equal(selectableHovered, Hex(p.SelectableHovered));
        Assert.Equal(selectableActive, Hex(p.SelectableActive));
        Assert.Equal(headerHovered, Hex(p.HeaderRowHovered));
        Assert.Equal(headerActive, Hex(p.HeaderRowActive));
        Assert.Equal(checkMark, Hex(p.CheckMark));
        Assert.Equal(progress, Hex(p.ProgressFill));
    }

    [Theory]
    [InlineData("dark-ledger", "#9a8c70", "#6fae6a", "#cd7667", "#ffbf33")]
    [InlineData("parchment", "#6c5c42", "#3a6831", "#a8322c", "#855300")]
    [InlineData("ink-blue", "#8496b6", "#5fc08f", "#e07972", "#ffbf33")]
    [InlineData("forest-banker", "#8fa596", "#7cc47f", "#dd7f6f", "#ffbf33")]
    [InlineData("burgundy-leather", "#6d5c42", "#376a35", "#a3282b", "#855300")]
    [InlineData("moonlit-plum", "#9a90b4", "#78c9a4", "#e07a8c", "#ffbf33")]
    public void SlotTextColoursOfEveryPreset(string id, string muted, string gain, string loss, string warning)
    {
        var p = Palette(id);
        Assert.Equal(muted, Hex(p.Muted));
        Assert.Equal(gain, Hex(p.Gain));
        Assert.Equal(loss, Hex(p.Loss));
        Assert.Equal(warning, Hex(p.Warning));
    }

    [Theory]
    [InlineData("dark-ledger", "#241f17", "#e8dcc0")]
    [InlineData("parchment", "#c7bca4", "#33261a")]
    [InlineData("ink-blue", "#1b2a4a", "#dfe6f2")]
    [InlineData("forest-banker", "#1c3328", "#ece4cc")]
    [InlineData("burgundy-leather", "#c3ab9b", "#33241a")]
    [InlineData("moonlit-plum", "#2a2140", "#ebe6f5")]
    public void BandAndBandTextOfEveryPreset(string id, string band, string bandText)
    {
        var p = Palette(id);
        Assert.Equal(band, Hex(p.TitleBg));
        Assert.Equal(band, Hex(p.TableHeaderBg));
        Assert.Equal(bandText, Hex(p.HeaderText));
    }

    [Theory]
    [InlineData("dark-ledger", "#887f6b")]
    [InlineData("parchment", "#837350")]
    [InlineData("ink-blue", "#7b89a2")]
    [InlineData("forest-banker", "#848f7d")]
    [InlineData("burgundy-leather", "#867458")]
    [InlineData("moonlit-plum", "#8a829b")]
    public void TableLinesOfEveryPreset(string id, string line)
    {
        var p = Palette(id);
        Assert.Equal(line, Hex(p.TableBorderStrong));
        Assert.Equal(line, Hex(p.TableBorderLight));
    }

    [Fact]
    public void SurfacesOfALightTheme_UseTheBandAndTheBodyText()
    {
        var t = Preset("parchment");
        var p = ThemePalette.Build(t);
        Assert.Equal(t.Text, p.HeaderText);
        Assert.Equal(ThemeSurfaces.BandColour(t), p.TitleBg);
        Assert.Equal(p.TitleBg, p.TableHeaderBg);
    }

    // Every dark preset has HeaderText equal to Text, so this needs a header text of its own.
    [Fact]
    public void SurfacesOfADarkTheme_KeepTheirOwnHeaderText()
    {
        var t = Preset("dark-ledger") with { HeaderText = White };
        Assert.Equal(White, ThemePalette.Build(t).HeaderText);
    }

    // Every slot the mapping reads gets its own colour, so a property wired to the wrong slot cannot pass.
    private static BoardTheme Distinct() => Preset("dark-ledger") with
    {
        Border = 0xFF010101, Rule = 0xFF020202, ScrollGrab = 0xFF030303, ScrollGrabHover = 0xFF040404,
        Selection = Black, ButtonActive = 0xFF060606, ButtonHover = 0xFF070707,
    };

    [Fact]
    public void SurfacesAndTextComeFromTheirSlots()
    {
        var t = Distinct();
        var p = ThemePalette.Build(t);
        Assert.Equal(t.Page, p.Body);
        Assert.Equal(t.Page, p.WindowBg);
        Assert.Equal(t.Panel, p.Panel);
        Assert.Equal(t.Panel, p.ChildBg);
        Assert.Equal(t.Panel, p.PopupBg);
        Assert.Equal(t.PanelAlt, p.PanelAlt);
        Assert.Equal(new[] { p.Body, p.Panel, p.Stripe, p.PanelAlt }, p.Surfaces.ToArray());
        Assert.Equal(t.Text, p.Text);
        Assert.Equal(t.HeaderText, p.HeaderText);
        Assert.Equal(t.HeaderBg, p.TitleBg);
        Assert.Equal(t.HeaderBg, p.TableHeaderBg);
        Assert.Equal(t.Accent, p.Accent);
        Assert.Equal(p.Muted, p.TextDisabled);
    }

    [Fact]
    public void ControlColoursComeFromTheirSlots()
    {
        var t = Distinct();
        var p = ThemePalette.Build(t);
        Assert.Equal(t.PanelAlt, p.Button);
        Assert.Equal(t.PanelAlt, p.FrameBg);
        Assert.Equal(p.ButtonHovered, p.FrameBgHovered);
        Assert.Equal(p.ButtonActive, p.FrameBgActive);
        Assert.Equal("#161410", Hex(p.Selectable));
        Assert.Equal(p.CheckMark, p.SliderGrab);
        Assert.Equal(t.ButtonActive, p.SliderGrabActive);
        Assert.Equal(p.CheckMark, p.NavHighlight);
        Assert.Equal(p.ProgressFill, p.ProgressFillHovered);
        Assert.Equal(p.Button, p.Tab);
        Assert.Equal(p.Button, p.TabUnfocused);
        Assert.Equal(p.ButtonHovered, p.TabHovered);
        Assert.Equal(p.ButtonActive, p.TabActive);
        Assert.Equal(p.ButtonActive, p.TabUnfocusedActive);
    }

    [Fact]
    public void LinesAndScrollbarComeFromTheirSlots()
    {
        var t = Distinct();
        var p = ThemePalette.Build(t);
        Assert.Equal(t.Border, p.Border);
        Assert.Equal(0u, p.BorderShadow);
        // Superseded 2026-12-14 (ver-1.2.0.0): both table borders were t.Rule.
        Assert.Equal(ThemePalette.Mix(t.Rule, t.Text, 0.45), p.TableBorderStrong);
        Assert.Equal(ThemePalette.Mix(t.Rule, t.Text, 0.45), p.TableBorderLight);
        Assert.Equal(t.Rule, p.Separator);
        Assert.Equal(t.Rule, p.ResizeGrip);
        Assert.Equal(t.Accent, p.ResizeGripHovered);
        Assert.Equal(t.Accent, p.ResizeGripActive);
        Assert.Equal(t.Panel, p.ScrollbarBg);
        Assert.Equal(t.ScrollGrab, p.ScrollbarGrab);
        Assert.Equal(t.ScrollGrabHover, p.ScrollbarGrabHovered);
        Assert.Equal(t.Accent, p.ScrollbarGrabActive);
    }

    [Fact]
    public void RowAndSelectionTintsCarryTheirAlpha()
    {
        var t = Distinct();
        var p = ThemePalette.Build(t);
        Assert.Equal(0u, p.TableRowBg);
        Assert.Equal((t.PanelAlt & 0x00FFFFFF) | 0x80000000, p.TableRowBgAlt);
        Assert.Equal((t.Selection & 0x00FFFFFF) | 0x80000000, p.TextSelectedBg);
    }

    [Fact]
    public void Mix_RoundsHalfAwayFromZero_AndIsOpaque()
    {
        // 0 to 1 and 2 to 3 at one half: 0.5 gives 1, 2.5 gives 3 (banker's rounding would give 0 and 2).
        Assert.Equal(0xFF030001u, ThemePalette.Mix(0x00020000, 0x00030001, 0.5));
    }

    [Fact]
    public void Readable_KeepsAColourThatAlreadyReads()
    {
        Assert.Equal(0xFFEEEEEEu, ThemePalette.Readable(0xFFEEEEEE, new[] { Black }, White, 4.5));
    }

    [Fact]
    public void Readable_TakesTheFirstStepThatReads()
    {
        Assert.Equal("#797979", Hex(ThemePalette.Readable(0xFF404040, new[] { Black }, White, 4.5)));
    }

    [Fact]
    public void Readable_MustReadOnEverySurface()
    {
        Assert.Equal("#8c8c8c", Hex(ThemePalette.Readable(0xFF404040, new[] { Black, 0xFF202020 }, White, 4.5)));
    }

    [Fact]
    public void Readable_WhenNoStepReads_GivesTheTargetColour()
    {
        Assert.Equal(0xFF303030u, ThemePalette.Readable(0xFF101010, new[] { Black }, 0xFF303030, 4.5));
    }

    [Fact]
    public void Fill_TakesTheWholeBlendWhenTextStillReads()
    {
        Assert.Equal("#322913", Hex(ThemePalette.Fill(Black, ThemeColour.FromRgb(0xc9, 0xa2, 0x4a), White, 0.25)));
    }

    [Fact]
    public void Fill_StepsDownUntilTextReads()
    {
        Assert.Equal("#737373", Hex(ThemePalette.Fill(Black, White, White, 1.0)));
    }

    [Fact]
    public void Fill_TriesTheLargestBlendFirst_EvenWhenTheBareSurfaceFails()
    {
        Assert.Equal("#808080", Hex(ThemePalette.Fill(Black, White, Black, 0.5)));
    }

    [Fact]
    public void Fill_WhenNoBlendReads_GivesTheSurface()
    {
        Assert.Equal(0xFF404040u, ThemePalette.Fill(0xFF404040, 0xFF505050, 0xFF404040, 0.45));
    }

    [Fact]
    public void OnPopup_LeavesAReadableColourAlone_AndStepsTowardTheThemeText()
    {
        var p = Palette("parchment");
        Assert.Equal(p.Text, p.OnPopup(p.Text));
        Assert.Equal("#70675f", Hex(p.OnPopup(White)));
    }
}
