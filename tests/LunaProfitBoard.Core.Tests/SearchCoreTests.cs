using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>Job-optional search: selection, the fetch cap, the pre-search summary, price reuse and the market cache.</summary>
public class SearchCoreTests
{
    private const string Cul = "Culinarian";
    private const string Bsm = "Blacksmith";
    private const string World = "TestWorld";
    private static readonly DateTimeOffset T0 = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    private sealed class FakeGame(IReadOnlyList<GameRecipe> recipes, IReadOnlyList<GameItem> items) : IGameData
    {
        public IReadOnlyList<GameRecipe> GetRecipes() => recipes;
        public GameItem? GetItem(uint itemId) => items.FirstOrDefault(i => i.Id == itemId);
        public uint? FindItemId(string name) => items.FirstOrDefault(i => i.Name == name)?.Id;
    }

    private sealed class FakeClient : IAggregatedClient
    {
        public readonly List<IReadOnlyList<uint>> Calls = [];
        public readonly HashSet<uint> FailIds = [];

        public Task<AggregatedResponse> GetAsync(IReadOnlyList<uint> itemIds, string scope, uint homeWorldId, IProgress<FetchProgress>? progress, CancellationToken ct)
        {
            Calls.Add(itemIds.ToList());
            var ok = itemIds.Where(i => !FailIds.Contains(i)).Select(i => M(i)).ToList();
            return Task.FromResult(new AggregatedResponse(ok, itemIds.Where(FailIds.Contains).ToList()));
        }
    }

    private sealed class FakeStore : IHistoryStore
    {
        public string? Text;
        public string? Read() => Text;
        public void Write(string json) => Text = json;
    }

    private static ItemMarket M(uint id) =>
        new(id, new QualityMarket(new ScopedLong(100, 90), new ScopedDouble(95, null), new ScopedDouble(5, 9)), QualityMarket.Empty, T0 - TimeSpan.FromHours(1));

    private static GameItem Item(uint id, uint cat = 10, bool untradable = false, string? name = null) =>
        new(id, name ?? "Item" + id, cat, "Cat" + cat, 0, "Ui", false, untradable);

    private static GameRecipe Recipe(uint id, uint result, string job, int level, uint book = 0, bool expert = false,
        params (uint item, int amount)[] ingredients) =>
        new(id, result, job, level, 0, book, book == 0 ? "" : "Book", expert, 1,
            ingredients.Select(i => new GameIngredient(i.item, i.amount)).ToList());

    private static CandidateFilter Any(string? name = null, int? min = null, int? max = null, bool book = false, bool expert = false) =>
        new(new Dictionary<string, int>(), new HashSet<uint>(), AnyJob: true, AnyCategory: true,
            MinRecipeLevel: min, MaxRecipeLevel: max, HideMasterBook: book, HideExpert: expert, NameContains: name);

    private static uint[] RootIds(CandidateSet s) => s.RootRecipes.Select(r => r.Id).ToArray();

    // ---- selection without a job ----

    [Fact]
    public void Any_job_and_any_category_selects_every_craftable_tradable_item_at_any_level()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 90), Recipe(2, 102, Bsm, 5), Recipe(3, 103, Bsm, 5), Recipe(4, 104, Bsm, 5)],
            [Item(101, 10), Item(102, 77), Item(103, 10, untradable: true), Item(104, 0)]);
        var set = CandidateSelector.Select(game, Any());
        Assert.Equal([1u, 2u], RootIds(set));          // 103 untradable, 104 has no market category
        Assert.Equal(2, set.MatchingItemCount);
    }

    [Fact]
    public void Any_job_with_a_chosen_category_still_filters_by_category()
    {
        var game = new FakeGame([Recipe(1, 101, Cul, 5), Recipe(2, 102, Bsm, 5)], [Item(101, 10), Item(102, 20)]);
        var f = new CandidateFilter(new Dictionary<string, int>(), new HashSet<uint> { 20 }, AnyJob: true);
        Assert.Equal([2u], RootIds(CandidateSelector.Select(game, f)));
    }

    [Fact]
    public void One_job_with_any_category_filters_by_job_only()
    {
        var game = new FakeGame([Recipe(1, 101, Cul, 5), Recipe(2, 102, Bsm, 5)], [Item(101, 10), Item(102, 20)]);
        var f = new CandidateFilter(new Dictionary<string, int> { [Cul] = 50 }, new HashSet<uint>(), AnyCategory: true);
        Assert.Equal([1u], RootIds(CandidateSelector.Select(game, f)));
    }

    [Fact]
    public void Any_job_lets_sub_parts_be_crafted_by_any_job_at_any_level_so_their_ingredients_are_priced()
    {
        // 101 (Cul) needs 201; 201 is made by Bsm at level 99 from 301. With a Cul-50 filter 301 is not reached.
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 5, 0, false, (201, 1)), Recipe(2, 201, Bsm, 99, 0, false, (301, 1))],
            [Item(101), Item(201), Item(301)]);
        var any = CandidateSelector.Select(game, Any());
        Assert.Equal([101u, 201u, 301u], any.MarketItemIds.ToArray());   // 201 is also a root of recipe 2
        var one = CandidateSelector.Select(game, new CandidateFilter(new Dictionary<string, int> { [Cul] = 50 }, new HashSet<uint> { 10 }));
        Assert.Equal([101u, 201u], one.MarketItemIds.ToArray());
    }

    [Fact]
    public void SubRecipes_with_any_job_ignore_job_and_level()
    {
        var game = new FakeGame([Recipe(1, 201, Bsm, 99), Recipe(2, 201, Cul, 1)], [Item(201)]);
        Assert.Equal([1u, 2u], CandidateSelector.SubRecipes(game, Any(), 201).Select(r => r.Id).ToArray());
    }

    // ---- optional extra filters on the roots ----

    [Fact]
    public void Recipe_level_range_is_inclusive_and_applies_to_roots_only()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 9), Recipe(2, 102, Cul, 10), Recipe(3, 103, Cul, 20), Recipe(4, 104, Cul, 21),
             Recipe(5, 105, Cul, 50, 0, false, (201, 1)), Recipe(6, 201, Cul, 1)],
            [Item(101), Item(102), Item(103), Item(104), Item(105), Item(201)]);
        var set = CandidateSelector.Select(game, Any(min: 10, max: 20));
        Assert.Equal([2u, 3u], RootIds(set));
        // A root's sub-part is not level-filtered: recipe 6 (level 1) is far below the minimum but still makes ingredient 201.
        var deep = CandidateSelector.Select(game, Any(min: 50, max: 50));
        Assert.Equal([5u], RootIds(deep));
        Assert.Equal([105u, 201u], deep.MarketItemIds.ToArray());
    }

    [Fact]
    public void Hide_master_book_and_hide_expert_drop_those_roots_only()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 5), Recipe(2, 101, Cul, 6, book: 9), Recipe(3, 102, Cul, 5, expert: true), Recipe(4, 103, Cul, 5, book: 9)],
            [Item(101), Item(102), Item(103)]);
        Assert.Equal([1u, 2u, 3u, 4u], RootIds(CandidateSelector.Select(game, Any())));
        Assert.Equal([1u, 3u], RootIds(CandidateSelector.Select(game, Any(book: true))));
        Assert.Equal([1u, 2u, 4u], RootIds(CandidateSelector.Select(game, Any(expert: true))));
        Assert.Equal([1u], RootIds(CandidateSelector.Select(game, Any(book: true, expert: true))));
    }

    [Fact]
    public void Name_contains_ignores_case_and_a_blank_means_no_restriction()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 5), Recipe(2, 102, Cul, 5)],
            [Item(101, name: "Iron Ingot"), Item(102, name: "Mythril Ring")]);
        Assert.Equal([1u], RootIds(CandidateSelector.Select(game, Any(name: "iNGo"))));
        Assert.Equal([1u, 2u], RootIds(CandidateSelector.Select(game, Any(name: "  "))));
        Assert.Empty(CandidateSelector.Select(game, Any(name: "zzz")).RootRecipes);
    }

    // ---- the fetch cap ----

    private static FakeGame Levels() => new(
        [Recipe(1, 101, Cul, 10, 0, false, (901, 1)), Recipe(2, 102, Cul, 30, 0, false, (902, 1)),
         Recipe(3, 103, Cul, 30), Recipe(4, 104, Cul, 20, 0, false, (904, 1)),
         Recipe(5, 101, Cul, 40)],                       // item 101 also has a level 40 recipe
        [Item(101), Item(102), Item(103), Item(104), Item(901), Item(902), Item(904)]);

    // 2026-12-06 owner ruling: the cap bounds the TOTAL ids fetched (roots plus ingredients and sub-parts), not the root count.
    // Superseded pins below: these were root-count caps (cap 3 kept three items, cap 2 kept 101 and 103, cap 4 kept all).
    // Levels(): ranked 101 (40; ids 101,901), 103 (30; id 103), 102 (30; ids 102,902), 104 (20; ids 104,904).

    [Fact]
    public void Cap_keeps_the_highest_recipe_levels_using_an_items_highest_recipe_level_while_the_ids_fit()
    {
        var set = CandidateSelector.Select(Levels(), Any(), 3);
        Assert.Equal([1u, 3u, 5u], RootIds(set));          // 101 (both its recipes) then 103; 102 would bring the total to 5
        Assert.Equal(4, set.MatchingItemCount);
        Assert.Equal([101u, 103u, 901u], set.MarketItemIds.ToArray());
    }

    [Fact]
    public void The_level_tie_goes_to_the_higher_item_id_and_a_bigger_cap_reaches_the_next_item()
    {
        // Cap 3 above took 103 (id 103 beats 102 at level 30). Cap 5 has room for 102 and its ingredient too.
        var five = CandidateSelector.Select(Levels(), Any(), 5);
        Assert.Equal([1u, 2u, 3u, 5u], RootIds(five));
        Assert.Equal([101u, 102u, 103u, 901u, 902u], five.MarketItemIds.ToArray());
    }

    [Fact]
    public void A_cap_below_the_total_ids_leaves_items_out_and_one_at_or_above_it_changes_nothing_and_FetchAll_means_no_cap()
    {
        var all = CandidateSelector.Select(Levels(), Any());
        Assert.Equal([1u, 2u, 3u, 4u, 5u], RootIds(all));
        Assert.Equal(4, all.MatchingItemCount);
        Assert.Equal(7, all.MarketItemIds.Count);
        Assert.Equal(RootIds(all), RootIds(CandidateSelector.Select(Levels(), Any(), 7)));
        Assert.Equal([1u, 2u, 3u, 5u], RootIds(CandidateSelector.Select(Levels(), Any(), 6)));   // 104 and 904 would be 7
        Assert.Equal(RootIds(all), RootIds(CandidateSelector.Select(Levels(), Any(), RefreshRequest.FetchAll)));
    }

    [Fact]
    public void Selection_stops_at_the_first_item_that_does_not_fit_and_does_not_skip_ahead_to_smaller_ones()
    {
        // A (level 30) needs 3 ingredients (4 ids), B (level 20) needs 5 (6 ids), C (level 10) needs none (1 id). Cap 6.
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 30, 0, false, (901, 1), (902, 1), (903, 1)),
             Recipe(2, 102, Cul, 20, 0, false, (911, 1), (912, 1), (913, 1), (914, 1), (915, 1)),
             Recipe(3, 103, Cul, 10)],
            [Item(101), Item(102), Item(103), Item(901), Item(902), Item(903), Item(911), Item(912), Item(913), Item(914), Item(915)]);
        var set = CandidateSelector.Select(game, Any(), 6);
        Assert.Equal([1u], RootIds(set));                  // C would fit (5 ids) but is not reached
        Assert.Equal(4, set.MarketItemIds.Count);
        Assert.Equal(3, set.MatchingItemCount);
    }

    [Fact]
    public void Ids_shared_between_items_count_once_towards_the_cap()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 20, 0, false, (900, 1)), Recipe(2, 102, Cul, 10, 0, false, (900, 1))],
            [Item(101), Item(102), Item(900)]);
        Assert.Equal([1u, 2u], RootIds(CandidateSelector.Select(game, Any(), 3)));   // 101, 102, 900
        Assert.Equal([1u], RootIds(CandidateSelector.Select(game, Any(), 2)));
    }

    [Fact]
    public void An_item_that_alone_exceeds_the_cap_is_kept_anyway_so_a_match_never_gives_nothing()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 20, 0, false, (900, 1), (901, 1), (902, 1))],
            [Item(101), Item(900), Item(901), Item(902)]);
        var set = CandidateSelector.Select(game, Any(), 2);
        Assert.Equal([1u], RootIds(set));
        Assert.Equal(4, set.MarketItemIds.Count);
    }

    [Fact]
    public void Ids_the_caller_says_are_already_fresh_do_not_count_towards_the_cap()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 30, 0, false, (900, 1)), Recipe(2, 102, Cul, 20, 0, false, (901, 1))],
            [Item(101), Item(102), Item(900), Item(901)]);
        Assert.Equal([1u], RootIds(CandidateSelector.Select(game, Any(), 2)));
        var set = CandidateSelector.Select(game, Any(), 2, id => id is 101 or 900);   // 101 and 900 already priced
        Assert.Equal([1u, 2u], RootIds(set));
        Assert.Equal(4, set.MarketItemIds.Count);          // the set still holds them; only the count ignores them
    }

    [Fact]
    public void A_cap_below_one_counts_as_one()
    {
        Assert.Equal([1u, 5u], RootIds(CandidateSelector.Select(Levels(), Any(), 0)));   // item 101 only
        Assert.Equal([1u, 5u], RootIds(CandidateSelector.Select(Levels(), Any(), -4)));
    }

    // ---- the pre-search summary and the service ----

    private static RefreshService Svc(FakeGame g, FakeClient c, MarketCache? cache = null) => new(g, c, new FakeStore(), cache);

    private static RefreshRequest Req(CandidateFilter? f = null, DateTimeOffset? now = null, int cap = RefreshRequest.DefaultFetchCap, bool force = false) =>
        new(f ?? Any(), World, 7, now ?? T0, cap, force);

    // 250 matching items with no ingredients, so item counts equal root counts.
    private static FakeGame Many(int n = 250) => new(
        Enumerable.Range(1, n).Select(i => Recipe((uint)i, (uint)(1000 + i), Cul, i)).ToList(),
        Enumerable.Range(1, n).Select(i => Item((uint)(1000 + i))).ToList());

    [Fact]
    public void Summary_counts_matches_the_capped_fetch_and_the_fetch_everything_case_without_touching_the_network()
    {
        var client = new FakeClient();
        var prep = Svc(Many(), client).Prepare(Req());
        var s = prep.Summary!;
        Assert.Equal(250, s.MatchingItems);
        Assert.Equal(100, s.PricedItems);
        Assert.Equal(100, s.ItemsToFetch);
        Assert.Equal(1, s.RequestCount);
        Assert.Equal(250, s.ItemsToFetchAll);
        Assert.Equal(3, s.RequestCountAll);
        Assert.Equal(0, s.ReusedItems);
        Assert.True(s.IsCapped);
        Assert.False(s.NothingMatches);
        Assert.Equal(100, prep.ItemCount);
        Assert.Equal(1, prep.RequestCount);
        Assert.Empty(client.Calls);
    }

    [Fact]
    public void Default_cap_is_100_items_and_FetchAll_prices_every_match()
    {
        Assert.Equal(100, RefreshRequest.DefaultFetchCap);
        var all = Svc(Many(), new FakeClient()).Prepare(Req(cap: RefreshRequest.FetchAll));
        Assert.Equal(250, all.ItemCount);
        Assert.Equal(3, all.RequestCount);
        Assert.False(all.Summary!.IsCapped);
        Assert.Equal(all.Summary.RequestCount, all.Summary.RequestCountAll);
    }

    [Fact]
    public void Capped_summary_keeps_roots_plus_their_ingredients_within_the_cap_so_it_is_one_request()
    {
        // Each root has its own ingredient: 2 ids per item, so a cap of 100 ids keeps 50 items. (Superseded 2026-12-06: was 100 items, 2 requests.)
        var recipes = Enumerable.Range(1, 150).Select(i => Recipe((uint)i, (uint)(1000 + i), Cul, i, 0, false, ((uint)(5000 + i), 1))).ToList();
        var items = Enumerable.Range(1, 150).SelectMany(i => new[] { Item((uint)(1000 + i)), Item((uint)(5000 + i)) }).ToList();
        var s = Svc(new FakeGame(recipes, items), new FakeClient()).Prepare(Req()).Summary!;
        Assert.Equal(150, s.MatchingItems);
        Assert.Equal(50, s.PricedItems);                   // 50 items and their 50 ingredients fill the cap of 100 ids
        Assert.Equal(100, s.ItemsToFetch);
        Assert.Equal(1, s.RequestCount);
        Assert.Equal(300, s.ItemsToFetchAll);
        Assert.Equal(3, s.RequestCountAll);
    }

    [Fact]
    public void Nothing_matching_is_flagged_before_any_fetch_and_costs_no_requests()
    {
        var client = new FakeClient();
        var prep = Svc(Many(5), client).Prepare(Req(Any(name: "nothing like this")));
        Assert.True(prep.Summary!.NothingMatches);
        Assert.Equal(0, prep.Summary.MatchingItems);
        Assert.Equal(0, prep.RequestCount);
        Assert.Equal(0, prep.Summary.RequestCountAll);
        Assert.Empty(client.Calls);
    }

    [Fact]
    public async Task A_capped_run_fetches_and_builds_rows_for_only_the_kept_items()
    {
        var client = new FakeClient();
        var result = await Svc(Many(), client).RunAsync(Req(), null, CancellationToken.None);
        Assert.Single(client.Calls);
        Assert.Equal(100, client.Calls[0].Count);
        Assert.Equal(Enumerable.Range(151, 100).Select(i => (uint)(1000 + i)).ToArray(), client.Calls[0].ToArray());
        Assert.Equal(100, result.Rows.Count);
        Assert.Equal(1, result.RequestCount);
    }

    [Fact]
    public void A_first_item_bigger_than_the_cap_is_still_priced_and_the_summary_shows_its_real_size()
    {
        var game = new FakeGame(
            [Recipe(1, 101, Cul, 20, 0, false, (900, 1), (901, 1), (902, 1))],
            [Item(101), Item(900), Item(901), Item(902)]);
        var s = Svc(game, new FakeClient()).Prepare(Req(cap: 2)).Summary!;
        Assert.Equal(1, s.PricedItems);
        Assert.Equal(4, s.ItemsToFetch);
        Assert.False(s.NothingMatches);
    }

    [Fact]
    public void A_typical_category_at_the_default_cap_is_one_request_and_fetching_all_of_it_is_several()
    {
        // 300 craftable items, each with 4 ingredients out of a shared pool of 150 (so about 450 ids in all).
        var recipes = Enumerable.Range(1, 300).Select(i => Recipe((uint)i, (uint)(1000 + i), Cul, i % 90 + 1, 0, false,
            Enumerable.Range(0, 4).Select(k => ((uint)(5000 + (i * 7 + k * 13) % 150), 1)).ToArray())).ToList();
        var items = Enumerable.Range(1, 300).Select(i => Item((uint)(1000 + i))).Concat(Enumerable.Range(0, 150).Select(i => Item((uint)(5000 + i)))).ToList();
        var s = Svc(new FakeGame(recipes, items), new FakeClient()).Prepare(Req()).Summary!;
        Assert.Equal(300, s.MatchingItems);
        Assert.InRange(s.ItemsToFetch, 1, 100);
        Assert.Equal(1, s.RequestCount);
        Assert.True(s.PricedItems < 300);
        Assert.Equal(5, s.RequestCountAll);               // 450 ids
    }

    [Fact]
    public async Task Items_already_fresh_do_not_use_up_the_cap_so_more_items_are_priced()
    {
        var game = Many(20);
        var client = new FakeClient();
        var cache = new MarketCache();
        await Svc(game, client, cache).RunAsync(Req(now: T0, cap: 5), null, CancellationToken.None);   // the top 5 are now fresh
        var s = Svc(game, client, cache).Prepare(Req(now: T0 + TimeSpan.FromMinutes(1), cap: 5)).Summary!;
        Assert.Equal(10, s.PricedItems);                  // 5 fresh (free) + 5 new
        Assert.Equal(5, s.ItemsToFetch);
        Assert.Equal(5, s.ReusedItems);
        var forced = Svc(game, client, cache).Prepare(Req(now: T0 + TimeSpan.FromMinutes(1), cap: 5, force: true)).Summary!;
        Assert.Equal(5, forced.PricedItems);              // forcing a refresh makes everything count
    }

    // ---- reuse of recent prices ----

    [Fact]
    public async Task Prices_fetched_under_fifteen_minutes_ago_are_not_fetched_again()
    {
        var game = Many(20);
        var client = new FakeClient();
        var cache = new MarketCache();
        await Svc(game, client, cache).RunAsync(Req(now: T0), null, CancellationToken.None);

        var later = T0 + TimeSpan.FromMinutes(14) + TimeSpan.FromSeconds(59);
        var svc = Svc(game, client, cache);
        var prep = svc.Prepare(Req(now: later));
        Assert.Equal(0, prep.ItemCount);
        Assert.Equal(0, prep.RequestCount);
        Assert.Equal(20, prep.Summary!.ReusedItems);
        Assert.Equal(20, prep.Summary.ReusedItemsAll);
        Assert.Equal(0, prep.Summary.RequestCountAll);

        var result = await svc.RunAsync(Req(now: later), null, CancellationToken.None);
        Assert.Single(client.Calls);                       // still only the first run's call
        Assert.Equal(20, result.Rows.Count);               // rows come from the reused prices
        Assert.Equal(20, result.ReusedItemCount);
        Assert.Equal(0, result.ItemCount);
        Assert.Empty(result.FailedItemIds);
    }

    [Fact]
    public async Task Prices_fifteen_minutes_old_are_fetched_again()
    {
        var game = Many(20);
        var client = new FakeClient();
        var cache = new MarketCache();
        await Svc(game, client, cache).RunAsync(Req(now: T0), null, CancellationToken.None);
        await Svc(game, client, cache).RunAsync(Req(now: T0 + TimeSpan.FromMinutes(15)), null, CancellationToken.None);
        Assert.Equal(2, client.Calls.Count);
    }

    [Fact]
    public async Task Force_refresh_skips_reuse_in_the_summary_and_the_run()
    {
        var game = Many(20);
        var client = new FakeClient();
        var cache = new MarketCache();
        await Svc(game, client, cache).RunAsync(Req(now: T0), null, CancellationToken.None);
        var svc = Svc(game, client, cache);
        var soon = T0 + TimeSpan.FromMinutes(1);
        var prep = svc.Prepare(Req(now: soon, force: true));
        Assert.Equal(20, prep.ItemCount);
        Assert.Equal(0, prep.Summary!.ReusedItems);
        var run = await svc.RunAsync(Req(now: soon, force: true), null, CancellationToken.None);
        Assert.Equal(2, client.Calls.Count);
        Assert.Equal(0, run.ReusedItemCount);
    }

    [Fact]
    public async Task Only_stale_or_new_items_are_sent_and_the_summary_counts_them()
    {
        var game = Many(150);
        var client = new FakeClient();
        var cache = new MarketCache();
        // Prime with the 100 highest-level items, then ask for everything a minute later.
        await Svc(game, client, cache).RunAsync(Req(now: T0), null, CancellationToken.None);
        var soon = T0 + TimeSpan.FromMinutes(1);
        var svc = Svc(game, client, cache);
        var prep = svc.Prepare(Req(now: soon, cap: RefreshRequest.FetchAll));
        Assert.Equal(50, prep.ItemCount);
        Assert.Equal(1, prep.RequestCount);
        Assert.Equal(100, prep.Summary!.ReusedItems);
        Assert.Equal(150, prep.Summary.MatchingItems);
        await svc.RunAsync(Req(now: soon, cap: RefreshRequest.FetchAll), null, CancellationToken.None);
        Assert.Equal(50, client.Calls[1].Count);
        Assert.Equal(Enumerable.Range(1, 50).Select(i => (uint)(1000 + i)).ToArray(), client.Calls[1].ToArray());
    }

    [Fact]
    public async Task A_failed_item_is_not_remembered_so_it_is_fetched_again()
    {
        var game = Many(3);
        var client = new FakeClient();
        client.FailIds.Add(1001);
        var cache = new MarketCache();
        var first = await Svc(game, client, cache).RunAsync(Req(now: T0), null, CancellationToken.None);
        Assert.Equal([1001u], first.FailedItemIds.ToArray());
        client.FailIds.Clear();
        await Svc(game, client, cache).RunAsync(Req(now: T0 + TimeSpan.FromMinutes(1)), null, CancellationToken.None);
        Assert.Equal([1001u], client.Calls[1].ToArray());
    }

    [Fact]
    public async Task A_service_with_no_cache_given_still_reuses_between_its_own_runs()
    {
        var client = new FakeClient();
        var svc = Svc(Many(5), client);
        await svc.RunAsync(Req(now: T0), null, CancellationToken.None);
        await svc.RunAsync(Req(now: T0 + TimeSpan.FromMinutes(2)), null, CancellationToken.None);
        Assert.Single(client.Calls);
    }

    [Fact]
    public async Task Running_from_a_preparation_fetches_that_preparations_items_and_does_not_prepare_again()
    {
        var game = Many(20);
        var client = new FakeClient();
        var svc = Svc(game, client);
        var prep = svc.Prepare(Req(cap: 5));

        // The request now says "no cap", but the run must follow the preparation it was handed.
        var result = await svc.RunAsync(Req(cap: RefreshRequest.FetchAll), prep, null, CancellationToken.None);

        Assert.Equal(prep.Candidates.MarketItemIds.ToArray(), client.Calls.Single().ToArray());
        Assert.Equal(5, result.ItemCount);
        Assert.Equal(5, result.Rows.Count);
    }

    // ---- the cache itself ----

    [Fact]
    public void Cache_freshness_boundaries_scope_and_a_clock_set_back()
    {
        Assert.Equal(TimeSpan.FromMinutes(15), MarketCache.ReuseWindow);
        var cache = new MarketCache();
        cache.Store("A", [M(1)], T0);
        Assert.True(cache.TryGetFresh("A", 1, T0, out var m));
        Assert.Equal(1u, m.ItemId);
        Assert.True(cache.TryGetFresh("A", 1, T0 + MarketCache.ReuseWindow - TimeSpan.FromTicks(1), out _));
        Assert.False(cache.TryGetFresh("A", 1, T0 + MarketCache.ReuseWindow, out _));
        Assert.False(cache.TryGetFresh("A", 1, T0 - TimeSpan.FromSeconds(1), out _));   // clock moved back: refetch
        Assert.False(cache.TryGetFresh("B", 1, T0, out _));                             // another world is another price
        Assert.False(cache.TryGetFresh("A", 2, T0, out _));
    }
}
