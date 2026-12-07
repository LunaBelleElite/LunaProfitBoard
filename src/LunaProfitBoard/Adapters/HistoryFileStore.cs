using System.IO;
using LunaProfitBoard.Core.Contracts;

namespace LunaProfitBoard.Adapters;

/// <summary>Keeps the price history text in one JSON file in the plugin config folder.</summary>
public sealed class HistoryFileStore : IHistoryStore
{
    private readonly string path;

    /// <param name="directory">The plugin config folder.</param>
    public HistoryFileStore(string directory) => path = Path.Combine(directory, "price-history.json");

    public string? Read() => File.Exists(path) ? File.ReadAllText(path) : null;

    /// <summary>Writes a temp file beside the target, then moves it over, so a crash never leaves half a file.</summary>
    public void Write(string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, json);
        File.Move(temp, path, overwrite: true);
    }
}
