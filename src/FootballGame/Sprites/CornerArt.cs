using Microsoft.Xna.Framework;

namespace FootballGame.Sprites;

/// <summary>How big the corner posts are, in the art's pixels: the CORNER_ settings.</summary>
/// <param name="Height">From the ground to the top.</param>
/// <param name="Thickness">Of the post.</param>
/// <param name="Flag">How long the flag is. 0 = there isn't one.</param>
public readonly record struct CornerSize(double Height, double Thickness, double Flag);

/// <summary>Draws the corner posts: white, with a red pennant that always points right. Like the goals they're smooth
/// lines, and stand upright on a tilted pitch.</summary>
internal static class CornerArt
{
    /// <summary>Everything a picture of a corner post depends on.</summary>
    /// <param name="IsLeft">At the left end, or the right.</param>
    /// <param name="IsNear">At the bottom of the screen, or the top.</param>
    /// <param name="Size">How big it is.</param>
    /// <param name="Ground">What it stands on.</param>
    public readonly record struct Look(bool IsLeft, bool IsNear, CornerSize Size, Ground Ground);

    private static readonly Color Post = new(226, 230, 236), Flag = new(222, 30, 38);

    /// <summary>The flag's height, compared with its length.</summary>
    private const double FlagShape = 0.75;

    /// <summary>Where a point on the post is, in pixels from the field's top-left corner.</summary>
    public static Vector2 PointOf(Look look, double up)
    {
        var lines = look.Ground.Lines;
        return look.Ground.PointOf(look.IsLeft ? lines.Left : lines.Right, look.IsNear ? lines.Bottom : lines.Top, up);
    }

    public static SmoothLines Draw(Look look)
    {
        var (height, thickness, flag) = look.Size;
        int scale = look.Ground.Scale;
        Vector2 foot = PointOf(look, 0), top = PointOf(look, height);
        // A flag can't be taller than its post
        float length = (float)flag * scale, tall = (float)Math.Min(flag * FlagShape, height) * scale;
        var picture = SmoothLines.Around([foot, top, top + new Vector2(length, 0)], (float)thickness * scale);
        // The flag first, so the post covers the edge that's fixed to it
        if (flag > 0)
            picture.Triangle(top, top + new Vector2(length, tall / 2), top + new Vector2(0, tall), Flag);
        picture.Pole(foot, top, (float)thickness * scale, Post);
        return picture;
    }
}
