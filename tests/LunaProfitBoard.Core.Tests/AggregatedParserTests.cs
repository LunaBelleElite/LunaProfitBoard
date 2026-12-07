using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// Parser tests. The headline ones read a real response saved from one live request
/// (GET /api/v2/aggregated/Jenova/2,5057,7612); the edge cases use small hand-written bodies.
/// </summary>
public class AggregatedParserTests
{
    private const uint Jenova = 40;

    private static string Fixture() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "aggregated-jenova-2-5057-7612.json"));

    private static AggregatedResponse ParseLive(uint home = Jenova) =>
        AggregatedParser.Parse(Fixture(), new uint[] { 2, 5057, 7612 }, home);

    private static AggregatedResponse P(string json, params uint[] ids) => AggregatedParser.Parse(json, ids, Jenova);

    // ---- real response ----

    [Fact]
    public void Live_returns_two_items_in_order_and_7612_as_failed()
    {
        var r = ParseLive();
        Assert.Equal(new uint[] { 2, 5057 }, r.Items.Select(i => i.ItemId));
        Assert.Equal(new uint[] { 7612 }, r.FailedItemIds);
    }

    [Fact]
    public void Live_fire_shard_nq_min_listing_is_world_55_dc_54()
    {
        var nq = ParseLive().Items[0].Nq;
        Assert.Equal(55L, nq.MinListing.World);
        Assert.Equal(54L, nq.MinListing.DataCenter);
    }

    [Fact]
    public void Live_fire_shard_hq_is_wholly_empty_not_zero()
    {
        var hq = ParseLive().Items[0].Hq;
        Assert.Null(hq.MinListing.World);
        Assert.Null(hq.MinListing.DataCenter);
        Assert.Null(hq.AverageSale.World);
        Assert.Null(hq.AverageSale.DataCenter);
        Assert.Null(hq.SalesPerDay.World);
        Assert.Null(hq.SalesPerDay.DataCenter);
    }

    [Fact]
    public void Live_iron_ingot_hq_min_listing_world_195_dc_70()
    {
        var hq = ParseLive().Items[1].Hq;
        Assert.Equal(195L, hq.MinListing.World);
        Assert.Equal(70L, hq.MinListing.DataCenter);
    }

    [Fact]
    public void Live_iron_ingot_nq_figures_come_from_the_nq_block()
    {
        var nq = ParseLive().Items[1].Nq;
        Assert.Equal(148L, nq.MinListing.World);
        Assert.Equal(10L, nq.MinListing.DataCenter);
        Assert.Equal(134.89102564102564, nq.AverageSale.World!.Value, 9);
        Assert.Equal(211.4251463618623, nq.AverageSale.DataCenter!.Value, 9);
        Assert.Equal(117.43647691951648, nq.SalesPerDay.World!.Value, 9);
        Assert.Equal(900.0953870801189, nq.SalesPerDay.DataCenter!.Value, 9);
    }

    [Fact]
    public void Live_iron_ingot_hq_average_and_velocity_come_from_the_hq_block()
    {
        var hq = ParseLive().Items[1].Hq;
        Assert.Equal(75.18181818181819, hq.AverageSale.World!.Value, 9);
        Assert.Equal(2.7602590728946184, hq.SalesPerDay.World!.Value, 9);
    }

    [Fact]
    public void Live_home_upload_time_is_the_home_worlds_entry_in_milliseconds()
    {
        var r = ParseLive();
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1796599771421), r.Items[0].HomeUploadTime);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1796580960630), r.Items[1].HomeUploadTime);
    }

    [Fact]
    public void Live_other_home_world_picks_that_worlds_time()
    {
        var r = ParseLive(57);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1796570178767), r.Items[0].HomeUploadTime);
        Assert.Null(r.Items[1].HomeUploadTime); // 57 is not in item 5057's list
    }

    // ---- failure convention ----

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("{\"results\":")]
    [InlineData("[]")]
    [InlineData("42")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"results\":5}")]
    [InlineData("{\"failedItems\":\"x\"}")]
    public void Unusable_bodies_throw_FormatException(string body) =>
        Assert.Throws<FormatException>(() => P(body, 1));

    [Fact]
    public void Null_body_throws_FormatException() =>
        Assert.Throws<FormatException>(() => AggregatedParser.Parse(null!, new uint[] { 1 }, Jenova));

    // ---- edge cases ----

    [Fact]
    public void Empty_results_and_no_failed_items_reports_every_requested_id_failed()
    {
        var r = P("{\"results\":[]}", 3, 1, 2);
        Assert.Empty(r.Items);
        Assert.Equal(new uint[] { 3, 1, 2 }, r.FailedItemIds);
    }

    [Fact]
    public void Requested_id_in_neither_list_is_failed_and_reported_ids_come_first_without_duplicates()
    {
        var r = P("{\"results\":[{\"itemId\":1}],\"failedItems\":[9,9]}", 1, 2, 9);
        Assert.Equal(new uint[] { 1 }, r.Items.Select(i => i.ItemId));
        Assert.Equal(new uint[] { 9, 2 }, r.FailedItemIds);
    }

    [Fact]
    public void Item_with_no_quality_blocks_is_kept_with_empty_markets_and_no_time()
    {
        var m = Assert.Single(P("{\"results\":[{\"itemId\":1}]}", 1).Items);
        Assert.Equal(QualityMarket.Empty, m.Nq);
        Assert.Equal(QualityMarket.Empty, m.Hq);
        Assert.Null(m.HomeUploadTime);
    }

    [Fact]
    public void Id_in_both_lists_stays_an_item_and_is_not_failed()
    {
        var r = P("{\"results\":[{\"itemId\":1}],\"failedItems\":[1]}", 1);
        Assert.Single(r.Items);
        Assert.Empty(r.FailedItemIds);
    }

    [Fact]
    public void Duplicate_result_for_an_id_keeps_the_first()
    {
        var r = P("{\"results\":[{\"itemId\":1,\"nq\":{\"minListing\":{\"world\":{\"price\":5}}}},{\"itemId\":1,\"nq\":{\"minListing\":{\"world\":{\"price\":6}}}}]}", 1);
        Assert.Equal(5L, Assert.Single(r.Items).Nq.MinListing.World);
    }

    [Fact]
    public void Result_entries_without_a_usable_id_are_skipped()
    {
        var r = P("{\"results\":[{},{\"itemId\":\"x\"},{\"itemId\":-3},7,{\"itemId\":4}]}", 4);
        Assert.Equal(new uint[] { 4 }, r.Items.Select(i => i.ItemId));
    }

    [Fact]
    public void Non_numeric_failed_entries_are_ignored()
    {
        var r = P("{\"results\":[],\"failedItems\":[\"a\",-1,5]}", 5);
        Assert.Equal(new uint[] { 5 }, r.FailedItemIds);
    }

    [Fact]
    public void Absent_scope_is_null_never_zero()
    {
        var nq = Assert.Single(P("{\"results\":[{\"itemId\":1,\"nq\":{\"minListing\":{\"dc\":{\"price\":7}},\"dailySaleVelocity\":{\"world\":{\"quantity\":0.5}}}}]}", 1).Items).Nq;
        Assert.Null(nq.MinListing.World);
        Assert.Equal(7L, nq.MinListing.DataCenter);
        Assert.Equal(0.5, nq.SalesPerDay.World);
        Assert.Null(nq.SalesPerDay.DataCenter);
        Assert.Null(nq.AverageSale.World);
    }

    [Fact]
    public void Wrong_typed_values_become_null()
    {
        var nq = Assert.Single(P("{\"results\":[{\"itemId\":1,\"nq\":{\"minListing\":{\"world\":{\"price\":\"x\"},\"dc\":5},\"averageSalePrice\":{\"world\":{}},\"dailySaleVelocity\":{\"world\":{\"quantity\":null}}}}]}", 1).Items).Nq;
        Assert.Null(nq.MinListing.World);
        Assert.Null(nq.MinListing.DataCenter);
        Assert.Null(nq.AverageSale.World);
        Assert.Null(nq.SalesPerDay.World);
    }

    [Fact]
    public void Whole_price_written_with_a_fraction_is_rounded_to_a_whole_gil()
    {
        var nq = Assert.Single(P("{\"results\":[{\"itemId\":1,\"nq\":{\"minListing\":{\"world\":{\"price\":55.0},\"dc\":{\"price\":54.6}}}}]}", 1).Items).Nq;
        Assert.Equal(55L, nq.MinListing.World);
        Assert.Equal(55L, nq.MinListing.DataCenter);
    }

    [Fact]
    public void Zero_price_is_kept_as_zero_not_dropped()
    {
        var nq = Assert.Single(P("{\"results\":[{\"itemId\":1,\"nq\":{\"minListing\":{\"world\":{\"price\":0}}}}]}", 1).Items).Nq;
        Assert.Equal(0L, nq.MinListing.World);
    }

    [Fact]
    public void Unusable_timestamps_give_a_null_upload_time()
    {
        var r = P("{\"results\":[{\"itemId\":1,\"worldUploadTimes\":[{\"worldId\":40,\"timestamp\":\"x\"}]},{\"itemId\":2,\"worldUploadTimes\":[{\"worldId\":40,\"timestamp\":9e30}]},{\"itemId\":3,\"worldUploadTimes\":[{\"worldId\":40}]}]}", 1, 2, 3);
        Assert.All(r.Items, i => Assert.Null(i.HomeUploadTime));
    }

    [Fact]
    public void Duplicate_home_world_entry_uses_the_first()
    {
        var m = Assert.Single(P("{\"results\":[{\"itemId\":1,\"worldUploadTimes\":[{\"worldId\":40,\"timestamp\":1000},{\"worldId\":40,\"timestamp\":2000}]}]}", 1).Items);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1000), m.HomeUploadTime);
    }
}
