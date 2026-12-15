using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

public sealed class MainMenu : Screen
{
    private string? _error;
    private List<string> _notes = [];

    public MainMenu(App app) : base(app)
    {
        const int w = 280, h = 34, gap = 5, x = (Width - w) / 2, y = 84;
        Rectangle Row(int i) => new(x, y + i * (h + gap), w, h);

        // Greyed out until the screen or job behind it is ported (steps 9 to 11)
        Button NotYet(int row, string label) => new(Row(row), label, () => { }, enabled: () => false);

        Widgets.AddRange([
            // Until the Quick play screen is ported (step 10), this starts a match straight away
            new Button(Row(0), "Quick play", () => app.Push(new GameScreen(app)), enabled: () => _error == null),
            NotYet(1, "Campaign"),
            NotYet(2, "Replays"),
            NotYet(3, "Settings"),
            NotYet(4, "Pitch and rules"),
            NotYet(5, "Actions"),
            NotYet(6, "Save to settings.json"),
            NotYet(7, "Reload from settings.json"),
            new Button(Row(8), "Quit", app.Quit),
            CommonButtons.DarkMode(app, new(Width - 170, 20, 150, 34)),
            CommonButtons.Fullscreen(app, new(Width - 170, 60, 150, 34)),
        ]);
    }

    protected override string Title => "Football Board Game";

    protected override void Back()
    {
        // Esc on the main menu does nothing
    }

    public override void Update()
    {
        try
        {
            (_notes, _error) = (SettingsValidation.Validate(Settings), null);
        }
        catch (SettingsException error)
        {
            (_notes, _error) = ([], error.Message);
        }
    }

    public override void Draw(Painter painter)
    {
        base.Draw(painter);
        var area = new Rectangle(40, 450, Width - 80, Height - 460);
        if (_error != null)
            painter.Wrapped("Can't play yet: " + _error, area, colour: Settings.ErrorColour);
        else
            painter.Wrapped(string.Join("\n", _notes), area, colour: Settings.FaintTextColour);
    }
}
