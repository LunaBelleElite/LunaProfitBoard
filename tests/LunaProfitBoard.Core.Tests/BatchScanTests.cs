using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class BatchScanTests
{
    [Fact]
    public void Each_step_checks_at_most_the_budget_in_order()
    {
        var asked = new List<uint>();
        var scan = new BatchScan([1, 2, 3, 4, 5]);
        Assert.False(scan.Step(id => { asked.Add(id); return id % 2 == 1; }, 2));
        Assert.Equal([1u, 2u], asked);
        Assert.Equal(2, scan.Checked);
        Assert.False(scan.Step(id => { asked.Add(id); return id % 2 == 1; }, 2));
        Assert.True(scan.Step(id => { asked.Add(id); return id % 2 == 1; }, 2));
        Assert.Equal([1u, 2u, 3u, 4u, 5u], asked);
        Assert.Equal(new HashSet<uint> { 1, 3, 5 }, scan.Result());
    }

    [Fact]
    public void A_budget_below_one_still_makes_progress()
    {
        var scan = new BatchScan([9]);
        Assert.True(scan.Step(_ => true, 0));
    }

    [Fact]
    public void An_empty_list_is_done_at_once()
        => Assert.True(new BatchScan([]).Done);

    [Fact]
    public void Result_is_a_copy()
    {
        var scan = new BatchScan([1]);
        scan.Step(_ => true, 10);
        var first = (HashSet<uint>)scan.Result();
        first.Clear();
        Assert.Single(scan.Result());
    }
}
