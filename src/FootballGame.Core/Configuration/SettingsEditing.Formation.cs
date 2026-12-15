namespace FootballGame.Core;

// The pitch, the formation, shirt numbers, players' slots and presets: settings.py's edits.
public static partial class SettingsEditing
{
    // --- Pitch geometry ---

    /// <summary>Axial (q, r) to (column, row), the column counted from each row's left end.</summary>
    public static (int Col, int Row) ToOffset(Settings settings, Hex coord) =>
        (coord.Q - HexMath.RowStart(coord.R, settings.ShiftTop), coord.R);

    public static Hex FromOffset(Settings settings, int col, int row) => new(col + HexMath.RowStart(row, settings.ShiftTop), row);

    /// <summary>Tiles in a row: the shifted rows have one fewer, so the pitch is symmetric.</summary>
    public static int RowLength(Settings settings, int row, int? cols = null) =>
        (cols ?? settings.BoardCols) - (HexMath.RowIsShort(row, settings.ShiftTop) ? 1 : 0);

    public static List<Hex> PitchCoords(Settings settings, int? cols = null, int? rows = null) =>
        HexMath.RectangleCoords(cols ?? settings.BoardCols, rows ?? settings.BoardRows, settings.ShiftTop);

    /// <summary>The left and right goals, as the board works them out: the ends of the middle row.</summary>
    public static (Hex Left, Hex Right) Goals(Settings settings, int? cols = null, int? rows = null)
    {
        int middle = (rows ?? settings.BoardRows) / 2;
        var row = PitchCoords(settings, cols, rows).Where(coord => coord.R == middle).Order().ToList();
        return (row[0], row[^1]);
    }

    /// <summary>The goal a team defends: the one it doesn't attack.</summary>
    public static Hex OwnGoal(Settings settings, Team team, int? cols = null, int? rows = null)
    {
        var (left, right) = Goals(settings, cols, rows);
        return settings.AttackingGoal[team] == "right" ? left : right;
    }

    /// <summary>The middle tile of the middle row (the left of the two middle tiles when that row has an even
    /// number).</summary>
    public static Hex CentreSpot(Settings settings, int? cols = null, int? rows = null)
    {
        int row = (rows ?? settings.BoardRows) / 2;
        return FromOffset(settings, HexMath.FloorDiv(RowLength(settings, row, cols) - 1, 2), row);
    }

    /// <summary>The tile in the same place on the other half (left and right swapped).</summary>
    public static Hex Mirror(Settings settings, Hex coord, int? cols = null)
    {
        var (col, row) = ToOffset(settings, coord);
        return FromOffset(settings, RowLength(settings, row, cols) - 1 - col, row);
    }

    /// <summary>coord if it's on the board and free, else the closest tile that is (and passes allowed, if
    /// given). Null if there's no such tile.</summary>
    public static Hex? NearestFree(Settings settings, Hex coord, ISet<Hex> taken, int? cols = null, int? rows = null,
                                   Func<Hex, bool>? allowed = null)
    {
        var board = PitchCoords(settings, cols, rows).ToHashSet();
        if (!board.Contains(coord))
        {
            var from = coord;
            coord = board.MinBy(tile => (HexMath.Distance(tile, from), tile));
        }
        // Outward a ring at a time, neighbours in sorted order, as Python's breadth-first search goes
        var seen = new HashSet<Hex> { coord };
        var queue = new Queue<Hex>([coord]);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!taken.Contains(current) && (allowed == null || allowed(current)))
                return current;
            foreach (var next in HexMath.Neighbours(current).Order())
                if (board.Contains(next) && seen.Add(next))
                    queue.Enqueue(next);
        }
        return null;   // the board is full
    }

    /// <summary>Every player in INITIAL_SETUP with their team, home first.</summary>
    public static List<(Team Team, PlayerSetup Player)> AllPlayers(Settings settings) =>
        [.. settings.InitialSetup.Each().SelectMany(team => team.Value.Select(player => (team.Team, player)))];

    private static bool IsKeeper(PlayerSetup player) => player.Role == PlayerSetup.Goalkeeper;

    // --- Pitch and formation edits ---

    /// <summary>Scale an index about the middle, rounding halves towards the middle so mirror-image positions
    /// stay mirror images.</summary>
    public static int Stretch(int index, int oldCount, int newCount)
    {
        double oldMiddle = (oldCount - 1) / 2.0, newMiddle = (newCount - 1) / 2.0;
        double x = newMiddle + (index - oldMiddle) * (newCount - 1) / Math.Max(oldCount - 1, 1);
        if (x - Math.Floor(x) == 0.5)
            x = x > newMiddle ? Math.Floor(x) : Math.Ceiling(x);
        return (int)Math.Min(Math.Max(Math.Round(x, MidpointRounding.ToEven), 0), newCount - 1);
    }

    /// <summary>Switch which rows are shifted ("top" or "second"), moving each player to the matching place in
    /// their row (keepers to their goal, the ball to the centre spot), so the formation keeps its shape and
    /// stays symmetric.</summary>
    public static void SetShiftedRows(Settings settings, string value)
    {
        if (value == settings.ShiftedRows)
            return;
        var old = AllPlayers(settings).Select(each =>
            (each.Team, each.Player, Offset: ToOffset(settings, each.Player.Position),
             Length: RowLength(settings, each.Player.Position.R))).ToList();
        settings.ShiftedRows = value;
        var taken = new HashSet<Hex>();
        foreach (var (team, player, _, _) in old)
            if (IsKeeper(player))
                Place(player, NearestFree(settings, OwnGoal(settings, team), taken));
        foreach (var (_, player, (col, row), length) in old)
            if (!IsKeeper(player))
                Place(player, NearestFree(settings, FromOffset(settings, Stretch(col, length, RowLength(settings, row)), row), taken));
        settings.InitialBall = CentreSpot(settings);
        settings.Changed();

        void Place(PlayerSetup player, Hex? coord)
        {
            player.Position = coord!.Value;
            taken.Add(player.Position);
        }
    }

    /// <summary>Change the pitch size, stretching the starting positions to fit. Keepers go to their goal tile
    /// and the ball to the centre spot.</summary>
    public static void ResizePitch(Settings settings, int cols, int rows)
    {
        int oldCols = settings.BoardCols, oldRows = settings.BoardRows;

        Hex Scale(Hex coord)
        {
            var (col, row) = ToOffset(settings, coord);
            int newRow = Stretch(row, oldRows, rows);
            int newCol = Stretch(col, RowLength(settings, row, oldCols), RowLength(settings, newRow, cols));
            return FromOffset(settings, newCol, newRow);
        }

        var taken = new HashSet<Hex>();
        foreach (var (team, player) in AllPlayers(settings).Where(each => IsKeeper(each.Player)))
        {
            player.Position = NearestFree(settings, OwnGoal(settings, team, cols, rows), taken, cols, rows)!.Value;
            taken.Add(player.Position);
        }
        foreach (var (_, player) in AllPlayers(settings).Where(each => !IsKeeper(each.Player)))
        {
            player.Position = NearestFree(settings, Scale(player.Position), taken, cols, rows)!.Value;
            taken.Add(player.Position);
        }
        (settings.BoardCols, settings.BoardRows) = (cols, rows);
        settings.InitialBall = CentreSpot(settings, cols, rows);
        settings.Changed();
    }

    /// <summary>Make Away's formation a mirror image of Home's: the same actions and roles, but each Away
    /// player gets a random look of their own.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="fillLook">Picks a random look for a player (settings.fill_look).</param>
    public static void MirrorHomeToAway(Settings settings, Action<PlayerSetup> fillLook)
    {
        var away = new List<PlayerSetup>();
        foreach (var player in settings.InitialSetup.Home)
        {
            var copy = new PlayerSetup
            {
                Number = player.Number,
                Slots = player.Slots == null ? null : [.. player.Slots],     // their own copies
                Actions = player.Actions == null ? null : [.. player.Actions],
                Position = Mirror(settings, player.Position),
                Role = player.Role,
                Facing = player.Facing == null ? null : player.Facing == Facing.Right ? Facing.Left : Facing.Right,
                Look = null,                                                  // not Home's twins
                Other = player.Other == null ? null : new(player.Other),
            };
            fillLook(copy);
            away.Add(copy);
        }
        settings.InitialSetup.Away = away;
        settings.Changed();
    }

    /// <summary>The player starting on coord, or null.</summary>
    public static (Team Team, PlayerSetup Player)? PlayerAt(Settings settings, Hex coord)
    {
        foreach (var each in AllPlayers(settings))
            if (each.Player.Position == coord)
                return each;
        return null;
    }

    /// <summary>True if coord is wholly in a team's own half. A tile the halfway line runs through counts as on
    /// it, so it isn't.</summary>
    public static bool InOwnHalf(Settings settings, Team team, Hex coord)
    {
        var xs = PitchCoords(settings).Select(tile => HexMath.ToPixel(tile, 1).X).ToList();
        double middle = (xs.Min() + xs.Max()) / 2;
        double x = HexMath.ToPixel(coord, 1).X;
        if (settings.TeamFacing[team] == Facing.Right)       // attacking right: their half is the left
            return x < middle - 1e-6;
        return x > middle + 1e-6;
    }

    /// <summary>Add an outfield player on the free tile nearest the middle of a team's half (with ownHalf,
    /// never on or past the halfway line). Null if there's no room.</summary>
    public static PlayerSetup? AddPlayer(Settings settings, Team team, Action<PlayerSetup> fillLook, Random random,
                                         bool ownHalf = false)
    {
        var goal = OwnGoal(settings, team);
        var spot = CentreSpot(settings);
        var middle = new Hex(HexMath.FloorDiv(goal.Q + spot.Q, 2), spot.R);
        var taken = AllPlayers(settings).Select(each => each.Player.Position).ToHashSet();
        Func<Hex, bool>? allowed = ownHalf ? coord => InOwnHalf(settings, team, coord) : null;
        var coord = NearestFree(settings, middle, taken, allowed: allowed);
        if (coord == null)
            return null;
        var player = new PlayerSetup { Slots = [], Position = coord.Value, Number = FreeNumber(settings, team, random) };
        fillLook(player);
        settings.InitialSetup[team].Add(player);
        settings.Changed();
        return player;
    }

    public static void RemovePlayer(Settings settings, PlayerSetup player)
    {
        foreach (var (_, players) in settings.InitialSetup.Each())
            players.RemoveAll(each => ReferenceEquals(each, player));
        settings.Changed();
    }

    /// <summary>Make a player their team's goalkeeper (any other keeper becomes outfield), or an outfield
    /// player. Their base actions change with it; their slots stay.</summary>
    public static void SetKeeper(Settings settings, Team team, PlayerSetup player, bool keeper)
    {
        if (keeper)
        {
            foreach (var other in settings.InitialSetup[team])
                if (IsKeeper(other))
                    other.Role = null;
            player.Role = PlayerSetup.Goalkeeper;
        }
        else
            player.Role = null;
        settings.Changed();
    }

    // --- Shirt numbers ---

    public static bool ValidNumber(int? number) => number is >= 1 and <= 99;

    /// <summary>A random shirt number nobody in the team has yet (null if all 99 are taken).</summary>
    public static int? FreeNumber(Settings settings, Team team, Random random)
    {
        var used = settings.InitialSetup[team].Select(player => player.Number).ToHashSet();
        var free = Enumerable.Range(1, 99).Where(number => !used.Contains(number)).ToList();
        return free.Count > 0 ? free[random.Next(free.Count)] : null;
    }

    /// <summary>Give every player without a valid shirt number (or with a teammate's) a random free one.
    /// These count as unsaved changes until Save.</summary>
    public static void AssignNumbers(Settings settings, Random random)
    {
        foreach (var (team, players) in settings.InitialSetup.Each())
        {
            var seen = new HashSet<int>();
            foreach (var player in players)
                if (!(ValidNumber(player.Number) && seen.Add(player.Number!.Value)))
                    player.Number = null;
            foreach (var player in players)
                player.Number ??= FreeNumber(settings, team, random);
        }
    }

    /// <summary>Give a player this shirt number. A teammate who had it gets the player's old one.</summary>
    public static void SetNumber(Settings settings, Team team, PlayerSetup player, int number)
    {
        if (!ValidNumber(number))
            throw new ArgumentException("Shirt numbers go from 1 to 99");
        foreach (var other in settings.InitialSetup[team])
            if (!ReferenceEquals(other, player) && other.Number == number)
                other.Number = player.Number;
        player.Number = number;
        settings.Changed();
    }

    // --- One player's action slots ---

    /// <summary>The actions a player always has: KEEPER_BASE_ACTIONS for a goalkeeper, BASE_ACTIONS for anyone
    /// else.</summary>
    public static List<string> BaseActions(Settings settings, PlayerSetup player) =>
        IsKeeper(player) ? settings.KeeperBaseActions : settings.BaseActions;

    /// <summary>The player's slots (made, empty, if they have none yet: an old-style player with an actions
    /// list switches to base actions and slots).</summary>
    public static List<string> Slots(PlayerSetup player)
    {
        if (player.Slots == null)
        {
            player.Actions = null;
            player.Slots = [];
        }
        return player.Slots;
    }

    /// <summary>Fill the player's slots with names, in order: no repeats, nothing that's already one of their
    /// base actions, at most ACTION_SLOTS. The list itself is kept, in case it's shared.</summary>
    public static void SetSlots(Settings settings, PlayerSetup player, IEnumerable<string> names)
    {
        var baseActions = BaseActions(settings, player);
        var packed = new List<string>();
        foreach (var name in names)
            if (settings.Actions.ContainsKey(name) && !baseActions.Contains(name) && !packed.Contains(name))
                packed.Add(name);
        var slots = Slots(player);
        slots.Clear();
        slots.AddRange(packed.Take(settings.ActionSlots));
        settings.Changed();
    }

    /// <summary>Change how many slots every player has. Anyone with more is trimmed.</summary>
    public static void SetActionSlots(Settings settings, int count)
    {
        settings.ActionSlots = count;
        foreach (var (_, player) in AllPlayers(settings))
            if ((player.Slots?.Count ?? 0) > count)
                SetSlots(settings, player, [.. player.Slots!]);
        settings.Changed();
    }

    /// <summary>Give the player's slots to their teammates of the same kind: outfield players to the other
    /// outfield players, a keeper to any other keeper.</summary>
    public static void CopySlotsToTeammates(Settings settings, Team team, PlayerSetup player)
    {
        bool keeper = IsKeeper(player);
        foreach (var other in settings.InitialSetup[team])
            if (!ReferenceEquals(other, player) && IsKeeper(other) == keeper)
                SetSlots(settings, other, [.. Slots(player)]);
        settings.Changed();
    }

    /// <summary>The player on the other team who matches this one: the one on the mirror image of their
    /// starting tile, or else the one in the same place in the team's list. Null if there isn't one.</summary>
    public static (Team Team, PlayerSetup Player)? MatchingPlayer(Settings settings, Team team, PlayerSetup player)
    {
        var other = team == Team.Home ? Team.Away : Team.Home;
        var target = Mirror(settings, player.Position);
        foreach (var candidate in settings.InitialSetup[other])
            if (candidate.Position == target)
                return (other, candidate);
        int index = settings.InitialSetup[team].FindIndex(each => ReferenceEquals(each, player));
        var players = settings.InitialSetup[other];
        return index < players.Count ? (other, players[index]) : null;
    }

    /// <summary>Copy the player's slots to the matching player on the other team. Returns that player, or null
    /// if there's no match.</summary>
    public static (Team Team, PlayerSetup Player)? MirrorSlots(Settings settings, Team team, PlayerSetup player)
    {
        var match = MatchingPlayer(settings, team, player);
        if (match != null)
            SetSlots(settings, match.Value.Player, [.. Slots(player)]);
        return match;
    }

    // --- Action presets: named lists of slot actions to give players ---

    /// <summary>Why a name can't be used for a preset (ignore: a preset being renamed), or null.</summary>
    public static string? PresetNameError(Settings settings, string name, string? ignore = null)
    {
        if (name == "")
            return "A preset needs a name";
        if (name != ignore && settings.ActionPresets.ContainsKey(name))
            return $"There's already a preset called {PythonText.Repr(name)}";
        return null;
    }

    /// <summary>Save a player's slot actions as a new preset. Returns an error message or null.</summary>
    public static string? SavePreset(Settings settings, string name, PlayerSetup player)
    {
        name = name.Trim();
        var error = PresetNameError(settings, name);
        if (error != null)
            return error;
        settings.ActionPresets[name] = [.. Slots(player)];
        settings.Changed();
        return null;
    }

    public static void OverwritePreset(Settings settings, string name, PlayerSetup player)
    {
        settings.ActionPresets[name] = [.. Slots(player)];
        settings.Changed();
    }

    /// <summary>Rename a preset, keeping its place in the list. Returns an error message or null.</summary>
    public static string? RenamePreset(Settings settings, string old, string name)
    {
        name = name.Trim();
        var error = PresetNameError(settings, name, ignore: old);
        if (error != null)
            return error;
        var renamed = new OrderedDictionary<string, List<string>>();
        foreach (var (each, names) in settings.ActionPresets)
            renamed[each == old ? name : each] = names;
        settings.ActionPresets = renamed;
        settings.Changed();
        return null;
    }

    public static void DeletePreset(Settings settings, string name)
    {
        settings.ActionPresets.Remove(name);
        settings.Changed();
    }

    /// <summary>Fill a player's slots from a preset (a copy). Returns the preset's actions that didn't go in:
    /// the player's base actions, or ones past ACTION_SLOTS.</summary>
    public static List<string> ApplyPreset(Settings settings, PlayerSetup player, string name)
    {
        List<string> wanted = [.. settings.ActionPresets[name]];
        SetSlots(settings, player, wanted);
        return [.. wanted.Where(each => !Slots(player).Contains(each))];
    }
}
