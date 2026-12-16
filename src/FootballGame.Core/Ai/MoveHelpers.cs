namespace FootballGame.Core.Ai;

/// <summary>What the planner and the tree search both need to know about moves: which are worth
/// considering, how their dice can fall, and what trying one leads to.</summary>
internal static class MoveHelpers
{
    /// <summary>Safety limit on the moves in a turn that's only being imagined. Actions can be free, so nothing in the
    /// rules makes a turn end.</summary>
    public const int MaxTurnMoves = 12;

    private static readonly List<DiceBranch> NoDice = [new(1, [])];

    // --- Moves worth considering ---

    /// <summary>True if this would flip a player straight back round: an action that only turns,
    /// right after their last action did the same. Two flips undo each other, so the second can
    /// only waste the action.</summary>
    private static bool IsWastedTurn(Game game, Hex player, string action)
    {
        var facts = ActionFacts.Of(game.Settings);
        return facts.IsPureTurn(action) && game.LastActions.TryGetValue(player, out string? last) && facts.IsPureTurn(last);
    }

    /// <summary>True if this player is within AI_FOCUS_RADIUS tiles of the ball.</summary>
    private static bool IsNearBall(Game game, Hex player) =>
        HexMath.Distance(player, game.Board.Ball) <= game.Settings.AiFocusRadius;

    /// <summary>The moves the searches consider: legal moves, minus turns that would only flip a
    /// player straight back, and minus free steps for players away from the ball, which
    /// PositioningStep handles.</summary>
    public static List<Move> SearchMoves(Game game)
    {
        var moves = game.LegalMoves();
        moves.RemoveAll(move => move.From is { } from
                                && (move.Action == Move.Step ? !IsNearBall(game, from) : IsWastedTurn(game, from, move.Action)));
        return moves;
    }

    /// <summary>The player and "step" or action pairs the team could use right now, skipping turns
    /// that would only flip a player straight back.</summary>
    public static List<(Tile Tile, string Action)> Kinds(Game game)
    {
        var kinds = new List<(Tile, string)>();
        foreach (var tile in game.OwnTiles())
        {
            if (game.CanStep(tile))
                kinds.Add((tile, Move.Step));
            foreach (string action in tile.Player!.Actions)
                if (game.CanAfford(action) && !IsWastedTurn(game, tile.Coord, action))
                    kinds.Add((tile, action));
        }
        return kinds;
    }

    /// <summary>The best free step for a player away from the ball: whichever step raises the
    /// evaluation most, if by more than AI_POSITION_MIN_GAIN. Null if no step for such a player
    /// helps (they stay where they are).
    ///
    /// This replaces searching those steps: far from the ball they mostly affect support, runs,
    /// cover and pressing, which the evaluation measures directly, so a quick one-step check
    /// chooses them well and leaves the search's time for the ball.</summary>
    public static Move? PositioningStep(Game game)
    {
        var team = game.ActiveTeam;
        var before = game.Score;
        double start = Evaluation.Evaluate(game, team, before);
        Move? best = null;
        double bestGain = game.Settings.AiPositionMinGain;
        var saved = game.TakeSnapshot();
        foreach (var tile in game.OwnTiles())
        {
            if (!game.CanStep(tile) || IsNearBall(game, tile.Coord))
                continue;
            foreach (var target in game.StepTargets(tile))
            {
                var move = new Move(tile.Coord, Move.Step, target);
                double gain = ValueAfter(game, saved, move, team, before) - start;
                if (gain > bestGain)
                    (best, bestGain) = (move, gain);
            }
        }
        return best;
    }

    // --- Dice ---

    /// <summary>Every way a move can turn out in a game: a tackle by moving across the carrier,
    /// tackles by opponents the carrier goes past, interceptions, a lofted ball missing the target, a
    /// shot and the keeper's save. One branch without rolls if it needs no dice. Pass the rolls to
    /// After or Script to reproduce a branch exactly.</summary>
    public static List<DiceBranch> Branches(Game game, Move move)
    {
        if (move.IsEndTurn)
            return NoDice;
        var tile = game.Board[move.From!.Value];
        var target = move.Target!.Value;
        if (move.Action != Move.Step)
            return MayRoll(game.Settings, move.Action)
                ? ActionDice.Branches(ActionOutcomes.For(game.Board, tile, move.Action)[target]) : NoDice;

        var branches = new List<DiceBranch>();
        if (game.Board.Ball != tile.Coord)
        {
            // Stepping across the carrier?
            if (Challenges.MovingTackle(game.Board, tile, target) is not { } tackle)
                return NoDice;
            branches.Add(new(tackle.Chance, [ActionDice.Win]));
            branches.Add(new(1 - tackle.Chance, [ActionDice.Lose]));
        }
        else
        {
            double keep = 1;
            double[] rolls = [];
            foreach (var risk in Challenges.CarryTackles(game.Board, tile, target))     // going past opponents
            {
                branches.Add(new(keep * risk.Chance, [.. rolls, ActionDice.Win]));
                keep *= 1 - risk.Chance;
                rolls = [.. rolls, ActionDice.Lose];
            }
            branches.Add(new(keep, rolls));
        }
        branches.RemoveAll(branch => branch.Probability <= 0);
        return branches;
    }

    /// <summary>Quick check: could this action ever roll dice with these settings?</summary>
    private static bool MayRoll(Settings settings, string name)
    {
        var action = settings.Actions[name];
        if (action.Shoot == true)
            return true;
        if (action.Tackle == true)
            return true;
        if ((action.Self != null || action.Shove == true) && settings.TackleChance.Values.Any(chance => chance != 0))
            return true;        // moving across the carrier, or past opponents with the ball
        if (action.Ball is null or { WithPlayer: true })
            return false;
        return action.Lofted == true ? settings.LoftedMissChance > 0 : settings.InterceptChance > 0;
    }

    /// <summary>True if these are the branches of a move that rolls no dice.</summary>
    public static bool RollNoDice(this List<DiceBranch> branches) =>
        branches.Count == 1 && branches[0].Probability == 1 && branches[0].Rolls.Length == 0;

    /// <summary>1 for a move that uses one of the team's actions, 0 for a step or End turn.</summary>
    public static int ActionsUsed(Move move) => move.IsEndTurn || move.Action == Move.Step ? 0 : 1;

    // --- Trying moves ---

    /// <summary>A roll function that hands out these rolls, then zeros.</summary>
    public static Func<double> Script(double[] rolls)
    {
        int next = 0;
        return () => next < rolls.Length ? rolls[next++] : 0;
    }

    /// <summary>A copy of the game with a move played, using the given dice rolls if any.</summary>
    public static Game After(Game game, Move move, double[]? rolls = null)
    {
        var copy = game.Clone(rolls == null ? null : Script(rolls));
        copy.Perform(move);
        return copy;
    }

    /// <summary>Try a move on the game itself, see what the position is worth, and take it back.
    /// saved is a snapshot of the game as it is now.</summary>
    public static double ValueAfter(Game game, Game.Snapshot saved, Move move, Team team, Score startScore)
    {
        game.Perform(move);
        double value = Evaluation.Evaluate(game, team, startScore);
        game.Restore(saved);
        return value;
    }

    /// <summary>Evaluation for a team straight after a move. With dice, the average over every way
    /// they can fall weighted by their chances, so a shot isn't judged on one lucky or unlucky
    /// roll.</summary>
    public static double ExpectedValue(Game game, Move move, Team team)
    {
        var branches = Branches(game, move);
        var saved = game.TakeSnapshot();
        var roll = game.Roll;
        double total = 0;
        foreach (var branch in branches)
        {
            game.Roll = Script(branch.Rolls);
            total += branch.Probability * ValueAfter(game, saved, move, team, game.Score);
        }
        game.Roll = roll;
        return total;
    }
}
