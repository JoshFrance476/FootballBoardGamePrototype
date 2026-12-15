using FootballGame.Core;

namespace FootballGame.Tests;

/// <summary>Whole-number division that rounds down, where C#'s rounds towards zero.</summary>
public class HexMathTests
{
    [Theory]
    [InlineData(-3, 2, -2, 1)]
    [InlineData(-4, 2, -2, 0)]
    [InlineData(3, 2, 1, 1)]
    public void DivisionRoundsDown(int a, int b, int quotient, int remainder)
    {
        Assert.Equal(quotient, HexMath.FloorDiv(a, b));
        Assert.Equal(remainder, HexMath.Mod(a, b));
        Assert.Equal(remainder, HexMath.Mod((double)a, b));
    }
}
