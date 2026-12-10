using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class ListingsParserTests
{
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static IReadOnlyList<MaterialListing> For(ListingsResponse r, uint id) =>
        r.Items.Single(i => i.ItemId == id).Listings;

    // ---- multi-id shape ----

    [Fact]
    public void Multi_reads_price_and_quantity_in_body_order()
    {
        var r = ListingsParser.Parse(Fixture("listings-multi-synthetic.json"), new uint[] { 101, 102, 103, 104 });

        Assert.Equal(new[] { new MaterialListing(120, 5), new MaterialListing(100, 20) }, For(r, 101));
        Assert.Empty(r.FailedItemIds);
    }

    [Fact]
    public void Multi_skips_listings_with_zero_negative_missing_or_non_integer_fields()
    {
        var r = ListingsParser.Parse(Fixture("listings-multi-synthetic.json"), new uint[] { 101, 102, 103, 104 });

        Assert.Equal(new[] { new MaterialListing(60, 4) }, For(r, 102));
    }

    [Fact]
    public void Multi_gives_an_empty_entry_for_empty_and_unresolved_ids()
    {
        var r = ListingsParser.Parse(Fixture("listings-multi-synthetic.json"), new uint[] { 101, 102, 103, 104 });

        Assert.Equal(4, r.Items.Count);
        Assert.Empty(For(r, 103));
        Assert.Empty(For(r, 104));
    }

    [Fact]
    public void Multi_gives_an_empty_entry_for_a_requested_id_missing_from_the_body()
    {
        var r = ListingsParser.Parse(Fixture("listings-multi-synthetic.json"), new uint[] { 101, 999 });

        Assert.Equal(new uint[] { 101, 999 }, r.Items.Select(i => i.ItemId).ToArray());
        Assert.Empty(For(r, 999));
    }

    [Fact]
    public void Multi_ignores_ids_that_were_not_requested()
    {
        var r = ListingsParser.Parse(Fixture("listings-multi-synthetic.json"), new uint[] { 101 });

        Assert.Equal(new uint[] { 101 }, r.Items.Select(i => i.ItemId).ToArray());
    }

    // ---- single-id shape ----

    [Fact]
    public void Single_reads_the_root_listings_and_skips_bad_ones()
    {
        var r = ListingsParser.Parse(Fixture("listings-single-synthetic.json"), new uint[] { 101 });

        Assert.Equal(new[] { new MaterialListing(110, 7), new MaterialListing(130, 2) }, For(r, 101));
        Assert.Single(r.Items);
    }

    [Fact]
    public void Single_without_an_item_id_uses_the_only_requested_id()
    {
        var r = ListingsParser.Parse("""{ "listings": [ { "pricePerUnit": 5, "quantity": 1 } ] }""", new uint[] { 77 });

        Assert.Equal(new[] { new MaterialListing(5, 1) }, For(r, 77));
    }

    [Fact]
    public void Single_with_no_listings_property_is_an_empty_entry()
    {
        var r = ListingsParser.Parse("""{ "itemID": 77 }""", new uint[] { 77 });

        Assert.Empty(For(r, 77));
    }

    [Fact]
    public void Single_without_an_item_id_and_several_requested_ids_is_a_format_error()
    {
        Assert.Throws<FormatException>(() =>
            ListingsParser.Parse("""{ "listings": [] }""", new uint[] { 1, 2 }));
    }

    // ---- bad bodies ----

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{ not json")]
    [InlineData("[1, 2]")]
    [InlineData("\"text\"")]
    [InlineData("null")]
    public void Blank_invalid_or_non_object_bodies_are_format_errors(string body) =>
        Assert.Throws<FormatException>(() => ListingsParser.Parse(body, new uint[] { 1 }));

    // ---- data centers ----

    [Fact]
    public void DataCenters_reads_name_region_and_integer_world_ids()
    {
        var dcs = ListingsParser.ParseDataCenters(Fixture("data-centers-synthetic.json"));

        Assert.Equal(new[] { "Alpha", "Beta", "Gamma" }, dcs.Select(d => d.Name).ToArray());
        Assert.Equal("Europe", dcs[0].Region);
        Assert.Equal(new uint[] { 11, 12, 13 }, dcs[0].WorldIds);
    }

    [Fact]
    public void DataCenters_drops_non_integer_world_ids_and_skips_nameless_entries()
    {
        var dcs = ListingsParser.ParseDataCenters(Fixture("data-centers-synthetic.json"));

        Assert.Equal(new uint[] { 21, 22 }, dcs.Single(d => d.Name == "Beta").WorldIds);
        Assert.DoesNotContain(dcs, d => d.Region == "Nowhere");
    }

    [Fact]
    public void DataCenters_missing_region_is_empty_text_and_missing_worlds_is_an_empty_list()
    {
        var dcs = ListingsParser.ParseDataCenters(Fixture("data-centers-synthetic.json"));
        var gamma = dcs.Single(d => d.Name == "Gamma");

        Assert.Equal("", gamma.Region);
        Assert.Empty(gamma.WorldIds);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("not json")]
    [InlineData("\"x\"")]
    public void DataCenters_non_array_or_invalid_bodies_are_format_errors(string body) =>
        Assert.Throws<FormatException>(() => ListingsParser.ParseDataCenters(body));

    // ---- real Universalis bodies captured 2026-12-10 (owner-approved read-only requests) ----

    [Fact]
    public void Live_multi_body_parses_both_ladders_with_their_real_sizes()
    {
        var r = ListingsParser.Parse(Fixture("listings-aether-2-5057-live.json"), new uint[] { 2, 5057 });

        Assert.Equal(new uint[] { 2, 5057 }, r.Items.Select(i => i.ItemId).ToArray());
        Assert.Equal(550, For(r, 2).Count);
        Assert.Equal(138, For(r, 5057).Count);
        Assert.Empty(r.FailedItemIds);
    }

    [Fact]
    public void Live_multi_body_keeps_every_listing_positive_including_large_stacks()
    {
        var r = ListingsParser.Parse(Fixture("listings-aether-2-5057-live.json"), new uint[] { 2, 5057 });

        Assert.All(r.Items.SelectMany(i => i.Listings), l =>
        {
            Assert.True(l.PricePerUnit > 0);
            Assert.True(l.Quantity > 0);
        });
        Assert.Equal(9999, For(r, 2).Max(l => l.Quantity));
        Assert.Equal(99, For(r, 5057).Max(l => l.Quantity));
    }

    [Fact]
    public void Live_multi_body_ladders_stay_ascending_by_price_as_the_body_gives_them()
    {
        var r = ListingsParser.Parse(Fixture("listings-aether-2-5057-live.json"), new uint[] { 2, 5057 });

        Assert.Equal(new MaterialListing(60, 2000), For(r, 2).First());
        Assert.Equal(new MaterialListing(7777, 3000), For(r, 2).Last());
        Assert.Equal(new MaterialListing(45, 3), For(r, 5057).First());
        Assert.Equal(new MaterialListing(300000, 1), For(r, 5057).Last());
        foreach (var id in new uint[] { 2, 5057 })
        {
            var prices = For(r, id).Select(l => l.PricePerUnit).ToArray();
            Assert.Equal(prices.OrderBy(p => p).ToArray(), prices);
        }
    }

    [Fact]
    public void Live_single_body_yields_item_5057_with_138_ascending_listings_equal_to_the_multi_ladder()
    {
        var single = ListingsParser.Parse(Fixture("listings-aether-5057-single-live.json"), new uint[] { 5057 });
        var multi = ListingsParser.Parse(Fixture("listings-aether-2-5057-live.json"), new uint[] { 2, 5057 });

        Assert.Equal(new uint[] { 5057 }, single.Items.Select(i => i.ItemId).ToArray());
        Assert.Equal(138, For(single, 5057).Count);
        Assert.Equal(new MaterialListing(45, 3), For(single, 5057).First());
        Assert.Equal(For(multi, 5057).ToArray(), For(single, 5057).ToArray());
    }

    [Fact]
    public void Live_data_centers_parse_seventeen_entries_with_aether_holding_world_63()
    {
        var dcs = ListingsParser.ParseDataCenters(Fixture("data-centers-live.json"));

        Assert.Equal(17, dcs.Count);
        var aether = dcs.Single(d => d.Name == "Aether");
        Assert.Equal("North-America", aether.Region);
        Assert.Equal(new uint[] { 73, 79, 54, 63, 40, 65, 99, 57 }, aether.WorldIds);
        Assert.Contains(63u, aether.WorldIds);
    }

    [Fact]
    public void Live_data_centers_keep_non_ascii_names_and_regions_intact()
    {
        var dcs = ListingsParser.ParseDataCenters(Fixture("data-centers-live.json"));

        var names = dcs.Select(d => d.Name).ToArray();
        Assert.Contains("\u9646\u884c\u9e1f", names);
        Assert.Contains("\ud55c\uad6d", names);
        Assert.Contains("\u9678\u884c\u9ce5", names);
        Assert.Equal("\u4e2d\u56fd", dcs.Single(d => d.Name == "\u83ab\u53e4\u529b").Region);
        Assert.Equal("\u7e41\u4e2d\u670d", dcs.Single(d => d.Name == "\u9678\u884c\u9ce5").Region);
    }
}
