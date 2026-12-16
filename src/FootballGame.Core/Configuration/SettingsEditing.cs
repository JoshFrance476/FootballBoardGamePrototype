namespace FootballGame.Core;

/// <summary>Changing settings from the menus.</summary>
public static partial class SettingsEditing
{
    /// <summary>What the Polish panel changes. They're only about how a match looks while it's played or watched, so
    /// replays don't store them.</summary>
    public static readonly IReadOnlyList<string> PolishSettings =
        ["BALL_PASS_ANIMATION", "BALL_PASS_SPEED", "BALL_PASS_SPIN",
         "BALL_LOB_ANIMATION", "BALL_LOB_SPEED", "BALL_LOB_HEIGHT",
         "BALL_SHOT_ANIMATION", "BALL_SHOT_SPEED", "BALL_SHOT_HEIGHT", "BALL_SHOT_DELAY", "BALL_SHOT_MISS_DELAY",
         "PLAYER_MOVE_ANIMATION", "PLAYER_MOVE_SPEED",
         "GOAL_HEIGHT", "GOAL_WIDTH", "GOAL_NET_TOP", "GOAL_THICKNESS",
         "CORNER_HEIGHT", "CORNER_THICKNESS", "CORNER_FLAG"];

    /// <summary>The settings the menus and the Polish panel can edit. Only these are saved, and all but
    /// PolishSettings are stored with replays.</summary>
    public static readonly IReadOnlyList<string> Editable =
    [
        "TURNS_PER_TEAM", "CONTROLLERS", "TEAM_SHIRTS", "KEEPER_SHIRTS", "AI_ENGINE", "AI_PLAN_SECONDS", "AI_THINK_SECONDS",
        "AI_MOVE_DELAY", "BOARD_COLS", "BOARD_ROWS", "KEEPER_BOX_RADIUS", "TACKLE_CHANCE",
        "TACKLE_ACTION_CHANCE",
        "START_AP_IN_POSSESSION", "START_AP_OUT_OF_POSSESSION", "TACKLE_AP", "FIRST_POSSESSION_AP",
        "FREE_REPOSITION",
        "INTERCEPT_CHANCE", "LOFTED_MISS_CHANCE", "ACTION_SLOTS", "ACTION_PRESETS",
        "SHIFTED_ROWS",
        "KEEPER_SAVE_CHANCE", "SHOT_CHANCE", "ACTIONS", "BASE_ACTIONS", "KEEPER_BASE_ACTIONS",
        "INITIAL_SETUP", "INITIAL_BALL",
        "DARK_MODE", "FULLSCREEN", "SHOW_GRID",
        "RANKING_TEAMS", "RANKING_TOP_RATING", "RANKING_POINTS_PER_PLACE", "RANKING_WIN_SHARE",
        "RANKING_MIN_WIN", "RANKING_DRAW_SHARE", "RANKING_LOSS_MAX", "RANKING_LOSS_HALF_GAP",
        .. PolishSettings,
    ];
}
