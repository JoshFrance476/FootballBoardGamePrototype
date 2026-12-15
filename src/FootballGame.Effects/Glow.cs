using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Effects;

/// <summary>Light spreading out from bright places: a small, blurred copy of the picture laid over it
/// (Shaders/Glow.fx). After the CRT effect, it fills in the gaps between the lines, as glass does.</summary>
public sealed class Glow(GraphicsDevice device) : ScreenEffect("Glow")
{
    private const int Shrink = 4;

    // Adds light without ever going past white: the brighter the picture is already, the less it adds
    private static readonly BlendState Lighten = new()
    {
        ColorSourceBlend = Blend.InverseDestinationColor, ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One,
    };

    private readonly Effect _shader = LoadShader(device, "Glow");
    private readonly Canvas _small = new(device), _across = new(device);

    private readonly EffectSetting _strength = new("Strength", 0.25, 0, 1);
    private readonly EffectSetting _size = new("Size", 1, 0.5, 4, 0.25);

    public override IReadOnlyList<EffectSetting> Settings => [_strength, _size];

    public override void Apply(SpriteBatch batch, Texture2D picture, Scene scene, RenderTarget2D? output)
    {
        var full = picture.Bounds.Size;
        var size = new Point(Math.Max(1, full.X / Shrink), Math.Max(1, full.Y / Shrink));
        var small = _small.Get(size);
        var across = _across.Get(size);
        Step("Shrink", new(1f / full.X, 1f / full.Y));
        Fill(batch, picture, small, size, _shader, SamplerState.LinearClamp);
        // Bigger windows have more pixels, so the blur has to reach further to look the same
        float reach = (float)_size.Value * Math.Max(1, scene.WindowHeight / 1080f);
        Step("Blur", new(reach / size.X, 0));
        Fill(batch, small, across, size, _shader, SamplerState.LinearClamp);
        Step("Blur", new(0, reach / size.Y));
        Fill(batch, across, small, size, _shader, SamplerState.LinearClamp);

        Fill(batch, picture, output, full, null, SamplerState.PointClamp);
        batch.Begin(SpriteSortMode.Deferred, Lighten, SamplerState.LinearClamp);
        batch.Draw(small, new Rectangle(Point.Zero, full), Color.White * (float)_strength.Value);
        batch.End();
    }

    private void Step(string technique, Vector2 step)
    {
        _shader.CurrentTechnique = _shader.Techniques[technique];
        _shader.Parameters["Step"].SetValue(step);
    }

    public override void Dispose()
    {
        _small.Dispose();
        _across.Dispose();
        _shader.Dispose();
    }
}
