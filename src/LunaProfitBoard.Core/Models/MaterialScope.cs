namespace LunaProfitBoard.Core.Models;

/// <summary>Where materials may be bought when the board prices a craft. Selling prices always stay on the home world.</summary>
public enum MaterialScope
{
    /// <summary>The cheapest listing in the player's own data center (the default).</summary>
    MyRegion = 0,

    /// <summary>My region plus the data centers the player can travel to, as Luna Shopping List does.</summary>
    AllDataCenters = 1,
}
