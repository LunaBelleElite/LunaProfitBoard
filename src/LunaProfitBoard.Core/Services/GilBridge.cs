using System.Text.Json;
using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>One item to put on Gil Tracker's watch list.</summary>
/// <param name="ItemId">The item id.</param>
/// <param name="Name">The item name, for the result line.</param>
public sealed record GilItem(uint ItemId, string Name);

/// <summary>What happened to one add.</summary>
public enum GilAddStatus
{
    /// <summary>The item was added.</summary>
    Added,

    /// <summary>The item was already on the list.</summary>
    AlreadyWatched,

    /// <summary>The item was not added, or the answer could not be read.</summary>
    Failed,
}

/// <summary>Gil Tracker's answer to one add.</summary>
/// <param name="Status">What happened.</param>
/// <param name="Message">Why it failed; may be empty, and is empty when it worked.</param>
public sealed record GilAddResult(GilAddStatus Status, string Message);

/// <summary>What the window shows after adding to the watch list.</summary>
/// <param name="Ok">Whether nothing failed.</param>
/// <param name="Text">The line to show.</param>
public sealed record GilOutcome(bool Ok, string Text);

/// <summary>Whether the row menu can talk to Luna Gil Tracker.</summary>
public enum GilAvailability
{
    /// <summary>Not loaded (or not checked yet).</summary>
    NotLoaded,

    /// <summary>Loaded, but another interface version, or too old to offer the add.</summary>
    WrongVersion,

    /// <summary>Loaded, the right version and offering the add.</summary>
    Ready,
}

/// <summary>The pure decisions of the Gil Tracker watch-list add: reading the answer, the ticked rows, the wording.</summary>
public static class GilBridge
{
    /// <summary>The interface version this plugin was written against.</summary>
    public const int ExpectedApiVersion = 1;

    /// <summary>IPC name of the version call.</summary>
    public const string ApiVersionName = "LunaGilTracker.ApiVersion";

    /// <summary>IPC name of the add call.</summary>
    public const string AddToWatchListName = "LunaGilTracker.AddToWatchList";

    /// <summary>The quality every add asks to watch.</summary>
    public const string Quality = "Either";

    /// <summary>Menu entry for the clicked row's item.</summary>
    public const string AddRowLabel = "Add to Gil Tracker watch list";

    /// <summary>Menu entry for every ticked row.</summary>
    public const string AddTickedLabel = "Add ticked items to Gil Tracker watch list";

    /// <summary>Tooltip on the ticked entry when no row is ticked.</summary>
    public const string NothingTickedTooltip = "Tick rows in the Export column first";

    /// <summary>Tooltip when Luna Gil Tracker is not loaded.</summary>
    public const string NotLoadedTooltip = "Install and enable Luna Gil Tracker";

    /// <summary>Tooltip when its interface version is wrong or it has no add call.</summary>
    public const string WrongVersionTooltip = "Update Luna Gil Tracker";

    /// <summary>Shown when an answer is not the JSON expected.</summary>
    public const string UnreadableAnswer = "Gil Tracker sent an answer that could not be read.";

    /// <summary>Shown when the only add failed without a message.</summary>
    public const string AddFailed = "Gil Tracker could not add the item.";

    /// <summary>
    /// An add answer. An <c>ok</c> that is not the JSON true is a failure with Gil Tracker's message. Bad JSON, or an ok answer
    /// whose <c>result</c> is neither <c>Added</c> nor <c>AlreadyWatched</c>, is a failure with <see cref="UnreadableAnswer"/>.
    /// </summary>
    /// <param name="json">The answer.</param>
    public static GilAddResult ParseAddResult(string? json)
    {
        var unreadable = new GilAddResult(GilAddStatus.Failed, UnreadableAnswer);
        if (string.IsNullOrWhiteSpace(json))
            return unreadable;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return unreadable;
            if (!(root.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True))
                return new GilAddResult(GilAddStatus.Failed, Text(root, "message") ?? "");
            return Text(root, "result") switch
            {
                "Added" => new GilAddResult(GilAddStatus.Added, ""),
                "AlreadyWatched" => new GilAddResult(GilAddStatus.AlreadyWatched, ""),
                _ => unreadable,
            };
        }
        catch (JsonException)
        {
            return unreadable;
        }
    }

    private static string? Text(JsonElement obj, string name)
        => obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>The items of the ticked rows among the rows given, in their order. A ticked row that is not among them is left out.</summary>
    /// <param name="shown">The rows the table shows.</param>
    /// <param name="isTicked">Whether a row is ticked.</param>
    public static IReadOnlyList<GilItem> TickedItems(IReadOnlyList<BoardRow> shown, Func<BoardRow, bool> isTicked)
        => shown.Where(isTicked).Select(r => new GilItem(r.ItemId, r.Name)).ToList();

    /// <summary>The tooltip on the greyed entry for one row, or null when it is enabled.</summary>
    /// <param name="availability">The current state.</param>
    public static string? Tooltip(GilAvailability availability) => availability switch
    {
        GilAvailability.NotLoaded => NotLoadedTooltip,
        GilAvailability.WrongVersion => WrongVersionTooltip,
        _ => null,
    };

    /// <summary>The tooltip on the greyed ticked entry, or null when it is enabled. Gil Tracker's state comes before the ticks.</summary>
    /// <param name="availability">The current state.</param>
    /// <param name="ticked">How many rows are ticked.</param>
    public static string? TickedTooltip(GilAvailability availability, int ticked)
        => Tooltip(availability) ?? (ticked == 0 ? NothingTickedTooltip : null);
}

/// <summary>
/// The row menu's link to Luna Gil Tracker: checks it at most once per interval while the menu is open, and adds items to its
/// watch list. Never throws: every failure becomes part of a <see cref="GilOutcome"/> and a log line. Draw thread only.
/// </summary>
public sealed class GilSession
{
    private readonly IGilTracker gil;
    private readonly Action<string, Exception?> log;
    private readonly IntervalGate gate;

    /// <summary>Creates the session.</summary>
    /// <param name="gil">The calls.</param>
    /// <param name="checkEvery">Least time between two checks.</param>
    /// <param name="log">Logs a failure, with the exception when there is one.</param>
    public GilSession(IGilTracker gil, TimeSpan checkEvery, Action<string, Exception?> log)
    {
        this.gil = gil;
        this.log = log;
        gate = new IntervalGate(checkEvery);
    }

    /// <summary>The state found by the last check.</summary>
    public GilAvailability Availability { get; private set; }

    /// <summary>Checks Gil Tracker when a check is due. Call only while the menu is open.</summary>
    /// <param name="now">The current time.</param>
    public void Poll(DateTimeOffset now)
    {
        if (gate.Due(now))
            Check();
    }

    private void Check()
    {
        try
        {
            // The version first: it tells "not loaded" apart from an old Gil Tracker, which has no add call to ask about.
            Availability = gil.ApiVersion() == GilBridge.ExpectedApiVersion && gil.HasAddToWatchList()
                ? GilAvailability.Ready
                : GilAvailability.WrongVersion;
        }
        catch (GilUnavailableException)
        {
            Availability = GilAvailability.NotLoaded;
        }
        catch (Exception ex)
        {
            log("Checking Luna Gil Tracker failed", ex);
            Availability = GilAvailability.WrongVersion;
        }
    }

    /// <summary>
    /// Adds each distinct item once and words the result. Stops calling when nothing answers; the items not sent then count as
    /// failed.
    /// </summary>
    /// <param name="items">The items, in table order.</param>
    public GilOutcome Add(IReadOnlyList<GilItem> items)
    {
        if (GilBridge.Tooltip(Availability) is { } refused)
            return new GilOutcome(false, refused);

        var distinct = items.DistinctBy(i => i.ItemId).ToList();
        int added = 0, already = 0, failed = 0;
        var firstMessage = "";
        for (var i = 0; i < distinct.Count; i++)
        {
            var item = distinct[i];
            GilAddResult result;
            var stop = false;
            Exception? error = null;
            try
            {
                result = GilBridge.ParseAddResult(gil.AddToWatchList(item.ItemId, GilBridge.Quality));
            }
            catch (GilUnavailableException)
            {
                // Gone, or loaded without the add call: the check says which.
                Check();
                result = new GilAddResult(GilAddStatus.Failed, GilBridge.Tooltip(Availability) ?? GilBridge.NotLoadedTooltip);
                stop = true;
            }
            catch (Exception ex)
            {
                error = ex;
                result = new GilAddResult(GilAddStatus.Failed, "Luna Gil Tracker failed: " + ex.Message);
            }

            switch (result.Status)
            {
                case GilAddStatus.Added:
                    added++;
                    break;
                case GilAddStatus.AlreadyWatched:
                    already++;
                    break;
                default:
                    failed++;
                    if (firstMessage.Length == 0)
                        firstMessage = result.Message;
                    log("Luna Gil Tracker did not add " + item.Name + ": " + result.Message, error);
                    break;
            }

            if (stop)
            {
                failed += distinct.Count - i - 1;
                break;
            }
        }

        if (distinct.Count == 1)
        {
            var name = distinct[0].Name;
            return added == 1 ? new GilOutcome(true, $"Added {name} to Gil Tracker's watch list.")
                : already == 1 ? new GilOutcome(true, $"{name} is already on Gil Tracker's watch list.")
                : new GilOutcome(false, firstMessage.Length > 0 ? firstMessage : GilBridge.AddFailed);
        }

        var text = $"Gil Tracker watch list: added {added}, already there {already}";
        if (failed > 0)
            text += $", failed {failed}";
        text += ".";
        if (firstMessage.Length > 0)
            text += " " + firstMessage;
        return new GilOutcome(failed == 0, text);
    }
}
