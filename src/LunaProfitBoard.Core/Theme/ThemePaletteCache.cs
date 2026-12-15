using LunaPluginsLibrary.Theme;
using LibraryTheme = LunaPluginsLibrary.Theme.ThemeSettings;

namespace LunaProfitBoard.Core.Theme;

/// <summary>
/// Keeps the last palette built, and builds a new one only when the theme changed. The settings window edits the
/// theme object in place, so a change is seen as the object or its <see cref="LibraryTheme.Revision"/> differing. Not
/// thread-safe: use it from one thread (the draw thread).
/// </summary>
public sealed class ThemePaletteCache
{
    private LibraryTheme? settings;
    private int revision;
    private ThemePalette? palette;

    /// <summary>The palette for a theme, built from <see cref="BoardLook.Profile"/>'s colours.</summary>
    /// <param name="settings">The theme.</param>
    /// <returns>The palette; the same instance as last time when nothing changed.</returns>
    public ThemePalette For(LibraryTheme settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var now = settings.Revision;
        if (palette is null || !ReferenceEquals(settings, this.settings) || now != revision)
        {
            palette = ThemePalette.Build(BoardTheme.From(ThemeResolver.Resolve(settings, BoardLook.Profile)));
            this.settings = settings;
            revision = now;
        }

        return palette;
    }
}
