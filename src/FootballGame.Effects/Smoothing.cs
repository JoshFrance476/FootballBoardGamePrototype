using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Effects;

/// <summary>Anti-aliasing: softens jagged edges, or the whole picture (Shaders/Smoothing.fx). It's off to start
/// with, as pixel art is usually meant to be sharp.</summary>
public sealed class Smoothing(GraphicsDevice device) : ScreenEffect("Smoothing", startsOn: false)
{
    private readonly Effect _shader = LoadShader(device, "Smoothing");

    private readonly EffectSetting _edges = new("Edges", 1, 0, 1);
    private readonly EffectSetting _softness = new("Softness", 0, 0, 1);

    public override IReadOnlyList<EffectSetting> Settings => [_edges, _softness];

    public override void Apply(SpriteBatch batch, Texture2D picture, Scene scene, RenderTarget2D? output)
    {
        _shader.Parameters["Pixel"].SetValue(new Vector2(1f / picture.Width, 1f / picture.Height));
        _shader.Parameters["Edges"].SetValue((float)_edges.Value);
        _shader.Parameters["Softness"].SetValue((float)_softness.Value);
        Fill(batch, picture, output, picture.Bounds.Size, _shader, SamplerState.LinearClamp);
    }

    public override void Dispose() => _shader.Dispose();
}
