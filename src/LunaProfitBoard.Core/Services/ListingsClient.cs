using System.Net;
using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>
/// Fetches market listings in chunks, with retry and a short gap between requests, mirroring <see cref="AggregatedClient"/>.
/// Keeps no listing cache (the refresh layer does); only the data center list is cached, for six hours.
/// </summary>
/// <remarks>
/// Size estimate (illustrative, unmeasured): one listing with two fields is about 35-40 bytes of JSON. A 100-id chunk at an
/// assumed 50 listings per item per data center is about 200 KB; crystals and popular materials can carry hundreds of
/// listings each, so 1 MB per chunk is plausible. The HTTP getter's 30 s timeout bounds one request.
/// </remarks>
public sealed class ListingsClient : IListingsClient
{
    internal const int MaxIdsPerRequest = 100;
    internal const int MaxRetries = 3;
    // 200 ms between chunks, the same owner ruling as AggregatedClient (2026-12-06). Requests stay sequential.
    internal static readonly TimeSpan MinRequestGap = TimeSpan.FromMilliseconds(200);

    /// <summary>Base backoff; doubles each retry (1, 2, 4 seconds).</summary>
    internal static readonly TimeSpan BaseBackoff = TimeSpan.FromSeconds(1);

    internal static readonly TimeSpan DataCenterCacheLifetime = TimeSpan.FromHours(6);

    // Never sent: the listings=N parameter is unverified against the live API, and asking for fewer listings
    // could hide the units a larger quantity needs. A null value keeps it off; setting a number (owner ruling Q2 = B)
    // is the one-line change that turns it on.
    internal static readonly int? ListingsLimit = null;

    private const string BaseUrl = "https://universalis.app/api/v2/";
    private const string MultiFields = "items.listings.pricePerUnit,items.listings.quantity,unresolvedItems";
    private const string SingleFields = "itemID,listings.pricePerUnit,listings.quantity";

    private readonly IHttpGetter _http;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private IReadOnlyList<UniversalisDataCenter>? _dataCenters;
    private DateTimeOffset _dataCentersAt;

    /// <summary>Creates a client.</summary>
    /// <param name="http">The HTTP getter.</param>
    /// <param name="clock">The current time.</param>
    /// <param name="delay">Waits for a time span; defaults to <see cref="Task.Delay(TimeSpan, CancellationToken)"/>.</param>
    public ListingsClient(IHttpGetter http, Func<DateTimeOffset> clock, Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _http = http;
        _clock = clock;
        _delay = delay ?? Task.Delay;
    }

    /// <summary>How many requests a fetch of this many distinct items needs.</summary>
    /// <param name="distinctItemCount">Number of distinct items.</param>
    public static int RequestCount(int distinctItemCount) => AggregatedClient.RequestCount(distinctItemCount);

    /// <inheritdoc />
    public async Task<ListingsResponse> GetAsync(IReadOnlyList<uint> itemIds, string scope, IProgress<FetchProgress>? progress, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(itemIds);
        ct.ThrowIfCancellationRequested();

        var distinct = itemIds.Distinct().ToList();
        var total = RequestCount(distinct.Count);
        var items = new List<MaterialListings>();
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
                items.AddRange(ListingsParser.Parse(body, chunk).Items);
            }
            catch (HttpRequestException ex) when (chunk.Count == 1 && ex.StatusCode == HttpStatusCode.NotFound)
            {
                // A single item with nothing known about it: no listings, not a failure.
                items.Add(new MaterialListings(chunk[0], Array.Empty<MaterialListing>()));
            }
            catch (Exception ex) when (ex is HttpRequestException or FormatException)
            {
                failed.AddRange(chunk);
            }

            progress?.Report(new FetchProgress(++done, total));
        }

        return new ListingsResponse(items, failed);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<UniversalisDataCenter>> GetDataCentersAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (_dataCenters is { } cached && _clock() - _dataCentersAt < DataCenterCacheLifetime)
        {
            return cached;
        }

        var body = await GetWithRetryAsync(BaseUrl + "data-centers", ct).ConfigureAwait(false);
        var parsed = ListingsParser.ParseDataCenters(body);
        if (parsed.Count > 0)
        {
            _dataCenters = parsed;
            _dataCentersAt = _clock();
        }

        return parsed;
    }

    // The one place the listings URL shape lives.
    private static string BuildUrl(string scope, IReadOnlyList<uint> ids)
    {
        var url = BaseUrl + Uri.EscapeDataString(scope) + "/" + string.Join(",", ids)
            + "?entries=0&fields=" + (ids.Count == 1 ? SingleFields : MultiFields);
        if (ListingsLimit is { } limit)
        {
            url += "&listings=" + limit;
        }

        return url;
    }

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
