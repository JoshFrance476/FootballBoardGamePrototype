using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Sprites;

/// <summary>Shrinks big pictures smoothly, for markers: each new pixel is the average of everything it covers, part
/// pixels counting in proportion. (Pixel art is never shrunk: it's enlarged by whole numbers.)</summary>
internal static class SmoothArt
{
    /// <summary>Shrink a picture.</summary>
    /// <param name="art">The picture.</param>
    /// <param name="scale">How big each of its pixels will be: less than 1.</param>
    /// <param name="left">Where its left edge goes. It can be part of the way across a pixel.</param>
    /// <param name="top">Where its top edge goes.</param>
    /// <returns>The new picture, with colours already multiplied by their alpha, its size, and the whole pixel its
    /// top-left corner goes on.</returns>
    public static (Color[] Pixels, Point Size, Point Corner) Shrink(Art art, double scale, double left, double top)
    {
        var corner = new Point((int)Math.Floor(left), (int)Math.Floor(top));
        var size = new Point((int)Math.Ceiling(left + art.Width * scale) - corner.X,
                             (int)Math.Ceiling(top + art.Height * scale) - corner.Y);
        var across = Enumerable.Range(0, size.X).Select(x => Covered(corner.X + x - left, scale, art.Width)).ToList();
        var down = Enumerable.Range(0, size.Y).Select(y => Covered(corner.Y + y - top, scale, art.Height)).ToList();

        var pixels = new Color[size.X * size.Y];
        for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            {
                double red = 0, green = 0, blue = 0, alpha = 0;
                foreach (var (fromY, shareY) in down[y])
                    foreach (var (fromX, shareX) in across[x])
                    {
                        var colour = art[fromX, fromY];
                        // Clear pixels have a colour too, often black, which mustn't darken the edges
                        double share = shareX * shareY * colour.A / 255;
                        red += colour.R * share;
                        green += colour.G * share;
                        blue += colour.B * share;
                        alpha += 255 * share;
                    }
                pixels[y * size.X + x] = new(Whole(red), Whole(green), Whole(blue), Whole(alpha));
            }
        return (pixels, size, corner);
    }

    private static byte Whole(double value) => (byte)Math.Clamp(Math.Round(value), 0, 255);

    /// <summary>The old pixels that a new one covers along one side, and how much of the new one each fills.</summary>
    private static List<(int Old, double Share)> Covered(double start, double scale, int length)
    {
        double from = start / scale, to = (start + 1) / scale;
        var covered = new List<(int, double)>();
        for (int old = Math.Max(0, (int)Math.Floor(from)); old < Math.Min(length, to); old++)
            covered.Add((old, (Math.Min(to, old + 1) - Math.Max(from, old)) * scale));
        return covered;
    }
}
