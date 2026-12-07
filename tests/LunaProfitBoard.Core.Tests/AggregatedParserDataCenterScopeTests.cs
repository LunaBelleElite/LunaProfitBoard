using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// A data-center-name query (GET /api/v2/aggregated/Chaos/2,5057, fetched live once on 2026-12-06) fills only the dc and region
/// figures, with no world object. The parser must still give the dc figures.
/// </summary>
public class AggregatedParserDataCenterScopeTests
{
    private static AggregatedResponse ParseChaos() =>
        AggregatedParser.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "aggregated-chaos-2-5057.json")),
            new uint[] { 2, 5057 }, 40);

    [Fact]
    public void Chaos_returns_both_items_and_nothing_failed()
    {
        var r = ParseChaos();
        Assert.Equal(new uint[] { 2, 5057 }, r.Items.Select(i => i.ItemId));
        Assert.Empty(r.FailedItemIds);
    }

    [Fact]
    public void Chaos_fire_shard_nq_dc_min_is_44_and_world_is_no_data()
    {
        var nq = ParseChaos().Items[0].Nq;
        Assert.Equal(44L, nq.MinListing.DataCenter);
        Assert.Null(nq.MinListing.World);
    }

    [Fact]
    public void Chaos_iron_ingot_nq_dc_1_hq_dc_2()
    {
        var item = ParseChaos().Items[1];
        Assert.Equal(1L, item.Nq.MinListing.DataCenter);
        Assert.Equal(2L, item.Hq.MinListing.DataCenter);
    }

    [Fact]
    public void Chaos_fire_shard_hq_is_empty_not_zero()
    {
        var hq = ParseChaos().Items[0].Hq;
        Assert.Null(hq.MinListing.DataCenter);
        Assert.Null(hq.MinListing.World);
    }
}
