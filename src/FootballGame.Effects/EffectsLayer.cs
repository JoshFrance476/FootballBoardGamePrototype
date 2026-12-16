using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Effects;

/// <summary>Sits between the game and the window. The game draws its frame as usual, but onto a picture, and each
/// effect that's on changes the picture in turn. When it's off, the game draws straight to the window.
///
/// Effects that are only for the pitch are used part of the way through the frame, when the pitch is finished but
/// nothing has been drawn over it yet (<see cref="DrawPitch"/>). Effects on the ground are used before that, before
/// the players are drawn (<see cref="DrawGround"/>).</summary>
public sealed class EffectsLayer : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly SpriteBatch _batch;
    private readonly Canvas _frame, _even, _odd;
    private readonly Canvas _pitch, _pitchEven, _pitchOdd, _pitchChanged;
    private readonly BesidePitch _beside;
    private bool _drawing;      // the game is drawing its frame on _frame

    public EffectsLayer(GraphicsDevice device)
    {
        _device = device;
        _batch = new(device);
        // The frame has to keep what's on it while the pitch's effects are worked out
        (_frame, _even, _odd) = (new(device, keeps: true), new(device), new(device));
        (_pitch, _pitchEven, _pitchOdd, _pitchChanged) = (new(device), new(device), new(device), new(device));
        _beside = new(device);
        Effects = [Tilt = new(device), new Shadows(device), new Smoothing(device), new Crt(device), new Glow(device)];
    }

    /// <summary>The switch for all of it.</summary>
    public bool On { get; set; }

    /// <summary>The one the game has to know about, as what stands on the ground has to move with it.</summary>
    public Tilt Tilt { get; }

    /// <summary>How the ground is bent now. Null = it's flat.</summary>
    public Bend? Bend => On ? Tilt.Bend : null;

    /// <summary>Every effect, in the order they're used: the ground is tilted before shadows fall on it, and smoothing
    /// comes before the scanlines, so it doesn't blur them.</summary>
    public IReadOnlyList<ScreenEffect> Effects { get; }

    /// <summary>Draw a frame.</summary>
    /// <param name="size">The window's size in pixels.</param>
    /// <param name="scene">What the effects can know about the frame. Only asked for if they're on.</param>
    /// <param name="paint">Draws the game.</param>
    public void Draw(Point size, Func<Scene> scene, Action paint)
    {
        if (!On || !Effects.Any(effect => effect.On) || size.X < 1 || size.Y < 1)
        {
            paint();
            return;
        }

        // Where the game would have drawn: the window, unless something else is being drawn on
        var window = _device.GetRenderTargets().FirstOrDefault().RenderTarget as RenderTarget2D;
        var picture = _frame.Get(size);
        _device.SetRenderTarget(picture);
        _drawing = true;
        try
        {
            paint();
        }
        finally
        {
            _drawing = false;
        }

        var effects = OnFor(Stage.Screen);
        if (effects.Count == 0)     // they were all for the pitch
            ScreenEffect.Fill(_batch, picture, window, size, null, SamplerState.PointClamp);
        else
            Run(effects, picture, scene() with { WindowHeight = size.Y }, window, _even, _odd);
    }

    /// <summary>There are effects on that are only for the pitch, so DrawPitch is needed.</summary>
    public bool WantsPitch => On && OnFor(Stage.Pitch).Count > 0;

    /// <summary>There are effects on the ground, so DrawGround is needed.</summary>
    public bool WantsGround => On && OnFor(Stage.Ground).Count > 0;

    /// <summary>Use the pitch's effects on what's been drawn so far. Call it while the game is drawing its frame, once
    /// the pitch is finished, and with nothing waiting to be drawn.</summary>
    /// <param name="area">Where the pitch is, in the window's pixels, and anything sticking out of it.</param>
    /// <param name="scene">What the effects can know, with positions in the window's pixels.</param>
    public void DrawPitch(Rectangle area, Scene scene) => DrawPart(Stage.Pitch, area, scene);

    /// <summary>Use the effects on the ground, the same way. Call it before drawing the things standing on it, with
    /// them in the scene.</summary>
    public void DrawGround(Rectangle area, Scene scene) => DrawPart(Stage.Ground, area, scene);

    private void DrawPart(Stage stage, Rectangle area, Scene scene)
    {
        var effects = OnFor(stage);
        if (!_drawing || !On || effects.Count == 0
            || _device.GetRenderTargets().FirstOrDefault().RenderTarget is not RenderTarget2D frame)
            return;
        area = Rectangle.Intersect(area, frame.Bounds);
        if (area.IsEmpty)
            return;

        // The effects get a picture of just the pitch, so darker corners are the pitch's, and glow stays on it
        var size = area.Size;
        var pitch = _pitch.Get(size);
        Copy(frame, area, pitch, new(Point.Zero, size));
        var changed = _pitchChanged.Get(size);
        scene = scene with
        {
            ArtCorner = scene.ArtCorner - area.Location, WindowHeight = frame.Height,
            Ground = scene.Ground is { } place ? new(place.Location - area.Location, place.Size) : null,
            Objects = [.. scene.Objects.Select(thing => thing with
            {
                Area = new(thing.Area.Location - area.Location, thing.Area.Size), Ground = thing.Ground - area.Location,
            })],
        };
        Run(effects, pitch, scene, changed, _pitchEven, _pitchOdd);
        Copy(changed, new(Point.Zero, size), frame, area);
        var ground = scene.Ground ?? new(Point.Zero, size);
        if (scene.Bend != null || ground.Size != size)
            _beside.Draw(_batch, pitch, area, ground, scene.Bend ?? default, scene.Background, everything: stage == Stage.Ground);
    }

    /// <summary>When in the frame an effect is used.</summary>
    private enum Stage { Ground, Pitch, Screen }

    private List<ScreenEffect> OnFor(Stage stage) => [.. Effects.Where(effect => effect.On && stage ==
        (effect.OnGround ? Stage.Ground : effect.PitchOnly ? Stage.Pitch : Stage.Screen))];

    /// <summary>Use effects one after another. The last one draws on the output.</summary>
    private void Run(List<ScreenEffect> effects, RenderTarget2D picture, Scene scene, RenderTarget2D? output,
                     Canvas even, Canvas odd)
    {
        for (int i = 0; i < effects.Count; i++)
        {
            // An effect can't draw on the picture it's reading, so they take turns with two
            var next = i == effects.Count - 1 ? output : (i % 2 == 0 ? even : odd).Get(picture.Bounds.Size);
            effects[i].Apply(_batch, picture, scene, next);
            if (next != null)
                picture = next;
        }
    }

    private void Copy(Texture2D from, Rectangle part, RenderTarget2D to, Rectangle place)
    {
        _device.SetRenderTarget(to);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp);
        _batch.Draw(from, place, part, Color.White);
        _batch.End();
    }

    public void Dispose()
    {
        foreach (var effect in Effects)
            effect.Dispose();
        _beside.Dispose();
        _frame.Dispose();
        _even.Dispose();
        _odd.Dispose();
        _pitch.Dispose();
        _pitchEven.Dispose();
        _pitchOdd.Dispose();
        _pitchChanged.Dispose();
        _batch.Dispose();
    }
}
