using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>The window's search controls: filter and request building, the dropdown list, the add/remove menu, gating and the top-N cut.</summary>
public class SearchBuilderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly WorldInfo Home = new(77, "Midgardsormr", "Aether", true);

    private static readonly FilterOptions Options = new(
        [new JobOption("Blacksmith", 100), new JobOption("Culinarian", 90)],
        [new CategoryOption(5, "Meals"), new CategoryOption(6, "Medicine"), new CategoryOption(9, "Tables")]);

    private static CandidateFilter Filter(SearchControls c) => SearchBuilder.ToFilter(c, Options);

    // ---- the filter ----

    [Fact]
    public void Defaults_search_every_job_and_category_with_no_other_restriction()
    {
        var f = Filter(new SearchControls());

        Assert.True(f.AnyJob);
        Assert.True(f.AnyCategory);
        Assert.Null(f.MinRecipeLevel);
        Assert.Null(f.MaxRecipeLevel);
        Assert.False(f.HideMasterBook);
        Assert.False(f.HideExpert);
        Assert.Null(f.NameContains);
    }

    [Fact]
    public void A_chosen_job_searches_that_job_at_its_highest_level()
    {
        var f = Filter(new SearchControls(JobName: "Culinarian"));

        Assert.False(f.AnyJob);
        var only = Assert.Single(f.MaxLevelByJob);
        Assert.Equal("Culinarian", only.Key);
        Assert.Equal(90, only.Value);
    }

    [Fact]
    public void A_job_the_game_data_does_not_offer_counts_as_any_job()
    {
        var f = Filter(new SearchControls(JobName: "Botanist"));

        Assert.True(f.AnyJob);
        Assert.Empty(f.MaxLevelByJob);
    }

    [Fact]
    public void A_chosen_category_searches_only_that_category()
    {
        var f = Filter(new SearchControls(CategoryKey: "cat:6"));

        Assert.False(f.AnyCategory);
        Assert.Equal(new uint[] { 6 }, f.SearchCategoryIds.ToArray());
    }

    [Fact]
    public void A_category_the_game_data_does_not_offer_counts_as_any_category()
    {
        var f = Filter(new SearchControls(CategoryKey: "cat:999"));

        Assert.True(f.AnyCategory);
        Assert.Empty(f.SearchCategoryIds);
    }

    [Fact]
    public void A_preset_searches_the_categories_whose_names_it_lists()
    {
        var f = Filter(new SearchControls(CategoryKey: "preset:Food"));

        Assert.False(f.AnyCategory);
        Assert.Equal(new uint[] { 5 }, f.SearchCategoryIds.ToArray());
    }

    [Fact]
    public void A_preset_that_matches_no_category_searches_nothing_rather_than_everything()
    {
        var f = Filter(new SearchControls(CategoryKey: "preset:Glamour"));

        Assert.False(f.AnyCategory);
        Assert.Empty(f.SearchCategoryIds);
    }

    [Theory]
    [InlineData("preset:Nonsense")]
    [InlineData("cat:abc")]
    [InlineData("")]
    [InlineData("whatever")]
    public void An_unreadable_category_key_counts_as_any_category(string key)
    {
        Assert.True(Filter(new SearchControls(CategoryKey: key)).AnyCategory);
    }

    [Fact]
    public void The_level_range_applies_only_while_the_filter_is_added()
    {
        var on = Filter(new SearchControls(LevelRangeOn: true, MinLevel: 20, MaxLevel: 60));
        var off = Filter(new SearchControls(LevelRangeOn: false, MinLevel: 20, MaxLevel: 60));

        Assert.Equal(20, on.MinRecipeLevel);
        Assert.Equal(60, on.MaxRecipeLevel);
        Assert.Null(off.MinRecipeLevel);
        Assert.Null(off.MaxRecipeLevel);
    }

    [Fact]
    public void A_maximum_below_the_minimum_is_raised_to_the_minimum()
    {
        var f = Filter(new SearchControls(LevelRangeOn: true, MinLevel: 50, MaxLevel: 10));

        Assert.Equal(50, f.MinRecipeLevel);
        Assert.Equal(50, f.MaxRecipeLevel);
    }

    [Fact]
    public void Level_limits_are_kept_between_1_and_999()
    {
        var f = Filter(new SearchControls(LevelRangeOn: true, MinLevel: -4, MaxLevel: 5000));

        Assert.Equal(1, f.MinRecipeLevel);
        Assert.Equal(999, f.MaxRecipeLevel);
    }

    [Fact]
    public void The_name_filter_is_trimmed_and_applies_only_when_added_and_not_blank()
    {
        Assert.Equal("ingot", Filter(new SearchControls(NameOn: true, NameContains: "  ingot ")).NameContains);
        Assert.Null(Filter(new SearchControls(NameOn: true, NameContains: "   ")).NameContains);
        Assert.Null(Filter(new SearchControls(NameOn: false, NameContains: "ingot")).NameContains);
    }

    [Fact]
    public void The_hide_filters_reach_the_candidate_filter_independently()
    {
        var book = Filter(new SearchControls(HideMasterBook: true));
        var expert = Filter(new SearchControls(HideExpert: true));

        Assert.True(book.HideMasterBook);
        Assert.False(book.HideExpert);
        Assert.True(expert.HideExpert);
        Assert.False(expert.HideMasterBook);
    }

    // ---- the request ----

    [Fact]
    public void The_request_carries_the_world_the_time_and_the_given_cap()
    {
        var r = SearchBuilder.ToRequest(new SearchControls(), Options, Home, Now, fetchCap: 100);

        Assert.Equal("Midgardsormr", r.WorldName);
        Assert.Equal(77u, r.HomeWorldId);
        Assert.Equal(Now, r.Now);
        Assert.Equal(100, r.FetchCap);
        Assert.False(r.ForceRefresh);
    }

    [Fact]
    public void Fetch_all_removes_the_cap_and_force_refresh_follows_the_control()
    {
        var all = SearchBuilder.ToRequest(new SearchControls(ForceRefresh: true), Options, Home, Now, fetchCap: 100, fetchAll: true);
        var capped = SearchBuilder.ToRequest(new SearchControls(ForceRefresh: true), Options, Home, Now, fetchCap: 40);

        Assert.Equal(RefreshRequest.FetchAll, all.FetchCap);
        Assert.True(all.ForceRefresh);
        Assert.Equal(40, capped.FetchCap);
    }

    [Fact]
    public void The_request_filter_is_the_filter_the_controls_describe()
    {
        var c = new SearchControls(JobName: "Blacksmith", CategoryKey: "cat:9", HideExpert: true);

        var r = SearchBuilder.ToRequest(c, Options, Home, Now, 100);

        Assert.False(r.Filter.AnyJob);
        Assert.Equal(new uint[] { 9 }, r.Filter.SearchCategoryIds.ToArray());
        Assert.True(r.Filter.HideExpert);
    }

    // ---- normalising and the dropdown list ----

    [Theory]
    [InlineData(10, 10)]
    [InlineData(30, 30)]
    [InlineData(50, 50)]
    [InlineData(100, 100)]
    [InlineData(7, 30)]
    [InlineData(0, 30)]
    [InlineData(-5, 30)]
    public void Show_top_is_one_of_the_offered_counts_else_the_default(int saved, int expected)
    {
        Assert.Equal(expected, SearchBuilder.Normalize(new SearchControls(ShowTop: saved)).ShowTop);
        Assert.Equal(new[] { 10, 30, 50, 100 }, SearchBuilder.ShowTopChoices.ToArray());
    }

    [Fact]
    public void Normalizing_turns_missing_text_into_empty_text_and_keeps_good_values()
    {
        var n = SearchBuilder.Normalize(new SearchControls(CategoryKey: null!, JobName: null!, NameContains: null!));

        Assert.Equal("any", n.CategoryKey);
        Assert.Equal("", n.JobName);
        Assert.Equal("", n.NameContains);

        var keep = new SearchControls(CategoryKey: "cat:6", JobName: "Blacksmith", ShowTop: 50, NameOn: true, NameContains: "x");
        Assert.Equal(keep, SearchBuilder.Normalize(keep));
    }

    [Fact]
    public void The_category_dropdown_lists_any_then_the_four_presets_then_every_category_by_name()
    {
        var choices = SearchBuilder.CategoryChoices(Options.Categories);

        Assert.Equal(
            new[] { "any", "preset:Glamour", "preset:Potions", "preset:Food", "preset:Housing", "cat:5", "cat:6", "cat:9" },
            choices.Select(c => c.Key).ToArray());
        Assert.Equal("Any category", choices[0].Label);
        Assert.Equal("Meals", choices[5].Label);
        Assert.Equal("Tables", choices[7].Label);
    }

    [Fact]
    public void A_preset_that_matches_no_category_says_so_in_its_label()
    {
        var choices = SearchBuilder.CategoryChoices(Options.Categories).ToDictionary(c => c.Key);

        Assert.Equal("Food", choices["preset:Food"].Label);
        Assert.Equal("Potions", choices["preset:Potions"].Label);
        Assert.Equal("Glamour (no matching categories)", choices["preset:Glamour"].Label);
    }

    [Fact]
    public void The_dropdown_finds_the_saved_choice_or_falls_back_to_any_category()
    {
        var choices = SearchBuilder.CategoryChoices(Options.Categories);

        Assert.Equal("cat:6", SearchBuilder.CategoryFor("cat:6", choices).Key);
        Assert.Equal("preset:Food", SearchBuilder.CategoryFor("preset:Food", choices).Key);
        Assert.Equal("any", SearchBuilder.CategoryFor("cat:404", choices).Key);
        Assert.Equal("any", SearchBuilder.CategoryFor("", choices).Key);
    }

    // ---- the add-filter menu ----

    public static TheoryData<OptionalFilter> AllFilters => new(Enum.GetValues<OptionalFilter>());

    [Theory]
    [MemberData(nameof(AllFilters))]
    public void Adding_a_filter_makes_it_active_and_removing_it_makes_it_inactive(OptionalFilter kind)
    {
        var start = new SearchControls();
        Assert.False(SearchBuilder.IsActive(start, kind));

        var added = SearchBuilder.Add(start, kind);
        Assert.True(SearchBuilder.IsActive(added, kind));
        foreach (var other in Enum.GetValues<OptionalFilter>().Where(o => o != kind))
            Assert.False(SearchBuilder.IsActive(added, other));

        Assert.False(SearchBuilder.IsActive(SearchBuilder.Remove(added, kind), kind));
    }

    [Fact]
    public void Adding_a_filter_leaves_the_main_row_alone()
    {
        var start = new SearchControls(CategoryKey: "cat:6", JobName: "Blacksmith", ShowTop: 50);

        foreach (var kind in Enum.GetValues<OptionalFilter>())
        {
            var added = SearchBuilder.Add(start, kind);
            Assert.Equal("cat:6", added.CategoryKey);
            Assert.Equal("Blacksmith", added.JobName);
            Assert.Equal(50, added.ShowTop);
        }
    }

    [Fact]
    public void Removing_the_level_range_or_the_name_clears_what_was_typed()
    {
        var c = new SearchControls(LevelRangeOn: true, MinLevel: 40, MaxLevel: 70, NameOn: true, NameContains: "ingot");

        var noLevel = SearchBuilder.Remove(c, OptionalFilter.LevelRange);
        var noName = SearchBuilder.Remove(c, OptionalFilter.NameContains);

        Assert.Equal(1, noLevel.MinLevel);
        Assert.Equal(100, noLevel.MaxLevel);
        Assert.True(noLevel.NameOn);
        Assert.Equal("", noName.NameContains);
        Assert.True(noName.LevelRangeOn);
    }

    [Fact]
    public void Removing_one_filter_keeps_the_others()
    {
        var c = new SearchControls(HideMasterBook: true, HideExpert: true, ForceRefresh: true);

        var r = SearchBuilder.Remove(c, OptionalFilter.HideExpert);

        Assert.True(r.HideMasterBook);
        Assert.False(r.HideExpert);
        Assert.True(r.ForceRefresh);
    }

    [Fact]
    public void Adding_the_level_range_again_does_not_overwrite_a_range_already_set()
    {
        var c = new SearchControls(LevelRangeOn: true, MinLevel: 40, MaxLevel: 70);

        var again = SearchBuilder.Add(c, OptionalFilter.LevelRange);

        Assert.Equal(40, again.MinLevel);
        Assert.Equal(70, again.MaxLevel);
    }

    // ---- gating ----

    [Fact]
    public void Searching_needs_a_home_world_first_and_then_the_loaded_lists()
    {
        Assert.Equal("Log in to a character: the board needs your home world.", SearchBuilder.Problem(null, true));
        Assert.Equal("Log in to a character: the board needs your home world.", SearchBuilder.Problem(null, false));
        Assert.Equal("Waiting for the job and category lists.", SearchBuilder.Problem(Home, false));
        Assert.Null(SearchBuilder.Problem(Home, true));
    }

    private static SearchSummary Summary(int matching, int priced = 0) => new(matching, priced, 0, 0, 0, 0, 0, 0);

    [Fact]
    public void The_button_is_blocked_by_a_problem_or_by_nothing_matching_but_not_by_a_summary_still_counting()
    {
        Assert.False(SearchBuilder.CanSearch("Log in", Summary(5, 5)));
        Assert.False(SearchBuilder.CanSearch(null, Summary(0)));
        Assert.True(SearchBuilder.CanSearch(null, Summary(5, 5)));
        Assert.True(SearchBuilder.CanSearch(null, null));
    }

    // ---- the results cut ----

    private static BoardRow Row(uint id, decimal? profit, bool book = false, bool expert = false)
        => TestRows.Full(id, "Item" + id) with { RecipeId = id, Profit = profit, IsMasterBook = book, IsExpert = expert };

    [Fact]
    public void The_view_keeps_the_best_rows_by_the_chosen_sort_and_reports_the_total()
    {
        var rows = Enumerable.Range(1, 15).Select(i => Row((uint)i, i * 10m)).ToList();

        var view = SearchBuilder.View(rows, new SearchControls(ShowTop: 10), BoardColumn.Profit, ascending: false);

        Assert.Equal(15, view.Total);
        Assert.Equal(10, view.Rows.Count);
        Assert.Equal(15u, view.Rows[0].ItemId);
        Assert.Equal(6u, view.Rows[9].ItemId);
    }

    [Fact]
    public void The_view_cut_follows_the_sort_direction()
    {
        var rows = Enumerable.Range(1, 15).Select(i => Row((uint)i, i * 10m)).ToList();

        var view = SearchBuilder.View(rows, new SearchControls(ShowTop: 10), BoardColumn.Profit, ascending: true);

        Assert.Equal(10, view.Rows.Count);
        Assert.Equal(1u, view.Rows[0].ItemId);
        Assert.Equal(10u, view.Rows[9].ItemId);
    }

    [Fact]
    public void The_view_drops_hidden_kinds_before_cutting_and_counts_the_total_after_dropping()
    {
        var rows = new[]
        {
            Row(1, 900m, book: true), Row(2, 800m, expert: true), Row(3, 700m), Row(4, 600m), Row(5, 500m),
        };

        var view = SearchBuilder.View(rows, new SearchControls(ShowTop: 10, HideMasterBook: true, HideExpert: true), BoardColumn.Profit, false);

        Assert.Equal(3, view.Total);
        Assert.Equal(new uint[] { 3, 4, 5 }, view.Rows.Select(r => r.ItemId).ToArray());
    }

    [Fact]
    public void A_kind_is_only_hidden_when_its_filter_has_been_added()
    {
        var rows = new[] { Row(1, 900m, book: true), Row(2, 800m, expert: true) };

        var view = SearchBuilder.View(rows, new SearchControls(), BoardColumn.Profit, false);

        Assert.Equal(2, view.Total);
        Assert.Equal(2, view.Rows.Count);
    }

    [Fact]
    public void The_view_of_nothing_is_empty()
    {
        var view = SearchBuilder.View([], new SearchControls(), BoardColumn.Profit, false);

        Assert.Equal(0, view.Total);
        Assert.Empty(view.Rows);
    }

    // ---- player unlocks ----

    private static PlayerCrafting Crafter(uint[]? learned = null) => new(
        new Dictionary<string, int>(), new HashSet<uint> { 3 }, learned?.ToHashSet(), 7);

    [Theory]
    [InlineData(OptionalFilter.HideBookNotOwned)]
    [InlineData(OptionalFilter.OnlyCanCraft)]
    public void New_filters_add_and_remove(OptionalFilter kind)
    {
        var added = SearchBuilder.Add(new SearchControls(), kind);
        Assert.True(SearchBuilder.IsActive(added, kind));
        Assert.False(SearchBuilder.IsActive(SearchBuilder.Remove(added, kind), kind));
    }

    [Fact]
    public void ToFilter_passes_the_player_and_both_switches()
    {
        var player = Crafter();
        var f = SearchBuilder.ToFilter(new SearchControls(HideBookNotOwned: true, OnlyCanCraft: true), Options, player);
        Assert.Same(player, f.Player);
        Assert.True(f.HideBookNotOwned);
        Assert.True(f.OnlyCanCraft);
    }

    [Fact]
    public void ToFilter_without_a_player_leaves_it_null() => Assert.Null(SearchBuilder.ToFilter(new SearchControls(), Options).Player);

    [Fact]
    public void ToRequest_passes_the_player_to_the_filter()
    {
        var player = Crafter();
        var r = SearchBuilder.ToRequest(new SearchControls(OnlyCanCraft: true), Options, Home, Now, 100, player: player);
        Assert.Same(player, r.Filter.Player);
        Assert.True(r.Filter.OnlyCanCraft);
    }

    [Fact]
    public void A_can_craft_search_waits_for_the_recipe_list()
    {
        var c = new SearchControls(OnlyCanCraft: true);
        Assert.Equal("Reading this character's recipe list. Try again in a moment.", SearchBuilder.Problem(Home, true, c, Crafter(learned: null)));
        Assert.Null(SearchBuilder.Problem(Home, true, c, Crafter(learned: [1])));
        Assert.Null(SearchBuilder.Problem(Home, true, new SearchControls(), Crafter(learned: null)));
    }

    // OI-13 (2026-12-07): with no reading at all (logged out, or the adapter faulted) the can-craft filter has no effect
    // (owner rule N8), so the search must not wait for a recipe list that will never arrive.
    [Fact]
    public void A_can_craft_search_without_a_player_reading_does_not_wait() =>
        Assert.Null(SearchBuilder.Problem(Home, true, new SearchControls(OnlyCanCraft: true), null));

    [Fact]
    public void The_login_problem_still_comes_first() =>
        Assert.Equal("Log in to a character: the board needs your home world.", SearchBuilder.Problem(null, true, new SearchControls(OnlyCanCraft: true), null));

    [Fact]
    public void The_options_problem_comes_before_the_recipe_list() =>
        Assert.Equal("Waiting for the job and category lists.", SearchBuilder.Problem(Home, false, new SearchControls(OnlyCanCraft: true), Crafter(learned: null)));

    [Fact]
    public void View_hides_unowned_books_when_given_a_player()
    {
        var owned = TestRows.Full(7) with { IsMasterBook = true, MasterBookId = 3 };
        var unowned = TestRows.Full(8) with { IsMasterBook = true, MasterBookId = 4 };
        var view = SearchBuilder.View([owned, unowned], new SearchControls(HideBookNotOwned: true), BoardColumn.Profit, false, Crafter());
        Assert.Equal([7u], view.Rows.Select(r => r.ItemId).ToArray());
        Assert.Equal(1, view.Total);
    }

    // ---- the minimum filters ----

    [Theory]
    [InlineData(double.NaN, 1.0)]
    [InlineData(double.PositiveInfinity, 1.0)]
    [InlineData(double.NegativeInfinity, 1.0)]
    [InlineData(-5.0, 0.0)]
    [InlineData(5000.0, 1000.0)]
    [InlineData(2.25, 2.3)]
    [InlineData(2.15, 2.2)]
    [InlineData(0.0, 0.0)]
    public void Normalizing_repairs_the_sales_minimum(double saved, double expected)
        => Assert.Equal(expected, SearchBuilder.Normalize(new SearchControls(MinSalesPerDay: saved)).MinSalesPerDay);

    [Theory]
    [InlineData(double.NaN, 10.0)]
    [InlineData(double.PositiveInfinity, 10.0)]
    [InlineData(-5.0, 0.0)]
    [InlineData(5000.0, 100.0)]
    [InlineData(2.25, 2.3)]
    public void Normalizing_repairs_the_margin_minimum(double saved, double expected)
        => Assert.Equal(expected, SearchBuilder.Normalize(new SearchControls(MinMarginPercent: saved)).MinMarginPercent);

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(2500, 2500)]
    [InlineData(int.MaxValue, 999_999_999)]
    public void Normalizing_keeps_the_profit_minimum_in_range(int saved, int expected)
        => Assert.Equal(expected, SearchBuilder.Normalize(new SearchControls(MinProfit: saved)).MinProfit);

    [Fact]
    public void Removing_a_minimum_filter_puts_its_default_back()
    {
        var c = new SearchControls(MinSalesOn: true, MinSalesPerDay: 4, MinProfitOn: true, MinProfit: 50, MinMarginOn: true, MinMarginPercent: 33);

        var noSales = SearchBuilder.Remove(c, OptionalFilter.MinSalesPerDay);
        var noProfit = SearchBuilder.Remove(c, OptionalFilter.MinProfit);
        var noMargin = SearchBuilder.Remove(c, OptionalFilter.MinMargin);

        Assert.Equal(c with { MinSalesOn = false, MinSalesPerDay = 1.0 }, noSales);
        Assert.Equal(c with { MinProfitOn = false, MinProfit = 1000 }, noProfit);
        Assert.Equal(c with { MinMarginOn = false, MinMarginPercent = 10.0 }, noMargin);
    }

    [Fact]
    public void Adding_a_minimum_filter_keeps_a_value_already_set()
    {
        var c = new SearchControls(MinSalesPerDay: 4, MinProfit: 50, MinMarginPercent: 33);

        foreach (var kind in new[] { OptionalFilter.MinSalesPerDay, OptionalFilter.MinProfit, OptionalFilter.MinMargin })
            c = SearchBuilder.Add(c, kind);

        Assert.Equal(new SearchControls(MinSalesOn: true, MinSalesPerDay: 4, MinProfitOn: true, MinProfit: 50, MinMarginOn: true, MinMarginPercent: 33), c);
    }

    [Fact]
    public void The_request_carries_the_sales_minimum_only_while_the_filter_is_added()
    {
        Assert.Null(SearchBuilder.ToRequest(new SearchControls(MinSalesPerDay: 4), Options, Home, Now, 100).MinSalesPerDay);
        Assert.Equal(4.0, SearchBuilder.ToRequest(new SearchControls(MinSalesOn: true, MinSalesPerDay: 4), Options, Home, Now, 100).MinSalesPerDay);
        Assert.Equal(1000.0, SearchBuilder.ToRequest(new SearchControls(MinSalesOn: true, MinSalesPerDay: 5000), Options, Home, Now, 100).MinSalesPerDay);
    }

    // Unfiltered, the two best rows are 1 and 2; row 1 sells too little, so the cut must take 2 and 3.
    private static readonly BoardRow[] CutRows =
    [
        Row(1, 900m) with { HomeSalesPerDay = 0.2 },
        Row(2, 800m) with { HomeSalesPerDay = 3 },
        Row(3, 700m) with { HomeSalesPerDay = 3 },
        Row(4, 600m) with { HomeSalesPerDay = 3 },
    ];

    [Fact]
    public void The_view_applies_the_minimums_before_the_cut()
    {
        var view = SearchBuilder.View(CutRows, new SearchControls(ShowTop: 2, MinSalesOn: true, MinSalesPerDay: 1), BoardColumn.Profit, false);

        Assert.Equal(new uint[] { 2, 3 }, view.Rows.Select(r => r.ItemId).ToArray());
        Assert.Equal(3, view.Total);
    }

    [Fact]
    public void The_multi_key_view_applies_the_minimums_before_the_cut()
    {
        var view = SearchBuilder.View(CutRows, new SearchControls(ShowTop: 2, MinSalesOn: true, MinSalesPerDay: 1), [new SortKey(BoardColumn.Profit, Descending: true)]);

        Assert.Equal(new uint[] { 2, 3 }, view.Rows.Select(r => r.ItemId).ToArray());
        Assert.Equal(3, view.Total);
    }
}
