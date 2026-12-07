using System.Globalization;
using System.Text.Json;
using LunaProfitBoard.Core.Contracts;

namespace LunaProfitBoard.Core.Services;

/// <summary>One of the owner's Luna Shopping List lists.</summary>
/// <param name="Id">The list's stable id.</param>
/// <param name="Name">The list's name.</param>
public sealed record LslList(string Id, string Name);

/// <summary>Luna Shopping List's answer to an add.</summary>
/// <param name="Ok">Whether the goal was added.</param>
/// <param name="ListId">The list it went to; empty on failure.</param>
/// <param name="Message">Luna Shopping List's message; empty when it worked.</param>
public sealed record LslAddResult(bool Ok, string ListId, string Message);

/// <summary>What the window shows after an export or add.</summary>
/// <param name="Ok">Whether it worked.</param>
/// <param name="Text">The line to show.</param>
public sealed record LslOutcome(bool Ok, string Text);

/// <summary>Whether the row menu can talk to Luna Shopping List.</summary>
public enum LslAvailability
{
    /// <summary>Not loaded (or not checked yet).</summary>
    NotLoaded,

    /// <summary>Loaded, but its interface version is not the one this plugin knows.</summary>
    WrongVersion,

    /// <summary>Loaded and the right version.</summary>
    Ready,
}

/// <summary>The pure decisions of the Luna Shopping List export: reading its answers, the new list's name, the quantity, the wording.</summary>
public static class LslBridge
{
    /// <summary>The interface version this plugin was written against.</summary>
    public const int ExpectedApiVersion = 1;

    /// <summary>IPC name of the version call.</summary>
    public const string ApiVersionName = "LunaShoppingList.ApiVersion";

    /// <summary>IPC name of the list call.</summary>
    public const string GetCustomListsName = "LunaShoppingList.GetCustomLists";

    /// <summary>IPC name of the new-list add.</summary>
    public const string AddGoalToNewListName = "LunaShoppingList.AddGoalToNewList";

    /// <summary>IPC name of the existing-list add.</summary>
    public const string AddGoalToListName = "LunaShoppingList.AddGoalToList";

    /// <summary>The longest list name Luna Shopping List keeps.</summary>
    public const int MaxListNameLength = 60;

    /// <summary>The most of one goal Luna Shopping List keeps.</summary>
    public const int MaxQuantity = 9_999_999;

    /// <summary>Menu entry that makes a new list.</summary>
    public const string ExportLabel = "Export to Luna Shopping List";

    /// <summary>Submenu that adds to an existing list.</summary>
    public const string AddLabel = "Add to existing LSL list";

    /// <summary>Greyed entry inside the submenu when there are no lists.</summary>
    public const string NoListsLabel = "(no lists yet)";

    /// <summary>Tooltip when Luna Shopping List is not loaded.</summary>
    public const string NotLoadedTooltip = "Install and enable Luna Shopping List";

    /// <summary>Tooltip when its interface version is not the expected one.</summary>
    public const string WrongVersionTooltip = "Update Luna Shopping List";

    /// <summary>Shown when an answer is not the JSON expected.</summary>
    public const string UnreadableAnswer = "Luna Shopping List sent an answer that could not be read.";

    /// <summary>Shown when an add failed without a message.</summary>
    public const string AddFailed = "Luna Shopping List could not add the item.";

    /// <summary>The lists in a <c>GetCustomLists</c> answer, in order. Bad JSON gives none; an entry without an id is skipped.</summary>
    /// <param name="json">The answer.</param>
    public static IReadOnlyList<LslList> ParseLists(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return [];
            var lists = new List<LslList>();
            foreach (var entry in doc.RootElement.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object)
                    continue;
                var id = Text(entry, "id");
                if (string.IsNullOrWhiteSpace(id))
                    continue;
                lists.Add(new LslList(id, Text(entry, "name") ?? ""));
            }
            return lists;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>An add answer. Bad JSON, or an <c>ok</c> that is not true, is a failure.</summary>
    /// <param name="json">The answer.</param>
    public static LslAddResult ParseAddResult(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new LslAddResult(false, "", UnreadableAnswer);
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new LslAddResult(false, "", UnreadableAnswer);
            var ok = root.TryGetProperty("ok", out var okValue) && okValue.ValueKind == JsonValueKind.True;
            return new LslAddResult(ok, Text(root, "listId") ?? "", Text(root, "message") ?? "");
        }
        catch (JsonException)
        {
            return new LslAddResult(false, "", UnreadableAnswer);
        }
    }

    private static string? Text(JsonElement obj, string name)
        => obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>The new list's name: the item name, or "name (2)", "name (3)" ... when taken (ignoring case), trimmed, at most 60 characters.</summary>
    /// <param name="itemName">The item name.</param>
    /// <param name="itemId">The item id, used only when the name is blank.</param>
    /// <param name="existing">The names already taken.</param>
    public static string UniqueListName(string? itemName, uint itemId, IEnumerable<string> existing)
    {
        var name = string.IsNullOrWhiteSpace(itemName) ? "Item " + itemId.ToString(CultureInfo.InvariantCulture) : itemName.Trim();
        var taken = new HashSet<string>(existing.Select(e => (e ?? "").Trim()), StringComparer.OrdinalIgnoreCase);

        var plain = Fit(name, "");
        if (!taken.Contains(plain))
            return plain;
        for (var n = 2; ; n++)
        {
            var candidate = Fit(name, " (" + n.ToString(CultureInfo.InvariantCulture) + ")");
            if (!taken.Contains(candidate))
                return candidate;
        }
    }

    /// <summary>The name with the suffix, the name cut so the whole fits in 60 characters.</summary>
    private static string Fit(string name, string suffix)
    {
        var room = MaxListNameLength - suffix.Length;
        var part = name.Length > room ? name[..room].TrimEnd() : name;
        return part + suffix;
    }

    /// <summary>The number of finished items: crafts (1 when none) times the recipe yield (1 when unknown), within 1 and 9,999,999.</summary>
    /// <param name="crafts">The row's crafts quantity, or null.</param>
    /// <param name="recipeYield">Items one craft makes.</param>
    public static int GoalQuantity(int? crafts, int recipeYield)
    {
        long count = crafts is > 0 ? crafts.Value : 1;
        long each = recipeYield > 0 ? recipeYield : 1;
        return (int)Math.Min(count * each, MaxQuantity);
    }

    /// <summary>The success line.</summary>
    /// <param name="itemName">The item.</param>
    /// <param name="listName">The list.</param>
    public static string AddedText(string itemName, string listName) => $"Added {itemName} to {listName} in Luna Shopping List.";

    /// <summary>The line for an add answer: the success line, else Luna Shopping List's message, else a plain failure.</summary>
    /// <param name="result">The answer.</param>
    /// <param name="itemName">The item.</param>
    /// <param name="listName">The list.</param>
    public static LslOutcome Outcome(LslAddResult result, string itemName, string listName)
        => result.Ok ? new LslOutcome(true, AddedText(itemName, listName))
            : new LslOutcome(false, result.Message.Length > 0 ? result.Message : AddFailed);

    /// <summary>The tooltip on the greyed entries, or null when they are enabled.</summary>
    /// <param name="availability">The current state.</param>
    public static string? Tooltip(LslAvailability availability) => availability switch
    {
        LslAvailability.NotLoaded => NotLoadedTooltip,
        LslAvailability.WrongVersion => WrongVersionTooltip,
        _ => null,
    };
}

/// <summary>
/// The row menu's link to Luna Shopping List: checks it at most once per interval while the menu is open, keeps the lists between
/// checks, and makes the two adds. Never throws: every failure becomes an <see cref="LslOutcome"/> and a log line. Draw thread only.
/// </summary>
public sealed class LslSession
{
    /// <summary>Creates the session.</summary>
    /// <param name="lsl">The calls.</param>
    /// <param name="checkEvery">Least time between two checks.</param>
    /// <param name="log">Logs a failure, with the exception when there is one.</param>
    public LslSession(ILunaShoppingList lsl, TimeSpan checkEvery, Action<string, Exception?> log)
    {
        this.lsl = lsl;
        this.log = log;
        gate = new IntervalGate(checkEvery);
    }

    private readonly ILunaShoppingList lsl;
    private readonly Action<string, Exception?> log;
    private readonly IntervalGate gate;
    private bool recheck;

    /// <summary>The state found by the last check.</summary>
    public LslAvailability Availability { get; private set; }

    /// <summary>The lists found by the last check.</summary>
    public IReadOnlyList<LslList> Lists { get; private set; } = [];

    /// <summary>Checks the version and the lists when a check is due. Call only while the menu is open.</summary>
    /// <param name="now">The current time.</param>
    public void Poll(DateTimeOffset now)
    {
        var due = gate.Due(now);
        if (!due && !recheck)
            return;
        recheck = false;
        try
        {
            if (lsl.ApiVersion() != LslBridge.ExpectedApiVersion)
                Set(LslAvailability.WrongVersion, []);
            else
                Set(LslAvailability.Ready, LslBridge.ParseLists(lsl.GetCustomLists()));
        }
        catch (LslUnavailableException)
        {
            Set(LslAvailability.NotLoaded, []);
        }
        catch (Exception ex)
        {
            // Not a missing plugin, so most likely a changed interface: the user's fix is the same as for a wrong version.
            log("Checking Luna Shopping List failed", ex);
            Set(LslAvailability.WrongVersion, []);
        }
    }

    private void Set(LslAvailability availability, IReadOnlyList<LslList> lists)
    {
        Availability = availability;
        Lists = lists;
    }

    /// <summary>Makes a new list, named after the item, holding the item as a goal.</summary>
    /// <param name="itemName">The item name.</param>
    /// <param name="itemId">The item id.</param>
    /// <param name="quantity">How many.</param>
    public LslOutcome ExportNew(string itemName, uint itemId, int quantity)
    {
        string listName = "";
        return Call(() =>
        {
            // Asked again on the click, not taken from the last check, so a list made since then is not named twice.
            var names = LslBridge.ParseLists(lsl.GetCustomLists()).Select(l => l.Name);
            listName = LslBridge.UniqueListName(itemName, itemId, names);
            return lsl.AddGoalToNewList(listName, itemId, quantity);
        }, itemName, () => listName);
    }

    /// <summary>Adds the item as a goal to an existing list, by its id.</summary>
    /// <param name="list">The list.</param>
    /// <param name="itemName">The item name.</param>
    /// <param name="itemId">The item id.</param>
    /// <param name="quantity">How many.</param>
    public LslOutcome AddToList(LslList list, string itemName, uint itemId, int quantity)
        => Call(() => lsl.AddGoalToList(list.Id, itemId, quantity), itemName, () => list.Name);

    private LslOutcome Call(Func<string> add, string itemName, Func<string> listName)
    {
        if (LslBridge.Tooltip(Availability) is { } refused)
            return new LslOutcome(false, refused);
        try
        {
            var outcome = LslBridge.Outcome(LslBridge.ParseAddResult(add()), itemName, listName());
            if (outcome.Ok)
                recheck = true;
            else
                log("Luna Shopping List did not add " + itemName + ": " + outcome.Text, null);
            return outcome;
        }
        catch (LslUnavailableException)
        {
            Set(LslAvailability.NotLoaded, []);
            return new LslOutcome(false, LslBridge.NotLoadedTooltip);
        }
        catch (Exception ex)
        {
            log("Calling Luna Shopping List failed", ex);
            return new LslOutcome(false, "Luna Shopping List failed: " + ex.Message);
        }
    }
}
