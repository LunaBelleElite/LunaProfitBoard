using System.Collections.Concurrent;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class SingleRunTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    private readonly ConcurrentQueue<string> lines = new();
    private readonly ConcurrentQueue<Exception> errors = new();

    private SingleRun Create(TimeSpan? disposeWait = null) => new(lines.Enqueue, errors.Enqueue, disposeWait ?? Limit);

    private static void Finish(SingleRun run) => Assert.True(run.Current!.Wait(Limit));

    [Fact]
    public void Start_ReturnsWhileTheWorkIsStillRunning()
    {
        using var release = new ManualResetEventSlim();
        using var run = Create();

        Assert.True(run.TryStart((_, _) => release.Wait(Limit)));
        Assert.False(run.Current!.IsCompleted);

        release.Set();
        Finish(run);
    }

    [Fact]
    public void LinesFromTheWork_AreLogged()
    {
        using var run = Create();

        run.TryStart((log, _) => log("hello"));
        Finish(run);

        Assert.Equal(new[] { "hello" }, lines);
        Assert.Empty(errors);
    }

    [Fact]
    public void SecondStartWhileRunning_IsRefusedWithALogLine()
    {
        using var release = new ManualResetEventSlim();
        using var run = Create();
        var secondRan = false;
        run.TryStart((_, _) => release.Wait(Limit));
        var first = run.Current;

        Assert.False(run.TryStart((_, _) => secondRan = true));
        Assert.Same(first, run.Current);
        Assert.Equal(new[] { "A probe is already running." }, lines);

        release.Set();
        Finish(run);
        Assert.False(secondRan);
    }

    [Fact]
    public void AfterARunEnds_AnotherCanStart()
    {
        using var run = Create();
        run.TryStart((log, _) => log("one"));
        Finish(run);

        Assert.True(run.TryStart((log, _) => log("two")));
        Finish(run);

        Assert.Equal(new[] { "one", "two" }, lines);
    }

    [Fact]
    public void ExceptionInTheWork_IsCaughtAndLogged()
    {
        using var run = Create();

        run.TryStart((_, _) => throw new InvalidOperationException("boom"));
        Finish(run);

        Assert.Equal("boom", Assert.Single(errors).Message);
    }

    [Fact]
    public void CancellationNotAskedFor_IsStillAnError()
    {
        using var run = Create();

        run.TryStart((_, _) => throw new OperationCanceledException("timed out"));
        Finish(run);

        Assert.Equal("timed out", Assert.Single(errors).Message);
    }

    [Fact]
    public void Dispose_CancelsAndWaitsForTheWork()
    {
        var run = Create();
        using var started = new ManualResetEventSlim();
        var sawCancel = false;
        var ended = false;
        run.TryStart((_, cancel) =>
        {
            started.Set();
            sawCancel = cancel.WaitHandle.WaitOne(Limit);
            Thread.Sleep(100);
            ended = true;
            cancel.ThrowIfCancellationRequested();
        });
        Assert.True(started.Wait(Limit));

        run.Dispose();

        Assert.True(ended);
        Assert.True(sawCancel);
        Assert.Empty(errors);
        Assert.Empty(lines);
    }

    [Fact]
    public void Dispose_GivesUpWaiting_AndNoLineIsLoggedAfterwards()
    {
        var run = Create(TimeSpan.FromMilliseconds(50));
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var wentOn = false;
        run.TryStart((log, _) =>
        {
            started.Set();
            release.Wait(Limit);
            log("late");
            wentOn = true;
        });
        Assert.True(started.Wait(Limit));

        run.Dispose();
        Assert.False(run.Current!.IsCompleted);
        release.Set();
        Finish(run);

        Assert.Empty(lines);
        Assert.False(wentOn);
        Assert.Empty(errors);
    }

    [Fact]
    public void ErrorAfterDispose_IsNotLogged()
    {
        var run = Create(TimeSpan.FromMilliseconds(50));
        using var release = new ManualResetEventSlim();
        run.TryStart((_, _) =>
        {
            release.Wait(Limit);
            throw new InvalidOperationException("late");
        });

        run.Dispose();
        release.Set();
        Finish(run);

        Assert.Empty(errors);
    }

    [Fact]
    public void StartAfterDispose_DoesNothing()
    {
        var run = Create();
        run.Dispose();

        Assert.False(run.TryStart((log, _) => log("no")));
        Assert.Null(run.Current);
        Assert.Empty(lines);
    }
}
