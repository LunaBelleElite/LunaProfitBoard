using LunaPluginsLibrary.Theme;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;
using LunaProfitBoard.Core.Theme;
using static LunaProfitBoard.Core.Tests.Theme.ThemeTestHelpers;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The item card's name colours. The base colours are the game's own dark-theme rarity colours (UIColor rows 551, 553,
/// 555 and 561), packed 0xAABBGGRR.
/// </summary>
public class ItemNameColoursTests
{
    [Fact]
    public void A_common_item_is_drawn_in_the_theme_text_colour()
    {
        var p = ThemePalette.Build(Preset("parchment"));

        Assert.Equal(p.Text, ItemNameColours.For(p, ItemNameColor.Common));
    }

    [Theory]
    [InlineData(ItemNameColor.Uncommon, "#c0ffc0")]
    [InlineData(ItemNameColor.Rare, "#5990ff")]
    [InlineData(ItemNameColor.Relic, "#b38cff")]
    [InlineData(ItemNameColor.Aetherial, "#fa89b6")]
    public void A_rarer_item_keeps_the_game_colour_where_the_theme_can_show_it(ItemNameColor colour, string expected)
        => Assert.Equal(expected, ThemeColour.ToHex(ItemNameColours.For(ThemePalette.Build(Preset("dark-ledger")), colour)));

    [Theory]
    [InlineData(ItemNameColor.Uncommon, 0xFFC0FFC0u)]
    [InlineData(ItemNameColor.Rare, 0xFFFF9059u)]
    [InlineData(ItemNameColor.Relic, 0xFFFF8CB3u)]
    [InlineData(ItemNameColor.Aetherial, 0xFFB689FAu)]
    public void On_a_light_theme_the_colour_is_moved_until_it_reads(ItemNameColor colour, uint game)
    {
        var p = ThemePalette.Build(Preset("parchment"));

        var drawn = ItemNameColours.For(p, colour);

        Assert.Equal(p.OnPopup(game), drawn);
        Assert.NotEqual(game, drawn);
        Assert.True(Contrast(drawn, p.Panel) >= 4.5);
    }
}
