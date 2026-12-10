using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>
/// Remembers fetched listings in memory so a repeat search within <see cref="MarketCache.ReuseWindow"/> does not ask Universalis again.
/// Keyed by scope and item. Thread safe. Time always comes from the caller, never from the clock.
/// An item with no listings is not remembered: an empty answer may be a passing glitch, so it is asked for again.
/// </summary>
public sealed class ListingCache
{
    private readonly object _gate = new();
    private readonly Dictionary<(string Scope, uint ItemId), (MaterialListings Listings, DateTimeOffset At)> _entries = new();

    /// <summary>The listings fetched less than <see cref="MarketCache.ReuseWindow"/> before <paramref name="now"/>, if there are any.</summary>
    /// <param name="scope">The scope key the listings were stored under.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="now">The current time.</param>
    /// <param name="listings">The remembered listings.</param>
    public bool TryGetFresh(string scope, uint itemId, DateTimeOffset now, out MaterialListings listings)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue((scope, itemId), out var e) && IsFresh(e.At, now))
            {
                listings = e.Listings;
                return true;
            }
        }

        listings = null!;
        return false;
    }

    /// <summary>Remembers listings fetched at <paramref name="at"/> (only items with at least one listing), and forgets anything no longer fresh.</summary>
    /// <param name="scope">The scope key the listings were fetched for.</param>
    /// <param name="items">The listings.</param>
    /// <param name="at">When they were fetched.</param>
    public void Store(string scope, IEnumerable<MaterialListings> items, DateTimeOffset at)
    {
        lock (_gate)
        {
            foreach (var m in items)
            {
                if (m.Listings.Count > 0) _entries[(scope, m.ItemId)] = (m, at);
            }

            foreach (var key in _entries.Where(kv => !IsFresh(kv.Value.At, at)).Select(kv => kv.Key).ToList())
                _entries.Remove(key);
        }
    }

    // A time in the future of "now" (clock moved back) is not fresh: refetching is the safe answer.
    private static bool IsFresh(DateTimeOffset at, DateTimeOffset now)
    {
        var age = now - at;
        return age >= TimeSpan.Zero && age < MarketCache.ReuseWindow;
    }
}
