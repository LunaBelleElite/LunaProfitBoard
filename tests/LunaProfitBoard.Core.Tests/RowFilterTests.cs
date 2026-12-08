using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class RowFilterTests
{
    private static readonly BoardRow Plain = TestRows.Full(1);
    private static readonly BoardRow Book = TestRows.Full(2) with { IsMasterBook = true };
    private static readonly BoardRow Expert = TestRows.Full(3) with { IsExpert = true };
    private static readonly BoardRow Both = TestRows.Full(4) with { IsMasterBook = true, IsExpert = true };
    private static readonly BoardRow[] All = [Plain, Book, Expert, Both];

    private static uint[] Ids(bool hideBook, bool hideExpert)
        => RowFilter.Visible(All, hideBook, hideExpert).Select(r => r.ItemId).ToArray();

    [Fact] public void Nothing_hidden_shows_every_row_in_order() => Assert.Equal([1u, 2u, 3u, 4u], Ids(false, false));
    [Fact] public void Hiding_master_book_drops_rows_needing_one() => Assert.Equal([1u, 3u], Ids(true, false));
    [Fact] public void Hiding_expert_drops_expert_rows() => Assert.Equal([1u, 2u], Ids(false, true));
    [Fact] public void Hiding_both_leaves_the_plain_row() => Assert.Equal([1u], Ids(true, true));

    [Fact]
    public void Hide_book_not_owned_drops_only_unowned_books()
    {
        var owned = TestRows.Full(7) with { IsMasterBook = true, MasterBookId = 3 };
        var unowned = TestRows.Full(8) with { IsMasterBook = true, MasterBookId = 4 };
        var player = new PlayerCrafting(new Dictionary<string, int> { ["Blacksmith"] = 90 }, new HashSet<uint> { 3 }, null, 1);
        var rows = RowFilter.Visible([owned, unowned, TestRows.Full(9)], false, false, player, hideBookNotOwned: true, onlyCanCraft: false);
        Assert.Equal([7u, 9u], rows.Select(r => r.ItemId).ToArray());
    }

    [Fact]
    public void Only_can_craft_drops_rows_the_player_cannot_craft()
    {
        var player = new PlayerCrafting(new Dictionary<string, int> { ["Blacksmith"] = 60 }, new HashSet<uint>(), null, 1);
        var rows = RowFilter.Visible([TestRows.Full(1), TestRows.Full(2) with { Level = 50 }], false, false, player, false, onlyCanCraft: true);
        Assert.Equal([2u], rows.Select(r => r.ItemId).ToArray());
    }

    [Fact]
    public void Player_switches_do_nothing_without_a_player()
        => Assert.Equal(2, RowFilter.Visible([TestRows.Full(1), Book], false, false, null, true, true).Count);

    [Fact]
    public void The_player_overload_still_applies_the_old_hide_switches()
    {
        var player = new PlayerCrafting(new Dictionary<string, int> { ["Blacksmith"] = 90 }, new HashSet<uint>(), null, 1);
        Assert.Equal([1u, 3u], RowFilter.Visible(All, true, false, player, false, false).Select(r => r.ItemId).ToArray());
    }
}
