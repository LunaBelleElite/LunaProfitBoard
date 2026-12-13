using System.Text.RegularExpressions;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The game-data adapter for the item card is compile-only (tests cannot load Dalamud or Lumina), so this is a text guard on the
/// rules it must follow, as written on <c>ItemDetails</c>. It shows the code still says them, not that the game data means them.
/// Lines that are only a comment are removed.
/// </summary>
public class ItemDetailsAdapterGuardTests
{
    private static string Adapter()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src"))))
            dir = dir.Parent;
        Assert.NotNull(dir);
        var text = File.ReadAllText(Path.Combine(dir.FullName, "src", "LunaProfitBoard", "Adapters", "LuminaItemDetails.cs"));
        return Regex.Replace(text, @"^\s*//[^\r\n]*", "", RegexOptions.Multiline);
    }

    [Theory]
    [InlineData("row.CanBeHq && row.ItemSpecialBonus.RowId == 1")]
    [InlineData("? Stats(row.BaseParamSpecial, row.BaseParamValueSpecial)")]
    [InlineData("Stats(row.BaseParam, row.BaseParamValue),")]
    [InlineData("if (ids[i].RowId != 0 && values[i] != 0)")]
    [InlineData("kind is 844 or 845 or 846 &&")]
    [InlineData("foods.TryGetRow(action.Value.Data[1], out var food)")]
    [InlineData("param.IsRelative, param.Value, param.Max, param.ValueHQ, param.MaxHQ)")]
    [InlineData("if (kind != 846)")]
    [InlineData("PrimaryStat is 4 or 5,")]
    [InlineData("IsEquipment: row.EquipSlotCategory.RowId != 0,")]
    [InlineData("PhysicalDamage: row.DamagePhys,")]
    [InlineData("MagicDamage: row.DamageMag,")]
    [InlineData("Defense: row.DefensePhys,")]
    [InlineData("MagicDefense: row.DefenseMag,")]
    [InlineData("BlockStrength: row.Block,")]
    [InlineData("BlockRate: row.BlockRate,")]
    public void The_adapter_keeps_each_game_data_rule(string rule) => Assert.Contains(rule, Adapter());
}
