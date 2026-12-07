namespace LunaProfitBoard.Core.Services;

/// <summary>
/// Decides when to recompute the search summary: once the controls have stopped changing for a moment, and once per key.
/// Each start gets a stamp, so a late answer for an older key is told apart from the current one. Draw thread only.
/// </summary>
/// <typeparam name="TKey">Everything the summary depends on, with value equality.</typeparam>
/// <param name="delay">How long the key must stay unchanged before a recompute starts.</param>
public sealed class SummaryDebounce<TKey>(TimeSpan delay) where TKey : notnull
{
    private TKey? seen;
    private bool hasSeen;
    private DateTimeOffset seenAt;
    private TKey? started;
    private bool hasStarted;

    /// <summary>The stamp of the latest start; 0 before any.</summary>
    public long Stamp { get; private set; }

    /// <summary>Call each frame with the current key. True means start a recompute now, for this key, under the new <see cref="Stamp"/>.</summary>
    /// <param name="current">The current key.</param>
    /// <param name="now">The current time.</param>
    public bool Poll(TKey current, DateTimeOffset now)
    {
        if (!hasSeen || !Equals(seen, current))
        {
            seen = current;
            hasSeen = true;
            seenAt = now;
        }

        if (hasStarted && Equals(started, current))
            return false;
        if (now - seenAt < delay)
            return false;

        started = current;
        hasStarted = true;
        Stamp++;
        return true;
    }

    /// <summary>True when an answer carrying <paramref name="reportedStamp"/> is the answer for <paramref name="current"/>.</summary>
    /// <param name="current">The current key.</param>
    /// <param name="reportedStamp">The stamp the answer was computed under.</param>
    public bool IsCurrent(TKey current, long reportedStamp)
        => hasStarted && reportedStamp == Stamp && Equals(started, current);
}
