using FootballGame.Core;
using FootballGame.Sprites;
using Microsoft.Xna.Framework;

namespace FootballGame.Drawing;

/// <summary>The sizes and positions in the settings, for whatever's being drawn.
///
/// The settings are for an 800 x 600 screen. Menus use them as they are, and their View enlarges everything.
/// The match is laid out in the window's own pixels, so it uses bigger ones.</summary>
public sealed class Sizes
{
    /// <summary>The bottom of the match's rewind buttons, under the score. The pitch starts below them.</summary>
    private const int RewindBarBottom = 68;

    /// <summary>How much bigger than in the settings.</summary>
    public required double Scale { get; init; }
    /// <summary>The size of the screen they're laid out for.</summary>
    public required Point Screen { get; init; }
    /// <summary>Whose turn it is and what's left. The status message follows it.</summary>
    public required Point UiPosition { get; init; }

    public required int ScoreY { get; init; }
    public required Point Button { get; init; }
    public required int ButtonGap { get; init; }
    public required int ButtonMargin { get; init; }
    public required int ButtonRadius { get; init; }
    public required int ButtonPadding { get; init; }
    public required int ButtonFont { get; init; }
    public required int Font { get; init; }
    public required int TooltipFont { get; init; }
    public required Point FullTimePanel { get; init; }
    public required int Hex { get; init; }
    public required int HexGap { get; init; }

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.ToEven);

    /// <summary>A size or position for 800 x 600, in these sizes.</summary>
    public int U(double size) => Round(size * Scale);

    public static Sizes ForMenus(Settings settings) =>
        Scaled(settings, 1, new(settings.ScreenSize.X, settings.ScreenSize.Y));

    public static Sizes ForMatch(Settings settings, Point canvas, double scale) => Scaled(settings, scale, canvas);

    private static Sizes Scaled(Settings settings, double scale, Point screen)
    {
        int S(int size) => Round(size * scale);
        Point P(Pair size) => new(S(size.X), S(size.Y));
        return new()
        {
            Scale = scale,
            Screen = screen,
            // The turn info keeps its distance from the bottom, because the buttons are below it
            UiPosition = new(S(settings.UiPosition.X), screen.Y - S(settings.ScreenSize.Y - settings.UiPosition.Y)),
            ScoreY = S(settings.ScoreY),
            Button = P(settings.ButtonSize),
            ButtonGap = S(settings.ButtonGap),
            ButtonMargin = S(settings.ButtonMargin),
            ButtonRadius = S(settings.ButtonRadius),
            ButtonPadding = S(settings.ButtonPadding),
            ButtonFont = S(settings.ButtonFontSize),
            Font = S(settings.FontSize),
            TooltipFont = S(settings.TooltipFontSize),
            FullTimePanel = P(settings.FullTimePanelSize),
            Hex = S(settings.HexSize),
            HexGap = S(settings.HexGap),
        };
    }

    /// <summary>The space for the pitch, between the score and the turn info.</summary>
    public Rectangle PitchSpace
    {
        get
        {
            int top = Math.Max(ScoreY + U(22), U(RewindBarBottom + 4));
            return new(U(10), top, Screen.X - U(20), UiPosition.Y - U(2) - top);
        }
    }

    /// <summary>How big to draw the match on a canvas: the art's scale, and the rest's.
    ///
    /// The art gets the biggest whole number that fits with the rest at MATCH_UI_MIN_SCALE or more. The
    /// rest gets the room that's left, up to MATCH_UI_SCALE. Both settings are for a canvas 1080 pixels
    /// high, and change in proportion on others.</summary>
    public static (int Art, double Ui) PickMatchScales(Settings settings, SpriteLibrary sprites, Point canvas)
    {
        double most = settings.MatchUiScale * canvas.Y / 1080, least = settings.MatchUiMinScale * canvas.Y / 1080;
        if (!PitchLayout.CanUseArt(settings, sprites))
            return (1, most);
        var art = sprites.PitchSize;
        // What the score and rewind buttons take above the pitch, and the turn info and buttons below it
        int uiHeight = RewindBarBottom + 4 + (settings.ScreenSize.Y - settings.UiPosition.Y) + 2;
        int top = Math.Max(1, Math.Min(canvas.Y / art.Y, canvas.X / art.X));
        for (int scale = Math.Min(top, settings.SpriteScale ?? top); scale > 0; scale--)
        {
            double room = Math.Min((double)(canvas.Y - art.Y * scale) / uiHeight, (canvas.X - art.X * scale) / 20.0);
            double ui = Math.Min(most, room);
            if (ui >= least || scale == 1)
                return (scale, Math.Max(0.5, ui));
        }
        return (1, Math.Max(0.5, most));
    }
}
