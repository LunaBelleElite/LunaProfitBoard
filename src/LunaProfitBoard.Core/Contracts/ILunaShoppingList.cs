namespace LunaProfitBoard.Core.Contracts;

/// <summary>
/// The four calls Luna Shopping List offers other plugins, as plain values. The plugin wraps Dalamud's IPC behind this so the
/// decisions around it are testable. Every member throws <see cref="LslUnavailableException"/> when Luna Shopping List is not
/// loaded; any other exception means the call itself failed.
/// </summary>
public interface ILunaShoppingList
{
    /// <summary>The version of Luna Shopping List's interface.</summary>
    int ApiVersion();

    /// <summary>The owner's lists as JSON: <c>[{"id":"...","name":"..."}]</c>, in Luna Shopping List's order.</summary>
    string GetCustomLists();

    /// <summary>Makes a new list holding one goal. Answers JSON <c>{"ok":bool,"listId":"...","message":"..."}</c>.</summary>
    /// <param name="listName">The new list's name.</param>
    /// <param name="itemId">The goal item.</param>
    /// <param name="quantity">How many of the item.</param>
    string AddGoalToNewList(string listName, uint itemId, int quantity);

    /// <summary>Adds one goal to an existing list, found by id. Answers the same JSON as <see cref="AddGoalToNewList"/>.</summary>
    /// <param name="listId">The list's id.</param>
    /// <param name="itemId">The goal item.</param>
    /// <param name="quantity">How many of the item.</param>
    string AddGoalToList(string listId, uint itemId, int quantity);
}

/// <summary>Luna Shopping List is not loaded, so nothing answered the call.</summary>
public sealed class LslUnavailableException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">What happened.</param>
    /// <param name="inner">The original error.</param>
    public LslUnavailableException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
