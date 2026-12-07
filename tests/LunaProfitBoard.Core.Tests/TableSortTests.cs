using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class TableSortTests
{
    private static readonly (string Name, int Key)[] Rows = [("a", 2), ("b", 1), ("c", 2), ("d", 1)];

    [Fact]
    public void Ascending_orders_by_key_and_keeps_tie_order()
    {
        var r = TableSort.Order(Rows, (x, y) => x.Key.CompareTo(y.Key), true);
        Assert.Equal(["b", "d", "a", "c"], r.Select(x => x.Name).ToArray());
    }

    [Fact]
    public void Descending_reverses_the_comparison_but_keeps_tie_order()
    {
        var r = TableSort.Order(Rows, (x, y) => x.Key.CompareTo(y.Key), false);
        Assert.Equal(["a", "c", "b", "d"], r.Select(x => x.Name).ToArray());
    }

    [Fact]
    public void Null_comparison_returns_the_original_order_as_a_new_list()
    {
        var r = TableSort.Order(Rows, null, true);
        Assert.Equal(["a", "b", "c", "d"], r.Select(x => x.Name).ToArray());
        Assert.NotSame(Rows, r);
    }

    [Fact]
    public void CompareText_ignores_case_and_treats_null_as_empty()
    {
        Assert.Equal(0, TableSort.CompareText("abc", "ABC"));
        Assert.True(TableSort.CompareText(null, "a") < 0);
        Assert.Equal(0, TableSort.CompareText(null, ""));
    }
}
