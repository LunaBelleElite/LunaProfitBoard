using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Remembers each item read, missing ones included. Not thread safe: use one per run.</summary>
public sealed class ItemCache(Func<uint, GameItem?> read)
{
    private readonly Dictionary<uint, GameItem?> items = new();

    /// <summary>The item with this id, read on first use.</summary>
    public GameItem? Get(uint itemId)
    {
        if (!items.TryGetValue(itemId, out var item))
            items[itemId] = item = read(itemId);
        return item;
    }
}
