namespace FootballGame.Core;

/// <summary>Pure hex-grid geometry for pointy-top hexes in axial (q, r)
/// coordinates. Nothing in here knows about drawing, the rules or the settings.</summary>
public static class HexMath
{
    /// <summary>a / b rounded down, like Python's //. C#'s / rounds towards
    /// zero, which is wrong for negative coordinates.</summary>
    public static int FloorDiv(int a, int b) => (int)Math.Floor((double)a / b);

    /// <summary>a % b that's never negative (for positive b), like Python's %.</summary>
    public static int Mod(int a, int b) => ((a % b) + b) % b;

    /// <summary>Axial coordinates for a rectangular board, every other row shifted.
    ///
    /// In axial coordinates a straight column leans diagonally, so each pair of
    /// rows shifts the q range left by one to keep the board rectangular.
    /// The shifted rows sit half a tile to the right of the others and get one
    /// tile fewer: then both side edges zigzag the same way and the board is an
    /// exact mirror image left-to-right. Normally the second row (and every
    /// other row after it) is shifted; with shiftTop the top row is.</summary>
    public static List<Hex> RectangleCoords(int cols, int rows, bool shiftTop = false)
    {
        var coords = new List<Hex>();
        for (int r = 0; r < rows; r++)
        {
            int start = RowStart(r, shiftTop);
            int length = cols - (RowIsShort(r, shiftTop) ? 1 : 0);
            for (int q = start; q < start + length; q++)
                coords.Add(new Hex(q, r));
        }
        return coords;
    }

    /// <summary>The q of the leftmost tile in row r of a RectangleCoords board.</summary>
    public static int RowStart(int r, bool shiftTop = false) =>
        shiftTop ? -FloorDiv(r + 1, 2) : -FloorDiv(r, 2);

    /// <summary>True for the shifted rows of a RectangleCoords board (one tile fewer).</summary>
    public static bool RowIsShort(int r, bool shiftTop = false) =>
        Mod(r, 2) == (shiftTop ? 0 : 1);
}
