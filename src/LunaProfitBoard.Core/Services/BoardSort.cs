using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Orders board rows for a clicked column header.</summary>
public static class BoardSort
{
    /// <summary>
    /// Orders rows by a column, comparing each figure as its cell shows it (rounded, or the age cut to whole units), so rows that
    /// read the same tie. Rows with no value (a blank cell, or an unknown data age) always come last, in either direction, in their original order.
    /// Ties keep their order in both directions (see <see cref="TableSort"/>).
    /// </summary>
    /// <param name="rows">The rows. Not changed.</param>
    /// <param name="column">The column to sort by.</param>
    /// <param name="ascending">True for lowest first.</param>
    public static IReadOnlyList<BoardRow> Order(IReadOnlyList<BoardRow> rows, BoardColumn column, bool ascending)
    {
        var valued = rows.Where(r => !IsBlank(r, column)).ToList();
        var blank = rows.Where(r => IsBlank(r, column));
        return TableSort.Order(valued, Compare(column), ascending).Concat(blank).ToList();
    }

    /// <summary>The first <paramref name="count"/> rows in the given order; a count below 1 gives none.</summary>
    /// <param name="rows">The rows. Not changed.</param>
    /// <param name="column">The column to sort by.</param>
    /// <param name="ascending">True for lowest first.</param>
    /// <param name="count">How many rows to keep.</param>
    public static IReadOnlyList<BoardRow> Top(IReadOnlyList<BoardRow> rows, BoardColumn column, bool ascending, int count)
        => Order(rows, column, ascending).Take(count).ToList();

    /// <summary>
    /// Orders rows by each key in turn: a later key only orders rows that tie on every earlier one. At each level, a row with no
    /// value in that level's column goes after the rows that have one, in either direction; two such rows tie at that level.
    /// Rows that tie on every key keep their input order. No keys gives the input order.
    /// </summary>
    /// <param name="rows">The rows. Not changed.</param>
    /// <param name="keys">The sort levels, first is the main sort.</param>
    public static IReadOnlyList<BoardRow> Order(IReadOnlyList<BoardRow> rows, IReadOnlyList<SortKey> keys)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count == 0 || rows.Count < 2)
            return rows.ToList();
        var levels = keys.Select(k => (Key: k, Compare: Compare(k.Column))).ToArray();
        // LINQ's OrderBy is a documented stable sort, so rows tied on every key keep their order.
        return rows.OrderBy(r => r, Comparer<BoardRow>.Create((a, b) => CompareLevels(a, b, levels))).ToList();
    }

    /// <summary>The first <paramref name="count"/> rows of the multi-key order; a count below 1 gives none.</summary>
    /// <param name="rows">The rows. Not changed.</param>
    /// <param name="keys">The sort levels.</param>
    /// <param name="count">How many rows to keep.</param>
    public static IReadOnlyList<BoardRow> Top(IReadOnlyList<BoardRow> rows, IReadOnlyList<SortKey> keys, int count)
        => Order(rows, keys).Take(count).ToList();

    private static int CompareLevels(BoardRow a, BoardRow b, (SortKey Key, Comparison<BoardRow> Compare)[] levels)
    {
        foreach (var (key, compare) in levels)
        {
            var blankA = IsBlank(a, key.Column);
            var blankB = IsBlank(b, key.Column);
            if (blankA && blankB) continue;
            if (blankA) return 1;
            if (blankB) return -1;
            // Descending swaps the arguments rather than negating, as TableSort does.
            var result = key.Descending ? compare(b, a) : compare(a, b);
            if (result != 0) return result;
        }
        return 0;
    }

    /// <summary>Reads a saved column name (ignoring case); anything that is not a column name, numbers included, gives the fallback.</summary>
    /// <param name="name">The saved text.</param>
    /// <param name="fallback">What to use when the text is not a column name.</param>
    public static BoardColumn ParseColumn(string? name, BoardColumn fallback)
        => Enum.GetValues<BoardColumn>().Cast<BoardColumn?>()
               .FirstOrDefault(c => string.Equals(c.ToString(), name, StringComparison.OrdinalIgnoreCase)) ?? fallback;

    private static bool IsBlank(BoardRow r, BoardColumn column) => column switch
    {
        BoardColumn.Sell => r.Sell is null,
        BoardColumn.Tax => r.Tax is null,
        BoardColumn.Net => r.Net is null,
        BoardColumn.Cost => r.Cost is null,
        BoardColumn.Profit => r.Profit is null,
        BoardColumn.Margin => r.MarginPercent is null,
        BoardColumn.ProfitPerDay => RowFormat.ShownWhole(SaleMath.ProfitPerDay(r.Profit, r.HomeSalesPerDay)) is null,
        // A figure the cell shows blank (not a number, infinite, too big) is blank here too.
        BoardColumn.HomeSalesPerDay => RowFormat.ShownTenths(r.HomeSalesPerDay) is null,
        BoardColumn.DcSalesPerDay => RowFormat.ShownTenths(r.DcSalesPerDay) is null,
        BoardColumn.HomeAverageSale => RowFormat.ShownWhole(r.HomeAverageSale) is null,
        BoardColumn.Ingredients => r.Ingredients is null,
        BoardColumn.DataAge => r.DataAge is null,
        _ => false,
    };

    // Only called for rows that are not blank in the column, so the .Value reads are safe. A column whose cell rounds or cuts
    // its figure compares the figure as shown (owner ruling, 2026-12-08), so rows that read the same tie and the next key orders them.
    private static Comparison<BoardRow> Compare(BoardColumn column) => column switch
    {
        BoardColumn.Name => (a, b) => TableSort.CompareText(a.Name, b.Name),
        BoardColumn.Quality => (a, b) => a.Quality.CompareTo(b.Quality),
        BoardColumn.Sell => (a, b) => a.Sell!.Value.CompareTo(b.Sell!.Value),
        BoardColumn.Tax => (a, b) => a.Tax!.Value.CompareTo(b.Tax!.Value),
        BoardColumn.Net => (a, b) => a.Net!.Value.CompareTo(b.Net!.Value),
        BoardColumn.Cost => (a, b) => RowFormat.ShownWhole(a.Cost)!.Value.CompareTo(RowFormat.ShownWhole(b.Cost)!.Value),
        BoardColumn.Profit => (a, b) => RowFormat.ShownWhole(a.Profit)!.Value.CompareTo(RowFormat.ShownWhole(b.Profit)!.Value),
        BoardColumn.Margin => (a, b) => RowFormat.ShownTenths(a.MarginPercent)!.Value.CompareTo(RowFormat.ShownTenths(b.MarginPercent)!.Value),
        BoardColumn.ProfitPerDay => (a, b) => RowFormat.ShownWhole(SaleMath.ProfitPerDay(a.Profit, a.HomeSalesPerDay))!.Value
            .CompareTo(RowFormat.ShownWhole(SaleMath.ProfitPerDay(b.Profit, b.HomeSalesPerDay))!.Value),
        BoardColumn.HomeSalesPerDay => (a, b) => RowFormat.ShownTenths(a.HomeSalesPerDay)!.Value.CompareTo(RowFormat.ShownTenths(b.HomeSalesPerDay)!.Value),
        BoardColumn.DcSalesPerDay => (a, b) => RowFormat.ShownTenths(a.DcSalesPerDay)!.Value.CompareTo(RowFormat.ShownTenths(b.DcSalesPerDay)!.Value),
        BoardColumn.HomeAverageSale => (a, b) => RowFormat.ShownWhole(a.HomeAverageSale)!.Value.CompareTo(RowFormat.ShownWhole(b.HomeAverageSale)!.Value),
        BoardColumn.Ingredients => (a, b) => a.Ingredients!.Value.CompareTo(b.Ingredients!.Value),
        BoardColumn.Steps => (a, b) => a.Steps.CompareTo(b.Steps),
        BoardColumn.Job => (a, b) => TableSort.CompareText(a.CraftJob, b.CraftJob),
        BoardColumn.Level => (a, b) => a.Level.CompareTo(b.Level),
        BoardColumn.DataAge => (a, b) => RowFormat.ShownAge(a.DataAge!.Value).CompareTo(RowFormat.ShownAge(b.DataAge!.Value)),
        BoardColumn.Flags => (a, b) => ((int)a.Flags).CompareTo((int)b.Flags),
        _ => (_, _) => 0,
    };
}
