using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Contracts;

/// <summary>Fetches market listings and data center names.</summary>
public interface IListingsClient
{
    /// <summary>Fetches the listings of the given items.</summary>
    /// <param name="itemIds">Distinct item ids.</param>
    /// <param name="scope">World, data center or region name.</param>
    /// <param name="progress">Optional progress sink.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<ListingsResponse> GetAsync(IReadOnlyList<uint> itemIds, string scope, IProgress<FetchProgress>? progress, CancellationToken ct);

    /// <summary>Fetches the data centers and their worlds.</summary>
    /// <param name="ct">Cancellation token.</param>
    Task<IReadOnlyList<UniversalisDataCenter>> GetDataCentersAsync(CancellationToken ct);
}
