using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Which market categories each preset switches on, by category name (so no category id is invented).</summary>
public static class PresetTable
{
    // Each preset maps to the market board category names it matches. Matching is by name, so no category id is
    // hard-coded. A name that matches no category adds nothing, and a preset that matches no category is labelled
    // "(no matching categories)" in the window.
    private static readonly string[] Glamour = ["Head", "Body", "Hands", "Legs", "Feet", "Necklaces", "Earrings", "Bracelets", "Rings"];
    private static readonly string[] Potions = ["Medicine"];
    private static readonly string[] Food = ["Meals"];
    private static readonly string[] Housing = ["Exterior Fixtures", "Interior Fixtures", "Outdoor Furnishings", "Furnishings", "Tables", "Chairs and Beds", "Rugs", "Wall-mounted", "Tabletop"];

    /// <summary>The category names a preset looks for.</summary>
    /// <param name="preset">The preset.</param>
    public static IReadOnlyList<string> NamesFor(Preset preset) => preset switch
    {
        Preset.Glamour => Glamour,
        Preset.Potions => Potions,
        Preset.Food => Food,
        Preset.Housing => Housing,
        _ => [],
    };

    /// <summary>The ids of the available categories whose names the preset lists (ignoring case).</summary>
    /// <param name="preset">The preset.</param>
    /// <param name="available">The categories the game data offers.</param>
    public static IReadOnlySet<uint> CategoryIds(Preset preset, IReadOnlyList<CategoryOption> available)
    {
        var names = NamesFor(preset);
        return available
            .Where(c => names.Any(n => string.Equals(n, c.Name, StringComparison.OrdinalIgnoreCase)))
            .Select(c => c.Id)
            .ToHashSet();
    }
}
