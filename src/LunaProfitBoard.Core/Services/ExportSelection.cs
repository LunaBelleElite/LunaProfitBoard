using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Turns ticked rows and their quantities into crafts for the export builders.</summary>
public static class ExportSelection
{
    /// <summary>The most crafts of one row; the same cap the export builders apply.</summary>
    public const int MaxQuantity = 9_999_999;

    /// <summary>The quantity kept within 1 and <see cref="MaxQuantity"/>.</summary>
    /// <param name="quantity">The typed quantity.</param>
    public static int Clamp(int quantity) => Math.Clamp(quantity, 1, MaxQuantity);

    /// <summary>The crafts for the picks, in pick order. A pick whose recipe is not found is reported, not dropped silently.</summary>
    /// <param name="picks">Ticked rows and their quantities.</param>
    /// <param name="recipeById">Finds a recipe by id, or null.</param>
    public static ExportSelectionResult Build(IReadOnlyList<ExportPick> picks, Func<uint, GameRecipe?> recipeById)
    {
        var crafts = new List<ExportCraft>();
        var missing = new List<uint>();
        foreach (var pick in picks)
        {
            if (recipeById(pick.RecipeId) is { } recipe)
                crafts.Add(new ExportCraft(recipe, Clamp(pick.Quantity)));
            else
                missing.Add(pick.RecipeId);
        }
        return new ExportSelectionResult(crafts, missing);
    }
}
