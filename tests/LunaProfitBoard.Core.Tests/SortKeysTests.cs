using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class SortKeysTests
{
    private static readonly SortKey ProfitDesc = new(BoardColumn.Profit, true);
    private static readonly SortKey NameAsc = new(BoardColumn.Name, false);
    private static readonly SortKey LevelDesc = new(BoardColumn.Level, true);

    // Parse and migration

    [Fact]
    public void An_old_file_with_no_list_migrates_to_one_key_from_the_old_fields()
    {
        Assert.Equal([new SortKey(BoardColumn.Margin, false)], SortKeys.Parse(null, "margin", false));
        Assert.Equal([new SortKey(BoardColumn.Margin, false)], SortKeys.Parse([], "Margin", false));
    }

    [Fact]
    public void An_old_column_name_that_no_longer_parses_falls_back_to_profit()
        => Assert.Equal([new SortKey(BoardColumn.Profit, true)], SortKeys.Parse([], "NoSuchColumn", true));

    [Fact]
    public void A_saved_list_wins_over_the_old_fields()
        => Assert.Equal([ProfitDesc, NameAsc], SortKeys.Parse(["Profit desc", "Name asc"], "Level", false));

    [Fact]
    public void Parse_ignores_case_and_extra_spaces()
        => Assert.Equal([ProfitDesc, NameAsc], SortKeys.Parse(["  profit   DESC ", "NAME asc"], "Level", false));

    [Theory]
    [InlineData("Bogus desc")]
    [InlineData("7 desc")]
    [InlineData("Profit sideways")]
    [InlineData("Profit")]
    [InlineData("Profit desc extra")]
    [InlineData("")]
    [InlineData(null)]
    public void Unusable_entries_are_dropped(string? bad)
        => Assert.Equal([NameAsc], SortKeys.Parse([bad, "Name asc"], "Level", true));

    [Fact]
    public void Only_unusable_entries_fall_back_to_the_old_fields()
        => Assert.Equal([LevelDesc], SortKeys.Parse(["Bogus desc"], "Level", true));

    [Fact]
    public void A_repeated_column_keeps_the_first_and_more_than_four_are_cut()
        => Assert.Equal(
            [ProfitDesc, NameAsc, LevelDesc, new SortKey(BoardColumn.Job, false)],
            SortKeys.Parse(["Profit desc", "Profit asc", "Name asc", "Level desc", "Job asc", "Cost desc"], "Level", false));

    [Fact]
    public void Format_round_trips_through_parse()
    {
        SortKey[] keys = [ProfitDesc, NameAsc, LevelDesc];
        Assert.Equal(["Profit desc", "Name asc", "Level desc"], SortKeys.Format(keys));
        Assert.Equal(keys, SortKeys.Parse(SortKeys.Format(keys), "Cost", false));
    }

    [Fact]
    public void A_profit_per_day_sort_reads_and_saves_by_name()
    {
        SortKey[] keys = [new(BoardColumn.ProfitPerDay, true)];
        Assert.Equal(keys, SortKeys.Parse(["ProfitPerDay desc"], "Level", false));
        Assert.Equal(["ProfitPerDay desc"], SortKeys.Format(keys));
        Assert.True(SortKeys.DefaultDescending(BoardColumn.ProfitPerDay));
    }

    // Header click (owner ruling D9, 2026-12-08: a click on the main column's header only flips its direction and keeps
    // the then-by levels; a click on any other header sets it alone and clears them)

    [Fact]
    public void A_header_click_on_another_column_sets_it_alone_and_clears_the_then_by_levels()
        => Assert.Equal([new SortKey(BoardColumn.Cost, false)], SortKeys.FromHeader([ProfitDesc, NameAsc], BoardColumn.Cost, false));

    [Fact]
    public void A_header_click_on_a_then_by_column_also_sets_it_alone()
        => Assert.Equal([new SortKey(BoardColumn.Name, true)], SortKeys.FromHeader([ProfitDesc, NameAsc], BoardColumn.Name, true));

    [Fact]
    public void A_header_click_on_the_main_column_flips_its_direction_and_keeps_the_then_by_levels()
        => Assert.Equal([new SortKey(BoardColumn.Profit, false), NameAsc, LevelDesc],
            SortKeys.FromHeader([ProfitDesc, NameAsc, LevelDesc], BoardColumn.Profit, false));

    [Fact]
    public void A_header_spec_that_matches_the_main_sort_changes_nothing()
    {
        IReadOnlyList<SortKey> current = [ProfitDesc, NameAsc];
        Assert.Same(current, SortKeys.FromHeader(current, BoardColumn.Profit, true));
    }

    // Level editing (owner ruling ND-1: the plan's default)

    [Fact]
    public void Choices_leave_out_columns_used_at_earlier_levels_only()
    {
        IReadOnlyList<SortKey> current = [ProfitDesc, NameAsc, LevelDesc];
        var at1 = SortKeys.Choices(current, 1);
        Assert.DoesNotContain(BoardColumn.Profit, at1);
        Assert.Contains(BoardColumn.Name, at1);
        Assert.Contains(BoardColumn.Level, at1);
        Assert.Equal(Enum.GetValues<BoardColumn>().Length, SortKeys.Choices(current, 0).Count);
        var at3 = SortKeys.Choices(current, 3);
        Assert.Equal(Enum.GetValues<BoardColumn>().Length - 3, at3.Count);
        Assert.DoesNotContain(BoardColumn.Level, at3);
    }

    [Fact]
    public void Choosing_a_column_at_the_first_empty_level_appends_it_with_its_default_direction()
    {
        Assert.Equal([ProfitDesc, NameAsc], SortKeys.Set([ProfitDesc], 1, BoardColumn.Name));
        Assert.Equal([ProfitDesc, new SortKey(BoardColumn.Cost, true)], SortKeys.Set([ProfitDesc], 1, BoardColumn.Cost));
    }

    [Fact]
    public void Choosing_a_new_column_at_a_used_level_replaces_it_with_its_default_direction()
        => Assert.Equal([ProfitDesc, new SortKey(BoardColumn.Job, false), LevelDesc],
            SortKeys.Set([ProfitDesc, new SortKey(BoardColumn.Cost, false), LevelDesc], 1, BoardColumn.Job));

    [Fact]
    public void Choosing_at_an_earlier_level_a_column_used_later_removes_it_from_the_later_level()
        => Assert.Equal([ProfitDesc, LevelDesc], SortKeys.Set([ProfitDesc, NameAsc, LevelDesc], 1, BoardColumn.Level));

    [Fact]
    public void Changing_the_main_column_drops_it_from_the_then_by_levels()
        => Assert.Equal([NameAsc, LevelDesc], SortKeys.Set([ProfitDesc, NameAsc, LevelDesc], 0, BoardColumn.Name));

    [Fact]
    public void A_column_used_at_an_earlier_level_is_refused()
    {
        IReadOnlyList<SortKey> current = [ProfitDesc, NameAsc];
        Assert.Same(current, SortKeys.Set(current, 1, BoardColumn.Profit));
    }

    [Fact]
    public void Levels_past_the_first_empty_one_or_past_four_are_refused()
    {
        IReadOnlyList<SortKey> one = [ProfitDesc];
        Assert.Same(one, SortKeys.Set(one, 2, BoardColumn.Name));
        Assert.Same(one, SortKeys.Set(one, -1, BoardColumn.Name));
        IReadOnlyList<SortKey> four = [ProfitDesc, NameAsc, LevelDesc, new(BoardColumn.Cost, true)];
        Assert.Same(four, SortKeys.Set(four, 4, BoardColumn.Job));
    }

    [Fact]
    public void None_removes_a_then_by_level_and_moves_later_ones_up()
        => Assert.Equal([ProfitDesc, LevelDesc], SortKeys.Set([ProfitDesc, NameAsc, LevelDesc], 1, null));

    [Fact]
    public void None_at_an_empty_level_changes_nothing()
    {
        IReadOnlyList<SortKey> current = [ProfitDesc, NameAsc];
        Assert.Same(current, SortKeys.Set(current, 2, null));
    }

    [Fact]
    public void None_is_refused_for_the_main_sort()
    {
        IReadOnlyList<SortKey> current = [ProfitDesc, NameAsc];
        Assert.Same(current, SortKeys.Set(current, 0, null));
    }

    [Fact]
    public void Choosing_the_column_already_at_that_level_changes_nothing()
    {
        IReadOnlyList<SortKey> current = [ProfitDesc, new SortKey(BoardColumn.Name, true)];
        Assert.Same(current, SortKeys.Set(current, 1, BoardColumn.Name));
    }

    // Direction

    [Fact]
    public void Toggle_flips_only_that_level()
        => Assert.Equal([ProfitDesc, new SortKey(BoardColumn.Name, true)], SortKeys.ToggleDirection([ProfitDesc, NameAsc], 1));

    [Fact]
    public void Toggle_out_of_range_changes_nothing()
    {
        IReadOnlyList<SortKey> current = [ProfitDesc];
        Assert.Same(current, SortKeys.ToggleDirection(current, 1));
        Assert.Same(current, SortKeys.ToggleDirection(current, -1));
    }

    [Fact]
    public void Text_columns_default_to_a_to_z_and_the_rest_to_highest_first()
    {
        Assert.False(SortKeys.DefaultDescending(BoardColumn.Name));
        Assert.False(SortKeys.DefaultDescending(BoardColumn.Job));
        Assert.True(SortKeys.DefaultDescending(BoardColumn.Profit));
        Assert.True(SortKeys.DefaultDescending(BoardColumn.DataAge));
    }

    // Sort row width: four combos share what is left after the labels, four arrows and eleven gaps, so the row fits the
    // window's 720 px minimum width (owner ruling, 2026-12-08); a cut-off combo preview is acceptable.

    [Fact]
    public void Combo_width_shares_what_the_labels_arrows_and_gaps_leave()
    {
        // 700 available; fixed = 45 + 3 * 45 + 4 * 23 + 11 * 8 = 360; (700 - 360) / 4 = 85.
        Assert.Equal(85f, SortKeys.ComboWidth(700f, 45f, 45f, 23f, 8f, 140f));
    }

    [Fact]
    public void Combo_width_stops_at_the_maximum_in_a_wide_window()
        => Assert.Equal(140f, SortKeys.ComboWidth(2000f, 45f, 45f, 23f, 8f, 140f));

    [Fact]
    public void Combo_width_never_drops_below_one_pixel()
        => Assert.Equal(1f, SortKeys.ComboWidth(100f, 45f, 45f, 23f, 8f, 140f));

    // QA, 2026-12-08: the test above uses the same width for both labels, so swapping which label counts once and which
    // three times left every test green. Here they differ: one "Sort by" (50) and three "then by" (40).
    [Fact]
    public void Combo_width_counts_one_sort_by_label_and_three_then_by_labels()
    {
        // fixed = 50 + 3 * 40 + 4 * 20 + 11 * 7 = 327; (700 - 327) / 4 = 93.25. Swapped labels would give 90.75.
        Assert.Equal(93.25f, SortKeys.ComboWidth(700f, 50f, 40f, 20f, 7f, 140f));
    }

    // QA, 2026-12-08: Math.Clamp throws when its minimum is above its maximum, so a maximum below one pixel must not reach it
    // unguarded (140 * a very small scale).
    [Fact]
    public void Combo_width_with_a_maximum_below_one_pixel_gives_one_and_does_not_throw()
        => Assert.Equal(1f, SortKeys.ComboWidth(700f, 50f, 40f, 20f, 7f, 0.5f));
}
