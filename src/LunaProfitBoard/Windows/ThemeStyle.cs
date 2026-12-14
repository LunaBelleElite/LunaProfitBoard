// Ported from Luna Gil Tracker (same author, AGPL-3.0).
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using LunaProfitBoard.Core.Theme;

namespace LunaProfitBoard.Windows;

/// <summary>
/// Puts a <see cref="ThemePalette"/> onto ImGui. The only file in the plugin that pushes style: every push returns a
/// scope that pops exactly what it pushed.
/// </summary>
internal static class ThemeStyle
{
    // The id of the popup Dalamud opens from a window's title bar menu button. Dalamud draws it after the window's
    // Draw returns, with whatever Text colour is current then.
    private const string DalamudWindowMenu = "WindowSystemContextActions";

    private static ThemeSettings? paletteSource;
    private static ThemePalette? palette;

    /// <summary>
    /// The palette of the stored settings, worked out again only when the settings object changes (every edit makes a
    /// new one). Draw thread only.
    /// </summary>
    public static ThemePalette PaletteFor(ThemeSettings settings)
    {
        if (palette is null || !ReferenceEquals(settings, paletteSource))
        {
            paletteSource = settings;
            palette = ThemePalette.Build(ThemeResolver.Resolve(settings));
        }

        return palette;
    }

    /// <summary>
    /// For PreDraw: every colour and style variable, with Text set to the header text colour on top so the title bar,
    /// drawn when the window begins, can be read. Dispose in PostDraw.
    /// </summary>
    public static WindowScope PushWindow(ThemePalette p)
    {
        var colours = Colours(p);
        var vars = Vars();
        foreach (var (col, value) in colours)
            ImGui.PushStyleColor(col, value);
        ImGui.PushStyleColor(ImGuiCol.Text, p.HeaderText);
        foreach (var (var, value) in vars)
            ImGui.PushStyleVar(var, value);
        return new WindowScope(p, colours.Length + 1, vars.Length);
    }

    /// <summary>For the table header row: header text and header hover colours. Dispose before showing a tooltip.</summary>
    public static IDisposable PushHeaderRow(ThemePalette p)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, p.HeaderText);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, p.HeaderRowHovered);
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, p.HeaderRowActive);
        return new ColourScope(3);
    }

    /// <summary>An outline in the readable accent colour round the next framed control, such as a button that marks a setting as changed.</summary>
    public static IDisposable PushOutline(ThemePalette p)
    {
        ImGui.PushStyleColor(ImGuiCol.Border, p.CheckMark);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 1.5f * ImGuiHelpers.GlobalScale);
        return new OutlineScope();
    }

    /// <summary>Two thin lines in the accent colour across the content width.</summary>
    public static void DoubleRule(ThemePalette p)
    {
        var s = ImGuiHelpers.GlobalScale;
        var pos = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var draw = ImGui.GetWindowDrawList();
        draw.AddLine(new Vector2(pos.X, pos.Y + (0.5f * s)), new Vector2(pos.X + width, pos.Y + (0.5f * s)), p.Accent, s);
        draw.AddLine(new Vector2(pos.X, pos.Y + (2.5f * s)), new Vector2(pos.X + width, pos.Y + (2.5f * s)), p.Accent, s);
        ImGui.Dummy(new Vector2(width, 3f * s));
    }

    /// <summary>A packed colour as the vector ImGui's text and colour controls take. Always opaque.</summary>
    public static Vector4 ToVector(uint abgr) => new(
        (abgr & 0xFF) / 255f, ((abgr >> 8) & 0xFF) / 255f, ((abgr >> 16) & 0xFF) / 255f, 1f);

    /// <summary>The opaque packed colour of a vector from a colour editor.</summary>
    public static uint ToPacked(Vector4 v) => ThemeColour.FromRgb(Channel(v.X), Channel(v.Y), Channel(v.Z));

    private static byte Channel(float f) => (byte)Math.Clamp((int)MathF.Round(f * 255f), 0, 255);

    private static (ImGuiCol Col, uint Value)[] Colours(ThemePalette p) => new[]
    {
        (ImGuiCol.WindowBg, p.WindowBg),
        (ImGuiCol.ChildBg, p.ChildBg),
        (ImGuiCol.PopupBg, p.PopupBg),
        (ImGuiCol.Border, p.Border),
        (ImGuiCol.BorderShadow, p.BorderShadow),
        (ImGuiCol.TitleBg, p.TitleBg),
        (ImGuiCol.TitleBgActive, p.TitleBg),
        (ImGuiCol.TitleBgCollapsed, p.TitleBg),
        (ImGuiCol.Text, p.Text),
        (ImGuiCol.TextDisabled, p.TextDisabled),
        (ImGuiCol.FrameBg, p.FrameBg),
        (ImGuiCol.FrameBgHovered, p.FrameBgHovered),
        (ImGuiCol.FrameBgActive, p.FrameBgActive),
        (ImGuiCol.Button, p.Button),
        (ImGuiCol.ButtonHovered, p.ButtonHovered),
        (ImGuiCol.ButtonActive, p.ButtonActive),
        (ImGuiCol.Header, p.Selectable),
        (ImGuiCol.HeaderHovered, p.SelectableHovered),
        (ImGuiCol.HeaderActive, p.SelectableActive),
        (ImGuiCol.Tab, p.Tab),
        (ImGuiCol.TabHovered, p.TabHovered),
        (ImGuiCol.TabActive, p.TabActive),
        (ImGuiCol.TabUnfocused, p.TabUnfocused),
        (ImGuiCol.TabUnfocusedActive, p.TabUnfocusedActive),
        (ImGuiCol.TableHeaderBg, p.TableHeaderBg),
        (ImGuiCol.TableBorderStrong, p.TableBorderStrong),
        (ImGuiCol.TableBorderLight, p.TableBorderLight),
        (ImGuiCol.TableRowBg, p.TableRowBg),
        (ImGuiCol.TableRowBgAlt, p.TableRowBgAlt),
        (ImGuiCol.ScrollbarBg, p.ScrollbarBg),
        (ImGuiCol.ScrollbarGrab, p.ScrollbarGrab),
        (ImGuiCol.ScrollbarGrabHovered, p.ScrollbarGrabHovered),
        (ImGuiCol.ScrollbarGrabActive, p.ScrollbarGrabActive),
        (ImGuiCol.Separator, p.Separator),
        // The line shown while resizing a table column.
        (ImGuiCol.SeparatorHovered, p.ResizeGripHovered),
        (ImGuiCol.SeparatorActive, p.ResizeGripActive),
        (ImGuiCol.CheckMark, p.CheckMark),
        (ImGuiCol.SliderGrab, p.SliderGrab),
        (ImGuiCol.SliderGrabActive, p.SliderGrabActive),
        (ImGuiCol.TextSelectedBg, p.TextSelectedBg),
        (ImGuiCol.ResizeGrip, p.ResizeGrip),
        (ImGuiCol.ResizeGripHovered, p.ResizeGripHovered),
        (ImGuiCol.ResizeGripActive, p.ResizeGripActive),
        (ImGuiCol.NavHighlight, p.NavHighlight),
        (ImGuiCol.PlotHistogram, p.ProgressFill),
        (ImGuiCol.PlotHistogramHovered, p.ProgressFillHovered),
    };

    private static (ImGuiStyleVar Var, float Value)[] Vars()
    {
        var s = ImGuiHelpers.GlobalScale;
        return new[]
        {
            (ImGuiStyleVar.WindowRounding, 4f * s),
            (ImGuiStyleVar.FrameRounding, 2f * s),
            (ImGuiStyleVar.ChildRounding, 2f * s),
            (ImGuiStyleVar.PopupRounding, 2f * s),
            (ImGuiStyleVar.ScrollbarRounding, 2f * s),
            (ImGuiStyleVar.WindowBorderSize, 1f * s),
            (ImGuiStyleVar.FrameBorderSize, 0f),
        };
    }

    /// <summary>What <see cref="PushWindow"/> pushed. A second Dispose does nothing.</summary>
    internal sealed class WindowScope : IDisposable
    {
        private readonly int vars;
        private int colours;
        private bool done;

        internal WindowScope(ThemePalette palette, int colours, int vars)
        {
            Palette = palette;
            this.colours = colours;
            this.vars = vars;
        }

        /// <summary>The colours this window was pushed with, the same for the whole frame.</summary>
        public ThemePalette Palette { get; }

        /// <summary>
        /// For the whole of Draw: Text back to the body text colour. While Dalamud's title bar menu is open the colour
        /// is left pushed, so that menu (drawn after Draw) can be read, and it is popped with the window's colours.
        /// </summary>
        public IDisposable PushBody()
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Palette.Text);
            return new BodyScope(this);
        }

        public void Dispose()
        {
            if (done) return;
            done = true;
            ImGui.PopStyleVar(vars);
            ImGui.PopStyleColor(colours);
        }

        private sealed class BodyScope(WindowScope window) : IDisposable
        {
            private bool done;

            public void Dispose()
            {
                if (done) return;
                done = true;
                if (ImGui.IsPopupOpen(DalamudWindowMenu))
                    window.colours++;
                else
                    ImGui.PopStyleColor(1);
            }
        }
    }

    private sealed class ColourScope(int colours) : IDisposable
    {
        private bool done;

        public void Dispose()
        {
            if (done) return;
            done = true;
            ImGui.PopStyleColor(colours);
        }
    }

    private sealed class OutlineScope : IDisposable
    {
        private bool done;

        public void Dispose()
        {
            if (done) return;
            done = true;
            ImGui.PopStyleVar(1);
            ImGui.PopStyleColor(1);
        }
    }
}
