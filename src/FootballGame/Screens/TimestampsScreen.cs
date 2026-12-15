using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>A replay's timestamps: jump to one, edit its note or delete it.</summary>
public sealed class TimestampsScreen : Screen
{
    private const int RowHeight = 40;
    // Their x and size; the y is set for each row
    private static readonly (string Name, Rectangle Rect)[] RowButtons =
    [
        ("jump", new(540, 0, 70, 28)), ("edit", new(616, 0, 70, 28)), ("delete", new(692, 0, 70, 28)),
    ];

    private readonly ReplayScreen _viewer;
    private readonly List<ReplayTimestamp> _marks;
    private readonly ScrollList _list;

    public TimestampsScreen(App app, ReplayScreen viewer) : base(app)
    {
        _viewer = viewer;
        _marks = viewer.Record.Timestamps;
        _list = new(new(20, 70, Width - 40, Height - 140), RowHeight, () => _marks.Count);
        Widgets.Add(new Button(BackRect, "Back", Back));
    }

    protected override string Title => "Timestamps";

    private static Rectangle ButtonRect(string name, int y)
    {
        var rect = RowButtons.First(button => button.Name == name).Rect;
        return rect with { Y = rect.Y + y };
    }

    public override bool Handle(InputEvent input)
    {
        if (base.Handle(input) || _list.Handle(input))
            return true;
        if (!input.IsLeftClick)
            return false;
        if (_list.RowAt(input.Position) is not { } index)
            return false;
        int y = _list.RowTop(index) + 6;
        var mark = _marks[index];
        if (ButtonRect("jump", y).Contains(input.Position))
        {
            _viewer.Playing = false;
            _viewer.Go(mark.Frame);
            App.Pop();
        }
        else if (ButtonRect("edit", y).Contains(input.Position))
            App.Push(new NoteScreen(App, $"Timestamp at turn {mark.Turn}", mark.Note, note =>
            {
                mark.Note = note;
                _viewer.Save();
            }, this));
        else if (ButtonRect("delete", y).Contains(input.Position))
        {
            _marks.Remove(mark);
            _viewer.Save();
            if (_marks.Count == 0)
                App.Pop();
        }
        return true;
    }

    public override void Draw(Painter painter)
    {
        base.Draw(painter);
        painter.Clip(_list.Rect);
        for (int index = 0; index < _marks.Count; index++)
        {
            var mark = _marks[index];
            int top = _list.RowTop(index);
            var band = new Rectangle(_list.Rect.Left, top, _list.Bar.Left - _list.Rect.Left - 4, RowHeight - 4);
            painter.Rect(Settings.StripeColour, band, radius: 6);
            painter.Text(painter.Fit($"Turn {mark.Turn}:  {mark.Note}", RowButtons[0].Rect.Left - 50),
                         (band.Left + 10, band.Center.Y), 15, anchor: Anchor.MidLeft);
            foreach (var (name, rect) in RowButtons)
                painter.DrawBox(rect with { Y = top + 6 }, MatchPainter.Capitalised(name), Boxes.Colours(Settings), 14);
        }
        painter.Clip(null);
        _list.DrawBar(painter);
    }
}
