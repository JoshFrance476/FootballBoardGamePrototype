using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>A small box over another screen for typing a line of text: Enter saves it and Esc cancels.
/// Used for timestamps and titles.</summary>
public sealed class NoteScreen : Screen
{
    private static readonly Rectangle Panel = new((Width - 560) / 2, (Height - 150) / 2, 560, 150);
    private readonly string _heading, _initial;
    private readonly Action<string> _onSubmit;
    private readonly TextBox _box;

    /// <param name="app">The game.</param>
    /// <param name="heading">What to type.</param>
    /// <param name="initial">The text to start with.</param>
    /// <param name="onSubmit">Called with the new text, unless it's blank or hasn't changed.</param>
    /// <param name="under">The screen it's over.</param>
    public NoteScreen(App app, string heading, string initial, Action<string> onSubmit, Screen under) : base(app)
    {
        (_heading, _initial, _onSubmit, Under) = (heading, initial, onSubmit, under);
        _box = new(new(Panel.Left + 20, Panel.Top + 56, Panel.Width - 40, 36), () => initial, Submit)
        {
            Editing = true, Draft = initial,
        };
    }

    public override Screen Under { get; }

    private void Submit(string text)
    {
        App.Pop();
        if (text.Trim() != "")
            _onSubmit(text.Trim());
    }

    public override bool Handle(InputEvent input)
    {
        // Clicking outside cancels too, and so does turning the wheel there
        bool outside = input.Kind == InputKind.MouseDown && !Panel.Contains(input.Position)
                       || input.Kind == InputKind.Wheel && !Panel.Contains(App.MousePosition);
        if (input.Pressed(Key.Escape) || outside)
        {
            App.Pop();
            return true;
        }
        if (input.Pressed(Key.Enter) && _box.Draft == _initial)
        {
            App.Pop();                  // nothing to save, but Enter still closes it
            return true;
        }
        if (!_box.Handle(input))
            _box.Editing = true;        // clicked on the panel but not the box: keep typing
        return true;
    }

    public override void Draw(Painter painter)
    {
        painter.Rect(Settings.FullTimePanelColour, Panel, radius: Settings.ButtonRadius * 2);
        painter.Text(_heading, (Panel.Left + 20, Panel.Top + 18), bold: true);
        _box.Draw(painter);
        painter.Text("Enter to save, Esc to cancel", (Panel.Left + 20, Panel.Bottom - 34), 15, Settings.FaintTextColour);
    }
}
