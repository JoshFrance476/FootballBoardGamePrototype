using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>The list of actions on the left (click tags above it to show only actions with all of them), the
/// selected one's settings in the middle, and a grid on the right to click where the player and ball go. The grid
/// is the pitch itself (same size and shape), with the player in the middle; right-click a tile to see the action
/// from there instead.</summary>
public sealed class ActionsScreen : Screen
{
    private static readonly Rectangle ListRect = new(10, 164, 170, Height - 174);
    private const int FilterTop = 92, FilterWidth = 54, FilterHeight = 20;
    private const int ItemHeight = 28, ItemGap = 4;
    private static readonly Rectangle PitchArea = new(480, 176, 310, 270);    // the grid is fitted in here
    private const double GridGap = 2;
    private const double MaxGridSize = 24;

    private static readonly (string Key, string Label)[] RequireLabels =
        [("possession", "Has the ball"), ("no_possession", "Without ball"), ("goalkeeper", "Goalkeeper"), ("in_own_box", "In own box")];
    private static readonly (string Key, string Label)[] EffectLabels =
        [("shoot", "Shoot"), ("lofted", "Lofted"), ("shove", "Shove"), ("turn", "Turn"), ("face_movement", "Face move"),
         ("tackle", "Tackle")];
    private static readonly (string List, string Label)[] GivenTo = [("BASE_ACTIONS", "Outfield"), ("KEEPER_BASE_ACTIONS", "Keepers")];

    private string? _selected;
    private string _layer = "self";             // which offsets a grid click edits: "self" or "ball"
    private int _scroll;
    private string _message = "";
    private readonly List<string> _filter = []; // tags a listed action must all have
    private Hex? _origin;                       // the tile the player stands on (null: the middle)
    private ((int, int, bool) Key, Board Board, double Size, Pixel Origin)? _pitch;

    public ActionsScreen(App app) : base(app)
    {
        _selected = Settings.Actions.Count > 0 ? Settings.Actions.GetAt(0).Key : null;
        Build();
    }

    // --- Helpers ---

    private ActionDefinition? Action => _selected != null ? Settings.Actions.GetValueOrDefault(_selected) : null;

    private bool HasAction() => Action != null;

    private string BallMode() =>
        Action?.Ball is not { } ball ? "none" : ball.WithPlayer ? "with_player" : "tile";

    private void Build()
    {
        const int x = 195, w = 270;
        Widgets.Clear();
        Widgets.AddRange([
            new Button(new(10, 50, 82, 34), "+ New", () => App.Push(new NewActionScreen(App, this)), size: 16),
            new Button(new(98, 50, 82, 34), "Duplicate", Duplicate, size: 16, enabled: HasAction),
            new Button(FilterRect(ActionDefinition.AllTags.Length), "Clear", ClearFilter, size: 12, enabled: () => _filter.Count > 0),
            new TextBox(new(x, 50, w, 32), () => _selected ?? "", Rename),
        ]);
        for (int i = 0; i < RequireLabels.Length; i++)
        {
            var (key, label) = RequireLabels[i];
            Widgets.Add(new Toggle(new(x + i % 2 * 137, 116 + i / 2 * 34, 133, 30), label,
                                   () => HasAction() && (Action!.Requires ?? []).Contains(key), on => SetRequirement(key, on),
                                   enabled: HasAction));
        }
        for (int i = 0; i < EffectLabels.Length; i++)
        {
            var (key, label) = EffectLabels[i];
            Widgets.Add(new Toggle(new(x + i % 3 * 91, 210 + i / 3 * 34, 87, 30), label,
                                   () => HasAction() && Flag(Action!, key) == true, on => SetFlag(key, on), enabled: HasAction));
        }
        Widgets.Add(new Choice<string>(new(x, 304, w, 30), "", [("none", "None"), ("tile", "To a tile"), ("with_player", "With player")],
                                       BallMode, SetBallMode, optionWidth: 87, enabled: HasAction));
        for (int i = 0; i < GivenTo.Length; i++)
        {
            var (list, label) = GivenTo[i];
            Widgets.Add(new Toggle(new(x + i * 91, 368, 87, 30), label, () => HasAction() && BaseList(list).Contains(_selected!),
                                   on => SetGiven(list, on), enabled: HasAction));
        }
        Widgets.Add(new Stepper(new(x, 412, w, 30), "Action points", () => Action?.Cost ?? 0, SetCost, 1, 0,
                                FootballGame.Core.Settings.MaxActionPoints, enabled: HasAction));
        Widgets.Add(new Confirm(new(x, 452, w, 30), "Delete action", "Click again to delete", Delete, enabled: HasAction));
        for (int i = 0; i < ActionDefinition.AllTags.Length; i++)
        {
            string tag = ActionDefinition.AllTags[i];
            Widgets.Add(new Toggle(new(480 + i % 4 * 79, 112 + i / 4 * 30, 73, 26), tag,
                                   () => HasAction() && ActionBuilding.TagsOf(Action!).Contains(tag), on => SetTag(tag, on),
                                   enabled: HasAction, size: 14));
        }
        Widgets.Add(new Button(new(720, 86, 70, 22), "Auto", AutoTags, size: 13, enabled: () => HasAction() && Action!.Tags != null));
        Widgets.Add(new Choice<string>(new(480, 50, 310, 30), "Click sets", [("self", "Player"), ("ball", "Ball")],
                                       () => _layer, value => _layer = value, optionWidth: 100,
                                       enabled: () => HasAction() && BallMode() == "tile"));
    }

    private static bool? Flag(ActionDefinition action, string key) => key switch
    {
        "shoot" => action.Shoot, "lofted" => action.Lofted, "shove" => action.Shove,
        "tackle" => action.Tackle, "turn" => action.Turn, _ => action.FaceMovement,
    };

    private static void SetFlagValue(ActionDefinition action, string key, bool? value)
    {
        switch (key)
        {
            case "shoot": action.Shoot = value; break;
            case "lofted": action.Lofted = value; break;
            case "shove": action.Shove = value; break;
            case "tackle": action.Tackle = value; break;
            case "turn": action.Turn = value; break;
            default: action.FaceMovement = value; break;
        }
    }

    private void SetRequirement(string key, bool on)
    {
        string? opposite = key switch { "possession" => "no_possession", "no_possession" => "possession", _ => null };
        var requires = (Action!.Requires ?? []).Where(each => each != key && each != opposite).ToList();
        if (on)
        {
            requires.Add(key);
            requires = [.. requires.OrderBy(each => Array.FindIndex(RequireLabels, label => label.Key == each))];
        }
        Action.Requires = requires.Count > 0 ? requires : null;
        Settings.Changed();
    }

    private void SetCost(double value)
    {
        Action!.Cost = (int)value;
        Settings.Changed();
    }

    private void SetFlag(string key, bool on)
    {
        // Turning round and facing the way they moved can't both happen
        string? exclusive = key switch { "turn" => "face_movement", "face_movement" => "turn", _ => null };
        if (on)
        {
            SetFlagValue(Action!, key, true);
            if (exclusive != null)
                SetFlagValue(Action!, exclusive, null);
        }
        else
            SetFlagValue(Action!, key, null);
        Settings.Changed();
    }

    private void SetTag(string tag, bool on)
    {
        var tags = ActionBuilding.TagsOf(Action!).Where(each => each != tag).ToList();
        if (on)
            tags.Add(tag);
        tags = [.. ActionDefinition.AllTags.Where(tags.Contains)];
        // Back to working them out itself, if that gives the same
        Action!.Tags = tags.SequenceEqual(ActionBuilding.AutoTags(Action)) ? null : tags;
        Settings.Changed();
    }

    private void AutoTags()
    {
        Action!.Tags = null;
        Settings.Changed();
    }

    private List<string> BaseList(string name) => name == "BASE_ACTIONS" ? Settings.BaseActions : Settings.KeeperBaseActions;

    private void SetGiven(string list, bool on)
    {
        var names = BaseList(list);
        if (on && !names.Contains(_selected!))
            names.Add(_selected!);
        else if (!on)
            names.RemoveAll(name => name == _selected);
        Settings.Changed();
    }

    private void SetBallMode(string mode)
    {
        if (mode == "none")
            Action!.Ball = null;
        else if (mode == "with_player")
            Action!.Ball = Offsets.CarriedBall;
        else if (BallMode() != "tile")
            Action!.Ball = Offsets.Choice([]);
        if (mode != "tile")
            _layer = "self";
        Settings.Changed();
    }

    // --- Edits ---

    /// <summary>NewActionScreen made an action: show it, ready to draw its destinations.</summary>
    internal void Added(string name)
    {
        SelectNew(name);
        var action = Action!;
        _layer = action.Ball is { IsChoice: true } && action.Self is not { IsChoice: true } ? "ball" : "self";
        _message = action.Self != null || action.Ball is { IsChoice: true }
            ? $"Added {PythonText.Repr(name)}: click the pitch to set where it goes (it starts with one simple destination)."
            : $"Added {PythonText.Repr(name)}.";
    }

    private void Duplicate()
    {
        string name = SettingsEditing.DuplicateAction(Settings, _selected!);
        SelectNew(name);
        _message = $"Copied to {PythonText.Repr(name)}: rename it and change what's different.";
    }

    /// <summary>Select an action just added and scroll the list to it.</summary>
    private void SelectNew(string name)
    {
        _selected = name;
        var tags = ActionRows.Tags(Settings, name);
        if (_filter.Any(tag => !tags.Contains(tag)))
            _filter.Clear();        // make sure it's listed
        int index = Shown().IndexOf(name);
        _scroll = Math.Max(0, Math.Min(MaxScroll(), index * (ItemHeight + ItemGap) - ListRect.Height / 2));
    }

    private void Rename(string name)
    {
        if (SettingsEditing.RenameAction(Settings, _selected!, name) is { } error)
            _message = error;
        else
        {
            _selected = name.Trim();
            _message = "";
        }
    }

    private void Delete()
    {
        var names = Settings.Actions.Keys.ToList();
        int index = names.IndexOf(_selected!);
        SettingsEditing.DeleteAction(Settings, _selected!);
        names = [.. Settings.Actions.Keys];
        _selected = names.Count > 0 ? names[Math.Min(index, names.Count - 1)] : null;
        _message = "";
    }

    // --- Grid geometry: the pitch, scaled to fit PitchArea ---

    /// <summary>An empty board of the current pitch size, the hex size, and where (0, 0) goes.</summary>
    private (Board Board, double Size, Pixel Origin) GridPitch()
    {
        var key = (Settings.BoardCols, Settings.BoardRows, Settings.ShiftedRows == "top");
        if (_pitch is not { } pitch || pitch.Key != key)
        {
            var board = new Board(Settings);
            foreach (var tile in board.Tiles)
                tile.Player = null;
            // Lay out at size 1 (no gap) to measure, then scale to fill the area
            var points = board.Tiles.Select(tile => HexMath.ToPixel(tile.Coord, 1)).ToList();
            double minX = points.Min(p => p.X), maxX = points.Max(p => p.X), minY = points.Min(p => p.Y), maxY = points.Max(p => p.Y);
            double spacing = Math.Min(PitchArea.Width / (maxX - minX + Math.Sqrt(3)), PitchArea.Height / (maxY - minY + 2));
            double size = Math.Min(MaxGridSize, spacing - GridGap / Math.Sqrt(3));
            spacing = size + GridGap / Math.Sqrt(3);
            var middle = new Pixel((maxX + minX) / 2 * spacing, (maxY + minY) / 2 * spacing);
            var centre = PitchArea.Center;
            _pitch = pitch = (key, board, size, new(centre.X - middle.X, centre.Y - middle.Y));
        }
        return (pitch.Board, pitch.Size, pitch.Origin);
    }

    private Pixel GridCentre(Hex coord)
    {
        var (_, size, origin) = GridPitch();
        return HexMath.ToPixel(coord, size, GridGap, origin);
    }

    private Hex PlayerTile()
    {
        var (board, _, _) = GridPitch();
        if (_origin is { } origin && board.Contains(origin))
            return origin;
        var rows = board.Tiles.Select(tile => tile.Coord.R).Distinct().Order().ToList();
        var middleRow = board.Tiles.Select(tile => tile.Coord).Where(coord => coord.R == rows[rows.Count / 2]).Order().ToList();
        return middleRow[middleRow.Count / 2];
    }

    private Hex? TileAt(Point position)
    {
        var (board, size, _) = GridPitch();
        foreach (var tile in board.Tiles)
            if (HexMath.PointInHex(new(position.X, position.Y), GridCentre(tile.Coord), size))
                return tile.Coord;
        return null;
    }

    private Hex? GridOffsetAt(Point position)
    {
        if (TileAt(position) is not { } coord)
            return null;
        var here = PlayerTile();
        return new(coord.Q - here.Q, coord.R - here.R);
    }

    // --- The tag filter ---

    /// <summary>The actions listed: those with every tag in the filter.</summary>
    private List<string> Shown() =>
        [.. Settings.Actions.Keys.Where(name => _filter.All(ActionRows.Tags(Settings, name).Contains))];

    /// <summary>Tag pills in rows of three above the list (the ninth place is Clear).</summary>
    private static Rectangle FilterRect(int i) =>
        new(10 + i % 3 * (FilterWidth + 4), FilterTop + i / 3 * (FilterHeight + 3), FilterWidth, FilterHeight);

    private void ToggleFilter(string tag)
    {
        if (!_filter.Remove(tag))
            _filter.Add(tag);
        _scroll = 0;
    }

    private void ClearFilter()
    {
        _filter.Clear();
        _scroll = 0;
    }

    private int MaxScroll() => Math.Max(0, Shown().Count * (ItemHeight + ItemGap) - ListRect.Height);

    // --- Input ---

    /// <summary>The list's entries that are in view, and where.</summary>
    private List<(string Name, Rectangle Rect)> ItemRects()
    {
        var rects = new List<(string, Rectangle)>();
        int y = ListRect.Top - _scroll;
        foreach (string name in Shown())
        {
            var rect = new Rectangle(ListRect.Left, y, ListRect.Width, ItemHeight);
            if (rect.Bottom > ListRect.Top && rect.Top < ListRect.Bottom)
                rects.Add((name, rect));
            y += ItemHeight + ItemGap;
        }
        return rects;
    }

    public override bool Handle(InputEvent input)
    {
        // While the name is being typed, Esc only stops that
        var boxes = Widgets.OfType<TextBox>().ToList();
        if (boxes.Any(box => box.Editing) && input.Pressed(Key.Escape))
            return boxes.Select(box => box.Handle(input)).ToList().Any(used => used);
        if (base.Handle(input))
            return true;
        if (input.Kind == InputKind.Wheel && ListRect.Contains(App.MousePosition))
        {
            _scroll = Math.Max(0, Math.Min(_scroll - input.Wheel * 30, MaxScroll()));
            return true;
        }
        if (input.Kind == InputKind.MouseDown && input.Button == 3 && TileAt(input.Position) is { } coord)
        {
            _origin = coord;            // see the action from this tile
            return true;
        }
        if (!input.IsLeftClick)
            return false;
        for (int i = 0; i < ActionDefinition.AllTags.Length; i++)
            if (FilterRect(i).Contains(input.Position))
            {
                ToggleFilter(ActionDefinition.AllTags[i]);
                return true;
            }
        foreach (var (name, rect) in ItemRects())
            if (rect.Contains(input.Position) && ListRect.Contains(input.Position))
            {
                _selected = name;
                _message = "";
                if (BallMode() != "tile")
                    _layer = "self";
                return true;
            }
        if (GridOffsetAt(input.Position) is { } offset && offset != new Hex(0, 0) && Action is { } action)
        {
            var offsets = SettingsEditing.OffsetsOf(_layer == "self" ? action.Self : action.Ball);
            if (!offsets.Remove(offset))
                offsets.Add(offset);
            SettingsEditing.SetOffsets(Settings, action, _layer, offsets);
            return true;
        }
        return false;
    }

    /// <summary>Save changes to the actions straight away (not while a name is being typed).</summary>
    public override void Update()
    {
        if (Widgets.OfType<TextBox>().Any(box => box.Editing))
            return;
        List<string> written;
        try
        {
            written = SettingsEditing.AutosaveActions(Settings, App.SettingsPath);
        }
        catch (SettingsException error)     // keep the edits in memory if saving goes wrong
        {
            _message = $"Couldn't save the actions to settings.json: {error.Message}";
            return;
        }
        var extra = written.Where(name => !SettingsEditing.ActionSettings.Contains(name)).ToList();
        if (extra.Count > 0)
            _message = "Also saved " + string.Join(" and ", extra.Select(name => name == "INITIAL_SETUP" ? "the formation" : "the presets"))
                       + ", which used the old action names.";
    }

    // --- Drawing ---

    public override void Draw(Painter painter)
    {
        painter.Text("Actions", (10, 12), 30, bold: true);
        painter.Text("Changes save to settings.json automatically", (130, 24), 13, Settings.FaintTextColour);

        // The tag filter and the list
        for (int i = 0; i < ActionDefinition.AllTags.Length; i++)
        {
            string tag = ActionDefinition.AllTags[i];
            bool on = _filter.Contains(tag);
            painter.DrawPill(FilterRect(i), tag, 12, faded: _filter.Count > 0 && !on, outline: on);
        }
        _scroll = Math.Min(_scroll, MaxScroll());       // the list may have got shorter
        painter.Clip(ListRect);
        foreach (var (name, rect) in ItemRects())
            painter.DrawBox(rect, name, Boxes.Colours(Settings, true, name == _selected));
        painter.Clip(null);
        if (Shown().Count == 0)
        {
            var area = ListRect;
            area.Inflate(-4, 0);
            area.Offset(0, 6);
            painter.Wrapped("No actions have " + (_filter.Count == 1 ? "that tag" : "all of those tags"), area, 14,
                            Settings.FaintTextColour);
        }

        const int x = 195;
        painter.Text("Needs", (x, 96), bold: true);
        painter.Text("Also does", (x, 190), bold: true);
        painter.Text("Ball goes", (x, 284), bold: true);
        painter.Text("Base action for", (x, 348), bold: true);
        painter.Text("Tags", (480, 88), bold: true);
        if (Action is { } action)
            painter.Text(action.Tags != null ? "set by hand" : "worked out from what it does", (530, 97), 13,
                         Settings.FaintTextColour, Anchor.MidLeft);
        foreach (var widget in Widgets)
            widget.Draw(painter);
        DrawGrid(painter);
        DrawMessages(painter, new(x, 490, 270, Height - 496));
    }

    private void DrawGrid(Painter painter)
    {
        var action = Action ?? new ActionDefinition();
        var selves = SettingsEditing.OffsetsOf(action.Self);
        var balls = SettingsEditing.OffsetsOf(action.Ball);
        bool withPlayer = action.Ball is { WithPlayer: true };
        var (board, size, _) = GridPitch();
        var here = PlayerTile();
        static IEnumerable<Spot> Corners(Pixel centre, double size) =>
            HexMath.Corners(centre, size).Select(corner => new Spot(corner.X, corner.Y));

        foreach (var tile in board.Tiles)
        {
            var centre = GridCentre(tile.Coord);
            var offset = new Hex(tile.Coord.Q - here.Q, tile.Coord.R - here.R);
            var fill = tile.Coord == here ? Settings.TeamColours[Team.Home] : PitchPainter.FillColour(Settings, tile, tile.Player, board);
            painter.Polygon(fill, Corners(centre, size));
            if (selves.Contains(offset))
                painter.Polygon(Settings.Yellow, Corners(centre, size - 2), Math.Max(2, Math.Round(size / 5, MidpointRounding.ToEven)));
            if (balls.Contains(offset) || withPlayer && selves.Contains(offset))
                painter.Circle(Settings.BallColour, (centre.X, centre.Y), Math.Max(3, Math.Round(size / 3.2, MidpointRounding.ToEven)));
        }
        // The player, facing right
        var (cx, cy) = GridCentre(here);
        double k = size / 12;
        painter.Polygon(Settings.White, [new(cx + 8 * k, cy), new(cx + 3 * k, cy - 4 * k), new(cx + 3 * k, cy + 4 * k)]);

        int offPitch = selves.Union(balls).Count(offset => !board.Contains(here + offset));
        double y = board.Tiles.Max(tile => GridCentre(tile.Coord).Y) + size + 8;
        string legend = "Yellow outline: where the player can end up. White dot: where the ball can go. Offsets are for "
                        + "a player facing right; they're mirrored for players facing left. Click a tile to add or remove "
                        + "it; right-click to move the player there.";
        if (offPitch > 0)
            legend = $"{offPitch} destination{(offPitch > 1 ? "s are" : " is")} off the pitch from here: right-click a tile "
                     + "to move the player. " + legend;
        // pygame cuts a rect's fractions off
        painter.Wrapped(legend, new(480, (int)y, 310, (int)(Height - y - 6)), 14, Settings.FaintTextColour);
    }

    private void DrawMessages(Painter painter, Rectangle area)
    {
        var (error, notes) = CheckSettings();
        var lines = new List<string>();
        var colour = Settings.FaintTextColour;
        if (error != null)
        {
            lines.Add(error);
            colour = Settings.ErrorColour;
        }
        else if (_message != "")
            lines.Add(_message);
        if (!string.IsNullOrEmpty(_selected))
            lines.AddRange(notes.Where(note => note.Contains(PythonText.Repr(_selected))));
        painter.Wrapped(string.Join("\n", lines), area, 15, colour);
    }
}
