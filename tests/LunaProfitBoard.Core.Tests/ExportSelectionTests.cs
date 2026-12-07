using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class ExportSelectionTests
{
    private static GameRecipe Recipe(uint id) => new(id, id + 1000, "Weaver", 1, 0, 0, "", false, 1, []);

    [Theory]
    [InlineData(-5, 1)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(9_999_999, 9_999_999)]
    [InlineData(10_000_000, 9_999_999)]
    public void Clamp_keeps_quantities_between_one_and_the_cap(int input, int expected)
        => Assert.Equal(expected, ExportSelection.Clamp(input));

    [Fact]
    public void Crafts_follow_pick_order_with_clamped_quantities()
    {
        var r = ExportSelection.Build([new(3, 5), new(1, 0), new(2, 20_000_000)], id => Recipe(id));
        Assert.Equal([3u, 1u, 2u], r.Crafts.Select(c => c.Recipe.Id).ToArray());
        Assert.Equal([5, 1, 9_999_999], r.Crafts.Select(c => c.Crafts).ToArray());
        Assert.Empty(r.MissingRecipeIds);
    }

    [Fact]
    public void A_pick_with_no_recipe_is_reported_and_the_others_still_export()
    {
        var r = ExportSelection.Build([new(1, 1), new(9, 1), new(2, 1), new(8, 1)], id => id is 9 or 8 ? null : Recipe(id));
        Assert.Equal([1u, 2u], r.Crafts.Select(c => c.Recipe.Id).ToArray());
        Assert.Equal([9u, 8u], r.MissingRecipeIds.ToArray());
    }

    [Fact]
    public void No_picks_gives_nothing()
    {
        var r = ExportSelection.Build([], _ => Recipe(1));
        Assert.Empty(r.Crafts);
        Assert.Empty(r.MissingRecipeIds);
    }
}

public class RecipeCachingGameDataTests
{
    private sealed class Counting : IGameData
    {
        public int RecipeCalls, ItemCalls, NameCalls;
        public IReadOnlyList<GameRecipe> GetRecipes() { RecipeCalls++; return []; }
        public GameItem? GetItem(uint itemId) { ItemCalls++; return new GameItem(itemId, "x", 0, "", 0, "", false, false); }
        public uint? FindItemId(string name) { NameCalls++; return 7; }
    }

    [Fact]
    public void Recipes_are_read_once_and_the_same_list_is_returned()
    {
        var inner = new Counting();
        var cache = new RecipeCachingGameData(inner);
        var a = cache.GetRecipes();
        var b = cache.GetRecipes();
        cache.GetRecipes();
        Assert.Equal(1, inner.RecipeCalls);
        Assert.Same(a, b);
    }

    [Fact]
    public void Items_and_names_pass_straight_through()
    {
        var inner = new Counting();
        var cache = new RecipeCachingGameData(inner);
        Assert.Equal(5u, cache.GetItem(5)!.Id);
        cache.GetItem(5);
        Assert.Equal(7u, cache.FindItemId("a"));
        Assert.Equal(2, inner.ItemCalls);
        Assert.Equal(1, inner.NameCalls);
    }
}
