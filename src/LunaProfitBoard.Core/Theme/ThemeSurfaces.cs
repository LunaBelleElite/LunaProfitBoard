// Ported from Luna Gil Tracker (same author, AGPL-3.0).
namespace LunaProfitBoard.Core.Theme;

/// <summary>
/// Chooses which surface the window body is drawn on, so the theme's body text is always readable on it, and the band behind the title bar and the table header. Pure and colour-only: colours are packed uint in 0xAABBGGRR order.
/// </summary>
public static class ThemeSurfaces
{
    /// <summary>The minimum contrast ratio body text needs against the surface it is drawn on.</summary>
    public const double MinTextContrast = 4.5;

    /// <summary>
    /// The colour of the window body: the page colour when the theme's text can be read on it, otherwise the panel.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <returns>The packed body colour.</returns>
    public static uint BodyColour(BoardTheme theme) =>
        Contrast(theme.Text, theme.Page) >= MinTextContrast ? theme.Page : theme.Panel;

    /// <summary>True when the theme is dark text on a light panel.</summary>
    /// <param name="theme">The theme.</param>
    /// <returns>Whether it is a light theme.</returns>
    public static bool IsLight(BoardTheme theme) => Luminance(theme.Text) < Luminance(theme.Panel);

    /// <summary>Behind the title bar and the table header row.</summary>
    /// <param name="theme">The theme.</param>
    /// <returns>The packed colour.</returns>
    public static uint BandColour(BoardTheme theme) => ReadableFill(theme, theme.HeaderBg, 0.3);

    // On a light theme the band's label is drawn in the body text colour, so a band too dark for that is paled towards the
    // panel until it can be read. A dark theme keeps its own colour.
    private static uint ReadableFill(BoardTheme theme, uint colour, double strength)
    {
        if (!IsLight(theme) || Contrast(theme.Text, colour) >= MinTextContrast)
        {
            return colour;
        }

        for (var share = strength; share > 0; share -= 0.05)
        {
            var pale = ThemePalette.Mix(theme.Panel, colour, share);
            if (Contrast(theme.Text, pale) >= MinTextContrast)
            {
                return pale;
            }
        }

        return theme.Panel;
    }

    /// <summary>The WCAG contrast ratio between two colours.</summary>
    /// <param name="a">The first packed colour.</param>
    /// <param name="b">The second packed colour.</param>
    /// <returns>The ratio, from 1 to 21.</returns>
    public static double Contrast(uint a, uint b)
    {
        var la = Luminance(a);
        var lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double Luminance(uint abgr) =>
        (0.2126 * Channel(abgr & 0xFF)) + (0.7152 * Channel((abgr >> 8) & 0xFF)) + (0.0722 * Channel((abgr >> 16) & 0xFF));

    private static double Channel(uint c)
    {
        var s = c / 255.0;
        return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }
}
