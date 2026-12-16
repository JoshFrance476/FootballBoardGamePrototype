using Microsoft.Xna.Framework;

namespace FootballGame.Effects;

/// <summary>How the ground is bent to look tilted: the top is narrower than the bottom, which stays as wide as it was,
/// and the height doesn't change. The things standing on the ground and the mouse use this, and the ground's picture
/// does the same sums in Tilt.fx, so they always agree.
///
/// Upright and level lines stay straight, which is why the width changes evenly down the screen.</summary>
/// <param name="Narrower">How much narrower the top is: 0.1 = 10%.</param>
/// <param name="Squash">How much the rows are squashed towards the top: 0 = evenly spaced, 1 = as a camera would see
/// them.</param>
public readonly record struct Bend(double Narrower, double Squash)
{
    /// <summary>How wide the top is, as a share of the bottom.</summary>
    public double TopWidth => 1 - Narrower;

    /// <summary>How far away the top looks, if the bottom is 1 away. It's what moves the rows. A camera sees something
    /// this much further away this much smaller, so with a full squash it matches the width.</summary>
    public double TopDistance => 1 / (1 - Narrower * Squash);

    /// <summary>Where a place on the flat ground is once it's bent.</summary>
    /// <param name="x">Across, in pixels.</param>
    /// <param name="y">Down, in pixels.</param>
    /// <param name="ground">What the ground covers.</param>
    public (double X, double Y) ToScreen(double x, double y, Rectangle ground)
    {
        double flat = (y - ground.Y) / ground.Height;
        double down = flat / (TopDistance + (1 - TopDistance) * flat);
        double middle = ground.X + ground.Width / 2.0;
        return (middle + (x - middle) * WidthAt(down), ground.Y + down * ground.Height);
    }

    /// <summary>ToScreen backwards: the place on the flat ground that's at a position on the screen. Above and below
    /// the ground there's nothing to find, so a position there is left as it is.</summary>
    public (double X, double Y) ToGround(double x, double y, Rectangle ground)
    {
        double down = (y - ground.Y) / ground.Height;
        if (down is < 0 or > 1)
            return (x, y);
        double flat = TopDistance * down / (1 + (TopDistance - 1) * down);
        double middle = ground.X + ground.Width / 2.0;
        return (middle + (x - middle) / WidthAt(down), ground.Y + flat * ground.Height);
    }

    private double WidthAt(double down) => TopWidth + (1 - TopWidth) * down;
}
