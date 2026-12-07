namespace LunaProfitBoard.Core.Models;

/// <summary>A whole-number market figure for the home world and the home data center. Null means no figure.</summary>
/// <param name="World">The home world's figure.</param>
/// <param name="DataCenter">The home data center's figure.</param>
public sealed record ScopedLong(long? World, long? DataCenter);

/// <summary>A fractional market figure for the home world and the home data center. Null means no figure.</summary>
/// <param name="World">The home world's figure.</param>
/// <param name="DataCenter">The home data center's figure.</param>
public sealed record ScopedDouble(double? World, double? DataCenter);

/// <summary>Market figures for one item at one quality. World is always the home world, DataCenter the home data center.</summary>
/// <param name="MinListing">Lowest current listing price.</param>
/// <param name="AverageSale">Average sale price.</param>
/// <param name="SalesPerDay">Daily sale velocity.</param>
public sealed record QualityMarket(ScopedLong MinListing, ScopedDouble AverageSale, ScopedDouble SalesPerDay)
{
    /// <summary>A market with no figures at all.</summary>
    public static QualityMarket Empty { get; } = new(new ScopedLong(null, null), new ScopedDouble(null, null), new ScopedDouble(null, null));
}

/// <summary>Market figures for one item, both qualities.</summary>
/// <param name="ItemId">The item id.</param>
/// <param name="Nq">Normal quality figures.</param>
/// <param name="Hq">High quality figures.</param>
/// <param name="HomeUploadTime">When the home world's data was last uploaded, or null if unknown.</param>
public sealed record ItemMarket(uint ItemId, QualityMarket Nq, QualityMarket Hq, DateTimeOffset? HomeUploadTime)
{
    /// <summary>The figures for the given quality.</summary>
    /// <param name="quality">Which quality.</param>
    public QualityMarket For(Quality quality) => quality == Quality.Hq ? Hq : Nq;
}

/// <summary>What one market fetch returned.</summary>
/// <param name="Items">Items that came back with data.</param>
/// <param name="FailedItemIds">Requested items that did not come back with data.</param>
public sealed record AggregatedResponse(IReadOnlyList<ItemMarket> Items, IReadOnlyList<uint> FailedItemIds);

/// <summary>How far a multi-request fetch has got.</summary>
/// <param name="RequestsDone">Requests finished so far.</param>
/// <param name="RequestsTotal">Requests the whole fetch needs.</param>
public sealed record FetchProgress(int RequestsDone, int RequestsTotal);
