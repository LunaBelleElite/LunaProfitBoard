namespace LunaProfitBoard.Core.Contracts;

/// <summary>Where the price history text is kept.</summary>
public interface IHistoryStore
{
    /// <summary>The stored text, or null if there is none.</summary>
    string? Read();

    /// <summary>Replaces the stored text.</summary>
    /// <param name="json">The new text.</param>
    void Write(string json);
}
