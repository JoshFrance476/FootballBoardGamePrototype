using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Sprites;

/// <summary>A picture made of lines with smooth edges, which can start and end part of the way across a pixel. For
/// things that aren't pixel art, like the goals and corner posts.</summary>
/// <param name="corner">Where its top-left corner is, in the positions the lines use.</param>
/// <param name="size">How big it is, in pixels.</param>
internal sealed class SmoothLines(Point corner, Point size)
{
    // Red, green, blue and alpha from 0 to 1, with the colours already multiplied by the alpha. Whole numbers would
    // lose too much, as the net is many faint lines on top of each other.
    private readonly Vector4[] _pixels = new Vector4[size.X * size.Y];

    private static readonly Color Shade = new(150, 158, 172);       // of a pole

    public Point Corner => corner;

    /// <summary>An empty picture big enough for lines between some points.</summary>
    /// <param name="points">The points.</param>
    /// <param name="width">The width of the widest line.</param>
    public static SmoothLines Around(IReadOnlyCollection<Vector2> points, float width)
    {
        int edge = (int)Math.Ceiling(width / 2) + 3;        // for the lines' edges too
        var from = new Point((int)Math.Floor(points.Min(at => at.X)) - edge, (int)Math.Floor(points.Min(at => at.Y)) - edge);
        var to = new Point((int)Math.Ceiling(points.Max(at => at.X)) + edge, (int)Math.Ceiling(points.Max(at => at.Y)) + edge);
        return new(from, to - from);
    }

    /// <summary>A round pole: grey, with a lighter part towards the top left.</summary>
    public void Pole(Vector2 from, Vector2 to, float width, Color light)
    {
        var lit = new Vector2(-0.11f, -0.047f) * width;
        Line(from, to, width, Shade);
        Line(from + lit, to + lit, width * 0.66f, light);
    }

    /// <summary>Draw a line with round ends over what's there.</summary>
    public void Line(Vector2 from, Vector2 to, float width, Color colour, float alpha = 1)
    {
        var start = corner.ToVector2();
        (from, to) = (from - start, to - start);
        var along = to - from;
        float length = Math.Max(along.LengthSquared(), 1e-6f), reach = width / 2 + 1;
        int left = Math.Max(0, (int)(Math.Min(from.X, to.X) - reach)), right = Math.Min(size.X - 1, (int)(Math.Max(from.X, to.X) + reach));
        int top = Math.Max(0, (int)(Math.Min(from.Y, to.Y) - reach)), bottom = Math.Min(size.Y - 1, (int)(Math.Max(from.Y, to.Y) + reach));
        for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
            {
                // How much of the pixel is covered, from how far its middle is from the line
                var middle = new Vector2(x + 0.5f, y + 0.5f);
                var nearest = from + along * Math.Clamp(Vector2.Dot(middle - from, along) / length, 0, 1);
                float cover = Math.Clamp(width / 2 + 0.5f - Vector2.Distance(middle, nearest), 0, 1) * alpha;
                Cover(x, y, colour, cover);
            }
    }

    /// <summary>Fill in a triangle. Its corners go clockwise on the screen.</summary>
    public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color colour)
    {
        var start = corner.ToVector2();
        (a, b, c) = (a - start, b - start, c - start);
        for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            {
                // How far inside the nearest edge the middle of the pixel is
                var middle = new Vector2(x + 0.5f, y + 0.5f);
                float inside = Math.Min(Inside(a, b), Math.Min(Inside(b, c), Inside(c, a)));
                Cover(x, y, colour, Math.Clamp(inside + 0.5f, 0, 1));

                float Inside(Vector2 from, Vector2 to)
                {
                    var along = Vector2.Normalize(to - from);
                    return along.X * (middle.Y - from.Y) - along.Y * (middle.X - from.X);
                }
            }
    }

    /// <summary>Put a colour over a pixel, covering some of it.</summary>
    private void Cover(int x, int y, Color colour, float share)
    {
        if (share > 0)
            _pixels[y * size.X + x] = new Vector4(colour.ToVector3() * share, share) + _pixels[y * size.X + x] * (1 - share);
    }

    public Texture2D ToTexture(GraphicsDevice device)
    {
        var texture = new Texture2D(device, size.X, size.Y);
        texture.SetData([.. _pixels.Select(pixel => new Color(pixel))]);
        return texture;
    }
}
