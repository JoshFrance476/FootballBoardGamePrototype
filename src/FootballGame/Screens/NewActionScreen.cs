using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>Over the Actions editor: name a new action and tick what it does. Types that can't go with the ones
/// ticked are greyed out (ActionBuilding.TypeBlocked); the settings come from ActionBuilding.Build.</summary>
public sealed class NewActionScreen : Screen
{
    // pygame's rect.center = (400, 300) for a 600 x 300 panel
    private static readonly Rectangle Panel = new(Width / 2 - 300, Height / 2 - 150, 600, 300);

    private readonly ActionsScreen _editor;
    private readonly List<string> _kinds = [];
    private readonly TextBox _box;
    private readonly List<(string Kind, Toggle Toggle)> _toggles = [];
    private string _name;
    private string? _error;

    public NewActionScreen(App app, ActionsScreen editor) : base(app)
    {
        _editor = editor;
        _name = SettingsEditing.UnusedActionName(Settings);
        int left = Panel.Left + 24, top = Panel.Top;
        _box = new(new(left + 70, top + 52, Panel.Width - 118, 34), () => _name, text => _name = text)
        {
            Editing = true, Draft = _name,
        };
        const int width = (600 - 48 - 7 * 6) / 8;
        for (int i = 0; i < ActionDefinition.AllTags.Length; i++)
        {
            string kind = ActionDefinition.AllTags[i];
            _toggles.Add((kind, new Toggle(new(left + i * (width + 6), top + 124, width, 32), kind, () => _kinds.Contains(kind),
                on =>
                {
                    if (on && !_kinds.Contains(kind))
                        _kinds.Add(kind);
                    else if (!on)
                        _kinds.Remove(kind);
                }, enabled: () => Allowed(kind), size: 15)));
        }
        Widgets.Add(_box);
        Widgets.AddRange(_toggles.Select(each => each.Toggle));
        Widgets.AddRange([
            new Button(new(left, Panel.Bottom - 54, 130, 36), "Cancel", Back),
            new Button(new(Panel.Right - 24 - 160, Panel.Bottom - 54, 160, 36), "Create", Create, enabled: CanCreate),
        ]);
    }

    public override Screen Under => _editor;

    private bool Allowed(string kind) => _kinds.Contains(kind) || ActionBuilding.TypeBlocked(_kinds, kind) == null;

    private string CurrentName => _box.Editing ? _box.Draft : _name;

    private bool CanCreate() => _kinds.Count > 0 && SettingsEditing.ActionNameError(Settings, CurrentName) == null;

    private void Create()
    {
        if (_box.Editing)
            _box.Commit();
        _error = SettingsEditing.ActionNameError(Settings, _name) ?? (_kinds.Count > 0 ? null : "Tick what it does");
        if (_error != null)
            return;
        string name = SettingsEditing.NewAction(Settings, _name, ActionBuilding.Build(_kinds));
        App.Pop();
        _editor.Added(name);
    }

    public override bool Handle(InputEvent input)
    {
        if (input.Pressed(Key.Escape) && !_box.Editing)
        {
            Back();
            return true;
        }
        if (input.Pressed(Key.Enter))
        {
            if (_box.Editing)
                _box.Commit();
            if (CanCreate())
                Create();
            return true;
        }
        base.Handle(input);
        return true;                // nothing reaches the editor underneath
    }

    /// <summary>What the action will do, in a line.</summary>
    private string Summary()
    {
        if (_kinds.Count == 0)
            return "Tick one or more things it does. You can change everything afterwards.";
        var action = ActionBuilding.Build(_kinds);
        var requires = action.Requires ?? [];
        var parts = new List<string>();
        if (requires.Contains("possession"))
            parts.Add("needs the ball");
        else if (requires.Contains("no_possession"))
            parts.Add("only without the ball");
        if (action.Shove == true)
            parts.Add("shoves a neighbouring opponent back");
        else if (action.Tackle == true)
            parts.Add("tackles the opponent with the ball by moving across them");
        else if (action.Self != null && action.Ball is { WithPlayer: true })
            parts.Add(requires.Contains("possession") ? "moves the player with the ball"
                      : "moves the player, with the ball if they have it");
        else if (action.Self != null)
            parts.Add("moves the player");
        if (action.Ball is { IsChoice: true })
            parts.Add(action.Lofted == true ? "lofts the ball" : "passes the ball");
        else if (action.Lofted == true)
            parts.Add("over other players");
        if (action.Shoot == true)
            parts.Add(action.Self != null ? "then shoots" : "shoots");
        if (action.Turn == true)
            parts.Add("turns them round");
        return "It " + string.Join(", ", parts) + $".  Tags: {string.Join(", ", ActionBuilding.AutoTags(action))}";
    }

    public override void Draw(Painter painter)
    {
        painter.Rect(Settings.FullTimePanelColour, Panel, radius: Settings.ButtonRadius * 2);
        int left = Panel.Left + 24, top = Panel.Top;
        painter.Text("New action", (left, top + 16), bold: true);
        painter.Text("Name", (left, top + 69), 16, anchor: Anchor.MidLeft);
        painter.Text("What it does", (left, top + 102), 16, bold: true);
        var mouse = App.MousePosition;
        var hovered = _toggles.FirstOrDefault(each => each.Toggle.Rect.Contains(mouse));
        (string line, var colour) = (Summary(), Settings.FaintTextColour);
        if (hovered.Toggle != null && !hovered.Toggle.Enabled)
            (line, colour) = ($"Can't add {hovered.Kind}: {ActionBuilding.TypeBlocked(_kinds, hovered.Kind)}", Settings.ErrorColour);
        else if (_error != null)
            (line, colour) = (_error, Settings.ErrorColour);
        else if (SettingsEditing.ActionNameError(Settings, CurrentName) is { } nameError)
            (line, colour) = (nameError, Settings.ErrorColour);
        painter.Wrapped(line, new(left, top + 168, Panel.Width - 48, 60), 15, colour);
        foreach (var widget in Widgets)
            widget.Draw(painter);
    }
}
