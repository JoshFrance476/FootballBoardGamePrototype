using FootballGame.Core;
using Microsoft.Xna.Framework;
using Game = FootballGame.Core.Game;

namespace FootballGame.Drawing;

/// <summary>Where the match's buttons and boxes are, in pixels. Drawing and clicks both use it, so they always
/// agree. A port of the layout functions in render.py, with the match's sizes.</summary>
public sealed class MatchLayout(Settings settings, Sizes sizes)
{
    public static readonly string[] FullTimeChoices = ["play again", "quick play menu", "quit"];

    /// <summary>Each extra line of text in the full-time box (the ranking change...) makes it this much
    /// taller, for 800 x 600.</summary>
    public const int FullTimeLineHeight = 24;

    public Sizes Sizes => sizes;

    /// <summary>pygame's Rect.inflate: the size changes by the amounts, and the corner moves by half of them,
    /// rounded towards zero as C does.</summary>
    public static Rectangle Inflate(Rectangle rect, int x, int y) =>
        new(rect.X - x / 2, rect.Y - y / 2, rect.Width + x, rect.Height + y);

    /// <summary>pygame's Rect.center: halves rounded towards zero, as C does.</summary>
    public static Point Centre(Rectangle rect) => new(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);

    /// <summary>A rect of a size with its middle on a point, as pygame places one.</summary>
    public static Rectangle CentredOn(Point centre, int width, int height) =>
        new(centre.X - width / 2, centre.Y - height / 2, width, height);

    /// <summary>The top of the bottom row of buttons.</summary>
    public int ButtonRowY => sizes.Screen.Y - sizes.ButtonMargin - sizes.Button.Y;

    /// <summary>The top of the row above it: the base actions.</summary>
    public int BaseRowY => ButtonRowY - sizes.ButtonGap - sizes.Button.Y;

    /// <summary>One row of buttons from the left: full size if they fit, otherwise narrower so they share the
    /// screen's width.</summary>
    private List<(string Name, Rectangle Rect)> ButtonRow(List<string> names, int y)
    {
        if (names.Count == 0)
            return [];
        int available = sizes.Screen.X - 2 * sizes.ButtonMargin;
        int width = Math.Min(sizes.Button.X, HexMath.FloorDiv(available - sizes.ButtonGap * (names.Count - 1), names.Count));
        return [.. names.Select((name, i) =>
            (name, new Rectangle(sizes.ButtonMargin + i * (width + sizes.ButtonGap), y, width, sizes.Button.Y)))];
    }

    /// <summary>The selected player's action buttons: their base actions on the upper row, and the actions in
    /// their slots on the bottom one.</summary>
    public List<(string Name, Rectangle Rect)> ActionButtons(Game game)
    {
        var names = game.AvailableActions;
        if (names.Count == 0)
            return [];
        var baseList = game.Selected!.Player!.IsKeeper ? settings.KeeperBaseActions : settings.BaseActions;
        return [.. ButtonRow([.. names.Where(baseList.Contains)], BaseRowY),
                .. ButtonRow([.. names.Where(name => !baseList.Contains(name))], ButtonRowY)];
    }

    /// <summary>The action button under a point, if any.</summary>
    public string? ActionAt(Point point, Game game) =>
        ActionButtons(game).FirstOrDefault(button => button.Rect.Contains(point)).Name;

    /// <summary>The End turn button, at the right end of the status line, leaving the whole bottom row for
    /// action buttons.</summary>
    public Rectangle EndTurnButton =>
        new(sizes.Screen.X - sizes.ButtonMargin - sizes.Button.X, sizes.UiPosition.Y, sizes.Button.X, sizes.Button.Y);

    /// <summary>The full-time box, in the middle of the screen, taller for extra lines of text under the
    /// result.</summary>
    public Rectangle FullTimePanel(int extraLines = 0) => CentredOn(
        new(sizes.Screen.X / 2, sizes.Screen.Y / 2),
        sizes.FullTimePanel.X, sizes.FullTimePanel.Y + extraLines * sizes.U(FullTimeLineHeight));

    /// <summary>The choices, side by side along the bottom of the full-time box.</summary>
    public List<(string Name, Rectangle Rect)> FullTimeButtons(IReadOnlyList<string> choices, int extraLines = 0)
    {
        var panel = FullTimePanel(extraLines);
        var (width, height) = (sizes.Button.X, sizes.Button.Y);
        int gap = sizes.ButtonGap * 2;
        int total = choices.Count * width + (choices.Count - 1) * gap;
        int y = panel.Bottom - height - sizes.U(20);
        int left = Centre(panel).X - HexMath.FloorDiv(total, 2);
        return [.. choices.Select((name, i) => (name, new Rectangle(left + i * (width + gap), y, width, height)))];
    }

    /// <summary>The full-time choice under a point, if any.</summary>
    public string? FullTimeChoiceAt(Point point, IReadOnlyList<string> choices, int extraLines = 0) =>
        FullTimeButtons(choices, extraLines).FirstOrDefault(button => button.Rect.Contains(point)).Name;
}
