using FootballGame.Drawing;
using FootballGame.Effects;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame;

/// <summary>The game's end of the effects layer: the keys, the panel, and what the effects are told about a
/// frame. F9 turns effects on and off, and F10 shows the panel.
///
/// This folder and the calls in App are all that the game knows about effects.</summary>
internal sealed class GameEffects : IDisposable
{
    private readonly App _app;
    private readonly EffectsPanel _panel;

    /// <param name="app">The game.</param>
    /// <param name="folder">Where presets are saved, and how things were left.</param>
    public GameEffects(App app, string folder)
    {
        _app = app;
        Layer = new(app.GraphicsDevice);
        Presets = new(Layer, folder);
        Presets.LoadCurrent();
        _panel = new(this, app.Painter);
    }

    public EffectsLayer Layer { get; }
    public Presets Presets { get; }
    public bool PanelOpen { get; private set; }

    /// <summary>Use an event before the game sees it. True if it did.</summary>
    public bool Handle(InputEvent input)
    {
        if (input.Pressed(Key.F9))
        {
            Layer.On = !Layer.On;
            SaveCurrent();
        }
        else if (input.Pressed(Key.F10))
            ShowPanel(!PanelOpen);
        else
            return PanelOpen && _panel.Handle(input);
        return true;
    }

    public void ShowPanel(bool open)
    {
        PanelOpen = open;
        if (!open)
            SaveCurrent();
    }

    /// <summary>Draw a frame of the game with the effects, then the panel, which they leave alone.</summary>
    public void Draw(Action paint)
    {
        var painter = _app.Painter;
        painter.AfterPitch = !Layer.WantsPitch ? null
            : pitch => Layer.DrawPitch(WithOverhang(pitch), new()
            {
                Ground = pitch.Area,
                ArtPixel = pitch.ArtScale, ArtCorner = pitch.Field,
                Bend = pitch.Bend, Background = Background(painter),
            });
        painter.AfterGround = !Layer.WantsGround ? null
            : (pitch, standing) => Layer.DrawGround(pitch.Area, new()
            {
                ArtPixel = pitch.ArtScale, ArtCorner = pitch.Field,
                Bend = pitch.Bend, Background = Background(painter),
                Objects = [.. standing.Select(each => Object(each, pitch.ArtScale))],
            });
        Layer.Draw(painter.Size, Scene, paint);
        painter.AfterPitch = null;
        painter.AfterGround = null;
        if (!PanelOpen)
            return;
        painter.Begin();
        _panel.Draw();
        painter.End();
    }

    /// <summary>The pitch and what sticks up out of it, so a corner flag isn't cut in two where the effects stop.</summary>
    private static Rectangle WithOverhang(PitchLayout pitch) =>
        new(pitch.Area.X, pitch.Area.Y - pitch.Overhang, pitch.Area.Width, pitch.Area.Height + pitch.Overhang);

    private static Color Background(Painter painter)
    {
        var colour = painter.Settings.BackgroundColour;
        return new(colour.R, colour.G, colour.B);
    }

    private static SceneObject Object(Standing thing, int scale)
    {
        var (sprite, at) = (thing.Sprite, thing.At);
        var corner = thing.DrawnAt - new Point(sprite.Pivot.X * scale, sprite.Pivot.Y * scale);
        // If it's in the air, this is still the ground below it, so its shadow falls further away
        int foot = at.Y + (sprite.Bottom - sprite.Pivot.Y - thing.FootRise) * scale;
        return new(sprite.Texture, new(corner, new(sprite.Size.X * scale, sprite.Size.Y * scale)), new(at.X, foot));
    }

    private Scene Scene()
    {
        // The screen that fills the window: a pause menu or note box is over another one
        var screen = _app.Top;
        while (screen?.Under is { } under)
            screen = under;
        var (size, corner) = screen?.ArtPixels() ?? (1, Point.Zero);
        return new() { ArtPixel = size, ArtCorner = corner };
    }

    private void SaveCurrent()
    {
        try
        {
            Presets.SaveCurrent();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // It only means they start off as they were last time
        }
    }

    public void Dispose()
    {
        SaveCurrent();
        Layer.Dispose();
    }
}
