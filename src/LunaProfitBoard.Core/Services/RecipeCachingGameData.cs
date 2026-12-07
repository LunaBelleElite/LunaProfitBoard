using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>
/// Reads the recipe list once and hands out the same list afterwards, because the candidate selector asks for it again
/// for every ingredient and the game data adapter makes a full pass over the sheet each time. Not thread safe: one per run.
/// </summary>
/// <param name="inner">The game data to wrap.</param>
public sealed class RecipeCachingGameData(IGameData inner) : IGameData
{
    private IReadOnlyList<GameRecipe>? recipes;

    /// <inheritdoc />
    public IReadOnlyList<GameRecipe> GetRecipes() => recipes ??= inner.GetRecipes();

    /// <inheritdoc />
    public GameItem? GetItem(uint itemId) => inner.GetItem(itemId);

    /// <inheritdoc />
    public uint? FindItemId(string name) => inner.FindItemId(name);
}
