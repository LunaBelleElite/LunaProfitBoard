// Ported from Luna Gil Tracker (same author, AGPL-3.0).
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using LunaProfitBoard.Core.Services;
using LunaProfitBoard.Core.Theme;

namespace LunaProfitBoard.Windows;

/// <summary>
/// The settings window: the appearance theme (preset, colours, copy and paste). Drawing only: the theme rules are in
/// <c>Core.Theme</c> and the wording in <see cref="SettingsText"/>.
/// </summary>
internal sealed class SettingsWindow : Window
{
    private static readonly ThemeSlot[] PreviewSlots =
        [ThemeSlot.Page, ThemeSlot.Panel, ThemeSlot.Accent, ThemeSlot.Text, ThemeSlot.Gain, ThemeSlot.Loss];

    private readonly Configuration config;

    // Draw-thread state only.
    private ThemeStyle.WindowScope? style;
    private bool dirty;
    private bool pasteFailed;

    internal SettingsWindow(Configuration config)
        : base(SettingsText.WindowTitle + "###LunaProfitBoardSettings")
    {
        this.config = config;
        Size = new Vector2(520, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(360, 300),
            MaximumSize = new Vector2(4000, 4000),
        };
    }

    public override void PreDraw() => style = ThemeStyle.PushWindow(ThemeStyle.PaletteFor(config.Theme));

    public override void PostDraw()
    {
        style?.Dispose();
        style = null;
    }

    public override void OnClose() => FlushUnsaved();

    /// <summary>Writes the settings if a change is still waiting.</summary>
    public void FlushUnsaved()
    {
        if (!dirty) return;
        dirty = false;
        config.Save();
    }

    public override void Draw()
    {
        using var body = style!.PushBody();
        var palette = style.Palette;

        ImGui.PushTextWrapPos(0f);
        ImGui.TextDisabled(SettingsText.Intro);
        ImGui.PopTextWrapPos();

        if (ImGui.CollapsingHeader(SettingsText.Appearance + "###appearance", ImGuiTreeNodeFlags.DefaultOpen))
            DrawAppearance(palette);

        // Saved once the mouse is released, not on every frame of a colour drag. Outside the section, so closing the
        // section does not leave a change unsaved.
        if (dirty && !ImGui.IsMouseDown(ImGuiMouseButton.Left))
            FlushUnsaved();
    }

    private void Apply(ThemeSettings next)
    {
        config.Theme = next;
        pasteFailed = false;
        dirty = true;
    }

    private void DrawAppearance(ThemePalette palette)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var stored = config.Theme;
        var theme = ThemeResolver.Resolve(stored);

        var presets = ThemePresets.All;
        var names = presets.Select(p => p.DisplayName).ToArray();
        var index = 0;
        for (var i = 0; i < presets.Count; i++)
        {
            if (presets[i].Id == stored.PresetId)
                index = i;
        }

        ImGui.SetNextItemWidth(200f * scale);
        if (ImGui.Combo(SettingsText.PresetLabel + "###preset", ref index, names, names.Length))
            Apply(new ThemeSettings { PresetId = presets[index].Id, Overrides = new Dictionary<string, uint>(stored.Overrides) });
        Tip(SettingsText.PresetTooltip);

        var swatch = new Vector2(26f * scale, 26f * scale);
        foreach (var slot in PreviewSlots)
        {
            var colour = ThemeStyle.ToVector(theme[slot]);
            ImGui.ColorButton("##preview" + slot, colour,
                ImGuiColorEditFlags.NoAlpha | ImGuiColorEditFlags.NoPicker | ImGuiColorEditFlags.NoTooltip, swatch);
            Tip(ThemeSlots.DisplayName(slot));
            ImGui.SameLine();
        }
        ImGui.TextDisabled(SettingsText.PreviewLabel);

        foreach (var group in ThemeSlots.Groups)
        {
            ImGui.Spacing();
            ImGui.TextUnformatted(SettingsText.GroupTitle(group));
            foreach (var slot in ThemeSlots.EditableInGroup(group))
                DrawSlot(stored, theme, slot);
        }

        ImGui.Spacing();
        if (ImGui.Button(SettingsText.ResetToPreset + "###resetToPreset"))
            Apply(ThemeResolver.ResetAll(stored));
        Tip(SettingsText.ResetToPresetTooltip);

        ImGui.SameLine();
        if (ImGui.Button(SettingsText.CopyTheme + "###copyTheme"))
        {
            ImGui.SetClipboardText(ThemeText.Serialize(stored));
            pasteFailed = false;
        }
        Tip(SettingsText.CopyThemeTooltip);

        ImGui.SameLine();
        if (ImGui.Button(SettingsText.PasteTheme + "###pasteTheme"))
        {
            if (ThemeText.TryParse(ImGui.GetClipboardText(), out var parsed))
                Apply(parsed);
            else
                pasteFailed = true;
        }
        Tip(SettingsText.PasteThemeTooltip);

        if (pasteFailed)
        {
            ImGui.PushTextWrapPos(0f);
            ImGui.TextColored(ThemeStyle.ToVector(palette.Loss), SettingsText.PasteFailed);
            ImGui.PopTextWrapPos();
        }
    }

    private void DrawSlot(ThemeSettings stored, BoardTheme theme, ThemeSlot slot)
    {
        var colour = ThemeStyle.ToVector(theme[slot]);
        if (ImGui.ColorEdit4("##theme" + slot, ref colour,
            ImGuiColorEditFlags.NoAlpha | ImGuiColorEditFlags.Uint8 | ImGuiColorEditFlags.NoInputs))
            Apply(ThemeResolver.SetOverride(stored, slot, ThemeStyle.ToPacked(colour)));
        Tip(SettingsText.SlotTooltip(slot));

        ImGui.SameLine();
        ImGui.TextUnformatted(ThemeSlots.DisplayName(slot));
        Tip(SettingsText.SlotTooltip(slot));

        if (stored.Overrides.ContainsKey(slot.ToString()))
        {
            ImGui.SameLine();
            if (ImGui.SmallButton(SettingsText.SlotReset + "###reset" + slot))
                Apply(ThemeResolver.ResetSlot(stored, slot));
            Tip(SettingsText.SlotResetTooltip);
        }
    }

    // Wrapped, so the long colour sentences stay readable.
    private static void Tip(string text)
    {
        if (!ImGui.IsItemHovered())
            return;
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 24f);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }
}
