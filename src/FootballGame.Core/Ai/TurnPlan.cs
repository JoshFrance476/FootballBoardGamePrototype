namespace FootballGame.Core.Ai;

/// <summary>What a plan does with the ball: leaves it where it is, moves it (or risks it to a
/// tackle or an interception), tackles, or shoots.</summary>
public enum PlanKind { Hold, Ball, Tackle, Shot }

/// <summary>A planned turn: the moves to play, and where it leaves the game.</summary>
internal sealed class TurnPlan
{
    /// <summary>The position the plan starts from.</summary>
    public required Game Start { get; init; }

    /// <summary>The moves to play. The last is End turn or a move that rolls dice.</summary>
    public required List<Move> Moves { get; init; }

    /// <summary>For a plan ending with End turn, the position after it. Otherwise null.</summary>
    public Game? Final { get; init; }

    /// <summary>For a plan ending with dice, the position just before they're rolled. Otherwise null.</summary>
    public Game? BeforeDice { get; init; }

    /// <summary>A quick estimate of what the plan is worth, for ordering.</summary>
    public required double Score { get; init; }

    public PlanKind Kind => _kind ??= FindKind();
    private PlanKind? _kind;

    private PlanKind FindKind()
    {
        if (BeforeDice is { } before)
        {
            var last = Moves[^1];
            if (last.Action != Move.Step && before.Settings.Actions[last.Action].Shoot == true)
                return PlanKind.Shot;
            var carrier = before.Board.PlayerAt(before.Board.Ball);
            return carrier != null && carrier.Team != before.ActiveTeam ? PlanKind.Tackle : PlanKind.Ball;
        }
        bool moved = Final!.Board.Ball != Start.Board.Ball
                     || Final.Board.PlayerAt(Final.Board.Ball)?.Team != Start.Board.PlayerAt(Start.Board.Ball)?.Team
                     || Final.Score != Start.Score;
        return moved ? PlanKind.Ball : PlanKind.Hold;
    }

    /// <summary>Plans with the same group are near-identical: the same dice move from the same
    /// spot, or the same end position around the ball (players away from it stood a bit
    /// differently).</summary>
    public PlanGroup Group
    {
        get
        {
            if (BeforeDice is { } before)
                return new(Kind, before.Board.Ball, Moves[^1], "");
            var board = Final!.Board;
            string around = string.Concat(HexMath.Neighbours(board.Ball)
                .Select(coord => board.PlayerAt(coord) is { } player ? (char)('0' + (int)player.Team) : '-'));
            return new(Kind, board.Ball, null, around);
        }
    }
}

/// <param name="Kind">What the plan does with the ball.</param>
/// <param name="Ball">Where the ball ends up (or is, before the dice are rolled).</param>
/// <param name="Dice">The move that rolls dice, for a plan that ends with one.</param>
/// <param name="Around">Which team is on each tile next to the ball, for a plan that doesn't.</param>
internal readonly record struct PlanGroup(PlanKind Kind, Hex Ball, Move? Dice, string Around);
