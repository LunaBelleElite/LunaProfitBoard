using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Contracts;

/// <summary>Reads what the item card needs from game data. See <see cref="ItemDetails"/> for the rules an implementation follows.</summary>
public interface IItemDetailsSource
{
    /// <summary>Draw thread only. Null when the item is missing or unreadable.</summary>
    ItemDetails? Get(uint itemId);
}
