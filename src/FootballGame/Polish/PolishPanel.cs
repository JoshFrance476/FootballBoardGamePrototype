using System.Globalization;
using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame;

/// <summary>Sliders for the game's animations and the sizes of the goals and corner posts, over the game, which carries on underneath. F8 shows and hides it. It
/// works like the effects' panel, but what it changes are ordinary settings, which the main
/// menu's Save writes to settings.json and its Reload puts back.</summary>
internal sealed class PolishPanel
{
    private const int Wide = 300, Margin = 10, Padding = 12, Row = 19, Gap = 6, Small = 13;

    private readonly App _app;
    private readonly List<IWidget> _widgets = [];
    private readonly List<(string Text, Point At, bool Heading)> _labels = [];
    private readonly Rectangle _box;
    private readonly Point _messageAt;
    private bool _onRight;          // it starts on the left, as the effects' panel starts on the right

    public PolishPanel(App app)
    {
        _app = app;
        const int left = Margin + Padding, width = Wide - 2 * Padding;
        int y = Margin + Padding;
        Rectangle Part(int from, int wide) => new(left + from, y, wide, Row);
        void Label(string text, bool heading = false) => _labels.Add((text, new(left + (heading ? 0 : 8), y + Row / 2), heading));
        void Section(string name, Func<bool> on, Action<bool> set)
        {
            Label(name, heading: true);
            _widgets.Add(new Button(Part(width - 50, 50), () => on() ? "On" : "Off", () => set(!on()), active: on, size: Small));
            y += Row + 4;
        }
        void Slide(string name, Func<double> get, Action<double> set, double low, double high, double step, string unit)
        {
            Label(name);
            // A slider leaves 70 for a label, which isn't enough for these, so they're drawn separately
            _widgets.Add(new Slider(Part(30, width - 30), "", get, value => set(Math.Round(Math.Round(value / step) * step, 4)),
                                    low, high, show: value => value.ToString("0.##", CultureInfo.InvariantCulture) + unit));
            y += Row;
        }

        Label("Polish", heading: true);
        _widgets.Add(new Button(Part(width - 148, 70), () => _onRight ? "< Move" : "Move >", () => _onRight = !_onRight, size: Small));
        _widgets.Add(new Button(Part(width - 70, 70), "Close", () => IsOpen = false, size: Small));
        y += Row + 14;

        var settings = app.Settings;
        Section("Ball passes", () => settings.BallPassAnimation, on => settings.BallPassAnimation = on);
        Slide("Speed", () => settings.BallPassSpeed, value => settings.BallPassSpeed = value, 1, 20, 0.5, " tiles/s");
        Slide("Spin", () => settings.BallPassSpin, value => settings.BallPassSpin = value, 0, 2, 0.05, " /tile");
        y += Gap;
        Section("Lobs", () => settings.BallLobAnimation, on => settings.BallLobAnimation = on);
        Slide("Speed", () => settings.BallLobSpeed, value => settings.BallLobSpeed = value, 1, 20, 0.5, " tiles/s");
        Slide("Height", () => settings.BallLobHeight, value => settings.BallLobHeight = value, 0, 60, 1, " /tile");
        y += Gap;
        Section("Shots", () => settings.BallShotAnimation, on => settings.BallShotAnimation = on);
        Slide("Speed", () => settings.BallShotSpeed, value => settings.BallShotSpeed = value, 1, 40, 0.5, " tiles/s");
        Slide("Height", () => settings.BallShotHeight, value => settings.BallShotHeight = value, 0, 40, 0.5, "");
        Slide("Goal delay", () => settings.BallShotDelay, value => settings.BallShotDelay = value, 0, 5, 0.1, " s");
        Slide("Miss delay", () => settings.BallShotMissDelay, value => settings.BallShotMissDelay = value, 0, 5, 0.1, " s");
        y += Gap;
        Section("Player movement", () => settings.PlayerMoveAnimation, on => settings.PlayerMoveAnimation = on);
        Slide("Speed", () => settings.PlayerMoveSpeed, value => settings.PlayerMoveSpeed = value, 1, 20, 0.5, " tiles/s");
        y += Gap;
        Label("Goals", heading: true);
        y += Row + 4;
        // In the art's pixels
        Slide("Height", () => settings.GoalHeight, value => settings.GoalHeight = value, 10, 60, 0.5, "");
        Slide("Width", () => settings.GoalWidth, value => settings.GoalWidth = value, 20, 60, 0.5, "");
        Slide("Net top", () => settings.GoalNetTop, value => settings.GoalNetTop = value, 0, 16, 0.5, "");
        Slide("Thickness", () => settings.GoalThickness, value => settings.GoalThickness = value, 1, 6, 0.1, "");
        y += Gap;
        Label("Corner posts", heading: true);
        y += Row + 4;
        Slide("Height", () => settings.CornerHeight, value => settings.CornerHeight = value, 5, 40, 0.5, "");
        Slide("Thickness", () => settings.CornerThickness, value => settings.CornerThickness = value, 1, 6, 0.1, "");
        Slide("Flag", () => settings.CornerFlag, value => settings.CornerFlag = value, 0, 20, 0.5, "");

        y += 6;
        _messageAt = new(left, y + 8);
        _box = new(Margin, Margin, Wide, y + 18 + Padding / 2 - Margin);
    }

    public bool IsOpen { get; private set; }

    /// <summary>The panel's layout, against the side of the window it's on.</summary>
    private View View
    {
        get
        {
            var painter = _app.Painter;
            var menu = App.MenuView(painter.Settings.ScreenSize, painter.Size);
            return new(menu.Scale, _onRight ? (int)(painter.Size.X - (Wide + 2 * Margin) * menu.Scale) : 0, menu.Top);
        }
    }

    // --- Input and drawing ---

    /// <summary>Use an event before the game sees it, with its position in the window's pixels. True if it did.</summary>
    public bool Handle(InputEvent input)
    {
        if (input.Pressed(Key.F8))
        {
            IsOpen = !IsOpen;
            return true;
        }
        if (!IsOpen)
            return false;
        if (input.HasPosition)
        {
            var at = View.FromPixels(input.Position);
            input = input with { Position = new((int)Math.Floor(at.X), (int)Math.Floor(at.Y)) };
        }
        using (_app.Painter.Use(View))
            foreach (var widget in _widgets)
                if (widget.Handle(input))
                    return true;
        if (input.Pressed(Key.Escape))
        {
            IsOpen = false;
            return true;
        }
        // Clicks on the panel itself mustn't reach the game behind it
        return input.Kind == InputKind.MouseDown && _box.Contains(input.Position);
    }

    public void Draw()
    {
        if (!IsOpen)
            return;
        var painter = _app.Painter;
        var settings = painter.Settings;
        painter.Begin();
        using (painter.Use(View))
        {
            painter.Rect(settings.FullTimePanelColour, _box, radius: settings.ButtonRadius);
            painter.Rect(settings.TooltipBorderColour, _box, 1, settings.ButtonRadius);
            foreach (var (text, at, heading) in _labels)
                painter.Text(text, at, heading ? 17 : 14, anchor: Anchor.MidLeft, bold: heading);
            foreach (var widget in _widgets)
                widget.Draw(painter);
            // They're easy to forget, as Save isn't here
            if (SettingsEditing.HasUnsavedChanges(settings, SettingsEditing.PolishSettings))
                painter.Text("Unsaved: use Save on the main menu", _messageAt, Small, settings.FaintTextColour, Anchor.MidLeft);
        }
        painter.End();
    }
}
