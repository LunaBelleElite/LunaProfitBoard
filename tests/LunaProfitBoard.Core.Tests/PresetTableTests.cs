using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The names in the table are UNVERIFIED guesses at the market board category names; these tests pin the table as written
/// and the matching, not that the names are true.
/// </summary>
public class PresetTableTests
{
    [Fact]
    public void Names_are_pinned_per_preset()
    {
        Assert.Equal(["Head", "Body", "Hands", "Legs", "Feet", "Necklaces", "Earrings", "Bracelets", "Rings"], PresetTable.NamesFor(Preset.Glamour));
        Assert.Equal(["Medicine"], PresetTable.NamesFor(Preset.Potions));
        Assert.Equal(["Meals"], PresetTable.NamesFor(Preset.Food));
        Assert.Equal(["Exterior Fixtures", "Interior Fixtures", "Outdoor Furnishings", "Furnishings", "Tables", "Chairs and Beds", "Rugs", "Wall-mounted", "Tabletop"], PresetTable.NamesFor(Preset.Housing));
    }

    [Fact]
    public void Ids_come_from_matching_names_ignoring_case_and_ignore_other_categories()
    {
        CategoryOption[] available = [new(1, "head"), new(2, "BODY"), new(3, "Medicine"), new(4, "Heads")];
        Assert.Equal([1u, 2u], PresetTable.CategoryIds(Preset.Glamour, available).Order().ToArray());
        Assert.Equal([3u], PresetTable.CategoryIds(Preset.Potions, available).ToArray());
        Assert.Empty(PresetTable.CategoryIds(Preset.Food, available));
    }
}
