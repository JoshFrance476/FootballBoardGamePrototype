namespace FootballGame.Core.Ai;

/// <summary>How a turn was chosen, for AI_DEBUG and tests.</summary>
public readonly record struct PlanInfo(int Plans, int Checked, double Value, PlanKind Kind, double Seconds);

/// <summary>Computer player that plans whole turns.
///
/// Instead of searching one small move at a time, the planner thinks about a whole turn at once
/// and checks it against the opponent's best reply:
///
///   1. Candidate turns: a beam search builds complete plans for the team to move. It keeps the
///      best few partial plans at each step (by the evaluation), drops plans that reach the same
///      position by doing the same moves in a different order, and finishes each plan with the
///      positioning steps for players away from the ball. The shortlist then takes turns between
///      the kinds of plan (keep the ball where it is, move it, tackle, shoot) and keeps only a
///      couple of near-identical plans, so a pass or a tackle isn't crowded out by twenty ways of
///      doing nothing.
///   2. Replies: for the most promising plans, the same beam search builds the opponent's best
///      replies from the position each plan leaves.
///   3. Choice: each plan is scored by the opponent's best reply against it (the reply that's
///      worst for us), with tackles and shots averaged over their dice. The best-scoring plan is
///      played.
///
/// A plan stops at the first move that rolls dice: what to do next depends on the result, so the
/// rest of the turn is planned again once it's known. For scoring, the turn after such a move is
/// finished greedily for each possible result.</summary>
internal sealed class Planner
{
    /// <summary>Safety limit on searched moves in one turn.</summary>
    private const int MaxTurnMoves = 12;

    /// <summary>Near-identical plans kept on a shortlist.</summary>
    private const int PlansPerGroup = 2;

    /// <summary>A kind of plan only gets a place while its plans are within this much of the best
    /// plan's quick estimate.</summary>
    private const double ShortlistMargin = 0.6;

    private readonly Game _game;
    private readonly Settings _settings;
    private readonly ThinkingTime _time;
    private readonly Team _team;            // the team we're planning for...
    private readonly Score _startScore;     // ...and the score it's planning from

    private Planner(Game game, ThinkingTime time)
    {
        _game = game;
        _settings = game.Settings;
        _time = time;
        _team = game.ActiveTeam;
        _startScore = game.Score;
    }

    /// <summary>The best turn found for the team to move: the plan whose opponent's best reply
    /// leaves them best off. The game isn't changed.</summary>
    public static (List<Move> Moves, PlanInfo Info) BestTurn(Game game, ThinkingTime time) =>
        new Planner(game, time).BestTurn();

    private (List<Move>, PlanInfo) BestTurn()
    {
        // Building the plans gets 30% of the time, and checking them the rest
        var plans = CandidateTurns(_game, _settings.AiPlanWidth, _settings.AiPlansChecked, share: 0.3);
        if (plans.Count == 0)
            return ([Move.EndTurn], default);
        var best = plans[0];
        double bestValue = double.NegativeInfinity;
        int done = 0;
        foreach (var plan in plans)
        {
            if (done > 0 && _time.IsUp())
                break;
            double value = 0;
            foreach (var (probability, position) in EndPositions(plan, _team, _startScore))
                value += probability * ReplyValue(position);
            done++;
            if (value > bestValue)
                (best, bestValue) = (plan, value);
        }
        return (best.Moves, new(plans.Count, done, bestValue, best.Kind, _time.Elapsed));
    }

    /// <summary>Value for our team of a position with the other team to move, assuming they play
    /// their best reply turn. Dice are averaged.</summary>
    private double ReplyValue(Game position)
    {
        double Value(Game end) => Evaluation.Evaluate(end, _team, _startScore);

        if (position.Over || position.ActiveTeam == _team)      // full time, or the game moved on
            return Value(position);
        var replies = CandidateTurns(position, _settings.AiReplyWidth, _settings.AiRepliesChecked, share: 1);
        if (replies.Count == 0)
            return Value(position);
        double worst = double.PositiveInfinity;
        foreach (var reply in replies)
        {
            double value = 0;
            foreach (var (probability, end) in EndPositions(reply, position.ActiveTeam, _startScore))
                value += probability * Value(end);
            worst = Math.Min(worst, value);
        }
        return worst;
    }

    // --- Candidate turns ---

    /// <summary>Good plans for the team to move in a game, in the order to check them, found by a
    /// beam search.</summary>
    /// <param name="game">The position to plan from.</param>
    /// <param name="width">How many partial plans it keeps at each step.</param>
    /// <param name="count">The most plans to return.</param>
    /// <param name="share">How much of the thinking time can be gone before it stops building.</param>
    private List<TurnPlan> CandidateTurns(Game game, int width, int count, double share)
    {
        var team = game.ActiveTeam;
        var startScore = game.Score;
        List<(Game State, List<Move> Moves)> beam = [(game, [])];
        var finished = new List<TurnPlan>();
        var finishedKeys = new HashSet<(string, Move?)>();      // with the dice move, if it ends with one
        var seen = new HashSet<string> { PositionKey.Of(game) };
        for (int step = 0; step < MaxTurnMoves && beam.Count > 0 && !_time.IsUp(share); step++)
        {
            var partial = new List<(double Value, Game State, List<Move> Moves)>();
            foreach (var (state, moves) in beam)
            {
                _time.StopIfCancelled();
                string stateKey = PositionKey.Of(state);
                foreach (var move in MoveHelpers.SearchMoves(state))
                {
                    if (move.IsEndTurn)
                    {
                        var (final, closing) = Ended(state);
                        if (finishedKeys.Add((PositionKey.Of(final), null)))
                            finished.Add(new TurnPlan
                            {
                                Start = game,
                                Moves = [.. moves, .. closing],
                                Final = final,
                                Score = Evaluation.Evaluate(final, team, startScore),
                            });
                        continue;
                    }
                    var branches = MoveHelpers.Branches(state, move);
                    if (!branches.RollNoDice())
                    {
                        if (finishedKeys.Add((stateKey, move)))
                            finished.Add(new TurnPlan
                            {
                                Start = game,
                                Moves = [.. moves, move],
                                BeforeDice = state,
                                Score = EndNowValue(state, move, branches, startScore),
                            });
                        continue;
                    }
                    var next = MoveHelpers.After(state, move);
                    if (!seen.Add(PositionKey.Of(next)))
                        continue;                               // same position reached another way
                    partial.Add((Evaluation.Evaluate(next, team, startScore) - Charge(move), next, [.. moves, move]));
                }
            }
            beam = [.. partial.OrderByDescending(item => item.Value).Take(width).Select(item => (item.State, item.Moves))];
        }
        return Shortlist(finished, count);
    }

    /// <summary>The best plans to check against replies, in the order to check them. Kinds of plan
    /// take turns, best kind first, so each kind's best plans are checked early even when the quick
    /// estimate rates them lower (it can't see what the extra actions from winning the ball or
    /// receiving a pass lead to). Only PlansPerGroup near-identical plans get in, and a kind drops
    /// out once its plans are ShortlistMargin below the best.</summary>
    private static List<TurnPlan> Shortlist(List<TurnPlan> plans, int count)
    {
        var ranked = plans.OrderByDescending(plan => plan.Score).ToList();
        if (ranked.Count == 0)
            return [];
        double floor = ranked[0].Score - ShortlistMargin;

        var groupSizes = new Dictionary<PlanGroup, int>();
        var queues = new List<(PlanKind Kind, Queue<TurnPlan> Plans)>();        // in order of each kind's best plan
        foreach (var plan in ranked)
        {
            var group = plan.Group;
            int size = groupSizes.GetValueOrDefault(group);
            if (size >= PlansPerGroup)
                continue;
            groupSizes[group] = size + 1;
            int at = queues.FindIndex(queue => queue.Kind == plan.Kind);
            if (at < 0)
                queues.Add((plan.Kind, new([plan])));
            else
                queues[at].Plans.Enqueue(plan);
        }

        var picked = new List<TurnPlan>();
        bool added = true;
        while (added && picked.Count < count)
        {
            added = false;
            foreach (var (_, queue) in queues)
                if (picked.Count < count && queue.TryPeek(out var next) && (picked.Count == 0 || next.Score >= floor))
                {
                    picked.Add(queue.Dequeue());
                    added = true;
                }
        }
        return picked;
    }

    // --- Finishing a turn ---

    private double Charge(Move move) => _settings.AiActionCost * MoveHelpers.ActionsUsed(move);

    /// <summary>A copy of the game with the positioning steps and End turn played, and those moves.</summary>
    private static (Game Game, List<Move> Moves) Ended(Game game)
    {
        var copy = game.Clone();
        var moves = new List<Move>();
        while (MoveHelpers.PositioningStep(copy) is { } step)
        {
            copy.Perform(step);
            moves.Add(step);
        }
        copy.Perform(Move.EndTurn);
        moves.Add(Move.EndTurn);
        return (copy, moves);
    }

    /// <summary>Where a plan can leave the game after the team's turn, and how likely each is.</summary>
    private List<(double Probability, Game Game)> EndPositions(TurnPlan plan, Team team, Score startScore)
    {
        if (plan.Final != null)
            return [(1, plan.Final)];
        var before = plan.BeforeDice!;
        var dice = plan.Moves[^1];
        return AfterDice(before, dice, MoveHelpers.Branches(before, dice), team, startScore, depth: 0);
    }

    /// <summary>Every way a dice move can turn out, each with the rest of the turn finished.</summary>
    private List<(double Probability, Game Game)> AfterDice(
        Game game, Move move, List<DiceBranch> branches, Team team, Score startScore, int depth)
    {
        var results = new List<(double, Game)>();
        foreach (var (probability, rolls) in branches)
        {
            var state = MoveHelpers.After(game, move, rolls);
            if (state.Over || state.ActiveTeam != game.ActiveTeam)      // a goal: the turn is over
                results.Add((probability, state));
            else
                foreach (var (chance, end) in FinishGreedily(state, team, startScore, depth))
                    results.Add((probability * chance, end));
        }
        return results;
    }

    /// <summary>The rest of the current team's turn, picking the best move by QuickValue each time and
    /// following every dice result. Ends with positioning and End turn.</summary>
    private List<(double Probability, Game Game)> FinishGreedily(Game game, Team team, Score startScore, int depth)
    {
        _time.StopIfCancelled();
        if (game.Over)
            return [(1, game)];
        if (depth >= MaxTurnMoves)
            return [(1, Ended(game).Game)];

        var best = Move.EndTurn;
        double? bestValue = null;
        foreach (var move in MoveHelpers.SearchMoves(game))
        {
            double value = QuickValue(game, move, team, startScore);
            if (bestValue == null || value > bestValue)
                (best, bestValue) = (move, value);
        }
        if (best.IsEndTurn)
            return [(1, Ended(game).Game)];
        var branches = MoveHelpers.Branches(game, best);
        return branches.RollNoDice()
            ? FinishGreedily(MoveHelpers.After(game, best), team, startScore, depth + 1)
            : AfterDice(game, best, branches, team, startScore, depth + 1);
    }

    /// <summary>Rough value of a move for a team: the position straight after it (dice averaged), less
    /// the small action charge. End turn includes the positioning steps.</summary>
    private double QuickValue(Game game, Move move, Team team, Score startScore)
    {
        if (move.IsEndTurn)
            return Evaluation.Evaluate(Ended(game).Game, team, startScore);
        double total = 0;
        foreach (var (probability, rolls) in MoveHelpers.Branches(game, move))
            total += probability * Evaluation.Evaluate(MoveHelpers.After(game, move, rolls), team, startScore);
        return total - Charge(move);
    }

    /// <summary>For tests.</summary>
    internal static double QuickValue(Game game, Move move) =>
        new Planner(game, new(ThinkingTime.Unlimited)).QuickValue(game, move, game.ActiveTeam, game.Score);

    /// <summary>Value for the team to move of playing a dice move (averaged) and then ending the turn
    /// straight away. Used to rank plans that stop at a dice move against plans that finish the
    /// turn: both are then judged at the end of a turn, when the opponents are about to move (so
    /// the risk of being tackled counts).</summary>
    private double EndNowValue(Game game, Move move, List<DiceBranch> branches, Score startScore)
    {
        double total = 0;
        foreach (var (probability, rolls) in branches)
        {
            var state = MoveHelpers.After(game, move, rolls);
            if (!state.Over && state.ActiveTeam == game.ActiveTeam)
                state.Perform(Move.EndTurn);
            total += probability * Evaluation.Evaluate(state, game.ActiveTeam, startScore);
        }
        return total - Charge(move);
    }
}
