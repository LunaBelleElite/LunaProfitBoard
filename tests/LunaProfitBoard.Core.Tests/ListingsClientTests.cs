using System.Net;
using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class ListingsClientTests
{
    private const string Base = "https://universalis.app/api/v2/";
    private const string MultiFields = "items.listings.pricePerUnit,items.listings.quantity,unresolvedItems";
    private const string SingleFields = "itemID,listings.pricePerUnit,listings.quantity";

    private sealed class FakeHttp : IHttpGetter
    {
        private readonly Func<string, int, string> _behavior;
        private readonly Dictionary<string, int> _attempts = new();
        public List<string> Urls { get; } = new();

        public FakeHttp(Func<string, int, string>? behavior = null) =>
            _behavior = behavior ?? ((url, _) => EmptyBody(url));

        public Task<string> GetStringAsync(string url, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Urls.Add(url);
            var attempt = _attempts.TryGetValue(url, out var n) ? n : 0;
            _attempts[url] = attempt + 1;
            return Task.FromResult(_behavior(url, attempt));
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
        public FakeHttp Http { get; }
        public ListingsClient Client { get; }
        public DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        public Rig(Func<string, int, string>? behavior = null, Func<TimeSpan, CancellationToken, Task>? delay = null)
        {
            Http = new FakeHttp(behavior);
            Client = new ListingsClient(Http, () => Now, delay ?? ((span, ct) =>
            {
                ct.ThrowIfCancellationRequested();
                Delays.Add(span);
                return Task.CompletedTask;
            }));
        }
    }

    private static List<uint> IdsOf(string url) =>
        url.Split('?')[0].Split('/').Last().Split(',').Select(uint.Parse).ToList();

    private static List<uint> Range(uint from, int count) => Enumerable.Range(0, count).Select(i => from + (uint)i).ToList();

    private static HttpRequestException Status(HttpStatusCode code) => new("status", null, code);

    // A well-formed empty body of the right shape for the ids in the URL.
    private static string EmptyBody(string url)
    {
        var ids = IdsOf(url);
        return ids.Count == 1
            ? "{\"itemID\":" + ids[0] + ",\"listings\":[]}"
            : "{\"items\":{" + string.Join(",", ids.Select(i => "\"" + i + "\":{\"listings\":[]}")) + "}}";
    }

    // ---- constants and counting ----

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(100, 1)]
    [InlineData(101, 2)]
    [InlineData(250, 3)]
    public void RequestCount_is_ceiling_of_ids_over_100(int ids, int expected) =>
        Assert.Equal(expected, ListingsClient.RequestCount(ids));

    [Fact]
    public void Constants_hold_the_agreed_values()
    {
        Assert.Equal(100, ListingsClient.MaxIdsPerRequest);
        Assert.Equal(3, ListingsClient.MaxRetries);
        Assert.Equal(TimeSpan.FromMilliseconds(200), ListingsClient.MinRequestGap);
        Assert.Equal(TimeSpan.FromSeconds(1), ListingsClient.BaseBackoff);
        Assert.Equal(TimeSpan.FromHours(6), ListingsClient.DataCenterCacheLifetime);
    }

    [Fact]
    public void Listings_limit_is_not_sent()
    {
        // Q2 = A: never send listings=N. A one-line change here is the way to turn it on.
        Assert.Null(ListingsClient.ListingsLimit);
    }

    // ---- URL text ----

    [Fact]
    public async Task One_id_url_uses_the_single_item_fields()
    {
        var rig = new Rig();
        await rig.Client.GetAsync(new uint[] { 5057 }, "Chaos", null, CancellationToken.None);

        Assert.Equal(Base + "5057?entries=0&fields=" + SingleFields, rig.Http.Urls.Single().Replace("/Chaos/", "/"));
        Assert.StartsWith(Base + "Chaos/5057?", rig.Http.Urls.Single());
    }

    [Fact]
    public async Task Several_ids_url_uses_the_multi_item_fields()
    {
        var rig = new Rig();
        await rig.Client.GetAsync(new uint[] { 5057, 7612, 8 }, "Chaos", null, CancellationToken.None);

        Assert.Equal(Base + "Chaos/5057,7612,8?entries=0&fields=" + MultiFields, rig.Http.Urls.Single());
    }

    [Fact]
    public async Task Urls_never_contain_a_listings_limit()
    {
        var rig = new Rig();
        await rig.Client.GetAsync(Range(1, 101), "Chaos", null, CancellationToken.None);
        await rig.Client.GetAsync(new uint[] { 9 }, "Chaos", null, CancellationToken.None);

        Assert.All(rig.Http.Urls, u => Assert.DoesNotContain("listings=", u));
        Assert.All(rig.Http.Urls, u => Assert.Contains("entries=0", u));
    }

    [Fact]
    public async Task Scope_is_escaped()
    {
        var rig = new Rig();
        await rig.Client.GetAsync(new uint[] { 1, 2 }, "Some World/x", null, CancellationToken.None);

        Assert.StartsWith(Base + "Some%20World%2Fx/1,2?", rig.Http.Urls.Single());
    }

    // ---- chunking and the gap ----

    [Fact]
    public async Task Duplicate_ids_are_requested_once_in_first_seen_order()
    {
        var rig = new Rig();
        var result = await rig.Client.GetAsync(new uint[] { 3, 1, 3, 2, 1 }, "W", null, CancellationToken.None);

        Assert.Equal(new uint[] { 3, 1, 2 }, IdsOf(rig.Http.Urls.Single()));
        Assert.Equal(new uint[] { 3, 1, 2 }, result.Items.Select(i => i.ItemId).ToArray());
    }

    [Fact]
    public async Task Empty_input_makes_no_request_and_no_progress()
    {
        var rig = new Rig();
        var progress = new SyncProgress();
        var result = await rig.Client.GetAsync(Array.Empty<uint>(), "W", progress, CancellationToken.None);

        Assert.Empty(rig.Http.Urls);
        Assert.Empty(result.Items);
        Assert.Empty(result.FailedItemIds);
        Assert.Empty(progress.Reports);
    }

    [Theory]
    [InlineData(100, new[] { 100 })]
    [InlineData(101, new[] { 100, 1 })]
    [InlineData(250, new[] { 100, 100, 50 })]
    public async Task Ids_are_split_into_chunks_of_100(int count, int[] sizes)
    {
        var rig = new Rig();
        var result = await rig.Client.GetAsync(Range(1, count), "W", null, CancellationToken.None);

        Assert.Equal(sizes, rig.Http.Urls.Select(u => IdsOf(u).Count).ToArray());
        Assert.Equal(count, result.Items.Count);
    }

    [Fact]
    public async Task Gap_is_waited_between_chunks_only()
    {
        var rig = new Rig();
        await rig.Client.GetAsync(Range(1, 1), "W", null, CancellationToken.None);
        Assert.Empty(rig.Delays);

        await rig.Client.GetAsync(Range(1, 250), "W", null, CancellationToken.None);
        Assert.Equal(new[] { TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(200) }, rig.Delays.ToArray());
    }

    // ---- retry ----

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Transient_status_is_retried_with_growing_backoff_then_succeeds(HttpStatusCode code)
    {
        var rig = new Rig((url, attempt) => attempt < 2 ? throw Status(code) : EmptyBody(url));
        var result = await rig.Client.GetAsync(new uint[] { 1, 2 }, "W", null, CancellationToken.None);

        Assert.Equal(3, rig.Http.Urls.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2) }, rig.Delays.ToArray());
        Assert.Equal(2, result.Items.Count);
        Assert.Empty(result.FailedItemIds);
    }

    [Fact]
    public async Task Retries_stop_after_three_with_one_two_four_second_waits_and_the_chunk_fails()
    {
        var rig = new Rig((_, _) => throw Status(HttpStatusCode.BadGateway));
        var result = await rig.Client.GetAsync(new uint[] { 1, 2 }, "W", null, CancellationToken.None);

        Assert.Equal(4, rig.Http.Urls.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4) }, rig.Delays.ToArray());
        Assert.Equal(new uint[] { 1, 2 }, result.FailedItemIds.ToArray());
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task Status_400_is_not_retried_and_fails_the_chunk()
    {
        var rig = new Rig((_, _) => throw Status(HttpStatusCode.BadRequest));
        var result = await rig.Client.GetAsync(new uint[] { 1, 2 }, "W", null, CancellationToken.None);

        Assert.Single(rig.Http.Urls);
        Assert.Empty(rig.Delays);
        Assert.Equal(new uint[] { 1, 2 }, result.FailedItemIds.ToArray());
    }

    [Fact]
    public async Task Null_status_is_not_retried_and_fails_the_chunk()
    {
        var rig = new Rig((_, _) => throw new HttpRequestException("network down"));
        var result = await rig.Client.GetAsync(new uint[] { 1, 2 }, "W", null, CancellationToken.None);

        Assert.Single(rig.Http.Urls);
        Assert.Empty(rig.Delays);
        Assert.Equal(new uint[] { 1, 2 }, result.FailedItemIds.ToArray());
    }

    // ---- failure isolation ----

    [Fact]
    public async Task A_failed_chunk_lists_its_ids_and_the_next_chunk_still_runs()
    {
        var rig = new Rig((url, _) => IdsOf(url).First() == 1 ? throw Status(HttpStatusCode.BadRequest) : EmptyBody(url));
        var result = await rig.Client.GetAsync(Range(1, 150), "W", null, CancellationToken.None);

        Assert.Equal(2, rig.Http.Urls.Count);
        Assert.Equal(Range(1, 100), result.FailedItemIds.ToList());
        Assert.Equal(Range(101, 50), result.Items.Select(i => i.ItemId).ToList());
    }

    [Fact]
    public async Task A_body_that_does_not_parse_fails_its_chunk()
    {
        var rig = new Rig((url, _) => IdsOf(url).First() == 1 ? "not json" : EmptyBody(url));
        var result = await rig.Client.GetAsync(Range(1, 150), "W", null, CancellationToken.None);

        Assert.Equal(Range(1, 100), result.FailedItemIds.ToList());
        Assert.Equal(50, result.Items.Count);
    }

    [Fact]
    public async Task Status_404_on_a_one_id_chunk_is_an_empty_entry_not_a_failure()
    {
        var rig = new Rig((_, _) => throw Status(HttpStatusCode.NotFound));
        var result = await rig.Client.GetAsync(new uint[] { 42 }, "W", null, CancellationToken.None);

        Assert.Empty(result.FailedItemIds);
        var entry = Assert.Single(result.Items);
        Assert.Equal(42u, entry.ItemId);
        Assert.Empty(entry.Listings);
    }

    [Fact]
    public async Task Status_404_on_a_several_id_chunk_is_a_failure()
    {
        var rig = new Rig((_, _) => throw Status(HttpStatusCode.NotFound));
        var result = await rig.Client.GetAsync(new uint[] { 42, 43 }, "W", null, CancellationToken.None);

        Assert.Equal(new uint[] { 42, 43 }, result.FailedItemIds.ToArray());
        Assert.Empty(result.Items);
    }

    // ---- parsing is wired in ----

    [Fact]
    public async Task Listings_from_the_body_reach_the_result()
    {
        var rig = new Rig((_, _) => """{"items":{"1":{"listings":[{"pricePerUnit":10,"quantity":3}]},"2":{"listings":[]}}}""");
        var result = await rig.Client.GetAsync(new uint[] { 1, 2 }, "W", null, CancellationToken.None);

        Assert.Equal(new[] { new MaterialListing(10, 3) }, result.Items.Single(i => i.ItemId == 1).Listings);
        Assert.Empty(result.Items.Single(i => i.ItemId == 2).Listings);
    }

    // ---- cancellation and progress ----

    [Fact]
    public async Task A_cancelled_token_throws_before_any_request()
    {
        var rig = new Rig();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            rig.Client.GetAsync(new uint[] { 1 }, "W", null, cts.Token));
        Assert.Empty(rig.Http.Urls);
    }

    [Fact]
    public async Task Cancelling_during_a_wait_between_chunks_throws()
    {
        using var cts = new CancellationTokenSource();
        var rig = new Rig(delay: (_, ct) =>
        {
            cts.Cancel();
            ct.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            rig.Client.GetAsync(Range(1, 150), "W", null, cts.Token));
        Assert.Single(rig.Http.Urls);
    }

    [Fact]
    public async Task Cancelling_during_a_retry_wait_throws_and_does_not_fail_the_chunk()
    {
        using var cts = new CancellationTokenSource();
        var rig = new Rig((_, _) => throw Status(HttpStatusCode.TooManyRequests), (_, ct) =>
        {
            cts.Cancel();
            ct.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            rig.Client.GetAsync(new uint[] { 1, 2 }, "W", null, cts.Token));
        Assert.Single(rig.Http.Urls);
    }

    [Fact]
    public async Task Progress_is_reported_after_every_chunk_failed_ones_included()
    {
        var rig = new Rig((url, _) => IdsOf(url).First() == 101 ? throw Status(HttpStatusCode.BadRequest) : EmptyBody(url));
        var progress = new SyncProgress();
        await rig.Client.GetAsync(Range(1, 250), "W", progress, CancellationToken.None);

        Assert.Equal(new[] { new FetchProgress(1, 3), new FetchProgress(2, 3), new FetchProgress(3, 3) }, progress.Reports.ToArray());
    }

    // ---- data centers ----

    private const string DcBody = """[{"name":"Alpha","region":"Europe","worlds":[1,2]}]""";

    [Fact]
    public async Task DataCenters_url_is_the_data_centers_endpoint_and_result_is_parsed()
    {
        var rig = new Rig((_, _) => DcBody);
        var dcs = await rig.Client.GetDataCentersAsync(CancellationToken.None);

        Assert.Equal(Base + "data-centers", rig.Http.Urls.Single());
        Assert.Equal(new UniversalisDataCenter("Alpha", "Europe", new uint[] { 1, 2 }).Name, dcs.Single().Name);
        Assert.Equal(new uint[] { 1, 2 }, dcs.Single().WorldIds);
    }

    [Fact]
    public async Task DataCenters_are_cached_for_under_six_hours_and_fetched_again_at_six()
    {
        var rig = new Rig((_, _) => DcBody);
        await rig.Client.GetDataCentersAsync(CancellationToken.None);

        rig.Now += TimeSpan.FromHours(5) + TimeSpan.FromMinutes(59);
        await rig.Client.GetDataCentersAsync(CancellationToken.None);
        Assert.Single(rig.Http.Urls);

        rig.Now += TimeSpan.FromMinutes(1);
        await rig.Client.GetDataCentersAsync(CancellationToken.None);
        Assert.Equal(2, rig.Http.Urls.Count);
    }

    [Fact]
    public async Task DataCenters_failure_throws_and_is_not_cached()
    {
        var rig = new Rig((_, attempt) => attempt == 0 ? throw Status(HttpStatusCode.BadRequest) : DcBody);

        await Assert.ThrowsAsync<HttpRequestException>(() => rig.Client.GetDataCentersAsync(CancellationToken.None));
        var dcs = await rig.Client.GetDataCentersAsync(CancellationToken.None);

        Assert.Equal(2, rig.Http.Urls.Count);
        Assert.Single(dcs);
    }

    [Fact]
    public async Task DataCenters_unparseable_body_throws_format_error_and_is_not_cached()
    {
        var rig = new Rig((_, attempt) => attempt == 0 ? "{}" : DcBody);

        await Assert.ThrowsAsync<FormatException>(() => rig.Client.GetDataCentersAsync(CancellationToken.None));
        await rig.Client.GetDataCentersAsync(CancellationToken.None);

        Assert.Equal(2, rig.Http.Urls.Count);
    }

    [Fact]
    public async Task DataCenters_empty_list_is_not_cached()
    {
        var rig = new Rig((_, attempt) => attempt == 0 ? "[]" : DcBody);

        var first = await rig.Client.GetDataCentersAsync(CancellationToken.None);
        var second = await rig.Client.GetDataCentersAsync(CancellationToken.None);

        Assert.Empty(first);
        Assert.Single(second);
        Assert.Equal(2, rig.Http.Urls.Count);
    }

    [Fact]
    public async Task DataCenters_retries_transient_status()
    {
        var rig = new Rig((_, attempt) => attempt == 0 ? throw Status(HttpStatusCode.ServiceUnavailable) : DcBody);
        var dcs = await rig.Client.GetDataCentersAsync(CancellationToken.None);

        Assert.Single(dcs);
        Assert.Equal(new[] { TimeSpan.FromSeconds(1) }, rig.Delays.ToArray());
    }

    [Fact]
    public async Task DataCenters_cancelled_token_throws()
    {
        var rig = new Rig((_, _) => DcBody);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => rig.Client.GetDataCentersAsync(cts.Token));
        Assert.Empty(rig.Http.Urls);
    }

    // ---- real Universalis bodies captured 2026-12-10, served through the client ----

    private static string LiveFixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Fact]
    public async Task Live_multi_chunk_builds_the_captured_url_and_parses_the_captured_body()
    {
        var body = LiveFixture("listings-aether-2-5057-live.json");
        var rig = new Rig((_, _) => body);

        var r = await rig.Client.GetAsync(new uint[] { 2, 5057 }, "Aether", null, CancellationToken.None);

        Assert.Equal(
            "https://universalis.app/api/v2/Aether/2,5057?entries=0&fields=items.listings.pricePerUnit,items.listings.quantity,unresolvedItems",
            rig.Http.Urls.Single());
        Assert.Empty(r.FailedItemIds);
        Assert.Equal(550, r.Items.Single(i => i.ItemId == 2).Listings.Count);
        Assert.Equal(138, r.Items.Single(i => i.ItemId == 5057).Listings.Count);
        Assert.Equal(new MaterialListing(60, 2000), r.Items.Single(i => i.ItemId == 2).Listings[0]);
    }

    [Fact]
    public async Task Live_single_chunk_builds_the_captured_url_and_parses_the_captured_body()
    {
        var body = LiveFixture("listings-aether-5057-single-live.json");
        var rig = new Rig((_, _) => body);

        var r = await rig.Client.GetAsync(new uint[] { 5057 }, "Aether", null, CancellationToken.None);

        Assert.Equal(
            "https://universalis.app/api/v2/Aether/5057?entries=0&fields=itemID,listings.pricePerUnit,listings.quantity",
            rig.Http.Urls.Single());
        Assert.Empty(r.FailedItemIds);
        var item = r.Items.Single();
        Assert.Equal(5057u, item.ItemId);
        Assert.Equal(138, item.Listings.Count);
        Assert.Equal(new MaterialListing(300000, 1), item.Listings[^1]);
    }

    [Fact]
    public async Task Live_data_centers_body_is_fetched_from_the_endpoint_and_parsed()
    {
        var body = LiveFixture("data-centers-live.json");
        var rig = new Rig((_, _) => body);

        var dcs = await rig.Client.GetDataCentersAsync(CancellationToken.None);

        Assert.Equal("https://universalis.app/api/v2/data-centers", rig.Http.Urls.Single());
        Assert.Equal(17, dcs.Count);
        Assert.Contains(63u, dcs.Single(d => d.Name == "Aether").WorldIds);
    }
}
