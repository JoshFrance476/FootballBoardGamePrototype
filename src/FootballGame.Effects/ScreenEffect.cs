using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Effects;

/// <summary>One effect: it takes a picture and draws a changed one. To add another, make a class like
/// <see cref="Crt"/> and put it in <see cref="EffectsLayer.Effects"/>: the panel and presets find its
/// settings by themselves.</summary>
public abstract class ScreenEffect(string name, bool startsOn = true) : IDisposable
{
    public string Name { get; } = name;
    public bool On { get; set; } = startsOn;

    /// <summary>It only changes the pitch, not the whole window. Text and menus over the pitch are left alone.</summary>
    public bool PitchOnly { get; set; }

    /// <summary>It changes the ground before anything standing on it is drawn, and knows what those things are
    /// (<see cref="Scene.Objects"/>). It's always only for the pitch.</summary>
    public virtual bool OnGround => false;

    private bool StartsOn { get; } = startsOn;
    public abstract IReadOnlyList<EffectSetting> Settings { get; }

    /// <summary>Draw the changed picture onto the output, all of it. An effect can draw on pictures of its own
    /// first, but once it has switched to the output it mustn't leave it, as that clears it.</summary>
    /// <param name="batch">Draws. It hasn't begun.</param>
    /// <param name="picture">What to change.</param>
    /// <param name="scene">What else there is to know about the frame.</param>
    /// <param name="output">Where to draw it. Null = the window.</param>
    public abstract void Apply(SpriteBatch batch, Texture2D picture, Scene scene, RenderTarget2D? output);

    /// <summary>Back to how it started.</summary>
    public void Reset()
    {
        (On, PitchOnly) = (StartsOn, false);
        foreach (var setting in Settings)
            setting.Value = setting.Start;
    }

    /// <summary>Read a compiled shader from inside this .dll.</summary>
    protected internal static Effect LoadShader(GraphicsDevice device, string name)
    {
        using var file = typeof(ScreenEffect).Assembly.GetManifestResourceStream(name + ".mgfx")
            ?? throw new InvalidOperationException($"The {name} shader isn't in the effects .dll");
        using var bytes = new MemoryStream();
        file.CopyTo(bytes);
        return new Effect(device, bytes.ToArray());
    }

    /// <summary>Draw a picture over a whole target, replacing what's there.</summary>
    protected internal static void Fill(SpriteBatch batch, Texture2D picture, RenderTarget2D? target, Point size, Effect? shader,
                               SamplerState sampler)
    {
        batch.GraphicsDevice.SetRenderTarget(target);
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, sampler, effect: shader);
        batch.Draw(picture, new Rectangle(Point.Zero, size), Color.White);
        batch.End();
    }

    public abstract void Dispose();
}
