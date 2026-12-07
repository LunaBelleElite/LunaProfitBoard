namespace LunaProfitBoard.Core.Models;

/// <summary>One ingredient slot of a recipe. Crystals are ingredients like any other.</summary>
public sealed record GameIngredient(uint ItemId, int Amount);

/// <summary>One recipe. A master book id of 0 means no master book is needed. Yield is the number of items one craft makes.</summary>
public sealed record GameRecipe(
    uint Id,
    uint ResultItemId,
    string CraftJob,
    int Level,
    int Stars,
    uint MasterBookId,
    string MasterBookName,
    bool IsExpert,
    int Yield,
    IReadOnlyList<GameIngredient> Ingredients);
