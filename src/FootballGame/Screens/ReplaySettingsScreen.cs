using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;

namespace FootballGame.Screens;

/// <summary>Who played a replay, and the settings it was played with.</summary>
public sealed class ReplaySettingsScreen : Screen
{
    private const int LineHeight = 18;
    private readonly List<string> _lines;
    private readonly ScrollList _list;

    public ReplaySettingsScreen(App app, Replay record) : base(app)
    {
        _lines = [record.WhoPlayed, $"Saved {(record.Saved ?? "").Replace('T', ' ')}", ""];
        foreach (var (name, text) in record.Settings ?? [])
        {
            // Python's splitlines(), which gives no lines for empty text
            var lines = text.ReplaceLineEndings("\n").Split('\n').ToList();
            if (lines.Count > 1 && lines[^1] == "")
                lines.RemoveAt(lines.Count - 1);
            _lines.Add($"{name} = {lines[0]}");
            _lines.AddRange(lines.Skip(1).Select(line => "    " + line));
        }
        _list = new(new(20, 70, Width - 40, Height - 140), LineHeight, () => _lines.Count);
        Widgets.Add(new Button(BackRect, "Back", Back));
    }

    protected override string Title => "Replay settings";

    public override bool Handle(InputEvent input) => base.Handle(input) || _list.Handle(input);

    public override void Draw(Painter painter)
    {
        base.Draw(painter);
        painter.Clip(_list.Rect);
        for (int index = 0; index < _lines.Count; index++)
        {
            int top = _list.RowTop(index);
            if (_list.Rect.Top - LineHeight <= top && top <= _list.Rect.Bottom)
                painter.Text(painter.Fit(_lines[index], _list.Bar.Left - _list.Rect.Left - 10, 14), (_list.Rect.Left + 4, top), 14);
        }
        painter.Clip(null);
        _list.DrawBar(painter);
    }
}
