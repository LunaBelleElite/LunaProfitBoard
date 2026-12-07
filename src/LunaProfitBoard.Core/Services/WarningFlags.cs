using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Decides which warnings a board row carries.</summary>
public static class WarningFlags
{
    /// <summary>Fewer home world sales per day than this is thin.</summary>
    public const double ThinSalesPerDay = 0.5;

    /// <summary>Home world data older than this is stale.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromHours(24);

    /// <summary>A listing this many times the average sale is a spike.</summary>
    public const double SpikeVsAverage = 2.0;

    /// <summary>A listing this many times the earlier median is a spike.</summary>
    public const double SpikeVsMedian = 1.5;

    /// <summary>The fewest earlier snapshots needed to trust a median.</summary>
    public const int MinSnapshotsForMedian = 3;

    /// <summary>Computes the thin sales, stale and spike flags only.</summary>
    /// <param name="homeSalesPerDay">Home world sales per day.</param>
    /// <param name="homeUploadTime">When the home world data was uploaded.</param>
    /// <param name="now">The current time.</param>
    /// <param name="product">The product's listing and average.</param>
    /// <param name="boughtMaterials">The listing and average of each bought material.</param>
    /// <param name="earlierMedian">The product's median earlier lowest listing, or null.</param>
    public static RowFlags Compute(
        double? homeSalesPerDay,
        DateTimeOffset? homeUploadTime,
        DateTimeOffset now,
        SpikeInput product,
        IReadOnlyList<SpikeInput> boughtMaterials,
        long? earlierMedian)
    {
        var flags = RowFlags.None;

        if (homeSalesPerDay is null || homeSalesPerDay.Value < ThinSalesPerDay)
        {
            flags |= RowFlags.ThinSales;
        }

        if (homeUploadTime is null || now - homeUploadTime.Value > StaleAfter)
        {
            flags |= RowFlags.Stale;
        }

        if (IsSpikeVsAverage(product) || IsSpikeVsMedian(product, earlierMedian) || boughtMaterials.Any(IsSpikeVsAverage))
        {
            flags |= RowFlags.Spike;
        }

        return flags;
    }

    private static bool IsSpikeVsAverage(SpikeInput input)
        => input.MinListing is long listing
           && input.AverageSale is double average
           && average > 0
           && listing >= SpikeVsAverage * average;

    private static bool IsSpikeVsMedian(SpikeInput input, long? median)
        => input.MinListing is long listing
           && median is long m
           && m > 0
           && listing >= SpikeVsMedian * m;
}
