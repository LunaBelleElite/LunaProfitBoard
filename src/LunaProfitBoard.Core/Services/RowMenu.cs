using System.Globalization;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>What the board's right-click row menu copies, opens and says. Pure; the window only draws it.</summary>
public static class RowMenu
{
    private const string UniversalisMarket = "https://universalis.app/market/";

    /// <summary>The plain item name: no quality or recipe-book marker.</summary>
    /// <param name="row">The row.</param>
    public static string CopyName(BoardRow row) => row.Name;

    /// <summary>The Universalis page of a market item id. Digits only; no other text goes in the URL.</summary>
    /// <param name="itemId">The market item id.</param>
    public static string UniversalisUrl(uint itemId) => UniversalisMarket + itemId.ToString(CultureInfo.InvariantCulture);
}

/// <summary>True at most once per interval, so a costly check is not made every frame. Draw thread only.</summary>
/// <param name="interval">The least time between two checks.</param>
public sealed class IntervalGate(TimeSpan interval)
{
    private bool hasChecked;
    private DateTimeOffset lastCheck;

    /// <summary>True when a check is due now (always the first time); the next one is due an interval later.</summary>
    /// <param name="now">The current time.</param>
    public bool Due(DateTimeOffset now)
    {
        if (hasChecked && now - lastCheck < interval)
            return false;
        hasChecked = true;
        lastCheck = now;
        return true;
    }
}
