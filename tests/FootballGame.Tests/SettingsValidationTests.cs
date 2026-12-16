using FootballGame.Core;

namespace FootballGame.Tests;

/// <summary>The checks on what the settings say.</summary>
public class SettingsValidationTests
{
    private static Settings Load() => SettingsFile.Load(TestData.SettingsPath);

    [Fact]
    public void JoshsSettingsAreFine() => Assert.Empty(SettingsValidation.Validate(Load()));

    /// <summary>Part of the message each mistake should give, and the mistake.</summary>
    private static readonly (string Message, Action<Settings> Make)[] Mistakes =
    [
        ("requires unknown \"luck\"", s => s.Actions["pass"].Requires = ["luck"]),
        ("no \"self\"", s => s.Actions["dribble"].Self = null),
        ("[\"self\"] must be", s => s.Actions["sprint"].Self = Offsets.Choice([])),
        ("the same list", s => s.Actions["pass"].Self = s.Actions["pass"].Ball),
        ("more than one choice", s => s.Actions["pass"].Self = Offsets.Choice([new(1, 0)])),
        ("pick one", s => s.Actions["turn"].FaceMovement = true),
        ("can't also have lofted", s => s.Actions["shove"].Lofted = false),
        ("unknown tags dash", s => s.Actions["pass"].Tags = ["dash"]),
        ("tag more than once", s => s.Actions["pass"].Tags = ["pass", "pass"]),
        ("doesn't do anything", s => s.Actions["turn"].Turn = false),
        ("TACKLE_CHANCE needs", s => s.TackleChance.Remove("front")),
        ("TACKLE_ACTION_CHANCE needs", s => s.TackleActionChance.Remove("behind")),
        ("TACKLE_ACTION_CHANCE[\"front\"]", s => s.TackleActionChance["front"] = 2),
        ("needs a \"self\"", s => s.Actions["tackle"].Self = null),
        ("it can't also have ball", s => s.Actions["tackle"].Shoot = true),
        ("TACKLE_CHANCE[\"front\"]", s => s.TackleChance["front"] = 2),
        ("AI_PROGRESS_STOP", s => s.AiProgressStop = 0),
        ("GOAL_HEIGHT", s => s.GoalHeight = 0),
        ("GOAL_WIDTH", s => s.GoalWidth = -1),
        ("GOAL_THICKNESS", s => s.GoalThickness = double.NaN),
        ("CORNER_HEIGHT", s => s.CornerHeight = 0),
        ("CORNER_THICKNESS", s => s.CornerThickness = -1),
        ("CORNER_FLAG", s => s.CornerFlag = -1),
        ("BALL_LOB_SPEED", s => s.BallLobSpeed = 0),
        ("BALL_LOB_HEIGHT", s => s.BallLobHeight = -1),
        ("BALL_SHOT_SPEED", s => s.BallShotSpeed = 0),
        ("BALL_SHOT_HEIGHT", s => s.BallShotHeight = -1),
        ("BALL_SHOT_MISS_DELAY", s => s.BallShotMissDelay = -1),
        ("BALL_SHOT_DELAY", s => s.BallShotDelay = -1),
        ("GOAL_NET_TOP", s => s.GoalNetTop = -1),
        ("MATCH_UI_SCALE", s => s.MatchUiScale = 5),
        ("no colour called PINK", s => s.DarkModeColours["PINK"] = new(1, 2, 3)),
        ("GOAL_COLOURS", s => s.GoalColours.Remove("left")),
        ("SHOT_CHANCE[\"2\"]", s => s.ShotChance[2] = 1.5),
        ("INTERCEPT_CHANCE", s => s.InterceptChance = -0.1),
        ("LOFTED_MISS_CHANCE", s => s.LoftedMissChance = 2),
        ("TAG_COLOURS[\"move\"]", s => s.TagColours["move"] = new(1, 2, 3, 4)),
        ("START_AP_IN_POSSESSION", s => s.StartApInPossession = 21),
        ("START_AP_OUT_OF_POSSESSION", s => s.StartApOutOfPossession = -1),
        ("TACKLE_AP", s => s.TackleAp = -1),
        ("FIRST_POSSESSION_AP", s => s.FirstPossessionAp = -1),
        ("FREE_REPOSITION", s => s.FreeReposition = "home"),
        ("ACTIONS[\"pass\"][\"cost\"]", s => s.Actions["pass"].Cost = 21),
        ("RANKING_TEAMS", s => s.RankingTeams = 101),
        ("RANKING_LOSS_MAX", s => s.RankingLossMax = -1),
        ("more than 0", s => s.RankingPointsPerPlace = 0),
        ("TURNS_PER_TEAM", s => s.TurnsPerTeam = -1),
        ("AI_ENGINE", s => s.AiEngine = "psychic"),
        ("CONTROLLERS[\"away\"]", s => s.Controllers.Away = "cat"),
        ("TEAM_SHIRTS", s => s.TeamShirts.Home = ""),
        ("KEEPER_SHIRTS", s => s.KeeperShirts.Away = ""),
        ("AI_CHASE_BOOST", s => s.AiChaseBoost["ahead"] = -1),
        ("(missing goal) (unknown gaol)", s => { s.AiWeights.Remove("goal"); s.AiWeights["gaol"] = 1; }),
        ("ATTACKING_GOAL[\"home\"]", s => s.AttackingGoal.Home = "up"),
        ("TEAM_FACING[\"home\"]", s => s.TeamFacing.Home = 1),
        ("has facing 2", s => s.InitialSetup.Home[0].Facing = 2),
        ("Away has no players", s => s.InitialSetup.Away.Clear()),
        ("Unknown role \"striker\"", s => s.InitialSetup.Home[1].Role = "striker"),
        ("more than one goalkeeper", s => s.InitialSetup.Home[1].Role = "goalkeeper"),
        ("shirt number 100", s => s.InitialSetup.Home[1].Number = 100),
        ("with number 13", s => s.InitialSetup.Home[1].Number = 13),
        ("KEEPER_SAVE_CHANCE[\"0\"]", s => s.KeeperSaveChance[0] = 2),
        ("SHIFTED_ROWS", s => s.ShiftedRows = "bottom"),
        ("off the 11 x 7 board", s => s.InitialSetup.Home[1].Position = new(-3, 3)),
        ("(Home and Away)", s => s.InitialSetup.Away[1].Position = new(0, 2)),
        ("INITIAL_BALL [99, 0]", s => s.InitialBall = new(99, 0)),
        ("ACTION_SLOTS must", s => s.ActionSlots = 21),
        ("BASE_ACTIONS has \"nap\"", s => s.BaseActions.Add("nap")),
        ("without a name", s => s.ActionPresets[" "] = []),
        ("same action twice", s => s.ActionPresets["x"] = ["pass", "pass"]),
        ("more than ACTION_SLOTS (3)", s => s.ActionSlots = 3),
        ("two slots", s => s.InitialSetup.Home[1].Slots = ["lob", "lob"]),
    ];

    public static TheoryData<string> Messages => [.. Mistakes.Select(mistake => mistake.Message)];

    [Theory]
    [MemberData(nameof(Messages))]
    public void ExplainsEachMistake(string message)
    {
        var settings = Load();
        Mistakes.Single(mistake => mistake.Message == message).Make(settings);
        var error = Assert.Throws<SettingsException>(() => SettingsValidation.Validate(settings));
        Assert.Contains(message, error.Message);
    }

    [Theory]
    [InlineData("rotate", "only face left or right")]
    [InlineData("shield", "shielding has been taken out")]
    [InlineData("jump", "unknown keys jump")]
    public void ExplainsKeysAnActionCantHave(string key, string message)
    {
        string json = File.ReadAllText(TestData.SettingsPath)
            .Replace("\"turn\": {", $"\"turn\": {{ \"{key}\": 1,");
        var error = Assert.Throws<SettingsException>(() => SettingsValidation.Validate(SettingsFile.Parse(json)));
        Assert.Contains(message, error.Message);
    }

    [Fact]
    public void NotesThingsThatAreAllowedButOdd()
    {
        var settings = Load();
        settings.Actions["throw"].Ball = Offsets.Choice([]);
        settings.InitialSetup.Home[1].Slots = null;
        settings.InitialSetup.Home[1].Actions = ["pass"];
        settings.ActionPresets["long"] = [.. settings.Actions.Keys];
        Assert.Equal(3, SettingsValidation.Validate(settings).Count);
    }
}
