using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Hides rows by recipe kind. The candidate filter has no such switch, so this runs on the finished rows.</summary>
public static class RowFilter
{
    /// <summary>The rows left after the hide switches, in their order.</summary>
    /// <param name="rows">All rows.</param>
    /// <param name="hideMasterBook">Drop rows whose recipe needs a master book.</param>
    /// <param name="hideExpert">Drop expert recipes.</param>
    public static IReadOnlyList<BoardRow> Visible(IReadOnlyList<BoardRow> rows, bool hideMasterBook, bool hideExpert)
        => rows.Where(r => !(hideMasterBook && r.IsMasterBook) && !(hideExpert && r.IsExpert)).ToList();
}
