using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Why a recipe cannot be crafted now; checked in this order.</summary>
public enum CraftBlock
{
    /// <summary>Nothing blocks it.</summary>
    None,

    /// <summary>The character has no level for this job (the job string was not read).</summary>
    JobUnknown,

    /// <summary>The job's level is below the recipe's level (0 means the job is not unlocked).</summary>
    LevelTooLow,

    /// <summary>The recipe needs a master recipe book the character does not own.</summary>
    BookNotOwned,

    /// <summary>The recipe is not in the character's recipe list.</summary>
    NotLearned,
}

/// <summary>Whether the character can craft a recipe now, from a <see cref="PlayerCrafting"/> reading.</summary>
public static class CraftAbility
{
    /// <summary>The first thing that blocks the recipe, or <see cref="CraftBlock.None"/>.</summary>
    public static CraftBlock Check(PlayerCrafting player, string craftJob, int level, uint bookId, uint recipeId)
    {
        if (!player.LevelByJob.TryGetValue(craftJob, out var have)) return CraftBlock.JobUnknown;
        if (have < level) return CraftBlock.LevelTooLow;
        if (bookId != 0 && !player.OwnedBookIds.Contains(bookId)) return CraftBlock.BookNotOwned;
        if (player.LearnedRecipeIds is { } learned && !learned.Contains(recipeId)) return CraftBlock.NotLearned;
        return CraftBlock.None;
    }

    /// <summary>The first thing that blocks a game recipe.</summary>
    public static CraftBlock Check(PlayerCrafting player, GameRecipe recipe)
        => Check(player, recipe.CraftJob, recipe.Level, recipe.MasterBookId, recipe.Id);

    /// <summary>The first thing that blocks a board row's recipe.</summary>
    public static CraftBlock Check(PlayerCrafting player, BoardRow row)
        => Check(player, row.CraftJob, row.Level, row.MasterBookId, row.RecipeId);

    /// <summary>True when nothing blocks the recipe.</summary>
    public static bool CanCraft(PlayerCrafting player, GameRecipe recipe) => Check(player, recipe) == CraftBlock.None;

    /// <summary>True when nothing blocks the row's recipe.</summary>
    public static bool CanCraft(PlayerCrafting player, BoardRow row) => Check(player, row) == CraftBlock.None;

    /// <summary>True for no book (id 0) or a book the character owns.</summary>
    public static bool OwnsBook(PlayerCrafting player, uint bookId) => bookId == 0 || player.OwnedBookIds.Contains(bookId);
}
