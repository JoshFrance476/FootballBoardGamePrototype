namespace FootballGame.Core.Ai;

/// <summary>The moves simulated players make at the end of each of the tree search's simulations.</summary>
internal static class Playouts
{
    /// <summary>The move a simulated player makes.
    ///
    /// Usually greedy: gather End turn plus AI_PLAYOUT_CANDIDATES random legal moves, try each, and
    /// keep whichever the evaluation likes best for the team moving. With chance
    /// AI_PLAYOUT_RANDOM, just a random move instead, so playouts still explore.</summary>
    public static Move NextMove(Game game, Random random)
    {
        if (random.NextDouble() < game.Settings.AiPlayoutRandom)
            return RandomMove(game, random);

        List<Move> candidates = [Move.EndTurn, .. RandomMoves(game, random).Take(game.Settings.AiPlayoutCandidates)];
        var best = Move.EndTurn;
        double? bestValue = null;
        var saved = game.TakeSnapshot();
        foreach (var move in candidates)
        {
            double value = MoveHelpers.ValueAfter(game, saved, move, game.ActiveTeam, game.Score);
            if (bestValue == null || value > bestValue)
                (best, bestValue) = (move, value);
        }
        return best;
    }

    /// <summary>A random legal move, cheaply. End turn when nothing else is possible.</summary>
    public static Move RandomMove(Game game, Random random)
    {
        foreach (var move in RandomMoves(game, random))
            return move;
        return Move.EndTurn;
    }

    /// <summary>One move with a random target for each player and step or action that has any, in a
    /// random order. They're worked out as they're asked for, which is what keeps it cheap.</summary>
    private static IEnumerable<Move> RandomMoves(Game game, Random random)
    {
        var kinds = MoveHelpers.Kinds(game).ToArray();
        random.Shuffle(kinds);
        foreach (var (tile, action) in kinds)
        {
            IReadOnlyList<Hex> targets = action == Move.Step
                ? game.StepTargets(tile) : [.. ActionOutcomes.For(game.Board, tile, action).Keys];
            if (targets.Count > 0)
                yield return new Move(tile.Coord, action, targets[random.Next(targets.Count)]);
        }
    }
}
