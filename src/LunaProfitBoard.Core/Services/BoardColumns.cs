using System.Globalization;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>
/// Which board table columns can be hidden, the words of the Show columns button and list, and how the choice is saved. The tick
/// and Crafts columns are not board columns and always show. At least one board column always shows.
/// </summary>
public static class BoardColumns
{
    /// <summary>Every column the list offers, in table order.</summary>
    public static IReadOnlyList<BoardColumn> Hideable { get; } = Enum.GetValues<BoardColumn>();

    /// <summary>The line above the ticks in the list.</summary>
    public const string ListHeading = "Tick the columns to show";

    /// <summary>The button under the ticks.</summary>
    public const string ShowAll = "Show all";

    /// <summary>The hover text of Show all.</summary>
    public const string ShowAllTooltip = "Shows every column again.";

    /// <summary>The hover text of the Show columns button.</summary>
    public const string ButtonTooltip = "Choose which columns the table shows. At least one stays, and the tick and Crafts columns always show. Right-clicking a column heading offers the same choice. An outline means some are hidden.";

    /// <summary>The words on the Show columns button.</summary>
    /// <param name="hidden">How many columns are hidden.</param>
    /// <returns>"Show columns (all)", or how many of the board columns show.</returns>
    public static string ButtonText(int hidden) => hidden <= 0
        ? "Show columns (all)"
        : "Show columns (" + (Hideable.Count - hidden).ToString(CultureInfo.InvariantCulture) + " of "
            + Hideable.Count.ToString(CultureInfo.InvariantCulture) + ")";

    /// <summary>The hidden columns named in a saved list. Unknown names are ignored; a list naming every column shows the item.</summary>
    /// <param name="names">The saved names, or null.</param>
    /// <returns>A new set.</returns>
    public static HashSet<BoardColumn> Hidden(IEnumerable<string?>? names)
    {
        var saved = new HashSet<string?>(names ?? Array.Empty<string?>(), StringComparer.Ordinal);
        return Normalize(Hideable.Where(c => saved.Contains(c.ToString())));
    }

    /// <summary>A set of hidden columns with at least one column left shown (the item, when none would be).</summary>
    /// <param name="hidden">The hidden columns.</param>
    /// <returns>A new set.</returns>
    public static HashSet<BoardColumn> Normalize(IEnumerable<BoardColumn> hidden)
    {
        var set = hidden.Where(c => Hideable.Contains(c)).ToHashSet();
        if (set.Count >= Hideable.Count)
            set.Remove(BoardColumn.Name);
        return set;
    }

    /// <summary>The names to save, in table order.</summary>
    /// <param name="hidden">The hidden columns.</param>
    /// <returns>One name per column, no repeats.</returns>
    public static List<string> Names(IEnumerable<BoardColumn> hidden) => hidden.Distinct().Order().Select(c => c.ToString()).ToList();

    /// <summary>A tick or untick from the list. Unticking the last shown column changes nothing.</summary>
    /// <param name="hidden">The hidden columns now.</param>
    /// <param name="column">The column ticked or unticked.</param>
    /// <param name="show">True for ticked.</param>
    /// <returns>A new set; the input is not changed.</returns>
    public static HashSet<BoardColumn> Toggle(IReadOnlySet<BoardColumn> hidden, BoardColumn column, bool show)
    {
        var next = new HashSet<BoardColumn>(hidden);
        if (show)
            next.Remove(column);
        else if (next.Count + 1 < Hideable.Count)
            next.Add(column);
        return next;
    }
}
