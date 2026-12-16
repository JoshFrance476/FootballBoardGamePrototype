using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Sprites;

/// <summary>A picture made of lines with smooth edges, which can start and end part of the way across a pixel. For
/// things that aren't pixel art, like the goals.</summary>
/// <param name="corner">Where its top-left corner is, in the positions the lines use.</param>
/// <param name="size">How big it is, in pixels.</param>
internal sealed class SmoothLines(Point corner, Point size)
{
    // Red, green, blue and alpha from 0 to 1, with the colours already multiplied by the alpha. Whole numbers would
    // lose too much, as the net is many faint lines on top of each other.
    private readonly Vector4[] _pixels = new Vector4[size.X * size.Y];

    public Point Corner => corner;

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
                if (cover > 0)
                    _pixels[y * size.X + x] = new Vector4(colour.ToVector3() * cover, cover) + _pixels[y * size.X + x] * (1 - cover);
            }
    }

    public Texture2D ToTexture(GraphicsDevice device)
    {
        var texture = new Texture2D(device, size.X, size.Y);
        texture.SetData([.. _pixels.Select(pixel => new Color(pixel))]);
        return texture;
    }
}
