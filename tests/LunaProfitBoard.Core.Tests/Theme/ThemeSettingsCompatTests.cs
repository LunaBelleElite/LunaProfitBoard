using System.Reflection;
using LunaPluginsLibrary.Theme;
using LunaProfitBoard.Core.Theme;
using static LunaProfitBoard.Core.Tests.Theme.ThemeTestHelpers;
using StoredTheme = LunaProfitBoard.Core.Theme.ThemeSettings;

namespace LunaProfitBoard.Core.Tests.Theme;

/// <summary>
/// What keeps a player's saved look loading after the library took over the theme model (ver-1.3.0.0). Settings files
/// name the type <c>LunaProfitBoard.Core.Theme.ThemeSettings, LunaProfitBoard.Core</c>, so that type must stay, empty,
/// deriving from the library's. Not proved here: that Dalamud's own settings loader honours the base class's data
/// contract for the empty subclass (plan assumption A1); only the in-game check proves that.
/// </summary>
public class ThemeSettingsCompatTests
{
    [Fact]
    public void The_stored_type_keeps_its_name_namespace_and_assembly()
    {
        var type = typeof(StoredTheme);

        Assert.Equal("LunaProfitBoard.Core.Theme.ThemeSettings", type.FullName);
        Assert.Equal("LunaProfitBoard.Core", type.Assembly.GetName().Name);
    }

    [Fact]
    public void The_stored_type_is_the_library_theme_and_adds_nothing()
    {
        var type = typeof(StoredTheme);
        const BindingFlags everything = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static
            | BindingFlags.Public | BindingFlags.NonPublic;

        Assert.Equal(typeof(LunaPluginsLibrary.Theme.ThemeSettings), type.BaseType);
        Assert.Empty(type.GetMembers(everything).Where(m => m is not ConstructorInfo).Select(m => m.Name));
        var constructor = Assert.Single(type.GetConstructors(everything));
        Assert.Empty(constructor.GetParameters());
        Assert.Empty(type.GetCustomAttributesData().Select(a => a.AttributeType.FullName));
    }

    [Fact]
    public void Repair_on_load_keeps_the_stored_type_and_falls_back_to_dark_ledger()
    {
        var loaded = new StoredTheme { PresetId = "mystery" };
        loaded.Overrides["Gain"] = 0xFF00FF00;

        var repaired = ThemeResolver.Repair(loaded, out var what);

        Assert.IsType<StoredTheme>(repaired);
        Assert.Equal("dark-ledger", repaired.PresetId);
        Assert.Equal(0xFF00FF00u, repaired.Overrides["Gain"]);
        Assert.Equal(new[] { "PresetId" }, what.ToArray());
        Assert.IsType<StoredTheme>(ThemeResolver.Repair<StoredTheme>(null, out _));
    }

    [Fact]
    public void Theme_text_copied_from_1_2_0_1_still_pastes_with_the_same_colours()
    {
        // Moved 2026-12-15 from ThemeTextTests (deleted with Profit Board's ThemeText): the text form 1.2.0.1 wrote,
        // including Warning and the two hidden button colours.
        const string copied = "PresetId=parchment\nPage=#112233\nButtonHover=#445566\nButtonActive=#778899\nGain=#00ff00\nWarning=#abcdef\n";

        Assert.True(ThemeText.TryParse(copied, out var settings));
        var theme = BoardTheme.From(ThemeResolver.Resolve(settings, BoardLook.Profile));

        var expected = Preset("parchment") with
        {
            Page = Rgb("#112233"),
            ButtonHover = Rgb("#445566"),
            ButtonActive = Rgb("#778899"),
            Gain = Rgb("#00ff00"),
            Warning = Rgb("#abcdef"),
        };
        Assert.Equal(expected, theme);
    }
}
