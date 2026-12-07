using System.Globalization;
using System.Text;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Builds crafting list exports for other tools.</summary>
public static class BoardExport
{
    private const int MaxQuantity = 9_999_999;
    private const string TeamcraftPrefix = "https://ffxivteamcraft.com/import/";

    /// <summary>
    /// Builds a Teamcraft import link, or null when there is nothing to export. One row per result item, quantity
    /// crafts times yield, merged by item in first-seen order and capped at 9,999,999. The recipe field is always null.
    /// </summary>
    /// <param name="crafts">The crafts to export.</param>
    public static string? BuildTeamcraft(IReadOnlyList<ExportCraft> crafts)
    {
        var order = new List<uint>();
        var totals = new Dictionary<uint, long>();
        foreach (var c in crafts)
        {
            var item = c.Recipe.ResultItemId;
            if (item == 0 || c.Crafts < 1) continue;
            var amount = (long)c.Crafts * Math.Max(1, c.Recipe.Yield);
            if (totals.TryGetValue(item, out var have))
                totals[item] = Math.Min(MaxQuantity, have + amount);
            else
            {
                order.Add(item);
                totals[item] = Math.Min(MaxQuantity, amount);
            }
        }
        if (order.Count == 0) return null;

        var sb = new StringBuilder();
        foreach (var item in order)
        {
            if (sb.Length > 0) sb.Append(';');
            sb.Append(item.ToString(CultureInfo.InvariantCulture)).Append(",null,")
              .Append(totals[item].ToString(CultureInfo.InvariantCulture));
        }
        var b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(sb.ToString()));
        return TeamcraftPrefix + b64.Replace("+", "%2B").Replace("/", "%2F").Replace("=", "%3D");
    }
}
