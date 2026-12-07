using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Turns the saved filter choices into a candidate filter, and reads what the filter panel can offer.</summary>
public static class FilterMapper
{
    /// <summary>
    /// Lists the crafting jobs (with their highest recipe level) and the market categories of tradable recipe results.
    /// Reads every recipe once, so call it off the game thread.
    /// </summary>
    /// <param name="game">The game data.</param>
    /// <param name="ct">Cancellation token, checked per recipe.</param>
    public static FilterOptions ReadOptions(IGameData game, CancellationToken ct = default)
    {
        var recipes = game.GetRecipes();
        var jobs = new Dictionary<string, int>();
        var categories = new Dictionary<uint, string>();
        var seenItems = new HashSet<uint>();
        foreach (var recipe in recipes)
        {
            ct.ThrowIfCancellationRequested();
            jobs[recipe.CraftJob] = jobs.TryGetValue(recipe.CraftJob, out var have) ? Math.Max(have, recipe.Level) : recipe.Level;
            if (!seenItems.Add(recipe.ResultItemId)) continue;
            if (game.GetItem(recipe.ResultItemId) is { IsUntradable: false, SearchCategoryId: not 0 } item)
                categories.TryAdd(item.SearchCategoryId, item.SearchCategoryName);
        }

        return new FilterOptions(
            jobs.OrderBy(j => j.Key, StringComparer.Ordinal).Select(j => new JobOption(j.Key, j.Value)).ToList(),
            categories.OrderBy(c => c.Value, StringComparer.Ordinal).ThenBy(c => c.Key).Select(c => new CategoryOption(c.Key, c.Value)).ToList());
    }

    /// <summary>Builds the filter: the chosen jobs, and the chosen categories plus those of the switched-on presets. Copies its inputs.</summary>
    /// <param name="maxLevelByJob">Highest level per chosen job.</param>
    /// <param name="selectedCategoryIds">Chosen category ids.</param>
    /// <param name="presets">Presets switched on.</param>
    /// <param name="available">The categories the game data offers, which the presets are matched against.</param>
    /// <param name="anyJob">Search every crafting job; the job levels are then ignored.</param>
    /// <param name="anyCategory">Search every market category; the chosen categories are then ignored.</param>
    public static CandidateFilter ToCandidateFilter(
        IReadOnlyDictionary<string, int> maxLevelByJob,
        IEnumerable<uint> selectedCategoryIds,
        IEnumerable<Preset> presets,
        IReadOnlyList<CategoryOption> available,
        bool anyJob = false,
        bool anyCategory = false)
    {
        var ids = new HashSet<uint>(selectedCategoryIds);
        foreach (var preset in presets)
            ids.UnionWith(PresetTable.CategoryIds(preset, available));
        return new CandidateFilter(new Dictionary<string, int>(maxLevelByJob), ids, anyJob, anyCategory);
    }

    /// <summary>Why the filter cannot be fetched yet, or null when it can. A job (or category) is only required when the filter does not allow any.</summary>
    /// <param name="filter">The filter.</param>
    public static string? Problem(CandidateFilter filter)
        => !filter.AnyJob && filter.MaxLevelByJob.Count == 0 ? "Pick at least one crafting job."
         : !filter.AnyCategory && filter.SearchCategoryIds.Count == 0 ? "Pick at least one market category or preset."
         : null;
}
