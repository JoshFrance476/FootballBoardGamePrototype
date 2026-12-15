using FootballGame.Core;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>Drag players (and the ball) to set where they start. Click a player to open their panel: their
/// settings, base actions and slots. Hovering an action shows on the pitch where it can take the player and the
/// ball from where they stand. Click a slot to pick an action for it.
///
/// The panel is on the left, with the pitch shrunk to fit beside it. A player (or the ball) only moves if it's
/// actually dragged. Pressing on a player only selects them when the mouse is let go, so the pitch doesn't move
/// under a drag that starts with the panel closed.
///
/// This file has the widgets and the input; FormationScreen.Drawing.cs draws it.</summary>
public sealed partial class FormationScreen : Screen
{
    private const int PanelWidth = 280;
    private static readonly Rectangle PitchWithPanel = new(296, 28, 496, 512);
    private static readonly Rectangle PitchAlone = new(10, 28, 780, 512);
    private static readonly Rectangle Panel = new(8, 28, PanelWidth, 512);
    private const double DragDistance = 6;       // how far the mouse must move before it's a drag
    private const int RowHeight = 24;            // base action rows
    private const int SlotTop = 230, SlotBottom = 414;
    private const int PresetTop = 118, PresetBottom = 476, PresetRow = 52;
    private static readonly (string Key, string Label, int Width)[] PresetButtons =
        [("rename", "Rename", 54), ("overwrite", "Overwrite", 66), ("delete", "Delete", 50)];
    private const int ListTop = 174, ListBottom = 444, ListRow = 28;
    private const int FilterSize = 12;

    // Which teams are shown and edited: both, or just Home for the campaign's Team screen. Then the other team,
    // the ball and the kick-off spot are left alone, and players have to start in their own half.
    private readonly Team[] _teams;
    private (Team Team, PlayerSetup Player)? _selected;
    private string? _dragging;                   // "player" or "ball"
    private Hex? _dragFrom;
    private (Team Team, PlayerSetup Player)? _dragWho;
    private Point _mouse;
    private Point _pressAt;                      // where the mouse went down on the pitch
    private bool _placingBall;
    private int? _picking;                       // the slot being chosen for
    private bool _presetsOpen;                   // the panel shows the presets
    private (string? Preset, string? Key, double Until) _armed = (null, null, 0);   // awaiting a second click
    private (int Index, Point Start)? _slotDrag; // while pressing on a filled slot
    private readonly List<string> _filter = [];  // tags the picker's actions must all have
    private string _note = "";
    private readonly ScrollList _list;
    private readonly ScrollList _presetList;

    /// <param name="app">The app.</param>
    /// <param name="teams">The teams to show and edit. Null = both.</param>
    public FormationScreen(App app, Team[]? teams = null) : base(app)
    {
        _teams = teams is { Length: > 0 } ? teams : [Team.Home, Team.Away];
        _list = new(new(Panel.Left, ListTop, PanelWidth, ListBottom - ListTop), ListRow, () => Shown().Count);
        _presetList = new(new(Panel.Left, PresetTop, PanelWidth, PresetBottom - PresetTop), PresetRow,
                          () => Settings.ActionPresets.Count);
        Build();
    }

    // --- Widgets: the team-wide bar along the bottom, then the panel's ---

    private void Build()
    {
        const int w = 150, h = 40, y = Height - 52;
        static int Col(int i) => 12 + i * (w + 8);

        Widgets.Clear();
        if (BothTeams)
            Widgets.AddRange([
                new Button(new(Col(0), y, w, h), "Add Home player", () => Add(Team.Home)),
                new Button(new(Col(1), y, w, h), "Add Away player", () => Add(Team.Away)),
                new Button(new(Col(2), y, w, h), "Mirror Home to Away", MirrorFormation),
                new Toggle(new(Col(3), y, w, h), "Place ball", () => _placingBall, value => _placingBall = value),
                new Button(new(Col(4), y, Width - 12 - Col(4), h), "Back", Leave),
            ]);
        else
        {
            var team = _teams[0];
            Widgets.AddRange([
                new Button(new(Col(0), y, w, h), "Add player", () => Add(team)),
                new Button(new(Col(4), y, Width - 12 - Col(4), h), "Back", Leave),
            ]);
        }
        if (_selected != null)
            Widgets.AddRange(_picking != null ? PickerWidgets() : _presetsOpen ? PresetsWidgets() : PanelWidgets());
    }

    private IWidget[] PanelWidgets()
    {
        int x = Panel.Left, w = Panel.Width;
        string other = Settings.TeamNames[SelectedTeam.Other()];
        string copyLabel = IsKeeper ? "Copy to keepers" : "Copy to teammates";
        List<IWidget> widgets =
        [
            new Button(new(Panel.Right - 28, Panel.Top, 28, 24), "x", Close, size: 14),
            new TextBox(new(Panel.Right - 92, Panel.Top, 56, 24), () => Player.Number?.ToString() ?? "", SetNumber),
            new Toggle(new(x, 56, 92, 26), "Goalkeeper", () => IsKeeper, SetKeeper, size: 14),
            new Button(new(x, 418, (w - 6) / 2, 24), "Presets", OpenPresets, size: 14),
            new Button(new(x + (w + 6) / 2, 418, (w - 6) / 2, 24), "Save as preset", AskPresetName, size: 14),
        ];
        if (BothTeams)
            widgets.AddRange([
                new Choice<int?>(new(x + 98, 56, w - 98, 26), "", [(null, "Team way"), (Facing.Right, "Right"), (Facing.Left, "Left")],
                                 () => Player.Facing, SetFacing, optionWidth: 58),
                new Button(new(x, 450, (w - 6) / 2, 26), copyLabel, Copy, size: 14),
                new Button(new(x + (w + 6) / 2, 450, (w - 6) / 2, 26), $"Mirror to {other}", Mirror, size: 14),
                new Confirm(new(x, 512, w, 26), "Remove player", "Click again to remove", Remove),
            ]);
        else
            // The campaign's Team screen: players face the team's way, and the squad can grow but not shrink
            widgets.Add(new Button(new(x, 450, w, 26), copyLabel, Copy, size: 14));
        return [.. widgets];
    }

    private IWidget[] PresetsWidgets() => [new Button(new(Panel.Left, 86, 70, 24), "< Back", ClosePresets, size: 14)];

    private IWidget[] PickerWidgets()
    {
        int x = Panel.Left, w = Panel.Width;
        bool filled = _picking < Slots().Count;
        return
        [
            new Button(new(x, 86, 70, 24), "< Back", ClosePicker, size: 14),
            new Button(new(x + w - 90, 86, 90, 24), "Clear filter", ClearFilter, size: 13, enabled: () => _filter.Count > 0),
            new Button(new(x, 450, (w - 6) / 2, 26), "Random", RandomAction, size: 14, enabled: () => RandomChoices().Count > 0),
            new Button(new(x + (w + 6) / 2, 450, (w - 6) / 2, 26), "Empty this slot", EmptySlot, size: 14,
                       enabled: () => filled),
        ];
    }

    // --- Who's selected ---

    private bool BothTeams => _teams.Length > 1;

    /// <summary>Players can't be put on or past the halfway line (the Team screen).</summary>
    private bool OwnHalfOnly => !BothTeams;

    private bool AllowedTile(Team team, Hex coord) => !OwnHalfOnly || SettingsEditing.InOwnHalf(Settings, team, coord);

    /// <summary>Shown players who start on or past the halfway line (from before the rule).</summary>
    private List<(Team Team, PlayerSetup Player)> PastHalfway() => !OwnHalfOnly ? [] :
        [.. SettingsEditing.AllPlayers(Settings).Where(each => _teams.Contains(each.Team)
                                                             && !SettingsEditing.InOwnHalf(Settings, each.Team, each.Player.Position))];

    /// <summary>A shown team's player starting on a tile, or null.</summary>
    private (Team Team, PlayerSetup Player)? OwnPlayerAt(Hex coord) =>
        SettingsEditing.PlayerAt(Settings, coord) is { } found && _teams.Contains(found.Team) ? found : null;

    private Team SelectedTeam => _selected!.Value.Team;
    private PlayerSetup Player => _selected!.Value.Player;
    private bool IsKeeper => Player.Role == PlayerSetup.Goalkeeper;
    private List<string> Slots() => SettingsEditing.Slots(Player);
    private List<string> BaseActions() => SettingsEditing.BaseActions(Settings, Player);
    private int PlayerFacing => Player.Facing ?? Settings.TeamFacing[SelectedTeam];

    /// <summary>Select a player, or no one. The picker and presets close if it's someone else.</summary>
    internal void Select((Team Team, PlayerSetup Player)? found)
    {
        bool changed = found == null || _selected == null || !ReferenceEquals(found.Value.Player, _selected.Value.Player);
        _selected = found;
        if (changed)
            (_picking, _presetsOpen, _note) = (null, false, "");
        Build();
    }

    private void Close() => Select(null);

    private void Leave() => App.Pop();

    /// <summary>Esc: out of the picker or presets, then close the panel, then leave.</summary>
    protected override void Back()
    {
        if (_picking != null)
            ClosePicker();
        else if (_presetsOpen)
            ClosePresets();
        else if (_selected != null)
            Close();
        else
            Leave();
    }

    // --- Team-wide edits ---

    private void FillLook(PlayerSetup player) => Sprites.Looks.FillOne(player, App.Sprites, Random.Shared);

    private void Add(Team team)
    {
        if (SettingsEditing.AddPlayer(Settings, team, FillLook, Random.Shared, OwnHalfOnly) is { } player)
            Select((team, player));
    }

    private void MirrorFormation()
    {
        SettingsEditing.MirrorHomeToAway(Settings, FillLook);
        if (_selected != null && !SettingsEditing.AllPlayers(Settings).Any(each => ReferenceEquals(each.Player, Player)))
            Close();
    }

    // --- The selected player's edits ---

    private void SetKeeper(bool keeper)
    {
        SettingsEditing.SetKeeper(Settings, SelectedTeam, Player, keeper);
        Build();
    }

    /// <summary>From the number box: 1 to 99. A teammate with that number swaps with them.</summary>
    private void SetNumber(string text)
    {
        // Python's int(), after taking off a leading #: spaces round it and a sign are allowed
        if (!int.TryParse(text.Trim().TrimStart('#'), System.Globalization.NumberStyles.AllowLeadingWhite
                          | System.Globalization.NumberStyles.AllowTrailingWhite | System.Globalization.NumberStyles.AllowLeadingSign,
                          System.Globalization.CultureInfo.InvariantCulture, out int number) || number is < 1 or > 99)
        {
            _note = "Shirt numbers go from 1 to 99";
            return;
        }
        bool swapped = Settings.InitialSetup[SelectedTeam].Any(each => !ReferenceEquals(each, Player) && each.Number == number);
        int? old = Player.Number;
        SettingsEditing.SetNumber(Settings, SelectedTeam, Player, number);
        _note = swapped && old is > 0 ? $"Now #{number}; their teammate took #{old}" : $"Now #{number}";
    }

    private void SetFacing(int? facing)
    {
        Player.Facing = facing;
        Settings.Changed();
    }

    private void Remove()
    {
        SettingsEditing.RemovePlayer(Settings, Player);
        Close();
    }

    private void Copy()
    {
        SettingsEditing.CopySlotsToTeammates(Settings, SelectedTeam, Player);
        _note = "Copied to " + (IsKeeper ? "the other keepers" : "the outfield teammates");
    }

    private void Mirror()
    {
        if (SettingsEditing.MirrorSlots(Settings, SelectedTeam, Player) is not { } match)
            _note = "No matching player on the other team";
        else
            _note = $"Copied to the {Settings.TeamNames[match.Team]} player at ({match.Player.Position.Q}, {match.Player.Position.R})";
    }

    // --- Presets ---

    private void OpenPresets()
    {
        _presetsOpen = true;
        _presetList.ScrollTo(0);
        Build();
    }

    private void ClosePresets()
    {
        _presetsOpen = false;
        Build();
    }

    private void AskPresetName()
    {
        var player = Player;
        App.Push(new NoteScreen(App, "Name for a preset of this player's actions", "", name =>
        {
            var error = SettingsEditing.SavePreset(Settings, name, player);
            _note = error ?? $"Saved their actions as the {PythonText.Repr(name.Trim())} preset";
        }, this));
    }

    private void GivePreset(string name)
    {
        var leftOut = SettingsEditing.ApplyPreset(Settings, Player, name);
        _note = $"Gave them the {PythonText.Repr(name)} preset";
        if (leftOut.Count > 0)
            _note += $" (left out: {string.Join(", ", leftOut)})";
        ClosePresets();
    }

    private void RenamePreset(string name) =>
        App.Push(new NoteScreen(App, $"New name for the {PythonText.Repr(name)} preset", name, renamed =>
        {
            var error = SettingsEditing.RenamePreset(Settings, name, renamed);
            _note = error ?? $"Renamed {PythonText.Repr(name)} to {PythonText.Repr(renamed.Trim())}";
        }, this));

    /// <summary>The small buttons on a preset row starting at top.</summary>
    private Dictionary<string, Rectangle> PresetButtonRects(int top)
    {
        var rects = new Dictionary<string, Rectangle>();
        int right = _presetList.Bar.Left - 6;
        foreach (var (key, _, width) in Enumerable.Reverse(PresetButtons))
        {
            rects[key] = new(right - width, top + 5, width, 19);
            right -= width + 4;
        }
        return rects;
    }

    /// <summary>The preset under a position and which of its buttons, or null.</summary>
    private (string Name, string? Key)? PresetRowAt(Point position)
    {
        if (_presetList.RowAt(position) is not { } index)
            return null;
        string name = Settings.ActionPresets.GetAt(index).Key;
        foreach (var (key, rect) in PresetButtonRects(_presetList.RowTop(index)))
            if (rect.Contains(position))
                return (name, key);
        return (name, null);
    }

    private bool PresetArmed(string name, string key) =>
        _armed.Preset == name && _armed.Key == key && Clock.Now < _armed.Until;

    private bool HandlePresets(InputEvent input)
    {
        if (input.Kind == InputKind.Wheel)
            return _presetList.Rect.Contains(App.MousePosition) && _presetList.Handle(input);
        if (_presetList.Handle(input))
            return true;
        if (!input.IsLeftClick || PresetRowAt(input.Position) is not { } row)
            return false;
        var (name, key) = row;
        if (key == null)
            GivePreset(name);
        else if (key == "rename")
            RenamePreset(name);
        else if (!PresetArmed(name, key))
            _armed = (name, key, Clock.Now + 3.0);       // click again to confirm
        else if (key == "delete")
        {
            SettingsEditing.DeletePreset(Settings, name);
            _armed = (null, null, 0);
            _note = $"Deleted the {PythonText.Repr(name)} preset";
            _presetList.ScrollTo(_presetList.Scroll);
        }
        else
        {
            SettingsEditing.OverwritePreset(Settings, name, Player);
            _armed = (null, null, 0);
            _note = $"The {PythonText.Repr(name)} preset now has this player's actions";
        }
        return true;
    }

    // --- Slots and the picker ---

    private void OpenPicker(int index)
    {
        _picking = Math.Min(index, Slots().Count);
        _list.ScrollTo(0);
        Build();
    }

    private void ClosePicker()
    {
        _picking = null;
        Build();
    }

    /// <summary>What Random picks from: the listed actions (so the tag filter narrows it) that aren't in the
    /// player's slots already, leaving out goalkeeper-only actions for outfield players.</summary>
    private List<string> RandomChoices()
    {
        var slots = Slots();
        return [.. Shown().Where(name => !slots.Contains(name)
                                         && (IsKeeper || !(Settings.Actions[name].Requires ?? []).Contains("goalkeeper")))];
    }

    /// <summary>Put a random action (from RandomChoices) in the slot being picked for.</summary>
    private void RandomAction()
    {
        var choices = RandomChoices();
        if (choices.Count == 0)
        {
            _note = "No other actions to pick from" + (_filter.Count > 0 ? " with those tags" : "");
            return;
        }
        string name = choices[Random.Shared.Next(choices.Count)];
        Choose(name);
        _note = $"Random pick: {name}" + (_filter.Count > 0 ? $" (from {string.Join(", ", _filter)})" : "");
    }

    private void Choose(string name)
    {
        List<string> names = [.. Slots()];
        int index = _picking!.Value;
        if (names.Contains(name))           // in another slot: move it here
        {
            names.Remove(name);
            index = Math.Min(index, names.Count);
            names.Insert(index, name);
        }
        else if (index < names.Count)
            names[index] = name;            // replace
        else
            names.Add(name);
        SettingsEditing.SetSlots(Settings, Player, names);
        _note = "";
        ClosePicker();
    }

    private void EmptySlot()
    {
        List<string> names = [.. Slots()];
        if (_picking < names.Count)
        {
            _note = $"Took {names[_picking.Value]} out";
            names.RemoveAt(_picking.Value);
            SettingsEditing.SetSlots(Settings, Player, names);
        }
        ClosePicker();
    }

    /// <summary>The actions that can go in a slot: all but the player's base actions.</summary>
    private List<string> Choices()
    {
        var baseActions = BaseActions();
        return [.. Settings.Actions.Keys.Where(name => !baseActions.Contains(name))];
    }

    /// <summary>The picker's list: the choices with every tag in the filter.</summary>
    private List<string> Shown() =>
        [.. Choices().Where(name => _filter.All(ActionRows.Tags(Settings, name).Contains))];

    private void ToggleFilter(string tag)
    {
        if (!_filter.Remove(tag))
            _filter.Add(tag);
        _list.ScrollTo(0);
    }

    private void ClearFilter()
    {
        _filter.Clear();
        _list.ScrollTo(0);
    }

    // --- Panel layout ---

    private static Rectangle BaseRect(int i) => new(Panel.Left, 110 + i * RowHeight, Panel.Width, RowHeight - 3);

    private int SlotHeight => Math.Max(16, Math.Min(26, (SlotBottom - SlotTop) / Math.Max(1, Settings.ActionSlots)));

    private Rectangle SlotRect(int i) => new(Panel.Left, SlotTop + i * SlotHeight, Panel.Width, SlotHeight - 3);

    private int? SlotAt(Point position)
    {
        for (int i = 0; i < Settings.ActionSlots; i++)
        {
            var rect = SlotRect(i);
            rect.Inflate(0, 1);     // pygame's inflate(0, 3): 1 above and 2 below
            rect.Height += 1;
            if (rect.Contains(position))
                return i;
        }
        return null;
    }

    /// <summary>The picker's tag filter: two rows of four.</summary>
    private static List<(string Tag, Rectangle Rect)> FilterRects()
    {
        const int gap = 6, w = (PanelWidth - 3 * 6) / 4;
        return [.. ActionDefinition.AllTags.Select((tag, i) =>
            (tag, new Rectangle(Panel.Left + i % 4 * (w + gap), 118 + i / 4 * 26, w, 22)))];
    }

    /// <summary>The picker's listed actions that are in view, and where.</summary>
    private List<(string Name, Rectangle Rect)> RowRects()
    {
        var rects = new List<(string, Rectangle)>();
        int width = _list.Bar.Left - 4 - Panel.Left;
        var shown = Shown();
        for (int i = 0; i < shown.Count; i++)
        {
            int top = _list.RowTop(i);
            if (top + ListRow > ListTop && top < ListBottom)
                rects.Add((shown[i], new(Panel.Left, top, width, ListRow - 3)));
        }
        return rects;
    }

    private string? RowAt(Point position)
    {
        if (_list.RowAt(position) is not { } index)
            return null;
        string name = Shown()[index];
        return RowRects().FirstOrDefault(row => row.Name == name) is { Name: not null } row && row.Rect.Contains(position)
            ? name : null;
    }

    /// <summary>The action under the mouse in the panel, to show on the pitch, or null.</summary>
    private string? HoveredAction()
    {
        if (_selected == null)
            return null;
        if (_picking != null)
            return RowAt(_mouse);
        var baseActions = BaseActions();
        for (int i = 0; i < baseActions.Count; i++)
            if (BaseRect(i).Contains(_mouse))
                return baseActions[i];
        return SlotAt(_mouse) is { } index && index < Slots().Count ? Slots()[index] : null;
    }

    // --- Input ---

    /// <summary>The pitch at kick-off, with just the shown teams.</summary>
    private Board MakeBoard()
    {
        var board = new Board(Settings);
        if (!BothTeams)
            foreach (var tile in board.Tiles)
                if (tile.Player != null && !_teams.Contains(tile.Player.Team))
                    tile.Player = null;
        return board;
    }

    private Rectangle PitchRect => _selected != null ? PitchWithPanel : PitchAlone;

    private static double Distance(Point a, Point b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    /// <summary>True once the mouse has moved far enough from where the drag began.</summary>
    private bool DragMoved => _dragging != null && Distance(_pressAt, _mouse) > DragDistance;

    public override bool Handle(InputEvent input)
    {
        if (input.Kind == InputKind.MouseMove)
            _mouse = input.Position;
        if (base.Handle(input))
            return true;
        if (_selected != null && HandlePanel(input))
            return true;
        var board = MakeBoard();
        var pitch = Pitch(PitchRect).Layout;
        if (input.IsLeftClick)
        {
            _mouse = input.Position;
            if (_selected != null && Panel.Contains(input.Position))
                return true;
            if (pitch.TileAt(input.Position, board) is not { } tile)
                return false;
            if (_placingBall)
            {
                Settings.InitialBall = tile.Coord;
                _placingBall = false;
                Settings.Changed();
                return true;
            }
            _pressAt = input.Position;
            if (OwnPlayerAt(tile.Coord) is { } found)
            {
                if (_selected != null)
                    Select(found);          // the panel's open: the pitch stays put
                // (otherwise they're selected when the mouse is let go: see below)
                (_dragging, _dragFrom, _dragWho) = ("player", tile.Coord, found);
            }
            else if (tile.Coord == Settings.InitialBall && BothTeams)
                (_dragging, _dragFrom) = ("ball", tile.Coord);
            else
                Close();
            return true;
        }
        if (input.IsLeftRelease && _dragging != null)
        {
            var tile = pitch.TileAt(input.Position, board);
            if (_selected != null && Panel.Contains(input.Position))
                tile = null;                // dropped on the panel: stays where it was
            if (Distance(_pressAt, input.Position) <= DragDistance)
                tile = null;                // a click, not a drag (the pitch may have shifted)
            if (_dragging == "player")
                Select(_dragWho);           // a click or a drop: their panel opens (now the pitch can move)
            if (tile != null && tile.Coord != _dragFrom)
            {
                bool hiddenThere = SettingsEditing.PlayerAt(Settings, tile.Coord) != null && OwnPlayerAt(tile.Coord) == null;
                if (_dragging == "ball")
                {
                    Settings.InitialBall = tile.Coord;
                    Settings.Changed();
                }
                else if (hiddenThere)       // a player of a team not shown here starts there
                    _note = "That tile is taken: an opponent starts there";
                else if (!AllowedTile(_dragWho!.Value.Team, tile.Coord))
                    _note = "Players have to start in your own half, short of the halfway line";
                else
                {
                    if (SettingsEditing.PlayerAt(Settings, tile.Coord) is { } other)    // swap places
                        other.Player.Position = _dragFrom!.Value;
                    _dragWho!.Value.Player.Position = tile.Coord;
                    Settings.Changed();
                }
            }
            (_dragging, _dragWho) = (null, null);
            return true;
        }
        return false;
    }

    private bool HandlePanel(InputEvent input)
    {
        if (_picking != null)
            return HandlePicker(input);
        if (_presetsOpen)
            return HandlePresets(input);
        if (input.Kind == InputKind.MouseDown && input.Button == 3
            && SlotAt(input.Position) is { } taken && taken < Slots().Count)
        {
            List<string> names = [.. Slots()];
            _note = $"Took {names[taken]} out";
            names.RemoveAt(taken);
            SettingsEditing.SetSlots(Settings, Player, names);
            return true;
        }
        if (input.IsLeftClick && SlotAt(input.Position) is { } index)
        {
            if (index < Slots().Count)
                _slotDrag = (index, input.Position);
            else
                OpenPicker(index);
            return true;
        }
        if (input.IsLeftRelease && _slotDrag is { } drag)
        {
            _slotDrag = null;
            if (Distance(drag.Start, input.Position) <= 6)
            {
                OpenPicker(drag.Index);         // a click: choose for this slot
                return true;
            }
            List<string> names = [.. Slots()];
            string name = names[drag.Index];
            names.RemoveAt(drag.Index);
            if (SlotAt(input.Position) is { } target)
                names.Insert(Math.Min(target, names.Count), name);
            else
                _note = $"Took {name} out";     // dragged off the slots
            SettingsEditing.SetSlots(Settings, Player, names);
            return true;
        }
        return false;
    }

    private bool HandlePicker(InputEvent input)
    {
        if (input.IsLeftClick)
            foreach (var (tag, rect) in FilterRects())
                if (rect.Contains(input.Position))
                {
                    ToggleFilter(tag);
                    return true;
                }
        if (input.Kind == InputKind.Wheel)
            return _list.Rect.Contains(App.MousePosition) && _list.Handle(input);
        if (_list.Handle(input))
            return true;
        if (input.IsLeftClick && RowAt(input.Position) is { } name)
        {
            Choose(name);
            return true;
        }
        return false;
    }
}
