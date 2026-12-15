using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Sprites;

/// <summary>A picture in memory, to make other pictures from. Each pixel is either there or clear.</summary>
internal sealed class Art(int width, int height)
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public Color[] Pixels { get; } = new Color[width * height];

    public Color this[int x, int y]
    {
        get => Pixels[y * Width + x];
        set => Pixels[y * Width + x] = value;
    }

    public static Art Load(GraphicsDevice device, string path)
    {
        using var texture = Texture2D.FromFile(device, path);
        var art = new Art(texture.Width, texture.Height);
        texture.GetData(art.Pixels);
        return art;
    }

    /// <summary>Is this pixel part of the picture?</summary>
    public bool IsDrawn(int x, int y) => this[x, y].A > 127;

    /// <summary>The row just below its lowest pixels.</summary>
    public int Bottom => Array.FindLastIndex(Pixels, pixel => pixel.A > 127) / Width + 1;

    /// <summary>Draw another picture on this one, with its top-left corner at (left, top).</summary>
    public void Add(Art other, int left, int top)
    {
        for (int y = Math.Max(0, -top); y < Math.Min(other.Height, Height - top); y++)
            for (int x = Math.Max(0, -left); x < Math.Min(other.Width, Width - left); x++)
            {
                var (over, under) = (other[x, y], this[left + x, top + y]);
                if (over.A == 0)
                    continue;
                int rest = under.A * (255 - over.A) / 255, alpha = over.A + rest;
                byte Mix(byte a, byte b) => (byte)((a * over.A + b * rest) / alpha);
                this[left + x, top + y] = new(Mix(over.R, under.R), Mix(over.G, under.G), Mix(over.B, under.B), (byte)alpha);
            }
    }

    /// <summary>Mirrored left to right.</summary>
    public Art Flipped()
    {
        var art = new Art(Width, Height);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                art[Width - 1 - x, y] = this[x, y];
        return art;
    }

    /// <summary>The picture's shape in plain white, to be drawn in any colour.</summary>
    /// <param name="filled">Fill in any space it encloses: for an outline like the highlight, the whole
    /// hexagon. Everything that can't be reached from the edge of the picture counts as inside.</param>
    public Art Shape(bool filled)
    {
        var outside = new bool[Pixels.Length];
        if (filled)
        {
            // Spread in from the edges, but only across and up or down. Pixel-art diagonals are only
            // joined at the corners, so moving diagonally as well would leak through them.
            var queue = new Stack<Point>();
            for (int x = 0; x < Width; x++)
            {
                queue.Push(new(x, 0));
                queue.Push(new(x, Height - 1));
            }
            for (int y = 0; y < Height; y++)
            {
                queue.Push(new(0, y));
                queue.Push(new(Width - 1, y));
            }
            while (queue.TryPop(out var at))
            {
                if (at.X < 0 || at.Y < 0 || at.X >= Width || at.Y >= Height || outside[at.Y * Width + at.X] || IsDrawn(at.X, at.Y))
                    continue;
                outside[at.Y * Width + at.X] = true;
                queue.Push(new(at.X + 1, at.Y));
                queue.Push(new(at.X - 1, at.Y));
                queue.Push(new(at.X, at.Y + 1));
                queue.Push(new(at.X, at.Y - 1));
            }
        }
        var shape = new Art(Width, Height);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                if (filled ? !outside[y * Width + x] : IsDrawn(x, y))
                    shape[x, y] = Color.White;
        return shape;
    }

    /// <summary>The picture on the graphics card. SpriteBatch wants colours already multiplied by their
    /// alpha.</summary>
    public Texture2D ToTexture(GraphicsDevice device)
    {
        var texture = new Texture2D(device, Width, Height);
        texture.SetData([.. Pixels.Select(pixel => Color.FromNonPremultiplied(pixel.R, pixel.G, pixel.B, pixel.A))]);
        return texture;
    }
}
