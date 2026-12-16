using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Effects;

/// <summary>Keeps the pitch's effects on the pitch. They're given a rectangle, but a tilted pitch doesn't fill its top
/// corners, and the rectangle is higher than the pitch if something sticks out of the top. Scanlines or darker corners
/// there would stand out from the background, so it's painted over again (Shaders/Beside.fx).</summary>
internal sealed class BesidePitch(GraphicsDevice device) : IDisposable
{
    private readonly Effect _shader = ScreenEffect.LoadShader(device, "Beside");

    /// <summary>Paint over it, on what's being drawn on now.</summary>
    /// <param name="batch">Draws. It hasn't begun.</param>
    /// <param name="before">The pitch before its effects.</param>
    /// <param name="area">Where the pitch's rectangle is.</param>
    /// <param name="ground">Where the pitch itself is in that.</param>
    /// <param name="bend">How it's tilted. The default is flat.</param>
    /// <param name="background">The colour to use.</param>
    /// <param name="everything">True if nothing's standing on the pitch yet. Otherwise what sticks out over the edge is
    /// left alone, with its effects, so a player there doesn't look cut in half.</param>
    public void Draw(SpriteBatch batch, Texture2D before, Rectangle area, Rectangle ground, Bend bend, Color background, bool everything)
    {
        _shader.Parameters["Size"].SetValue(new Vector2(before.Width, before.Height));
        _shader.Parameters["GroundCorner"].SetValue(ground.Location.ToVector2());
        _shader.Parameters["GroundSize"].SetValue(ground.Size.ToVector2());
        _shader.Parameters["TopWidth"].SetValue((float)bend.TopWidth);
        _shader.Parameters["Background"].SetValue(background.ToVector3());
        _shader.Parameters["Everything"].SetValue(everything ? 1f : 0f);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, effect: _shader);
        batch.Draw(before, area, Color.White);
        batch.End();
    }

    public void Dispose() => _shader.Dispose();
}
