using System.Globalization;
using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>Rewatch a saved match: step through it a move or a turn at a time, play it at any speed, jump to a
/// timestamp, and add or edit timestamps. Keys: Space play/pause, Left/Right a move, Up/Down a turn,
/// Home/End.</summary>
public sealed class ReplayScreen : Screen
{
    private static readonly Rectangle Seek = new(20, 486, Width - 40, 14);

    private readonly string _path;
    private double _speed = 1.0;            // moves a second
    private double _nextAt;
    private bool _seeking;
    private readonly MatchAnimation _animation;

    public ReplayScreen(App app, string path, Replay record) : base(app)
    {
        (_path, Record) = (path, record);
        _animation = new(app.Settings);
        const int y1 = 530, y2 = 566, h = 28, bw = 54;
        Rectangle At(int i) => new(20 + i * (bw + 6), y1, bw, h);

        Widgets.AddRange([
            new Button(At(0), "|<", () => Go(0)),
            new Button(At(1), "<< turn", TurnBack),
            new Button(At(2), "< move", () => Go(Index - 1)),
            new Button(new(20 + 3 * (bw + 6), y1, 76, h), () => Playing ? "Pause" : "Play", TogglePlay, active: () => Playing),
            new Button(new(20 + 3 * (bw + 6) + 82, y1, bw, h), "move >", () => Go(Index + 1)),
            new Button(new(20 + 4 * (bw + 6) + 82, y1, bw, h), "turn >>", TurnForward),
            new Button(new(20 + 5 * (bw + 6) + 82, y1, bw, h), ">|", () => Go(Frames - 1)),
            new Slider(new(470, y1, 310, h), "Speed", () => _speed, SetSpeed, 0.25, 16, log: true,
                       show: value => value.ToString("G2", CultureInfo.InvariantCulture) + " moves/s"),
            new Button(new(20, y2, 100, h), "Back", Back),
            new Button(new(130, y2, 110, h), "Settings", () => app.Push(new ReplaySettingsScreen(app, record))),
            new Button(new(250, y2, 170, h), () => $"Timestamps ({record.Timestamps.Count})",
                       () => app.Push(new TimestampsScreen(app, this)), enabled: () => record.Timestamps.Count > 0),
            new Button(new(430, y2, 190, h), "+ Timestamp here", Mark),
        ]);
    }

    public Replay Record { get; }
    public int Index { get; private set; }
    public bool Playing { get; set; }

    private int Frames => Record.Frames.Count;

    // --- Moving around ---

    public void Go(int index)
    {
        Index = Math.Max(0, Math.Min(Frames - 1, index));
        if (Index == Frames - 1)
            Playing = false;
    }

    private void TurnBack()
    {
        var starts = Record.TurnStarts().Where(start => start < Index).ToList();
        Go(starts.Count > 0 ? starts[^1] : 0);
    }

    private void TurnForward()
    {
        var later = Record.TurnStarts().Where(start => start > Index).ToList();
        Go(later.Count > 0 ? later[0] : Frames - 1);
    }

    private void TogglePlay()
    {
        if (Index >= Frames - 1)
            Index = 0;                      // play again from the start
        Playing = !Playing;
        _nextAt = Clock.Now + 1 / _speed;
    }

    private void SetSpeed(double value)
    {
        _speed = value;
        _nextAt = Math.Min(_nextAt, Clock.Now + 1 / value);
    }

    private void SeekTo(int x)
    {
        double share = (double)(x - Seek.Left) / Math.Max(1, Seek.Width);
        Go((int)Math.Round(share * (Frames - 1), MidpointRounding.ToEven));
    }

    // --- Timestamps ---

    /// <summary>Write the replay back to its file, with its timestamps.</summary>
    public void Save()
    {
        try
        {
            ReplayFiles.Write(_path, Record);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Couldn't save the replay: {error.Message}");
        }
    }

    private void Mark()
    {
        Playing = false;
        int index = Index;
        App.Push(new NoteScreen(App, $"Timestamp at turn {Record.TurnAt(index)}", "", note =>
        {
            Record.AddTimestamp(index, note);
            Save();
        }, this));
    }

    // --- Input and drawing ---

    public override bool Handle(InputEvent input)
    {
        if (input.Kind == InputKind.KeyDown)
        {
            Action? press = input.Key switch
            {
                Key.Space => TogglePlay,
                Key.Right => () => Go(Index + 1),
                Key.Left => () => Go(Index - 1),
                Key.Up => TurnForward,
                Key.Down => TurnBack,
                Key.Home => () => Go(0),
                Key.End => () => Go(Frames - 1),
                _ => null,
            };
            if (press != null)
            {
                press();
                return true;
            }
        }
        var seekArea = Seek;
        seekArea.Inflate(0, 5);
        if (input.IsLeftClick && seekArea.Contains(input.Position))
        {
            _seeking = true;
            SeekTo(input.Position.X);
            return true;
        }
        if (input.Kind == InputKind.MouseMove && _seeking)
        {
            SeekTo(input.Position.X);
            return true;
        }
        if (input.Kind == InputKind.MouseUp && _seeking)
        {
            _seeking = false;
            return true;
        }
        return base.Handle(input);
    }

    public override void Update()
    {
        if (Playing && Clock.Now >= _nextAt)
        {
            Go(Index + 1);
            _nextAt = Clock.Now + 1 / _speed;
        }
    }

    /// <summary>The pitch goes between the score and the seek bar.</summary>
    private Rectangle PitchRect()
    {
        int top = Settings.ScoreY + 22;
        return new(10, top, Width - 20, Seek.Top - 8 - top);
    }

    public override void Draw(Painter painter)
    {
        var sizes = Sizes.ForMenus(Settings);
        GameScreen.DrawFrame(painter, shown => new MatchPainter(painter, shown, sizes, new PitchPainter(
            painter, shown, App.Sprites, new PitchLayout(shown, App.Sprites, painter.View, sizes, PitchRect(), bend: App.Bend))),
            Record, Index, Settings, _animation.Show(Record, Index));
        painter.Text(painter.Fit("Replay - " + Record.WhoPlayed, 300, 14), (10, 6), 14, Settings.FaintTextColour);

        // The seek bar, with the timestamps marked on it
        painter.Rect(Settings.StripeColour, Seek, radius: 7);
        int last = Math.Max(1, Frames - 1);
        var filled = Seek with { Width = Math.Max(14, (int)((double)Seek.Width * Index / last)) };
        painter.Rect(Settings.ButtonColour, filled, radius: 7);
        foreach (var mark in Record.Timestamps)
        {
            double x = Seek.Left + (double)Seek.Width * mark.Frame / last;
            painter.Rect(Settings.SelectedColour, new((int)x - 2, Seek.Top - 4, 4, Seek.Height + 8));
        }

        // Where we are and what happened
        var notes = Record.Timestamps.Where(mark => mark.Frame == Index).Select(mark => mark.Note).ToList();
        string line = $"{Record.PositionText(Index)}  -  {Record.DescribeMove(Index)}";
        if (notes.Count > 0)
            line += "   [" + string.Join(" | ", notes) + "]";
        painter.Text(painter.Fit(line, Width - 40, 15), (20, 506), 15);
        foreach (var widget in Widgets)
            widget.Draw(painter);
    }
}
