using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Effects;

/// <summary>An old screen: scanlines, coloured stripes and darker corners (Shaders/Crt.fx).</summary>
public sealed class Crt(GraphicsDevice device) : ScreenEffect("CRT")
{
    private readonly Effect _shader = LoadShader(device, "Crt");

    private readonly EffectSetting _scanlines = new("Scanlines", 0.5, 0, 1);
    // 1 is for lines that match the art's pixels, which look the steadiest. A real line needs at least two rows
    // of pixels: one lit and one dark.
    private readonly EffectSetting _lineSize = new("Line size", 1, 1, 8, 1, value => value == 1 ? "Auto" : $"{value} px");
    private readonly EffectSetting _mask = new("Stripes", 0.15, 0, 1);
    private readonly EffectSetting _maskWidth = new("Stripe width", 1, 1, 4, 1, value => $"{value} px");
    private readonly EffectSetting _corners = new("Corners", 0.3, 0, 1);
    private readonly EffectSetting _brightness = new("Brightness", 1.4, 0.5, 3);

    public override IReadOnlyList<EffectSetting> Settings =>
        [_scanlines, _lineSize, _mask, _maskWidth, _corners, _brightness];

    public override void Apply(SpriteBatch batch, Texture2D picture, Scene scene, RenderTarget2D? output)
    {
        int line = _lineSize.Value == 1 ? Math.Max(2, scene.ArtPixel) : (int)_lineSize.Value;
        Set("Size", new Vector2(picture.Width, picture.Height));
        // The corners are the pitch's, even if something sticks out of it
        var ground = scene.Ground ?? picture.Bounds;
        var reach = ground.Size.ToVector2() / 2;
        Set("Middle", ground.Location.ToVector2() + reach);
        Set("Reach", reach);
        Set("LineSize", line);
        Set("LineStart", scene.ArtCorner.Y % line);
        Set("Scanlines", (float)_scanlines.Value);
        Set("Mask", (float)_mask.Value);
        Set("MaskWidth", (float)_maskWidth.Value);
        Set("Corners", (float)_corners.Value);
        Set("Brightness", (float)_brightness.Value);
        Fill(batch, picture, output, picture.Bounds.Size, _shader, SamplerState.PointClamp);
    }

    private void Set(string name, float value) => _shader.Parameters[name].SetValue(value);
    private void Set(string name, Vector2 value) => _shader.Parameters[name].SetValue(value);

    public override void Dispose() => _shader.Dispose();
}
