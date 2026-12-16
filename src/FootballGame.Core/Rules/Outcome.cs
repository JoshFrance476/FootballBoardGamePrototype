using System.Globalization;

namespace FootballGame.Core;

/// <summary>The result of one way of carrying out an action, if everything succeeds, and
/// everything that could go wrong on the way.</summary>
public sealed record Outcome
{
    /// <summary>The tile the player ends up on.</summary>
    public required Hex PlayerTo { get; init; }
    /// <summary>The way the player faces afterwards.</summary>
    public required int Facing { get; init; }
    /// <summary>Where the ball goes, or null if it doesn't move.</summary>
    public Hex? BallTo { get; init; }

    /// <summary>The player's route, start to end, if they move.</summary>
    public IReadOnlyList<Hex> Route { get; init; } = [];
    /// <summary>The ball's route if it's passed along the ground.</summary>
    public IReadOnlyList<Hex> BallRoute { get; init; } = [];

    /// <summary>The ball carrier and the chance to win the ball, if the move goes across them.</summary>
    public Risk? Tackle { get; init; }
    /// <summary>The opponents the carrier goes past, in order.</summary>
    public IReadOnlyList<Risk> CarryTackles { get; init; } = [];
    /// <summary>The opponents who could intercept the pass, in order.</summary>
    public IReadOnlyList<Risk> Intercepts { get; init; } = [];

    /// <summary>The goal, if this shoots.</summary>
    public Hex? ShotAt { get; init; }
    /// <summary>Chance the shot is on target (beats everything but the keeper).</summary>
    public double ShotChance { get; init; } = 1;
    /// <summary>Chance the defending keeper saves an on-target shot.</summary>
    public double SaveChance { get; init; }
    /// <summary>Where that keeper stands (they catch a save).</summary>
    public Hex? KeeperAt { get; init; }

    /// <summary>The opponent shoved, and where they're pushed to.</summary>
    public Hex? Shoved { get; init; }
    public Hex? ShoveTo { get; init; }
    /// <summary>The shover's carrier and the shoved player's chance to win the ball, if
    /// they're pushed across them.</summary>
    public Risk? PushTackle { get; init; }

    /// <summary>Chance a lofted ball misses the target...</summary>
    public double MissChance { get; init; }
    /// <summary>...and lands on one of these instead, each equally likely.</summary>
    public IReadOnlyList<Hex> MissTiles { get; init; } = [];

    /// <summary>Chance the shot goes in: on target and not saved.</summary>
    public double ScoreChance => ShotChance * (1 - SaveChance);

    /// <summary>Chance an opponent the carrier goes past, or an interception, takes the ball.</summary>
    public double LossChance => 1 - Challenges.KeepChance([.. CarryTackles, .. Intercepts]);
}

/// <summary>What actually happened when a move was made.</summary>
public sealed record Result
{
    /// <summary>The tile the player who moved is on afterwards.</summary>
    public required Tile Tile { get; init; }
    /// <summary>What to tell the player, "" for nothing.</summary>
    public string Message { get; init; } = "";
    /// <summary>The team that scored, if a goal went in.</summary>
    public Team? GoalFor { get; init; }
    /// <summary>The tile the goalkeeper left to get the ball on their goal tile, after a miss. Anyone who was on the
    /// goal tile is here now. Null = they didn't.</summary>
    public Hex? KeeperLeft { get; init; }
    /// <summary>The player won the ball by moving across the carrier.</summary>
    public bool TackleWon { get; init; }
    /// <summary>An opponent they went past, or an interception, took the ball.</summary>
    public bool LostBall { get; init; }
}

/// <summary>Chances as text.</summary>
public static class Percent
{
    /// <summary>A chance as a whole percentage, like "80%". Halves round up.</summary>
    public static string Of(double chance) =>
        Rounding.HalfUp(chance * 100).ToString(CultureInfo.InvariantCulture) + "%";
}
