namespace FootballGame.Core.Ai;

/// <summary>Plays turns from the planner, one move at a time. Keeps the plan between calls, and
/// plans again whenever the game isn't where the plan expects (a new turn, or the result of a
/// tackle or shot).</summary>
public sealed class TurnPlayer
{
    /// <summary>The moves still to play, each with the position it's meant for.</summary>
    private readonly Queue<(string Position, Move Move)> _plan = [];

    /// <summary>How the plan was chosen, or null if the last move came from an earlier plan.</summary>
    public PlanInfo? LastPlan { get; private set; }

    /// <summary>The next move for the team whose turn it is. The game isn't changed.</summary>
    /// <param name="game">The position to play from.</param>
    /// <param name="seconds">Thinking time if it has to plan. Null = AI_PLAN_SECONDS.</param>
    /// <param name="cancel">Stops the thinking, with an OperationCanceledException.</param>
    public Move NextMove(Game game, double? seconds = null, CancellationToken cancel = default)
    {
        LastPlan = null;
        if (game.Over)
            return Move.EndTurn;
        if (_plan.TryPeek(out var next) && next.Position == PositionKey.Of(game))
            return _plan.Dequeue().Move;

        var (moves, info) = Planner.BestTurn(game, new(seconds ?? game.Settings.AiPlanSeconds, cancel));
        LastPlan = info;
        _plan.Clear();
        var state = game.Clone();
        foreach (var move in moves)
        {
            _plan.Enqueue((PositionKey.Of(state), move));
            if (move.IsEndTurn || !MoveHelpers.Branches(state, move).RollNoDice())
                break;          // after dice, plan again from the real result
            state.Perform(move);
        }
        return _plan.Dequeue().Move;
    }
}
