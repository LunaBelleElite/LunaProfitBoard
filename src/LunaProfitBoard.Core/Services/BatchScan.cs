namespace LunaProfitBoard.Core.Services;

/// <summary>
/// Tests a fixed list of ids a few at a time, so a check that must run on the game's framework thread can be spread over
/// many frames instead of stalling one. Not thread safe: one owner calls it.
/// </summary>
public sealed class BatchScan
{
    private readonly IReadOnlyList<uint> ids;
    private readonly HashSet<uint> hits = [];
    private int next;

    /// <summary>Starts a scan over these ids, in this order.</summary>
    public BatchScan(IReadOnlyList<uint> ids) => this.ids = ids;

    /// <summary>True once every id has been tested.</summary>
    public bool Done => next >= ids.Count;

    /// <summary>How many ids have been tested so far.</summary>
    public int Checked => next;

    /// <summary>How many ids the scan covers.</summary>
    public int Total => ids.Count;

    /// <summary>Tests the next ids, at most <paramref name="budget"/> of them (at least one), and returns <see cref="Done"/>.</summary>
    public bool Step(Func<uint, bool> test, int budget)
    {
        var end = Math.Min(ids.Count, next + Math.Max(1, budget));
        for (; next < end; next++)
        {
            if (test(ids[next])) hits.Add(ids[next]);
        }
        return Done;
    }

    /// <summary>A copy of the ids that passed so far.</summary>
    public IReadOnlySet<uint> Result() => new HashSet<uint>(hits);
}
