using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>A team's players and their actions, before you challenge them. Every computer team plays as the Away
/// team in the settings; you're the Home team.</summary>
public sealed class TeamViewScreen : Screen
{
    private readonly int? _number;
    private readonly Team _team;
    private readonly Board _board;
    private Tile? _selected, _hovered;
    private (bool Yes, string WhyNot) _playable = (true, "");

    /// <param name="app">The app.</param>
    /// <param name="number">The computer team's number, or null for your own team.</param>
    public TeamViewScreen(App app, int? number) : base(app)
    {
        _number = number;
        _team = number == null ? Team.Home : Team.Away;
        _board = new Board(Settings);
        foreach (var tile in _board.Tiles)
            if (tile.Player != null && tile.Player.Team != _team)
                tile.Player = null;
        _selected = _board.Tiles.FirstOrDefault(tile => tile.Player != null);
        const int w = 150, h = 38, y = Height - h - 8;
        Widgets.Add(new Button(new(20, y, 120, h), "Back", Back));
        if (number != null)
            Widgets.Add(new Button(new(Width - w - 20, y, w, h), "Challenge", Challenge, enabled: CanChallenge));
    }

    private bool CanChallenge() => _playable.Yes && App.Ladder().CanChallenge(_number!.Value);

    private void Challenge()
    {
        App.Pop();                                      // back to the table after the match
        App.Push(new RankedGameScreen(App, _number!.Value));
    }

    public override void Update() => _playable = RankingsScreen.CanPlayRanked(this, Settings);

    public override bool Handle(InputEvent input)
    {
        if (base.Handle(input))
            return true;
        if (input.Kind == InputKind.MouseMove)
        {
            var tile = Pitch().Layout.TileAt(input.Position, _board);
            _hovered = tile?.Player != null ? tile : null;
        }
        else if (input.IsLeftClick && Pitch().Layout.TileAt(input.Position, _board) is { Player: not null } tile)
        {
            _selected = tile;
            return true;
        }
        return false;
    }

    private string Heading()
    {
        var board = App.Ladder();
        if (_number is not { } number)
            return $"Your team ({Settings.TeamNames[_team]}) - #{board.Place}, {RankingsScreen.Number(board.Rating)} points";
        int place = board.Rows().First(row => row.Number == number).Place;
        return $"#{place} {Ranking.TeamName(number)} - {RankingsScreen.Number(board.TeamRating(number))} points"
               + $" (plays as {Settings.TeamNames[_team]})";
    }

    private static string PlayerText(Tile tile)
    {
        var player = tile.Player!;
        string role = player.IsKeeper ? "Goalkeeper" : "Outfield player";
        if (player.Number != null)
            role = $"#{player.Number} {role.ToLowerInvariant()}";
        string facing = player.Facing == Facing.Right ? "right" : "left";
        string names = string.Join(", ", player.Actions.Select((name, i) => $"{i + 1}. {name}"));
        return $"{role}, facing {facing}: {names}";
    }

    /// <summary>What each result would do to you, or why you can't challenge.</summary>
    private string Preview()
    {
        var board = App.Ladder();
        if (_number is not { } number)
            return "Click a player to see their actions.";
        if (!_playable.Yes)
            return _playable.WhyNot;
        if (!board.CanChallenge(number))
            return board.AtTop ? "You're #1: there's nobody left to challenge."
                : "This team is below you: you can only challenge teams above you.";
        var parts = new List<string>();
        foreach (var (result, label) in new[] { (MatchResult.Win, "Win"), (MatchResult.Draw, "Draw"), (MatchResult.Loss, "Lose") })
        {
            double points = board.Change(number, result);
            int place = board.PlaceAfter(number, result);
            string where = place == board.Place ? $"stay #{place}" : $"to #{place}";
            parts.Add($"{label} {RankingsScreen.Signed(points)} points ({where})");
        }
        return string.Join("  |  ", parts);
    }

    public override void Draw(Painter painter)
    {
        // Hovered first, then selected: on the same tile, the selected border wins but keeps the hovered one's place
        var borders = new List<(Hex Coord, TileBorder Border)>();
        if (_hovered != null)
            borders.Add((_hovered.Coord, new(Settings.MoveTargetColour, Settings.BorderWidth)));
        if (_selected != null)
        {
            var border = new TileBorder(Settings.SelectedColour, Settings.SelectedBorderWidth);
            int at = borders.FindIndex(each => each.Coord == _selected.Coord);
            if (at >= 0)
                borders[at] = (_selected.Coord, border);
            else
                borders.Add((_selected.Coord, border));
        }
        var pitch = Pitch();
        pitch.DrawBoard(_board, borders, ball: PitchPainter.BallAt.Nowhere);
        painter.PitchDone(pitch.Layout);
        painter.Text(Heading(), (10, 4), bold: true);
        if ((_hovered ?? _selected) is { } shown)
            painter.Wrapped(PlayerText(shown), new(20, Settings.UiPosition.Y + 4, Width - 40, 48), 15);
        painter.Wrapped(Preview(), new(160, Height - 44, Width - 360, 40), 15,
                        !_playable.Yes && _number != null ? Settings.ErrorColour : Settings.TextColour);
        foreach (var widget in Widgets)
            widget.Draw(painter);
    }
}
