namespace LunaProfitBoard.Core.Models;

/// <summary>A recipe to craft some number of times.</summary>
/// <param name="Recipe">The recipe.</param>
/// <param name="Crafts">How many crafts.</param>
public sealed record ExportCraft(GameRecipe Recipe, int Crafts);
