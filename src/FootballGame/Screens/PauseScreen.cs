using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>Over the match: Resume, Restart match, leave (back to the menu it was started from), and Quit. The
/// match, and the computer's thinking, stop while it's open.</summary>
public sealed class PauseScreen : Screen
{
    private readonly GameScreen _game;
    private readonly Rectangle _panel;

    public PauseScreen(App app, GameScreen game) : base(app)
    {
        _game = game;
        game.StopAi();
        const int w = 240, h = 42, gap = 10, x = (Width - w) / 2, top = Height / 2 - 2 * (h + gap) - 6;
        Rectangle Row(int i) => new(x, top + i * (h + gap), w, h);
        Widgets.AddRange([
            new Button(Row(0), "Resume", Back),
            new Button(Row(1), "Restart match", Restart),
            new Button(Row(2), game.LeaveLabel, Leave),
            CommonButtons.DarkMode(app, Row(3)),
            CommonButtons.Grid(app, Row(4)),
            CommonButtons.Fullscreen(app, Row(5)),
            new Button(Row(6), "Quit", app.Quit),
        ]);
        int panelWidth = w + 60;
        _panel = new(Width / 2 - panelWidth / 2, top - 60, panelWidth, 7 * (h + gap) + 80);
    }

    public override Screen Under => _game;

    private void Restart()
    {
        _game.Restart();
        App.Pop();
    }

    private void Leave()
    {
        App.Pop();      // this
        _game.Leave();  // and the match
    }

    public override void Draw(Painter painter)
    {
        painter.Rect(Settings.FullTimePanelColour, _panel, radius: Settings.ButtonRadius * 2);
        painter.Text("Paused", (Width / 2, _panel.Top + 16), 32, anchor: Anchor.MidTop);
        foreach (var widget in Widgets)
            widget.Draw(painter);
    }
}
