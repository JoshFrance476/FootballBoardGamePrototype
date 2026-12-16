namespace FootballGame.Core;

/// <summary>Checks that the settings make sense: actions that can work, players on their
/// own tiles, chances from 0 to 1... The same checks as validate_config() in the Python
/// game's actions.py, in the same order, so the same problem is reported first.
///
/// Checks on the kind of value (a number, a colour, true or false) aren't here:
/// <see cref="SettingsFile"/> makes those when it reads the file.</summary>
public static class SettingsValidation
{
    /// <summary>Throws SettingsException with a clear message if something's wrong.
    /// Returns notes about things that are allowed but probably not meant.</summary>
    public static List<string> Validate(Settings settings)
    {
        var notes = new List<string>();
        CheckActions(settings, notes);
        CheckDisplay(settings);
        CheckChances(settings);
        CheckTurnsAndRanking(settings);
        CheckTeams(settings);
        CheckPlayers(settings);
        CheckPositions(settings);
        CheckActionLists(settings, notes);
        return notes;
    }

    private static void CheckActions(Settings settings, List<string> notes)
    {
        foreach (var (name, action) in settings.Actions)
        {
            string where = $"ACTIONS[\"{name}\"]";

            if (action.Unknown is { Count: > 0 } unknown)
            {
                // Actions the game used to have, which need more explaining
                if (unknown.ContainsKey("rotate"))
                    throw Wrong($"{where} has \"rotate\", but players now only face left or right: " +
                                "use \"turn\": true to flip them round.");
                if (unknown.ContainsKey("shield"))
                    throw Wrong($"{where} has \"shield\", but shielding has been taken out of the game. Remove the " +
                                "action (or its \"shield\" key), and take it out of any player's slots and presets.");
                throw Wrong($"{where} has unknown keys {Sorted(unknown.Keys)}; allowed: {Sorted(ActionDefinition.Keys)}");
            }

            if (action.Cost is < 0 or > Settings.MaxActionPoints)
                throw Wrong($"{where}[\"cost\"] must be a whole number from 0 to {Settings.MaxActionPoints}");

            foreach (string requirement in action.Requires ?? [])
                if (!ActionDefinition.Requirements.Contains(requirement))
                    throw Wrong($"{where} requires unknown \"{requirement}\"; known: {Sorted(ActionDefinition.Requirements)}");

            if (action.Ball is { WithPlayer: true } && action.Self == null)
                throw Wrong($"{where} has \"ball\": \"with_player\" but no \"self\" for the player to move to");
            if (action.Self is { WithPlayer: true } or { List.Count: 0 })
                throw Wrong($"{where}[\"self\"] must be an offset like [1, 0] or a list of them like [[1, 0], [0, 1]]");

            if (action.Self is { IsChoice: true } && action.Ball is { IsChoice: true })
            {
                if (action.Self.SameAs(action.Ball))
                    throw Wrong($"{where} gives \"self\" and \"ball\" the same list, which would be two separate " +
                                "choices. For the ball to go wherever the player goes, use \"ball\": \"with_player\".");
                throw Wrong($"{where} offers more than one choice (self, ball); only one of a \"self\" list or a " +
                            "\"ball\" list is allowed");
            }
            if (action.Turn == true && action.FaceMovement == true)
                throw Wrong($"{where} has both \"turn\" and \"face_movement\"; pick one");
            if (action.Shove == true)
            {
                // Even "shoot": false counts: it's there by mistake
                var mixed = new List<string>();
                if (action.Self != null) mixed.Add("self");
                if (action.Ball != null) mixed.Add("ball");
                if (action.Shoot != null) mixed.Add("shoot");
                if (action.Lofted != null) mixed.Add("lofted");
                if (action.Tackle != null) mixed.Add("tackle");
                if (mixed.Count > 0)
                    throw Wrong($"{where} shoves, so it can't also have {string.Join(", ", mixed)}: the shove decides " +
                                "where the player goes (it can turn or face the way it moved)");
            }

            if (action.Tackle == true)
            {
                if (action.Self == null)
                    throw Wrong($"{where} tackles, so it needs a \"self\": the tiles the player can move to");
                if (action.Ball != null || action.Shoot == true || action.Lofted == true)
                    throw Wrong($"{where} tackles, so it can't also have ball, shoot or lofted: the player hasn't " +
                                "got the ball until the tackle's won");
            }

            if (action.Tags is { } tags)
            {
                var unknownTags = tags.Where(tag => !ActionDefinition.AllTags.Contains(tag)).ToList();
                if (unknownTags.Count > 0)
                    throw Wrong($"{where}[\"tags\"] has unknown tags {string.Join(", ", unknownTags)}; " +
                                $"known: {string.Join(", ", ActionDefinition.AllTags)}");
                if (HasRepeats(tags))
                    throw Wrong($"{where}[\"tags\"] names a tag more than once");
            }

            if (action.Ball is { IsChoice: true, List.Count: 0 })
                notes.Add($"Note: {where} has no \"ball\" locations yet, so it can't be used.");
            else if (action.Self == null && action.Ball == null && action.Turn != true && action.Shoot != true
                     && action.Shove != true)
                throw Wrong($"{where} doesn't do anything: give it one of self, ball, turn, shoot, shove");
        }
    }

    private static void CheckDisplay(Settings settings)
    {
        foreach (var (name, chances) in TackleChances(settings))
            if (!SameNames(chances.Keys, ["front", "behind"]))
                throw Wrong($"{name} needs exactly the keys front, behind");
        if (settings.AiProgressStop < 1)
            throw Wrong("AI_PROGRESS_STOP must be null or a whole number, 1 or more");
        foreach (var (name, scale) in new[] { ("MATCH_UI_SCALE", settings.MatchUiScale),
                                              ("MATCH_UI_MIN_SCALE", settings.MatchUiMinScale) })
            if (scale is not (>= 0.5 and <= 4))
                throw Wrong($"{name} must be a number from 0.5 to 4");
        foreach (var (name, speed) in new[] { ("BALL_PASS_SPEED", settings.BallPassSpeed), ("BALL_LOB_SPEED", settings.BallLobSpeed),
                                              ("BALL_SHOT_SPEED", settings.BallShotSpeed), ("PLAYER_MOVE_SPEED", settings.PlayerMoveSpeed) })
            if (speed is not (> 0 and <= 1000))
                throw Wrong($"{name} must be a number above 0, up to 1000");
        foreach (var (name, height) in new[] { ("BALL_LOB_HEIGHT", settings.BallLobHeight), ("BALL_SHOT_HEIGHT", settings.BallShotHeight) })
            if (height is not (>= 0 and <= 200))
                throw Wrong($"{name} must be a number from 0 to 200");
        foreach (var (name, delay) in new[] { ("BALL_SHOT_DELAY", settings.BallShotDelay), ("BALL_SHOT_MISS_DELAY", settings.BallShotMissDelay) })
            if (delay is not (>= 0 and <= 60))
                throw Wrong($"{name} must be a number of seconds from 0 to 60");
        if (settings.BallPassSpin is not (>= 0 and <= 100))
            throw Wrong("BALL_PASS_SPIN must be a number from 0 to 100");
        foreach (var (name, size) in new[] { ("GOAL_HEIGHT", settings.GoalHeight), ("GOAL_WIDTH", settings.GoalWidth),
                                             ("GOAL_THICKNESS", settings.GoalThickness), ("CORNER_HEIGHT", settings.CornerHeight),
                                             ("CORNER_THICKNESS", settings.CornerThickness) })
            if (size is not (> 0 and <= 200))
                throw Wrong($"{name} must be a number above 0, up to 200");
        if (settings.GoalNetTop is not (>= 0 and <= 200))
            throw Wrong("GOAL_NET_TOP must be a number from 0 to 200");
        if (settings.CornerFlag is not (>= 0 and <= 200))
            throw Wrong("CORNER_FLAG must be a number from 0 to 200");
        foreach (string name in settings.DarkModeColours.Keys)
            if (!SettingsFile.IsColour(name))
                throw Wrong($"DARK_MODE_COLOURS: there's no colour called {name} in the settings");
        // Not in validate_config: Python stops with an error when it draws the goals
        if (!SameNames(settings.GoalColours.Keys, ["left", "right"]))
            throw Wrong("GOAL_COLOURS needs exactly the keys left, right");
    }

    private static (string Name, OrderedDictionary<string, double> Chances)[] TackleChances(Settings settings) =>
        [("TACKLE_CHANCE", settings.TackleChance), ("TACKLE_ACTION_CHANCE", settings.TackleActionChance)];

    private static void CheckChances(Settings settings)
    {
        foreach (var (name, chances) in TackleChances(settings))
            foreach (var (side, chance) in chances)
                if (!IsChance(chance))
                    throw Wrong($"{name}[\"{side}\"] must be a chance from 0 to 1");
        foreach (var (distance, chance) in settings.ShotChance)
            if (!IsChance(chance))
                throw Wrong($"SHOT_CHANCE[\"{distance}\"] must be a chance from 0 to 1");
        if (!IsChance(settings.InterceptChance))
            throw Wrong("INTERCEPT_CHANCE must be a chance from 0 to 1");
        if (!IsChance(settings.LoftedMissChance))
            throw Wrong("LOFTED_MISS_CHANCE must be a chance from 0 to 1");
        foreach (var (tag, colour) in settings.TagColours)
            if (colour.Alpha != null)
                throw Wrong($"TAG_COLOURS[\"{tag}\"] must be a colour like [255, 220, 120]");
    }

    private static void CheckTurnsAndRanking(Settings settings)
    {
        foreach (var (name, points) in new[]
                 {
                     ("START_AP_IN_POSSESSION", settings.StartApInPossession),
                     ("START_AP_OUT_OF_POSSESSION", settings.StartApOutOfPossession),
                     ("TACKLE_AP", settings.TackleAp),
                     ("FIRST_POSSESSION_AP", settings.FirstPossessionAp),
                 })
            if (points is < 0 or > Settings.MaxActionPoints)
                throw Wrong($"{name} must be a whole number from 0 to {Settings.MaxActionPoints}");
        if (!Settings.FreeRepositionChoices.Contains(settings.FreeReposition))
            throw Wrong($"FREE_REPOSITION must be one of {string.Join(", ", Settings.FreeRepositionChoices.Select(each => $"\"{each}\""))}");
        if (settings.RankingTeams is < 1 or > 100)
            throw Wrong("RANKING_TEAMS must be a whole number from 1 to 100");
        foreach (var (name, value) in new[]
                 {
                     ("RANKING_TOP_RATING", settings.RankingTopRating),
                     ("RANKING_POINTS_PER_PLACE", settings.RankingPointsPerPlace),
                     ("RANKING_MIN_WIN", settings.RankingMinWin),
                     ("RANKING_WIN_SHARE", settings.RankingWinShare),
                     ("RANKING_DRAW_SHARE", settings.RankingDrawShare),
                     ("RANKING_LOSS_MAX", settings.RankingLossMax),
                     ("RANKING_LOSS_HALF_GAP", settings.RankingLossHalfGap),
                 })
            if (value < 0)
                throw Wrong($"{name} must be a number, 0 or more");
        if (settings.RankingPointsPerPlace <= 0)
            throw Wrong("RANKING_POINTS_PER_PLACE must be more than 0");
        if (settings.TurnsPerTeam < 0)
            throw Wrong("TURNS_PER_TEAM must be a whole number (0 = no limit)");
    }

    private static void CheckTeams(Settings settings)
    {
        if (settings.AiEngine is not ("planner" or "mcts"))
            throw Wrong("AI_ENGINE must be \"planner\" or \"mcts\"");
        foreach (var (team, controller) in settings.Controllers.Each())
            if (controller is not ("human" or "ai"))
                throw Wrong($"CONTROLLERS[{Key(team)}] must be \"human\" or \"ai\"");
        foreach (var (name, shirts) in new[] { ("TEAM_SHIRTS", settings.TeamShirts), ("KEEPER_SHIRTS", settings.KeeperShirts) })
            if (shirts.Home == "" || shirts.Away == "")
                throw Wrong($"{name} must give each team a shirt's name, e.g. {{\"home\": \"shirt1\", \"away\": \"shirt2\"}}");
        if (settings.AiChaseBoost.Any(item => item.Key is not ("behind" or "level" or "ahead") || item.Value <= -1))
            throw Wrong("AI_CHASE_BOOST must look like {\"behind\": 0.75, \"level\": 0.25, \"ahead\": 0.0}, each above -1");

        var missing = SettingsDefaults.RequiredAiWeights.Except(settings.AiWeights.Keys).ToList();
        var unknown = settings.AiWeights.Keys.Except(SettingsDefaults.RequiredAiWeights)
            .Except(SettingsDefaults.AiWeights.Keys).ToList();
        if (missing.Count > 0 || unknown.Count > 0)
            throw Wrong($"AI_WEIGHTS needs the keys {Sorted(SettingsDefaults.RequiredAiWeights)}, " +
                        $"and can also have {Sorted(SettingsDefaults.AiWeights.Keys)}" +
                        (missing.Count > 0 ? $" (missing {Sorted(missing)})" : "") +
                        (unknown.Count > 0 ? $" (unknown {Sorted(unknown)})" : ""));

        // Not in validate_config: Python stops with an error when the match starts
        foreach (var (team, side) in settings.AttackingGoal.Each())
            if (side is not ("left" or "right"))
                throw Wrong($"ATTACKING_GOAL[{Key(team)}] must be \"left\" or \"right\"");

        foreach (var (team, facing) in settings.TeamFacing.Each())
            if (!IsFacing(facing))
                throw Wrong($"TEAM_FACING[{Key(team)}] must be {Facing.Right} (right) or {Facing.Left} (left)");
        foreach (var (_, players) in settings.InitialSetup.Each())
            foreach (var player in players)
                if (player.Facing is { } facing && !IsFacing(facing))
                    throw Wrong($"A player at {player.Position} has facing {facing}; " +
                                $"it must be {Facing.Right} (right) or {Facing.Left} (left)");
    }

    private static void CheckPlayers(Settings settings)
    {
        foreach (var (team, players) in settings.InitialSetup.Each())
        {
            string name = settings.TeamNames[team];
            if (players.Count == 0)
                throw Wrong($"{name} has no players");
            foreach (var player in players)
                if (player.Role is not (null or PlayerSetup.Outfield or PlayerSetup.Goalkeeper))
                    throw Wrong($"Unknown role \"{player.Role}\": use \"outfield\" or \"goalkeeper\"");
            if (players.Count(player => player.Role == PlayerSetup.Goalkeeper) > 1)
                throw Wrong($"{name} has more than one goalkeeper");

            var numbers = players.Where(player => player.Number != null).Select(player => player.Number!.Value).ToList();
            foreach (int number in numbers)
                if (number is < 1 or > 99)
                    throw Wrong($"{name} has a player with shirt number {number}: numbers go from 1 to 99");
            var repeated = numbers.Where(number => numbers.Count(other => other == number) > 1).ToList();
            if (repeated.Count > 0)
                throw Wrong($"{name} has more than one player with number {repeated.Min()}: each needs their own");
        }
        foreach (var (distance, chance) in settings.KeeperSaveChance)
            if (!IsChance(chance))
                throw Wrong($"KEEPER_SAVE_CHANCE[\"{distance}\"] must map a distance to a chance from 0 to 1");
    }

    private static void CheckPositions(Settings settings)
    {
        if (settings.ShiftedRows is not ("top" or "second"))
            throw Wrong("SHIFTED_ROWS must be \"top\" or \"second\"");
        var board = HexMath.RectangleCoords(settings.BoardCols, settings.BoardRows, settings.ShiftTop).ToHashSet();
        var taken = new Dictionary<Hex, Team>();
        foreach (var (team, players) in settings.InitialSetup.Each())
            foreach (var player in players)
            {
                var position = player.Position;
                if (!board.Contains(position))
                    throw Wrong($"Starting position {position} is off the " +
                                $"{settings.BoardCols} x {settings.BoardRows} board");
                if (!taken.TryAdd(position, team))
                    throw Wrong($"Two players start on {position} ({settings.TeamNames[taken[position]]} and " +
                                $"{settings.TeamNames[team]}): every player needs their own tile");
            }
        if (!board.Contains(settings.InitialBall))
            throw Wrong($"INITIAL_BALL {settings.InitialBall} is off the board");
    }

    /// <summary>Every list of action names: base actions, presets and players' slots.</summary>
    private static void CheckActionLists(Settings settings, List<string> notes)
    {
        int slots = settings.ActionSlots;
        if (slots is < 0 or > 20)
            throw Wrong("ACTION_SLOTS must be a whole number from 0 to 20");

        CheckKnown(settings, "BASE_ACTIONS", settings.BaseActions);
        CheckKnown(settings, "KEEPER_BASE_ACTIONS", settings.KeeperBaseActions);

        foreach (var (preset, names) in settings.ActionPresets)
        {
            if (string.IsNullOrWhiteSpace(preset))
                throw Wrong("ACTION_PRESETS has a preset without a name");
            string where = $"The \"{preset}\" preset in ACTION_PRESETS";
            CheckKnown(settings, where, names);
            if (HasRepeats(names))
                throw Wrong($"{where} has the same action twice");
            if (names.Count > slots)
                notes.Add($"Note: the \"{preset}\" preset has {names.Count} actions, more than ACTION_SLOTS " +
                          $"({slots}); players given it get the first {slots}");
        }

        bool oldStyle = false;
        foreach (var (team, players) in settings.InitialSetup.Each())
            foreach (var player in players)
            {
                string where = $"The {settings.TeamNames[team]} player starting at {player.Position}";
                if (player.Slots == null && player.Actions != null)
                {
                    oldStyle = true;
                    CheckKnown(settings, where, player.Actions);
                    continue;
                }
                var names = player.Slots ?? [];
                if (names.Count > slots)
                    throw Wrong($"{where} has {names.Count} actions in their slots, more than ACTION_SLOTS ({slots})");
                if (HasRepeats(names))
                    throw Wrong($"{where} has the same action in two slots");
                CheckKnown(settings, where, names);
            }
        if (oldStyle)
            notes.Add("Note: some players in INITIAL_SETUP have an old-style \"actions\" list; they keep those " +
                      "actions. Give them \"slots\" (Formation > Actions...) to use base actions + slots.");
    }

    // --- Helpers ---

    private static void CheckKnown(Settings settings, string where, List<string> names)
    {
        foreach (string name in names)
            if (!settings.Actions.ContainsKey(name))
                throw Wrong($"{where} has \"{name}\", which isn't in ACTIONS");
    }

    private static SettingsException Wrong(string message) => new(message);

    private static bool IsChance(double value) => value is >= 0 and <= 1;

    private static bool IsFacing(int value) => value is Facing.Right or Facing.Left;

    private static bool HasRepeats(List<string> names) => names.Distinct().Count() != names.Count;

    private static bool SameNames(IEnumerable<string> names, string[] wanted) => names.ToHashSet().SetEquals(wanted);

    private static string Key(Team team) => team == Team.Home ? "\"home\"" : "\"away\"";

    private static string Sorted(IEnumerable<string> names) =>
        string.Join(", ", names.Order(StringComparer.Ordinal));
}
