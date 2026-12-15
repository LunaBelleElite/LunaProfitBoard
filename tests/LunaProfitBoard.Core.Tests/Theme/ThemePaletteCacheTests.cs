using LunaPluginsLibrary.Theme;
using LunaProfitBoard.Core.Theme;
using static LunaProfitBoard.Core.Tests.Theme.ThemeTestHelpers;
using LibraryTheme = LunaPluginsLibrary.Theme.ThemeSettings;

namespace LunaProfitBoard.Core.Tests.Theme;

/// <summary>
/// The palette is rebuilt when the theme changes. The library's settings window edits the one theme object in place
/// (CopyFrom), so a cache that looked only at the object would keep showing the old colours on the board.
/// </summary>
public class ThemePaletteCacheTests
{
    [Fact]
    public void The_same_theme_unchanged_gives_the_same_palette()
    {
        var cache = new ThemePaletteCache();
        var theme = new LibraryTheme { PresetId = "parchment" };

        var first = cache.For(theme);

        Assert.Same(first, cache.For(theme));
        Assert.Equal(Preset("parchment").Panel, first.Panel);
    }

    [Fact]
    public void An_edit_in_place_gives_a_new_palette_with_the_new_colour()
    {
        var cache = new ThemePaletteCache();
        var theme = new LibraryTheme { PresetId = "dark-ledger" };
        var before = cache.For(theme);
        Assert.Equal(Preset("dark-ledger").Text, before.Text);

        var edited = new LibraryTheme { PresetId = "dark-ledger" };
        edited.Overrides["Text"] = Rgb("#f0f0f0");
        theme.CopyFrom(edited);
        var after = cache.For(theme);

        Assert.NotSame(before, after);
        Assert.Equal(Rgb("#f0f0f0"), after.Text);
    }

    [Fact]
    public void Another_theme_object_gives_its_own_palette()
    {
        var cache = new ThemePaletteCache();
        var dark = cache.For(new LibraryTheme { PresetId = "dark-ledger" });

        var light = cache.For(new LibraryTheme { PresetId = "parchment" });

        Assert.NotSame(dark, light);
        Assert.Equal(Preset("parchment").Panel, light.Panel);
    }

    [Fact]
    public void The_palette_is_built_from_the_board_profile_colours()
    {
        var theme = new LibraryTheme { PresetId = "ink-blue" };
        theme.Overrides["Gain"] = Rgb("#00ff00");

        var expected = ThemePalette.Build(BoardTheme.From(ThemeResolver.Resolve(theme, BoardLook.Profile)));
        var palette = new ThemePaletteCache().For(theme);

        Assert.Equal(Preset("ink-blue").Panel, palette.Panel);
        Assert.Equal(expected.Gain, palette.Gain);
    }
}
