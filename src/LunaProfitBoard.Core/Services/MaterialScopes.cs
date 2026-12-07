using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Which extra data centers a material pricing scope asks about. Matches Luna Shopping List's scopes.</summary>
public static class MaterialScopes
{
    private const string Fallback = "Materia";

    // Keyed on the player's data center name (the Dalamud data center group name, which equals the Universalis one).
    private static readonly Dictionary<string, string[]> Destinations = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Aether"] = ["Chaos", "Materia"],
        ["Chaos"] = ["Aether", "Materia"],
        ["Elemental"] = ["Materia"],
        ["Materia"] = [],
    };

    /// <summary>The extra data centers for a scope and the player's data center: none for <see cref="MaterialScope.MyRegion"/>.</summary>
    /// <param name="scope">The scope.</param>
    /// <param name="homeDataCenter">The player's data center name.</param>
    public static IReadOnlyList<string> Extras(MaterialScope scope, string? homeDataCenter)
        => scope == MaterialScope.AllDataCenters ? ExtraDataCenters(homeDataCenter) : [];

    /// <summary>The data centers added to the player's own by "All data centers". Never wider than Materia for an unknown one.</summary>
    /// <param name="homeDataCenter">The player's data center name (the Universalis data center name).</param>
    public static IReadOnlyList<string> ExtraDataCenters(string? homeDataCenter)
        => Destinations.TryGetValue((homeDataCenter ?? "").Trim(), out var extras) ? extras : [Fallback];
}
