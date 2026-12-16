namespace FootballGame.Core;

/// <summary>Every setting in settings.json, the C# game's version of config.py.
///
/// Each property is the setting with the same name in capitals: BoardCols is
/// BOARD_COLS. Adding a property here is all it takes to add a setting (plus a
/// default in <see cref="SettingsDefaults"/> if older files won't have it).
///
/// This file has the rules and the teams. Settings.Ai.cs has the computer
/// player, and Settings.Display.cs has sizes and colours.</summary>
public sealed partial class Settings
{
    /// <summary>What the file held, so saving can leave everything that hasn't changed as
    /// it was. Only <see cref="SettingsFile"/> uses it.</summary>
    internal System.Text.Json.Nodes.JsonObject Source { get; set; } = [];

    /// <summary>The editable settings as they are in the file, to tell what has changed since (see
    /// <see cref="SettingsEditing.HasUnsavedChanges"/>). Each is kept as JSON, a copy that edits can't touch.</summary>
    internal Dictionary<string, System.Text.Json.Nodes.JsonNode?> Saved { get; set; } = [];

    /// <summary>What the AI has worked out from the actions.</summary>
    internal Ai.ActionFacts? Facts { get; set; }

    /// <summary>Call after editing settings, so anything worked out from the old values is
    /// forgotten.</summary>
    public void Changed() => Facts = null;

    /// <summary>A copy whose settings can be replaced without changing these. Lists and groups are
    /// shared until they're replaced.</summary>
    internal Settings Copy()
    {
        var copy = (Settings)MemberwiseClone();
        copy.Facts = null;
        return copy;
    }

    // --- The pitch ---

    /// <summary>Keep both odd, so there's a middle row for the goals and a centre spot.</summary>
    public int BoardCols { get; set; }
    public int BoardRows { get; set; }

    /// <summary>Which rows sit half a tile across: "top" (the top row and every other
    /// row after it) or "second".</summary>
    public string ShiftedRows { get; set; } = null!;

    /// <summary>ShiftedRows as the yes/no that <see cref="HexMath"/> uses.</summary>
    internal bool ShiftTop => ShiftedRows == "top";

    // --- Teams ---

    public PerTeam<string> TeamNames { get; set; } = null!;

    /// <summary>Who plays each team: "human" or "ai".</summary>
    public PerTeam<string> Controllers { get; set; } = null!;

    /// <summary>The goal each team shoots at: "left" or "right". Each goal is the tile
    /// in the middle of that edge of the pitch.</summary>
    public PerTeam<string> AttackingGoal { get; set; } = null!;

    /// <summary>Which way each team's players face at kick-off.</summary>
    public PerTeam<int> TeamFacing { get; set; } = null!;

    /// <summary>What each team's outfield players wear: the name of a picture in assets/players/shirts.</summary>
    public PerTeam<string> TeamShirts { get; set; } = null!;

    /// <summary>The same for each team's goalkeeper.</summary>
    public PerTeam<string> KeeperShirts { get; set; } = null!;

    /// <summary>The shirts for goalkeepers or for outfield players.</summary>
    public PerTeam<string> ShirtsFor(bool keeper) => keeper ? KeeperShirts : TeamShirts;

    /// <summary>Kick-off positions and players.</summary>
    public PerTeam<List<PlayerSetup>> InitialSetup { get; set; } = null!;

    /// <summary>Where the ball starts.</summary>
    public Hex InitialBall { get; set; }

    // --- Turns ---

    /// <summary>Turns for each team. Turns alternate, so a match ends after twice this
    /// many. 0 = no limit.</summary>
    public int TurnsPerTeam { get; set; }

    /// <summary>The most action points anything can cost or give.</summary>
    public const int MaxActionPoints = 20;

    // The action points (AP) a team starts its turn with, by whether it has the ball. Both
    // teams get the same, and points left at the end of a turn are lost.
    public int StartApInPossession { get; set; }
    public int StartApOutOfPossession { get; set; }

    // Points the team gains the first time each player gets the ball in its turn: by
    // winning it with a tackle, or any other way (a pass, a loose ball). Winning it in the
    // other team's turn gains nothing.
    public int TackleAp { get; set; }
    public int FirstPossessionAp { get; set; }

    /// <summary>Who gets each player's free reposition: one of FreeRepositionChoices.</summary>
    public string FreeReposition { get; set; } = null!;

    public static readonly string[] FreeRepositionChoices = ["both", "in_possession", "out_of_possession", "none"];

    /// <summary>Does a team get free repositions in a turn it starts with the ball, or without it? A loose ball
    /// is nobody's, so then neither team has it.</summary>
    public bool RepositionsFree(bool startsWithBall) =>
        FreeReposition == "both" || FreeReposition == (startsWithBall ? "in_possession" : "out_of_possession");

    // --- Chances ---

    /// <summary>Chance a tackle made by moving wins the ball, by which side of the carrier the
    /// tackler is on: "front" (the three tiles on the side the carrier faces) or "behind". Also
    /// for the carrier going past an opponent.</summary>
    public OrderedDictionary<string, double> TackleChance { get; set; } = null!;

    /// <summary>The same for a tackle made with a tackle action.</summary>
    public OrderedDictionary<string, double> TackleActionChance { get; set; } = null!;

    /// <summary>A pass along the ground gives every opponent next to a tile it crosses this
    /// chance to take it, once for each such tile. 0 turns it off.</summary>
    public double InterceptChance { get; set; }

    /// <summary>Chance a lofted ball lands next to its target instead of on it.</summary>
    public double LoftedMissChance { get; set; }

    /// <summary>Chance a shot is on target, by distance from the goal in tiles. A player
    /// further away than any distance listed can't shoot.</summary>
    public OrderedDictionary<int, double> ShotChance { get; set; } = null!;

    /// <summary>A team's box is every tile within this many of their own goal.</summary>
    public int KeeperBoxRadius { get; set; }

    /// <summary>Chance the keeper saves a shot that's on target, by their distance from
    /// their goal. They can't save from outside the box.</summary>
    public OrderedDictionary<int, double> KeeperSaveChance { get; set; } = null!;

    // --- Actions ---

    /// <summary>Every action, by name. The order is the order menus list them in.</summary>
    public OrderedDictionary<string, ActionDefinition> Actions { get; set; } = null!;

    /// <summary>The actions every outfield player has.</summary>
    public List<string> BaseActions { get; set; } = null!;

    /// <summary>The actions every goalkeeper has.</summary>
    public List<string> KeeperBaseActions { get; set; } = null!;

    /// <summary>How many more actions each player can have in their slots.</summary>
    public int ActionSlots { get; set; }

    /// <summary>Named lists of slot actions, to give a player in one go. Giving a player
    /// one copies it: changing the preset later doesn't change them.</summary>
    public OrderedDictionary<string, List<string>> ActionPresets { get; set; } = null!;

    // --- The ranking ladder ---
    //
    // RankingTeams computer teams (1 to 100), with you one place below the bottom.
    // Team #1 is rated RankingTopRating, and each place below is
    // RankingPointsPerPlace less. With gap = their rating minus yours:
    //   win   +max(RankingMinWin, RankingWinShare * gap)
    //   draw  +RankingDrawShare * gap
    //   loss  -RankingLossMax * RankingLossHalfGap / (RankingLossHalfGap + gap)
    // so big upsets jump you further, and losing to a close team costs more.

    public int RankingTeams { get; set; }
    public double RankingTopRating { get; set; }
    public double RankingPointsPerPlace { get; set; }
    public double RankingWinShare { get; set; }
    public double RankingMinWin { get; set; }
    public double RankingDrawShare { get; set; }
    public double RankingLossMax { get; set; }
    public double RankingLossHalfGap { get; set; }

    // --- Files ---

    /// <summary>Every finished match is saved here (relative to the game's folder).</summary>
    public string ReplayFolder { get; set; } = null!;
}
