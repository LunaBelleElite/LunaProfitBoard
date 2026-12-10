using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// Cost planner cases. Item ids are below 1000 and recipe ids are 1000 and up, so a set of one kind can never
/// pass for the other. Every expected cost is a literal worked out by hand in the comment beside it.
/// </summary>
public class CraftCostPlannerTests
{
    // ---- buy or craft ----

    [Fact]
    public void Part_IsBought_WhenBuyingIsCheaperThanCrafting()
    {
        var w = new World().Price(10, 5m).Price(20, 7m);
        w.Sub(1011, makes: 10, yield: 1, (20, 1));          // craft 10 = 7, buy = 5
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 2));

        var plan = w.Plan(root);

        Assert.Equal(new PartChoice(10, PartSource.Buy, 5m, null), plan.Parts[10]);
        var cost = plan.Recipes[1001];
        Assert.Equal(10m, cost.UnitCost);                   // 2 x 5
        Assert.Equal(new uint[] { 10 }, Sorted(cost.BoughtItemIds));
        Assert.Equal(new uint[] { 1001 }, Sorted(cost.CraftedRecipeIds));
        Assert.Empty(cost.UnavailableItemIds);
    }

    [Fact]
    public void Part_IsCrafted_WhenCraftingIsCheaperThanBuying()
    {
        var w = new World().Price(10, 9m).Price(20, 7m);
        w.Sub(1011, makes: 10, yield: 1, (20, 1));          // craft 10 = 7, buy = 9
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 2));

        var plan = w.Plan(root);

        Assert.Equal(new PartChoice(10, PartSource.Craft, 7m, 1011), plan.Parts[10]);
        var cost = plan.Recipes[1001];
        Assert.Equal(14m, cost.UnitCost);                   // 2 x 7
        Assert.Equal(new uint[] { 20 }, Sorted(cost.BoughtItemIds));
        Assert.Equal(new uint[] { 1001, 1011 }, Sorted(cost.CraftedRecipeIds));
    }

    [Fact]
    public void Tie_BetweenBuyingAndCrafting_Buys()
    {
        var w = new World().Price(10, 7m).Price(20, 7m);
        w.Sub(1011, makes: 10, yield: 1, (20, 1));          // craft 10 = 7, buy = 7
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 1));

        var plan = w.Plan(root);

        Assert.Equal(new PartChoice(10, PartSource.Buy, 7m, null), plan.Parts[10]);
        Assert.Equal(new uint[] { 1001 }, Sorted(plan.Recipes[1001].CraftedRecipeIds));
    }

    // ---- yield ----

    [Fact]
    public void RootYield_DividesTheRecipeCost()
    {
        var w = new World().Price(10, 12m);
        var root = World.Recipe(1001, makes: 100, yield: 3, (10, 2));

        var plan = w.Plan(root);

        Assert.Equal(8m, plan.Recipes[1001].UnitCost);      // 2 x 12 / 3
    }

    [Fact]
    public void SubRecipeYield_SpreadsCostPerUnit_AndDecidesBuyOrCraft()
    {
        var w = new World().Price(10, 5m).Price(20, 9m);
        w.Sub(1011, makes: 10, yield: 3, (20, 1));          // craft 10 = 9 / 3 = 3 per unit, buy = 5
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 2));

        var plan = w.Plan(root);

        // Without the division this would be craft 9 against buy 5, so the part would be bought.
        Assert.Equal(new PartChoice(10, PartSource.Craft, 3m, 1011), plan.Parts[10]);
        Assert.Equal(6m, plan.Recipes[1001].UnitCost);      // 2 x 3
    }

    [Fact]
    public void YieldBelowOne_IsTreatedAsOne()
    {
        // Yield comes from game data not yet checked in game (F1); a zero must not crash a whole refresh.
        var w = new World().Price(10, 4m);
        var zero = World.Recipe(1001, makes: 100, yield: 0, (10, 1));
        var negative = World.Recipe(1002, makes: 101, yield: -2, (10, 1));

        var plan = w.Plan(zero, negative);

        Assert.Equal(4m, plan.Recipes[1001].UnitCost);
        Assert.Equal(4m, plan.Recipes[1002].UnitCost);
    }

    // ---- nesting and sharing ----

    [Fact]
    public void NestedSubCraft_IsFollowedToTheBottom()
    {
        var w = new World().Price(10, 100m).Price(20, 50m).Price(30, 2m);
        w.Sub(1011, makes: 10, yield: 1, (20, 2));          // 10 = 2 x 20
        w.Sub(1021, makes: 20, yield: 2, (30, 3));          // 20 = 3 x 2 / 2 = 3 (buy 50)
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 1));

        var plan = w.Plan(root);

        Assert.Equal(new PartChoice(20, PartSource.Craft, 3m, 1021), plan.Parts[20]);
        Assert.Equal(new PartChoice(10, PartSource.Craft, 6m, 1011), plan.Parts[10]);  // 2 x 3, buy 100
        Assert.Equal(new PartChoice(30, PartSource.Buy, 2m, null), plan.Parts[30]);
        var cost = plan.Recipes[1001];
        Assert.Equal(6m, cost.UnitCost);
        Assert.Equal(new uint[] { 30 }, Sorted(cost.BoughtItemIds));
        Assert.Equal(new uint[] { 1001, 1011, 1021 }, Sorted(cost.CraftedRecipeIds));
        Assert.Equal(new uint[] { 10, 20, 30 }, Sorted(plan.Parts.Keys));            // the root product is not a part
    }

    [Fact]
    public void SharedPart_IsCostedEachTimeItIsUsed_ButListedOnce()
    {
        var w = new World().Price(10, 100m).Price(11, 100m).Price(12, 100m).Price(30, 1m).Price(40, 2m);
        w.Sub(1010, makes: 10, yield: 1, (30, 2), (12, 1)); // 10 = 2 x 1 + 2 = 4
        w.Sub(1011, makes: 11, yield: 1, (30, 3), (12, 1)); // 11 = 3 x 1 + 2 = 5
        w.Sub(1012, makes: 12, yield: 1, (40, 1));          // 12 = 2
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 1), (11, 1));

        var plan = w.Plan(root);

        var cost = plan.Recipes[1001];
        Assert.Equal(9m, cost.UnitCost);                    // 4 + 5
        Assert.Equal(new uint[] { 30, 40 }, Sorted(cost.BoughtItemIds));
        Assert.Equal(new uint[] { 1001, 1010, 1011, 1012 }, Sorted(cost.CraftedRecipeIds));
        Assert.Equal(4, cost.CraftedRecipeIds.Count);       // the step count
    }

    [Fact]
    public void SharedPart_AcrossRoots_IsWorkedOutOnce()
    {
        var w = new World().Price(10, 100m).Price(20, 1m);
        w.Sub(1011, makes: 10, yield: 1, (20, 1));
        var a = World.Recipe(1001, makes: 100, yield: 1, (10, 1));
        var b = World.Recipe(1002, makes: 101, yield: 1, (10, 3));

        var plan = w.Plan(a, b);

        Assert.Equal(1m, plan.Recipes[1001].UnitCost);
        Assert.Equal(3m, plan.Recipes[1002].UnitCost);
        Assert.Equal(1, w.SubRecipeCalls(10));
    }

    // ---- several recipes ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SeveralRecipes_TheCheapestIsChosen_WhateverTheirOrder(bool reversed)
    {
        var w = new World().Price(10, 100m).Price(20, 8m).Price(30, 12m);
        var dear = World.Recipe(1011, makes: 10, yield: 1, (20, 1));  // 8
        var cheap = World.Recipe(1012, makes: 10, yield: 2, (30, 1)); // 12 / 2 = 6
        if (reversed) { w.Sub(cheap); w.Sub(dear); } else { w.Sub(dear); w.Sub(cheap); }
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 1));

        var plan = w.Plan(root);

        Assert.Equal(new PartChoice(10, PartSource.Craft, 6m, 1012), plan.Parts[10]);
        Assert.Equal(new uint[] { 30 }, Sorted(plan.Recipes[1001].BoughtItemIds));
        Assert.Equal(new uint[] { 1001, 1012 }, Sorted(plan.Recipes[1001].CraftedRecipeIds));
    }

    [Fact]
    public void RecipeWithAnUnavailablePart_IsSkipped_ForACostedOne()
    {
        var w = new World().Price(30, 50m);
        w.Sub(1011, makes: 10, yield: 1, (20, 1));          // 20 has no price and no recipe
        w.Sub(1012, makes: 10, yield: 1, (30, 1));          // 50
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 1));

        var plan = w.Plan(root);

        Assert.Equal(new PartChoice(10, PartSource.Craft, 50m, 1012), plan.Parts[10]);
        Assert.Equal(50m, plan.Recipes[1001].UnitCost);
        Assert.Empty(plan.Recipes[1001].UnavailableItemIds);
    }

    // ---- crystals ----

    [Fact]
    public void Crystals_AreCosted_ButNotListedAsBought()
    {
        var w = new World().Price(10, 100m).Price(20, 3m).Price(2, 0.5m).Price(8, 0.25m).Crystal(2).Crystal(8);
        w.Sub(1011, makes: 10, yield: 1, (20, 1), (8, 4)); // 10 = 3 + 4 x 0.25 = 4
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 1), (2, 6));

        var plan = w.Plan(root);

        var cost = plan.Recipes[1001];
        Assert.Equal(7m, cost.UnitCost);                    // 4 + 6 x 0.5
        Assert.Equal(new uint[] { 20 }, Sorted(cost.BoughtItemIds));
        Assert.Equal(new PartChoice(2, PartSource.Buy, 0.5m, null), plan.Parts[2]);
        Assert.Equal(new PartChoice(8, PartSource.Buy, 0.25m, null), plan.Parts[8]);
    }

    [Fact]
    public void Crystal_WithNoPrice_IsUnavailable()
    {
        var w = new World().Price(10, 3m).Crystal(2);
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 1), (2, 6));

        var plan = w.Plan(root);

        Assert.Equal(new PartChoice(2, PartSource.Unavailable, null, null), plan.Parts[2]);
        Assert.Null(plan.Recipes[1001].UnitCost);
        Assert.Equal(new uint[] { 2 }, Sorted(plan.Recipes[1001].UnavailableItemIds));
    }

    // ---- unavailable ----

    [Fact]
    public void NoPriceAndNoRecipe_IsUnavailable_AndTheRecipeCostIsNull()
    {
        var w = new World().Price(20, 3m);
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 1), (20, 2));

        var plan = w.Plan(root);

        Assert.Equal(new PartChoice(10, PartSource.Unavailable, null, null), plan.Parts[10]);
        var cost = plan.Recipes[1001];
        Assert.Null(cost.UnitCost);
        Assert.Equal(new uint[] { 10 }, Sorted(cost.UnavailableItemIds));
        Assert.Equal(new uint[] { 20 }, Sorted(cost.BoughtItemIds));   // still listed for the shopping view
    }

    [Fact]
    public void UnpricedPart_WhoseOnlyRecipeIsUnavailable_IsItselfTheUnavailableItem()
    {
        var w = new World();
        w.Sub(1011, makes: 10, yield: 1, (20, 1));          // 10 has no price; 20 has neither
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 1));

        var plan = w.Plan(root);

        Assert.Equal(new PartChoice(10, PartSource.Unavailable, null, null), plan.Parts[10]);
        Assert.Equal(new uint[] { 10 }, Sorted(plan.Recipes[1001].UnavailableItemIds));
        Assert.Equal(new uint[] { 1001 }, Sorted(plan.Recipes[1001].CraftedRecipeIds));
    }

    // ---- loops ----

    [Fact]
    public void TwoItemLoop_WithNoPrices_IsUnavailable_AndEnds()
    {
        var w = new World();
        w.Sub(1010, makes: 10, yield: 1, (11, 1));
        w.Sub(1011, makes: 11, yield: 1, (10, 1));
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 1));

        var plan = w.Plan(root);

        Assert.Equal(PartSource.Unavailable, plan.Parts[10].Source);
        Assert.Equal(PartSource.Unavailable, plan.Parts[11].Source);
        Assert.Null(plan.Recipes[1001].UnitCost);
    }

    [Fact]
    public void SelfLoop_ItemIsNotCraftedFromItself()
    {
        var w = new World().Price(10, 10m).Price(20, 1m);
        w.Sub(1010, makes: 10, yield: 2, (10, 1), (20, 1)); // inside its own loop 10 is buy only: (10 + 1) / 2 = 5.5
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 1));

        var plan = w.Plan(root);

        Assert.Equal(new PartChoice(10, PartSource.Craft, 5.5m, 1010), plan.Parts[10]);
        Assert.Equal(new uint[] { 10, 20 }, Sorted(plan.Recipes[1001].BoughtItemIds));
        Assert.Equal(new uint[] { 1001, 1010 }, Sorted(plan.Recipes[1001].CraftedRecipeIds));
    }

    [Fact]
    public void RootProduct_IsNotCraftedInsideItsOwnRecipe()
    {
        // 100 is the product; part 10 can be crafted from 100, and 100 can be crafted from 20 for 1.
        // Inside root 1001 crafting 100 again is a loop, so 100 is buy only there: 10 = 2 x 4 = 8.
        // Outside it (the part choices), nothing is on the path: 100 = 1, so 10 = 2 x 1 = 2.
        var w = new World().Price(10, 30m).Price(100, 4m).Price(20, 1m);
        w.Sub(1010, makes: 10, yield: 1, (100, 2));
        w.Sub(1100, makes: 100, yield: 1, (20, 1));
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 1));

        var plan = w.Plan(root);

        Assert.Equal(8m, plan.Recipes[1001].UnitCost);
        Assert.Equal(new uint[] { 100 }, Sorted(plan.Recipes[1001].BoughtItemIds));
        Assert.Equal(new uint[] { 1001, 1010 }, Sorted(plan.Recipes[1001].CraftedRecipeIds));
        Assert.Equal(new PartChoice(10, PartSource.Craft, 2m, 1010), plan.Parts[10]);
        Assert.Equal(new PartChoice(100, PartSource.Craft, 1m, 1100), plan.Parts[100]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoopThroughAnEarlierResult_DoesNotDependOnRootOrder(bool reversed)
    {
        // Item 10 has two recipes: 1011 needs 12, 1012 needs 13 (price 1). Item 12 is crafted from 10 (1020).
        // Unconstrained: 10 = 1 (via 1012), 12 = 1 (via 1020, crafting 10 inside).
        // Inside root 1011 (which makes 10), 12 may not craft 10, so 10 is buy only there: 12 = 50.
        var w = new World().Price(10, 50m).Price(12, 100m).Price(13, 1m);
        w.Sub(1012, makes: 10, yield: 1, (13, 1));
        w.Sub(1020, makes: 12, yield: 1, (10, 1));
        var makesTen = World.Recipe(1011, makes: 10, yield: 1, (12, 1));
        w.Sub(makesTen);
        var usesTwelve = World.Recipe(1009, makes: 900, yield: 1, (12, 1));

        var plan = reversed ? w.Plan(makesTen, usesTwelve) : w.Plan(usesTwelve, makesTen);

        Assert.Equal(1m, plan.Recipes[1009].UnitCost);
        Assert.Equal(new uint[] { 13 }, Sorted(plan.Recipes[1009].BoughtItemIds));
        Assert.Equal(new uint[] { 1009, 1012, 1020 }, Sorted(plan.Recipes[1009].CraftedRecipeIds));

        Assert.Equal(50m, plan.Recipes[1011].UnitCost);
        Assert.Equal(new uint[] { 10 }, Sorted(plan.Recipes[1011].BoughtItemIds));
        Assert.Equal(new uint[] { 1011, 1020 }, Sorted(plan.Recipes[1011].CraftedRecipeIds));

        Assert.Equal(new PartChoice(12, PartSource.Craft, 1m, 1020), plan.Parts[12]);
        Assert.Equal(new PartChoice(10, PartSource.Craft, 1m, 1012), plan.Parts[10]);
    }

    // ---- shape ----

    [Fact]
    public void NoRoots_GivesAnEmptyPlan()
    {
        var plan = new World().Plan();

        Assert.Empty(plan.Parts);
        Assert.Empty(plan.Recipes);
    }

    [Fact]
    public void RecipeWithNoIngredients_CostsNothing()
    {
        var plan = new World().Plan(World.Recipe(1001, makes: 100, yield: 1));

        Assert.Equal(0m, plan.Recipes[1001].UnitCost);
        Assert.Equal(new uint[] { 1001 }, Sorted(plan.Recipes[1001].CraftedRecipeIds));
    }

    [Fact]
    public void ResultItemId_IsCarriedOnTheRecipeCost()
    {
        var plan = new World().Plan(World.Recipe(1001, makes: 100, yield: 1));

        Assert.Equal(1001u, plan.Recipes[1001].RecipeId);
        Assert.Equal(100u, plan.Recipes[1001].ResultItemId);
    }

    // ---- fakes ----

    private static uint[] Sorted(IEnumerable<uint> ids) => ids.OrderBy(i => i).ToArray();

    private sealed class World
    {
        private readonly Dictionary<uint, List<GameRecipe>> recipesByItem = [];
        private readonly Dictionary<uint, decimal> prices = [];
        private readonly HashSet<uint> crystals = [];
        private readonly Dictionary<uint, int> subRecipeCalls = [];

        public static GameRecipe Recipe(uint id, uint makes, int yield, params (uint Item, int Amount)[] ingredients)
            => new(id, makes, "Carpenter", 1, 0, 0, "", false, yield,
                ingredients.Select(i => new GameIngredient(i.Item, i.Amount)).ToList());

        public World Price(uint item, decimal unitCost) { prices[item] = unitCost; return this; }

        public World Crystal(uint item) { crystals.Add(item); return this; }

        public void Sub(uint id, uint makes, int yield, params (uint Item, int Amount)[] ingredients)
            => Sub(Recipe(id, makes, yield, ingredients));

        public void Sub(GameRecipe recipe)
        {
            if (!recipesByItem.TryGetValue(recipe.ResultItemId, out var list))
                recipesByItem[recipe.ResultItemId] = list = [];
            list.Add(recipe);
        }

        public int SubRecipeCalls(uint item) => subRecipeCalls.GetValueOrDefault(item);

        public CostPlan Plan(params GameRecipe[] roots) => CraftCostPlanner.Plan(
            roots,
            item =>
            {
                subRecipeCalls[item] = SubRecipeCalls(item) + 1;
                return recipesByItem.TryGetValue(item, out var list) ? list : [];
            },
            item => prices.TryGetValue(item, out var p) ? p : null,
            crystals.Contains);
    }

    // ---- quantity overload: each part is priced for the units one synthesis of the root needs ----

    [Fact]
    public void Quantity_RootIngredient_IsQuotedAtItsAmount()
    {
        var w = new QuantityWorld().Quote(10, q => 10m + q);   // unit cost 10 + q
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 3));

        var plan = w.Plan(root);

        Assert.Equal(3, w.Asks(10)[0]);
        Assert.Equal(39m, plan.Recipes[1001].UnitCost);         // 3 x (10 + 3)
    }

    [Fact]
    public void Quantity_Parts_IsTheUnitView()
    {
        var w = new QuantityWorld().Quote(10, q => 10m + q);
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 3));

        var plan = w.Plan(root);

        Assert.Equal(new PartChoice(10, PartSource.Buy, 11m, null), plan.Parts[10]);   // 10 + 1, not 10 + 3
        Assert.Equal(new[] { 3, 1 }, w.Asks(10));               // the tree's ask, then the unit view's
    }

    [Fact]
    public void Quantity_TwoOfAYieldThreePart_TakesOneSynthesis()
    {
        var w = new QuantityWorld().Price(10, 100m).Price(30, 3m);
        w.Sub(1011, makes: 10, yield: 3, (30, 4));              // ceil(2 / 3) = 1 synthesis: 30 needed x 4
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 2));

        var plan = w.Plan(root);

        Assert.Equal(4, w.Asks(30)[0]);
        Assert.Equal(8m, plan.Recipes[1001].UnitCost);          // 10 = 4 x 3 / 3 = 4; 2 x 4
    }

    [Fact]
    public void Quantity_SevenOfAYieldThreePart_TakesThreeSyntheses()
    {
        var w = new QuantityWorld().Price(10, 1000m).Quote(30, q => q);   // unit cost = q
        w.Sub(1011, makes: 10, yield: 3, (30, 4));              // ceil(7 / 3) = 3 syntheses: 30 needed x 12
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 7));

        var plan = w.Plan(root);

        Assert.Equal(12, w.Asks(30)[0]);
        Assert.Equal(112m, plan.Recipes[1001].UnitCost);        // 10 = 12 x 4 / 3 = 16; 7 x 16
    }

    [Fact]
    public void Quantity_RootYield_StillDivides_AndTheRootIsOneSynthesis()
    {
        var w = new QuantityWorld().Price(10, 10m);
        var root = World.Recipe(1001, makes: 100, yield: 2, (10, 3));

        var plan = w.Plan(root);

        Assert.Equal(3, w.Asks(10)[0]);                         // one synthesis: 3, not 3 x 2
        Assert.Equal(15m, plan.Recipes[1001].UnitCost);         // 3 x 10 / 2
    }

    [Fact]
    public void Quantity_QuoteRisingWithQuantity_CanFlipBuyToCraft()
    {
        var w = new QuantityWorld().Quote(10, q => 2m * q).Price(20, 5m);
        w.Sub(1011, makes: 10, yield: 1, (20, 1));              // craft 10 = 5 at any quantity
        var few = World.Recipe(1001, makes: 100, yield: 1, (10, 1));    // buy 2 beats craft 5
        var many = World.Recipe(1002, makes: 101, yield: 1, (10, 10));  // buy 20 loses to craft 5

        var plan = w.Plan(few, many);

        Assert.Equal(2m, plan.Recipes[1001].UnitCost);
        Assert.Equal(new uint[] { 10 }, Sorted(plan.Recipes[1001].BoughtItemIds));
        Assert.Equal(new uint[] { 1001 }, Sorted(plan.Recipes[1001].CraftedRecipeIds));
        Assert.Equal(50m, plan.Recipes[1002].UnitCost);         // 10 x 5
        Assert.Equal(new uint[] { 20 }, Sorted(plan.Recipes[1002].BoughtItemIds));
        Assert.Equal(new uint[] { 1002, 1011 }, Sorted(plan.Recipes[1002].CraftedRecipeIds));
    }

    [Fact]
    public void Quantity_SameQuantityAcrossRoots_IsWorkedOutOnce_ADifferentOneAgain()
    {
        var w = new QuantityWorld().Quote(10, q => q);
        var a = World.Recipe(1001, makes: 100, yield: 1, (10, 3));
        var b = World.Recipe(1002, makes: 101, yield: 1, (10, 3));
        var c = World.Recipe(1003, makes: 102, yield: 1, (10, 5));

        var plan = w.Plan(a, b, c);

        Assert.Equal(1, w.AskCount(10, 3));
        Assert.Equal(1, w.AskCount(10, 5));
        Assert.Equal(9m, plan.Recipes[1001].UnitCost);          // 3 x 3
        Assert.Equal(9m, plan.Recipes[1002].UnitCost);
        Assert.Equal(25m, plan.Recipes[1003].UnitCost);         // 5 x 5
    }

    [Fact]
    public void Quantity_NotesFromADeepBoughtPartAndACrystal_ReachTheRoot()
    {
        var w = new QuantityWorld().Price(10, 100m).Price(30, 1m, BuyNote.ShortSupply)
            .Price(2, 0.5m, BuyNote.UnitPriceFallback).Crystal(2);
        w.Sub(1011, makes: 10, yield: 1, (30, 2), (2, 3));      // craft 10 = 2 + 1.5 = 3.5, buy 100
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 1));

        var plan = w.Plan(root);

        Assert.Equal(3.5m, plan.Recipes[1001].UnitCost);
        Assert.Equal(BuyNote.ShortSupply | BuyNote.UnitPriceFallback, plan.Recipes[1001].Notes);
    }

    [Fact]
    public void Quantity_NotesFromALosingOption_DoNotReachTheRoot()
    {
        var w = new QuantityWorld()
            .Price(10, 100m, BuyNote.ShortSupply).Price(20, 5m)          // 10: noted buy loses to craft
            .Price(11, 1m).Price(21, 5m, BuyNote.UnitPriceFallback);     // 11: clean buy beats noted craft
        w.Sub(1011, makes: 10, yield: 1, (20, 1));
        w.Sub(1012, makes: 11, yield: 1, (21, 1));
        var crafts = World.Recipe(1001, makes: 100, yield: 1, (10, 1));
        var buys = World.Recipe(1002, makes: 101, yield: 1, (11, 1));

        var plan = w.Plan(crafts, buys);

        Assert.Equal(new uint[] { 1001, 1011 }, Sorted(plan.Recipes[1001].CraftedRecipeIds));
        Assert.Equal(BuyNote.None, plan.Recipes[1001].Notes);
        Assert.Equal(new uint[] { 11 }, Sorted(plan.Recipes[1002].BoughtItemIds));
        Assert.Equal(BuyNote.None, plan.Recipes[1002].Notes);
    }

    [Fact]
    public void Quantity_HugeQuantities_AreClampedToIntMax()
    {
        var w = new QuantityWorld().Price(30, 1m);
        w.Sub(1011, makes: 10, yield: 1, (30, 50_000));         // 50,000 x 50,000 needed: past int.MaxValue
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 50_000));

        var plan = w.Plan(root);

        Assert.Equal(int.MaxValue, w.Asks(30)[0]);
        Assert.Equal(2_500_000_000m, plan.Recipes[1001].UnitCost);   // 10 = 50,000; 50,000 x 50,000
    }

    [Fact]
    public void Quantity_TwoItemLoop_WithNoPrices_IsUnavailable_AndEnds()
    {
        var w = new QuantityWorld();
        w.Sub(1010, makes: 10, yield: 1, (11, 2));              // quantities double round the loop
        w.Sub(1011, makes: 11, yield: 1, (10, 2));
        var root = World.Recipe(1001, makes: 100, yield: 1, (10, 2));

        var plan = w.Plan(root);

        Assert.Equal(PartSource.Unavailable, plan.Parts[10].Source);
        Assert.Equal(PartSource.Unavailable, plan.Parts[11].Source);
        Assert.Null(plan.Recipes[1001].UnitCost);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Quantity_LoopThroughAnEarlierResult_DoesNotDependOnRootOrder(bool reversed)
    {
        // Same shape and numbers as LoopThroughAnEarlierResult_DoesNotDependOnRootOrder, on the quantity overload.
        var w = new QuantityWorld().Price(10, 50m).Price(12, 100m).Price(13, 1m);
        w.Sub(1012, makes: 10, yield: 1, (13, 1));
        w.Sub(1020, makes: 12, yield: 1, (10, 1));
        var makesTen = World.Recipe(1011, makes: 10, yield: 1, (12, 1));
        w.Sub(makesTen);
        var usesTwelve = World.Recipe(1009, makes: 900, yield: 1, (12, 1));

        var plan = reversed ? w.Plan(makesTen, usesTwelve) : w.Plan(usesTwelve, makesTen);

        Assert.Equal(1m, plan.Recipes[1009].UnitCost);
        Assert.Equal(new uint[] { 13 }, Sorted(plan.Recipes[1009].BoughtItemIds));
        Assert.Equal(new uint[] { 1009, 1012, 1020 }, Sorted(plan.Recipes[1009].CraftedRecipeIds));

        Assert.Equal(50m, plan.Recipes[1011].UnitCost);
        Assert.Equal(new uint[] { 10 }, Sorted(plan.Recipes[1011].BoughtItemIds));
        Assert.Equal(new uint[] { 1011, 1020 }, Sorted(plan.Recipes[1011].CraftedRecipeIds));

        Assert.Equal(new PartChoice(12, PartSource.Craft, 1m, 1020), plan.Parts[12]);
        Assert.Equal(new PartChoice(10, PartSource.Craft, 1m, 1012), plan.Parts[10]);
    }

    /// <summary>A world for the quantity overload: quotes may depend on the quantity, and every ask is recorded.</summary>
    private sealed class QuantityWorld
    {
        private readonly Dictionary<uint, List<GameRecipe>> recipesByItem = [];
        private readonly Dictionary<uint, (Func<int, decimal> UnitCost, BuyNote Notes)> quotes = [];
        private readonly HashSet<uint> crystals = [];
        private readonly List<(uint Item, int Quantity)> asks = [];

        public QuantityWorld Price(uint item, decimal unitCost, BuyNote notes = BuyNote.None)
            => Quote(item, _ => unitCost, notes);

        public QuantityWorld Quote(uint item, Func<int, decimal> unitCost, BuyNote notes = BuyNote.None)
        {
            quotes[item] = (unitCost, notes);
            return this;
        }

        public QuantityWorld Crystal(uint item) { crystals.Add(item); return this; }

        public void Sub(uint id, uint makes, int yield, params (uint Item, int Amount)[] ingredients)
            => Sub(World.Recipe(id, makes, yield, ingredients));

        public void Sub(GameRecipe recipe)
        {
            if (!recipesByItem.TryGetValue(recipe.ResultItemId, out var list))
                recipesByItem[recipe.ResultItemId] = list = [];
            list.Add(recipe);
        }

        /// <summary>The quantities an item was quoted for, in the order asked.</summary>
        public int[] Asks(uint item) => asks.Where(a => a.Item == item).Select(a => a.Quantity).ToArray();

        public int AskCount(uint item, int quantity) => asks.Count(a => a.Item == item && a.Quantity == quantity);

        public CostPlan Plan(params GameRecipe[] roots) => CraftCostPlanner.Plan(
            roots,
            item => recipesByItem.TryGetValue(item, out var list) ? list : [],
            (item, quantity) =>
            {
                asks.Add((item, quantity));
                return quotes.TryGetValue(item, out var q) ? new BuyQuote(q.UnitCost(quantity), q.Notes) : null;
            },
            crystals.Contains);
    }
}
