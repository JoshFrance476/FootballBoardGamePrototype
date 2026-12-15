using FootballGame.Core;
using FootballGame.Drawing;
using Microsoft.Xna.Framework;

namespace FootballGame.Ui;

/// <summary>Action tags (move, pass, shoot...) drawn as coloured pills.</summary>
public static class TagPills
{
    public static int PillWidth(this Painter painter, string tag, int size = 12) => painter.TextSize(tag, size).X + 12;

    public static int PillsWidth(this Painter painter, IReadOnlyCollection<string> tags, int size = 12, int gap = 4) =>
        tags.Sum(tag => painter.PillWidth(tag, size)) + gap * Math.Max(0, tags.Count - 1);

    /// <param name="painter">Draws it.</param>
    /// <param name="rect">Where it goes.</param>
    /// <param name="tag">The tag. "" draws an empty pill.</param>
    /// <param name="size">The font size.</param>
    /// <param name="faded">Greyed out.</param>
    /// <param name="outline">With a line round it.</param>
    public static void DrawPill(this Painter painter, Rectangle rect, string tag, int size = 12, bool faded = false,
                                bool outline = false)
    {
        var settings = painter.Settings;
        var fill = settings.TagColours.TryGetValue(tag, out var colour) ? colour : settings.MidGrey;
        if (faded)
        {
            var grey = settings.ButtonDisabledColour;
            fill = new((byte)((fill.R + grey.R) / 2), (byte)((fill.G + grey.G) / 2), (byte)((fill.B + grey.B) / 2));
        }
        var pixels = painter.View.ToPixels(rect);
        painter.PixelRect(fill, pixels, radius: pixels.Height / 2);
        if (outline)
            painter.PixelRect(settings.TextColour, pixels, painter.View.Length(2), pixels.Height / 2);
        if (tag != "")
            painter.PixelText(tag, pixels.Center, size, settings.TagTextColour, Anchor.Centre);
    }

    /// <summary>A row of pills. Returns the row's rect.</summary>
    /// <param name="painter">Draws them.</param>
    /// <param name="tags">The tags, left to right.</param>
    /// <param name="at">The middle of the row's left end, or its right end if fromRight.</param>
    /// <param name="size">The font size.</param>
    /// <param name="gap">The space between them.</param>
    /// <param name="fromRight">The position is the right end.</param>
    /// <param name="faded">Greyed out.</param>
    public static Rectangle DrawPills(this Painter painter, IReadOnlyCollection<string> tags, Point at, int size = 12,
                                      int gap = 4, bool fromRight = false, bool faded = false)
    {
        int height = painter.FontHeight(size) + 2, width = painter.PillsWidth(tags, size, gap);
        int x = fromRight ? at.X - width : at.X;
        var row = new Rectangle(x, at.Y - height / 2, width, height);
        foreach (string tag in tags)
        {
            var rect = new Rectangle(x, row.Top, painter.PillWidth(tag, size), height);
            painter.DrawPill(rect, tag, size, faded);
            x = rect.Right + gap;
        }
        return row;
    }
}
