namespace FootballGame.Core;

/// <summary>Settings added after settings files already existed. A file that doesn't
/// have one gets this value, which plays the way the game did before the setting
/// existed. Anything not listed here has to be in the file.</summary>
internal static class SettingsDefaults
{
    /// <summary>Weights that AI_WEIGHTS can leave out, and what they count for then.</summary>
    public static readonly IReadOnlyDictionary<string, double> AiWeights =
        new Dictionary<string, double> { ["trapped"] = 0.25 };

    /// <summary>Weights that AI_WEIGHTS must have.</summary>
    public static readonly string[] RequiredAiWeights =
        ["goal", "possession", "loose_ball", "progress", "shot_chance", "ball_safety",
         "shot_threat", "support", "cover", "pressing", "runs"];

    // Each makes a new value every time, so two Settings never share a list.
    private static readonly Dictionary<string, Action<Settings>> Defaults = new()
    {
        ["START_AP_IN_POSSESSION"] = s => s.StartApInPossession = 6,
        ["START_AP_OUT_OF_POSSESSION"] = s => s.StartApOutOfPossession = 4,
        ["TACKLE_AP"] = s => s.TackleAp = 2,
        ["FIRST_POSSESSION_AP"] = s => s.FirstPossessionAp = 1,
        ["TACKLE_ACTION_CHANCE"] = s => s.TackleActionChance = new() { ["front"] = 0.8, ["behind"] = 0.4 },
        ["FREE_REPOSITION"] = s => s.FreeReposition = "both",
        ["TURNS_PER_TEAM"] = s => s.TurnsPerTeam = 0,
        ["AI_RESULT_WEIGHT"] = s => s.AiResultWeight = 2.0,
        // 0 = ignore the score
        ["AI_CHASE_BOOST"] = s => s.AiChaseBoost = new() { ["behind"] = 0, ["level"] = 0, ["ahead"] = 0 },
        ["AI_PROGRESS_STOP"] = s => s.AiProgressStop = null,

        ["RANKING_TEAMS"] = s => s.RankingTeams = 100,
        ["RANKING_TOP_RATING"] = s => s.RankingTopRating = 2000,
        ["RANKING_POINTS_PER_PLACE"] = s => s.RankingPointsPerPlace = 10,
        ["RANKING_WIN_SHARE"] = s => s.RankingWinShare = 0.5,
        ["RANKING_MIN_WIN"] = s => s.RankingMinWin = 10,
        ["RANKING_DRAW_SHARE"] = s => s.RankingDrawShare = 0.1,
        ["RANKING_LOSS_MAX"] = s => s.RankingLossMax = 50,
        ["RANKING_LOSS_HALF_GAP"] = s => s.RankingLossHalfGap = 300,

        ["TEXT_COLOUR"] = s => s.TextColour = new(0, 0, 0),
        ["FAINT_TEXT_COLOUR"] = s => s.FaintTextColour = new(140, 140, 140),
        ["ERROR_COLOUR"] = s => s.ErrorColour = new(190, 0, 0),
        ["INPUT_COLOUR"] = s => s.InputColour = new(255, 255, 255),
        ["STRIPE_COLOUR"] = s => s.StripeColour = new(228, 228, 228),
        ["HIGHLIGHT_ROW_COLOUR"] = s => s.HighlightRowColour = new(255, 236, 160),
        ["DARK_MODE"] = s => s.DarkMode = false,
        ["DARK_MODE_COLOURS"] = s => s.DarkModeColours = [],
        ["FULLSCREEN"] = s => s.Fullscreen = false,
        ["REPLAY_FOLDER"] = s => s.ReplayFolder = "replays",
        ["TOOLTIP_FONT_SIZE"] = s => s.TooltipFontSize = 18,
        ["TOOLTIP_BORDER_COLOUR"] = s => s.TooltipBorderColour = new(140, 140, 140),
        ["ROUTE_COLOUR"] = s => s.RouteColour = new(255, 255, 255),
        ["BALL_ROUTE_COLOUR"] = s => s.BallRouteColour = new(255, 210, 60),
        ["THREAT_COLOUR"] = s => s.ThreatColour = new(255, 120, 0),
        ["ROUTE_WASH_ALPHA"] = s => s.RouteWashAlpha = 90,
        ["INTERCEPT_CHANCE"] = s => s.InterceptChance = 0,          // no interceptions
        ["LOFTED_MISS_CHANCE"] = s => s.LoftedMissChance = 0.25,
        ["MISS_COLOUR"] = s => s.MissColour = new(120, 200, 255),
        ["USE_SPRITES"] = s => s.UseSprites = false,
        ["SPRITE_SCALE"] = s => s.SpriteScale = null,               // "auto"
        ["MATCH_UI_SCALE"] = s => s.MatchUiScale = 1.45,
        ["MATCH_UI_MIN_SCALE"] = s => s.MatchUiMinScale = 0.8,
        ["SHOW_GRID"] = s => s.ShowGrid = true,
        ["TEAM_SHIRTS"] = s => s.TeamShirts = new() { Home = "test", Away = "test" },
        ["KEEPER_SHIRTS"] = s => s.KeeperShirts = new() { Home = "shirt3", Away = "shirt3" },
        ["OUT_OF_HALF_SHADE"] = s => s.OutOfHalfShade = new(0, 0, 0, 110),
        ["PLAYER_NUMBER_COLOUR"] = s => s.PlayerNumberColour = new(255, 255, 255),
        ["PLAYER_NUMBER_SCALE"] = s => s.PlayerNumberScale = 0.55,
        ["TAG_COLOURS"] = s => s.TagColours = new()
        {
            ["move"] = new(140, 200, 255), ["dribble"] = new(120, 220, 160), ["pass"] = new(255, 220, 120),
            ["lob"] = new(255, 180, 110), ["shoot"] = new(255, 135, 135), ["tackle"] = new(255, 150, 215),
            ["shove"] = new(200, 160, 255), ["turn"] = new(205, 205, 205),
        },
        ["TAG_TEXT_COLOUR"] = s => s.TagTextColour = new(20, 20, 20),
        ["ACTION_PRESETS"] = s => s.ActionPresets = [],
        // Only the ones that ACTIONS has
        ["BASE_ACTIONS"] = s => s.BaseActions = Known(s, "reposition", "pass", "shoot", "turn"),
        ["KEEPER_BASE_ACTIONS"] = s => s.KeeperBaseActions = Known(s, "reposition", "pass", "throw", "turn"),
        ["ACTION_SLOTS"] = s => s.ActionSlots = 8,
        ["SHIFTED_ROWS"] = s => s.ShiftedRows = "second",
        ["BALL_PASS_ANIMATION"] = s => s.BallPassAnimation = false,
        ["BALL_PASS_SPEED"] = s => s.BallPassSpeed = 8,
        ["BALL_PASS_SPIN"] = s => s.BallPassSpin = 0.5,
        ["BALL_LOB_ANIMATION"] = s => s.BallLobAnimation = false,
        ["BALL_LOB_SPEED"] = s => s.BallLobSpeed = 6,
        ["BALL_LOB_HEIGHT"] = s => s.BallLobHeight = 25,
        ["BALL_SHOT_ANIMATION"] = s => s.BallShotAnimation = false,
        ["BALL_SHOT_SPEED"] = s => s.BallShotSpeed = 14,
        ["BALL_SHOT_HEIGHT"] = s => s.BallShotHeight = 12,
        ["BALL_SHOT_DELAY"] = s => s.BallShotDelay = 1,
        ["BALL_SHOT_MISS_DELAY"] = s => s.BallShotMissDelay = 0.5,
        ["PLAYER_MOVE_ANIMATION"] = s => s.PlayerMoveAnimation = false,
        ["PLAYER_MOVE_SPEED"] = s => s.PlayerMoveSpeed = 6,
        ["GOAL_HEIGHT"] = s => s.GoalHeight = 22.5,
        ["GOAL_WIDTH"] = s => s.GoalWidth = 41.5,
        ["GOAL_NET_TOP"] = s => s.GoalNetTop = 6,
        ["GOAL_THICKNESS"] = s => s.GoalThickness = 3.2,
        ["CORNER_HEIGHT"] = s => s.CornerHeight = 16,
        ["CORNER_THICKNESS"] = s => s.CornerThickness = 2,
        ["CORNER_FLAG"] = s => s.CornerFlag = 9,
        ["PREVIEW_TARGET_COLOUR"] = s => s.PreviewTargetColour = new(215, 215, 215),
    };

    public static bool Has(string name) => Defaults.ContainsKey(name);

    /// <summary>Fill in one missing setting. ACTIONS has to be set already.</summary>
    public static void Apply(Settings settings, string name) => Defaults[name](settings);

    private static List<string> Known(Settings settings, params string[] names) =>
        [.. names.Where(settings.Actions.ContainsKey)];
}
