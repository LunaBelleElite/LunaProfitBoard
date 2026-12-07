namespace LunaProfitBoard.Core.Models;

/// <summary>One day's recorded home world price figures for an item at a quality.</summary>
/// <param name="Day">The day recorded.</param>
/// <param name="ItemId">The item id.</param>
/// <param name="Quality">The quality.</param>
/// <param name="MinListing">Lowest listing that day.</param>
/// <param name="AverageSale">Average sale price that day.</param>
/// <param name="SalesPerDay">Sales per day that day.</param>
public sealed record PriceSnapshot(
    DateOnly Day,
    uint ItemId,
    Quality Quality,
    long? MinListing,
    double? AverageSale,
    double? SalesPerDay);
