using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class WarningFlagsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fresh = Now.AddHours(-1);
    private static readonly SpikeInput Calm = new(100, 100.0);
    private static readonly IReadOnlyList<SpikeInput> NoMaterials = new List<SpikeInput>();

    private static RowFlags Run(
        double? perDay = 5.0,
        DateTimeOffset? upload = null,
        SpikeInput? product = null,
        IReadOnlyList<SpikeInput>? materials = null,
        long? median = null)
        => WarningFlags.Compute(perDay, upload ?? Fresh, Now, product ?? Calm, materials ?? NoMaterials, median);

    [Fact]
    public void Constants_hold_their_agreed_values()
    {
        Assert.Equal(0.5, WarningFlags.ThinSalesPerDay);
        Assert.Equal(TimeSpan.FromHours(24), WarningFlags.StaleAfter);
        Assert.Equal(2.0, WarningFlags.SpikeVsAverage);
        Assert.Equal(1.5, WarningFlags.SpikeVsMedian);
        Assert.Equal(3, WarningFlags.MinSnapshotsForMedian);
    }

    [Fact]
    public void Clean_inputs_give_no_flags() => Assert.Equal(RowFlags.None, Run());

    [Fact]
    public void Thin_below_the_edge() => Assert.Equal(RowFlags.ThinSales, Run(perDay: 0.49));

    [Fact]
    public void Thin_edge_exactly_half_a_sale_is_not_thin() => Assert.Equal(RowFlags.None, Run(perDay: 0.5));

    [Fact]
    public void Thin_when_no_sales_figure() => Assert.Equal(RowFlags.ThinSales, Run(perDay: null));

    [Fact]
    public void Stale_just_over_a_day() =>
        Assert.Equal(RowFlags.Stale, Run(upload: Now - WarningFlags.StaleAfter - TimeSpan.FromTicks(1)));

    [Fact]
    public void Stale_edge_exactly_a_day_is_not_stale() =>
        Assert.Equal(RowFlags.None, Run(upload: Now - WarningFlags.StaleAfter));

    [Fact]
    public void Stale_when_upload_time_unknown() =>
        Assert.Equal(RowFlags.Stale, WarningFlags.Compute(5.0, null, Now, Calm, NoMaterials, null));

    [Fact]
    public void Spike_vs_average_at_twice() => Assert.Equal(RowFlags.Spike, Run(product: new(200, 100.0)));

    [Fact]
    public void Spike_vs_average_edge_just_under_twice() => Assert.Equal(RowFlags.None, Run(product: new(199, 100.0)));

    [Fact]
    public void Spike_vs_average_needs_both_figures()
    {
        Assert.Equal(RowFlags.None, Run(product: new(500, null)));
        Assert.Equal(RowFlags.None, Run(product: new(null, 100.0)));
    }

    [Fact]
    public void Spike_vs_average_ignores_a_zero_average() => Assert.Equal(RowFlags.None, Run(product: new(500, 0.0)));

    [Fact]
    public void Spike_vs_median_at_one_and_a_half() =>
        Assert.Equal(RowFlags.Spike, Run(product: new(150, null), median: 100));

    [Fact]
    public void Spike_vs_median_edge_just_under() =>
        Assert.Equal(RowFlags.None, Run(product: new(149, null), median: 100));

    [Fact]
    public void Spike_vs_median_needs_a_median_and_a_listing()
    {
        Assert.Equal(RowFlags.None, Run(product: new(500, null), median: null));
        Assert.Equal(RowFlags.None, Run(product: new(null, null), median: 100));
        Assert.Equal(RowFlags.None, Run(product: new(500, null), median: 0));
    }

    [Fact]
    public void Material_spike_at_twice_its_average() =>
        Assert.Equal(RowFlags.Spike, Run(materials: new List<SpikeInput> { Calm, new(200, 100.0) }));

    [Fact]
    public void Material_spike_edge_just_under_twice() =>
        Assert.Equal(RowFlags.None, Run(materials: new List<SpikeInput> { new(199, 100.0) }));

    [Fact]
    public void Material_is_not_compared_with_the_product_median() =>
        Assert.Equal(RowFlags.None, Run(materials: new List<SpikeInput> { new(150, null) }, median: 100));

    [Fact]
    public void Flags_combine()
    {
        var flags = Run(perDay: 0.1, upload: Now.AddDays(-3), product: new(300, 100.0));
        Assert.Equal(RowFlags.ThinSales | RowFlags.Stale | RowFlags.Spike, flags);
    }
}
