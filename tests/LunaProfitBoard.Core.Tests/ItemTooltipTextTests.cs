using System.Globalization;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The item card's wording and order. The literals are pinned on purpose: each one is what the owner sees and each rule was
/// checked against the game data, so a change here should be a deliberate edit.
/// </summary>
public class ItemTooltipTextTests
{
    private static ItemDetails Plain() => new(
        Id: 1, Name: "Thing", IconId: 100, Rarity: 1, UiCategoryName: "", SearchCategoryName: "", IsEquipment: false,
        ItemLevel: 0, EquipLevel: 0, JobsText: "", PhysicalDamage: 0, MagicDamage: 0, IsMagicWeapon: false, DelayMs: 0,
        Defense: 0, MagicDefense: 0, BlockStrength: 0, BlockRate: 0, Stats: [], HqBonuses: [], MateriaSlots: 0,
        AdvancedMelding: false, DyeCount: 0, IsUnique: false, IsUntradable: false, CanBeHq: false, Effects: [],
        ExpBonusPercent: 0, Description: "");

    private static ItemDetails Sword() => Plain() with
    {
        Id = 49249, Name = "Sample Sword", IconId = 30703, Rarity = 2,
        UiCategoryName = "Gladiator's Arm", SearchCategoryName = "Gladiator's Arms",
        IsEquipment = true, ItemLevel = 770, EquipLevel = 100, JobsText = "GLA PLD",
        PhysicalDamage = 138, MagicDamage = 69, DelayMs = 2240, CanBeHq = true,
        Stats = [new(1, "Strength", 487), new(3, "Vitality", 535)],
        HqBonuses =
        [
            new(12, "Physical Damage", 15), new(13, "Magic Damage", 8), new(1, "Strength", 54),
            new(3, "Vitality", 60), new(44, "Determination", 30),
        ],
        MateriaSlots = 2, AdvancedMelding = true, DyeCount = 2, IsUnique = true, IsUntradable = true,
        Description = "A sword.",
    };

    private static ItemDetails Meal() => Plain() with
    {
        Name = "Sample Meal", UiCategoryName = "Meal", SearchCategoryName = "Meals", CanBeHq = true,
        Effects =
        [
            new("Vitality", IsRelative: true, Value: 8, Max: 120, ValueHq: 10, MaxHq: 151),
            new("Critical Hit", IsRelative: false, Value: 1, Max: 0, ValueHq: 2, MaxHq: 0),
        ],
    };

    /// <summary>The sections as flat text, so one assertion pins headings, wrapping, order and every line.</summary>
    private static string[] Dump(ItemTooltipCard card) => card.Sections
        .SelectMany(s => s.Lines
            .Select(l => l.Value.Length == 0 ? l.Label : $"{l.Label} = {l.Value}")
            .Prepend($"[{s.Heading}]{(s.Wrap ? " wrap" : "")}"))
        .ToArray();

    [Fact]
    public void A_gear_card_lists_every_section_in_order()
    {
        var card = ItemTooltipText.Build(Sword(), Quality.Nq);

        Assert.Equal("Sample Sword", card.Title);
        Assert.Equal(ItemNameColor.Uncommon, card.Color);
        Assert.Equal(30703u, card.IconId);
        Assert.False(card.HqIcon);
        Assert.Equal(new[] { "Gladiator's Arm", "Market: Gladiator's Arms" }, card.Subtitle);
        Assert.Equal(
            new[]
            {
                "[]", "Physical Damage = 138", "Delay = 2.24",
                "[]", "Item Level 770", "GLA PLD", "Lv. 100",
                "[Bonuses]", "Strength = +487", "Vitality = +535",
                "[]", "Materia slots: 2 (advanced melding allowed)", "Dye channels: 2", "Unique, Untradable",
                "[] wrap", "A sword.",
            },
            Dump(card));
    }

    [Fact]
    public void An_hq_row_adds_the_hq_bonuses_and_marks_the_title_and_icon()
    {
        var card = ItemTooltipText.Build(Sword(), Quality.Hq);

        Assert.Equal("Sample Sword (HQ)", card.Title);
        Assert.True(card.HqIcon);
        // Both damage bonuses arrive; only the weapon's own damage line is drawn, and neither becomes a bonus line.
        Assert.Equal(
            new[]
            {
                "[]", "Physical Damage = 153", "Delay = 2.24",
                "[]", "Item Level 770", "GLA PLD", "Lv. 100",
                "[Bonuses]", "Strength = +541", "Vitality = +595", "Determination = +30",
                "[]", "Materia slots: 2 (advanced melding allowed)", "Dye channels: 2", "Unique, Untradable",
                "[] wrap", "A sword.",
            },
            Dump(card));
    }

    [Fact]
    public void A_magic_weapon_shows_its_magic_damage_line_with_the_hq_bonus()
    {
        var brush = Sword() with { IsMagicWeapon = true, MagicDamage = 138 };

        var main = ItemTooltipText.Build(brush, Quality.Hq).Sections[0];

        Assert.Equal(new TooltipLine[] { new("Magic Damage", "146"), new("Delay", "2.24") }, main.Lines);
    }

    [Fact]
    public void Defense_and_block_take_their_hq_bonuses_even_from_zero_with_block_strength_first()
    {
        var shield = Plain() with
        {
            IsEquipment = true, CanBeHq = true,
            HqBonuses =
            [
                new(17, "Block Rate", 185), new(18, "Block Strength", 186), new(21, "Defense", 1),
                new(24, "Magic Defense", 2),
            ],
        };
        var withBase = shield with { Defense = 100, MagicDefense = 200, BlockRate = 1000, BlockStrength = 2000 };

        Assert.Equal(
            new[] { "[]", "Defense = 1", "Magic Defense = 2", "Block Strength = 186", "Block Rate = 185", "[]", "Item Level 0" },
            Dump(ItemTooltipText.Build(shield, Quality.Hq)));
        Assert.Equal(
            new[] { "[]", "Defense = 101", "Magic Defense = 202", "Block Strength = 2186", "Block Rate = 1185", "[]", "Item Level 0" },
            Dump(ItemTooltipText.Build(withBase, Quality.Hq)));
    }

    [Fact]
    public void An_nq_row_ignores_the_hq_bonuses()
    {
        var card = ItemTooltipText.Build(Sword(), Quality.Nq);

        Assert.Contains(new TooltipLine("Physical Damage", "138"), card.Sections[0].Lines);
        Assert.Equal(new TooltipLine[] { new("Strength", "+487"), new("Vitality", "+535") }, card.Sections[2].Lines);
    }

    [Fact]
    public void An_item_that_cannot_be_hq_shows_nq_values_on_an_hq_row()
    {
        var sword = Sword() with { CanBeHq = false };

        var card = ItemTooltipText.Build(sword, Quality.Hq);

        Assert.Equal("Sample Sword", card.Title);
        Assert.False(card.HqIcon);
        Assert.Equal(Dump(ItemTooltipText.Build(sword, Quality.Nq)), Dump(card));
        Assert.Contains("Physical Damage = 138", Dump(card));
    }

    [Fact]
    public void A_material_card_has_no_main_values_or_requirements()
    {
        var ingot = Plain() with
        {
            Name = "Iron Ingot", UiCategoryName = "Metal", SearchCategoryName = "Metals",
            ItemLevel = 14, EquipLevel = 1, JobsText = "All Classes", PhysicalDamage = 1, DelayMs = 1000, Defense = 1,
            MagicDefense = 1, BlockRate = 1, BlockStrength = 1, Description = "An ingot of smelted iron.",
        };

        var card = ItemTooltipText.Build(ingot, Quality.Nq);

        Assert.Equal(new[] { "[] wrap", "An ingot of smelted iron." }, Dump(card));
    }

    [Fact]
    public void Food_shows_its_nq_or_hq_effects_to_match_the_row()
    {
        Assert.Equal(
            new[] { "[Effects]", "Vitality = +8% (max 120)", "Critical Hit = +1" },
            Dump(ItemTooltipText.Build(Meal(), Quality.Nq)));
        Assert.Equal(
            new[] { "[Effects]", "Vitality = +10% (max 151)", "Critical Hit = +2" },
            Dump(ItemTooltipText.Build(Meal(), Quality.Hq)));
    }

    [Fact]
    public void The_exp_bonus_is_left_to_the_description()
    {
        var meal = Meal() with { ExpBonusPercent = 3 };

        Assert.Equal(Dump(ItemTooltipText.Build(Meal(), Quality.Nq)), Dump(ItemTooltipText.Build(meal, Quality.Nq)));
        Assert.Empty(ItemTooltipText.Build(Plain() with { ExpBonusPercent = 3 }, Quality.Nq).Sections);
    }

    [Fact]
    public void Sections_and_lines_with_nothing_to_say_are_left_out()
    {
        var bare = Plain() with { IsEquipment = true, ItemLevel = 5, AdvancedMelding = true };

        Assert.Equal(new[] { "[]", "Item Level 5" }, Dump(ItemTooltipText.Build(bare, Quality.Nq)));
    }

    [Theory]
    [InlineData(true, false, "Unique")]
    [InlineData(false, true, "Untradable")]
    public void A_single_flag_gets_a_line_of_its_own(bool unique, bool untradable, string expected)
    {
        var item = Plain() with { IsUnique = unique, IsUntradable = untradable };

        Assert.Equal(new[] { "[]", expected }, Dump(ItemTooltipText.Build(item, Quality.Nq)));
    }

    [Fact]
    public void Materia_slots_without_advanced_melding_say_only_the_count()
    {
        var ring = Plain() with { MateriaSlots = 1 };

        Assert.Equal(new[] { "[]", "Materia slots: 1" }, Dump(ItemTooltipText.Build(ring, Quality.Nq)));
    }

    [Fact]
    public void Blank_categories_and_a_blank_description_add_nothing()
    {
        var blank = ItemTooltipText.Build(Plain() with { UiCategoryName = " ", Description = " \r\n " }, Quality.Nq);

        Assert.Empty(blank.Subtitle);
        Assert.Empty(blank.Sections);
        Assert.Equal(new[] { "Metal" }, ItemTooltipText.Build(Plain() with { UiCategoryName = "Metal" }, Quality.Nq).Subtitle);
        Assert.Equal(
            new[] { "Market: Metals" },
            ItemTooltipText.Build(Plain() with { SearchCategoryName = "Metals" }, Quality.Nq).Subtitle);
    }

    [Fact]
    public void An_item_without_an_icon_passes_zero_through()
        => Assert.Equal(0u, ItemTooltipText.Build(Plain() with { IconId = 0 }, Quality.Nq).IconId);

    [Theory]
    [InlineData(2240, "2.24")]
    [InlineData(2960, "2.96")]
    [InlineData(3000, "3.00")]
    public void Delay_is_seconds_with_two_decimals_in_any_culture(int delayMs, string expected)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            var card = ItemTooltipText.Build(Plain() with { IsEquipment = true, DelayMs = delayMs }, Quality.Nq);

            Assert.Equal(new TooltipLine("Delay", expected), Assert.Single(card.Sections[0].Lines));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData(1, ItemNameColor.Common)]
    [InlineData(2, ItemNameColor.Uncommon)]
    [InlineData(3, ItemNameColor.Rare)]
    [InlineData(4, ItemNameColor.Relic)]
    [InlineData(7, ItemNameColor.Aetherial)]
    [InlineData(0, ItemNameColor.Common)]
    [InlineData(5, ItemNameColor.Common)]
    public void Rarity_picks_the_name_colour(byte rarity, ItemNameColor expected)
        => Assert.Equal(expected, ItemTooltipText.Build(Plain() with { Rarity = rarity }, Quality.Nq).Color);

    [Theory]
    [InlineData("One.\r\nTwo.", "One.\nTwo.")]
    [InlineData("One.\rTwo.", "One.\nTwo.")]
    [InlineData("city\u00ADstate", "citystate")]
    [InlineData("One.\n\n\n\n\nTwo.", "One.\n\nTwo.")]
    [InlineData("One.\r\n\r\n\r\nTwo.", "One.\n\nTwo.")]
    [InlineData("One.\r\n\r\nTwo.", "One.\n\nTwo.")]
    [InlineData("  \r\n One. \r\n ", "One.")]
    public void Descriptions_are_cleaned_for_drawing(string raw, string expected)
    {
        Assert.Equal(expected, ItemTooltipText.CleanDescription(raw));

        var section = Assert.Single(ItemTooltipText.Build(Plain() with { Description = raw }, Quality.Nq).Sections);
        Assert.Equal(new TooltipLine(expected, ""), Assert.Single(section.Lines));
    }
}
