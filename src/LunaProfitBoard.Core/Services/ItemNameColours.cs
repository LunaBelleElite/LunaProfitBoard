using LunaPluginsLibrary.Theme;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Theme;

namespace LunaProfitBoard.Core.Services;

/// <summary>The colour of an item's name on the card, readable on the theme's tooltip background.</summary>
public static class ItemNameColours
{
    /// <summary>The packed colour for this rarity. Common is the theme's own text; the others are the game's colours.</summary>
    public static uint For(ThemePalette palette, ItemNameColor colour) => colour switch
    {
        // The game's dark-theme rarity colours (UIColor rows 551, 553, 555 and 561).
        ItemNameColor.Uncommon => palette.OnPopup(ThemeColour.FromRgb(192, 255, 192)),
        ItemNameColor.Rare => palette.OnPopup(ThemeColour.FromRgb(89, 144, 255)),
        ItemNameColor.Relic => palette.OnPopup(ThemeColour.FromRgb(179, 140, 255)),
        ItemNameColor.Aetherial => palette.OnPopup(ThemeColour.FromRgb(250, 137, 182)),
        _ => palette.Text,
    };
}
