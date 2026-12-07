using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class NameIndexTests
{
    [Fact]
    public void Find_IgnoresCaseAndSurroundingSpaces()
    {
        var index = new NameIndex(new[] { (5u, " Iron Ingot ") });

        Assert.Equal(5u, index.Find("iron ingot"));
        Assert.Equal(5u, index.Find("  IRON INGOT  "));
    }

    [Fact]
    public void RepeatedName_KeepsTheFirstRow()
        => Assert.Equal(3u, new NameIndex(new[] { (3u, "Twin"), (9u, "twin") }).Find("Twin"));

    [Fact]
    public void UnknownAndBlankNames_FindNothing()
    {
        var index = new NameIndex(new[] { (1u, ""), (2u, "  "), (3u, "Real") });

        Assert.Null(index.Find(""));
        Assert.Null(index.Find("   "));
        Assert.Null(index.Find("Nope"));
    }

    [Fact]
    public void Rows_AreReadOnceForAnyNumberOfLookups()
    {
        var passes = 0;
        IEnumerable<(uint, string)> Rows()
        {
            passes++;
            yield return (1u, "A");
            yield return (2u, "B");
        }

        var index = new NameIndex(Rows());
        index.Find("A");
        index.Find("B");
        index.Find("C");

        Assert.Equal(1, passes);
    }

    [Fact]
    public void Cancel_StopsReadingRows()
    {
        using var source = new CancellationTokenSource();
        var read = 0;
        IEnumerable<(uint, string)> Rows()
        {
            for (uint i = 1; i <= 10; i++)
            {
                read++;
                source.Cancel();
                yield return (i, "x");
            }
        }

        Assert.Throws<OperationCanceledException>(() => new NameIndex(Rows(), source.Token));
        Assert.Equal(1, read);
    }
}
