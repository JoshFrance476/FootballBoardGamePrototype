using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Effects;

/// <summary>Bends the ground so it looks tilted away at the top (Shaders/Tilt.fx). Only the ground: the players and
/// ball are drawn afterwards, the same size and as sharp as ever, so the game has to put them in the right places
/// with <see cref="Bend"/>.
///
/// The scene says how to bend it (<see cref="Scene.Bend"/>), not these settings, so a screen that keeps its pitch flat
/// just leaves it out.</summary>
public sealed class Tilt(GraphicsDevice device) : ScreenEffect("Tilt")
{
    private readonly Effect _shader = LoadShader(device, "Tilt");

    private readonly EffectSetting _narrower = new("Narrower", 0, 0, 0.2, 0.01, value => $"{value:0%}");
    private readonly EffectSetting _squash = new("Squash", 1, 0, 1, 0.05, value => $"{value:0%}");

    /// <summary>It's on the ground so it happens before the players are drawn.</summary>
    public override bool OnGround => true;
    public override IReadOnlyList<EffectSetting> Settings => [_narrower, _squash];

    /// <summary>How the settings bend the ground. Null = it's flat.</summary>
    public Bend? Bend => On && _narrower.Value > 0 ? new(_narrower.Value, _squash.Value) : null;

    public override void Apply(SpriteBatch batch, Texture2D picture, Scene scene, RenderTarget2D? output)
    {
        if (scene.Bend is not { } bend)
        {
            Fill(batch, picture, output, picture.Bounds.Size, null, SamplerState.PointClamp);
            return;
        }
        _shader.Parameters["Size"].SetValue(new Vector2(picture.Width, picture.Height));
        _shader.Parameters["TopWidth"].SetValue((float)bend.TopWidth);
        _shader.Parameters["TopDistance"].SetValue((float)bend.TopDistance);
        _shader.Parameters["Outside"].SetValue(scene.Background.ToVector3());
        Fill(batch, picture, output, picture.Bounds.Size, _shader, SamplerState.PointClamp);
    }

    public override void Dispose() => _shader.Dispose();
}
