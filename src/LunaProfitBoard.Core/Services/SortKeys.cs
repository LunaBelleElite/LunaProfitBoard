using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>
/// The board sort as a list of levels: "Sort by" first, then up to three "then by" levels. Saving, the header-click rule
/// and the sort row's editing rules. No level repeats a column, and there are no gaps.
/// </summary>
public static class SortKeys
{
    /// <summary>"Sort by" plus three "then by" levels.</summary>
    public const int MaxLevels = 4;

    /// <summary>The direction a column starts in when chosen from the sort row: A to Z for text columns, highest first otherwise.</summary>
    /// <param name="column">The column.</param>
    public static bool DefaultDescending(BoardColumn column) => column is not (BoardColumn.Name or BoardColumn.Job);

    /// <summary>The saved text of the levels, e.g. "Profit desc", "Name asc".</summary>
    /// <param name="keys">The levels.</param>
    public static List<string> Format(IReadOnlyList<SortKey> keys)
        => keys.Select(k => $"{k.Column} {(k.Descending ? "desc" : "asc")}").ToList();

    /// <summary>
    /// Reads the saved levels. Unusable entries, repeated columns and anything past <see cref="MaxLevels"/> are dropped.
    /// With nothing usable (an older file, or an empty list), the old one-column setting is used.
    /// </summary>
    /// <param name="saved">The saved texts, or null.</param>
    /// <param name="legacyColumn">The old saved column name; one that does not parse gives Profit.</param>
    /// <param name="legacyDescending">The old saved direction.</param>
    public static IReadOnlyList<SortKey> Parse(IEnumerable<string?>? saved, string? legacyColumn, bool legacyDescending)
    {
        var keys = new List<SortKey>();
        foreach (var text in saved ?? [])
        {
            if (keys.Count == MaxLevels) break;
            if (TryParse(text, out var key) && keys.All(k => k.Column != key.Column))
                keys.Add(key);
        }
        if (keys.Count == 0)
            keys.Add(new SortKey(BoardSort.ParseColumn(legacyColumn, BoardColumn.Profit), legacyDescending));
        return keys;
    }

    /// <summary>
    /// The levels after a header click read from the table. A click on the main column's header only flips its direction and
    /// keeps the then-by levels; a click on any other header makes that column the only level. A spec equal to the current
    /// main sort is not a click (it is the table echoing the sort back), so nothing changes.
    /// </summary>
    /// <param name="current">The current levels.</param>
    /// <param name="column">The column the table reports.</param>
    /// <param name="descending">The direction the table reports.</param>
    public static IReadOnlyList<SortKey> FromHeader(IReadOnlyList<SortKey> current, BoardColumn column, bool descending)
    {
        if (current.Count == 0 || current[0].Column != column)
            return [new SortKey(column, descending)];
        return current[0].Descending == descending ? current : ToggleDirection(current, 0);
    }

    /// <summary>The columns a level's dropdown offers: every column not used at an earlier level, in display order.</summary>
    /// <param name="current">The current levels.</param>
    /// <param name="level">0 for "Sort by", 1 to 3 for "then by".</param>
    public static IReadOnlyList<BoardColumn> Choices(IReadOnlyList<SortKey> current, int level)
        => Enum.GetValues<BoardColumn>().Where(c => !current.Take(level).Any(k => k.Column == c)).ToList();

    /// <summary>
    /// The levels after choosing in a level's dropdown. A column starts in <see cref="DefaultDescending"/> and is removed from
    /// any later level. Null ("(none)") removes a then-by level and moves later ones up. Anything not allowed returns
    /// <paramref name="current"/> unchanged.
    /// </summary>
    /// <param name="current">The current levels.</param>
    /// <param name="level">The level whose dropdown was used.</param>
    /// <param name="column">The chosen column, or null for "(none)".</param>
    public static IReadOnlyList<SortKey> Set(IReadOnlyList<SortKey> current, int level, BoardColumn? column)
    {
        if (level < 0 || level >= MaxLevels || level > current.Count)
            return current;
        if (column is not { } chosen)
            return level == 0 || level == current.Count ? current : current.Where((_, i) => i != level).ToList();
        if (level < current.Count && current[level].Column == chosen)
            return current;
        if (current.Take(level).Any(k => k.Column == chosen))
            return current;
        var next = current.ToList();
        var key = new SortKey(chosen, DefaultDescending(chosen));
        if (level == next.Count) next.Add(key); else next[level] = key;
        return next.Where((k, i) => i <= level || k.Column != chosen).ToList();
    }

    /// <summary>The levels with one level's direction flipped; a level out of range changes nothing.</summary>
    /// <param name="current">The current levels.</param>
    /// <param name="level">The level whose arrow was clicked.</param>
    public static IReadOnlyList<SortKey> ToggleDirection(IReadOnlyList<SortKey> current, int level)
    {
        if (level < 0 || level >= current.Count)
            return current;
        var next = current.ToList();
        next[level] = next[level] with { Descending = !next[level].Descending };
        return next;
    }

    /// <summary>
    /// The width of each sort level's dropdown, so the whole row (one "Sort by" label, three "then by" labels, four dropdowns,
    /// four arrows and the eleven gaps between them) fits the available width. Space for every arrow is kept even while a level
    /// is unused, so the row does not shift. Never wider than <paramref name="maxWidth"/>, never below 1.
    /// </summary>
    /// <param name="available">The width the row may use.</param>
    /// <param name="sortByLabelWidth">The width of the "Sort by" label.</param>
    /// <param name="thenByLabelWidth">The width of one "then by" label.</param>
    /// <param name="arrowWidth">The width of one direction arrow.</param>
    /// <param name="spacing">The gap between two items on the row.</param>
    /// <param name="maxWidth">The widest a dropdown gets in a wide window.</param>
    public static float ComboWidth(float available, float sortByLabelWidth, float thenByLabelWidth, float arrowWidth, float spacing, float maxWidth)
    {
        var fixedWidth = sortByLabelWidth + (MaxLevels - 1) * thenByLabelWidth + MaxLevels * arrowWidth + (3 * MaxLevels - 1) * spacing;
        return Math.Clamp((available - fixedWidth) / MaxLevels, 1f, Math.Max(1f, maxWidth));
    }

    private static bool TryParse(string? text, out SortKey key)
    {
        key = default;
        var words = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length != 2)
            return false;
        bool descending;
        if (words[1].Equals("desc", StringComparison.OrdinalIgnoreCase)) descending = true;
        else if (words[1].Equals("asc", StringComparison.OrdinalIgnoreCase)) descending = false;
        else return false;
        var column = Enum.GetValues<BoardColumn>().Cast<BoardColumn?>()
            .FirstOrDefault(c => string.Equals(c.ToString(), words[0], StringComparison.OrdinalIgnoreCase));
        if (column is null)
            return false;
        key = new SortKey(column.Value, descending);
        return true;
    }
}
