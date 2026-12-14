namespace LunaProfitBoard.Core.Theme;

/// <summary>
/// Every colour the plugin draws with, worked out from a <see cref="BoardTheme"/> so that text stays readable on
/// the preset themes. Colours are packed uint in 0xAABBGGRR order. A colour a person picks is not promised to be
/// readable; the states derived from it are moved until they are, where that is possible.
/// </summary>
public sealed class ThemePalette
{
    private const uint Opaque = 0xFF000000u;
    private const uint Transparent = 0u;
    private const uint HalfAlpha = 0x80000000u;
    private const int Steps = 20;
    private const double MarkContrast = 3.0;
    private const double TableLineStrength = 0.45;

    private ThemePalette(BoardTheme theme)
    {
        const double min = ThemeSurfaces.MinTextContrast;

        Body = ThemeSurfaces.BodyColour(theme);
        Panel = theme.Panel;
        PanelAlt = theme.PanelAlt;
        Stripe = Mix(theme.Panel, theme.PanelAlt, 0.5);
        Surfaces = new[] { Body, Panel, Stripe, PanelAlt };

        Text = theme.Text;
        Muted = Readable(theme.TextMuted, Surfaces, theme.Text, min);
        Gain = Readable(theme.Gain, Surfaces, theme.Text, min);
        Loss = Readable(theme.Loss, Surfaces, theme.Text, min);
        Warning = Readable(theme.Warning, Surfaces, theme.Text, min);
        Accent = theme.Accent;

        ButtonHovered = Fill(PanelAlt, theme.Accent, Text, 0.25);
        ButtonActive = Fill(PanelAlt, theme.Accent, Text, 0.45);

        Selectable = Fill(Panel, theme.Selection, Text, 0.20);
        SelectableHovered = Fill(Panel, theme.Selection, Text, 0.30);
        SelectableActive = Fill(Panel, theme.Selection, Text, 0.45);

        // Light themes draw the band's label in the body text colour on a paled band (as Luna Gil Tracker does); dark themes
        // keep the header colours.
        HeaderText = ThemeSurfaces.IsLight(theme) ? theme.Text : theme.HeaderText;
        TitleBg = ThemeSurfaces.BandColour(theme);
        TableHeaderBg = TitleBg;
        HeaderRowHovered = Fill(TableHeaderBg, theme.Accent, HeaderText, 0.25);
        HeaderRowActive = Fill(TableHeaderBg, theme.Accent, HeaderText, 0.45);

        CheckMark = Readable(theme.Accent, new[] { PanelAlt, ButtonHovered, ButtonActive, Panel }, Text, MarkContrast);
        ProgressFill = Fill(PanelAlt, theme.Accent, Text, 0.6);

        Border = theme.Border;
        Rule = theme.Rule;
        TableLine = Mix(theme.Rule, theme.Text, TableLineStrength);
        ScrollbarGrab = theme.ScrollGrab;
        ScrollbarGrabHovered = theme.ScrollGrabHover;
        SliderGrabActive = theme.ButtonActive;
        TableRowBgAlt = WithHalfAlpha(PanelAlt);
        TextSelectedBg = WithHalfAlpha(theme.Selection);
    }

    private uint Rule { get; }

    private uint TableLine { get; }

    /// <summary>The window body.</summary>
    public uint Body { get; }

    /// <summary>The main surface: the table's child region and every popup and tooltip.</summary>
    public uint Panel { get; }

    /// <summary>A striped table row: the alternate surface at half strength over the panel.</summary>
    public uint Stripe { get; }

    /// <summary>The alternate surface.</summary>
    public uint PanelAlt { get; }

    /// <summary>Every surface that plain coloured text may be drawn on.</summary>
    public IReadOnlyList<uint> Surfaces { get; }

    /// <summary>Body text.</summary>
    public uint Text { get; }

    /// <summary>Dimmed text.</summary>
    public uint Muted { get; }

    /// <summary>Money gained.</summary>
    public uint Gain { get; }

    /// <summary>Money lost, and errors.</summary>
    public uint Loss { get; }

    /// <summary>Warnings.</summary>
    public uint Warning { get; }

    /// <summary>The theme's highlight colour as picked, for decoration that carries no text.</summary>
    public uint Accent { get; }

    /// <summary>Text on the title bar and the table header row: the body text on a light theme, the header text otherwise.</summary>
    public uint HeaderText { get; }

    /// <summary>Window background.</summary>
    public uint WindowBg => Body;

    /// <summary>Child region background.</summary>
    public uint ChildBg => Panel;

    /// <summary>Popup and tooltip background.</summary>
    public uint PopupBg => Panel;

    /// <summary>Title bar background in all three of its states.</summary>
    public uint TitleBg { get; }

    /// <summary>Table header row background.</summary>
    public uint TableHeaderBg { get; }

    /// <summary>A table header under the pointer.</summary>
    public uint HeaderRowHovered { get; }

    /// <summary>A table header being pressed.</summary>
    public uint HeaderRowActive { get; }

    /// <summary>Text of a disabled item.</summary>
    public uint TextDisabled => Muted;

    /// <summary>Outlines.</summary>
    public uint Border { get; }

    /// <summary>Outline shadow (none).</summary>
    public uint BorderShadow => Transparent;

    /// <summary>A button at rest.</summary>
    public uint Button => PanelAlt;

    /// <summary>A button under the pointer.</summary>
    public uint ButtonHovered { get; }

    /// <summary>A button being pressed.</summary>
    public uint ButtonActive { get; }

    /// <summary>An input box at rest.</summary>
    public uint FrameBg => Button;

    /// <summary>An input box under the pointer.</summary>
    public uint FrameBgHovered => ButtonHovered;

    /// <summary>An input box being pressed.</summary>
    public uint FrameBgActive => ButtonActive;

    /// <summary>A selected menu or dropdown entry.</summary>
    public uint Selectable { get; }

    /// <summary>A menu or dropdown entry under the pointer.</summary>
    public uint SelectableHovered { get; }

    /// <summary>A menu or dropdown entry being pressed.</summary>
    public uint SelectableActive { get; }

    /// <summary>The tick in a ticked box.</summary>
    public uint CheckMark { get; }

    /// <summary>A slider handle.</summary>
    public uint SliderGrab => CheckMark;

    /// <summary>A slider handle being dragged.</summary>
    public uint SliderGrabActive { get; }

    /// <summary>The keyboard or gamepad focus outline.</summary>
    public uint NavHighlight => CheckMark;

    /// <summary>The filled part of a progress bar.</summary>
    public uint ProgressFill { get; }

    /// <summary>The filled part of a progress bar under the pointer.</summary>
    public uint ProgressFillHovered => ProgressFill;

    /// <summary>A tab at rest.</summary>
    public uint Tab => Button;

    /// <summary>A tab under the pointer.</summary>
    public uint TabHovered => ButtonHovered;

    /// <summary>The open tab.</summary>
    public uint TabActive => ButtonActive;

    /// <summary>A tab at rest in an unfocused window.</summary>
    public uint TabUnfocused => Button;

    /// <summary>The open tab in an unfocused window.</summary>
    public uint TabUnfocusedActive => ButtonActive;

    /// <summary>Outer table lines: the rule pulled toward the text so columns stand apart (ImGui's table lines cannot be thicker).</summary>
    public uint TableBorderStrong => TableLine;

    /// <summary>Inner table lines: the rule pulled toward the text so columns stand apart (ImGui's table lines cannot be thicker).</summary>
    public uint TableBorderLight => TableLine;

    /// <summary>A table row (none, the surface below shows).</summary>
    public uint TableRowBg => Transparent;

    /// <summary>Every other table row.</summary>
    public uint TableRowBgAlt { get; }

    /// <summary>Separator lines.</summary>
    public uint Separator => Rule;

    /// <summary>The window resize grip.</summary>
    public uint ResizeGrip => Rule;

    /// <summary>The resize grip under the pointer.</summary>
    public uint ResizeGripHovered => Accent;

    /// <summary>The resize grip being dragged.</summary>
    public uint ResizeGripActive => Accent;

    /// <summary>The scrollbar track.</summary>
    public uint ScrollbarBg => Panel;

    /// <summary>The scrollbar grab.</summary>
    public uint ScrollbarGrab { get; }

    /// <summary>The scrollbar grab under the pointer.</summary>
    public uint ScrollbarGrabHovered { get; }

    /// <summary>The scrollbar grab being dragged.</summary>
    public uint ScrollbarGrabActive => Accent;

    /// <summary>Highlighted text in an input box.</summary>
    public uint TextSelectedBg { get; }

    /// <summary>Works out the colours for a theme.</summary>
    /// <param name="theme">The theme.</param>
    /// <returns>The palette.</returns>
    public static ThemePalette Build(BoardTheme theme) => new(theme);

    /// <summary>
    /// A colour for text drawn inside a tooltip or popup that no slot covers, moved toward the body text until it
    /// can be read on the panel.
    /// </summary>
    /// <param name="colour">The wanted colour.</param>
    /// <returns>The readable colour.</returns>
    public uint OnPopup(uint colour) => Readable(colour, new[] { Panel }, Text, ThemeSurfaces.MinTextContrast);

    // Blends two colours channel by channel, rounding halves away from zero. The result is opaque.
    internal static uint Mix(uint a, uint b, double t)
    {
        uint Channel(int shift)
        {
            var x = (int)((a >> shift) & 0xFF);
            var y = (int)((b >> shift) & 0xFF);
            return (uint)Math.Round(x + ((y - x) * t), MidpointRounding.AwayFromZero) << shift;
        }

        return Opaque | Channel(0) | Channel(8) | Channel(16);
    }

    // The first of fg moved 0, 1/20, 2/20 ... of the way to "toward" that reads on every surface; else "toward".
    internal static uint Readable(uint fg, IReadOnlyList<uint> surfaces, uint toward, double min)
    {
        for (var k = 0; k <= Steps; k++)
        {
            var candidate = Mix(fg, toward, (double)k / Steps);
            if (surfaces.All(s => ThemeSurfaces.Contrast(candidate, s) >= min))
            {
                return candidate;
            }
        }

        return toward;
    }

    // The strongest blend of the accent into the surface, up to maxT, on which the text still reads; else the surface.
    internal static uint Fill(uint surface, uint accent, uint text, double maxT)
    {
        for (var k = (int)Math.Round(maxT * Steps, MidpointRounding.AwayFromZero); k >= 0; k--)
        {
            var candidate = Mix(surface, accent, (double)k / Steps);
            if (ThemeSurfaces.Contrast(text, candidate) >= ThemeSurfaces.MinTextContrast)
            {
                return candidate;
            }
        }

        return surface;
    }

    private static uint WithHalfAlpha(uint colour) => (colour & 0x00FFFFFF) | HalfAlpha;
}
