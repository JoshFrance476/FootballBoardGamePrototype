using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>Every saved match, newest first, with its timestamps at a glance.</summary>
public sealed class ReplayListScreen : Screen
{
    private const int RowHeight = 72;
    // Their x and size; the y is set for each row
    private static readonly (string Name, Rectangle Rect)[] RowButtons =
    [
        ("watch", new(560, 0, 70, 26)), ("rename", new(636, 0, 70, 26)), ("delete", new(712, 0, 56, 26)),
    ];

    private readonly ScrollList _list;
    private bool _onlyMarked;
    private List<(string Path, Replay Record)> _replays = [];
    private (string? Path, double Until) _armed = (null, 0);     // a delete waiting for its second click

    public ReplayListScreen(App app) : base(app)
    {
        _list = new(new(20, 70, Width - 40, Height - 70 - 70), RowHeight, () => Shown().Count);
        Widgets.AddRange([
            new Button(BackRect, "Back", Back),
            new Button(new(160, Height - 56, 260, 40), () => "Only with timestamps: " + (_onlyMarked ? "On" : "Off"),
                       ToggleFilter, active: () => _onlyMarked),
        ]);
        Reload();
    }

    protected override string Title => "Replays";

    private void Reload()
    {
        _replays = App.Replays.List();
        _list.ScrollTo(_list.Scroll);
    }

    private List<(string Path, Replay Record)> Shown() =>
        [.. _replays.Where(replay => replay.Record.Timestamps.Count > 0 || !_onlyMarked)];

    private void ToggleFilter()
    {
        _onlyMarked = !_onlyMarked;
        _list.ScrollTo(0);
    }

    private bool IsArmed(string path) => _armed.Path == path && Clock.Now < _armed.Until;

    /// <summary>The row under a position and which of its buttons, or null.</summary>
    private (int Index, string? Button)? ButtonAt(Point position)
    {
        if (_list.RowAt(position) is not { } index)
            return null;
        int y = _list.RowTop(index) + 6;
        foreach (var (name, rect) in RowButtons)
            if ((rect with { Y = rect.Y + y }).Contains(position))
                return (index, name);
        return (index, null);
    }

    public override bool Handle(InputEvent input)
    {
        if (base.Handle(input) || _list.Handle(input))
            return true;
        if (!input.IsLeftClick)
            return false;
        if (ButtonAt(input.Position) is not { } hit)
            return false;
        var (index, name) = hit;
        var (path, record) = Shown()[index];
        switch (name)
        {
            case "watch":
                App.Push(new ReplayScreen(App, path, record));
                break;
            case "rename":
                App.Push(new NoteScreen(App, "Title for this replay", record.Title ?? "", title =>
                {
                    record.Title = title;
                    ReplayFiles.Write(path, record);
                }, this));
                break;
            case "delete":
                if (IsArmed(path))
                {
                    ReplayFiles.Delete(path);
                    _armed = (null, 0);
                    Reload();
                }
                else
                    _armed = (path, Clock.Now + 3.0);
                break;
        }
        return true;
    }

    public override void Draw(Painter painter)
    {
        base.Draw(painter);
        var rows = Shown();
        if (rows.Count == 0)
        {
            string message = _onlyMarked && _replays.Count > 0
                ? "No replays with timestamps yet." : "No replays yet: matches are saved here at full time.";
            painter.Text(message, (Width / 2, 200), colour: Settings.FaintTextColour, anchor: Anchor.MidTop);
        }
        painter.Clip(_list.Rect);
        int textWidth = RowButtons[0].Rect.Left - 40;
        for (int index = 0; index < rows.Count; index++)
        {
            var (path, record) = rows[index];
            int top = _list.RowTop(index);
            if (top + RowHeight < _list.Rect.Top || top > _list.Rect.Bottom)
                continue;
            var band = new Rectangle(_list.Rect.Left, top, _list.Bar.Left - _list.Rect.Left - 4, RowHeight - 4);
            painter.Rect(Settings.StripeColour, band, radius: 6);
            int x = band.Left + 10;
            painter.Text(painter.Fit(record.Headline, textWidth, 16, true), (x, top + 6), 16, bold: true);
            int turns = record.Frames[^1].State.Turn;
            string detail = $"{record.WhoPlayed}  -  {turns} turns";
            if (!string.IsNullOrEmpty(record.Title))
                detail += $"  -  {record.When}";
            painter.Text(painter.Fit(detail, textWidth, 14), (x, top + 28), 14, Settings.FaintTextColour);
            var marks = record.Timestamps;
            string notes = marks.Count > 0 ? string.Join("   ", marks.Select(mark => $"T{mark.Turn}: {mark.Note}")) : "No timestamps";
            painter.Text(painter.Fit(notes, band.Width - 20, 14), (x, top + 48), 14,
                         marks.Count > 0 ? Settings.TextColour : Settings.FaintTextColour);
            bool armed = IsArmed(path);
            foreach (var (name, rect) in RowButtons)
            {
                string label = name switch { "watch" => "Watch", "rename" => "Rename", _ => armed ? "Sure?" : "Delete" };
                painter.DrawBox(rect with { Y = top + 6 }, label, Boxes.Colours(Settings, active: armed && name == "delete"), 14);
            }
        }
        painter.Clip(null);
        _list.DrawBar(painter);
    }
}
