using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>
/// Remembers fetched prices in memory so a repeat search within <see cref="ReuseWindow"/> does not ask Universalis again.
/// Keyed by scope (world name) and item. Thread safe. Time always comes from the caller, never from the clock.
/// </summary>
public sealed class MarketCache
{
    /// <summary>How long a fetched price is reused: 15 minutes.</summary>
    public static readonly TimeSpan ReuseWindow = TimeSpan.FromMinutes(15);

    private readonly object _gate = new();
    private readonly Dictionary<(string Scope, uint ItemId), (ItemMarket Market, DateTimeOffset At)> _entries = new();

    /// <summary>The price fetched less than <see cref="ReuseWindow"/> before <paramref name="now"/>, if there is one.</summary>
    /// <param name="scope">The world name the price was fetched for.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="now">The current time.</param>
    /// <param name="market">The remembered price.</param>
    public bool TryGetFresh(string scope, uint itemId, DateTimeOffset now, out ItemMarket market)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue((scope, itemId), out var e) && IsFresh(e.At, now))
            {
                market = e.Market;
                return true;
            }
        }

        market = null!;
        return false;
    }

    /// <summary>Remembers prices fetched at <paramref name="at"/>, and forgets anything no longer fresh.</summary>
    /// <param name="scope">The world name the prices were fetched for.</param>
    /// <param name="markets">The prices.</param>
    /// <param name="at">When they were fetched.</param>
    public void Store(string scope, IEnumerable<ItemMarket> markets, DateTimeOffset at)
    {
        lock (_gate)
        {
            foreach (var m in markets) _entries[(scope, m.ItemId)] = (m, at);
            foreach (var key in _entries.Where(kv => !IsFresh(kv.Value.At, at)).Select(kv => kv.Key).ToList())
                _entries.Remove(key);
        }
    }

    // A time in the future of "now" (clock moved back) is not fresh: refetching is the safe answer.
    private static bool IsFresh(DateTimeOffset at, DateTimeOffset now)
    {
        var age = now - at;
        return age >= TimeSpan.Zero && age < ReuseWindow;
    }
}
