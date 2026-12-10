using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>The "Buy materials from" control: its wording, how it reaches the request, and what it does to the summary key.</summary>
public class MaterialScopeControlsTests
{
    private static readonly FilterOptions Options = new([], []);
    private static readonly WorldInfo Home = new(77, "Midgardsormr", "Aether", true);
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Labels_are_the_two_choice_names()
    {
        Assert.Equal("My region", SearchText.MaterialScopeLabel(MaterialScope.MyRegion));
        Assert.Equal("All data centers", SearchText.MaterialScopeLabel(MaterialScope.AllDataCenters));
        Assert.Equal("Buy materials from", SearchText.BuyMaterialsFrom);
    }

    // Superseded 2026-12-10 (stack-aware material pricing T4). Before: "Cheapest listing in your own data center."
    [Fact]
    public void My_region_tooltip_is_plain()
        => Assert.Equal("Listings in your own data center, enough for one craft.", SearchText.MaterialScopeTooltip(MaterialScope.MyRegion, "Aether"));

    [Theory]
    [InlineData("Aether", "Chaos, Materia")]
    [InlineData("Chaos", "Aether, Materia")]
    [InlineData("Elemental", "Materia")]
    [InlineData("Gaia", "Materia")]
    public void All_data_centers_tooltip_names_the_players_destinations(string dc, string names)
        => Assert.Equal(
            $"Also checks the data centers you can travel to (needs Data Center Travel): {names}.",
            SearchText.MaterialScopeTooltip(MaterialScope.AllDataCenters, dc));

    [Fact]
    public void All_data_centers_tooltip_for_materia_says_there_are_none()
        => Assert.Equal(
            "Also checks the data centers you can travel to (needs Data Center Travel): none for your data center.",
            SearchText.MaterialScopeTooltip(MaterialScope.AllDataCenters, "Materia"));

    [Fact]
    public void The_request_carries_the_scope_and_the_home_data_center()
    {
        var r = SearchBuilder.ToRequest(new SearchControls(MaterialScope: MaterialScope.AllDataCenters), Options, Home, Now, 100);
        Assert.Equal(MaterialScope.AllDataCenters, r.MaterialScope);
        Assert.Equal("Aether", r.HomeDataCenter);
        Assert.Equal(MaterialScope.MyRegion, SearchBuilder.ToRequest(new SearchControls(), Options, Home, Now, 100).MaterialScope);
    }

    [Fact]
    public void Fetch_all_keeps_the_scope()
    {
        var r = SearchBuilder.ToRequest(new SearchControls(MaterialScope: MaterialScope.AllDataCenters), Options, Home, Now, 100, fetchAll: true);
        Assert.Equal(MaterialScope.AllDataCenters, r.MaterialScope);
    }

    [Fact]
    public void Normalize_repairs_a_value_the_enum_does_not_have()
    {
        Assert.Equal(MaterialScope.MyRegion, SearchBuilder.Normalize(new SearchControls(MaterialScope: (MaterialScope)7)).MaterialScope);
        Assert.Equal(MaterialScope.AllDataCenters, SearchBuilder.Normalize(new SearchControls(MaterialScope: MaterialScope.AllDataCenters)).MaterialScope);
    }

    [Fact]
    public void Changing_the_scope_changes_the_controls_so_a_debounce_key_made_from_them_recounts()
    {
        var a = new SearchControls();
        var b = a with { MaterialScope = MaterialScope.AllDataCenters };
        Assert.NotEqual(a, b);
        var debounce = new SummaryDebounce<SearchControls>(TimeSpan.FromMilliseconds(350));
        Assert.False(debounce.Poll(a, Now));
        Assert.True(debounce.Poll(a, Now.AddSeconds(1)));
        Assert.False(debounce.Poll(a, Now.AddSeconds(2)));
        Assert.False(debounce.Poll(b, Now.AddSeconds(3)));
        Assert.True(debounce.Poll(b, Now.AddSeconds(4)));
    }
}
