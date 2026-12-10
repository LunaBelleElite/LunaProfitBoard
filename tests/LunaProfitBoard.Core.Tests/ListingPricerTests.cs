using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class ListingPricerTests
{
    private static MaterialListing L(long price, int qty) => new(price, qty);

    [Fact]
    public void OneListingCoversQuantity_PricesAtItsPrice()
    {
        var q = ListingPricer.Quote([L(100, 50)], 5);
        Assert.Equal(105m, q!.UnitCost);
        Assert.Equal(BuyNote.None, q.Notes);
    }

    [Fact]
    public void WalksAcrossTwoListings_LastTakenPartially()
    {
        // 1@10 + 2@100 = 210 gil, x1.05 = 220.5, /3 = 73.5
        var q = ListingPricer.Quote([L(10, 1), L(100, 99)], 3);
        Assert.Equal(73.5m, q!.UnitCost);
        Assert.Equal(BuyNote.None, q.Notes);
    }

    [Fact]
    public void UnsortedInput_GivesTheSameAnswerAsSorted()
    {
        var q = ListingPricer.Quote([L(100, 99), L(10, 1)], 3);
        Assert.Equal(73.5m, q!.UnitCost);
    }

    [Theory]
    [InlineData(0L, 5)]
    [InlineData(-3L, 5)]
    [InlineData(1L, 0)]
    [InlineData(1L, -2)]
    public void UnusableListings_AreIgnored(long price, int qty)
    {
        var q = ListingPricer.Quote([L(price, qty), L(100, 10)], 2);
        Assert.Equal(105m, q!.UnitCost);
        Assert.Equal(BuyNote.None, q.Notes);
    }

    [Fact]
    public void EmptyLadder_IsNull() => Assert.Null(ListingPricer.Quote([], 3));

    [Fact]
    public void OnlyUnusableListings_IsNull() => Assert.Null(ListingPricer.Quote([L(0, 5), L(5, 0)], 3));

    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    public void QuantityBelowOne_CountsAsOne(int quantity)
    {
        var q = ListingPricer.Quote([L(10, 1), L(100, 99)], quantity);
        Assert.Equal(10.5m, q!.UnitCost);
    }

    [Fact]
    public void Shortfall_PricesMissingUnitsAtHighestPrice_AndFlagsShortSupply()
    {
        // (20 + 3x10) x 1.05 / 5 = 10.5
        var q = ListingPricer.Quote([L(10, 2)], 5);
        Assert.Equal(10.5m, q!.UnitCost);
        Assert.Equal(BuyNote.ShortSupply, q.Notes);
    }

    [Fact]
    public void Shortfall_UsesHighestPriceNotLastSupplied()
    {
        // (5 + 9 + 2x9) x 1.05 / 4 = 8.4
        var q = ListingPricer.Quote([L(9, 1), L(5, 1)], 4);
        Assert.Equal(8.4m, q!.UnitCost);
        Assert.Equal(BuyNote.ShortSupply, q.Notes);
    }

    [Fact]
    public void ExactCover_SetsNoNote()
    {
        var q = ListingPricer.Quote([L(10, 2), L(20, 3)], 5);
        Assert.Equal((20m + 60m) * 1.05m / 5m, q!.UnitCost);
        Assert.Equal(BuyNote.None, q.Notes);
    }

    [Fact]
    public void LargeTotals_DoNotOverflow()
    {
        // 999,999,999 x 9,999 overflows int and still fits long; unit = 999,999,999 x 1.05
        var q = ListingPricer.Quote([L(999_999_999, 9_999)], 9_999);
        Assert.Equal(1_049_999_998.95m, q!.UnitCost);
        Assert.Equal(BuyNote.None, q.Notes);
    }
}
