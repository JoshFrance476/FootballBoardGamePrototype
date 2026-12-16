namespace FootballGame.Core;

/// <summary>An opponent's chance to win the ball, and where they're standing.</summary>
public readonly record struct Risk(Hex At, double Chance);

/// <summary>A route, and the opponents who get a chance to win the ball on it, in order.</summary>
public readonly record struct RiskyRoute(Hex[] Route, Risk[] Risks);

/// <summary>Tackles and interceptions: who gets a chance to win the ball when something moves.
///
/// Tackling: a player tackles by moving across the opponent who has the ball: their route goes from a tile next to the carrier to another tile
/// next to them (a single step round them counts). It's only a tackle if every route of
/// the move crosses the carrier; if one goes round, it isn't. The chance is TACKLE_CHANCE
/// for the side of the carrier the tackler starts crossing from (front or behind, by the
/// way the carrier faces). Either way the tackler ends up where they were going: with
/// the ball if the tackle wins. A tackle action works the same way, but with the better
/// chances of TACKLE_ACTION_CHANCE.
///
/// Going past: a carrier whose route goes past an opponent the same way gives that
/// opponent a free tackle. The carrier takes their safest route. Each opponent passed
/// gets one, in order; if one wins, the ball goes to them and the carrier still finishes
/// the move, without it. Moving straight away from an opponent is safe.
///
/// Interceptions: a pass along the ground can be intercepted by any opponent next to a
/// tile it crosses (not counting the start and destination), with INTERCEPT_CHANCE for
/// each such tile. Passes take their safest route.</summary>
public static class Challenges
{
    // --- Tackling the carrier ---

    /// <summary>The chance of a tackle on a carrier at `carrier` facing `facing`, from the
    /// tile `from` next to them: in front if it's on the side they face, else behind.
    /// `withAction` is for a tackle action, not just moving.</summary>
    internal static double TackleChance(Settings settings, Hex carrier, int facing, Hex from, bool withAction = false)
    {
        int direction = HexMath.Neighbours(carrier).IndexOf(from);
        return (withAction ? settings.TackleActionChance : settings.TackleChance)[HexMath.IsInFront(facing, direction) ? "front" : "behind"];
    }

    /// <summary>The chance a tackler next to the carrier wins the ball by moving across them
    /// from there.</summary>
    public static double TackleChance(Board board, Tile carrier, Tile tackler) =>
        TackleChance(board.Settings, carrier.Coord, carrier.Player!.Facing, tackler.Coord);

    /// <summary>The route a player without the ball takes to a tile, and the tackle they make
    /// on the way if they can't avoid going across the opponent who has the ball. Then the
    /// route is the one giving the lowest chance. Null if there's no clear route.
    /// `withAction` is for a tackle action, not just moving.</summary>
    public static (Hex[] Route, Risk? Tackle)? TackleRoute(Board board, Tile tile, Hex playerTo, bool withAction = false)
    {
        var player = tile.Player!;
        var options = Routes.Clear(board, tile.Coord, playerTo, player.Team);
        if (options.Count == 0)
            return null;
        var carrier = board.Find(board.Ball);
        if (carrier?.Player == null || carrier == tile || playerTo == tile.Coord || carrier.Player.Team == player.Team)
            return (options[0], null);

        Hex[]? best = null;
        double lowest = 0;
        foreach (var route in options)
        {
            if (Routes.CrossingPoint(route, carrier.Coord) is not { } at)
                return (route, null);       // it can go round: no tackle
            double chance = TackleChance(board.Settings, carrier.Coord, carrier.Player.Facing, at, withAction);
            if (best == null || chance < lowest)
                (best, lowest) = (route, chance);
        }
        return (best!, lowest > 0 ? new Risk(carrier.Coord, lowest) : null);
    }

    /// <summary>The tackle a player makes by moving to a tile, or null if they can go round
    /// the carrier or the chance is 0.</summary>
    public static Risk? MovingTackle(Board board, Tile tile, Hex playerTo) =>
        TackleRoute(board, tile, playerTo)?.Tackle;

    /// <summary>The tackle a shoved player gets if the push carries them across the opposing
    /// ball carrier (the shover's teammate), from the side they start on. Null if it
    /// doesn't, or the chance is 0.</summary>
    public static Risk? PushTackle(Board board, Tile shoved, Hex shoveTo)
    {
        var carrier = board.Find(board.Ball);
        if (carrier?.Player == null || carrier == shoved || carrier.Player.Team == shoved.Player!.Team)
            return null;
        if (Routes.CrossingPoint([shoved.Coord, shoveTo], carrier.Coord) is not { } at)
            return null;
        double chance = TackleChance(board.Settings, carrier.Coord, carrier.Player.Facing, at);
        return chance > 0 ? new Risk(carrier.Coord, chance) : null;
    }

    // --- Going past opponents with the ball ---

    /// <summary>The route a ball carrier takes to a tile, the clear one least likely to lose
    /// the ball (fewest tackles if level), with the tackles of the opponents it passes.
    /// Null if there's no clear route.</summary>
    public static RiskyRoute? CarryRoute(Board board, Tile tile, Hex playerTo)
    {
        var player = tile.Player!;
        return Safest(Routes.Clear(board, tile.Coord, playerTo, player.Team),
                      route => CarryTackles(board, player, route));
    }

    /// <summary>The tackles a ball carrier faces moving to a tile along their safest route.</summary>
    public static Risk[] CarryTackles(Board board, Tile tile, Hex playerTo) =>
        CarryRoute(board, tile, playerTo)?.Risks ?? [];

    /// <summary>The opponents a ball carrier going along a route passes, in the order passed,
    /// best chance first when level. The chance depends on the side of the carrier (facing
    /// as before the move) the opponent is on. 0% ones are left out.</summary>
    private static Risk[] CarryTackles(Board board, Player player, Hex[] route)
    {
        var found = new List<(int Order, Risk Risk)>();
        var seen = new HashSet<Hex>(route);
        foreach (var coord in route)
            foreach (var near in HexMath.Neighbours(coord))
            {
                if (!seen.Add(near) || board.PlayerAt(near) is not { } other || other.Team == player.Team)
                    continue;
                if (Routes.CrossingPoint(route, near) is not { } at)
                    continue;
                double chance = TackleChance(board.Settings, at, player.Facing, near);
                if (chance > 0)
                    found.Add((Array.IndexOf(route, at), new Risk(near, chance)));
            }
        return [.. found.OrderBy(f => f.Order).ThenByDescending(f => f.Risk.Chance).ThenBy(f => f.Risk.At)
                        .Select(f => f.Risk)];
    }

    // --- Intercepting passes ---

    /// <summary>The route of a pass along the ground by a team, the clear one least likely to
    /// be intercepted, with its interception rolls. Null if there's no clear route.</summary>
    public static RiskyRoute? PassRoute(Board board, Team team, Hex start, Hex end) =>
        Safest(Routes.Clear(board, start, end, team), route => Interceptions(board, team, route));

    /// <summary>The interception rolls of a pass along its safest route.</summary>
    public static Risk[] Interceptions(Board board, Team team, Hex start, Hex end) =>
        PassRoute(board, team, start, end)?.Risks ?? [];

    // The six neighbours in coordinate order, the order opponents roll in
    private static readonly Hex[] SortedDirections = [.. HexMath.Directions.Order()];

    /// <summary>One roll of INTERCEPT_CHANCE for each tile a pass crosses (start and end not
    /// counted) that each opponent stands next to, in order along the route.</summary>
    private static Risk[] Interceptions(Board board, Team team, Hex[] route)
    {
        double chance = board.Settings.InterceptChance;
        if (chance <= 0)
            return [];
        var rolls = new List<Risk>();
        for (int i = 1; i < route.Length - 1; i++)
            foreach (var direction in SortedDirections)
            {
                var near = route[i] + direction;
                if (board.PlayerAt(near) is { } player && player.Team != team && near != route[0] && near != route[^1])
                    rolls.Add(new Risk(near, chance));
            }
        return [.. rolls];
    }

    // --- Choosing a route ---

    /// <summary>The chance nobody wins the ball.</summary>
    public static double KeepChance(IReadOnlyList<Risk> risks)
    {
        double keep = 1;
        foreach (var risk in risks)
            keep *= 1 - risk.Chance;
        return keep;
    }

    /// <summary>The route most likely to keep the ball, then the one with fewest risks, then
    /// the first (they're in order of preference).</summary>
    private static RiskyRoute? Safest(List<Hex[]> routes, Func<Hex[], Risk[]> risksOf)
    {
        RiskyRoute? best = null;
        double bestKeep = 0;
        foreach (var route in routes)
        {
            var risks = risksOf(route);
            double keep = KeepChance(risks);
            if (best == null || keep > bestKeep || (keep == bestKeep && risks.Length < best.Value.Risks.Length))
                (best, bestKeep) = (new RiskyRoute(route, risks), keep);
        }
        return best;
    }
}
