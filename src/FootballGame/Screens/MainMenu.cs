using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

public sealed class MainMenu : Screen
{
    private string _message = "";
    private string? _error;
    private List<string> _notes = [];

    public MainMenu(App app) : base(app)
    {
        const int w = 280, h = 34, gap = 5, x = (Width - w) / 2, y = 84;
        Rectangle Row(int i) => new(x, y + i * (h + gap), w, h);

        Widgets.AddRange([
            new Button(Row(0), "Quick play", () => app.Push(new QuickPlayScreen(app))),
            new Button(Row(1), "Campaign", () => app.Push(new CampaignScreen(app))),
            new Button(Row(2), "Replays", () => app.Push(new ReplayListScreen(app))),
            new Button(Row(3), "Settings", () => app.Push(new SettingsScreen(app))),
            new Button(Row(4), "Pitch and rules", () => app.Push(new RulesScreen(app))),
            new Button(Row(5), "Actions", () => app.Push(new ActionsScreen(app))),
            new Button(Row(6), "Save to settings.json", Save,
                       enabled: () => _error == null && SettingsEditing.HasUnsavedChanges(Settings)),
            new Confirm(Row(7), "Reload from settings.json", "Click again to reload", Revert,
                        enabled: () => SettingsEditing.HasUnsavedChanges(Settings)),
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

    private void Save()
    {
        List<string> names;
        try
        {
            names = SettingsEditing.Save(Settings, App.SettingsPath);
        }
        catch (SettingsException error)     // never lose the edits because a save went wrong
        {
            _message = $"Couldn't save: {error.Message}";
            return;
        }
        _message = $"Saved {names.Count} setting{(names.Count != 1 ? "s" : "")} to settings.json "
                   + "(the old file is settings.json.bak)";
    }

    private void Revert()
    {
        // Python's reload stops the game if config.py has gone wrong; here the edits are kept and it says why
        try
        {
            App.RevertSettings();
        }
        catch (SettingsException error)
        {
            _message = $"Couldn't reload: {error.Message}";
            return;
        }
        _message = "Reloaded settings.json (unsaved changes thrown away)";
    }

    public override void Update() => (_error, _notes) = CheckSettings();

    public override void Draw(Painter painter)
    {
        base.Draw(painter);
        var area = new Rectangle(40, 450, Width - 80, Height - 460);
        if (_error != null)
        {
            painter.Wrapped("Can't play yet: " + _error, area, colour: Settings.ErrorColour);
            return;
        }
        var lines = new List<string>();
        if (SettingsEditing.HasUnsavedChanges(Settings))
            lines.Add("You have unsaved changes: they apply to matches until you quit.");
        if (_message != "")
            lines.Add(_message);
        lines.AddRange(_notes);
        painter.Wrapped(string.Join("\n", lines), area, colour: Settings.FaintTextColour);
    }
}
