// Ported from Luna Gil Tracker (same author, AGPL-3.0).
using LunaPluginsLibrary.Theme;

namespace LunaProfitBoard.Core.Theme;

/// <summary>
/// One colour for every <see cref="ThemeSlot"/>, each a packed uint in 0xAABBGGRR order. Immutable; two themes
/// with the same colours are equal.
/// </summary>
/// <param name="Page">The page backdrop.</param>
/// <param name="Panel">The main surface.</param>
/// <param name="PanelAlt">The alternate surface.</param>
/// <param name="Rule">Separator lines.</param>
/// <param name="Accent">The highlight colour.</param>
/// <param name="Text">Body text.</param>
/// <param name="TextMuted">Dimmed text.</param>
/// <param name="HeaderBg">Header background.</param>
/// <param name="HeaderText">Header text.</param>
/// <param name="Gain">Gain colour.</param>
/// <param name="Loss">Loss colour.</param>
/// <param name="Warning">Warning colour.</param>
/// <param name="Border">Outlines.</param>
/// <param name="ButtonHover">Hovered button.</param>
/// <param name="ButtonActive">Pressed button.</param>
/// <param name="ScrollGrab">Scrollbar grab.</param>
/// <param name="ScrollGrabHover">Hovered scrollbar grab.</param>
/// <param name="Selection">Selected row.</param>
public sealed record BoardTheme(
    uint Page, uint Panel, uint PanelAlt, uint Rule, uint Accent, uint Text, uint TextMuted, uint HeaderBg,
    uint HeaderText, uint Gain, uint Loss, uint Warning, uint Border, uint ButtonHover, uint ButtonActive, uint ScrollGrab,
    uint ScrollGrabHover, uint Selection)
{
    /// <summary>The board's theme for the library's resolved colours, slot for slot.</summary>
    /// <param name="colours">The colours, as <see cref="ThemeResolver.Resolve"/> gives them.</param>
    /// <returns>The theme.</returns>
    public static BoardTheme From(ThemeColours colours)
    {
        ArgumentNullException.ThrowIfNull(colours);
        return new BoardTheme(
            Page: colours[ThemeSlot.Page],
            Panel: colours[ThemeSlot.Panel],
            PanelAlt: colours[ThemeSlot.PanelAlt],
            Rule: colours[ThemeSlot.Rule],
            Accent: colours[ThemeSlot.Accent],
            Text: colours[ThemeSlot.Text],
            TextMuted: colours[ThemeSlot.TextMuted],
            HeaderBg: colours[ThemeSlot.HeaderBg],
            HeaderText: colours[ThemeSlot.HeaderText],
            Gain: colours[ThemeSlot.Gain],
            Loss: colours[ThemeSlot.Loss],
            Warning: colours[ThemeSlot.Warning],
            Border: colours[ThemeSlot.Border],
            ButtonHover: colours[ThemeSlot.ButtonHover],
            ButtonActive: colours[ThemeSlot.ButtonActive],
            ScrollGrab: colours[ThemeSlot.ScrollGrab],
            ScrollGrabHover: colours[ThemeSlot.ScrollGrabHover],
            Selection: colours[ThemeSlot.Selection]);
    }

    /// <summary>The colour of one slot.</summary>
    /// <param name="slot">The slot.</param>
    /// <returns>Its packed colour.</returns>
    public uint this[ThemeSlot slot] => slot switch
    {
        ThemeSlot.Page => Page,
        ThemeSlot.Panel => Panel,
        ThemeSlot.PanelAlt => PanelAlt,
        ThemeSlot.Rule => Rule,
        ThemeSlot.Accent => Accent,
        ThemeSlot.Text => Text,
        ThemeSlot.TextMuted => TextMuted,
        ThemeSlot.HeaderBg => HeaderBg,
        ThemeSlot.HeaderText => HeaderText,
        ThemeSlot.Gain => Gain,
        ThemeSlot.Loss => Loss,
        ThemeSlot.Warning => Warning,
        ThemeSlot.Border => Border,
        ThemeSlot.ButtonHover => ButtonHover,
        ThemeSlot.ButtonActive => ButtonActive,
        ThemeSlot.ScrollGrab => ScrollGrab,
        ThemeSlot.ScrollGrabHover => ScrollGrabHover,
        ThemeSlot.Selection => Selection,
        _ => throw new ArgumentOutOfRangeException(nameof(slot)),
    };

    /// <summary>A copy with one slot changed.</summary>
    /// <param name="slot">The slot to change.</param>
    /// <param name="colour">The new packed colour.</param>
    /// <returns>The changed copy.</returns>
    public BoardTheme With(ThemeSlot slot, uint colour) => slot switch
    {
        ThemeSlot.Page => this with { Page = colour },
        ThemeSlot.Panel => this with { Panel = colour },
        ThemeSlot.PanelAlt => this with { PanelAlt = colour },
        ThemeSlot.Rule => this with { Rule = colour },
        ThemeSlot.Accent => this with { Accent = colour },
        ThemeSlot.Text => this with { Text = colour },
        ThemeSlot.TextMuted => this with { TextMuted = colour },
        ThemeSlot.HeaderBg => this with { HeaderBg = colour },
        ThemeSlot.HeaderText => this with { HeaderText = colour },
        ThemeSlot.Gain => this with { Gain = colour },
        ThemeSlot.Loss => this with { Loss = colour },
        ThemeSlot.Warning => this with { Warning = colour },
        ThemeSlot.Border => this with { Border = colour },
        ThemeSlot.ButtonHover => this with { ButtonHover = colour },
        ThemeSlot.ButtonActive => this with { ButtonActive = colour },
        ThemeSlot.ScrollGrab => this with { ScrollGrab = colour },
        ThemeSlot.ScrollGrabHover => this with { ScrollGrabHover = colour },
        ThemeSlot.Selection => this with { Selection = colour },
        _ => throw new ArgumentOutOfRangeException(nameof(slot)),
    };
}
