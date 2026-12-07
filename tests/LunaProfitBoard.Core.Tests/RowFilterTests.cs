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
}
