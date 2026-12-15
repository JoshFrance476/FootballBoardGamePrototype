using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Immutable;

namespace FootballGame.Core;

/// <summary>A point on screen (or in the unit layout used for measuring).</summary>
public readonly record struct Pixel(double X, double Y);

/// <summary>Pure hex-grid geometry for pointy-top hexes in axial (q, r)
/// coordinates. Nothing in here knows about drawing, the rules or the settings.
///
/// Some results are remembered: they never change, are asked for constantly by the
/// AI's search, and there are only a few hundred different ones. The AI searches on
/// another thread, so what's remembered has to be safe to share.</summary>
public static class HexMath
{
    private static readonly double Sqrt3 = Math.Sqrt(3);

    // --- Python's whole-number division ---

    /// <summary>a / b rounded down, like Python's //. C#'s / rounds towards
    /// zero, which is wrong for negative coordinates.</summary>
    public static int FloorDiv(int a, int b) => (int)Math.Floor((double)a / b);

    /// <summary>a % b that's never negative (for positive b), like Python's %.</summary>
    public static int Mod(int a, int b) => ((a % b) + b) % b;

    /// <summary>The same for numbers with decimals.</summary>
    public static double Mod(double a, double b) => ((a % b) + b) % b;

    // --- The board's shape ---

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

    // --- Directions and distances ---

    /// <summary>The six neighbour offsets, clockwise on screen starting from east:
    /// east, south-east, south-west, west, north-west, north-east.
    /// A direction is stored as an index into this list.</summary>
    public static readonly ImmutableArray<Hex> Directions =
        [new(1, 0), new(0, 1), new(-1, 1), new(-1, 0), new(0, -1), new(1, -1)];

    /// <summary>Number of steps between two hexes.
    ///
    /// With the third cube coordinate s = -q - r, the distance is the largest
    /// of the three coordinate differences, which equals half their sum.</summary>
    public static int Distance(Hex a, Hex b)
    {
        int dq = a.Q - b.Q;
        int dr = a.R - b.R;
        return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;   // never negative, so / is safe
    }

    private static readonly ConcurrentDictionary<Hex, ImmutableArray<Hex>> NeighbourCache = new();

    /// <summary>The six neighbouring coordinates, in Directions order.</summary>
    public static ImmutableArray<Hex> Neighbours(Hex coord) =>
        NeighbourCache.GetOrAdd(coord, static c => [.. Directions.Select(d => new Hex(c.Q + d.Q, c.R + d.R))]);

    private static readonly ConcurrentDictionary<(Hex, Hex, int?), int> DirectionCache = new();

    /// <summary>Index into Directions that points most nearly from hex a toward hex b.
    ///
    /// For moves that aren't in a straight hex line, this is the nearest of the
    /// six directions by on-screen angle. A move exactly halfway between two
    /// directions picks whichever is closer to prefer (e.g. the current
    /// facing), so the player turns as little as possible.</summary>
    public static int DirectionToward(Hex a, Hex b, int? prefer = null) =>
        DirectionCache.GetOrAdd((a, b, prefer), static key => FindDirection(key.Item1, key.Item2, key.Item3));

    private static int FindDirection(Hex a, Hex b, int? prefer)
    {
        var from = ToPixel(a, 1);
        var to = ToPixel(b, 1);
        // 0 = east, clockwise on screen
        double angle = Mod(double.RadiansToDegrees(Math.Atan2(to.Y - from.Y, to.X - from.X)), 360);

        // The smallest angle wins, then the smallest turn, then the first direction.
        // Angles are rounded so that a tie isn't decided by floating-point error.
        return Enumerable.Range(0, 6).MinBy(direction =>
        {
            double off = Math.Abs(angle - 60 * direction) % 360;
            off = Math.Round(Math.Min(off, 360 - off), 6, MidpointRounding.ToEven);
            int turn = prefer is { } p ? Mod(direction - p, 6) : 0;
            return (off, Math.Min(turn, 6 - turn), direction);
        });
    }

    // --- Offsets and facing ---

    /// <summary>Rotate an axial offset clockwise by steps * 60 degrees.
    ///
    /// In cube coordinates (q, r, s), one clockwise step is
    /// (q, r, s) -> (-r, -s, -q). With s = -q - r that gives
    /// q' = -r and r' = q + r.</summary>
    public static Hex RotateOffset(Hex offset, int steps)
    {
        for (int i = Mod(steps, 6); i > 0; i--)
            offset = new Hex(-offset.R, offset.Q + offset.R);
        return offset;
    }

    /// <summary>An offset reflected left-to-right: same row, opposite side.
    /// (q, r) -> (-q - r, r) keeps r (the row) and negates the on-screen x.</summary>
    public static Hex MirrorOffset(Hex offset) => new(-offset.Q - offset.R, offset.R);

    /// <summary>An action offset (written for a right-facing player) as it applies to a
    /// player with this facing: unchanged facing right, mirrored facing left.</summary>
    public static Hex OffsetForFacing(Hex offset, int facing) =>
        facing == Facing.Right ? offset : MirrorOffset(offset);

    /// <summary>The opposite facing: right to left, left to right.</summary>
    public static int Flipped(int facing) => facing == Facing.Right ? Facing.Left : Facing.Right;

    /// <summary>Which way a player faces after moving from start to end: the side they
    /// moved towards, or their current facing if the move was straight up/down.</summary>
    public static int FacingAfterMove(Hex start, Hex end, int current)
    {
        double dx = ToPixel(end, 1).X - ToPixel(start, 1).X;
        if (Math.Abs(dx) < 1e-9)
            return current;
        return dx > 0 ? Facing.Right : Facing.Left;
    }

    /// <summary>True if a neighbour in Directions[direction] is on the side a player
    /// with this facing is looking at. Every hex neighbour is either to the
    /// right (east, north-east, south-east) or to the left.</summary>
    public static bool IsInFront(int facing, int direction)
    {
        bool toTheRight = direction is 0 or 1 or 5;
        return toTheRight == (facing == Facing.Right);
    }

    // --- Pixels ---

    /// <summary>Pixel centre of the pointy-top hex at an axial coordinate.
    ///
    /// The gap is applied by laying hexes out as if they were slightly larger
    /// than they're drawn. Neighbouring centres are sqrt(3) * spacing apart, so
    /// adding gap / sqrt(3) to the size opens up exactly gap pixels between
    /// every pair of touching edges.</summary>
    public static Pixel ToPixel(Hex coord, double size, double gap = 0, Pixel origin = default)
    {
        double spacing = size + gap / Sqrt3;
        return new Pixel(origin.X + spacing * Sqrt3 * (coord.Q + coord.R / 2.0),
                         origin.Y + spacing * 1.5 * coord.R);
    }

    /// <summary>Axial coordinate of the hex nearest to a pixel.
    ///
    /// This is ToPixel run backwards. It gives fractional coordinates,
    /// which Round snaps to the nearest whole hex.</summary>
    public static Hex FromPixel(Pixel point, double size, double gap = 0, Pixel origin = default)
    {
        double spacing = size + gap / Sqrt3;
        double px = (point.X - origin.X) / spacing;
        double py = (point.Y - origin.Y) / spacing;
        return Round(Sqrt3 / 3 * px - py / 3, 2.0 / 3 * py);
    }

    /// <summary>Round fractional axial coordinates to the nearest hex.
    ///
    /// Rounding q and r separately picks the wrong hex near some edges. Using
    /// the third cube coordinate s (q + r + s == 0): round all three, then
    /// rebuild whichever one moved the most from the other two.</summary>
    public static Hex Round(double q, double r)
    {
        double s = -q - r;
        int rq = (int)Math.Round(q, MidpointRounding.ToEven);
        int rr = (int)Math.Round(r, MidpointRounding.ToEven);
        int rs = (int)Math.Round(s, MidpointRounding.ToEven);
        double dq = Math.Abs(rq - q), dr = Math.Abs(rr - r), ds = Math.Abs(rs - s);
        if (dq > dr && dq > ds)
            rq = -rr - rs;
        else if (dr > ds)
            rr = -rq - rs;
        return new Hex(rq, rr);
    }

    /// <summary>True if a point is inside the drawn pointy-top hex (not in the gap).</summary>
    public static bool PointInHex(Pixel point, Pixel centre, double size)
    {
        double dx = Math.Abs(point.X - centre.X);
        double dy = Math.Abs(point.Y - centre.Y);
        return dx <= Sqrt3 / 2 * size && dy <= size - dx / Sqrt3;
    }

    /// <summary>The six corner points of a pointy-top hex.</summary>
    public static Pixel[] Corners(Pixel centre, double size)
    {
        var points = new Pixel[6];
        for (int i = 0; i < 6; i++)
        {
            double angle = double.DegreesToRadians(60 * i - 30);
            points[i] = new Pixel(centre.X + size * Math.Cos(angle), centre.Y + size * Math.Sin(angle));
        }
        return points;
    }

    // --- What a straight line crosses ---

    private const double TouchTolerance = 1e-6;   // in hex-size units: absorbs floating-point error on exact edges

    private static readonly ConcurrentDictionary<(Hex, Hex), FrozenSet<Hex>> BetweenCache = new();

    /// <summary>Hexes the straight line from the centre of a to the centre of b touches,
    /// not counting a and b themselves.
    ///
    /// "Touches" includes grazing: a line that runs exactly along the edge
    /// between two hexes, or clips a corner, counts both of them. Works for
    /// any two hexes, not just ones in a straight hex line.</summary>
    public static FrozenSet<Hex> TilesBetween(Hex a, Hex b) =>
        BetweenCache.GetOrAdd((a, b), static key => FindTilesBetween(key.Item1, key.Item2));

    private static FrozenSet<Hex> FindTilesBetween(Hex a, Hex b)
    {
        int steps = Distance(a, b);
        if (steps <= 1)
            return [];      // neighbours share an edge; nothing lies between

        // Work in a unit layout (size 1, no gap): same geometry as the screen
        var start = ToPixel(a, 1);
        var end = ToPixel(b, 1);

        // Candidates: the hex under each half-step point along the line, plus
        // their neighbours. Anything the line touches is within one step of one
        // of those, so this finds them all without checking the whole board.
        var candidates = new HashSet<Hex>();
        for (int i = 0; i <= 2 * steps; i++)
        {
            double t = i / (2.0 * steps);
            var coord = FromPixel(new Pixel(start.X + (end.X - start.X) * t, start.Y + (end.Y - start.Y) * t), 1);
            candidates.Add(coord);
            candidates.UnionWith(Neighbours(coord));
        }
        candidates.Remove(a);
        candidates.Remove(b);

        return candidates.Where(coord => SegmentTouchesHex(start, end, ToPixel(coord, 1), 1)).ToFrozenSet();
    }

    /// <summary>True if segment p1-p2 touches the closed pointy-top hex (edges and corners count).</summary>
    private static bool SegmentTouchesHex(Pixel p1, Pixel p2, Pixel centre, double size)
    {
        if (PointInHex(p1, centre, size + TouchTolerance))
            return true;
        var corners = Corners(centre, size);
        for (int i = 0; i < 6; i++)
            if (SegmentsDistance(p1, p2, corners[i], corners[(i + 1) % 6]) <= TouchTolerance)
                return true;
        return false;
    }

    /// <summary>Positive if o->a->b turns one way, negative the other, 0 if in line.</summary>
    private static double Cross(Pixel o, Pixel a, Pixel b) =>
        (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);

    private static double PointSegmentDistance(Pixel p, Pixel a, Pixel b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        double lengthSquared = dx * dx + dy * dy;
        double t = lengthSquared == 0 ? 0 : ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lengthSquared;
        t = Math.Clamp(t, 0, 1);
        return double.Hypot(p.X - (a.X + t * dx), p.Y - (a.Y + t * dy));
    }

    /// <summary>Shortest distance between segments p1-p2 and q1-q2 (0 if they cross).</summary>
    private static double SegmentsDistance(Pixel p1, Pixel p2, Pixel q1, Pixel q2)
    {
        if (Cross(q1, q2, p1) * Cross(q1, q2, p2) < 0 && Cross(p1, p2, q1) * Cross(p1, p2, q2) < 0)
            return 0;
        return Math.Min(Math.Min(PointSegmentDistance(p1, q1, q2), PointSegmentDistance(p2, q1, q2)),
                        Math.Min(PointSegmentDistance(q1, p1, p2), PointSegmentDistance(q2, p1, p2)));
    }
}
