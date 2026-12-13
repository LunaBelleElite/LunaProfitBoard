using System.Text.RegularExpressions;
using LunaProfitBoard.Core.Models;
using static System.FormattableString;

namespace LunaProfitBoard.Core.Services;

/// <summary>Words and orders the item card shown when the pointer is over a name on the board.</summary>
public static class ItemTooltipText
{
    // BaseParam ids of the figures the card shows as main values, not as bonuses (checked in the game data).
    internal const uint PhysicalDamageParam = 12;
    internal const uint MagicDamageParam = 13;
    internal const uint BlockRateParam = 17;
    internal const uint BlockStrengthParam = 18;
    internal const uint DefenseParam = 21;
    internal const uint MagicDefenseParam = 24;

    /// <summary>The card for this item on an NQ or HQ row.</summary>
    public static ItemTooltipCard Build(ItemDetails item, Quality quality)
    {
        var hq = quality == Quality.Hq && item.CanBeHq;

        var subtitle = new List<string>();
        if (!string.IsNullOrWhiteSpace(item.UiCategoryName))
            subtitle.Add(item.UiCategoryName);
        if (!string.IsNullOrWhiteSpace(item.SearchCategoryName))
            subtitle.Add("Market: " + item.SearchCategoryName);

        var sections = new List<TooltipSection>();
        if (item.IsEquipment)
        {
            Add(sections, "", MainValues(item, hq));
            Add(sections, "", Requirements(item));
        }

        Add(sections, "Bonuses", Bonuses(item, hq));
        Add(sections, "Effects", Effects(item, hq));
        Add(sections, "", MateriaAndFlags(item));

        var description = CleanDescription(item.Description);
        if (description.Length > 0)
            sections.Add(new TooltipSection("", [new TooltipLine(description, "")], Wrap: true));

        return new ItemTooltipCard(
            hq ? item.Name + " (HQ)" : item.Name, NameColor(item.Rarity), item.IconId, hq, subtitle, sections);
    }

    /// <summary>Game text made ready to draw: one kind of new line, no soft hyphens, at most one blank line in a row.</summary>
    public static string CleanDescription(string text)
    {
        var clean = text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\u00AD", "").Trim();
        return Regex.Replace(clean, "\n{3,}", "\n\n");
    }

    internal static ItemNameColor NameColor(byte rarity) => rarity switch
    {
        2 => ItemNameColor.Uncommon,
        3 => ItemNameColor.Rare,
        4 => ItemNameColor.Relic,
        7 => ItemNameColor.Aetherial,
        _ => ItemNameColor.Common,
    };

    private static void Add(List<TooltipSection> sections, string heading, List<TooltipLine> lines)
    {
        if (lines.Count > 0)
            sections.Add(new TooltipSection(heading, lines, Wrap: false));
    }

    private static List<TooltipLine> MainValues(ItemDetails item, bool hq)
    {
        var lines = new List<TooltipLine>();

        // An HQ bonus counts even where the NQ item has nothing.
        void Value(string label, int nq, uint param)
        {
            var total = hq ? nq + item.HqBonuses.Where(b => b.ParamId == param).Sum(b => b.Value) : nq;
            if (total > 0)
                lines.Add(new TooltipLine(label, Invariant($"{total}")));
        }

        // The game data gives every weapon both damage figures; only the one its job uses is shown.
        if (item.IsMagicWeapon)
            Value("Magic Damage", item.MagicDamage, MagicDamageParam);
        else
            Value("Physical Damage", item.PhysicalDamage, PhysicalDamageParam);
        if (item.DelayMs > 0)
            lines.Add(new TooltipLine("Delay", Invariant($"{item.DelayMs / 1000.0:0.00}")));
        Value("Defense", item.Defense, DefenseParam);
        Value("Magic Defense", item.MagicDefense, MagicDefenseParam);
        Value("Block Strength", item.BlockStrength, BlockStrengthParam);
        Value("Block Rate", item.BlockRate, BlockRateParam);
        return lines;
    }

    private static List<TooltipLine> Requirements(ItemDetails item)
    {
        var lines = new List<TooltipLine> { new(Invariant($"Item Level {item.ItemLevel}"), "") };
        if (!string.IsNullOrWhiteSpace(item.JobsText))
            lines.Add(new TooltipLine(item.JobsText, ""));
        if (item.EquipLevel > 0)
            lines.Add(new TooltipLine(Invariant($"Lv. {item.EquipLevel}"), ""));
        return lines;
    }

    private static List<TooltipLine> Bonuses(ItemDetails item, bool hq)
    {
        var stats = item.Stats.ToList();
        if (hq)
        {
            foreach (var bonus in item.HqBonuses.Where(b => !IsMainValue(b.ParamId)))
            {
                var at = stats.FindIndex(s => s.ParamId == bonus.ParamId);
                if (at < 0)
                    stats.Add(bonus);
                else
                    stats[at] = stats[at] with { Value = stats[at].Value + bonus.Value };
            }
        }

        return stats.Select(s => new TooltipLine(s.Name, Invariant($"+{s.Value}"))).ToList();
    }

    private static bool IsMainValue(uint paramId) => paramId
        is PhysicalDamageParam or MagicDamageParam or BlockRateParam or BlockStrengthParam or DefenseParam or MagicDefenseParam;

    private static List<TooltipLine> Effects(ItemDetails item, bool hq) => item.Effects
        .Select(e =>
        {
            var value = hq ? e.ValueHq : e.Value;
            var max = hq ? e.MaxHq : e.Max;
            return new TooltipLine(e.Name, e.IsRelative ? Invariant($"+{value}% (max {max})") : Invariant($"+{value}"));
        })
        .ToList();

    private static List<TooltipLine> MateriaAndFlags(ItemDetails item)
    {
        var lines = new List<TooltipLine>();
        if (item.MateriaSlots > 0)
        {
            var advanced = item.AdvancedMelding ? " (advanced melding allowed)" : "";
            lines.Add(new TooltipLine(Invariant($"Materia slots: {item.MateriaSlots}{advanced}"), ""));
        }

        if (item.DyeCount > 0)
            lines.Add(new TooltipLine(Invariant($"Dye channels: {item.DyeCount}"), ""));

        var flags = new List<string>();
        if (item.IsUnique)
            flags.Add("Unique");
        if (item.IsUntradable)
            flags.Add("Untradable");
        if (flags.Count > 0)
            lines.Add(new TooltipLine(string.Join(", ", flags), ""));
        return lines;
    }
}
