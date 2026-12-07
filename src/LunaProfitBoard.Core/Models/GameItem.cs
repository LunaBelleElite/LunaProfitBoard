namespace LunaProfitBoard.Core.Models;

/// <summary>What the game data says about one item. A search category id of 0 means it is in no market board category.</summary>
public sealed record GameItem(
    uint Id,
    string Name,
    uint SearchCategoryId,
    string SearchCategoryName,
    uint UiCategoryId,
    string UiCategoryName,
    bool CanBeHq,
    bool IsUntradable);
