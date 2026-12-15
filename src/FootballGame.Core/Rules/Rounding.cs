namespace FootballGame.Core;

/// <summary>Rounding for numbers players see.</summary>
public static class Rounding
{
    /// <summary>To the nearest whole number, the way people do it: 12.5 is 13. Below zero, -12.5 is -13, so
    /// losing points rounds like gaining them.</summary>
    public static double HalfUp(double value) =>
        // 0.145 * 100 comes out a hair under 14.5, so tidy that up before looking for a half
        Math.Round(Math.Round(value, 9, MidpointRounding.AwayFromZero), MidpointRounding.AwayFromZero);
}
