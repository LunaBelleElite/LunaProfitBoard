using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class ItemCacheTests
{
    [Fact]
    public void EachId_IsReadOnce_IncludingMissingOnes()
    {
        var reads = new List<uint>();
        var cache = new ItemCache(id =>
        {
            reads.Add(id);
            return id == 1 ? new GameItem(1, "A", 0, "", 0, "", true, false) : null;
        });

        Assert.Equal("A", cache.Get(1)!.Name);
        Assert.Equal("A", cache.Get(1)!.Name);
        Assert.Null(cache.Get(2));
        Assert.Null(cache.Get(2));

        Assert.Equal(new uint[] { 1, 2 }, reads);
    }
}
