using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>The Gil Tracker watch-list add's pure decisions: reading the answer, the ticked rows, the greyed states, the wording.</summary>
public class GilBridgeTests
{
    [Fact]
    public void Names_and_labels_of_Gil_Tracker_are_the_agreed_ones()
    {
        Assert.Equal(1, GilBridge.ExpectedApiVersion);
        Assert.Equal("LunaGilTracker.ApiVersion", GilBridge.ApiVersionName);
        Assert.Equal("LunaGilTracker.AddToWatchList", GilBridge.AddToWatchListName);
        Assert.Equal("Either", GilBridge.Quality);
        Assert.Equal("Add to Gil Tracker watch list", GilBridge.AddRowLabel);
        Assert.Equal("Add ticked items to Gil Tracker watch list", GilBridge.AddTickedLabel);
    }

    [Fact]
    public void Added_answer_is_read()
        => Assert.Equal(new GilAddResult(GilAddStatus.Added, ""),
            GilBridge.ParseAddResult("""{"ok":true,"message":"","itemId":5,"result":"Added"}"""));

    [Fact]
    public void Already_watched_answer_is_read()
        => Assert.Equal(new GilAddResult(GilAddStatus.AlreadyWatched, ""),
            GilBridge.ParseAddResult("""{"ok":true,"message":"","itemId":5,"result":"AlreadyWatched"}"""));

    [Theory]
    [InlineData("""{"ok":false,"message":"The watch list is full"}""", "The watch list is full")]
    [InlineData("""{"ok":false}""", "")]
    [InlineData("""{"ok":false,"message":7}""", "")]
    [InlineData("""{"message":"no ok","result":"Added"}""", "no ok")]
    [InlineData("""{"ok":"true","result":"Added"}""", "")]
    public void An_answer_without_a_true_ok_is_a_failure_with_its_message(string json, string message)
        => Assert.Equal(new GilAddResult(GilAddStatus.Failed, message), GilBridge.ParseAddResult(json));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nope")]
    [InlineData("[]")]
    [InlineData("""{"ok":true}""")]
    [InlineData("""{"ok":true,"result":"Removed"}""")]
    [InlineData("""{"ok":true,"result":1}""")]
    public void Unreadable_Gil_Tracker_answer_is_a_failure_with_a_plain_message(string? json)
        => Assert.Equal(new GilAddResult(GilAddStatus.Failed, "Gil Tracker sent an answer that could not be read."),
            GilBridge.ParseAddResult(json));

    [Fact]
    public void Ticked_items_are_the_ticked_rows_of_the_rows_given_in_order()
    {
        var rows = new[]
        {
            TestRows.Full(3, "Maple Lumber"),
            TestRows.Full(4, "Bronze Ingot"),
            TestRows.Full(5, "Iron Ingot"),
        };

        var items = GilBridge.TickedItems(rows, r => r.ItemId != 4);

        Assert.Equal([new GilItem(3, "Maple Lumber"), new GilItem(5, "Iron Ingot")], items);
    }

    [Theory]
    [InlineData(GilAvailability.NotLoaded, "Install and enable Luna Gil Tracker")]
    [InlineData(GilAvailability.WrongVersion, "Update Luna Gil Tracker")]
    [InlineData(GilAvailability.Ready, null)]
    public void Gil_Tracker_tooltips_follow_the_state(GilAvailability availability, string? expected)
        => Assert.Equal(expected, GilBridge.Tooltip(availability));

    [Theory]
    [InlineData(GilAvailability.NotLoaded, 0, "Install and enable Luna Gil Tracker")]
    [InlineData(GilAvailability.NotLoaded, 2, "Install and enable Luna Gil Tracker")]
    [InlineData(GilAvailability.WrongVersion, 0, "Update Luna Gil Tracker")]
    [InlineData(GilAvailability.WrongVersion, 2, "Update Luna Gil Tracker")]
    [InlineData(GilAvailability.Ready, 0, "Tick rows in the Export column first")]
    [InlineData(GilAvailability.Ready, 1, null)]
    public void The_ticked_entry_is_greyed_for_the_state_first_then_for_nothing_ticked(GilAvailability availability, int ticked, string? expected)
        => Assert.Equal(expected, GilBridge.TickedTooltip(availability, ticked));
}

/// <summary>The session around the calls: the throttled check, the states, one add and many, and that nothing throws.</summary>
public class GilSessionTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private const string Added = """{"ok":true,"message":"","itemId":1,"result":"Added"}""";
    private const string Already = """{"ok":true,"message":"","itemId":1,"result":"AlreadyWatched"}""";

    private static readonly GilItem Iron = new(5, "Iron Ingot");

    private sealed class FakeGil : IGilTracker
    {
        public Func<int> Version = () => 1;
        public Func<bool> Has = () => true;
        public Func<uint, string> Answer = _ => Added;
        public int VersionCalls;
        public List<(uint Item, string Quality)> Calls = [];

        public int ApiVersion() { VersionCalls++; return Version(); }
        public bool HasAddToWatchList() => Has();
        public string AddToWatchList(uint itemId, string quality) { Calls.Add((itemId, quality)); return Answer(itemId); }
    }

    private readonly List<string> logged = [];

    private GilSession Ready(FakeGil fake)
    {
        var session = New(fake);
        session.Poll(T0);
        return session;
    }

    private GilSession New(FakeGil fake) => new(fake, TimeSpan.FromSeconds(5), (text, _) => logged.Add(text));

    private static List<GilItem> Items(params uint[] ids) => ids.Select(i => new GilItem(i, "Item " + i)).ToList();

    [Fact]
    public void Gil_Tracker_is_not_loaded_until_checked()
        => Assert.Equal(GilAvailability.NotLoaded, New(new FakeGil()).Availability);

    [Fact]
    public void Version_one_with_the_add_call_is_ready()
        => Assert.Equal(GilAvailability.Ready, Ready(new FakeGil()).Availability);

    [Fact]
    public void Version_one_without_the_add_call_is_an_old_Gil_Tracker()
        => Assert.Equal(GilAvailability.WrongVersion, Ready(new FakeGil { Has = () => false }).Availability);

    [Fact]
    public void Another_Gil_Tracker_version_is_wrong_version()
        => Assert.Equal(GilAvailability.WrongVersion, Ready(new FakeGil { Version = () => 2 }).Availability);

    [Fact]
    public void A_missing_Gil_Tracker_is_not_loaded_and_is_not_logged()
    {
        var session = Ready(new FakeGil { Version = () => throw new GilUnavailableException("no provider") });

        Assert.Equal(GilAvailability.NotLoaded, session.Availability);
        Assert.Empty(logged);
    }

    [Fact]
    public void Any_other_error_in_the_Gil_Tracker_check_is_logged_and_means_wrong_version()
    {
        var session = Ready(new FakeGil { Has = () => throw new InvalidOperationException("type mismatch") });

        Assert.Equal(GilAvailability.WrongVersion, session.Availability);
        Assert.Single(logged);
    }

    [Fact]
    public void The_Gil_Tracker_check_runs_at_most_once_per_interval()
    {
        var fake = new FakeGil();
        var session = Ready(fake);

        session.Poll(T0.AddSeconds(4.9));
        Assert.Equal(1, fake.VersionCalls);

        session.Poll(T0.AddSeconds(5));
        Assert.Equal(2, fake.VersionCalls);
    }

    [Fact]
    public void One_added_item_is_sent_as_Either_and_named()
    {
        var fake = new FakeGil();

        var outcome = Ready(fake).Add([Iron]);

        Assert.Equal([(5u, "Either")], fake.Calls);
        Assert.Equal(new GilOutcome(true, "Added Iron Ingot to Gil Tracker's watch list."), outcome);
        Assert.Empty(logged);
    }

    [Fact]
    public void One_item_already_there_says_so()
    {
        var fake = new FakeGil { Answer = _ => Already };

        Assert.Equal(new GilOutcome(true, "Iron Ingot is already on Gil Tracker's watch list."), Ready(fake).Add([Iron]));
    }

    [Theory]
    [InlineData("""{"ok":false,"message":"The watch list is full"}""", "The watch list is full")]
    [InlineData("""{"ok":false,"message":""}""", "Gil Tracker could not add the item.")]
    [InlineData("nope", "Gil Tracker sent an answer that could not be read.")]
    public void One_failed_item_shows_the_message_and_is_logged(string answer, string text)
    {
        var fake = new FakeGil { Answer = _ => answer };

        var outcome = Ready(fake).Add([Iron]);

        Assert.Equal(new GilOutcome(false, text), outcome);
        Assert.Single(logged);
    }

    [Fact]
    public void Each_item_id_is_added_once_and_one_distinct_item_reads_as_one()
    {
        var fake = new FakeGil();

        // The NQ and the HQ row of one item.
        var outcome = Ready(fake).Add([Iron, Iron]);

        Assert.Equal([(5u, "Either")], fake.Calls);
        Assert.Equal("Added Iron Ingot to Gil Tracker's watch list.", outcome.Text);
    }

    [Fact]
    public void Several_items_are_counted_and_no_failed_part_when_none_failed()
    {
        var fake = new FakeGil { Answer = id => id == 2 ? Already : Added };

        var outcome = Ready(fake).Add(Items(1, 2, 3, 2, 1));

        Assert.Equal([1u, 2u, 3u], fake.Calls.Select(c => c.Item));
        Assert.Equal(new GilOutcome(true, "Gil Tracker watch list: added 2, already there 1."), outcome);
    }

    [Fact]
    public void Several_items_with_failures_give_the_first_message()
    {
        var fake = new FakeGil
        {
            Answer = id => id switch
            {
                1 => """{"ok":false,"message":""}""",
                2 => """{"ok":false,"message":"First reason"}""",
                3 => """{"ok":false,"message":"Second reason"}""",
                _ => Added,
            },
        };

        var outcome = Ready(fake).Add(Items(1, 2, 3, 4));

        Assert.Equal(new GilOutcome(false, "Gil Tracker watch list: added 1, already there 0, failed 3. First reason"), outcome);
        Assert.Equal(3, logged.Count);
    }

    [Fact]
    public void Several_items_failing_without_any_message_end_at_the_counts()
    {
        var fake = new FakeGil { Answer = _ => """{"ok":false}""" };

        Assert.Equal("Gil Tracker watch list: added 0, already there 0, failed 2.", Ready(fake).Add(Items(1, 2)).Text);
    }

    [Fact]
    public void An_ordinary_error_does_not_stop_the_batch_or_escape()
    {
        var fake = new FakeGil { Answer = id => id == 1 ? throw new InvalidOperationException("boom") : Added };

        var outcome = Ready(fake).Add(Items(1, 2));

        Assert.Equal(2, fake.Calls.Count);
        Assert.Equal(new GilOutcome(false, "Gil Tracker watch list: added 1, already there 0, failed 1. Luna Gil Tracker failed: boom"), outcome);
        Assert.Single(logged);
    }

    [Fact]
    public void A_not_ready_error_stops_the_batch_and_counts_the_rest_as_failed()
    {
        var fake = new FakeGil();
        var session = Ready(fake);
        fake.Answer = id =>
        {
            if (id == 1) return Added;
            fake.Version = () => throw new GilUnavailableException("unloaded");
            throw new GilUnavailableException("unloaded");
        };

        var outcome = session.Add(Items(1, 2, 3, 4));

        Assert.Equal([1u, 2u], fake.Calls.Select(c => c.Item));
        Assert.Equal(new GilOutcome(false, "Gil Tracker watch list: added 1, already there 0, failed 3. Install and enable Luna Gil Tracker"), outcome);
        Assert.Equal(GilAvailability.NotLoaded, session.Availability);
    }

    [Fact]
    public void A_gate_gone_from_a_loaded_Gil_Tracker_asks_for_an_update()
    {
        var fake = new FakeGil();
        var session = Ready(fake);
        fake.Answer = _ =>
        {
            fake.Has = () => false;
            throw new GilUnavailableException("no add gate");
        };

        var outcome = session.Add([Iron]);

        Assert.Equal(new GilOutcome(false, "Update Luna Gil Tracker"), outcome);
        Assert.Equal(GilAvailability.WrongVersion, session.Availability);
    }

    [Fact]
    public void A_not_ready_error_with_a_check_that_still_passes_reads_as_not_loaded()
    {
        var fake = new FakeGil { Answer = _ => throw new GilUnavailableException("gone") };

        Assert.Equal(new GilOutcome(false, "Install and enable Luna Gil Tracker"), Ready(fake).Add([Iron]));
    }

    [Fact]
    public void Nothing_is_sent_to_Gil_Tracker_unless_ready()
    {
        var fake = new FakeGil { Has = () => false };

        var outcome = Ready(fake).Add(Items(1, 2));

        Assert.Equal(new GilOutcome(false, "Update Luna Gil Tracker"), outcome);
        Assert.Empty(fake.Calls);
    }
}
