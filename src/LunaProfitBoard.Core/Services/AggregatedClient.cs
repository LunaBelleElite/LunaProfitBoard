using System.Net;
using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Fetches market figures in chunks, with retry and a short gap between requests.</summary>
public sealed class AggregatedClient : IAggregatedClient
{
    internal const int MaxIdsPerRequest = 100;
    internal const int MaxRetries = 3;
    // 200 ms: at most about 5 requests a second (owner ruling 2026-12-06, was 50 ms). Requests stay sequential.
    internal static readonly TimeSpan MinRequestGap = TimeSpan.FromMilliseconds(200);

    /// <summary>Base backoff; doubles each retry (1, 2, 4 seconds).</summary>
    internal static readonly TimeSpan BaseBackoff = TimeSpan.FromSeconds(1);

    // Verified by one live request (2026-12-06): base + aggregated/{world name}/{ids} returns 200.
    private const string BaseUrl = "https://universalis.app/api/v2/";

    private readonly IHttpGetter _http;
    private readonly Func<string, IReadOnlyCollection<uint>, uint, AggregatedResponse> _parse;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    /// <summary>Creates a client.</summary>
    /// <param name="http">The HTTP getter.</param>
    /// <param name="parse">Parses a response body; defaults to <see cref="AggregatedParser.Parse"/>.</param>
    /// <param name="delay">Waits for a time span; defaults to <see cref="Task.Delay(TimeSpan, CancellationToken)"/>.</param>
    public AggregatedClient(
        IHttpGetter http,
        Func<string, IReadOnlyCollection<uint>, uint, AggregatedResponse>? parse = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _http = http;
        _parse = parse ?? AggregatedParser.Parse;
        _delay = delay ?? Task.Delay;
    }

    /// <summary>How many requests a fetch of this many distinct items needs.</summary>
    /// <param name="distinctItemCount">Number of distinct items.</param>
    public static int RequestCount(int distinctItemCount) =>
        distinctItemCount <= 0 ? 0 : (distinctItemCount + MaxIdsPerRequest - 1) / MaxIdsPerRequest;

    /// <inheritdoc />
    public async Task<AggregatedResponse> GetAsync(IReadOnlyList<uint> itemIds, string scope, uint homeWorldId, IProgress<FetchProgress>? progress, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(itemIds);
        ct.ThrowIfCancellationRequested();

        var distinct = itemIds.Distinct().ToList();
        var total = RequestCount(distinct.Count);
        var items = new List<ItemMarket>();
        var failed = new List<uint>();

        for (int i = 0, done = 0; i < distinct.Count; i += MaxIdsPerRequest)
        {
            var chunk = distinct.Skip(i).Take(MaxIdsPerRequest).ToList();
            if (i > 0)
            {
                await _delay(MinRequestGap, ct).ConfigureAwait(false);
            }

            try
            {
                var body = await GetWithRetryAsync(BuildUrl(scope, chunk), ct).ConfigureAwait(false);
                var parsed = _parse(body, chunk, homeWorldId);
                items.AddRange(parsed.Items);
                failed.AddRange(parsed.FailedItemIds);
            }
            catch (Exception ex) when (ex is HttpRequestException or FormatException)
            {
                failed.AddRange(chunk);
            }

            progress?.Report(new FetchProgress(++done, total));
        }

        return new AggregatedResponse(items, failed);
    }

    // The one place the URL shape lives.
    private static string BuildUrl(string scope, IReadOnlyList<uint> ids) =>
        BaseUrl + "aggregated/" + Uri.EscapeDataString(scope) + "/" + string.Join(",", ids);

    private async Task<string> GetWithRetryAsync(string url, CancellationToken ct)
    {
        for (int attempt = 0; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                return await _http.GetStringAsync(url, ct).ConfigureAwait(false);
            }
            catch (HttpRequestException ex) when (attempt < MaxRetries && IsTransient(ex.StatusCode))
            {
                await _delay(TimeSpan.FromTicks(BaseBackoff.Ticks << attempt), ct).ConfigureAwait(false);
            }
        }
    }

    private static bool IsTransient(HttpStatusCode? code) =>
        code is not null && ((int)code == 429 || (int)code >= 500);
}
