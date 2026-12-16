namespace FootballGame.Core.Ai;

/// <summary>Computer player: Monte Carlo Tree Search over single moves.
///
/// Each step in the tree is one move, so the AI picks one, plays it, then searches again for the
/// next. One iteration:
///   1. Copy the real game, with its own dice.
///   2. Selection: walk down the tree from the root, at each step choosing the child with the best
///      UCT score among the moves that are legal in this copy.
///   3. Expansion: at the first step with an untried legal move, add it.
///   4. Playout: play mostly-greedy moves until the lookahead ends.
///   5. Evaluation: score the final position for the AI's team.
///   6. Backpropagation: add that score to every node on the path, from the point of view of
///      whichever team made each node's move.
/// After the time runs out, the most-visited move at the root is played.
///
/// Each simulation's score also includes a small charge of AI_ACTION_COST per action each team
/// uses on moves chosen in the tree (against that team), so an action has to actually help to be
/// worth using. Steps and moves in playouts aren't charged.
///
/// Progressive widening: at each node the moves are ranked once by a quick one-step evaluation, and
/// only the best few are considered, more as the node gets visited. Without this, every node's
/// average was dragged down by trying each of ~25 moves, mostly poor ones, which made the AI's own
/// actions look worse than ending its turn (where the poor moves explored are the opponent's).</summary>
internal static class Mcts
{
    /// <summary>The AI's next move: a positioning step for a player away from the ball if one helps
    /// (instant), otherwise the search's choice.</summary>
    public static SearchResult Choose(Game game, ThinkingTime time, Random random,
                                      SearchNode? plan = null, int? maxIterations = null) =>
        MoveHelpers.PositioningStep(game) is { } step
            ? new(step, 0, SearchNode.NewRoot()) : Search(game, time, random, plan, maxIterations);

    /// <summary>Choose a move for the team whose turn it is. The game isn't changed.</summary>
    /// <param name="game">The position to play from.</param>
    /// <param name="time">How long it can think.</param>
    /// <param name="random">For the dice and the playouts.</param>
    /// <param name="plan">From an earlier result's PlanAfter, to carry on from.</param>
    /// <param name="maxIterations">Stop after this many, if the time isn't up first.</param>
    public static SearchResult Search(Game game, ThinkingTime time, Random random,
                                      SearchNode? plan = null, int? maxIterations = null)
    {
        var settings = game.Settings;
        var team = game.ActiveTeam;
        int horizon = game.TurnNumber + settings.AiLookaheadTurns;
        var root = plan ?? SearchNode.NewRoot();
        var rootMoves = MoveHelpers.SearchMoves(game);
        if (rootMoves.Count == 1)               // nothing to think about
            return new(rootMoves[0], 0, root);

        int iterations = 0;
        // Always at least one, so there's a move to play
        while (iterations == 0 || (!time.IsUp() && iterations < (maxIterations ?? int.MaxValue)))
        {
            iterations++;
            var sim = game.Clone(random.NextDouble);
            var node = root;
            int spent = 0;                      // actions we've used on tree moves, minus the opponent's

            void Play(Move move)
            {
                spent += MoveHelpers.ActionsUsed(move) * (sim.ActiveTeam == team ? 1 : -1);
                sim.Perform(move);
            }

            // Selection and expansion
            while (!sim.Over && sim.TurnNumber < horizon)
            {
                var allowed = AllowedMoves(sim, node);
                int untried = allowed.FindIndex(item => !node.Children.ContainsKey(item.Move));
                if (untried >= 0)
                {
                    var (move, quickValue) = allowed[untried];      // the best-ranked move not yet tried
                    bool isFixed = node.IsFixed && MoveHelpers.Branches(sim, move).RollNoDice();
                    // Start from the quick check's value, as if already visited a couple of times, so
                    // one unlucky early roll can't bury a good move
                    var child = new SearchNode(move, node, sim.ActiveTeam, isFixed)
                    {
                        Visits = settings.AiPriorVisits,
                        Total = quickValue * settings.AiPriorVisits,
                    };
                    node.Children[move] = child;
                    Play(move);
                    node = child;
                    break;
                }
                var tried = node.Children;
                node = allowed.Select(item => tried[item.Move]).MaxBy(child => child.Uct(settings.AiExploration))!;
                Play(node.Move);
            }

            for (int turn = sim.TurnNumber, moves = 0; !sim.Over && sim.TurnNumber < horizon; moves++)
            {
                if (sim.TurnNumber != turn)
                    (turn, moves) = (sim.TurnNumber, 0);
                sim.Perform(moves < MoveHelpers.MaxTurnMoves ? Playouts.NextMove(sim, random) : Move.EndTurn);
            }

            // Backpropagation
            double value = Evaluation.Evaluate(sim, team, game.Score) - settings.AiActionCost * spent;
            root.Visits++;
            for (; node != root; node = node.Parent!)
            {
                node.Visits++;
                node.Total += node.Mover == team ? value : -value;
            }
        }
        return new(root.Children.Values.MaxBy(child => child.Visits)?.Move ?? Move.EndTurn, iterations, root);
    }

    /// <summary>The moves the search may consider at a node so far: the best-ranked few that are legal
    /// in this copy of the game (dice can change what's legal).</summary>
    private static List<(Move Move, double Value)> AllowedMoves(Game sim, SearchNode node)
    {
        var settings = sim.Settings;
        var legal = node.Legal;
        if (legal == null)
        {
            legal = [.. MoveHelpers.SearchMoves(sim)];
            if (node.IsFixed)
                node.Legal = legal;
        }
        node.Ranked ??= RankMoves(sim, legal);

        // Grows with visits, so weak moves are only tried once the strong ones have been looked at
        double share = settings.AiWidening * Math.Pow(node.Visits + 1, settings.AiWideningPower);
        var allowed = node.Ranked.Where(item => legal.Contains(item.Move)).Take(Math.Max(1, (int)Math.Ceiling(share))).ToList();
        return allowed.Count > 0 ? allowed : [.. legal.Select(move => (move, 0.0))];    // nothing ranked is legal here
    }

    /// <summary>Moves with their values, best first for the team to move, by trying each and evaluating
    /// the result (minus the action charge). Used so the search looks at plausible moves first and adds
    /// the rest gradually, and to give new moves a starting value.</summary>
    internal static List<(Move Move, double Value)> RankMoves(Game game, IEnumerable<Move> moves) =>
        [.. moves.Select(move => (Move: move, Value: RankValue(game, move))).OrderByDescending(item => item.Value)];

    private static double RankValue(Game game, Move move) =>
        move.Action == Move.Step && move.From == game.Board.Ball
            ? StepThenActValue(game, move)
            : MoveHelpers.ExpectedValue(game, move, game.ActiveTeam)
              - game.Settings.AiActionCost * MoveHelpers.ActionsUsed(move);

    /// <summary>For the ball carrier's free step: the value after the step, or after the step plus the
    /// best single action that follows it if that's higher. So a step that sets up a shot (or a pass,
    /// or a dribble) is valued for what it makes possible, and the search tries "step, then act".</summary>
    private static double StepThenActValue(Game game, Move move)
    {
        var team = game.ActiveTeam;
        var saved = game.TakeSnapshot();
        game.Perform(move);
        double best = Evaluation.Evaluate(game, team, game.Score);
        var tile = game.Board[move.Target!.Value];
        if (tile.Player is { } player)
            foreach (string action in player.Actions.Where(game.CanAfford))
                foreach (var target in ActionOutcomes.For(game.Board, tile, action).Keys)
                    best = Math.Max(best, MoveHelpers.ExpectedValue(game, new(tile.Coord, action, target), team)
                                          - game.Settings.AiActionCost);
        game.Restore(saved);
        return best;
    }
}
