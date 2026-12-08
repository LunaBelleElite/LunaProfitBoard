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

    /// <summary>The rows left after the hide switches and, when a player reading is given, the book-ownership and can-craft switches.</summary>
    /// <param name="rows">All rows.</param>
    /// <param name="hideMasterBook">Drop rows whose recipe needs a master book.</param>
    /// <param name="hideExpert">Drop expert recipes.</param>
    /// <param name="player">The character's crafting reading, or null when none is loaded (the two switches below then do nothing).</param>
    /// <param name="hideBookNotOwned">Drop rows needing a master book the character does not own.</param>
    /// <param name="onlyCanCraft">Drop rows the character cannot craft now.</param>
    public static IReadOnlyList<BoardRow> Visible(IReadOnlyList<BoardRow> rows, bool hideMasterBook, bool hideExpert,
        PlayerCrafting? player, bool hideBookNotOwned, bool onlyCanCraft)
        => Visible(rows, hideMasterBook, hideExpert)
            .Where(r => player is null
                || (!(hideBookNotOwned && !CraftAbility.OwnsBook(player, r.MasterBookId))
                    && !(onlyCanCraft && !CraftAbility.CanCraft(player, r))))
            .ToList();
}
