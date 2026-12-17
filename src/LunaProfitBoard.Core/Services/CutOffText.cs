namespace LunaProfitBoard.Core.Services;

/// <summary>
/// When table text counts as cut off, and what hovering it shows. Only <see cref="IsCut"/> is ported in spirit from Luna Gil
/// Tracker's CutOff; <see cref="Hover"/> is new. Cut-off headings are the library table's (TableHeaderText).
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
}
