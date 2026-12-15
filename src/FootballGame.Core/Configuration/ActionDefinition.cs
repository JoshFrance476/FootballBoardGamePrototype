using System.Text.Json;
using System.Text.Json.Serialization;

namespace FootballGame.Core;

/// <summary>One action from ACTIONS in settings.json. It combines any of these
/// effects (at least one), applied in this order:
///
///   Self          where the player moves to. The tile must be empty.
///   Ball          where the ball goes, if the player has it. "with_player" sends
///                 it wherever the player moves, so a Self list is one choice for both.
///   Turn          flip the player to face the other way, after any movement.
///   FaceMovement  or: end facing the side they moved towards, like the free step.
///   Shoot         shoot at the goal, with a chance from SHOT_CHANCE.
///   Shove         push a neighbouring opponent straight back a tile and take their
///                 place. Can't be combined with Self, Ball, Shoot or Lofted.
///
/// Lofted lets the ball (and a player carrying it) go over players, but a lofted
/// kick can miss (LOFTED_MISS_CHANCE).
///
/// Offsets are written for a player facing right, and mirrored left-to-right for
/// one facing left. Only one of Self and Ball can be a list to choose from, so a
/// single click always settles it.
///
/// Everything is null when the file doesn't have it, so an action is saved with
/// just the keys it had.</summary>
public sealed class ActionDefinition
{
    /// <summary>Conditions that must hold first: see <see cref="Requirements"/>.</summary>
    public List<string>? Requires { get; set; }
    public Offsets? Self { get; set; }
    public Offsets? Ball { get; set; }
    public bool? Lofted { get; set; }
    public bool? Turn { get; set; }
    public bool? FaceMovement { get; set; }
    public bool? Shoot { get; set; }
    public bool? Shove { get; set; }

    /// <summary>Usually left out: the tags are worked out from what the action does.</summary>
    public List<string>? Tags { get; set; }

    /// <summary>Keys that aren't any of the above. Validation rejects them; they're
    /// kept so it can say which ones.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; set; }

    /// <summary>Every key an action can have.</summary>
    public static readonly string[] Keys =
        ["requires", "self", "ball", "lofted", "turn", "face_movement", "shoot", "shove", "tags"];

    /// <summary>The names an action's "requires" list can use.</summary>
    public static readonly string[] Requirements = ["possession", "no_possession", "goalkeeper", "in_own_box"];

    /// <summary>Every tag, in display order.</summary>
    public static readonly string[] AllTags = ["move", "dribble", "pass", "lob", "shoot", "shove", "turn"];
}

/// <summary>An action's "self" or "ball" value, in whichever way it was written:
/// one offset ([2, 0]), a list to choose from ([[2, 0], [1, 1]]), or "with_player"
/// (ball only). One offset and a list holding one offset mean different things:
/// a list is a choice the player clicks.</summary>
public sealed class Offsets
{
    public const string WithPlayerText = "with_player";

    public bool WithPlayer { get; private init; }
    public bool IsChoice { get; private init; }

    /// <summary>The offsets, whichever way they were written. Empty for
    /// "with_player", which isn't an offset.</summary>
    public IReadOnlyList<Hex> List { get; private init; } = [];

    public static readonly Offsets CarriedBall = new() { WithPlayer = true };
    public static Offsets Single(Hex offset) => new() { List = [offset] };
    public static Offsets Choice(IEnumerable<Hex> offsets) => new() { IsChoice = true, List = [.. offsets] };

    /// <summary>Same offsets, written the same way.</summary>
    public bool SameAs(Offsets? other) =>
        other != null && WithPlayer == other.WithPlayer && IsChoice == other.IsChoice
        && List.SequenceEqual(other.List);
}
