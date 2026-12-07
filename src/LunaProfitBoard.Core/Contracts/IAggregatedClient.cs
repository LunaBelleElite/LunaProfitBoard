using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Contracts;

/// <summary>Fetches market figures for many items.</summary>
public interface IAggregatedClient
{
    /// <summary>Fetches figures for the given items, in chunks.</summary>
    /// <param name="itemIds">Items to fetch.</param>
    /// <param name="scope">The home world or data center name to query.</param>
    /// <param name="homeWorldId">The home world id, used to pick its upload time.</param>
    /// <param name="progress">Receives progress after each request, or null.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<AggregatedResponse> GetAsync(IReadOnlyList<uint> itemIds, string scope, uint homeWorldId, IProgress<FetchProgress>? progress, CancellationToken ct);
}
