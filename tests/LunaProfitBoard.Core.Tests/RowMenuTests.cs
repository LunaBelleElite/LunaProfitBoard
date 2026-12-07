using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>The right-click row menu's decisions: what is copied, the Universalis URL, and the check throttle.</summary>
public class RowMenuTests
{
    [Fact]
    public void Copy_name_is_the_plain_name_without_markers()
    {
        var row = TestRows.Full(5, "Iron Ingot") with { IsMasterBook = true, IsExpert = true, Quality = Quality.Hq };

        Assert.Equal("Iron Ingot", RowMenu.CopyName(row));
        Assert.Equal("Iron Ingot [master book] [expert]", RowFormat.ItemLabel(row));
    }

    [Theory]
    [InlineData(5u, "https://universalis.app/market/5")]
    [InlineData(36118u, "https://universalis.app/market/36118")]
    [InlineData(4294967295u, "https://universalis.app/market/4294967295")]
    public void Universalis_url_is_the_market_page_of_the_id(uint id, string expected)
        => Assert.Equal(expected, RowMenu.UniversalisUrl(id));

    [Fact]
    public void Universalis_url_ends_in_digits_only()
        => Assert.Matches(@"^https://universalis\.app/market/\d+$", RowMenu.UniversalisUrl(1234567));

    [Fact]
    public void Gate_is_due_first_then_only_after_the_interval()
    {
        var gate = new IntervalGate(TimeSpan.FromSeconds(5));
        var t = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.True(gate.Due(t));
        Assert.False(gate.Due(t.AddSeconds(1)));
        Assert.False(gate.Due(t.AddSeconds(4.9)));
        Assert.True(gate.Due(t.AddSeconds(5)));
        Assert.False(gate.Due(t.AddSeconds(9)));
        Assert.True(gate.Due(t.AddSeconds(10)));
    }
}
