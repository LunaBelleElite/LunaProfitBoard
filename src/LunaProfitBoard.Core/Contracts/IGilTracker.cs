namespace LunaProfitBoard.Core.Contracts;

/// <summary>
/// What the plugin asks of Luna Gil Tracker, as plain values. The plugin wraps Dalamud's IPC behind this so the decisions around
/// it are testable. <see cref="ApiVersion"/> and <see cref="AddToWatchList"/> throw <see cref="GilUnavailableException"/> when
/// nothing answers; any other exception means the call itself failed.
/// </summary>
public interface IGilTracker
{
    /// <summary>The version of Luna Gil Tracker's interface.</summary>
    int ApiVersion();

    /// <summary>Whether the add call is offered. A Gil Tracker from before the watch-list add does not have it.</summary>
    bool HasAddToWatchList();

    /// <summary>
    /// Adds one item to the watch list, on the home world with no target. Answers JSON
    /// <c>{"ok":bool,"message":"...","itemId":N,"result":"Added" or "AlreadyWatched"}</c>.
    /// </summary>
    /// <param name="itemId">The item.</param>
    /// <param name="quality">The quality to watch.</param>
    string AddToWatchList(uint itemId, string quality);
}

/// <summary>Nothing answered a Luna Gil Tracker call.</summary>
public sealed class GilUnavailableException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">What happened.</param>
    /// <param name="inner">The original error.</param>
    public GilUnavailableException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
