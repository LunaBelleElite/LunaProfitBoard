using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>The Luna Shopping List export's pure decisions: reading its two answers, the new list's name, the quantity, the wording.</summary>
public class LslBridgeTests
{
    // ---- GetCustomLists answer ----

    [Fact]
    public void Lists_are_read_in_order()
    {
        var lists = LslBridge.ParseLists("""[{"id":"g-1","name":"Alpha"},{"id":"g-2","name":"Beta"}]""");

        Assert.Equal([new LslList("g-1", "Alpha"), new LslList("g-2", "Beta")], lists);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[{\"id\":\"g-1\"")]
    [InlineData("{\"id\":\"g-1\",\"name\":\"Alpha\"}")]
    [InlineData("[]")]
    public void Bad_or_empty_list_answers_give_no_lists(string? json)
        => Assert.Empty(LslBridge.ParseLists(json));

    [Fact]
    public void List_entries_without_a_usable_id_are_skipped_and_a_missing_name_is_empty()
    {
        var lists = LslBridge.ParseLists("""[{"name":"No id"},{"id":"","name":"Blank"},{"id":7,"name":"Number"},"text",{"id":"g-3"},{"id":"g-4","name":"Ok"}]""");

        Assert.Equal([new LslList("g-3", ""), new LslList("g-4", "Ok")], lists);
    }

    // ---- add answer ----

    [Fact]
    public void Ok_add_answer_is_read()
        => Assert.Equal(new LslAddResult(true, "g-9", ""), LslBridge.ParseAddResult("""{"ok":true,"listId":"g-9","message":""}"""));

    [Fact]
    public void Failed_add_answer_keeps_the_message()
        => Assert.Equal(
            new LslAddResult(false, "", "That list no longer exists"),
            LslBridge.ParseAddResult("""{"ok":false,"listId":"","message":"That list no longer exists"}"""));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nope")]
    [InlineData("[]")]
    public void Unreadable_add_answer_is_a_failure_with_a_plain_message(string? json)
        => Assert.Equal(new LslAddResult(false, "", "Luna Shopping List sent an answer that could not be read."), LslBridge.ParseAddResult(json));

    [Theory]
    [InlineData("""{"listId":"g-9","message":""}""")]
    [InlineData("""{"ok":"true","listId":"g-9","message":""}""")]
    [InlineData("""{"ok":1,"listId":"g-9","message":""}""")]
    public void Ok_must_be_the_json_true(string json)
        => Assert.False(LslBridge.ParseAddResult(json).Ok);

    // ---- new list name ----

    [Fact]
    public void Name_is_the_plain_item_name_when_free()
        => Assert.Equal("Iron Ingot", LslBridge.UniqueListName("Iron Ingot", 5, ["Bronze Ingot"]));

    [Fact]
    public void Taken_name_gets_the_next_free_number_ignoring_case()
    {
        Assert.Equal("Iron Ingot (2)", LslBridge.UniqueListName("Iron Ingot", 5, ["iron ingot"]));
        Assert.Equal("Iron Ingot (3)", LslBridge.UniqueListName("Iron Ingot", 5, ["Iron Ingot", "IRON INGOT (2)"]));
        Assert.Equal("Iron Ingot (2)", LslBridge.UniqueListName("Iron Ingot", 5, ["Iron Ingot", "Iron Ingot (3)"]));
    }

    [Fact]
    public void Names_are_compared_trimmed()
    {
        Assert.Equal("Iron Ingot (2)", LslBridge.UniqueListName("  Iron Ingot  ", 5, [" Iron Ingot "]));
        Assert.Equal("Iron Ingot", LslBridge.UniqueListName("  Iron Ingot  ", 5, []));
    }

    [Fact]
    public void Long_name_is_cut_to_sixty_characters()
    {
        var name = new string('a', 70);

        Assert.Equal(new string('a', 60), LslBridge.UniqueListName(name, 5, []));
    }

    [Fact]
    public void Long_taken_name_shortens_the_item_part_never_the_suffix()
    {
        var name = new string('a', 70);

        Assert.Equal(new string('a', 56) + " (2)", LslBridge.UniqueListName(name, 5, [new string('a', 60)]));

        var taken = new List<string> { new string('a', 60) };
        for (var n = 2; n <= 9; n++)
            taken.Add(new string('a', 56) + $" ({n})");
        Assert.Equal(new string('a', 55) + " (10)", LslBridge.UniqueListName(name, 5, taken));
    }

    [Fact]
    public void A_cut_ending_in_a_space_is_trimmed()
    {
        var name = new string('a', 55) + " " + new string('b', 20);

        Assert.Equal(new string('a', 55) + " (2)", LslBridge.UniqueListName(name, 5, [name[..60]]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_name_uses_the_item_id(string? name)
        => Assert.Equal("Item 36118", LslBridge.UniqueListName(name, 36118, []));

    // ---- quantity ----

    [Theory]
    [InlineData(null, 1, 1)]
    [InlineData(3, 1, 3)]
    [InlineData(3, 3, 9)]
    [InlineData(null, 3, 3)]
    [InlineData(0, 3, 3)]
    [InlineData(-4, 3, 3)]
    [InlineData(2, 0, 2)]
    [InlineData(9_999_999, 3, 9_999_999)]
    [InlineData(int.MaxValue, int.MaxValue, 9_999_999)]
    public void Goal_is_crafts_times_yield(int? crafts, int recipeYield, int expected)
        => Assert.Equal(expected, LslBridge.GoalQuantity(crafts, recipeYield));

    // ---- wording ----

    [Fact]
    public void Ok_outcome_says_what_was_added_where()
        => Assert.Equal(
            new LslOutcome(true, "Added Iron Ingot to Iron Ingot (2) in Luna Shopping List."),
            LslBridge.Outcome(new LslAddResult(true, "g-1", ""), "Iron Ingot", "Iron Ingot (2)"));

    [Fact]
    public void Failed_outcome_shows_the_message_or_a_plain_failure()
    {
        Assert.Equal(new LslOutcome(false, "This item cannot be crafted"),
            LslBridge.Outcome(new LslAddResult(false, "", "This item cannot be crafted"), "Iron Ingot", "Mine"));
        Assert.Equal(new LslOutcome(false, "Luna Shopping List could not add the item."),
            LslBridge.Outcome(new LslAddResult(false, "", ""), "Iron Ingot", "Mine"));
    }

    [Fact]
    public void Tooltips_follow_the_state()
    {
        Assert.Equal("Install and enable Luna Shopping List", LslBridge.Tooltip(LslAvailability.NotLoaded));
        Assert.Equal("Update Luna Shopping List", LslBridge.Tooltip(LslAvailability.WrongVersion));
        Assert.Null(LslBridge.Tooltip(LslAvailability.Ready));
    }

    [Fact]
    public void Names_and_labels_are_the_agreed_ones()
    {
        Assert.Equal(1, LslBridge.ExpectedApiVersion);
        Assert.Equal("LunaShoppingList.ApiVersion", LslBridge.ApiVersionName);
        Assert.Equal("LunaShoppingList.GetCustomLists", LslBridge.GetCustomListsName);
        Assert.Equal("LunaShoppingList.AddGoalToNewList", LslBridge.AddGoalToNewListName);
        Assert.Equal("LunaShoppingList.AddGoalToList", LslBridge.AddGoalToListName);
        Assert.Equal("Export to Luna Shopping List", LslBridge.ExportLabel);
        Assert.Equal("Add to existing LSL list", LslBridge.AddLabel);
        Assert.Equal("(no lists yet)", LslBridge.NoListsLabel);
    }
}

/// <summary>The session around the calls: the throttled check, the states, the adds, and that nothing throws.</summary>
public class LslSessionTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private sealed class FakeLsl : ILunaShoppingList
    {
        public Func<int> Version = () => 1;
        public Func<string> ListsJson = () => "[]";
        public Func<string> Answer = () => """{"ok":true,"listId":"new","message":""}""";
        public int VersionCalls;
        public int ListCalls;
        public List<(string Target, uint Item, int Quantity)> NewCalls = [];
        public List<(string Target, uint Item, int Quantity)> ListAddCalls = [];

        public int ApiVersion() { VersionCalls++; return Version(); }
        public string GetCustomLists() { ListCalls++; return ListsJson(); }
        public string AddGoalToNewList(string listName, uint itemId, int quantity) { NewCalls.Add((listName, itemId, quantity)); return Answer(); }
        public string AddGoalToList(string listId, uint itemId, int quantity) { ListAddCalls.Add((listId, itemId, quantity)); return Answer(); }
    }

    private readonly List<string> logged = [];

    private LslSession Session(FakeLsl fake) => new(fake, TimeSpan.FromSeconds(5), (text, _) => logged.Add(text));

    [Fact]
    public void Not_loaded_until_checked()
    {
        var session = Session(new FakeLsl());

        Assert.Equal(LslAvailability.NotLoaded, session.Availability);
        Assert.Empty(session.Lists);
    }

    [Fact]
    public void Ready_with_the_right_version_and_lists_are_kept()
    {
        var fake = new FakeLsl { ListsJson = () => """[{"id":"g-1","name":"Alpha"}]""" };
        var session = Session(fake);

        session.Poll(T0);

        Assert.Equal(LslAvailability.Ready, session.Availability);
        Assert.Equal([new LslList("g-1", "Alpha")], session.Lists);
    }

    [Fact]
    public void Not_ready_error_means_not_loaded_and_is_not_logged()
    {
        var fake = new FakeLsl { Version = () => throw new LslUnavailableException("no provider") };
        var session = Session(fake);

        session.Poll(T0);

        Assert.Equal(LslAvailability.NotLoaded, session.Availability);
        Assert.Empty(session.Lists);
        Assert.Equal(0, fake.ListCalls);
        Assert.Empty(logged);
    }

    [Fact]
    public void Other_version_means_wrong_version_and_lists_are_not_asked()
    {
        var fake = new FakeLsl { Version = () => 2, ListsJson = () => """[{"id":"g-1","name":"Alpha"}]""" };
        var session = Session(fake);

        session.Poll(T0);

        Assert.Equal(LslAvailability.WrongVersion, session.Availability);
        Assert.Empty(session.Lists);
        Assert.Equal(0, fake.ListCalls);
    }

    [Fact]
    public void Any_other_error_in_the_check_is_logged_and_means_wrong_version()
    {
        var fake = new FakeLsl { ListsJson = () => throw new InvalidOperationException("type mismatch") };
        var session = Session(fake);

        session.Poll(T0);

        Assert.Equal(LslAvailability.WrongVersion, session.Availability);
        Assert.Single(logged);
    }

    [Fact]
    public void Lists_going_away_clears_the_kept_lists()
    {
        var fake = new FakeLsl { ListsJson = () => """[{"id":"g-1","name":"Alpha"}]""" };
        var session = Session(fake);
        session.Poll(T0);

        fake.Version = () => throw new LslUnavailableException("unloaded");
        session.Poll(T0.AddSeconds(5));

        Assert.Equal(LslAvailability.NotLoaded, session.Availability);
        Assert.Empty(session.Lists);
    }

    [Fact]
    public void Check_runs_at_most_once_per_interval()
    {
        var fake = new FakeLsl();
        var session = Session(fake);

        session.Poll(T0);
        session.Poll(T0.AddSeconds(1));
        session.Poll(T0.AddSeconds(4.9));
        Assert.Equal(1, fake.VersionCalls);
        Assert.Equal(1, fake.ListCalls);

        session.Poll(T0.AddSeconds(5));
        Assert.Equal(2, fake.VersionCalls);
        Assert.Equal(2, fake.ListCalls);
    }

    [Fact]
    public void Export_new_asks_for_the_lists_again_and_picks_a_free_name()
    {
        var fake = new FakeLsl();
        var session = Session(fake);
        session.Poll(T0);
        fake.ListsJson = () => """[{"id":"g-1","name":"Iron Ingot"}]""";

        var outcome = session.ExportNew("Iron Ingot", 5, 12);

        Assert.Equal([("Iron Ingot (2)", 5u, 12)], fake.NewCalls);
        Assert.Equal(new LslOutcome(true, "Added Iron Ingot to Iron Ingot (2) in Luna Shopping List."), outcome);
        Assert.Empty(logged);
    }

    [Fact]
    public void Add_to_list_goes_by_id_and_names_the_list()
    {
        var fake = new FakeLsl();
        var session = Session(fake);
        session.Poll(T0);

        var outcome = session.AddToList(new LslList("g-7", "Weekly"), "Iron Ingot", 5, 3);

        Assert.Equal([("g-7", 5u, 3)], fake.ListAddCalls);
        Assert.Equal(new LslOutcome(true, "Added Iron Ingot to Weekly in Luna Shopping List."), outcome);
    }

    [Fact]
    public void Failed_add_shows_the_message_and_logs_it()
    {
        var fake = new FakeLsl { Answer = () => """{"ok":false,"listId":"","message":"This item cannot be crafted"}""" };
        var session = Session(fake);
        session.Poll(T0);

        var outcome = session.AddToList(new LslList("g-7", "Weekly"), "Iron Ingot", 5, 3);

        Assert.Equal(new LslOutcome(false, "This item cannot be crafted"), outcome);
        Assert.Single(logged);
        Assert.Contains("This item cannot be crafted", logged[0]);
    }

    [Fact]
    public void Adds_never_throw()
    {
        var fake = new FakeLsl();
        var session = Session(fake);
        session.Poll(T0);

        fake.Answer = () => throw new InvalidOperationException("boom");
        var failed = session.AddToList(new LslList("g-7", "Weekly"), "Iron Ingot", 5, 3);
        Assert.False(failed.Ok);
        Assert.Contains("boom", failed.Text);

        fake.Answer = () => throw new LslUnavailableException("gone");
        var gone = session.ExportNew("Iron Ingot", 5, 3);
        Assert.Equal(new LslOutcome(false, "Install and enable Luna Shopping List"), gone);
        Assert.Equal(LslAvailability.NotLoaded, session.Availability);
    }

    [Fact]
    public void Export_new_when_the_list_call_throws_does_not_add()
    {
        var fake = new FakeLsl();
        var session = Session(fake);
        session.Poll(T0);
        fake.ListsJson = () => throw new LslUnavailableException("gone");

        var outcome = session.ExportNew("Iron Ingot", 5, 3);

        Assert.False(outcome.Ok);
        Assert.Empty(fake.NewCalls);
    }

    [Fact]
    public void Adds_are_refused_unless_ready_without_calling()
    {
        var fake = new FakeLsl { Version = () => 2 };
        var session = Session(fake);
        session.Poll(T0);

        var outcome = session.ExportNew("Iron Ingot", 5, 3);
        var added = session.AddToList(new LslList("g-7", "Weekly"), "Iron Ingot", 5, 3);

        Assert.Equal(new LslOutcome(false, "Update Luna Shopping List"), outcome);
        Assert.Equal(new LslOutcome(false, "Update Luna Shopping List"), added);
        Assert.Empty(fake.NewCalls);
        Assert.Empty(fake.ListAddCalls);
    }

    [Fact]
    public void A_successful_add_makes_the_next_check_due_at_once()
    {
        var fake = new FakeLsl();
        var session = Session(fake);
        session.Poll(T0);

        session.AddToList(new LslList("g-7", "Weekly"), "Iron Ingot", 5, 3);
        session.Poll(T0.AddSeconds(1));

        Assert.Equal(2, fake.VersionCalls);
    }
}
