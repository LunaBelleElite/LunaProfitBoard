using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Chooses which recipes to evaluate and which items to price.</summary>
public static class CandidateSelector
{
    /// <summary>Picks the root recipes and the market items they need.</summary>
    /// <param name="game">The game data.</param>
    /// <param name="filter">Job levels, categories and the optional extra filters.</param>
    /// <param name="maxItems">
    /// The most ids to fetch in total: kept items plus the ingredients and sub-parts their costs need. When more would be needed,
    /// items are kept in order of highest recipe level (the item's highest matching recipe level; ties go to the higher item id)
    /// while the total fits, stopping at the first that does not. The first item is kept even if it alone exceeds the cap.
    /// Every matching recipe of a kept item stays a root. <see cref="int.MaxValue"/> means no cap; below 1 counts as 1.
    /// </param>
    /// <param name="isFresh">Ids already priced recently; they do not count towards the cap.</param>
    public static CandidateSet Select(IGameData game, CandidateFilter filter, int maxItems = int.MaxValue, Func<uint, bool>? isFresh = null)
    {
        maxItems = Math.Max(1, maxItems);

        var matching = new List<GameRecipe>();
        foreach (var recipe in game.GetRecipes().OrderBy(r => r.Id))
        {
            if (!JobAllows(filter, recipe)) continue;
            if (filter.MinRecipeLevel is int min && recipe.Level < min) continue;
            if (filter.MaxRecipeLevel is int max && recipe.Level > max) continue;
            if (filter.HideMasterBook && recipe.MasterBookId != 0) continue;
            if (filter.HideExpert && recipe.IsExpert) continue;
            if (filter.HideBookNotOwned && filter.Player is { } owner && !CraftAbility.OwnsBook(owner, recipe.MasterBookId)) continue;
            if (filter.OnlyCanCraft && filter.Player is { } crafter && !CraftAbility.CanCraft(crafter, recipe)) continue;
            var item = game.GetItem(recipe.ResultItemId);
            if (item is null || item.IsUntradable || !CategoryAllows(filter, item) || !NameAllows(filter, item)) continue;
            matching.Add(recipe);
        }

        var byItem = matching.GroupBy(r => r.ResultItemId).Select(g => (ItemId: g.Key, Level: g.Max(r => r.Level))).ToList();
        var subRecipes = SubRecipeLookup(game, filter);
        var roots = matching;
        IEnumerable<uint> rootItems = byItem.Select(i => i.ItemId);
        SortedSet<uint> market;
        if (maxItems == int.MaxValue)
        {
            market = Closure(game, subRecipes, rootItems);
        }
        else
        {
            // Rank the items, then keep adding them while the ids that would be sent (the items plus everything their
            // costs need, shared ids once, ids the caller says are fresh not counted) stay within the cap. Stop at the first
            // item that does not fit rather than skipping ahead. The first item is kept even if it alone is over the cap.
            market = [];
            var counted = 0;
            var keep = new HashSet<uint>();
            foreach (var item in byItem.OrderByDescending(i => i.Level).ThenByDescending(i => i.ItemId))
            {
                var closure = Closure(game, subRecipes, [item.ItemId]);
                var added = closure.Count(id => !market.Contains(id) && !(isFresh?.Invoke(id) ?? false));
                if (keep.Count > 0 && counted + added > maxItems) break;
                counted += added;
                market.UnionWith(closure);
                keep.Add(item.ItemId);
            }

            roots = matching.Where(r => keep.Contains(r.ResultItemId)).ToList();
        }

        return new CandidateSet(roots, market.ToList(), byItem.Count);
    }

    // The items to price for these root items: the roots themselves, plus every ingredient reachable through recipes that is
    // tradable with a search category. Ingredients that cannot be priced are still walked.
    private static SortedSet<uint> Closure(IGameData game, Func<uint, IReadOnlyList<GameRecipe>> subRecipes, IEnumerable<uint> rootItems)
    {
        var market = new SortedSet<uint>();
        var seen = new HashSet<uint>();
        var pending = new Stack<uint>();
        foreach (var id in rootItems)
        {
            market.Add(id);
            if (seen.Add(id)) pending.Push(id);
        }

        while (pending.Count > 0)
        {
            var itemId = pending.Pop();
            foreach (var recipe in subRecipes(itemId))
            {
                foreach (var ingredient in recipe.Ingredients)
                {
                    if (!seen.Add(ingredient.ItemId)) continue;
                    pending.Push(ingredient.ItemId);
                    var item = game.GetItem(ingredient.ItemId);
                    if (item is { IsUntradable: false, SearchCategoryId: not 0 }) market.Add(ingredient.ItemId);
                }
            }
        }

        return market;
    }

    /// <summary>
    /// The ids in the set that are ingredients of something: every ingredient reachable from the kept root items through recipes
    /// (the same walk as the closure that built the set), limited to the set's market ids. The roots themselves are included only
    /// when something else needs them as an ingredient. These are the ids a material price scope asks the extra data centers for.
    /// </summary>
    /// <param name="subRecipes">Recipes making an item, as from <see cref="SubRecipeLookup"/>.</param>
    /// <param name="set">The candidate set.</param>
    public static IReadOnlyList<uint> IngredientIds(Func<uint, IReadOnlyList<GameRecipe>> subRecipes, CandidateSet set)
    {
        var inSet = set.MarketItemIds.ToHashSet();
        var found = new SortedSet<uint>();
        var seen = new HashSet<uint>();
        var pending = new Stack<uint>();
        foreach (var id in set.RootRecipes.Select(r => r.ResultItemId))
        {
            if (seen.Add(id)) pending.Push(id);
        }

        while (pending.Count > 0)
        {
            foreach (var recipe in subRecipes(pending.Pop()))
            {
                foreach (var ingredient in recipe.Ingredients)
                {
                    if (inSet.Contains(ingredient.ItemId)) found.Add(ingredient.ItemId);
                    if (seen.Add(ingredient.ItemId)) pending.Push(ingredient.ItemId);
                }
            }
        }

        return found.ToList();
    }

    /// <summary>
    /// The recipes that make this item and may be used for a sub-part: with player data, those the character can craft now
    /// (any job); otherwise those within the filter's job levels (any job and level when the filter allows any job).
    /// </summary>
    /// <param name="game">The game data.</param>
    /// <param name="filter">Job levels the user can craft, and the character's reading if any.</param>
    /// <param name="itemId">The item to make.</param>
    public static IReadOnlyList<GameRecipe> SubRecipes(IGameData game, CandidateFilter filter, uint itemId) =>
        game.GetRecipes().Where(r => r.ResultItemId == itemId && SubPartAllows(filter, r)).OrderBy(r => r.Id).ToList();

    /// <summary>
    /// The same answer as <see cref="SubRecipes"/> for many items, from one pass over the recipes. Use it when asking for
    /// every ingredient of a search, where the per-item scan would be repeated thousands of times.
    /// </summary>
    /// <param name="game">The game data.</param>
    /// <param name="filter">Job levels the user can craft, and the character's reading if any (see <see cref="SubRecipes"/>).</param>
    public static Func<uint, IReadOnlyList<GameRecipe>> SubRecipeLookup(IGameData game, CandidateFilter filter)
    {
        var byItem = game.GetRecipes().Where(r => SubPartAllows(filter, r)).OrderBy(r => r.Id)
            .GroupBy(r => r.ResultItemId).ToDictionary(g => g.Key, g => (IReadOnlyList<GameRecipe>)g.ToList());
        return id => byItem.TryGetValue(id, out var list) ? list : [];
    }

    private static bool JobAllows(CandidateFilter filter, GameRecipe recipe) =>
        filter.AnyJob || (filter.MaxLevelByJob.TryGetValue(recipe.CraftJob, out var max) && recipe.Level <= max);

    // Sub-parts: with player data, only recipes the character can craft now (any job); otherwise the job filter, as before.
    private static bool SubPartAllows(CandidateFilter filter, GameRecipe recipe) =>
        filter.Player is { } player ? CraftAbility.CanCraft(player, recipe) : JobAllows(filter, recipe);

    // Any category still needs a market category: an item in none cannot be priced.
    private static bool CategoryAllows(CandidateFilter filter, GameItem item) =>
        filter.AnyCategory ? item.SearchCategoryId != 0 : filter.SearchCategoryIds.Contains(item.SearchCategoryId);

    private static bool NameAllows(CandidateFilter filter, GameItem item) =>
        string.IsNullOrWhiteSpace(filter.NameContains) || item.Name.Contains(filter.NameContains.Trim(), StringComparison.OrdinalIgnoreCase);
}
