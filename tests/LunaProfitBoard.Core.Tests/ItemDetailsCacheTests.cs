using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class ItemDetailsCacheTests
{
    private readonly List<uint> reads = new();

    private static ItemDetails Item(uint id) => new(
        id, "Item " + id, 0, 1, "", "", false, 0, 0, "", 0, 0, false, 0, 0, 0, 0, 0, [], [], 0, false, 0, false, false,
        false, [], 0, "");

    private ItemDetailsCache Cache() => new(id =>
    {
        reads.Add(id);
        return id == 404 ? null : Item(id);
    });

    [Fact]
    public void An_item_is_read_once()
    {
        var cache = Cache();

        var first = cache.Get(5);
        var second = cache.Get(5);

        Assert.Equal("Item 5", first?.Name);
        Assert.Same(first, second);
        Assert.Equal(new uint[] { 5 }, reads);
    }

    [Fact]
    public void A_missing_item_is_read_once_and_stays_null()
    {
        var cache = Cache();

        Assert.Null(cache.Get(404));
        Assert.Null(cache.Get(404));
        Assert.Equal(new uint[] { 404 }, reads);
    }

    [Fact]
    public void Two_items_are_read_and_kept_separately()
    {
        var cache = Cache();

        Assert.Equal("Item 5", cache.Get(5)?.Name);
        Assert.Equal("Item 6", cache.Get(6)?.Name);
        Assert.Equal("Item 5", cache.Get(5)?.Name);
        Assert.Equal(new uint[] { 5, 6 }, reads);
    }
}
