using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Contracts;

/// <summary>The character's crafting state, as last read from the game.</summary>
public interface IPlayerCraftingSource
{
    /// <summary>The latest reading, or null when no character is loaded. Safe to read from any thread.</summary>
    PlayerCrafting? Current { get; }

    /// <summary>Asks for a fresh reading. Only marks the current one stale: the read itself happens later, on the game's
    /// own update, and the last recipe list stays published until the new one is complete. Safe to call from any thread.</summary>
    void RequestRescan();
}
