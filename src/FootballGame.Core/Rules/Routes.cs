using System.Collections.Concurrent;

namespace FootballGame.Core;

/// <summary>The ways from one tile to another.
///
/// A player or ball moving along the ground takes a shortest route, tile by tile.
/// There can be several (two forward and one up can go via the tile above or the tile
/// ahead). Routes can go through teammates but not opponents, for players and passes
/// alike. With no clear route, the move or pass can't be made.
///
/// A route is a list of coordinates, start and end included.</summary>
public static class Routes
{
    private static readonly ConcurrentDictionary<(Hex, Hex), IReadOnlyList<Hex[]>> Cache = new();

    /// <summary>Every shortest route from start to end on an endless grid. In order of
    /// preference, so the first is taken when nothing else separates them.</summary>
    public static IReadOnlyList<Hex[]> Shortest(Hex start, Hex end) =>
        Cache.GetOrAdd((start, end), static key => InOrderOfPreference(All(key.Item1, key.Item2)));

    /// <summary>The shortest routes from start to end that stay on the pitch and only go
    /// through empty tiles, or tiles with players of the team `through` on them (the start
    /// and end tiles can have anyone on them). In order of preference. Empty if there are
    /// none: the move can't be made.</summary>
    public static List<Hex[]> Clear(Board board, Hex start, Hex end, Team? through = null)
    {
        var found = new List<Hex[]>();
        foreach (var route in Shortest(start, end))
            if (IsClear(board, route, through))
                found.Add(route);
        return found;
    }

    private static bool IsClear(Board board, Hex[] route, Team? through)
    {
        for (int i = 0; i < route.Length; i++)
        {
            if (board.Find(route[i]) is not { } tile)
                return false;
            bool between = i > 0 && i < route.Length - 1;
            if (between && tile.Player != null && tile.Player.Team != through)
                return false;
        }
        return true;
    }

    /// <summary>True if there's no clear route from start to end for a team's player or
    /// pass: every route has an opponent on it.</summary>
    public static bool Blocked(Board board, Team team, Hex start, Hex end)
    {
        foreach (var route in Shortest(start, end))
            if (IsClear(board, route, team))
                return false;
        return true;
    }

    /// <summary>Where a route goes across (or past) the tile `around`: the first tile of a
    /// step from a tile next to `around` to another tile next to it. Null if it doesn't.</summary>
    public static Hex? CrossingPoint(IReadOnlyList<Hex> route, Hex around)
    {
        for (int i = 0; i + 1 < route.Count; i++)
            if (HexMath.Distance(route[i], around) == 1 && HexMath.Distance(route[i + 1], around) == 1)
                return route[i];
        return null;
    }

    private static List<Hex[]> All(Hex start, Hex end)
    {
        if (start == end)
            return [[start]];
        int distance = HexMath.Distance(start, end);
        var found = new List<Hex[]>();
        foreach (var step in HexMath.Neighbours(start))
            if (HexMath.Distance(step, end) == distance - 1)
                foreach (var rest in All(step, end))
                    found.Add([start, .. rest]);
        return found;
    }

    /// <summary>Which of several equally good routes to take. First the one whose tiles
    /// stay closest to the straight line from start to end, then the one going across
    /// (left/right) before up or down, so an action aimed up takes the mirror image of its
    /// route aimed down. A move straight up or down the screen has two mirror-image
    /// routes: it goes right first.</summary>
    private static List<Hex[]> InOrderOfPreference(List<Hex[]> routes) =>
        [.. routes.OrderBy(PreferenceKey, Comparer<double[]>.Create(CompareInTurn))];

    private static double[] PreferenceKey(Hex[] route)
    {
        var points = route.Select(coord => HexMath.ToPixel(coord, 1)).ToArray();
        double width = points[^1].X - points[0].X, height = points[^1].Y - points[0].Y;
        double length = double.Hypot(width, height);
        if (length == 0)
            length = 1;
        double offLine = points.Skip(1).SkipLast(1)
            .Sum(p => Math.Abs(width * (p.Y - points[0].Y) - height * (p.X - points[0].X)) / length);
        var steps = points.Zip(points.Skip(1)).ToList();
        // Rounded so that a tie isn't decided by floating-point error
        return [Rounded(offLine),
                .. steps.Select(step => Rounded(Math.Abs(step.Second.Y - step.First.Y))),
                .. steps.Select(step => Rounded(step.First.X - step.Second.X))];
    }

    private static double Rounded(double value) => Math.Round(value, 6, MidpointRounding.ToEven);

    /// <summary>Compare the first numbers, then the second if those are equal, and so on.</summary>
    private static int CompareInTurn(double[] a, double[] b)
    {
        for (int i = 0; i < a.Length; i++)
            if (a[i] != b[i])
                return a[i].CompareTo(b[i]);
        return 0;
    }
}
