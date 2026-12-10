using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Builds the board rows from recipes, costs and market figures.</summary>
public static class BoardCalculator
{
    /// <summary>Builds one normal quality row per root recipe, plus a high quality row when the item can be high quality.</summary>
    /// <param name="roots">The root recipes.</param>
    /// <param name="plan">The cost plan.</param>
    /// <param name="market">Market figures for an item, or null if none.</param>
    /// <param name="item">Game data for an item, or null if none.</param>
    /// <param name="earlierMedian">The median earlier lowest listing for an item and quality, or null.</param>
    /// <param name="now">The current time.</param>
    public static IReadOnlyList<BoardRow> Build(
        IReadOnlyList<GameRecipe> roots,
        CostPlan plan,
        Func<uint, ItemMarket?> market,
        Func<uint, GameItem?> item,
        Func<uint, Quality, long?> earlierMedian,
        DateTimeOffset now)
    {
        var rows = new List<BoardRow>();
        foreach (var recipe in roots)
        {
            var gameItem = item(recipe.ResultItemId);
            if (gameItem is null)
            {
                continue;
            }

            plan.Recipes.TryGetValue(recipe.Id, out var cost);
            var itemMarket = market(recipe.ResultItemId);
            var materials = MaterialSpikeInputs(cost, market);

            rows.Add(BuildRow(recipe, gameItem, Quality.Nq, cost, itemMarket, materials, earlierMedian, now));
            if (gameItem.CanBeHq)
            {
                rows.Add(BuildRow(recipe, gameItem, Quality.Hq, cost, itemMarket, materials, earlierMedian, now));
            }
        }

        return rows;
    }

    private static BoardRow BuildRow(
        GameRecipe recipe,
        GameItem gameItem,
        Quality quality,
        RecipeCost? cost,
        ItemMarket? itemMarket,
        IReadOnlyList<SpikeInput> materials,
        Func<uint, Quality, long?> earlierMedian,
        DateTimeOffset now)
    {
        var figures = itemMarket?.For(quality) ?? QualityMarket.Empty;
        var flags = RowFlags.None;

        long? sell = null;
        if (figures.MinListing.World is long listing)
        {
            sell = SaleMath.Undercut(listing);
        }
        else if (figures.AverageSale.World is double average)
        {
            sell = SaleMath.FromAverage(average);
            flags |= RowFlags.SellFromAverage;
        }
        else
        {
            flags |= RowFlags.NoSellPrice;
        }

        long? tax = sell is null ? null : SaleMath.SellTax(sell.Value);
        long? net = sell is null ? null : sell.Value - tax!.Value;

        var unitCost = cost?.UnitCost;
        if (unitCost is null)
        {
            flags |= RowFlags.CostUnknown;
        }
        else
        {
            if (cost!.Notes.HasFlag(BuyNote.UnitPriceFallback))
            {
                flags |= RowFlags.UnitPriceFallback;
            }

            if (cost.Notes.HasFlag(BuyNote.ShortSupply))
            {
                flags |= RowFlags.ShortSupply;
            }
        }

        decimal? profit = net is null || unitCost is null ? null : net.Value - unitCost.Value;
        decimal? margin = profit is null ? null : SaleMath.MarginPercent(profit.Value, net!.Value);

        var uploadTime = itemMarket?.HomeUploadTime;
        var product = new SpikeInput(figures.MinListing.World, figures.AverageSale.World);
        flags |= WarningFlags.Compute(
            figures.SalesPerDay.World,
            uploadTime,
            now,
            product,
            materials,
            earlierMedian(recipe.ResultItemId, quality));

        return new BoardRow(
            gameItem.Id,
            gameItem.Name,
            quality,
            recipe.Id,
            recipe.CraftJob,
            recipe.Level,
            recipe.MasterBookId != 0,
            recipe.IsExpert,
            sell,
            tax,
            net,
            unitCost,
            profit,
            margin,
            figures.SalesPerDay.World,
            figures.SalesPerDay.DataCenter,
            figures.AverageSale.World,
            cost?.BoughtItemIds.Count,
            cost?.CraftedRecipeIds.Count ?? 0,
            uploadTime is null ? null : now - uploadTime.Value,
            flags,
            recipe.MasterBookId,
            recipe.MasterBookName);
    }

    /// <summary>For each bought material, the cheaper quality's data center listing paired with that quality's data center average.</summary>
    private static IReadOnlyList<SpikeInput> MaterialSpikeInputs(RecipeCost? cost, Func<uint, ItemMarket?> market)
    {
        var inputs = new List<SpikeInput>();
        if (cost is null)
        {
            return inputs;
        }

        foreach (var id in cost.BoughtItemIds)
        {
            var m = market(id);
            if (m is null)
            {
                continue;
            }

            var nq = m.Nq;
            var hq = m.Hq;
            var pick = nq.MinListing.DataCenter is long n && (hq.MinListing.DataCenter is not long h || n <= h) ? nq : hq;
            inputs.Add(new SpikeInput(pick.MinListing.DataCenter, pick.AverageSale.DataCenter));
        }

        return inputs;
    }
}
