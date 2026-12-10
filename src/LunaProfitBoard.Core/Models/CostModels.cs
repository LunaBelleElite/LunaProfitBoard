namespace LunaProfitBoard.Core.Models;

/// <summary>How a part is obtained.</summary>
public enum PartSource
{
    /// <summary>Bought on the market board.</summary>
    Buy,

    /// <summary>Crafted from its own ingredients.</summary>
    Craft,

    /// <summary>Cannot be bought or crafted.</summary>
    Unavailable,
}

/// <summary>The cheapest way found to obtain one part.</summary>
/// <param name="ItemId">The part's item id.</param>
/// <param name="Source">How it is obtained.</param>
/// <param name="UnitCost">Cost per unit, or null when unavailable.</param>
/// <param name="RecipeId">The recipe used when crafted, otherwise null.</param>
public sealed record PartChoice(uint ItemId, PartSource Source, decimal? UnitCost, uint? RecipeId);

/// <summary>The cost of one recipe. BoughtItemIds excludes crystals; CraftedRecipeIds includes the recipe itself, so the step count is its size.</summary>
/// <param name="RecipeId">The recipe id.</param>
/// <param name="ResultItemId">The item it makes.</param>
/// <param name="UnitCost">Cost per produced unit, or null when any part is unavailable.</param>
/// <param name="BoughtItemIds">Items that must be bought, excluding crystals.</param>
/// <param name="CraftedRecipeIds">Recipes that must be crafted, including this one.</param>
/// <param name="UnavailableItemIds">Items that can be neither bought nor crafted.</param>
/// <param name="Notes">Notes from pricing the bought parts and crystals of the chosen tree.</param>
public sealed record RecipeCost(
    uint RecipeId,
    uint ResultItemId,
    decimal? UnitCost,
    IReadOnlySet<uint> BoughtItemIds,
    IReadOnlySet<uint> CraftedRecipeIds,
    IReadOnlySet<uint> UnavailableItemIds,
    BuyNote Notes = BuyNote.None);

/// <summary>The planner's output: a choice per part and a cost per recipe.</summary>
/// <param name="Parts">Choices keyed by item id.</param>
/// <param name="Recipes">Costs keyed by recipe id.</param>
public sealed record CostPlan(
    IReadOnlyDictionary<uint, PartChoice> Parts,
    IReadOnlyDictionary<uint, RecipeCost> Recipes);
