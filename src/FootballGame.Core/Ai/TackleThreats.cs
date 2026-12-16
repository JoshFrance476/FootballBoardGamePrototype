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
    /// Free steps (if the opponents get them that turn): each opponent next to the carrier who
    /// hasn't stepped yet can step round them to an empty tile next to both. Each needs a
    /// different empty tile, since a tackler who fails stays where they stepped to.
    ///
    /// One action (if the team has the points for it), by moving one tile without the ball or with
    /// a tackle action, whichever has the better chance: the best of
    ///   - an opponent next to the carrier with no free step moving across
    ///   - one who has a free step using both: either the step first and then back across with the
    ///     action, or the action first
    ///   - an opponent two tiles away taking a free step next to the carrier, then moving across.
    ///
    /// Chances are TACKLE_CHANCE, or TACKLE_ACTION_CHANCE for a tackle action, for the side they
    /// start from.</summary>
    public static List<TackleAttempt> Attempts(Board board, Tile carrier, IReadOnlySet<Hex> stepped, int points,
                                               bool steps)
    {
        var facts = ActionFacts.Of(board.Settings);
        var team = carrier.Player!.Team;
        double SideChance(Hex from, bool withAction = false) =>
            Challenges.TackleChance(board.Settings, carrier.Coord, carrier.Player.Facing, from, withAction);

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
            if (board[start].Player is { } player && player.Team != team && steps && !stepped.Contains(start))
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

        AddBestAction();
        return attempts;

        // The chance with an action the player can afford, 0 if there isn't one
        double ActionChance(Player player, Hex from)
        {
            var (byMoving, withTackle) = facts.TacklesWithAction(player, points);
            double moving = byMoving ? SideChance(from) : 0;
            return withTackle ? Math.Max(moving, SideChance(from, withAction: true)) : moving;
        }

        void AddBestAction()
        {
            TackleAttempt? found = null;
            int replaces = -1;                  // the free step to change, if the action goes before it
            TackleAttempt changed = default;
            double worth = 0;                   // how much of the carrier's chance to keep the ball it takes away

            // A tackler with a free step too, who ends on a free tile
            for (int i = 0; i < attempts.Count; i++)
            {
                var (stepChance, finish, start) = attempts[i];
                var player = board[start].Player!;
                if (FirstNeighbour(finish, g => (empty.Contains(g) && !taken.Contains(g))
                                                || attempts.Any(attempt => attempt.Start == g)) is not { } back)
                    continue;
                // The step fails, then they cross back from their finish
                double after = ActionChance(player, finish);
                if (after > worth)
                    (found, replaces, worth) = (new(after, back, start), -1, after);
                // Or the action from where they are now, then the step back. Worth it when the action's
                // better chance is from the front, where they start
                double first = ActionChance(player, start), stepBack = SideChance(finish);
                if (stepChance < 1 && 1 - (1 - first) * (1 - stepBack) / (1 - stepChance) is var gain && gain > worth + 1e-9)
                    (found, replaces, changed, worth) = (new(first, finish, start), i, new(stepBack, back, start), gain);
            }
            // An opponent next to the carrier who hasn't got a free step moves across
            foreach (var start in ring)
                if (board[start].Player is { } player && player.Team != team && (!steps || stepped.Contains(start))
                    && ActionChance(player, start) is var chance && chance > worth
                    && FirstNeighbour(start, f => empty.Contains(f) && !taken.Contains(f)) is { } finish)
                    (found, replaces, worth) = (new(chance, finish, start), -1, chance);
            // An opponent two tiles away steps next to the carrier, then moves across
            // (tiles in neighbour order, and the first of two equal tackles is kept)
            if (steps)
                foreach (var start in empty)
                {
                    if (taken.Contains(start)
                        || FirstNeighbour(start, f => empty.Contains(f) && !taken.Contains(f)) is not { } finish)
                        continue;
                    foreach (var from in HexMath.Neighbours(start))
                        if (board.PlayerAt(from) is { } player && player.Team != team && !ring.Contains(from)
                            && !stepped.Contains(from) && ActionChance(player, start) is var chance && chance > worth)
                            (found, replaces, worth) = (new(chance, finish, from), -1, chance);
                }

            if (found is not { } best)
                return;
            if (replaces >= 0)
                attempts[replaces] = changed;
            // After the free steps that are just as good
            int at = attempts.FindIndex(attempt => attempt.Chance < best.Chance);
            attempts.Insert(at < 0 ? attempts.Count : at, best);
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
