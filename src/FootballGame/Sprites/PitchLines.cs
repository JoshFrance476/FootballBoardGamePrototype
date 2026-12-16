using FootballGame.Effects;
using Microsoft.Xna.Framework;

namespace FootballGame.Sprites;

/// <summary>Where the outside lines of the pitch markings are, in the art's pixels from the field's top-left corner.
/// Each is the middle of its line.</summary>
public readonly record struct PitchLines(double Left, double Right, double Top, double Bottom)
{
    /// <summary>Half way along the goal lines: the middle of the goals.</summary>
    public double Middle => (Top + Bottom) / 2;

    /// <summary>The part of the field inside the lines, not counting the lines themselves, which are 1 pixel wide.</summary>
    public Rectangle Inside => new((int)(Left + 0.5), (int)(Top + 0.5), (int)(Right - Left - 1), (int)(Bottom - Top - 1));
}

/// <summary>The ground that goals and corner posts stand on.</summary>
/// <param name="Lines">Where the pitch's lines are.</param>
/// <param name="Field">The size of the field, in the art's pixels.</param>
/// <param name="Scale">How many pixels each of the art's pixels is drawn as.</param>
/// <param name="Bend">How the pitch is tilted. Null = it's flat.</param>
public readonly record struct Ground(PitchLines Lines, Point Field, int Scale, Bend? Bend)
{
    /// <summary>Where something above the ground is, in pixels from the field's top-left corner.
    ///
    /// Only the ground is tilted. The place it's above is moved to where that is on the tilted ground, and from there
    /// it's straight up the screen, so things stand upright like the players.</summary>
    /// <param name="x">Across the flat field, in the art's pixels.</param>
    /// <param name="y">Down it.</param>
    /// <param name="up">How high above it.</param>
    public Vector2 PointOf(double x, double y, double up)
    {
        (x, y) = (x * Scale, y * Scale);
        if (Bend is { } bend)
            (x, y) = bend.ToScreen(x, y, new(0, 0, Field.X * Scale, Field.Y * Scale));
        return new((float)x, (float)(y - up * Scale));
    }
}
