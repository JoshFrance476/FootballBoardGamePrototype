using System.Text.Json;
using System.Text.Json.Serialization;

namespace FootballGame.Core;

/// <summary>A player in INITIAL_SETUP: where they start and what they can do.
/// Anything null wasn't in the file.</summary>
public sealed class PlayerSetup
{
    public const string Outfield = "outfield";
    public const string Goalkeeper = "goalkeeper";

    /// <summary>Shirt number, 1-99, used once per team. Players without one get a
    /// random free number.</summary>
    public int? Number { get; set; }

    /// <summary>The player's extra actions, on top of their base actions.</summary>
    public List<string>? Slots { get; set; }

    /// <summary>The old way to list a player's actions: all of them, with no base
    /// actions added. Only used if there are no slots.</summary>
    public List<string>? Actions { get; set; }

    public required Hex Position { get; set; }

    /// <summary>"outfield" (the same as leaving it out) or "goalkeeper".</summary>
    public string? Role { get; set; }

    /// <summary>Overrides TEAM_FACING for this player.</summary>
    public int? Facing { get; set; }

    public PlayerLook? Look { get; set; }

    /// <summary>Anything else in the file: not used, but kept when it's saved.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Other { get; set; }
}

/// <summary>The pictures a player is drawn with, by name. Missing parts are picked
/// at random.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class PlayerLook
{
    public string? Base { get; set; }
    public string? Head { get; set; }
    public string? Features { get; set; }
    public string? Hair { get; set; }
}
