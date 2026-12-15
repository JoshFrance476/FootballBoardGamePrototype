namespace FootballGame.Core.Ai;

/// <summary>A tackle the carrier's opponents could try on their next turn.</summary>
/// <param name="Chance">The chance it wins the ball.</param>
/// <param name="Finish">The tile the tackler ends on.</param>
/// <param name="Start">Where the tackler is now.</param>
public readonly record struct TackleAttempt(double Chance, Hex Finish, Hex Start);

/// <summary>How likely the ball carrier is to lose the ball, on the opponents' next turn or
/// on the carrier's own next step.</summary>
public static class TackleThreats
{
    /// <summary>The tackles the carrier's opponents can try on their (next) turn, best first.
    ///
    /// Free steps: each opponent next to the carrier who hasn't stepped yet can step round
    /// them to an empty tile next to both. Each needs a different empty tile, since a tackler
    /// who fails stays where they stepped to.
    ///
    /// One action (if the team has one left): the best of a tackler crossing back after
    /// failing, or an opponent two tiles away stepping next to the carrier and then moving
    /// across. Needs a one-tile move action without the ball.
    ///
    /// Chances are TACKLE_CHANCE for the side they start from.</summary>
    public static List<TackleAttempt> Attempts(Board board, Tile carrier, IReadOnlySet<Hex> stepped, int actions)
    {
        var facts = ActionFacts.Of(board.Settings);
        var team = carrier.Player!.Team;
        double SideChance(Hex from) =>
            Challenges.TackleChance(board.Settings, carrier.Coord, carrier.Player.Facing, from);

        var ring = new List<Hex>(6);            // the tiles round the carrier...
        var empty = new List<Hex>(6);           // ...and the ones with nobody on
        foreach (var coord in HexMath.Neighbours(carrier.Coord))
            if (board.Find(coord) is { } tile)
            {
                ring.Add(coord);
                if (tile.Player == null)
                    empty.Add(coord);
            }

        // Free steps, best chance first
        var free = new List<(double Chance, Hex Start)>();
        foreach (var start in ring)
            if (board[start].Player is { } player && player.Team != team && !stepped.Contains(start))
            {
                double chance = SideChance(start);
                if (chance > 0)
                    free.Add((chance, start));
            }
        free.Sort((a, b) => a.Chance != b.Chance ? b.Chance.CompareTo(a.Chance) : a.Start.CompareTo(b.Start));

        var attempts = new List<TackleAttempt>();
        var taken = new List<Hex>(6);
        foreach (var (chance, start) in free)
            if (FirstNeighbour(start, f => empty.Contains(f) && !taken.Contains(f)) is { } finish)
            {
                taken.Add(finish);
                attempts.Add(new(chance, finish, start));
            }

        if (actions >= 1 && BestAction() is { } best)
        {
            // After the free steps that are just as good
            int at = attempts.FindIndex(attempt => attempt.Chance < best.Chance);
            attempts.Insert(at < 0 ? attempts.Count : at, best);
        }
        return attempts;

        TackleAttempt? BestAction()
        {
            TackleAttempt? found = null;
            // A tackler who failed crosses back, from their finish to a free tile
            foreach (var (_, finish, start) in attempts)
            {
                if (!facts.CanTackleWithAction(board[start].Player!))
                    continue;
                double chance = SideChance(finish);
                if (chance > (found?.Chance ?? 0)
                    && FirstNeighbour(finish, g => (empty.Contains(g) && !taken.Contains(g))
                                                   || attempts.Any(attempt => attempt.Start == g)) is { } back)
                    found = new(chance, back, start);
            }
            // An opponent two tiles away steps next to the carrier, then moves across
            // (tiles in neighbour order, and the first of two equal tackles is kept)
            foreach (var start in empty)
            {
                if (taken.Contains(start))
                    continue;
                double chance = SideChance(start);
                if (chance <= (found?.Chance ?? 0)
                    || FirstNeighbour(start, f => empty.Contains(f) && !taken.Contains(f)) is not { } finish)
                    continue;
                if (FirstNeighbour(start, c => board.PlayerAt(c) is { } player && player.Team != team
                                               && !ring.Contains(c) && !stepped.Contains(c)
                                               && facts.CanTackleWithAction(player)) is { } from)
                    found = new(chance, finish, from);
            }
            return found;
        }
    }

    private static Hex? FirstNeighbour(Hex coord, Func<Hex, bool> wanted)
    {
        foreach (var near in HexMath.Neighbours(coord))
            if (wanted(near))
                return near;
        return null;
    }

    /// <summary>Chance at least one of the attempts wins.</summary>
    public static double CombinedChance(List<TackleAttempt> attempts)
    {
        double keep = 1;
        foreach (var attempt in attempts)
            keep *= 1 - attempt.Chance;
        return 1 - keep;
    }

    /// <summary>Chance the carrier keeps the ball on their safest step: stepping to an empty
    /// neighbouring tile goes past every opponent next to both tiles, each with a tackle. 1 if
    /// any step is clear of them, 0 if there's no empty tile to step to.</summary>
    public static double EscapeChance(Board board, Tile carrier)
    {
        var player = carrier.Player!;
        double best = 0;
        foreach (var step in HexMath.Neighbours(carrier.Coord))
        {
            if (board.Find(step) is not { Player: null })
                continue;
            double keep = 1;
            foreach (var near in HexMath.Neighbours(carrier.Coord))
                if (HexMath.Distance(near, step) == 1 && board.PlayerAt(near) is { } other && other.Team != player.Team)
                    keep *= 1 - Challenges.TackleChance(board.Settings, carrier.Coord, player.Facing, near);
            if (keep > best)
                best = keep;
            if (best == 1)
                break;
        }
        return best;
    }
}
