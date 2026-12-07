using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class ProbeReportTests
{
    private sealed class FakeData : IGameData
    {
        public List<GameItem> Items { get; } = new();
        public List<GameRecipe> Recipes { get; } = new();
        public IReadOnlyList<GameRecipe> GetRecipes() => Recipes;
        public GameItem? GetItem(uint itemId) => Items.FirstOrDefault(i => i.Id == itemId);
        public uint? FindItemId(string name) => Items.FirstOrDefault(i => i.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Id;

        public FakeData Item(uint id, string name, bool hq = true, bool untradable = false)
        {
            Items.Add(new GameItem(id, name, 47, "Metal", 49, "Metals", hq, untradable));
            return this;
        }

        public FakeData Recipe(uint id, uint result, uint book = 0, bool expert = false, int yield = 1, params GameIngredient[] ingredients)
        {
            Recipes.Add(new GameRecipe(id, result, "Smithing", 15, 2, book, book == 0 ? "" : "Master Book I", expert, yield, ingredients));
            return this;
        }
    }

    private static IReadOnlyList<string> Build(FakeData data, int perCase = 1, params string[] names)
        => ProbeReport.Build(data, names, perCase);

    [Fact]
    public void NamedItem_LogsItemFactsAndEveryRecipeInIdOrder()
    {
        var data = new FakeData().Item(5, "Iron Ingot").Recipe(20, 5, book: 3, expert: true).Recipe(10, 5, yield: 3, ingredients: new[] { new GameIngredient(2, 4), new GameIngredient(999, 1) })
            .Item(2, "Fire Shard");

        var lines = Build(data, 0, "iron ingot");

        Assert.Equal(new[]
        {
            "[named] Iron Ingot (item 5): market category 47 'Metal', UI category 49 'Metals', can be HQ: yes, tradable: yes, recipes: 2",
            "  recipe 10: job Smithing, level 15, stars 2, master book: none, expert: no, yield 3, ingredients: 4x Fire Shard (item 2), 1x unknown (item 999)",
            "  recipe 20: job Smithing, level 15, stars 2, master book: 'Master Book I' (3), expert: yes, yield 1, ingredients: none",
        }, lines.Skip(1));
    }

    [Fact]
    public void Summary_CountsEachCase()
    {
        var data = new FakeData()
            .Item(1, "A").Item(2, "B").Item(3, "C").Item(4, "D", hq: false, untradable: true)
            .Recipe(10, 1).Recipe(11, 1)
            .Recipe(12, 2, book: 3).Recipe(13, 3, book: 3).Recipe(14, 4, book: 3)
            .Recipe(15, 3, expert: true).Recipe(16, 4, expert: true);

        Assert.Equal(
            "Craftable items: 4; with more than one recipe: 3; needing a master book: 3; expert: 2; untradable: 1; never HQ: 1",
            Build(data, 0)[0]);
    }

    [Fact]
    public void Samples_PickLowestItemIdsPerCase()
    {
        var data = new FakeData()
            .Item(9, "Late").Item(1, "Plain").Item(2, "Multi").Item(3, "Book").Item(4, "Expert")
            .Item(5, "Bound", untradable: true).Item(6, "NoHq", hq: false)
            .Recipe(90, 9).Recipe(91, 9, book: 3, expert: true)
            .Recipe(10, 1).Recipe(11, 2).Recipe(12, 2).Recipe(13, 3, book: 3)
            .Recipe(14, 4, expert: true).Recipe(15, 5).Recipe(16, 6);

        var heads = Build(data, 1).Skip(1).Where(l => l.StartsWith('[')).Select(l => l[..l.IndexOf(" (item", StringComparison.Ordinal)]);

        Assert.Equal(new[]
        {
            "[multi-recipe] Multi", "[master book] Book", "[expert] Expert", "[untradable] Bound", "[never HQ] NoHq",
        }, heads);
    }

    [Fact]
    public void PerCase_LimitsSamples()
    {
        var data = new FakeData().Item(1, "A").Item(2, "B").Item(3, "C")
            .Recipe(1, 1, expert: true).Recipe(2, 2, expert: true).Recipe(3, 3, expert: true);

        Assert.Equal(2, Build(data, 2).Count(l => l.StartsWith("[expert]", StringComparison.Ordinal)));
    }

    [Fact]
    public void UnknownName_IsReported()
        => Assert.Contains("[named] 'Nope': no item with this name", Build(new FakeData(), 0, "Nope"));

    [Fact]
    public void NamedItemWithoutRecipe_StillLogged()
    {
        var lines = Build(new FakeData().Item(2, "Fire Shard", hq: false, untradable: true), 0, "Fire Shard");

        Assert.Equal(
            "[named] Fire Shard (item 2): market category 47 'Metal', UI category 49 'Metals', can be HQ: no, tradable: no, recipes: 0",
            lines[^1]);
    }

    [Fact]
    public void CaseWithNoExample_IsReported()
        => Assert.Contains("[expert] no example found", Build(new FakeData().Item(1, "A").Recipe(1, 1), 1));

    [Fact]
    public void RecipeResultMissingFromItems_IsNotSampledOrCounted()
    {
        var lines = Build(new FakeData().Recipe(1, 77, expert: true), 1);

        Assert.StartsWith("Craftable items: 0;", lines[0]);
        Assert.Contains("[expert] no example found", lines);
    }
}
