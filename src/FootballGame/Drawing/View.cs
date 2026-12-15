using Microsoft.Xna.Framework;

namespace FootballGame.Drawing;

/// <summary>A point in layout units, which can be fractions.</summary>
public readonly record struct Spot(double X, double Y)
{
    public static implicit operator Spot((double X, double Y) point) => new(point.X, point.Y);
    public static implicit operator Spot(Point point) => new(point.X, point.Y);
}

/// <summary>Turns layout units into pixels.
///
/// Menus are laid out for an 800 x 600 screen (SCREEN_SIZE) and drawn at the window's real size.
/// Positions and sizes are turned into pixels one by one as they're drawn, so text and shapes are sharp
/// at any size. The match is laid out in pixels: scale 1.</summary>
/// <param name="Scale">Pixels per layout unit.</param>
/// <param name="Left">Where layout (0, 0) is, in pixels.</param>
/// <param name="Top">Where layout (0, 0) is, in pixels.</param>
public readonly record struct View(double Scale, int Left, int Top)
{
    public static readonly View Pixels = new(1, 0, 0);

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.ToEven);

    public Point ToPixels(Spot point) => new(Round(Left + point.X * Scale), Round(Top + point.Y * Scale));

    public Spot FromPixels(Spot point) => new((point.X - Left) / Scale, (point.Y - Top) / Scale);

    /// <summary>A length in pixels: at least 1, unless it's 0.</summary>
    public int Length(double length) => length == 0 ? 0 : Math.Max(1, Round(length * Scale));

    /// <summary>A rect in pixels. Its edges are rounded, not its size, so rects that touch still touch.</summary>
    public Rectangle ToPixels(Rectangle rect)
    {
        var topLeft = ToPixels((rect.X, rect.Y));
        var bottomRight = ToPixels((rect.Right, rect.Bottom));
        return new(topLeft, bottomRight - topLeft);
    }

    /// <summary>A rect in pixels, in layout units.</summary>
    public Rectangle FromPixels(Rectangle rect)
    {
        var (x, y) = FromPixels((rect.X, rect.Y));
        return new(Round(x), Round(y), Round(rect.Width / Scale), Round(rect.Height / Scale));
    }
}
