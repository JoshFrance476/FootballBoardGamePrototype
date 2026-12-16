using System.Text.Json;
using System.Text.Json.Serialization;

namespace FootballGame.Core;

/// <summary>A recorded match.
///
/// It stores the position after each move (every step, action and End turn), not just the moves,
/// so an old replay plays back exactly as it happened even after the rules change. It also stores
/// who was playing, the settings used and any timestamps (a moment plus a note to come back to).
///
/// The properties are in the order they're saved in. Replays saved by older versions don't have
/// everything: what can be missing can be null.</summary>
public sealed partial class Replay
{
    public int Version { get; init; } = 1;

    /// <summary>When it was saved, like "2026-12-13T21:57:00".</summary>
    public string? Saved { get; init; }

    /// <summary>A name given to it, or "".</summary>
    public string? Title { get; set; } = "";

    public required PerTeam<string> Teams { get; init; }
    public Team Home { get; init; } = Team.Home;
    public Team Away { get; init; } = Team.Away;

    /// <summary>"human" or "ai".</summary>
    public PerTeam<string>? Controllers { get; init; }

    /// <summary>The opponent's name, if it was a ranked match.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]     // always saved, even when it's null
    public string? Ranked { get; init; }

    public required ReplayPitch Pitch { get; init; }
    public ReplayKits? Kits { get; init; }

    /// <summary>The settings the menus edit, as text to show.</summary>
    public OrderedDictionary<string, string>? Settings { get; init; }

    public required List<ReplayFrame> Frames { get; init; }
    public List<ReplayTimestamp> Timestamps { get; init; } = [];

    /// <summary>Anything else in the file: not used, but kept when it's saved again.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Other { get; set; }
}

/// <summary>What a replay stores about the pitch, to draw it later.</summary>
public sealed class ReplayPitch
{
    public required int Cols { get; init; }
    public required int Rows { get; init; }
    public required string ShiftedRows { get; init; }
    public required int BoxRadius { get; init; }
    public required List<Hex> Tiles { get; init; }
    public required Goals Goals { get; init; }

    /// <summary>Null for no limit.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? TurnLimit { get; init; }
}

/// <summary>How the players looked: each team's shirts, and each player's look by shirt number.</summary>
public sealed class ReplayKits
{
    public PerTeam<string>? Shirts { get; init; }

    /// <summary>The goalkeepers' shirts. Null in replays from when they wore the same as their team.</summary>
    public PerTeam<string>? KeeperShirts { get; init; }
    public List<ReplayLook> Looks { get; init; } = [];
}

public readonly record struct ReplayLook(Team Team, int Number, PlayerLook Look);

/// <summary>A position, and the move that led to it.</summary>
public sealed class ReplayFrame
{
    /// <summary>Null for the kick-off.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ReplayMove? Move { get; init; }

    /// <summary>The team that moved.</summary>
    public Team? By { get; init; }
    public string? Message { get; init; }
    public required ReplayState State { get; init; }
}

public enum ShotEnd { Goal, Saved, Missed }

/// <summary>A shot: where the ball was, the tile it was aimed at, and how it went.</summary>
/// <param name="From">The shooter's tile.</param>
/// <param name="To">The goalkeeper's tile if they saved it, otherwise the goal's.</param>
/// <param name="End">How it went.</param>
/// <param name="AtLeft">It was at the goal on the left.</param>
public readonly record struct Shot(Hex From, Hex To, ShotEnd End, bool AtLeft);

/// <param name="Action">An action's name, "step" or "end turn".</param>
/// <param name="From">Where the player was. Null for End turn.</param>
/// <param name="To">The tile clicked.</param>
public sealed record ReplayMove(string Action, Hex? From, Hex? To)
{
    public bool IsEndTurn => Action == Move.EndTurn.Action;
}

/// <summary>What a frame stores about the position.</summary>
public sealed class ReplayState
{
    public required List<ReplayPlayer> Players { get; init; }
    public required Hex Ball { get; init; }
    public required Score Score { get; init; }
    public required Team Team { get; init; }
    public required int Turn { get; init; }
    /// <summary>Action points left. In replays from before those, the actions left.</summary>
    public required int Actions { get; init; }
    public required bool Over { get; init; }
}

/// <param name="At">The tile they're on.</param>
/// <param name="Team">Their team.</param>
/// <param name="Facing">Facing.Right or Facing.Left.</param>
/// <param name="Role">"outfield" or "goalkeeper".</param>
/// <param name="Number">Null in replays from before shirt numbers.</param>
public readonly record struct ReplayPlayer(Hex At, Team Team, int Facing, string Role, int? Number);

/// <summary>A moment to come back to.</summary>
public sealed class ReplayTimestamp
{
    public required int Frame { get; init; }
    public required int Turn { get; init; }
    public required string Note { get; set; }
}
