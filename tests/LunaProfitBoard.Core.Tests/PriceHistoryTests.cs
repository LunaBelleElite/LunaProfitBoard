using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class PriceHistoryTests
{
    private static readonly DateOnly Today = new(2026, 12, 6);

    private static PriceSnapshot Snap(DateOnly day, long? min, uint item = 100, Quality q = Quality.Nq) =>
        new(day, item, q, min, 10.0, 1.5);

    private static PriceHistory With(params PriceSnapshot[] snaps)
    {
        var h = PriceHistory.Load(null);
        h.Record(snaps);
        return h;
    }

    [Fact]
    public void KeepDays_is_thirty() => Assert.Equal(30, PriceHistory.KeepDays);

    [Fact]
    public void Round_trip_keeps_every_field()
    {
        var a = new PriceSnapshot(Today, 5, Quality.Hq, 1234, 99.5, 2.25);
        var b = new PriceSnapshot(Today.AddDays(-1), 6, Quality.Nq, null, null, null);
        var loaded = PriceHistory.Load(With(a, b).Serialize());

        Assert.Null(loaded.LoadError);
        Assert.Equal(2, loaded.Snapshots.Count);
        Assert.Contains(a, loaded.Snapshots);
        Assert.Contains(b, loaded.Snapshots);
    }

    [Fact]
    public void Record_replaces_same_day_item_and_quality()
    {
        var h = With(Snap(Today, 100));
        h.Record(new[] { Snap(Today, 200) });

        Assert.Single(h.Snapshots);
        Assert.Equal(200, h.Snapshots[0].MinListing);
    }

    [Fact]
    public void Record_keeps_different_quality_item_and_day()
    {
        var h = With(Snap(Today, 1), Snap(Today, 2, q: Quality.Hq), Snap(Today, 3, item: 7), Snap(Today.AddDays(-1), 4));
        Assert.Equal(4, h.Snapshots.Count);
    }

    [Fact]
    public void Prune_keeps_age_thirty_and_drops_age_thirty_one()
    {
        var keep = Snap(Today.AddDays(-30), 1);
        var drop = Snap(Today.AddDays(-31), 2);
        var h = With(keep, drop, Snap(Today, 3));

        var dropped = h.Prune(Today);

        Assert.Equal(1, dropped);
        Assert.Equal(2, h.Snapshots.Count);
        Assert.Contains(keep, h.Snapshots);
        Assert.DoesNotContain(drop, h.Snapshots);
    }

    [Fact]
    public void Prune_with_nothing_old_drops_nothing()
    {
        var h = With(Snap(Today, 1));
        Assert.Equal(0, h.Prune(Today));
    }

    [Fact]
    public void Median_of_odd_count_is_the_middle()
    {
        var h = With(Snap(Today.AddDays(-1), 500), Snap(Today.AddDays(-2), 100), Snap(Today.AddDays(-3), 300));
        Assert.Equal(300, h.EarlierMedian(100, Quality.Nq, Today));
    }

    [Fact]
    public void Median_of_even_count_is_mean_of_middle_two()
    {
        var h = With(Snap(Today.AddDays(-1), 100), Snap(Today.AddDays(-2), 200), Snap(Today.AddDays(-3), 400), Snap(Today.AddDays(-4), 900));
        Assert.Equal(300, h.EarlierMedian(100, Quality.Nq, Today));
    }

    [Fact]
    public void Median_with_fewer_than_three_is_null()
    {
        var h = With(Snap(Today.AddDays(-1), 100), Snap(Today.AddDays(-2), 200));
        Assert.Null(h.EarlierMedian(100, Quality.Nq, Today));
    }

    [Fact]
    public void Median_excludes_today_other_items_other_quality_and_null_listings()
    {
        var h = With(
            Snap(Today, 1000000),
            Snap(Today.AddDays(-1), 10),
            Snap(Today.AddDays(-2), 20),
            Snap(Today.AddDays(-3), null),
            Snap(Today.AddDays(-4), 5000, item: 999),
            Snap(Today.AddDays(-5), 5000, q: Quality.Hq));
        Assert.Null(h.EarlierMedian(100, Quality.Nq, Today));

        h.Record(new[] { Snap(Today.AddDays(-6), 30) });
        Assert.Equal(20, h.EarlierMedian(100, Quality.Nq, Today));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_input_gives_empty_history_and_never_throws(string? text)
    {
        var h = PriceHistory.Load(text);
        Assert.Empty(h.Snapshots);
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("{\"a\":1}")]
    [InlineData("[{\"Day\":\"nonsense\"}]")]
    public void Corrupt_input_gives_empty_history_with_error_and_never_throws(string text)
    {
        var h = PriceHistory.Load(text);
        Assert.Empty(h.Snapshots);
        Assert.False(string.IsNullOrEmpty(h.LoadError));
    }

    [Fact]
    public void Good_input_has_no_load_error() =>
        Assert.Null(PriceHistory.Load(With(Snap(Today, 1)).Serialize()).LoadError);

    [Fact]
    public void Empty_history_serializes_and_reloads()
    {
        var h = PriceHistory.Load(PriceHistory.Load(null).Serialize());
        Assert.Null(h.LoadError);
        Assert.Empty(h.Snapshots);
    }
}
