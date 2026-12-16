namespace FootballGame.Core;

/// <summary>One tile of the pitch, and the player standing on it.</summary>
public sealed class Tile(Hex coord)
{
    public Hex Coord { get; } = coord;
    public Player? Player { get; set; }
}

/// <summary>The goal tiles, at the left and right ends of the pitch.</summary>
public readonly record struct Goals(Hex Left, Hex Right)
{
    /// <summary>The goal on this side: "left" or "right".</summary>
    public Hex this[string side] => side == "left" ? Left : Right;
}

/// <summary>The pitch: tiles, the players standing on them, the ball and the goals.
///
/// This only holds state. The rules for actions are in the Rules folder.</summary>
public sealed class Board
{
    private readonly Dictionary<Hex, Tile> _byCoord;

    /// <summary>Every tile, row by row from the top, left to right. Moves are listed in
    /// this order, and the AI breaks ties by it.</summary>
    public IReadOnlyList<Tile> Tiles { get; }

    public Settings Settings { get; }
    public Goals Goals { get; }

    /// <summary>The tile the ball is on.</summary>
    public Hex Ball { get; set; }

    /// <summary>A pitch of the size in the settings, set up for kick-off.</summary>
    public Board(Settings settings) : this(settings, settings.BoardCols, settings.BoardRows)
    {
    }

    public Board(Settings settings, int cols, int rows)
        : this(settings, HexMath.RectangleCoords(cols, rows, settings.ShiftTop).Select(coord => new Tile(coord)))
    {
        // Each goal is the tile in the middle of the left or right edge
        var middleRow = Tiles.Where(tile => tile.Coord.R == rows / 2).Select(tile => tile.Coord).ToList();
        Goals = new Goals(middleRow[0], middleRow[^1]);
        Reset();
    }

    /// <summary>An empty pitch made of these tiles, to show a replay on.</summary>
    internal Board(Settings settings, IEnumerable<Hex> tiles, Goals goals) : this(settings, tiles.Select(coord => new Tile(coord)))
    {
        Goals = goals;
    }

    private Board(Settings settings, IEnumerable<Tile> tiles)
    {
        Settings = settings;
        Tiles = [.. tiles];
        _byCoord = Tiles.ToDictionary(tile => tile.Coord);
    }

    private Board(Board other)
        : this(other.Settings, other.Tiles.Select(tile => new Tile(tile.Coord) { Player = tile.Player?.Clone() }))
    {
        Goals = other.Goals;
        Ball = other.Ball;
    }

    /// <summary>An independent copy: new tiles and players, same layout and ball.</summary>
    public Board Clone() => new(this);

    /// <summary>Put the players and ball back in their kick-off positions.</summary>
    public void Reset()
    {
        foreach (var tile in Tiles)
            tile.Player = null;
        Ball = Settings.InitialBall;
        PlacePlayers(Settings.InitialSetup);
    }

    /// <summary>Put players on the board where their setup says.</summary>
    public void PlacePlayers(PerTeam<List<PlayerSetup>> setup)
    {
        foreach (var (team, players) in setup.Each())
            foreach (var player in players)
                _byCoord[player.Position].Player = new Player
                {
                    Team = team,
                    Actions = ActionsOf(player),
                    Facing = player.Facing ?? Settings.TeamFacing[team],
                    Role = player.Role ?? PlayerSetup.Outfield,
                    Number = player.Number,
                    Look = player.Look,
                    Shirt = Settings.ShirtsFor(player.Role == PlayerSetup.Goalkeeper)[team],
                };
    }

    /// <summary>Every action of a player in INITIAL_SETUP, in button order: their base
    /// actions, then what's in their slots. A player with an old-style "actions" list
    /// (and no slots) has just that list.</summary>
    private List<string> ActionsOf(PlayerSetup player)
    {
        if (player.Slots == null && player.Actions != null)
            return [.. player.Actions];
        List<string> names = [.. BaseActions(player)];
        foreach (string name in player.Slots ?? [])
            if (!names.Contains(name))
                names.Add(name);
        return names;
    }

    /// <summary>The actions a player always has.</summary>
    private List<string> BaseActions(PlayerSetup player) =>
        player.Role == PlayerSetup.Goalkeeper ? Settings.KeeperBaseActions : Settings.BaseActions;

    // --- Lookup ---

    public bool Contains(Hex coord) => _byCoord.ContainsKey(coord);

    /// <summary>The tile at a coordinate that's on the board.</summary>
    public Tile this[Hex coord] => _byCoord[coord];

    /// <summary>The tile at coord, or null if it's off the board.</summary>
    public Tile? Find(Hex coord) => _byCoord.GetValueOrDefault(coord);

    /// <summary>The player at coord, or null if it's empty or off the board.</summary>
    public Player? PlayerAt(Hex coord) => Find(coord)?.Player;

    /// <summary>True if the player on this tile has the ball.</summary>
    public bool HasPossession(Tile tile) => tile.Player != null && Ball == tile.Coord;

    /// <summary>The goal this team shoots at.</summary>
    public Hex GoalAttackedBy(Team team) => Goals[Settings.AttackingGoal[team]];

    /// <summary>The goal this team defends.</summary>
    public Hex OwnGoal(Team team) => GoalAttackedBy(team.Other());

    /// <summary>True if coord is in this team's box: within KEEPER_BOX_RADIUS of its goal.</summary>
    public bool InBox(Hex coord, Team team) => HexMath.Distance(coord, OwnGoal(team)) <= Settings.KeeperBoxRadius;

    /// <summary>The tile of this team's goalkeeper, or null if it has none.</summary>
    public Tile? KeeperTile(Team team)
    {
        foreach (var tile in Tiles)
            if (tile.Player is { IsKeeper: true } keeper && keeper.Team == team)
                return tile;
        return null;
    }

    /// <summary>"left" or "right" if coord is a goal tile, otherwise null.</summary>
    public string? GoalSide(Hex coord) =>
        coord == Goals.Left ? "left" : coord == Goals.Right ? "right" : null;

    // --- Changes ---

    public static void MovePlayer(Tile from, Tile to)
    {
        to.Player = from.Player;
        from.Player = null;
    }

    /// <summary>Put whoever's on each tile on the other one. Either can be empty.</summary>
    public static void SwapPlayers(Tile one, Tile other) => (one.Player, other.Player) = (other.Player, one.Player);
}
