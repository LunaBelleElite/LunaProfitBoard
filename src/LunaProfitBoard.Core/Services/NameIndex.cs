namespace LunaProfitBoard.Core.Services;

/// <summary>Item ids by name, ignoring case and surrounding spaces, built in one pass over the rows.</summary>
public sealed class NameIndex
{
    private readonly Dictionary<string, uint> ids = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Reads every row once. Blank names are skipped; a repeated name keeps its first row.</summary>
    public NameIndex(IEnumerable<(uint Id, string Name)> rows, CancellationToken cancel = default)
    {
        foreach (var (id, name) in rows)
        {
            cancel.ThrowIfCancellationRequested();
            var key = name.Trim();
            if (key.Length != 0)
                ids.TryAdd(key, id);
        }
    }

    /// <summary>The id with this name, or null.</summary>
    public uint? Find(string name) => ids.TryGetValue(name.Trim(), out var id) ? id : null;
}
