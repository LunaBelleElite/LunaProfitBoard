using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class CraftAbilityTests
{
    private static PlayerCrafting Player(int alchemy = 90, uint[]? books = null, uint[]? learned = null) => new(
        new Dictionary<string, int> { ["Alchemy"] = alchemy, ["Cooking"] = 0 },
        (books ?? []).ToHashSet(),
        learned?.ToHashSet(),
        Version: 1);

    private static GameRecipe Recipe(uint id = 7, string job = "Alchemy", int level = 80, uint book = 0) =>
        new(id, 100, job, level, 0, book, book == 0 ? "" : "Master Alchemist I", false, 1, []);

    [Fact]
    public void A_job_the_player_has_no_level_for_is_unknown()
        => Assert.Equal(CraftBlock.JobUnknown, CraftAbility.Check(Player(), Recipe(job: "Smithing")));

    [Fact]
    public void A_level_below_the_recipe_blocks_it()
        => Assert.Equal(CraftBlock.LevelTooLow, CraftAbility.Check(Player(alchemy: 79), Recipe(level: 80)));

    [Fact]
    public void Level_zero_means_the_job_is_not_unlocked_and_blocks()
        => Assert.Equal(CraftBlock.LevelTooLow, CraftAbility.Check(Player(), Recipe(job: "Cooking", level: 1)));

    [Fact]
    public void An_unowned_book_blocks_after_the_level_test()
        => Assert.Equal(CraftBlock.BookNotOwned, CraftAbility.Check(Player(), Recipe(book: 3)));

    [Fact]
    public void An_owned_book_does_not_block()
        => Assert.Equal(CraftBlock.None, CraftAbility.Check(Player(books: [3]), Recipe(book: 3)));

    [Fact]
    public void A_recipe_missing_from_the_recipe_list_blocks()
        => Assert.Equal(CraftBlock.NotLearned, CraftAbility.Check(Player(learned: [8]), Recipe(id: 7)));

    [Fact]
    public void A_recipe_in_the_recipe_list_is_craftable()
        => Assert.True(CraftAbility.CanCraft(Player(learned: [7]), Recipe(id: 7)));

    [Fact]
    public void An_unread_recipe_list_skips_the_learned_test()
        => Assert.True(CraftAbility.CanCraft(Player(learned: null), Recipe(id: 7)));

    [Fact]
    public void A_board_row_is_checked_the_same_way()
    {
        var row = TestRows.Full() with { CraftJob = "Alchemy", Level = 80, RecipeId = 7, IsMasterBook = true, MasterBookId = 3 };
        Assert.Equal(CraftBlock.BookNotOwned, CraftAbility.Check(Player(), row));
    }

    // Pins the boundary: a level equal to the recipe's is enough (a `<=` slip would block every recipe at the player's own level).
    [Fact]
    public void A_level_equal_to_the_recipe_level_is_enough()
        => Assert.Equal(CraftBlock.None, CraftAbility.Check(Player(alchemy: 80), Recipe(level: 80)));

    // Null means "not read yet" and skips the test; an empty list is a real reading and blocks everything.
    [Fact]
    public void An_empty_recipe_list_blocks_every_recipe()
        => Assert.Equal(CraftBlock.NotLearned, CraftAbility.Check(Player(learned: []), Recipe(id: 7)));

    // The enum's documented order: level before book before recipe list. Each case fails every later test too.
    [Theory]
    [InlineData(79, CraftBlock.LevelTooLow)]
    [InlineData(80, CraftBlock.BookNotOwned)]
    public void Blocks_are_reported_in_order_level_then_book_then_recipe_list(int alchemy, CraftBlock expected)
        => Assert.Equal(expected, CraftAbility.Check(Player(alchemy: alchemy, learned: [8]), Recipe(id: 7, level: 80, book: 3)));

    [Theory]
    [InlineData(0u, true)]
    [InlineData(3u, true)]
    [InlineData(4u, false)]
    public void OwnsBook_is_true_for_no_book_or_an_owned_one(uint book, bool expected)
        => Assert.Equal(expected, CraftAbility.OwnsBook(Player(books: [3]), book));
}
