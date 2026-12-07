using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Works out the cheapest way to obtain each part, buying or crafting.</summary>
/// <remarks>
/// A part is bought or crafted, whichever costs less per unit (a tie buys). A crafted part costs its recipe's
/// ingredient total divided by the recipe's yield, using the cheapest of its recipes. An item already being worked
/// out further up the same path (a recipe loop, including a root's own product) may only be bought there.
/// Crystals are costed like any part but never listed as bought.
/// </remarks>
public static class CraftCostPlanner
{
    /// <summary>Plans costs for the given root recipes.</summary>
    /// <param name="rootRecipes">Recipes to cost.</param>
    /// <param name="subRecipesFor">The recipes that make an item, when it is crafted as a part.</param>
    /// <param name="buyUnitCost">The cost of buying one unit of an item, already including tax, or null if it cannot be bought.</param>
    /// <param name="isCrystal">Whether an item is a crystal.</param>
    /// <returns>
    /// One cost per root recipe, and the best choice for every item considered as a part, worked out with nothing
    /// above it on the path.
    /// </returns>
    public static CostPlan Plan(
        IReadOnlyList<GameRecipe> rootRecipes,
        Func<uint, IReadOnlyList<GameRecipe>> subRecipesFor,
        Func<uint, decimal?> buyUnitCost,
        Func<uint, bool> isCrystal)
    {
        var planner = new Planner(subRecipesFor, buyUnitCost, isCrystal);
        var recipes = new Dictionary<uint, RecipeCost>();
        foreach (var root in rootRecipes)
        {
            planner.Path.Add(root.ResultItemId, 0);
            var cost = planner.CostRecipe(root, out _);
            planner.Path.Remove(root.ResultItemId);
            recipes[root.Id] = new RecipeCost(root.Id, root.ResultItemId, cost.UnitCost,
                cost.Bought, cost.CraftedRecipes, cost.Unavailable);
        }

        // Every item met while costing gets its choice with nothing above it on the path. With an empty path every
        // result is kept, but working one out can meet new items, so repeat until none is left.
        uint[] waiting;
        while ((waiting = planner.Seen.Where(id => !planner.Done.ContainsKey(id)).ToArray()).Length > 0)
        {
            foreach (var id in waiting)
                planner.Resolve(id, out _);
        }

        var parts = planner.Done.ToDictionary(p => p.Key, p => p.Value.Choice);
        return new CostPlan(parts, recipes);
    }

    /// <summary>One worked-out option: its per-unit cost and everything its chosen tree buys, crafts or lacks.</summary>
    private sealed class Option
    {
        public decimal? UnitCost;
        public PartChoice Choice = null!;
        public HashSet<uint> Bought = [];
        public HashSet<uint> CraftedRecipes = [];
        public HashSet<uint> CraftedItems = [];
        public HashSet<uint> Unavailable = [];

        public void Absorb(Option other)
        {
            Bought.UnionWith(other.Bought);
            CraftedRecipes.UnionWith(other.CraftedRecipes);
            CraftedItems.UnionWith(other.CraftedItems);
            Unavailable.UnionWith(other.Unavailable);
        }
    }

    private sealed class Planner(
        Func<uint, IReadOnlyList<GameRecipe>> subRecipesFor,
        Func<uint, decimal?> buyUnitCost,
        Func<uint, bool> isCrystal)
    {
        /// <summary>Items being worked out on the current path, with their depth.</summary>
        public readonly Dictionary<uint, int> Path = [];

        /// <summary>Results that hold whatever the path, keyed by item id.</summary>
        public readonly Dictionary<uint, Option> Done = [];

        /// <summary>Every item met as a part.</summary>
        public readonly HashSet<uint> Seen = [];

        /// <summary>
        /// The best option for one part on the current path. <paramref name="lowest"/> is the smallest path depth
        /// this result was cut short by (int.MaxValue when none): a result cut short only by its own item holds on
        /// any path, and is kept; one cut short by an item above it holds only on this path, and is not.
        /// </summary>
        public Option Resolve(uint itemId, out int lowest)
        {
            Seen.Add(itemId);
            lowest = int.MaxValue;
            if (Path.TryGetValue(itemId, out var onPath))
            {
                lowest = onPath;
                return BuyOnly(itemId);
            }

            // A kept result is still the best here unless its tree crafts an item on this path: being on the path
            // only removes options, so if the kept choice survives the cut it cannot be beaten.
            if (Done.TryGetValue(itemId, out var kept) && !kept.CraftedItems.Overlaps(Path.Keys))
                return kept;

            var depth = Path.Count;
            Path.Add(itemId, depth);
            var best = BuyOnly(itemId);
            foreach (var recipe in subRecipesFor(itemId))
            {
                var crafted = CostRecipe(recipe, out var recipeLowest);
                lowest = Math.Min(lowest, recipeLowest);
                if (crafted.UnitCost is { } cost && (best.UnitCost is not { } current || cost < current))
                {
                    crafted.CraftedItems.Add(itemId);
                    crafted.Choice = new PartChoice(itemId, PartSource.Craft, cost, recipe.Id);
                    best = crafted;
                }
            }

            Path.Remove(itemId);
            if (lowest >= depth)
            {
                Done[itemId] = best;
                lowest = int.MaxValue;
            }

            return best;
        }

        /// <summary>The per-unit cost of one recipe on the current path, null when any part is unavailable.</summary>
        public Option CostRecipe(GameRecipe recipe, out int lowest)
        {
            lowest = int.MaxValue;
            var result = new Option();
            decimal? total = 0m;
            foreach (var ingredient in recipe.Ingredients)
            {
                var part = Resolve(ingredient.ItemId, out var partLowest);
                lowest = Math.Min(lowest, partLowest);
                result.Absorb(part);
                total = total is { } sum && part.UnitCost is { } unit ? sum + (unit * ingredient.Amount) : null;
            }

            result.CraftedRecipes.Add(recipe.Id);
            result.UnitCost = total / Math.Max(1, recipe.Yield);
            return result;
        }

        private Option BuyOnly(uint itemId)
        {
            var option = new Option { UnitCost = buyUnitCost(itemId) };
            if (option.UnitCost is null)
            {
                option.Choice = new PartChoice(itemId, PartSource.Unavailable, null, null);
                option.Unavailable.Add(itemId);
            }
            else
            {
                option.Choice = new PartChoice(itemId, PartSource.Buy, option.UnitCost, null);
                if (!isCrystal(itemId))
                    option.Bought.Add(itemId);
            }

            return option;
        }
    }
}
