using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class ProbeCancelTests
{
    /// <summary>Cancels during the first call of the chosen kind and counts the calls.</summary>
    private sealed class CancellingData(CancellationTokenSource source, string cancelOn) : IGameData
    {
        public int ItemCalls { get; private set; }
        public int FindCalls { get; private set; }

        public IReadOnlyList<GameRecipe> GetRecipes() => Enumerable.Range(1, 5)
            .Select(i => new GameRecipe((uint)i, (uint)i, "Smithing", 1, 0, 0, "", false, 1, Array.Empty<GameIngredient>()))
            .ToList();

        public GameItem? GetItem(uint itemId)
        {
            ItemCalls++;
            if (cancelOn == "item")
                source.Cancel();
            return new GameItem(itemId, "A", 0, "", 0, "", true, false);
        }

        public uint? FindItemId(string name)
        {
            FindCalls++;
            if (cancelOn == "find")
                source.Cancel();
            return null;
        }
    }

    [Fact]
    public void CancelWhileReadingCraftableItems_StopsAtTheNextOne()
    {
        using var source = new CancellationTokenSource();
        var data = new CancellingData(source, "item");

        Assert.Throws<OperationCanceledException>(() => ProbeReport.Build(data, Array.Empty<string>(), 0, source.Token));
        Assert.Equal(1, data.ItemCalls);
    }

    [Fact]
    public void CancelWhileLookingUpNames_StopsAtTheNextName()
    {
        using var source = new CancellationTokenSource();
        var data = new CancellingData(source, "find");

        Assert.Throws<OperationCanceledException>(() => ProbeReport.Build(data, new[] { "a", "b", "c" }, 0, source.Token));
        Assert.Equal(1, data.FindCalls);
    }
}
