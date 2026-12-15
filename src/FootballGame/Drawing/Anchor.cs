using Microsoft.Xna.Framework;

namespace FootballGame.Drawing;

/// <summary>Which point of a picture or line of text goes on the position given.</summary>
public enum Anchor
{
    TopLeft, MidTop, TopRight,
    MidLeft, Centre, MidRight,
    BottomLeft, MidBottom, BottomRight,
}

public static class Anchors
{
    /// <summary>A rect of this size with its anchor on the point.</summary>
    public static Rectangle Place(this Anchor anchor, Point point, int width, int height) => new(
        point.X - ((int)anchor % 3) switch { 0 => 0, 1 => width / 2, _ => width },
        point.Y - ((int)anchor / 3) switch { 0 => 0, 1 => height / 2, _ => height },
        width, height);
}
