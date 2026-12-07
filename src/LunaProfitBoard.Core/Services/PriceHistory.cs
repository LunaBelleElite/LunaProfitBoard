using System.Text.Json;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Daily price snapshots kept for a limited number of days.</summary>
public sealed class PriceHistory
{
    /// <summary>How many days of snapshots are kept.</summary>
    public const int KeepDays = 30;

    // Deliberately a copy of the flag threshold, so this class does not depend on the flag code.
    private const int MinSnapshotsForMedian = 3;

    private readonly List<PriceSnapshot> _snapshots = new();

    /// <summary>Why the last load failed, or null if it did not.</summary>
    public string? LoadError { get; private set; }

    /// <summary>Every snapshot held.</summary>
    public IReadOnlyList<PriceSnapshot> Snapshots => _snapshots;

    /// <summary>Reads a history from text. Blank or corrupt text gives an empty history with <see cref="LoadError"/> set; it never throws.</summary>
    /// <param name="json">The stored text, or null.</param>
    public static PriceHistory Load(string? json)
    {
        var history = new PriceHistory();
        if (string.IsNullOrWhiteSpace(json))
        {
            return history;
        }

        try
        {
            var list = JsonSerializer.Deserialize<List<PriceSnapshot>>(json);
            if (list is null || list.Any(s => s is null))
            {
                history.LoadError = "The stored price history was not a list of snapshots.";
                return history;
            }

            history.Record(list);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            history.LoadError = "The stored price history could not be read: " + ex.Message;
            history._snapshots.Clear();
        }

        return history;
    }

    /// <summary>Adds snapshots; one for the same day, item and quality replaces the old one.</summary>
    /// <param name="snapshots">The snapshots to add.</param>
    public void Record(IEnumerable<PriceSnapshot> snapshots)
    {
        foreach (var snap in snapshots)
        {
            _snapshots.RemoveAll(s => s.Day == snap.Day && s.ItemId == snap.ItemId && s.Quality == snap.Quality);
            _snapshots.Add(snap);
        }
    }

    /// <summary>Drops snapshots older than <see cref="KeepDays"/> and returns how many were dropped.</summary>
    /// <param name="today">The current day.</param>
    public int Prune(DateOnly today)
    {
        var oldestKept = today.AddDays(-KeepDays);
        return _snapshots.RemoveAll(s => s.Day < oldestKept);
    }

    /// <summary>The median lowest listing over the days before today, or null with fewer than three.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="quality">The quality.</param>
    /// <param name="today">The current day.</param>
    public long? EarlierMedian(uint itemId, Quality quality, DateOnly today)
    {
        var prices = _snapshots
            .Where(s => s.ItemId == itemId && s.Quality == quality && s.Day < today && s.MinListing is not null)
            .Select(s => s.MinListing!.Value)
            .OrderBy(p => p)
            .ToList();

        if (prices.Count < MinSnapshotsForMedian)
        {
            return null;
        }

        var mid = prices.Count / 2;
        return prices.Count % 2 == 1 ? prices[mid] : (prices[mid - 1] + prices[mid]) / 2;
    }

    /// <summary>The history as text.</summary>
    public string Serialize() => JsonSerializer.Serialize(_snapshots);
}
