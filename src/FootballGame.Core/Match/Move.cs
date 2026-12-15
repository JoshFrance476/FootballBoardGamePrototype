namespace FootballGame.Core;

/// <summary>One complete move: a player, what they do, and the clicked target.</summary>
/// <param name="From">The acting player's tile, null for End turn.</param>
/// <param name="Action">An action's name, Move.Step or "end turn".</param>
/// <param name="Target">The tile clicked to carry it out, null for End turn.</param>
public readonly record struct Move(Hex? From, string Action, Hex? Target)
{
    /// <summary>The free step, as an action name.</summary>
    public const string Step = "step";

    public static readonly Move EndTurn = new(null, "end turn", null);

    public bool IsEndTurn => From == null;
}

/// <summary>Goals for each team.</summary>
public readonly record struct Score(int Home, int Away)
{
    public int this[Team team] => team == Team.Home ? Home : Away;

    /// <summary>The score after this team scores.</summary>
    public Score Plus(Team team) => team == Team.Home ? this with { Home = Home + 1 } : this with { Away = Away + 1 };
}
