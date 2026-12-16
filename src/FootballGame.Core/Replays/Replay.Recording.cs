using System.Globalization;

namespace FootballGame.Core;

/// <summary>Making a replay from a match.</summary>
public sealed partial class Replay
{
    /// <summary>The replay for a finished match. The game must have been recording.</summary>
    /// <param name="game">The match.</param>
    /// <param name="controllers">"human" or "ai" for each team.</param>
    /// <param name="ranked">The ranked opponent's name, if it was a ranked match.</param>
    /// <param name="now">When it's saved. Null = now.</param>
    public static Replay Of(Game game, PerTeam<string> controllers, string? ranked = null, DateTime? now = null) => new()
    {
        Saved = (now ?? DateTime.Now).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
        Teams = new() { Home = game.Settings.TeamNames.Home, Away = game.Settings.TeamNames.Away },
        Controllers = new() { Home = controllers.Home, Away = controllers.Away },
        Ranked = ranked,
        Pitch = PitchOf(game),
        Kits = KitsOf(game),
        Settings = SettingsText.Editable(game.Settings),
        Frames = FramesOf(game),
    };

    /// <summary>A match still being played, for rewinding it: its frames are the game's own list, so it
    /// stays up to date.</summary>
    public static Replay OfLiveMatch(Game game) => new()
    {
        Teams = new() { Home = game.Settings.TeamNames.Home, Away = game.Settings.TeamNames.Away },
        Pitch = PitchOf(game),
        Kits = KitsOf(game),
        Frames = FramesOf(game),
    };

    private static List<ReplayFrame> FramesOf(Game game) =>
        game.Frames ?? throw new InvalidOperationException("The game wasn't recording (see Game.StartRecording)");

    private static ReplayPitch PitchOf(Game game) => new()
    {
        Cols = game.Settings.BoardCols,
        Rows = game.Settings.BoardRows,
        ShiftedRows = game.Settings.ShiftedRows,
        BoxRadius = game.Settings.KeeperBoxRadius,
        Tiles = [.. game.Board.Tiles.Select(tile => tile.Coord).Order()],
        Goals = game.Board.Goals,
        TurnLimit = game.TurnLimit,
    };

    private static ReplayKits KitsOf(Game game)
    {
        var looks = new List<ReplayLook>();
        foreach (var tile in game.Board.Tiles)
            if (tile.Player is { Look: { } look, Number: { } number } player
                && (look.Base ?? look.Head ?? look.Features ?? look.Hair) != null)
                looks.Add(new(player.Team, number, look));
        static PerTeam<string> Copy(PerTeam<string> shirts) => new() { Home = shirts.Home, Away = shirts.Away };
        return new()
        {
            Shirts = Copy(game.Settings.TeamShirts),
            KeeperShirts = Copy(game.Settings.KeeperShirts),
            Looks = looks,
        };
    }

    /// <summary>What a frame stores about the position.</summary>
    internal static ReplayState StateOf(Game game)
    {
        var players = new List<ReplayPlayer>();
        foreach (var tile in game.Board.Tiles)
            if (tile.Player is { } player)
                players.Add(new(tile.Coord, player.Team, player.Facing, player.Role, player.Number));
        return new()
        {
            Players = players,
            Ball = game.Board.Ball,
            Score = game.Score,
            Team = game.ActiveTeam,
            Turn = game.TurnNumber,
            Actions = game.ActionPoints,
            Over = game.Over,
        };
    }

    /// <summary>Note a moment to come back to.</summary>
    public void AddTimestamp(int index, string note)
    {
        // In order, after any others on the same frame
        int at = Timestamps.FindIndex(mark => mark.Frame > index);
        Timestamps.Insert(at < 0 ? Timestamps.Count : at, new() { Frame = index, Turn = TurnAt(index), Note = note });
    }
}
