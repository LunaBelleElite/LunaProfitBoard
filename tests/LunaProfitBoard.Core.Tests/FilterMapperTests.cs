using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class FilterMapperTests
{
    private sealed class FakeGame(IReadOnlyList<GameRecipe> recipes, IReadOnlyList<GameItem> items) : IGameData
    {
        public IReadOnlyList<GameRecipe> GetRecipes() => recipes;
        public GameItem? GetItem(uint itemId) => items.FirstOrDefault(i => i.Id == itemId);
        public uint? FindItemId(string name) => items.FirstOrDefault(i => i.Name == name)?.Id;
    }

    private static GameRecipe Recipe(uint id, uint result, string job, int level) =>
        new(id, result, job, level, 0, 0, "", false, 1, []);

    private static GameItem Item(uint id, uint cat, string catName, bool untradable = false) =>
        new(id, "Item" + id, cat, catName, 0, "Ui", false, untradable);

    [Fact]
    public void Options_list_each_job_once_with_its_highest_level_ordered_by_name()
    {
        var game = new FakeGame(
            [Recipe(1, 101, "Weaver", 20), Recipe(2, 102, "Alchemist", 50), Recipe(3, 103, "Weaver", 90), Recipe(4, 104, "Alchemist", 5)],
            [Item(101, 1, "A"), Item(102, 1, "A"), Item(103, 1, "A"), Item(104, 1, "A")]);
        var o = FilterMapper.ReadOptions(game);
        Assert.Equal([new JobOption("Alchemist", 50), new JobOption("Weaver", 90)], o.Jobs.ToArray());
    }

    [Fact]
    public void Options_list_only_categories_of_tradable_recipe_results_once_ordered_by_name()
    {
        var game = new FakeGame(
            [Recipe(1, 101, "Weaver", 1), Recipe(2, 102, "Weaver", 1), Recipe(3, 103, "Weaver", 1), Recipe(4, 104, "Weaver", 1), Recipe(5, 105, "Weaver", 1), Recipe(6, 999, "Weaver", 1)],
            [
                Item(101, 30, "Zebra"), Item(102, 30, "Zebra"), Item(103, 20, "Apple"),
                Item(104, 0, ""), Item(105, 40, "Hidden", untradable: true),
                Item(500, 50, "NotAResult"),
            ]);
        var o = FilterMapper.ReadOptions(game);
        Assert.Equal([new CategoryOption(20, "Apple"), new CategoryOption(30, "Zebra")], o.Categories.ToArray());
    }

    [Fact]
    public void Options_stop_when_cancelled()
    {
        var game = new FakeGame([Recipe(1, 101, "Weaver", 1)], [Item(101, 1, "A")]);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => FilterMapper.ReadOptions(game, cts.Token));
    }

    private static readonly CategoryOption[] Available =
    [
        new(1, "Head"), new(2, "Body"), new(3, "Medicine"), new(4, "Meals"), new(5, "Misc"),
    ];

    [Fact]
    public void Filter_holds_the_chosen_categories_and_those_of_each_switched_on_preset()
    {
        var f = FilterMapper.ToCandidateFilter(
            new Dictionary<string, int> { ["Weaver"] = 40 },
            [5u],
            [Preset.Potions, Preset.Food],
            Available);
        Assert.Equal([3u, 4u, 5u], f.SearchCategoryIds.Order().ToArray());
        Assert.Equal(40, f.MaxLevelByJob["Weaver"]);
        Assert.Single(f.MaxLevelByJob);
    }

    [Fact]
    public void Filter_with_no_presets_has_only_the_chosen_categories_even_if_the_game_no_longer_lists_them()
    {
        var f = FilterMapper.ToCandidateFilter(new Dictionary<string, int>(), [77u], [], Available);
        Assert.Equal([77u], f.SearchCategoryIds.ToArray());
    }

    [Fact]
    public void A_preset_matching_no_available_category_adds_nothing()
    {
        var f = FilterMapper.ToCandidateFilter(new Dictionary<string, int>(), [], [Preset.Housing], Available);
        Assert.Empty(f.SearchCategoryIds);
    }

    [Fact]
    public void Filter_is_a_copy_so_later_edits_to_the_saved_levels_do_not_change_it()
    {
        var saved = new Dictionary<string, int> { ["Weaver"] = 40 };
        var ids = new List<uint> { 5 };
        var f = FilterMapper.ToCandidateFilter(saved, ids, [], Available);
        saved["Weaver"] = 99;
        saved["Alchemist"] = 1;
        ids.Add(6);
        Assert.Equal(40, f.MaxLevelByJob["Weaver"]);
        Assert.Single(f.MaxLevelByJob);
        Assert.Equal([5u], f.SearchCategoryIds.ToArray());
    }

    [Fact]
    public void Problem_names_the_first_thing_missing()
    {
        var none = new CandidateFilter(new Dictionary<string, int>(), new HashSet<uint>());
        var jobsOnly = new CandidateFilter(new Dictionary<string, int> { ["Weaver"] = 1 }, new HashSet<uint>());
        var catsOnly = new CandidateFilter(new Dictionary<string, int>(), new HashSet<uint> { 1 });
        var both = new CandidateFilter(new Dictionary<string, int> { ["Weaver"] = 1 }, new HashSet<uint> { 1 });
        Assert.Equal("Pick at least one crafting job.", FilterMapper.Problem(none));
        Assert.Equal("Pick at least one crafting job.", FilterMapper.Problem(catsOnly));
        Assert.Equal("Pick at least one market category or preset.", FilterMapper.Problem(jobsOnly));
        Assert.Null(FilterMapper.Problem(both));
    }

    [Fact]
    public void Any_job_and_any_category_remove_those_two_problems()
    {
        var empty = new CandidateFilter(new Dictionary<string, int>(), new HashSet<uint>());
        Assert.Null(FilterMapper.Problem(empty with { AnyJob = true, AnyCategory = true }));
        Assert.Equal("Pick at least one market category or preset.", FilterMapper.Problem(empty with { AnyJob = true }));
        Assert.Equal("Pick at least one crafting job.", FilterMapper.Problem(empty with { AnyCategory = true }));
    }

    [Fact]
    public void ToCandidateFilter_carries_the_any_job_and_any_category_switches_and_defaults_them_off()
    {
        var plain = FilterMapper.ToCandidateFilter(new Dictionary<string, int>(), [], [], Available);
        Assert.False(plain.AnyJob);
        Assert.False(plain.AnyCategory);
        var any = FilterMapper.ToCandidateFilter(new Dictionary<string, int>(), [], [], Available, anyJob: true, anyCategory: true);
        Assert.True(any.AnyJob);
        Assert.True(any.AnyCategory);
    }
}
