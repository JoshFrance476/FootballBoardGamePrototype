using FootballGame.Core;
using FootballGame.Ui;
using Microsoft.Xna.Framework;
using Game = FootballGame.Core.Game;

namespace FootballGame.Drawing;

/// <summary>Draws the match: the pitch, the score, whose turn it is, the action buttons, the tooltip and the
/// full-time box. The UI half of render.Renderer.
///
/// The match is laid out in pixels (the painter's view is View.Pixels), with the sizes picked for the
/// window (<see cref="Sizes.ForMatch"/>).</summary>
public sealed class MatchPainter(Painter painter, Settings settings, Sizes sizes, PitchPainter pitch)
{
    private readonly MatchLayout _layout = new(settings, sizes);

    public MatchLayout Layout => _layout;
    public PitchPainter Pitch => pitch;

    private int U(double size) => sizes.U(size);

    /// <summary>Like Python's capitalize(): a capital first letter, and the rest small.</summary>
    public static string Capitalised(string text) =>
        text == "" ? "" : char.ToUpperInvariant(text[0]) + text[1..].ToLowerInvariant();

    /// <summary>Everything.</summary>
    /// <param name="game">The match.</param>
    /// <param name="aiTurn">A computer team is playing, so the End turn button says so instead.</param>
    /// <param name="highlight">A tile to mark as the computer's choice.</param>
    /// <param name="fullTime">The full-time box's choices and extra lines, if not the usual ones.</param>
    /// <param name="route">The hovered move's route to show.</param>
    /// <param name="motion">What's on its way somewhere. Default: everything is where the game says it is.</param>
    public void Draw(Game game, bool aiTurn = false, Hex? highlight = null,
                     (IReadOnlyList<string> Choices, IReadOnlyList<string> Lines)? fullTime = null, HoverRoute? route = null,
                     PitchPainter.InMotion? motion = null)
    {
        painter.Fill(settings.BackgroundColour);
        var targets = game.Options.Keys.ToHashSet();
        var previews = game.PreviewOptions.Keys.Where(coord => !targets.Contains(coord)).ToHashSet();  // shown, not clickable
        var steps = game.SelectedStepTargets.ToHashSet();
        var borders = new List<(Hex, TileBorder)>();
        foreach (var tile in game.Board.Tiles)
            if (pitch.BorderOf(tile, game.Selected, targets, highlight, steps, previews) is { } border)
                borders.Add((tile.Coord, border));
        pitch.DrawBoard(game.Board, borders, ball: motion?.Ball, players: false, sliding: motion?.Players);
        pitch.DrawPlayerPreviews(game);
        pitch.DrawRoute(route);
        pitch.DrawPlayers(game.Board, ball: motion?.Ball, sliding: motion?.Players);
        pitch.DrawBallPreviews(game);
        painter.PitchDone(pitch.Layout);
        DrawScore(game);
        DrawTurnInfo(game);
        DrawActionButtons(game);
        DrawEndTurnButton(game, aiTurn);
        if (game.Over)
        {
            var (choices, lines) = fullTime ?? (MatchLayout.FullTimeChoices, []);
            DrawFullTime(game, choices, lines);
        }
    }

    /// <summary>The score at the top, and the turn at the top right if there's a limit.</summary>
    public void DrawScore(Game game)
    {
        var names = settings.TeamNames;
        string label = $"{names.Home}  {game.Score[Team.Home]}  -  {game.Score[Team.Away]}  {names.Away}";
        painter.Text(label, (sizes.Screen.X / 2, sizes.ScoreY), sizes.ButtonFont, anchor: Anchor.MidTop);
        if (game.TurnLimit is { } limit)
        {
            string clock = game.Over ? "Full time" : $"Turn {game.TurnNumber} of {limit}";
            painter.Text(clock, (sizes.Screen.X - U(10), sizes.ScoreY), sizes.ButtonFont, anchor: Anchor.TopRight);
        }
    }

    /// <summary>Whose turn it is, what they have left underneath, and the status message beside it.</summary>
    private void DrawTurnInfo(Game game)
    {
        if (game.Over)
            return;
        var at = sizes.UiPosition;
        var team = painter.Text(settings.TeamNames[game.ActiveTeam], at, sizes.Font);
        painter.Text($"Actions left: {game.ActionsRemaining}    Steps left: {game.StepsLeft}", (at.X, team.Bottom),
                     sizes.ButtonFont);
        if (game.Status != "")
            painter.Text(game.Status, (team.Right + U(20), MatchLayout.Centre(team).Y), sizes.ButtonFont,
                         anchor: Anchor.MidLeft);
    }

    // --- Buttons ---

    /// <summary>A button with a label that fits (render.draw_button).</summary>
    public void DrawButton(Rectangle rect, string label, Colour fill, Colour text)
    {
        painter.Rect(fill, rect, radius: sizes.ButtonRadius);
        painter.FitLabel(label, text, MatchLayout.Inflate(rect, -2 * sizes.ButtonPadding, -2 * sizes.ButtonPadding),
                         sizes.ButtonFont, MatchLayout.Centre(rect));
    }

    private (Colour Fill, Colour Text) ButtonColours(Game game, string action) =>
        action == game.ChosenAction ? (settings.ButtonActiveColour, settings.ButtonActiveTextColour)
        : game.CanUse(action) ? (settings.ButtonColour, settings.ButtonTextColour)
        : (settings.ButtonDisabledColour, settings.ButtonDisabledTextColour);

    private void DrawActionButtons(Game game)
    {
        foreach (var (name, rect) in _layout.ActionButtons(game))
        {
            var (fill, text) = ButtonColours(game, name);
            painter.Rect(fill, rect, radius: sizes.ButtonRadius);
            var tags = settings.Actions.TryGetValue(name, out var action) ? ActionBuilding.TagsOf(action)
                                                                          : ActionBuilding.TagsOf(new());
            int tagsBottom = DrawButtonTags(rect, tags, faded: fill == settings.ButtonDisabledColour);
            var area = MatchLayout.Inflate(new(rect.Left, tagsBottom, rect.Width, rect.Bottom - tagsBottom),
                                           -2 * sizes.ButtonPadding, -U(2));
            painter.FitLabel(Capitalised(name), text, area, sizes.ButtonFont, MatchLayout.Centre(area));
        }
    }

    /// <summary>An action's tags across the top of its button, as pills, with smaller text if need be, or plain
    /// colour bars if even the smallest won't fit. Returns the y just below them.</summary>
    private int DrawButtonTags(Rectangle rect, List<string> tags, bool faded)
    {
        int top = rect.Top + U(4);
        if (tags.Count == 0)
            return top;
        int room = rect.Width - U(8);
        foreach (int fontSize in new[] { 12, 11, 10, 9, 8 })
        {
            int size = U(fontSize);
            var (pad, gap) = fontSize >= 11 ? (U(10), U(3)) : (U(6), U(2));
            var widths = tags.Select(tag => painter.TextSize(tag, size).X + pad).ToList();
            int total = widths.Sum() + gap * (tags.Count - 1);
            if (total > room)
                continue;
            int height = painter.FontHeight(size) + 1;
            int x = MatchLayout.Centre(rect).X - HexMath.FloorDiv(total, 2);
            for (int i = 0; i < tags.Count; i++)
            {
                painter.DrawPill(new(x, top, widths[i], height), tags[i], size, faded);
                x += widths[i] + gap;
            }
            return top + height;
        }
        // Too narrow for any text: a colour bar for each tag
        double width = (double)(room - U(2) * (tags.Count - 1)) / tags.Count;
        for (int i = 0; i < tags.Count; i++)
        {
            int left = (int)Math.Round(rect.Left + U(4) + i * (width + U(2)), MidpointRounding.ToEven);
            var bar = new Rectangle(left, top, Math.Max(2, (int)Math.Round(width, MidpointRounding.ToEven)), U(6));
            painter.DrawPill(bar, "", U(8), faded);
        }
        return top + U(6);
    }

    private void DrawEndTurnButton(Game game, bool aiTurn)
    {
        var disabled = (settings.ButtonDisabledColour, settings.ButtonDisabledTextColour);
        var (label, (fill, text)) =
            game.Over ? ("Full time", disabled)
            : aiTurn ? ("AI's turn", disabled)
            // Highlighted once the team has nothing left to do
            : game.ActionsRemaining == 0 && game.StepsLeft == 0
                ? ("End turn", (settings.ButtonActiveColour, settings.ButtonActiveTextColour))
                : ("End turn", (settings.ButtonColour, settings.ButtonTextColour));
        DrawButton(_layout.EndTurnButton, label, fill, text);
    }

    // --- Boxes over the pitch ---

    /// <summary>A small box of lines of text just below and right of a point (the mouse), kept on the
    /// screen.</summary>
    public void DrawTooltip(IReadOnlyList<string> lines, Point at)
    {
        if (lines.Count == 0)
            return;
        int size = sizes.TooltipFont;
        var measured = lines.Select(line => painter.TextSize(line, size)).ToList();
        int pad = U(8), gap = U(2);
        int width = measured.Max(text => text.X) + 2 * pad;
        int height = measured.Sum(text => text.Y) + gap * (lines.Count - 1) + 2 * pad;
        int x = at.X + U(16), y = at.Y + U(18);
        if (x + width > sizes.Screen.X - U(4))
            x = at.X - U(8) - width;
        if (y + height > sizes.Screen.Y - U(4))
            y = at.Y - U(8) - height;
        // Kept on the screen as pygame's clamp_ip does: centred if it's too big, otherwise moved in
        static int Clamp(int start, int length, int room) =>
            length >= room ? room / 2 - length / 2 : Math.Clamp(start, 0, room - length);
        var box = new Rectangle(Clamp(x, width, sizes.Screen.X), Clamp(y, height, sizes.Screen.Y), width, height);
        painter.Rect(settings.FullTimePanelColour, box, radius: U(6));
        painter.Rect(settings.TooltipBorderColour, box, Math.Max(1, U(1)), U(6));
        int top = box.Top + pad;
        for (int i = 0; i < lines.Count; i++)
        {
            painter.Text(lines[i], (box.Left + pad, top), size);
            top += measured[i].Y + gap;
        }
    }

    /// <summary>Dim the screen and show the result, any extra lines, and the choices.</summary>
    public void DrawFullTime(Game game, IReadOnlyList<string> choices, IReadOnlyList<string> lines)
    {
        painter.Fill(settings.FullTimeShade);
        var panel = _layout.FullTimePanel(lines.Count);
        painter.Rect(settings.FullTimePanelColour, panel, radius: sizes.ButtonRadius * 2);
        int middle = MatchLayout.Centre(panel).X;
        painter.Text("Full time", (middle, panel.Top + U(20)), sizes.Font, anchor: Anchor.MidTop);
        painter.Text(game.ResultText, (middle, panel.Top + U(60)), sizes.ButtonFont, anchor: Anchor.MidTop);
        for (int i = 0; i < lines.Count; i++)
            painter.Text(lines[i], (middle, panel.Top + U(60) + (i + 1) * U(MatchLayout.FullTimeLineHeight)),
                         sizes.ButtonFont, anchor: Anchor.MidTop);
        foreach (var (name, rect) in _layout.FullTimeButtons(choices, lines.Count))
            DrawButton(rect, Capitalised(name), settings.ButtonColour, settings.ButtonTextColour);
    }
}
