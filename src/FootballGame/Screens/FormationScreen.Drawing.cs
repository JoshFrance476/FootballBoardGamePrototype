using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

// Drawing the Formation screen: the pitch, what's being dragged, the hint and the panel.
public sealed partial class FormationScreen
{
    public override void Draw(Painter painter)
    {
        var pitch = Pitch(PitchRect);
        var board = MakeBoard();
        bool moved = DragMoved;
        Hex? hidden = _dragging == "player" && moved ? _dragFrom : null;
        var borders = new List<(Hex, TileBorder)>();
        if (_selected != null)
            borders.Add((Player.Position, new(Settings.SelectedColour, Settings.SelectedBorderWidth)));
        var ball = !(_dragging == "ball" && moved) && BothTeams ? PitchPainter.BallAt.On(Settings.InitialBall) : PitchPainter.BallAt.Nowhere;
        List<Hex> shaded = OwnHalfOnly ? OutOfHalf(board) : [];
        pitch.DrawBoard(board, borders, hidden, ball, shaded, Settings.OutOfHalfShade);

        string? hovered = _dragging == null ? HoveredAction() : null;
        bool offPitch = false;
        if (hovered != null)
        {
            var shape = ActionShape.Of(Settings, hovered, Player.Position, PlayerFacing, SelectedTeam, board);
            pitch.DrawActionShape(shape, SelectedTeam);
            var action = Settings.Actions.GetValueOrDefault(hovered) ?? new ActionDefinition();
            offPitch = (action.Self != null || action.Ball is { WithPlayer: false })
                       && shape.Players.Count == 0 && shape.Balls.Count == 0;
        }
        // What's being dragged follows the mouse
        if (_dragging == "player" && moved)
        {
            var (team, player) = _dragWho!.Value;
            pitch.DrawPlayerAt(_mouse, team, player.Role == PlayerSetup.Goalkeeper, player.Facing ?? Settings.TeamFacing[team],
                               player.Look);
        }
        else if (_dragging == "ball" && moved)
            pitch.DrawBallAt(_mouse);
        painter.PitchDone(pitch.Layout);

        string counts = string.Join("    ", Settings.InitialSetup.Each().Where(each => _teams.Contains(each.Team))
                                                   .Select(each => $"{Settings.TeamNames[each.Team]}: {each.Value.Count}"));
        painter.Text(BothTeams ? "Formation" : "Team", (10, 4), bold: true);
        painter.Text(counts, (Width - 10, 4), 15, anchor: Anchor.TopRight);
        painter.Text(painter.Fit(Hint(hovered, offPitch), Width - 260, 14), (Width / 2 - 20, 6), 14, Settings.FaintTextColour,
                     Anchor.MidTop);
        if (_selected != null)
            DrawPanel(painter);
        foreach (var widget in Widgets)
            widget.Draw(painter);
    }

    private string Hint(string? hovered, bool offPitch)
    {
        if (_placingBall)
            return "Click a tile to put the ball there";
        if (hovered != null)
            return $"{hovered}: " + (offPitch ? "every destination is off the pitch from here" : ActionShape.Describe(Settings, hovered));
        if (_note != "")
            return _note;
        if (_selected != null && _presetsOpen)
            return "Click a preset to give it to this player";
        if (_selected != null)
            return "Hover over an action to see where it goes; click a slot to choose its action";
        if (BothTeams)
            return "Drag players or the ball; click a player to see and edit their actions";
        int count = PastHalfway().Count;
        if (count > 0)
            return $"{count} player{(count > 1 ? "s start" : " starts")} on or past the halfway line: drag them back into your half";
        return "Drag your players to where they start in your half; click one to edit their actions";
    }

    /// <summary>The tiles players can't start on (on or past the halfway line): shaded.</summary>
    private List<Hex> OutOfHalf(Board board) =>
        [.. board.Tiles.Where(tile => !SettingsEditing.InOwnHalf(Settings, _teams[0], tile.Coord)).Select(tile => tile.Coord)];

    private void DrawPanel(Painter painter)
    {
        int x = Panel.Left;
        var back = Panel;
        back.Inflate(6, 4);
        painter.Rect(Settings.BackgroundColour, back, radius: 8);
        painter.Rect(Settings.MidGrey, back, 1, 8);
        string who = IsKeeper ? "keeper" : "player";
        painter.Text($"{Settings.TeamNames[SelectedTeam]} {who}", (x, Panel.Top + 2), 16, bold: true);
        if (_picking == null && !_presetsOpen)      // beside the number box
            painter.Text("No.", (Panel.Right - 98, Panel.Top + 12), 14, anchor: Anchor.MidRight);
        if (_picking != null)
        {
            DrawPicker(painter);
            return;
        }
        if (_presetsOpen)
        {
            DrawPresets(painter);
            return;
        }
        painter.Text("Base actions", (x, 92), 14, bold: true);
        var baseActions = BaseActions();
        for (int i = 0; i < baseActions.Count; i++)
            ActionRows.Draw(painter, BaseRect(i), baseActions[i], Settings.ButtonDisabledColour, Settings.TextColour);
        var slots = Slots();
        painter.Text($"Slots ({slots.Count} of {Settings.ActionSlots})", (x, 212), 14, bold: true);
        painter.Text("click to choose, drag to reorder", (Panel.Right, 214), 12, Settings.FaintTextColour, Anchor.TopRight);
        int? dragging = _slotDrag is { } drag && Distance(drag.Start, _mouse) > 6 ? drag.Index : null;
        for (int i = 0; i < Settings.ActionSlots; i++)
        {
            var rect = SlotRect(i);
            if (i < slots.Count && i != dragging)
                ActionRows.Draw(painter, rect, slots[i], Settings.ButtonColour, Settings.ButtonTextColour);
            else
            {
                painter.Rect(Settings.StripeColour, rect, radius: 6);
                painter.Rect(Settings.MidGrey, rect, 1, 6);
                if (i == slots.Count || i == dragging)
                    painter.Text(i == slots.Count ? "+ choose an action" : "", (rect.Left + 10, rect.Center.Y), 13,
                                 Settings.FaintTextColour, Anchor.MidLeft);
            }
            if (dragging != null && SlotAt(_mouse) == i)
                painter.Rect(Settings.SelectedColour, rect, 3, 6);
        }
        if (dragging is { } index)
        {
            // pygame's rect.center = mouse: the left and top go back by half the size, rounded down
            var rect = new Rectangle(_mouse.X - (Panel.Width - 40) / 2, _mouse.Y - 24 / 2, Panel.Width - 40, 24);
            var (fill, text) = Boxes.Colours(Settings, active: true);
            ActionRows.Draw(painter, rect, slots[index], fill, text);
        }
    }

    private void DrawPresets(Painter painter)
    {
        int x = Panel.Left;
        painter.Text("Presets", (x + 78, 98), 15, anchor: Anchor.MidLeft, bold: true);
        var presets = Settings.ActionPresets;
        if (presets.Count == 0)
            painter.Wrapped("No presets yet. Fill a player's slots, then use Save as preset.",
                            new(x, PresetTop + 4, Panel.Width, 60), 14, Settings.FaintTextColour);
        painter.Clip(_presetList.Rect);
        int width = _presetList.Bar.Left - 4 - x;
        int index = 0;
        foreach (var (name, names) in presets)
        {
            int top = _presetList.RowTop(index++);
            if (top + PresetRow < PresetTop || top > PresetBottom)
                continue;
            var row = new Rectangle(x, top, width, PresetRow - 4);
            bool hovered = row.Contains(_mouse) && PresetRowAt(_mouse) is { Key: null };
            painter.Rect(Settings.StripeColour, row, radius: 6);
            if (hovered)
                painter.Rect(Settings.SelectedColour, row, 2, 6);
            var buttons = PresetButtonRects(top);
            int room = buttons.Values.Min(rect => rect.Left) - x - 14;
            painter.Text(painter.Fit(name, room, 15, true), (x + 8, top + 6), 15, bold: true);
            string listed = names.Count > 0 ? string.Join(", ", names) : "(no actions)";
            painter.Text(painter.Fit(listed, width - 16, 12), (x + 8, top + 28), 12, Settings.FaintTextColour);
            foreach (var (key, label, _) in PresetButtons)
            {
                bool armed = PresetArmed(name, key);
                painter.DrawBox(buttons[key], armed ? "Sure?" : label, Boxes.Colours(Settings, active: armed), 11);
            }
        }
        painter.Clip(null);
        _presetList.DrawBar(painter);
        painter.Wrapped("Click a preset to give it to this player (it replaces their slots).",
                        new(x, 482, Panel.Width, 40), 12, Settings.FaintTextColour);
    }

    private void DrawPicker(Painter painter)
    {
        int x = Panel.Left;
        var slots = Slots();
        int picking = _picking!.Value;
        string what = picking < slots.Count ? $"replacing {slots[picking]}" : "empty";
        painter.Text($"Slot {picking + 1} ({what})", (x + 78, 98), 13, Settings.FaintTextColour, Anchor.MidLeft);
        foreach (var (tag, rect) in FilterRects())
        {
            bool on = _filter.Contains(tag);
            painter.DrawPill(rect, tag, FilterSize, faded: _filter.Count > 0 && !on, outline: on);
        }
        painter.Clip(_list.Rect);
        foreach (var (name, rect) in RowRects())
        {
            bool elsewhere = slots.Contains(name) && slots.IndexOf(name) != picking;
            var colours = slots.Contains(name) && slots.IndexOf(name) == picking
                ? Boxes.Colours(Settings, active: true) : Boxes.Colours(Settings, enabled: !elsewhere);
            ActionRows.Draw(painter, rect, name, colours.Fill, colours.Text, elsewhere);
            if (rect.Contains(_mouse))
                painter.Rect(Settings.SelectedColour, rect, 2, 6);
        }
        painter.Clip(null);
        _list.DrawBar(painter);
        if (Shown().Count == 0)
            painter.Text("No actions have " + (_filter.Count == 1 ? "that tag" : "all of those tags"), (x + 6, ListTop + 8), 14,
                         Settings.FaintTextColour);
        painter.Text("Greyed out: in another slot (picking it moves it here)", (x, 482), 12, Settings.FaintTextColour);
        painter.Text("Random picks from the list above (tick tags to narrow it)", (x, 498), 12, Settings.FaintTextColour);
    }
}
