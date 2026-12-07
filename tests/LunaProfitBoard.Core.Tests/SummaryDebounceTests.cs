using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>When the search summary is recomputed: after the controls settle, once per change, never for a stale answer.</summary>
public class SummaryDebounceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(300);

    private static SummaryDebounce<string> Gate() => new(Delay);

    [Fact]
    public void Nothing_starts_until_the_key_has_been_steady_for_the_delay()
    {
        var gate = Gate();

        Assert.False(gate.Poll("a", T0));
        Assert.False(gate.Poll("a", T0 + TimeSpan.FromMilliseconds(299)));
        Assert.True(gate.Poll("a", T0 + Delay));
        Assert.Equal(1, gate.Stamp);
    }

    [Fact]
    public void A_start_happens_once_per_key()
    {
        var gate = Gate();
        gate.Poll("a", T0);
        Assert.True(gate.Poll("a", T0 + Delay));

        Assert.False(gate.Poll("a", T0 + Delay + TimeSpan.FromSeconds(5)));
        Assert.False(gate.Poll("a", T0 + Delay + TimeSpan.FromSeconds(60)));
        Assert.Equal(1, gate.Stamp);
    }

    [Fact]
    public void Every_change_restarts_the_wait()
    {
        var gate = Gate();
        gate.Poll("a", T0);
        gate.Poll("b", T0 + TimeSpan.FromMilliseconds(250));

        Assert.False(gate.Poll("b", T0 + TimeSpan.FromMilliseconds(500)));
        Assert.True(gate.Poll("b", T0 + TimeSpan.FromMilliseconds(550)));
        Assert.Equal(1, gate.Stamp);
    }

    [Fact]
    public void A_new_key_after_a_start_starts_again_with_a_new_stamp()
    {
        var gate = Gate();
        gate.Poll("a", T0);
        gate.Poll("a", T0 + Delay);

        var t = T0 + TimeSpan.FromSeconds(10);
        Assert.False(gate.Poll("b", t));
        Assert.True(gate.Poll("b", t + Delay));
        Assert.Equal(2, gate.Stamp);
    }

    [Fact]
    public void Going_back_to_the_key_already_computed_needs_no_new_computation()
    {
        var gate = Gate();
        gate.Poll("a", T0);
        gate.Poll("a", T0 + Delay);

        var t = T0 + TimeSpan.FromSeconds(10);
        gate.Poll("b", t);
        Assert.False(gate.Poll("a", t + TimeSpan.FromSeconds(1)));
        Assert.False(gate.Poll("a", t + TimeSpan.FromSeconds(9)));
        Assert.Equal(1, gate.Stamp);
        Assert.True(gate.IsCurrent("a", 1));
    }

    [Fact]
    public void An_answer_counts_only_for_the_latest_start_and_the_key_it_was_started_for()
    {
        var gate = Gate();
        Assert.False(gate.IsCurrent("a", 0));

        gate.Poll("a", T0);
        gate.Poll("a", T0 + Delay);
        Assert.True(gate.IsCurrent("a", 1));
        Assert.False(gate.IsCurrent("a", 0));
        Assert.False(gate.IsCurrent("a", 2));
        Assert.False(gate.IsCurrent("b", 1));

        var t = T0 + TimeSpan.FromSeconds(10);
        gate.Poll("b", t);
        gate.Poll("b", t + Delay);
        Assert.False(gate.IsCurrent("a", 1));
        Assert.True(gate.IsCurrent("b", 2));
    }

    [Fact]
    public void While_the_key_is_changing_the_old_answer_is_not_current_for_the_new_key()
    {
        var gate = Gate();
        gate.Poll("a", T0);
        gate.Poll("a", T0 + Delay);

        gate.Poll("b", T0 + TimeSpan.FromSeconds(1));

        Assert.False(gate.IsCurrent("b", 1));
    }
}
