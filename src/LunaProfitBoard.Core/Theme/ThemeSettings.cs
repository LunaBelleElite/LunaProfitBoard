namespace LunaProfitBoard.Core.Theme;

/// <summary>
/// Profit Board's stored theme. Everything comes from the library's <see cref="LunaPluginsLibrary.Theme.ThemeSettings"/>;
/// this class exists only so the type name already written in players' settings files
/// (<c>LunaProfitBoard.Core.Theme.ThemeSettings, LunaProfitBoard.Core</c>) still loads. It must declare nothing of its own:
/// only the base class's data members are saved.
/// </summary>
public sealed class ThemeSettings : LunaPluginsLibrary.Theme.ThemeSettings
{
}
