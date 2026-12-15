namespace FootballGame.Core.Ai;

/// <summary>A position in the search tree, reached by a move. Dice are rolled for real as moves are
/// played, so the same path can lead to different positions: the numbers here average over that
/// luck.</summary>
internal sealed class SearchNode(Move move, SearchNode? parent, Team mover, bool isFixed)
{
    /// <summary>The move that led here (meaningless at the root).</summary>
    public Move Move { get; } = move;
    public SearchNode? Parent { get; set; } = parent;

    /// <summary>The team that made that move.</summary>
    public Team Mover { get; } = mover;

    /// <summary>True if no dice were rolled on the way here from the root, so the position is always
    /// the same.</summary>
    public bool IsFixed { get; } = isFixed;

    /// <summary>In the order they were first tried, as ties go to the earliest.</summary>
    public OrderedDictionary<Move, SearchNode> Children { get; } = [];

    public double Visits { get; set; }

    /// <summary>Sum of evaluations, from the mover's point of view.</summary>
    public double Total { get; set; }

    /// <summary>Moves from here with a quick one-step check's value, best first.</summary>
    public List<(Move Move, double Value)>? Ranked { get; set; }

    /// <summary>Legal moves here, remembered when the position is always the same.</summary>
    public HashSet<Move>? Legal { get; set; }

    public static SearchNode NewRoot() => new(Move.EndTurn, null, default, isFixed: true);

    /// <summary>The UCT score: how good the move has looked, plus more for being tried less.</summary>
    public double Uct(double exploration) =>
        Total / Visits + exploration * Math.Sqrt(Math.Log(Parent!.Visits) / Visits);
}

/// <summary>A search's chosen move, and its tree.</summary>
internal sealed record SearchResult(Move Move, int Iterations, SearchNode Root)
{
    /// <summary>The part of the tree that follows the chosen move, to start the next search from, so
    /// the plan carries over. Null if the move involved dice (the numbers below it mix results that
    /// didn't all happen) or ended the turn.</summary>
    public SearchNode? PlanAfter(Game game)
    {
        if (Move.IsEndTurn || !Root.Children.TryGetValue(Move, out var child)
            || !MoveHelpers.Branches(game, Move).RollNoDice())
            return null;
        child.Parent = null;
        return child;
    }

    /// <summary>The most-visited moves, for AI_DEBUG.</summary>
    public string Summary(int top = 5)
    {
        var lines = Root.Children.Values.OrderByDescending(node => node.Visits).Take(top).Select(node =>
            $"  {node.Move.Action,14} {node.Move.From}->{node.Move.Target}"
            + $"  visits {node.Visits,5}  value {node.Total / node.Visits:+0.000;-0.000}");
        return string.Join("\n", lines.Prepend($"{Iterations} iterations"));
    }
}
