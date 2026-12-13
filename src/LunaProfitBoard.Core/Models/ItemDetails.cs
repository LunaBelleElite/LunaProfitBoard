namespace LunaProfitBoard.Core.Models;

/// <summary>One stat of an item: the game's BaseParam id, its name and the amount.</summary>
public sealed record ItemStat(uint ParamId, string Name, int Value);

/// <summary>
/// One stat a food or medicine raises. When relative, Value is a percent and Max its cap; otherwise Value is a flat amount.
/// The Hq pair is what the high quality item gives.
/// </summary>
public sealed record FoodEffect(string Name, bool IsRelative, int Value, int Max, int ValueHq, int MaxHq);

/// <summary>
/// What the item card needs to know about one item, read from game data.
/// <para>Rules the adapter that fills this must follow:</para>
/// <para>Stats comes from BaseParam/BaseParamValue, leaving out param id 0 and value 0.</para>
/// <para>HqBonuses comes from BaseParamSpecial/BaseParamValueSpecial the same way, and is filled ONLY when the item
/// CanBeHq AND ItemSpecialBonus.RowId == 1. Any other row means something else by those slots (set bonuses and similar),
/// so the list is left empty.</para>
/// <para>IsMagicWeapon is true when the ClassJobUse job's PrimaryStat is 4 (Intelligence) or 5 (Mind).</para>
/// <para>Effects is filled only when ItemAction.Action.RowId is 844 or 845 (Well Fed) or 846 (Medicated), from the
/// ItemFood row that ItemAction.Data[1] names. Never decide this from the UI category.</para>
/// <para>ExpBonusPercent is set only for ItemAction.Action.RowId 844 or 845; medicine ItemFood rows carry a 3% EXP value
/// that is not real. The card does not draw it, because food descriptions already state the EXP bonus.</para>
/// </summary>
public sealed record ItemDetails(
    uint Id,
    string Name,
    uint IconId,
    byte Rarity,
    string UiCategoryName,
    string SearchCategoryName,
    bool IsEquipment,
    int ItemLevel,
    int EquipLevel,
    string JobsText,
    int PhysicalDamage,
    int MagicDamage,
    bool IsMagicWeapon,
    int DelayMs,
    int Defense,
    int MagicDefense,
    int BlockStrength,
    int BlockRate,
    IReadOnlyList<ItemStat> Stats,
    IReadOnlyList<ItemStat> HqBonuses,
    int MateriaSlots,
    bool AdvancedMelding,
    int DyeCount,
    bool IsUnique,
    bool IsUntradable,
    bool CanBeHq,
    IReadOnlyList<FoodEffect> Effects,
    int ExpBonusPercent,
    string Description);

/// <summary>The colour an item's name is drawn in, one per game rarity.</summary>
public enum ItemNameColor
{
    /// <summary>White.</summary>
    Common,

    /// <summary>Green.</summary>
    Uncommon,

    /// <summary>Blue.</summary>
    Rare,

    /// <summary>Purple.</summary>
    Relic,

    /// <summary>Pink.</summary>
    Aetherial,
}

/// <summary>One line of the card. An empty Value means Label is the whole line.</summary>
public sealed record TooltipLine(string Label, string Value);

/// <summary>A block of the card. An empty Heading means none; Wrap means the text is long and wraps.</summary>
public sealed record TooltipSection(string Heading, IReadOnlyList<TooltipLine> Lines, bool Wrap);

/// <summary>Everything the card draws, already worded and ordered.</summary>
public sealed record ItemTooltipCard(
    string Title,
    ItemNameColor Color,
    uint IconId,
    bool HqIcon,
    IReadOnlyList<string> Subtitle,
    IReadOnlyList<TooltipSection> Sections);
