using FootballGame.Core;
using FootballGame.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Sprites;

/// <summary>A picture at the size it was drawn, and its pivot: the pixel that lines up with something
/// else, like the centre of a tile.</summary>
public sealed record Sprite(Texture2D Texture, Point Pivot)
{
    /// <summary>How far down its lowest visible pixels go: the row just below them.</summary>
    public int Bottom { get; init; } = Texture.Height;

    public Point Size => new(Texture.Width, Texture.Height);

    /// <summary>Draw it with its pivot on a point.</summary>
    /// <param name="painter">Draws it.</param>
    /// <param name="at">The point, in pixels.</param>
    /// <param name="scale">How many pixels each of the art's pixels is drawn as. A whole number, so the art
    /// stays crisp.</param>
    /// <param name="tint">For plain shapes: the colour to draw it in.</param>
    public void Draw(Painter painter, Point at, int scale, Colour? tint = null) =>
        painter.Picture(Texture, Covers(at, scale).Location, scale, tint);

    /// <summary>The pixels it covers when it's drawn there.</summary>
    public Rectangle Covers(Point at, int scale) =>
        new(at.X - Pivot.X * scale, at.Y - Pivot.Y * scale, Texture.Width * scale, Texture.Height * scale);
}
