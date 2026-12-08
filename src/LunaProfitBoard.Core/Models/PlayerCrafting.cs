namespace LunaProfitBoard.Core.Models;

/// <summary>What the logged-in character can craft, read from the game on the framework thread and handed out as one immutable value.</summary>
/// <param name="LevelByJob">Level per crafting job, keyed by the same craft job string <see cref="GameRecipe.CraftJob"/> holds (for example "Alchemy"). 0 means the job is not unlocked.</param>
/// <param name="OwnedBookIds">Master recipe book ids (the SecretRecipeBook row ids, as in <see cref="GameRecipe.MasterBookId"/>) the character owns.</param>
/// <param name="LearnedRecipeIds">Recipe ids in the character's recipe list, or null while that list is still being read.</param>
/// <param name="Version">Grows whenever anything above changes, so a window can tell a new reading from an old one.</param>
public sealed record PlayerCrafting(
    IReadOnlyDictionary<string, int> LevelByJob,
    IReadOnlySet<uint> OwnedBookIds,
    IReadOnlySet<uint>? LearnedRecipeIds,
    long Version);
