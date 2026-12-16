namespace FootballGame.Core;

/// <summary>A player on the pitch.</summary>
public sealed class Player
{
    public required Team Team { get; init; }

    /// <summary>Names of actions in the ACTIONS setting, in button order.</summary>
    public required IReadOnlyList<string> Actions { get; init; }

    /// <summary>Facing.Right or Facing.Left. The only thing about a player that changes
    /// during a match, apart from which tile they're on.</summary>
    public int Facing { get; set; } = Core.Facing.Right;

    public string Role { get; init; } = PlayerSetup.Outfield;

    /// <summary>Shirt number, 1-99.</summary>
    public int? Number { get; init; }

    public PlayerLook? Look { get; init; }

    /// <summary>The shirt picture they wear: their team's, or its goalkeeper's, when they were placed.</summary>
    public string? Shirt { get; init; }

    public bool IsKeeper => Role == PlayerSetup.Goalkeeper;

    public Player Clone() => (Player)MemberwiseClone();
}
