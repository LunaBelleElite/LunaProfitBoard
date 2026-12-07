using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Contracts;

/// <summary>Read-only game data.</summary>
public interface IGameData
{
    /// <summary>Every recipe that makes an item.</summary>
    IReadOnlyList<GameRecipe> GetRecipes();

    /// <summary>The item with this id, or null if there is none.</summary>
    GameItem? GetItem(uint itemId);

    /// <summary>The id of the item with this name (ignoring case), or null if there is none.</summary>
    uint? FindItemId(string name);
}
