namespace FootballGame.Core.Ai;

/// <summary>Things the AI works out once from the ACTIONS setting, because it needs them
/// thousands of times a second.</summary>
internal sealed class ActionFacts
{
    /// <summary>Furthest any action moves a player together with the ball, in tiles.</summary>
    public int CarryRange { get; }

    private readonly Dictionary<string, (int Cost, bool Tackle)> _movesWithoutBall = [];
    private readonly HashSet<string> _pureTurns = [];
    private readonly Dictionary<(string Action, int Facing), Kick> _kicks = [];

    /// <summary>An action that kicks the ball to a chosen tile, with its offsets turned for a facing.</summary>
    public readonly record struct Kick(ActionDefinition Action, Hex[] Offsets)
    {
        public bool Lofted => Action.Lofted == true;
    }

    /// <summary>The facts for these settings. Worked out again after Settings.Changed().</summary>
    public static ActionFacts Of(Settings settings) => settings.Facts ??= new ActionFacts(settings);

    private ActionFacts(Settings settings)
    {
        foreach (var (name, action) in settings.Actions)
        {
            if (action.Self != null && action.Ball != null
                && (action.Ball.WithPlayer || action.Ball.List.SequenceEqual(action.Self.List)))
                CarryRange = Math.Max(CarryRange, action.Self.List.Select(Length).DefaultIfEmpty(0).Max());

            if (action.Self != null && action.Requires?.Contains("possession") != true
                && action.Self.List.Any(offset => Length(offset) == 1))
                _movesWithoutBall[name] = (action.Cost ?? 0, action.Tackle == true);

            if (action.Turn == true && (action.Self is null or { List.Count: 0 }) && action.Shoot != true && action.Shove != true
                && (action.Ball is null or { WithPlayer: false, List.Count: 0 }))
                _pureTurns.Add(name);

            if (action.Ball is { WithPlayer: false })
                foreach (int facing in new[] { Facing.Right, Facing.Left })
                    _kicks[(name, facing)] =
                        new Kick(action, [.. action.Ball.List.Select(offset => HexMath.OffsetForFacing(offset, facing))]);
        }
    }

    private static int Length(Hex offset) => HexMath.Distance(default, offset);

    /// <summary>The ways a player could tackle with an action costing no more than these points: by
    /// moving one tile without needing the ball (like reposition), and with a tackle action.</summary>
    public (bool ByMoving, bool WithTackle) TacklesWithAction(Player player, int points)
    {
        bool moving = false, tackle = false;
        foreach (string name in player.Actions)
            if (_movesWithoutBall.TryGetValue(name, out var move) && move.Cost <= points)
            {
                moving |= !move.Tackle;
                tackle |= move.Tackle;
            }
        return (moving, tackle);
    }

    /// <summary>True for an action that only flips the player round (no movement, ball or shot).</summary>
    public bool IsPureTurn(string action) => _pureTurns.Contains(action);

    /// <summary>The tiles an action kicks the ball to (a pass, lob, cross...), or null for an action
    /// that doesn't (carrying the ball, moving, shooting...).</summary>
    public Kick? KickOf(string action, int facing) => _kicks.TryGetValue((action, facing), out var kick) ? kick : null;
}
