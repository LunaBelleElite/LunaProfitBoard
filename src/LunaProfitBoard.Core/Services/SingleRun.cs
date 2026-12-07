namespace LunaProfitBoard.Core.Services;

/// <summary>
/// Runs one piece of work at a time on a background task. Disposing cancels it, waits briefly, and guarantees
/// that nothing is logged afterwards, even if the work is still running.
/// </summary>
public sealed class SingleRun : IDisposable
{
    private readonly Action<string> info;
    private readonly Action<Exception> error;
    private readonly TimeSpan disposeWait;
    private readonly CancellationTokenSource cancel = new();

    // Guards the fields below; the log is only written while holding it and never after Dispose.
    private readonly object gate = new();
    private Task? current;
    private bool disposed;

    /// <summary>The two log writers, and the longest <see cref="Dispose"/> waits for running work.</summary>
    public SingleRun(Action<string> info, Action<Exception> error, TimeSpan disposeWait)
    {
        this.info = info;
        this.error = error;
        this.disposeWait = disposeWait;
    }

    internal Task? Current
    {
        get
        {
            lock (gate)
                return current;
        }
    }

    /// <summary>
    /// Starts the work and returns at once. The work gets a line logger, which throws once cancelled, and the
    /// cancellation token. Returns false if a run is still going (and logs that) or after Dispose.
    /// </summary>
    public bool TryStart(Action<Action<string>, CancellationToken> work)
    {
        lock (gate)
        {
            if (disposed)
                return false;
            if (current is { IsCompleted: false })
            {
                info("A probe is already running.");
                return false;
            }

            var token = cancel.Token;
            current = Task.Run(() => Run(work, token));
            return true;
        }
    }

    private void Run(Action<Action<string>, CancellationToken> work, CancellationToken token)
    {
        try
        {
            work(line => Log(line, token), token);
        }
        catch (Exception ex)
        {
            // Cancellation only comes from Dispose, after which nothing is logged, so it never shows as an error.
            lock (gate)
            {
                if (!disposed)
                    error(ex);
            }
        }
    }

    private void Log(string line, CancellationToken token)
    {
        lock (gate)
        {
            token.ThrowIfCancellationRequested();
            info(line);
        }
    }

    /// <summary>Cancels running work and waits briefly for it.</summary>
    public void Dispose()
    {
        Task? running;
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
            cancel.Cancel();
            running = current;
        }

        // Outside the lock, so the work can finish. Run catches everything, so Wait does not throw.
        running?.Wait(disposeWait);
    }
}
