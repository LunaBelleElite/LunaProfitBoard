using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class MaterialScopesTests
{
    [Theory]
    [InlineData("Aether", new[] { "Chaos", "Materia" })]
    [InlineData("Chaos", new[] { "Aether", "Materia" })]
    [InlineData("Elemental", new[] { "Materia" })]
    [InlineData("Materia", new string[0])]
    public void Table_rows(string home, string[] expected)
        => Assert.Equal(expected, MaterialScopes.ExtraDataCenters(home));

    [Theory]
    [InlineData("Gaia")]
    [InlineData("Mana")]
    [InlineData("Primal")]
    [InlineData("SomethingNew")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Unknown_or_blank_gets_materia_only(string? home)
        => Assert.Equal(new[] { "Materia" }, MaterialScopes.ExtraDataCenters(home));

    [Fact]
    public void Match_ignores_case_and_outer_spaces_but_returns_canonical_names()
        => Assert.Equal(new[] { "Aether", "Materia" }, MaterialScopes.ExtraDataCenters("  chaos "));

    [Fact]
    public void Extras_for_my_region_is_always_empty_for_every_home()
    {
        foreach (var dc in new[] { "Aether", "Chaos", "Elemental", "Materia", "Gaia", "" })
            Assert.Empty(MaterialScopes.Extras(MaterialScope.MyRegion, dc));
    }

    [Fact]
    public void Extras_for_all_data_centers_uses_the_table()
        => Assert.Equal(new[] { "Chaos", "Materia" }, MaterialScopes.Extras(MaterialScope.AllDataCenters, "Aether"));

    [Fact]
    public void Default_scope_is_my_region()
    {
        Assert.Equal(MaterialScope.MyRegion, default(MaterialScope));
        Assert.Equal(MaterialScope.MyRegion, new SearchControls().MaterialScope);
        Assert.Equal(MaterialScope.MyRegion, new RefreshRequest(new CandidateFilter(new Dictionary<string, int>(), new HashSet<uint>()), "W", 1, DateTimeOffset.UnixEpoch).MaterialScope);
    }
}
