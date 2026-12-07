using System.Net;
using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class AggregatedClientTests
{
    private sealed class FakeHttp : IHttpGetter
    {
        private readonly List<string> _events;
        private readonly Func<string, int, Task<string>> _behavior;
        private readonly Dictionary<string, int> _attempts = new();
        public List<string> Urls { get; } = new();
        public int InFlight;
        public int MaxInFlight;

        public FakeHttp(List<string> events, Func<string, int, Task<string>>? behavior = null)
        {
            _events = events;
            _behavior = behavior ?? ((_, _) => Task.FromResult("{}"));
        }

        public async Task<string> GetStringAsync(string url, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Urls.Add(url);
            var attempt = _attempts.TryGetValue(url, out var n) ? n : 0;
            _attempts[url] = attempt + 1;
            _events.Add("get:" + IdsOf(url).First());
            var now = Interlocked.Increment(ref InFlight);
            MaxInFlight = Math.Max(MaxInFlight, now);
            try
            {
                await Task.Yield();
                return await _behavior(url, attempt);
            }
            finally
            {
                Interlocked.Decrement(ref InFlight);
            }
        }
    }

    private sealed class SyncProgress : IProgress<FetchProgress>
    {
        public List<FetchProgress> Reports { get; } = new();
        public void Report(FetchProgress value) => Reports.Add(value);
    }

    private sealed class Rig
    {
        public List<string> Events { get; } = new();
        public List<TimeSpan> Delays { get; } = new();
        public List<(IReadOnlyCollection<uint> Ids, uint World)> ParseCalls { get; } = new();
        public FakeHttp Http { get; }
        public AggregatedClient Client { get; }

        public Rig(Func<string, int, Task<string>>? behavior = null, uint? formatErrorOnId = null, Func<TimeSpan, CancellationToken, Task>? delay = null)
        {
            Http = new FakeHttp(Events, behavior);
            Client = new AggregatedClient(
                Http,
                (body, ids, world) =>
                {
                    ParseCalls.Add((ids, world));
                    if (formatErrorOnId is { } bad && ids.Contains(bad))
                    {
                        throw new FormatException("bad body");
                    }
                    var empty = QualityMarket.Empty;
                    return new AggregatedResponse(ids.Select(i => new ItemMarket(i, empty, empty, null)).ToList(), Array.Empty<uint>());
                },
                delay ?? ((span, ct) =>
                {
                    ct.ThrowIfCancellationRequested();
                    Delays.Add(span);
                    Events.Add("delay:" + (long)span.TotalMilliseconds);
                    return Task.CompletedTask;
                }));
        }
    }

    private static List<uint> IdsOf(string url) =>
        url.Split('/').Last().Split(',').Select(uint.Parse).ToList();

    private static List<uint> Range(uint from, int count) => Enumerable.Range(0, count).Select(i => from + (uint)i).ToList();

    private static HttpRequestException Status(HttpStatusCode code) => new("status", null, code);

    // ---- request counting and chunking ----

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(100, 1)]
    [InlineData(101, 2)]
    [InlineData(200, 2)]
    [InlineData(250, 3)]
    public void RequestCount_is_ceiling_of_ids_over_100(int ids, int expected) =>
        Assert.Equal(expected, AggregatedClient.RequestCount(ids));

    [Fact]
    public void Constants_hold_the_agreed_values()
    {
        Assert.Equal(100, AggregatedClient.MaxIdsPerRequest);
        Assert.Equal(3, AggregatedClient.MaxRetries);
        // Superseded 2026-12-06 (owner ruling: be a considerate Universalis user, at most ~5 requests a second): was 50 ms.
        Assert.Equal(TimeSpan.FromMilliseconds(200), AggregatedClient.MinRequestGap);
    }

    [Fact]
    public async Task Duplicate_ids_are_requested_once()
    {
        var rig = new Rig();
        var result = await rig.Client.GetAsync(new uint[] { 3, 1, 3, 2, 1 }, "Somewhere", 7, null, CancellationToken.None);

        Assert.Single(rig.Http.Urls);
        Assert.Equal(new uint[] { 3, 1, 2 }, IdsOf(rig.Http.Urls[0]));
        Assert.Equal(3, result.Items.Count);
    }

    [Fact]
    public async Task Empty_input_makes_no_request()
    {
        var rig = new Rig();
        var result = await rig.Client.GetAsync(Array.Empty<uint>(), "Somewhere", 7, null, CancellationToken.None);

        Assert.Empty(rig.Http.Urls);
        Assert.Empty(result.Items);
        Assert.Empty(result.FailedItemIds);
    }

    [Fact]
    public async Task Ids_are_split_into_chunks_of_100_and_sent_one_at_a_time()
    {
        var rig = new Rig();
        var result = await rig.Client.GetAsync(Range(1, 250), "Somewhere", 7, null, CancellationToken.None);

        Assert.Equal(new[] { 100, 100, 50 }, rig.Http.Urls.Select(u => IdsOf(u).Count).ToArray());
        Assert.Equal(1u, IdsOf(rig.Http.Urls[0]).First());
        Assert.Equal(101u, IdsOf(rig.Http.Urls[1]).First());
        Assert.Equal(201u, IdsOf(rig.Http.Urls[2]).First());
        Assert.Equal(1, rig.Http.MaxInFlight);
        Assert.Equal(250, result.Items.Count);
    }

    [Fact]
    public async Task Exactly_100_ids_is_one_request()
    {
        var rig = new Rig();
        await rig.Client.GetAsync(Range(1, 100), "Somewhere", 7, null, CancellationToken.None);
        Assert.Single(rig.Http.Urls);
    }

    // ---- URL (verified shape) ----

    [Fact]
    public async Task Url_has_the_verified_shape_with_escaped_scope()
    {
        var rig = new Rig();
        await rig.Client.GetAsync(new uint[] { 5, 6 }, "Some World", 7, null, CancellationToken.None);

        var url = rig.Http.Urls.Single();
        Assert.StartsWith("https://", url);
        Assert.EndsWith("/aggregated/Some%20World/5,6", url);
    }

    [Fact]
    public async Task Parse_receives_the_chunk_ids_and_the_home_world_id()
    {
        var rig = new Rig();
        await rig.Client.GetAsync(Range(1, 150), "Somewhere", 42, null, CancellationToken.None);

        Assert.Equal(2, rig.ParseCalls.Count);
        Assert.Equal(100, rig.ParseCalls[0].Ids.Count);
        Assert.Equal(50, rig.ParseCalls[1].Ids.Count);
        Assert.All(rig.ParseCalls, c => Assert.Equal(42u, c.World));
    }

    // ---- throttle ----

    [Fact]
    public async Task Gap_of_200ms_sits_between_chunks_and_never_before_the_first_or_after_the_last()
    {
        var rig = new Rig();
        await rig.Client.GetAsync(Range(1, 250), "Somewhere", 7, null, CancellationToken.None);

        // Superseded 2026-12-06: the gap was 50 ms (delay:50), now 200 ms.
        Assert.Equal(new[] { "get:1", "delay:200", "get:101", "delay:200", "get:201" }, rig.Events);
    }

    [Fact]
    public async Task A_single_chunk_waits_for_nothing()
    {
        var rig = new Rig();
        await rig.Client.GetAsync(Range(1, 100), "Somewhere", 7, null, CancellationToken.None);

        Assert.Empty(rig.Delays);
    }

    // ---- retry ----

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Transient_status_is_retried_with_1_2_4_second_backoff(HttpStatusCode code)
    {
        var rig = new Rig((_, attempt) => attempt < 3 ? throw Status(code) : Task.FromResult("{}"));
        var result = await rig.Client.GetAsync(new uint[] { 1, 2 }, "Somewhere", 7, null, CancellationToken.None);

        Assert.Equal(4, rig.Http.Urls.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4) }, rig.Delays);
        Assert.Equal(2, result.Items.Count);
        Assert.Empty(result.FailedItemIds);
    }

    [Fact]
    public async Task Exhausted_retries_fail_that_chunk_and_the_next_chunk_still_runs()
    {
        var rig = new Rig((url, _) => IdsOf(url).First() == 1
            ? throw Status(HttpStatusCode.TooManyRequests)
            : Task.FromResult("{}"));
        var result = await rig.Client.GetAsync(Range(1, 150), "Somewhere", 7, null, CancellationToken.None);

        Assert.Equal(4, rig.Http.Urls.Count(u => IdsOf(u).First() == 1));
        Assert.Equal(1, rig.Http.Urls.Count(u => IdsOf(u).First() == 101));
        Assert.Equal(Range(1, 100), result.FailedItemIds.ToList());
        Assert.Equal(Range(101, 50), result.Items.Select(i => i.ItemId).ToList());
        // Superseded 2026-12-06: the inter-chunk gap was 50 ms, now 200 ms.
        Assert.Equal(new[] { 1000L, 2000, 4000, 200 }, rig.Delays.Select(d => (long)d.TotalMilliseconds).ToArray());
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Non_transient_status_is_not_retried_and_fails_that_chunk_only(HttpStatusCode code)
    {
        var rig = new Rig((url, _) => IdsOf(url).First() == 1
            ? throw Status(code)
            : Task.FromResult("{}"));
        var result = await rig.Client.GetAsync(Range(1, 150), "Somewhere", 7, null, CancellationToken.None);

        Assert.Equal(2, rig.Http.Urls.Count);
        Assert.Equal(Range(1, 100), result.FailedItemIds.ToList());
        Assert.Equal(50, result.Items.Count);
        // Superseded 2026-12-06: the inter-chunk gap was 50 ms, now 200 ms.
        Assert.Equal(new[] { 200L }, rig.Delays.Select(d => (long)d.TotalMilliseconds).ToArray());
    }

    [Fact]
    public async Task A_transport_failure_with_no_status_is_not_retried()
    {
        var rig = new Rig((_, _) => throw new HttpRequestException("no route"));
        var result = await rig.Client.GetAsync(new uint[] { 1, 2 }, "Somewhere", 7, null, CancellationToken.None);

        Assert.Single(rig.Http.Urls);
        Assert.Equal(new uint[] { 1, 2 }, result.FailedItemIds);
        Assert.Empty(rig.Delays);
    }

    // ---- parse failure ----

    [Fact]
    public async Task FormatException_fails_that_chunk_and_the_next_chunk_still_runs()
    {
        var rig = new Rig(formatErrorOnId: 1);
        var result = await rig.Client.GetAsync(Range(1, 150), "Somewhere", 7, null, CancellationToken.None);

        Assert.Equal(2, rig.Http.Urls.Count);
        Assert.Equal(Range(1, 100), result.FailedItemIds.ToList());
        Assert.Equal(Range(101, 50), result.Items.Select(i => i.ItemId).ToList());
    }

    [Fact]
    public async Task Failed_ids_reported_by_parse_are_kept_alongside_failed_chunks()
    {
        var http = new FakeHttp(new List<string>());
        var client = new AggregatedClient(
            http,
            (_, ids, _) => new AggregatedResponse(Array.Empty<ItemMarket>(), new uint[] { ids.First() }),
            (_, _) => Task.CompletedTask);
        var result = await client.GetAsync(Range(1, 150), "Somewhere", 7, null, CancellationToken.None);

        Assert.Equal(new uint[] { 1, 101 }, result.FailedItemIds);
    }

    // ---- cancellation ----

    [Fact]
    public async Task Cancelled_before_start_throws_and_requests_nothing()
    {
        var rig = new Rig();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            rig.Client.GetAsync(new uint[] { 1 }, "Somewhere", 7, null, cts.Token));
        Assert.Empty(rig.Http.Urls);
    }

    [Fact]
    public async Task Cancelled_during_a_request_throws_and_later_chunks_do_not_run()
    {
        using var cts = new CancellationTokenSource();
        var rig = new Rig((_, _) =>
        {
            cts.Cancel();
            throw new OperationCanceledException(cts.Token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            rig.Client.GetAsync(Range(1, 250), "Somewhere", 7, null, cts.Token));
        Assert.Single(rig.Http.Urls);
    }

    [Fact]
    public async Task Cancelled_during_a_backoff_wait_throws()
    {
        using var cts = new CancellationTokenSource();
        var rig = new Rig(
            (_, _) => throw Status(HttpStatusCode.TooManyRequests),
            delay: (_, ct) =>
            {
                cts.Cancel();
                ct.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            rig.Client.GetAsync(new uint[] { 1 }, "Somewhere", 7, null, cts.Token));
        Assert.Single(rig.Http.Urls);
    }

    // ---- progress ----

    [Fact]
    public async Task Progress_is_reported_after_each_chunk()
    {
        var rig = new Rig();
        var progress = new SyncProgress();
        await rig.Client.GetAsync(Range(1, 250), "Somewhere", 7, progress, CancellationToken.None);

        Assert.Equal(new[] { new FetchProgress(1, 3), new FetchProgress(2, 3), new FetchProgress(3, 3) }, progress.Reports);
    }

    [Fact]
    public async Task Progress_counts_a_failed_chunk_as_done()
    {
        var rig = new Rig(formatErrorOnId: 1);
        var progress = new SyncProgress();
        await rig.Client.GetAsync(Range(1, 150), "Somewhere", 7, progress, CancellationToken.None);

        Assert.Equal(new[] { new FetchProgress(1, 2), new FetchProgress(2, 2) }, progress.Reports);
    }

    [Fact]
    public async Task Progress_total_uses_distinct_ids()
    {
        var rig = new Rig();
        var progress = new SyncProgress();
        await rig.Client.GetAsync(new uint[] { 1, 1, 1 }, "Somewhere", 7, progress, CancellationToken.None);

        Assert.Equal(new[] { new FetchProgress(1, 1) }, progress.Reports);
    }

    // ---- no cache ----

    [Fact]
    public async Task Repeating_a_fetch_requests_again()
    {
        var rig = new Rig();
        await rig.Client.GetAsync(new uint[] { 1, 2 }, "Somewhere", 7, null, CancellationToken.None);
        await rig.Client.GetAsync(new uint[] { 1, 2 }, "Somewhere", 7, null, CancellationToken.None);

        Assert.Equal(2, rig.Http.Urls.Count);
    }
}
