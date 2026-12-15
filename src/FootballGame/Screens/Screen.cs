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
