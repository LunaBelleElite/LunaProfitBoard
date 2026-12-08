using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class CandidateSelectorTests
{
    private const string Cul = "Culinarian";
    private const string Bsm = "Blacksmith";

    private sealed class FakeGame(IReadOnlyList<GameRecipe> recipes, IReadOnlyList<GameItem> items) : IGameData
    {
        public IReadOnlyList<GameRecipe> GetRecipes() => recipes;
        public GameItem? GetItem(uint itemId) => items.FirstOrDefault(i => i.Id == itemId);
        public uint? FindItemId(string name) => items.FirstOrDefault(i => i.Name == name)?.Id;
    }

    private static GameItem Item(uint id, uint cat = 10, bool untradable = false) =>
        new(id, "Item" + id, cat, "Cat" + cat, 0, "Ui", false, untradable);

    private static GameRecipe Recipe(uint id, uint result, string job, int level, uint book = 0, bool expert = false,
        params (uint item, int amount)[] ingredients) =>
        new(id, result, job, level, 0, book, book == 0 ? "" : "Book", expert, 1,
            ingredients.Select(i => new GameIngredient(i.item, i.amount)).ToList());

    private static CandidateFilter Filter(IEnumerable<(string job, int max)> jobs, params uint[] cats) =>
        new(jobs.ToDictionary(j => j.job, j => j.max), cats.ToHashSet());

    private static CandidateFilter Cul50(params uint[] cats) => Filter([(Cul, 50)], cats);

    [Fact]
    public void Roots_filtered_by_job_and_level()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 50), Recipe(2, 102, Cul, 51), Recipe(3, 103, Bsm, 10)],
            [Item(101), Item(102), Item(103)]);
        var set = CandidateSelector.Select(game, Cul50(10));
        Assert.Equal([1u], set.RootRecipes.Select(r => r.Id).ToArray());
    }

    [Fact]
    public void Roots_filtered_by_search_category()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 5), Recipe(2, 102, Cul, 5)],
            [Item(101, cat: 10), Item(102, cat: 20)]);
        var set = CandidateSelector.Select(game, Cul50(20));
        Assert.Equal([2u], set.RootRecipes.Select(r => r.Id).ToArray());
        Assert.Equal([102u], set.MarketItemIds.ToArray());
    }

    [Fact]
    public void Item_with_several_recipes_gives_one_root_per_allowed_recipe()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 5), Recipe(2, 101, Bsm, 5), Recipe(3, 101, "Weaver", 5)],
            [Item(101)]);
        var set = CandidateSelector.Select(game, Filter([(Cul, 50), (Bsm, 50)], 10));
        Assert.Equal([1u, 2u], set.RootRecipes.Select(r => r.Id).ToArray());
        Assert.Equal([101u], set.MarketItemIds.ToArray());
    }

    [Fact]
    public void Master_book_and_expert_recipes_are_kept()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 5, book: 77), Recipe(2, 102, Cul, 5, expert: true)],
            [Item(101), Item(102)]);
        var set = CandidateSelector.Select(game, Cul50(10));
        Assert.Equal([1u, 2u], set.RootRecipes.Select(r => r.Id).ToArray());
    }

    [Fact]
    public void Reachable_ingredients_are_included_ascending_and_distinct()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 5, 0, false, (205, 1), (203, 2)),
             Recipe(2, 203, Cul, 5, 0, false, (204, 1), (205, 1))],
            [Item(101), Item(203), Item(204), Item(205)]);
        var set = CandidateSelector.Select(game, Cul50(10));
        Assert.Equal([101u, 203u, 204u, 205u], set.MarketItemIds.ToArray());
    }

    [Fact]
    public void Untradable_and_category_zero_items_are_excluded_but_still_walked()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 5, 0, false, (201, 1), (202, 1)),
             Recipe(2, 201, Cul, 5, 0, false, (301, 1)),
             Recipe(3, 202, Cul, 5, 0, false, (302, 1))],
            [Item(101), Item(201, untradable: true), Item(202, cat: 0), Item(301), Item(302)]);
        var set = CandidateSelector.Select(game, Cul50(10));
        Assert.Equal([101u, 301u, 302u], set.MarketItemIds.ToArray());
    }

    [Fact]
    public void Ingredient_recipes_above_the_job_level_are_not_walked()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 5, 0, false, (201, 1)),
             Recipe(2, 201, Cul, 99, 0, false, (301, 1))],
            [Item(101), Item(201), Item(301)]);
        var set = CandidateSelector.Select(game, Cul50(10));
        Assert.Equal([101u, 201u], set.MarketItemIds.ToArray());
    }

    [Fact]
    public async Task Recipe_loops_terminate()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 5, 0, false, (102, 1)),
             Recipe(2, 102, Cul, 5, 0, false, (101, 1))],
            [Item(101), Item(102)]);
        var task = Task.Run(() => CandidateSelector.Select(game, Cul50(10)));
        var finished = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(3)));
        Assert.True(ReferenceEquals(finished, task), "Select did not finish on a recipe loop");
        var set = await task;
        Assert.Equal([101u, 102u], set.MarketItemIds.ToArray());
        Assert.Equal(2, set.RootRecipes.Count);
    }

    [Fact]
    public void SubRecipes_returns_only_recipes_within_job_levels()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 50), Recipe(2, 101, Cul, 51), Recipe(3, 101, Bsm, 1), Recipe(4, 102, Cul, 1)],
            [Item(101), Item(102)]);
        var subs = CandidateSelector.SubRecipes(game, Cul50(10), 101);
        Assert.Equal([1u], subs.Select(r => r.Id).ToArray());
    }

    [Fact]
    public void SubRecipes_of_an_item_nobody_makes_is_empty()
    {
        var game = new FakeGame([Recipe(1, 101, Cul, 5)], [Item(101)]);
        Assert.Empty(CandidateSelector.SubRecipes(game, Cul50(10), 999));
    }

    private static PlayerCrafting Player(int cul = 50, int bsm = 50, uint[]? books = null, uint[]? learned = null) => new(
        new Dictionary<string, int> { [Cul] = cul, [Bsm] = bsm }, (books ?? []).ToHashSet(), learned?.ToHashSet(), 1);

    private static CandidateFilter AnyJobWith(PlayerCrafting? p, bool hideNotOwned = false, bool onlyCan = false) =>
        new(new Dictionary<string, int>(), new HashSet<uint>(), AnyJob: true, AnyCategory: true,
            Player: p, HideBookNotOwned: hideNotOwned, OnlyCanCraft: onlyCan);

    [Fact]
    public void Hide_book_not_owned_keeps_owned_books_and_plain_recipes()
    {
        var game = new FakeGame([Recipe(1, 101, Cul, 5, book: 3), Recipe(2, 102, Cul, 5, book: 4), Recipe(3, 103, Cul, 5)],
            [Item(101), Item(102), Item(103)]);
        var set = CandidateSelector.Select(game, AnyJobWith(Player(books: [3]), hideNotOwned: true));
        Assert.Equal([1u, 3u], set.RootRecipes.Select(r => r.Id).ToArray());
    }

    [Fact]
    public void Hide_book_not_owned_without_player_data_hides_nothing()
    {
        var game = new FakeGame([Recipe(1, 101, Cul, 5, book: 4)], [Item(101)]);
        Assert.Single(CandidateSelector.Select(game, AnyJobWith(null, hideNotOwned: true)).RootRecipes);
    }

    [Fact]
    public void Only_can_craft_drops_level_book_and_unlearned_blocks()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 60), Recipe(2, 102, Cul, 5, book: 4), Recipe(3, 103, Cul, 5), Recipe(4, 104, Cul, 5)],
            [Item(101), Item(102), Item(103), Item(104)]);
        var set = CandidateSelector.Select(game, AnyJobWith(Player(learned: [2, 3]), onlyCan: true));
        Assert.Equal([3u], set.RootRecipes.Select(r => r.Id).ToArray());
    }

    [Fact]
    public void Only_can_craft_applies_before_the_fetch_cap()
    {
        var game = new FakeGame([Recipe(1, 101, Cul, 60), Recipe(2, 102, Cul, 5)], [Item(101), Item(102)]);
        var set = CandidateSelector.Select(game, AnyJobWith(Player(), onlyCan: true), maxItems: 1);
        Assert.Equal([2u], set.RootRecipes.Select(r => r.Id).ToArray());
        Assert.Equal(1, set.MatchingItemCount);
    }

    [Fact]
    public void With_player_data_a_sub_part_is_crafted_only_by_a_recipe_the_player_can_craft()
    {
        // 101 needs 201. 201 has a Culinarian recipe above the player's level and a Blacksmith one within it.
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 5, ingredients: (201, 1)), Recipe(2, 201, Cul, 70, ingredients: (301, 1)), Recipe(3, 201, Bsm, 10, ingredients: (302, 1))],
            [Item(101), Item(201), Item(301), Item(302)]);
        var filter = Filter([(Cul, 90)], 10) with { Player = Player(cul: 50, bsm: 50) };
        var lookup = CandidateSelector.SubRecipeLookup(game, filter);
        Assert.Equal([3u], lookup(201).Select(r => r.Id).ToArray());
        Assert.Equal([3u], CandidateSelector.SubRecipes(game, filter, 201).Select(r => r.Id).ToArray());
        Assert.Equal([101u, 201u, 302u], CandidateSelector.Select(game, filter).MarketItemIds.ToArray());
    }

    // The sub-part rule is the full CanCraft test, not just the level: a sub-recipe within level is still skipped when its
    // book is not owned or it is missing from the read recipe list.
    [Fact]
    public void With_player_data_a_sub_part_recipe_also_needs_its_book_and_the_recipe_list()
    {
        // 201: recipe 2 needs book 4 (not owned), recipe 3 is not in the list, recipe 4 is learned and plain.
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 5, ingredients: (201, 1)), Recipe(2, 201, Cul, 10, book: 4), Recipe(3, 201, Bsm, 10), Recipe(4, 201, Bsm, 12)],
            [Item(101), Item(201)]);
        var filter = Filter([(Cul, 90)], 10) with { Player = Player(learned: [1, 2, 4]) };
        Assert.Equal([4u], CandidateSelector.SubRecipeLookup(game, filter)(201).Select(r => r.Id).ToArray());
        Assert.Equal([4u], CandidateSelector.SubRecipes(game, filter, 201).Select(r => r.Id).ToArray());
    }

    [Fact]
    public void Without_player_data_sub_parts_follow_the_job_filter_as_before()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 5, ingredients: (201, 1)), Recipe(2, 201, Cul, 70), Recipe(3, 201, Bsm, 10)],
            [Item(101), Item(201)]);
        Assert.Equal([2u], CandidateSelector.SubRecipeLookup(game, Filter([(Cul, 90)], 10))(201).Select(r => r.Id).ToArray());
    }
}
