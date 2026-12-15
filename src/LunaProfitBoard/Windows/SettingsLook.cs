using LunaPluginsLibrary.Ui;
using LunaProfitBoard.Core.Services;
using LunaProfitBoard.Core.Theme;

namespace LunaProfitBoard.Windows;

/// <summary>
/// What Profit Board tells the library's settings window: its name, its colours and wording, and how to style the window.
/// The styling is the plugin's own (<see cref="ThemeStyle"/>): the same window scope and body text as the board window, so
/// the title bar and the Dalamud title bar menu keep working as before.
/// </summary>
internal static class SettingsLook
{
    /// <summary>Makes the description of the settings window.</summary>
    /// <param name="config">The settings, whose theme the window edits in place.</param>
    /// <param name="themesFolder">The folder shared by every Luna plugin, where saved themes are kept.</param>
    public static PluginLook Build(Configuration config, string themesFolder)
    {
        var pushed = new Pushed();
        return new PluginLook
        {
            PluginName = BoardLook.PluginName,
            WindowId = BoardLook.SettingsWindowId,
            Profile = BoardLook.Profile,
            GetTheme = () => config.Theme,
            Save = config.Save,
            ThemesFolder = themesFolder,
            // The library calls these in order for every frame it draws: PushStyle in PreDraw, PushBodyStyle at the start of
            // Draw, the body scope's Dispose at the end of Draw, and the window scope's Dispose in PostDraw. They are the same
            // scope objects the board window uses, so the push and pop counts balance the same way.
            PushStyle = t => pushed.Start(ThemeStyle.PushWindow(ThemeStyle.PaletteFor(t))),
            PushBodyStyle = _ => pushed.Window?.PushBody() ?? Pushed.Nothing,
            SlotTip = SettingsText.SlotTooltip,
            GroupTitle = SettingsText.GroupTitle,
            AppearanceTabTip = SettingsText.Intro,
            ErrorColour = t => ThemeStyle.PaletteFor(t).Loss,
        };
    }

    // The window scope of the frame being drawn, kept only between the library's PreDraw and PostDraw. When the window push
    // failed, or the frame is over, a body push finds nothing here and pushes nothing, rather than using an old scope.
    private sealed class Pushed
    {
        public static readonly IDisposable Nothing = new NoPush();

        public ThemeStyle.WindowScope? Window { get; private set; }

        public IDisposable Start(ThemeStyle.WindowScope scope)
        {
            Window = scope;
            return new Ending(this, scope);
        }

        private sealed class Ending(Pushed owner, ThemeStyle.WindowScope scope) : IDisposable
        {
            public void Dispose()
            {
                owner.Window = null;
                scope.Dispose();
            }
        }

        private sealed class NoPush : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }
}
