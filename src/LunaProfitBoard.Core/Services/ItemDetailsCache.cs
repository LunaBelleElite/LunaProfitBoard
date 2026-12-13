using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Remembers each item's details for the card, missing ones included. Not thread safe: draw thread only.</summary>
public sealed class ItemDetailsCache(Func<uint, ItemDetails?> read)
{
    private readonly Dictionary<uint, ItemDetails?> items = new();

    /// <summary>The details of this item, read on first use.</summary>
    public ItemDetails? Get(uint itemId)
    {
        if (!items.TryGetValue(itemId, out var item))
            items[itemId] = item = read(itemId);
        return item;
    }
}
