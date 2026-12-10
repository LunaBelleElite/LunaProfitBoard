namespace LunaProfitBoard.Core.Models;

/// <summary>One market listing of a material.</summary>
/// <param name="PricePerUnit">Price per unit, before the buyer's tax.</param>
/// <param name="Quantity">Units in the listing.</param>
public sealed record MaterialListing(long PricePerUnit, int Quantity);

/// <summary>The listings of one item.</summary>
/// <param name="ItemId">The item id.</param>
/// <param name="Listings">Its listings; may be empty.</param>
public sealed record MaterialListings(uint ItemId, IReadOnlyList<MaterialListing> Listings);

/// <summary>The result of fetching listings for a set of items.</summary>
/// <param name="Items">Every item that came back from a successful chunk, including ones with an empty list.</param>
/// <param name="FailedItemIds">Items of chunks that failed.</param>
public sealed record ListingsResponse(IReadOnlyList<MaterialListings> Items, IReadOnlyList<uint> FailedItemIds);

/// <summary>A Universalis data center.</summary>
/// <param name="Name">The data center name.</param>
/// <param name="Region">Its region.</param>
/// <param name="WorldIds">The ids of its worlds.</param>
public sealed record UniversalisDataCenter(string Name, string Region, IReadOnlyList<uint> WorldIds);

/// <summary>Notes from pricing a bought part.</summary>
[Flags]
public enum BuyNote
{
    /// <summary>No notes.</summary>
    None = 0,

    /// <summary>Priced at the single cheapest listing because the listings could not be fetched.</summary>
    UnitPriceFallback = 1,

    /// <summary>Fewer units are listed than needed.</summary>
    ShortSupply = 2,
}

/// <summary>What buying a quantity of a material costs.</summary>
/// <param name="UnitCost">Cost per unit, including the buyer's tax.</param>
/// <param name="Notes">Notes from pricing.</param>
public sealed record BuyQuote(decimal UnitCost, BuyNote Notes);
