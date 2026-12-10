using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Prices a quantity of a material from its listings.</summary>
public static class ListingPricer
{
    /// <summary>Quotes the cost of buying a quantity from a ladder of listings.</summary>
    /// <param name="ladder">The listings.</param>
    /// <param name="quantity">Units needed; below 1 counts as 1.</param>
    /// <returns>The quote, or null when no listing is usable.</returns>
    public static BuyQuote? Quote(IReadOnlyList<MaterialListing> ladder, int quantity)
    {
        var usable = ladder.Where(l => l.PricePerUnit > 0 && l.Quantity > 0)
            .OrderBy(l => l.PricePerUnit).ToList();
        if (usable.Count == 0)
            return null;

        long needed = Math.Max(1, quantity);
        long remaining = needed;
        long total = 0;
        foreach (var listing in usable)
        {
            if (remaining == 0)
                break;
            long take = Math.Min(remaining, listing.Quantity);
            total += take * listing.PricePerUnit;
            remaining -= take;
        }

        var notes = BuyNote.None;
        if (remaining > 0)
        {
            total += remaining * usable[^1].PricePerUnit;
            notes = BuyNote.ShortSupply;
        }

        return new BuyQuote(SaleMath.BuyUnitCost(total) / needed, notes);
    }
}
