using System.Globalization;
using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>The ladder, #1 at the top. Scroll with the mouse wheel, the arrow and page keys, or the bar on the
/// right.</summary>
public sealed class RankingsScreen : Screen
{
    private const int Top = 92, RowHeight = 34;
    private const int PlaceColumn = 40, NameColumn = 110, RatingColumn = 330;
    // Their x and size; the y is set for each row
    private static readonly Rectangle ViewRect = new(470, 0, 110, 28);
    private static readonly Rectangle ChallengeRect = new(592, 0, 140, 28);

    private readonly Rectangle _table = new(30, Top, Width - 60, Height - 110 - Top);
    private readonly Rectangle _bar;
    private bool _draggingBar;
    private int _scroll;
    private (bool Yes, string WhyNot) _playable = (true, "");

    public RankingsScreen(App app) : base(app)
    {
        app.Ladder();
        _bar = new(_table.Right - 12, _table.Top, 12, _table.Height);
        Widgets.AddRange([
            new Button(BackRect, "Back", Back),
            new Button(new(160, Height - 56, 200, 40), "Ranking settings", () => app.Push(new RankingSettingsScreen(app))),
            new Confirm(new(380, Height - 56, 200, 40), "Start again", "Click again to start again", () => app.Ladder().Reset()),
        ]);
        ShowYou();
    }

    protected override string Title => "Rankings";

    /// <summary>Whether a ranked match can be started (menu.can_play_ranked), and if not, why not.</summary>
    internal static (bool Yes, string WhyNot) CanPlayRanked(Screen screen, Settings settings)
    {
        var error = screen.CheckSettings().Error;
        if (error != null)
            return (false, "Can't play yet: " + error);
        if (settings.TurnsPerTeam == 0)
            return (false, "Ranked matches need a full time: set Turns per team in Settings (it's No limit).");
        return (true, "");
    }

    /// <summary>Points gained or lost, with a + or -, as Python's f"{points:+}".</summary>
    internal static string Signed(double points) =>
        (points >= 0 ? "+" : "") + points.ToString(CultureInfo.InvariantCulture);

    /// <summary>A rating or a number of points as Python shows it.</summary>
    internal static string Number(double value) => value.ToString(CultureInfo.InvariantCulture);

    // --- Scrolling ---

    private List<RankingRow> Rows() => App.Ladder().Rows();

    private int MaxScroll => Math.Max(0, Rows().Count * RowHeight - _table.Height);

    private void ScrollTo(double pixels) => _scroll = Math.Max(0, Math.Min(MaxScroll, (int)pixels));

    /// <summary>Scroll so your row is in the middle of the table.</summary>
    private void ShowYou()
    {
        int you = App.Ladder().Place - 1;
        _scroll = 0;
        ScrollTo(you * RowHeight - _table.Height / 2 + RowHeight / 2);
    }

    private Rectangle? Thumb()
    {
        int total = Rows().Count * RowHeight;
        if (total <= _table.Height)
            return null;
        int height = Math.Max(30, _bar.Height * _table.Height / total);
        return new(_bar.Left, _bar.Top + (_bar.Height - height) * _scroll / MaxScroll, _bar.Width, height);
    }

    private void DragBar(int y)
    {
        if (Thumb() is { } thumb)
            ScrollTo((y - _bar.Top - thumb.Height / 2.0) / Math.Max(1, _bar.Height - thumb.Height) * MaxScroll);
    }

    // --- Input ---

    /// <summary>The row under a position and which of its buttons ("view", "challenge" or null), or null.</summary>
    private (RankingRow Row, string? Button)? RowAt(Point position)
    {
        if (!_table.Contains(position) || position.X >= _bar.Left)
            return null;
        int index = HexMath.FloorDiv(position.Y - _table.Top + _scroll, RowHeight);
        var rows = Rows();
        if (index < 0 || index >= rows.Count)
            return null;
        int y = _table.Top + index * RowHeight - _scroll + (RowHeight - ViewRect.Height) / 2;
        foreach (var (name, rect) in new[] { ("view", ViewRect), ("challenge", ChallengeRect) })
            if ((rect with { Y = rect.Y + y }).Contains(position))
                return (rows[index], name);
        return (rows[index], null);
    }

    private bool CanChallenge(int? number) => number != null && _playable.Yes && App.Ladder().CanChallenge(number.Value);

    public override bool Handle(InputEvent input)
    {
        if (base.Handle(input))
            return true;
        switch (input.Kind)
        {
            case InputKind.Wheel:
                ScrollTo(_scroll - input.Wheel * RowHeight * 2);
                return true;
            case InputKind.KeyDown:
                int page = _table.Height - RowHeight;
                switch (input.Key)
                {
                    case Key.Up: ScrollTo(_scroll - RowHeight); break;
                    case Key.Down: ScrollTo(_scroll + RowHeight); break;
                    case Key.PageUp: ScrollTo(_scroll - page); break;
                    case Key.PageDown: ScrollTo(_scroll + page); break;
                    case Key.Home: ScrollTo(0); break;
                    case Key.End: ScrollTo(MaxScroll); break;
                    default: return false;
                }
                return true;
        }
        if (input.IsLeftClick)
        {
            if (_bar.Contains(input.Position))
            {
                _draggingBar = true;
                DragBar(input.Position.Y);
                return true;
            }
            if (RowAt(input.Position) is not { } hit)
                return false;
            var (row, button) = hit;
            if (button == "view")
                App.Push(new TeamViewScreen(App, row.Number));
            else if (button == "challenge" && CanChallenge(row.Number))
                App.Push(new RankedGameScreen(App, row.Number!.Value));
            return true;
        }
        if (input.IsLeftRelease && _draggingBar)
        {
            _draggingBar = false;
            return true;
        }
        if (input.Kind == InputKind.MouseMove && _draggingBar)
        {
            DragBar(input.Position.Y);
            return true;
        }
        return false;
    }

    public override void Update()
    {
        _playable = CanPlayRanked(this, Settings);
        ScrollTo(_scroll);          // the table may have changed size
    }

    // --- Drawing ---

    public override void Draw(Painter painter)
    {
        base.Draw(painter);
        var board = App.Ladder();
        const int headerY = Top - 22;
        foreach (var (x, label) in new[] { (PlaceColumn, "#"), (NameColumn, "Team"), (RatingColumn, "Rating") })
            painter.Text(label, (x, headerY), 15, bold: true);
        painter.Clip(_table);
        var rows = Rows();
        for (int index = 0; index < rows.Count; index++)
        {
            var (place, number, name, rating) = rows[index];
            int top = _table.Top + index * RowHeight - _scroll;
            if (top + RowHeight < _table.Top || top > _table.Bottom)
                continue;
            var band = new Rectangle(_table.Left, top, _bar.Left - _table.Left - 4, RowHeight);
            bool you = number == null;
            if (you)
                painter.Rect(Settings.HighlightRowColour, band);
            else if (index % 2 == 1)
                painter.Rect(Settings.StripeColour, band);
            int middle = top + RowHeight / 2;
            painter.Text($"#{place}", (PlaceColumn, middle), anchor: Anchor.MidLeft, bold: you);
            painter.Text(name, (NameColumn, middle), anchor: Anchor.MidLeft, bold: you);
            painter.Text(Number(rating), (RatingColumn, middle), anchor: Anchor.MidLeft, bold: you);
            int y = top + (RowHeight - ViewRect.Height) / 2;
            painter.DrawBox(ViewRect with { Y = y }, "View team", Boxes.Colours(Settings), 15);
            if (!you)
                painter.DrawBox(ChallengeRect with { Y = y }, "Challenge", Boxes.Colours(Settings, CanChallenge(number)), 15);
        }
        painter.Clip(null);
        painter.Rect(Settings.StripeColour, _bar, radius: 6);
        if (Thumb() is { } thumb)
            painter.Rect(Settings.MidGrey, thumb, radius: 6);

        (string line, Colour colour) = !_playable.Yes ? (_playable.WhyNot, Settings.ErrorColour)
            : board.AtTop ? ($"You're #1 with {Number(board.Rating)} points! There's nobody left to challenge.", Settings.TextColour)
            : ($"You're #{board.Place} of {board.Size + 1} with {Number(board.Rating)} points. Challenge any team above you.",
               Settings.FaintTextColour);
        painter.Wrapped(line, new(30, _table.Bottom + 6, Width - 60, 40), 15, colour);
    }
}
