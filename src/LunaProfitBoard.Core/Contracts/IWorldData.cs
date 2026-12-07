using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Contracts;

/// <summary>Game world data (World sheet and player state).</summary>
public interface IWorldData
{
    /// <summary>The world the player is currently on, or null if not logged in.</summary>
    WorldInfo? CurrentWorld { get; }

    /// <summary>The character's home world, detected at runtime, or null if not logged in.</summary>
    WorldInfo? HomeWorld { get; }
}
