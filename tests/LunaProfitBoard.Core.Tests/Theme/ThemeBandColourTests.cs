// Ported from Luna Gil Tracker (same author, AGPL-3.0).
using LunaProfitBoard.Core.Theme;
using static LunaProfitBoard.Core.Tests.Theme.ThemeTestHelpers;

namespace LunaProfitBoard.Core.Tests.Theme;

public class ThemeBandColourTests
{
    [Theory]
    [InlineData("parchment")]
    [InlineData("burgundy-leather")]
    public void OnALightTheme_TheBodyTextShowsOnTheBand(string id)
    {
        var t = Preset(id);

        Assert.True(ThemeSurfaces.IsLight(t));
        Assert.True(ThemeSurfaces.Contrast(t.Text, ThemeSurfaces.BandColour(t)) >= ThemeSurfaces.MinTextContrast);
        Assert.NotEqual(t.HeaderBg, ThemeSurfaces.BandColour(t));
    }

    [Fact]
    public void AFillThatAlreadyReads_IsKept()
    {
        var t = Preset("parchment") with { HeaderBg = 0xFFE0E0E0u };

        Assert.Equal(t.HeaderBg, ThemeSurfaces.BandColour(t));
    }

    [Theory]
    [InlineData("dark-ledger")]
    [InlineData("ink-blue")]
    [InlineData("forest-banker")]
    [InlineData("moonlit-plum")]
    public void ADarkTheme_KeepsItsOwnBand(string id)
    {
        var t = Preset(id);

        Assert.False(ThemeSurfaces.IsLight(t));
        Assert.Equal(t.HeaderBg, ThemeSurfaces.BandColour(t));
    }

    [Fact]
    public void WhenNoShadeReads_ThePanelIsUsed()
    {
        var grey = 0xFF808080u;
        var t = Preset("parchment") with { Text = 0xFF707070u, Panel = grey, HeaderBg = 0xFF202020u };

        Assert.Equal(grey, ThemeSurfaces.BandColour(t));
    }
}
