using System.Diagnostics;
using FootballGame.Core;
using FootballGame.Core.Ai;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;
using Game = FootballGame.Core.Game;

namespace FootballGame.Screens;

/// <summary>The match. It's drawn in the window's own pixels, with sizes picked for the window
/// (<see cref="Sizes.ForMatch"/>): the sizes and positions here are for 800 x 600, made bigger with U.
///
/// The computer's search runs on a background task. It's stopped whenever the match isn't being played:
/// paused, looked back through, or left. It starts again when the match carries on.</summary>
public class GameScreen : Screen
{
    // The rewind bar: small buttons at the top left that go back through the match so far, a move or a turn
    // at a time. While looking back the match, and the computer, wait. Live goes back to it.
    private static readonly (string Name, string Label, int Width)[] HistoryButtons =
    [
        ("start", "|<", 30), ("turn back", "<<", 30), ("back", "<", 30), ("forward", ">", 30),
        ("turn forward", ">>", 30), ("play", "Play", 46), ("live", "Live", 46),
    ];
    private const double HistoryPlaySpeed = 2.0;        // moves a second, when playing forward

    private static readonly Dictionary<Key, string> HistoryKeys = new()
    {
        [Key.Left] = "back", [Key.Right] = "forward", [Key.PageUp] = "turn back", [Key.PageDown] = "turn forward",
        [Key.Home] = "start", [Key.End] = "live", [Key.Space] = "play",
    };

    private List<(int Frame, string Note)> _timestamps = [];    // added during the match
    private string? _replayPath;            // once it's saved at full time
    private Replay? _replayRecord;
    private Replay _matchRecord = null!;    // the match so far, for rewinding
    private int? _history;                  // the frame being looked back at, or null for live
    private bool _historyPlaying;
    private long _historyNext;
    private Point? _mouse;
    private readonly MatchAnimation _animation;

    public GameScreen(App app) : base(app)
    {
        _animation = new(app.Settings);
        Restart();
    }

    public override bool IsNative => true;

    /// <summary>The pause menu's button for leaving the match.</summary>
    public virtual string LeaveLabel => "Quick play menu";

    /// <summary>Who plays each team, if not the CONTROLLERS setting.</summary>
    protected virtual PerTeam<string>? PlayedBy => null;

    /// <summary>The ranked opponent, for the replay.</summary>
    protected virtual string? RankedName => null;

    public Game Game { get; private set; } = null!;
    public AiController Ai { get; private set; } = null!;

    /// <summary>Start the match again from kick-off.</summary>
    public virtual void Restart()
    {
        Ai?.Stop();
        Game = new Game(new Board(Settings));
        Game.StartRecording();
        Ai = new AiController(Settings, PlayedBy);
        NewRecording();
    }

    protected void NewRecording()
    {
        _timestamps = [];
        _replayPath = null;
        _replayRecord = null;
        _matchRecord = Replay.OfLiveMatch(Game);
        _history = null;
        _historyPlaying = false;
    }

    /// <summary>Stop the computer thinking: the match is paused or left. It starts again when the match
    /// carries on.</summary>
    public void StopAi() => Ai.Stop();

    // --- The match's sizes ---

    /// <summary>Everything that draws the match, at the window's size now. It's made afresh each time, as
    /// the window can change size.</summary>
    public MatchPainter Match()
    {
        var canvas = App.Painter.Size;
        var (art, ui) = Sizes.PickMatchScales(Settings, App.Sprites, canvas);
        var sizes = Sizes.ForMatch(Settings, canvas, ui);
        var layout = new PitchLayout(Settings, App.Sprites, View.Pixels, sizes, artScale: art, bend: App.Bend);
        return new(App.Painter, Settings, sizes, new PitchPainter(App.Painter, Settings, App.Sprites, layout));
    }

    internal override (int Size, Point Corner) ArtPixels()
    {
        var layout = Match().Pitch.Layout;
        return (layout.ArtScale, layout.Field);
    }

    /// <summary>A size laid out for 800 x 600, at the match's size.</summary>
    private int U(double size) =>
        (int)Math.Round(size * Sizes.PickMatchScales(Settings, App.Sprites, App.Painter.Size).Ui, MidpointRounding.ToEven);

    /// <summary>The discreet developer button for adding a timestamp mid-match.</summary>
    internal Rectangle MarkRect => new(U(8), U(24), U(92), U(18));

    // --- Rewinding ---

    private Dictionary<string, Rectangle> HistoryRects()
    {
        var rects = new Dictionary<string, Rectangle>();
        int x = 8;
        foreach (var (name, _, width) in HistoryButtons)
        {
            rects[name] = new(U(x), U(46), U(width), U(22));
            x += width + 4;
        }
        return rects;
    }

    private int LiveIndex => _matchRecord.Frames.Count - 1;

    /// <summary>The frame on show: the one looked back at, or the latest.</summary>
    private int Viewing => _history ?? LiveIndex;

    private void RewindTo(int index)
    {
        index = Math.Max(0, index);
        if (index >= LiveIndex)
            GoLive();
        else
        {
            _history = index;
            Game.HoverAction = null;
            Game.HoverTile = null;
            StopAi();
        }
    }

    private void GoLive()
    {
        _history = null;
        _historyPlaying = false;
    }

    private void TurnBack()
    {
        var starts = _matchRecord.TurnStarts().Where(start => start < Viewing).ToList();
        RewindTo(starts.Count > 0 ? starts[^1] : 0);
    }

    private void TurnForward()
    {
        var later = _matchRecord.TurnStarts().Where(start => start > Viewing).ToList();
        RewindTo(later.Count > 0 ? later[0] : LiveIndex);
    }

    private void ToggleHistoryPlay()
    {
        if (_history == null)
            return;
        _historyPlaying = !_historyPlaying;
        _historyNext = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency / HistoryPlaySpeed);
    }

    private bool HistoryEnabled(string name) =>
        name is "start" or "turn back" or "back" ? Viewing > 0 : _history != null;

    private void HistoryCommand(string name)
    {
        if (!HistoryEnabled(name))
            return;
        switch (name)
        {
            case "start": RewindTo(0); break;
            case "turn back": TurnBack(); break;
            case "back": RewindTo(Viewing - 1); break;
            case "forward": RewindTo(Viewing + 1); break;
            case "turn forward": TurnForward(); break;
            case "play": ToggleHistoryPlay(); break;
            case "live": GoLive(); break;
        }
    }

    /// <summary>The rewind controls. True if the event was one of them.</summary>
    private bool HandleHistory(InputEvent input)
    {
        if (input.Kind == InputKind.KeyDown && HistoryKeys.TryGetValue(input.Key, out var command))
        {
            HistoryCommand(command);
            return true;
        }
        if (!input.IsLeftClick)
            return false;
        foreach (var (name, rect) in HistoryRects())
            if (rect.Contains(input.Position))
            {
                HistoryCommand(name);
                return true;
            }
        return false;
    }

    // --- Timestamps and the replay ---

    private PerTeam<string> Controllers => Ai.Controllers;

    /// <summary>Note the moment on show, the current one or the one looked back at. It goes into the
    /// replay, straight away if that's saved already.</summary>
    private void AddTimestamp(string note)
    {
        if (_replayRecord == null)
            _timestamps.Add((Viewing, note));
        else
        {
            _replayRecord.AddTimestamp(Viewing, note);
            ReplayFiles.Write(_replayPath!, _replayRecord);
        }
    }

    internal int TimestampCount => _timestamps.Count + (_replayRecord?.Timestamps.Count ?? 0);

    private void SaveReplay()
    {
        var record = Replay.Of(Game, Controllers, RankedName);
        foreach (var (index, note) in _timestamps)
            record.AddTimestamp(index, note);
        _timestamps = [];           // the replay has them now
        try
        {
            _replayPath = App.Replays.Save(record);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Couldn't save the replay: {error.Message}");
        }
        _replayRecord = record;     // timestamps are kept in memory at least
    }

    private void OpenNote(int turn) =>
        App.Push(new NoteScreen(App, $"Timestamp at turn {turn}", "", AddTimestamp, this));

    // --- Full time ---

    /// <summary>The full-time box's choices and extra lines of text.</summary>
    protected virtual (IReadOnlyList<string> Choices, IReadOnlyList<string> Lines) FullTime() =>
        (MatchLayout.FullTimeChoices, []);

    protected virtual void FullTimeChoice(string? choice)
    {
        switch (choice)
        {
            case "play again":
                Restart();
                break;
            case "quick play menu":
                Leave();
                break;
            case "quit":
                StopAi();
                App.Quit();
                break;
        }
    }

    /// <summary>Back to the menu the match was started from.</summary>
    public void Leave()
    {
        StopAi();
        App.Pop();
    }

    private bool AiTurn => Ai.Controls(Game.ActiveTeam) && !Game.Over;

    // --- Playing ---

    public override bool Handle(InputEvent input)
    {
        if (input.Pressed(Key.Escape))
        {
            App.Push(new PauseScreen(App, this));
            return true;
        }
        if (HandleHistory(input))
            return true;
        if (_history is { } shown)         // looking back: only the timestamp works
        {
            if (input.Clicked(MarkRect))
                OpenNote(_matchRecord.TurnAt(shown));
            return true;
        }
        var match = Match();
        if (input.Kind == InputKind.MouseMove)
        {
            // Over an action button, show where it goes. Over a tile, the tooltip shows its chances.
            Game.HoverAction = AiTurn ? null : match.Layout.ActionAt(input.Position, Game);
            Game.HoverTile = match.Pitch.Layout.TileAt(input.Position, Game.Board)?.Coord;
            _mouse = input.Position;
            return false;
        }
        if (!input.IsLeftClick)
            return false;
        if (_animation.ShowingGoal)
        {
            _animation.SkipGoal();      // what's on show isn't what would be clicked, so that's all it does
            return true;
        }
        if (MarkRect.Contains(input.Position))
        {
            OpenNote(Game.TurnNumber);
            return true;
        }
        if (Game.Over)
        {
            var (choices, lines) = FullTime();
            FullTimeChoice(match.Layout.FullTimeChoiceAt(input.Position, choices, lines.Count));
            return true;
        }
        if (AiTurn)
            return false;       // clicks are ignored while the computer plays
        if (match.Layout.EndTurnButton.Contains(input.Position))
        {
            Game.EndTurn();
            return true;
        }
        if (match.Layout.ActionAt(input.Position, Game) is { } action)
            Game.ChooseAction(action);
        else
            Game.Click(match.Pitch.Layout.TileAt(input.Position, Game.Board));
        return true;
    }

    public override void Update()
    {
        if (_history is { } shown)          // looking back: the match waits
        {
            if (_historyPlaying && Stopwatch.GetTimestamp() >= _historyNext)
            {
                RewindTo(shown + 1);
                _historyNext = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency / HistoryPlaySpeed);
            }
            return;
        }
        if (AiTurn)
            Game.HoverAction = null;        // the computer's choice is on show
        Ai.Update(Game);
        if (Game.Over && _replayRecord == null)
            SaveReplay();
    }

    // --- Drawing ---

    public override void Draw(Painter painter)
    {
        var match = Match();
        var sizes = match.Layout.Sizes;
        var motion = _animation.Show(_matchRecord, Viewing);
        bool beforeGoal = motion.Frame != Viewing;
        if (_history is { } shown)
            DrawHistory(painter, match, shown, motion);
        else if (beforeGoal)
        {
            // The match has gone back to kick-off, so this is the position it was scored from
            var game = _matchRecord.GameAt(motion.Frame, Settings);
            match.Draw(game, Ai.Controls(game.ActiveTeam), motion: motion);
        }
        else
        {
            var route = !Game.Over && !AiTurn ? Game.FindHoverRoute() : null;
            match.Draw(Game, AiTurn, Ai.Highlight, Game.Over ? FullTime() : null, route, motion);
        }
        if (!Game.Over || _history != null || beforeGoal)
            painter.Text("Esc: menu", (U(10), U(6)), U(15), Settings.FaintTextColour);
        DrawHistoryBar(painter, sizes);
        if (!Game.Over && !AiTurn && _history == null && !beforeGoal)
            match.DrawTooltip(Game.HoverChances(), _mouse ?? App.MousePosition);
        int marks = TimestampCount;
        painter.Text("+ timestamp" + (marks > 0 ? $" ({marks})" : ""), MarkRect.Location, U(14), Settings.FaintTextColour);
    }

    private void DrawHistoryBar(Painter painter, Sizes sizes)
    {
        var rects = HistoryRects();
        foreach (var (name, label, _) in HistoryButtons)
        {
            string shown = name == "play" ? (_historyPlaying ? "Pause" : "Play") : label;
            bool active = name == "play" && _historyPlaying;
            painter.DrawBox(rects[name], shown, Boxes.Colours(Settings, HistoryEnabled(name), active), U(13), sizes);
        }
    }

    /// <summary>The match as it was at the frame looked back at.</summary>
    private void DrawHistory(Painter painter, MatchPainter match, int index, PitchPainter.InMotion motion)
    {
        painter.Fill(Settings.BackgroundColour);
        DrawFrame(painter, _ => match, _matchRecord, Settings, motion);
        var (x, y) = (match.Layout.Sizes.UiPosition.X, match.Layout.Sizes.UiPosition.Y);
        painter.Text($"Looking back: {_matchRecord.PositionText(index)}", (x, y), U(22), bold: true);
        painter.Text(painter.Fit(_matchRecord.DescribeMove(index), match.Layout.Sizes.Screen.X - 2 * x, U(16)),
                     (x, y + U(30)), U(16));
        painter.Text("The match is paused. Live (or End) goes back to it.  " +
                     "Left/Right: a move   PageUp/PageDown: a turn   Home: kick-off   Space: play",
                     (x, y + U(58)), U(13), Settings.FaintTextColour);
    }

    /// <summary>The pitch, ball and score of a recorded position, with the move that led to it marked: where
    /// the player started (cyan) and where they ended up (yellow). (menu.draw_frame)</summary>
    /// <param name="painter">What to draw with.</param>
    /// <param name="makeMatch">What draws it, given the settings with the replay's pitch and team names.</param>
    /// <param name="record">The replay.</param>
    /// <param name="settings">The game's settings.</param>
    /// <param name="motion">The frame, and what's on its way somewhere.</param>
    public static void DrawFrame(Painter painter, Func<Settings, MatchPainter> makeMatch, Replay record,
                                 Settings settings, PitchPainter.InMotion motion)
    {
        int index = motion.Frame;
        var frame = record.Frames[index];
        var (start, end) = (frame.Move?.From, frame.Move?.To);
        var game = record.GameAt(index, settings);
        var match = makeMatch(game.Settings);
        settings = game.Settings;
        var borders = new List<(Hex, TileBorder)>();
        if (end is { } to)
            borders.Add((to, new(settings.SelectedColour, settings.SelectedBorderWidth)));
        if (start is { } from && start != end)
            borders.Add((from, new(settings.StepTargetColour, settings.StepTargetWidth)));
        match.Pitch.DrawBoard(game.Board, borders, ball: motion.Ball, sliding: motion.Players);
        painter.PitchDone(match.Pitch.Layout);
        match.DrawScore(game);
    }
}
