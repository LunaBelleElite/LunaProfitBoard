using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Adapters;

/// <summary>
/// Reads one item's card details from the game's data sheets, in the client's language. Draw thread only; keeps
/// copies, never a sheet row or string view. The rules it follows are on <see cref="ItemDetails"/>.
/// </summary>
internal sealed class LuminaItemDetails : IItemDetailsSource
{
    private readonly ExcelSheet<Item> items;
    private readonly ExcelSheet<ItemFood> foods;
    private readonly Action<Exception, string> logError;
    private bool logged;

    public LuminaItemDetails(IDataManager data, Action<Exception, string> logError)
    {
        items = data.GetExcelSheet<Item>();
        foods = data.GetExcelSheet<ItemFood>();
        this.logError = logError;
    }

    public ItemDetails? Get(uint itemId)
    {
        try
        {
            return Read(itemId);
        }
        catch (Exception ex)
        {
            // A bad row must not break the draw: the window falls back to the recipe notes. Said once, not per item.
            if (!logged)
            {
                logged = true;
                logError(ex, "Reading item details failed");
            }

            return null;
        }
    }

    private ItemDetails? Read(uint itemId)
    {
        if (!items.TryGetRow(itemId, out var row))
            return null;
        var name = row.Name.ToString();
        if (string.IsNullOrEmpty(name))
            return null;

        // Only special bonus row 1 means the special slots are HQ bonuses.
        var hqBonuses = row.CanBeHq && row.ItemSpecialBonus.RowId == 1
            ? Stats(row.BaseParamSpecial, row.BaseParamValueSpecial)
            : new List<ItemStat>();

        var effects = new List<FoodEffect>();
        var expBonus = 0;
        var action = row.ItemAction.ValueNullable;
        var kind = action?.Action.RowId ?? 0;
        // 844 and 845 are food (Well Fed), 846 is medicine (Medicated).
        if (kind is 844 or 845 or 846 && action!.Value.Data.Count > 1 && foods.TryGetRow(action.Value.Data[1], out var food))
        {
            for (var i = 0; i < food.Params.Count; i++)
            {
                var param = food.Params[i];
                if (param.BaseParam.RowId != 0)
                    effects.Add(new FoodEffect(ParamName(param.BaseParam), param.IsRelative, param.Value, param.Max, param.ValueHQ, param.MaxHQ));
            }

            // Medicine rows carry an EXP value that is not real.
            if (kind != 846)
                expBonus = food.EXPBonusPercent;
        }

        return new ItemDetails(
            row.RowId,
            name,
            row.Icon,
            row.Rarity,
            row.ItemUICategory.ValueNullable?.Name.ToString() ?? "",
            row.ItemSearchCategory.ValueNullable?.Name.ToString() ?? "",
            IsEquipment: row.EquipSlotCategory.RowId != 0,
            ItemLevel: (int)row.LevelItem.RowId,
            EquipLevel: row.LevelEquip,
            JobsText: row.ClassJobCategory.ValueNullable?.Name.ToString() ?? "",
            PhysicalDamage: row.DamagePhys,
            MagicDamage: row.DamageMag,
            // Primary stat 4 is Intelligence, 5 is Mind.
            IsMagicWeapon: row.ClassJobUse.ValueNullable?.PrimaryStat is 4 or 5,
            DelayMs: row.Delayms,
            Defense: row.DefensePhys,
            MagicDefense: row.DefenseMag,
            BlockStrength: row.Block,
            BlockRate: row.BlockRate,
            Stats(row.BaseParam, row.BaseParamValue),
            hqBonuses,
            MateriaSlots: row.MateriaSlotCount,
            AdvancedMelding: row.IsAdvancedMeldingPermitted,
            DyeCount: row.DyeCount,
            row.IsUnique,
            row.IsUntradable,
            row.CanBeHq,
            effects,
            expBonus,
            row.Description.ExtractText());
    }

    private static List<ItemStat> Stats(Collection<RowRef<BaseParam>> ids, Collection<short> values)
    {
        var stats = new List<ItemStat>();
        for (var i = 0; i < ids.Count && i < values.Count; i++)
        {
            if (ids[i].RowId != 0 && values[i] != 0)
                stats.Add(new ItemStat(ids[i].RowId, ParamName(ids[i]), values[i]));
        }

        return stats;
    }

    private static string ParamName(RowRef<BaseParam> param) => param.ValueNullable?.Name.ToString() ?? "";
}
