namespace LunaProfitBoard.Core.Services;

/// <summary>
/// When table text counts as cut off, and what hovering it shows. Only <see cref="IsCut"/> is ported in spirit from Luna Gil
/// Tracker's CutOff; the two text helpers are new.
/// </summary>
public static class CutOffText
{
    /// <summary>True when the text did not fit its column (more than half a pixel over), or ran past the visible edge.</summary>
    /// <param name="textWidth">The drawn text's width.</param>
    /// <param name="available">The cell width before drawing.</param>
    /// <param name="itemRight">The drawn text's right edge, in screen space.</param>
    /// <param name="visibleRight">The right edge of the visible table area, in screen space.</param>
    public static bool IsCut(float textWidth, float available, float itemRight, float visibleRight)
        => textWidth > available + 0.5f || itemRight > visibleRight;

    /// <summary>The hover text of a cell: the whole text when cut, then the note; null when there is nothing to show.</summary>
    /// <param name="text">The cell text.</param>
    /// <param name="cut">Whether it is cut off.</param>
    /// <param name="note">Other hover text, or null.</param>
    public static string? Hover(string text, bool cut, string? note)
        => cut ? (note is null ? text : text + "\n" + note) : note;

    /// <summary>A column heading's hover text, naming the column first when its heading is cut off.</summary>
    /// <param name="name">The heading.</param>
    /// <param name="tooltip">What the column holds.</param>
    /// <param name="cut">Whether the heading is cut off.</param>
    public static string WithName(string name, string tooltip, bool cut) => cut ? name + "\n" + tooltip : tooltip;

    /// <summary>
    /// The width Dear ImGui keeps beside a sortable column heading for its sort arrow, whether or not the arrow is drawn. A heading
    /// longer than what is left is drawn with "...".
    /// </summary>
    /// <param name="fontSize">The font size.</param>
    /// <param name="framePaddingX">The horizontal frame padding.</param>
    public static float SortArrowWidth(float fontSize, float framePaddingX) => MathF.Floor(fontSize * 0.65f + framePaddingX);
}
