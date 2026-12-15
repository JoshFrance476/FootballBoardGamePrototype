using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>A page of the game. It's laid out for 800 x 600 and enlarged to fill the window, unless it's
/// native: drawn in the window's own pixels, like the match.</summary>
public abstract class Screen(App app)
{
    // The layout every menu screen is made for (SCREEN_SIZE)
    protected const int Width = 800, Height = 600;
    protected const int TitleSize = 40;
    protected static readonly Rectangle BackRect = new(20, Height - 56, 120, 40);

    protected App App { get; } = app;
    protected Core.Settings Settings => App.Settings;

    /// <summary>The first widget that uses an event gets it.</summary>
    protected List<IWidget> Widgets { get; } = [];

    protected virtual string Title => "";
    public virtual bool IsNative => false;

    /// <summary>The screen this one is drawn over, if it doesn't fill the window itself.</summary>
    public virtual Screen? Under => null;

    /// <summary>Use an event. True if it did.</summary>
    public virtual bool Handle(InputEvent input)
    {
        foreach (var widget in Widgets.ToList())        // a click can change the list
            if (widget.Handle(input))
                return true;
        if (!input.Pressed(Key.Escape))
            return false;
        Back();
        return true;
    }

    protected virtual void Back() => App.Pop();

    /// <summary>The pitch drawn in this screen's layout units (render.sprite_drawing): the art at the biggest whole
    /// scale that fits the space, or coloured hexes.</summary>
    /// <param name="space">Where it fits. Null = between the score and the turn info.</param>
    internal PitchPainter Pitch(Rectangle? space = null)
    {
        var painter = App.Painter;
        var layout = new PitchLayout(Settings, App.Sprites, painter.View, Sizes.ForMenus(Settings), space);
        return new PitchPainter(painter, Settings, App.Sprites, layout);
    }

    /// <summary>Whether the settings can be played with (menu.check_config): why not, or null, and any notes
    /// about them.</summary>
    internal (string? Error, List<string> Notes) CheckSettings()
    {
        try
        {
            return (null, Core.SettingsValidation.Validate(Settings));
        }
        catch (Core.SettingsException error)
        {
            return (error.Message, []);
        }
    }

    /// <summary>How many pixels one of the art's pixels is drawn as, and where one has its top-left corner. For
    /// effects that line up with the art. Usually the match's size, so they look the same on every screen.</summary>
    internal virtual (int Size, Point Corner) ArtPixels() =>
        (Sizes.PickMatchScales(Settings, App.Sprites, App.Painter.Size).Art, Point.Zero);

    /// <summary>Called 60 times a second while it's the top screen.</summary>
    public virtual void Update()
    {
    }

    /// <summary>Draw it. The background, or the screen under it, is already there.</summary>
    public virtual void Draw(Painter painter)
    {
        if (Title != "")
            painter.Text(Title, (Width / 2, 16), TitleSize, anchor: Anchor.MidTop);
        foreach (var widget in Widgets)
            widget.Draw(painter);
    }
}
