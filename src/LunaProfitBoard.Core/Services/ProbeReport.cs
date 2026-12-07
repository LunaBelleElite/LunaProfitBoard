using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Builds the lines the probe command logs, so game-data readings can be checked in game.</summary>
public static class ProbeReport
{
    /// <summary>
    /// A summary line, then the named items, then up to <paramref name="perCase"/> examples (lowest item ids)
    /// of each case worth checking. Only items that exist are counted or sampled.
    /// </summary>
    public static IReadOnlyList<string> Build(IGameData data, IReadOnlyList<string> names, int perCase, CancellationToken cancel = default)
    {
        var recipes = data.GetRecipes().ToLookup(r => r.ResultItemId);
        var craftable = recipes
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                cancel.ThrowIfCancellationRequested();
                return (Item: data.GetItem(g.Key), Recipes: g.ToList());
            })
            .Where(c => c.Item is not null)
            .Select(c => (Item: c.Item!, c.Recipes))
            .ToList();

        var cases = new (string Label, Func<GameItem, List<GameRecipe>, bool> Matches)[]
        {
            ("multi-recipe", (_, r) => r.Count > 1),
            ("master book", (_, r) => r.Any(x => x.MasterBookId != 0)),
            ("expert", (_, r) => r.Any(x => x.IsExpert)),
            ("untradable", (i, _) => i.IsUntradable),
            ("never HQ", (i, _) => !i.CanBeHq),
        };
        var matches = cases.Select(c => craftable.Where(x =>
        {
            cancel.ThrowIfCancellationRequested();
            return c.Matches(x.Item, x.Recipes);
        }).ToList()).ToList();

        var lines = new List<string>
        {
            $"Craftable items: {craftable.Count}; with more than one recipe: {matches[0].Count}; "
            + $"needing a master book: {matches[1].Count}; expert: {matches[2].Count}; "
            + $"untradable: {matches[3].Count}; never HQ: {matches[4].Count}",
        };

        foreach (var name in names)
        {
            cancel.ThrowIfCancellationRequested();
            var item = data.FindItemId(name) is { } id ? data.GetItem(id) : null;
            if (item is null)
                lines.Add($"[named] '{name}': no item with this name");
            else
                AddItem(lines, data, "named", item, recipes[item.Id], cancel);
        }

        if (perCase <= 0)
            return lines;

        for (var i = 0; i < cases.Length; i++)
        {
            if (matches[i].Count == 0)
                lines.Add($"[{cases[i].Label}] no example found");
            foreach (var (item, itemRecipes) in matches[i].Take(perCase))
                AddItem(lines, data, cases[i].Label, item, itemRecipes, cancel);
        }

        return lines;
    }

    private static void AddItem(List<string> lines, IGameData data, string label, GameItem item, IEnumerable<GameRecipe> recipes, CancellationToken cancel)
    {
        var ordered = recipes.OrderBy(r => r.Id).ToList();
        lines.Add($"[{label}] {item.Name} (item {item.Id}): market category {item.SearchCategoryId} '{item.SearchCategoryName}', "
            + $"UI category {item.UiCategoryId} '{item.UiCategoryName}', can be HQ: {YesNo(item.CanBeHq)}, "
            + $"tradable: {YesNo(!item.IsUntradable)}, recipes: {ordered.Count}");

        foreach (var r in ordered)
        {
            cancel.ThrowIfCancellationRequested();
            var book = r.MasterBookId == 0 ? "none" : $"'{r.MasterBookName}' ({r.MasterBookId})";
            var ingredients = r.Ingredients.Count == 0
                ? "none"
                : string.Join(", ", r.Ingredients.Select(g => $"{g.Amount}x {data.GetItem(g.ItemId)?.Name ?? "unknown"} (item {g.ItemId})"));
            lines.Add($"  recipe {r.Id}: job {r.CraftJob}, level {r.Level}, stars {r.Stars}, master book: {book}, "
                + $"expert: {YesNo(r.IsExpert)}, yield {r.Yield}, ingredients: {ingredients}");
        }
    }

    private static string YesNo(bool value) => value ? "yes" : "no";
}
