using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Effects;

/// <summary>Shadows on the ground, in the shape of the things standing on it, from a light that's the same
/// everywhere, like the sun.
///
/// The art is flat, and a flat thing's shadow shrinks to a line when the light comes from the side. So each thing is
/// treated as round: a stack of discs, one for each row of its picture and as wide as that row. The higher a disc
/// is, the further away its shadow falls, and together they make a solid shadow whichever way that is.</summary>
public sealed class Shadows : ScreenEffect
{
    // The ground is seen from above and in front, so distances up and down the screen look this much shorter
    private const float Tilt = 0.5f;
    private const int DiscSize = 128;

    private readonly GraphicsDevice _device;
    // Shadows are drawn on a picture of their own first, so where two overlap it isn't twice as dark
    private readonly Canvas _mask, _across;
    private readonly Effect _blur;
    private readonly Texture2D _disc;
    // Each picture's rows, worked out once. It forgets pictures that aren't used any more.
    private readonly ConditionalWeakTable<Texture2D, Row[]> _rows = [];

    private readonly EffectSetting _strength = new("Strength", 0.4, 0, 1);
    private readonly EffectSetting _direction = new("Falls to", 4, 1, 12, 1, value => $"{value} o'clock");
    private readonly EffectSetting _length = new("Length", 1.2, 0, 3);
    private readonly EffectSetting _softness = new("Softness", 0, 0, 2);
    private readonly EffectSetting _pixels = new("Pixels", 1, 0, 1, 1, value => value == 1 ? "Like art" : "Smooth");

    public Shadows(GraphicsDevice device) : base("Shadows", startsOn: false)
    {
        _device = device;
        (_mask, _across) = (new(device), new(device));
        _blur = LoadShader(device, "Glow");
        _disc = MakeDisc(device);
    }

    /// <summary>One row of a picture: the middle of what's drawn on it, and how wide that is. 0 = nothing.</summary>
    private readonly record struct Row(float Middle, float Width);

    public override bool OnGround => true;
    public override IReadOnlyList<EffectSetting> Settings => [_strength, _direction, _length, _softness, _pixels];

    public override void Apply(SpriteBatch batch, Texture2D picture, Scene scene, RenderTarget2D? output)
    {
        // Drawn small and enlarged, the shadows are made of the same size of pixels as the art
        int pixel = _pixels.Value == 1 ? Math.Max(1, scene.ArtPixel) : 1;
        var full = picture.Bounds.Size;
        var size = new Point((full.X + pixel - 1) / pixel, (full.Y + pixel - 1) / pixel);
        var mask = _mask.Get(size);
        _device.SetRenderTarget(mask);
        _device.Clear(Color.Transparent);
        DrawShapes(batch, scene.Objects, 1f / pixel);
        if (_softness.Value > 0)
            Soften(batch, mask, size, (float)_softness.Value * scene.ArtPixel / pixel);

        Fill(batch, picture, output, full, null, SamplerState.PointClamp);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        batch.Draw(mask, new Rectangle(0, 0, size.X * pixel, size.Y * pixel), Color.White * (float)_strength.Value);
        batch.End();
    }

    /// <summary>Draw every shadow in solid black.</summary>
    private void DrawShapes(SpriteBatch batch, IReadOnlyList<SceneObject> objects, float scale)
    {
        // Where the shadow of something falls, for each pixel it is above the ground
        double angle = _direction.Value / 12 * Math.Tau;
        var fall = new Vector2((float)Math.Sin(angle), -(float)Math.Cos(angle) * Tilt) * (float)_length.Value;
        var middle = new Vector2(DiscSize / 2f);

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                    transformMatrix: Matrix.CreateScale(scale));
        foreach (var thing in objects)
        {
            var rows = _rows.GetValue(thing.Picture, FindRows);
            float size = (float)thing.Area.Height / rows.Length;        // of one of its picture's pixels
            for (int i = 0; i < rows.Length; i++)
            {
                float height = thing.Ground.Y - (thing.Area.Top + (i + 0.5f) * size);
                if (height < 0)
                    break;      // the rest is the front edge of its foot, which is on the ground
                if (rows[i].Width == 0)
                    continue;
                float across = rows[i].Middle * size, width = rows[i].Width * size;
                var at = new Vector2(thing.Flipped ? thing.Area.Right - across : thing.Area.Left + across, thing.Ground.Y);
                batch.Draw(_disc, at + fall * height, null, Color.Black, 0, middle,
                           new Vector2(width, width * Tilt) / DiscSize, SpriteEffects.None, 0);
            }
        }
        batch.End();
    }

    private static Row[] FindRows(Texture2D picture)
    {
        var pixels = new Color[picture.Width * picture.Height];
        picture.GetData(pixels);
        var rows = new Row[picture.Height];
        for (int y = 0; y < picture.Height; y++)
        {
            var row = pixels.AsSpan(y * picture.Width, picture.Width);
            int first = 0, last = picture.Width - 1;
            while (first <= last && row[first].A <= 127)
                first++;
            while (last >= first && row[last].A <= 127)
                last--;
            rows[y] = new((first + last + 1) / 2f, last - first + 1);
        }
        return rows;
    }

    private static Texture2D MakeDisc(GraphicsDevice device)
    {
        var pixels = new Color[DiscSize * DiscSize];
        for (int i = 0; i < pixels.Length; i++)
        {
            float x = i % DiscSize + 0.5f - DiscSize / 2f, y = i / DiscSize + 0.5f - DiscSize / 2f;
            pixels[i] = x * x + y * y <= DiscSize * DiscSize / 4f ? Color.White : Color.Transparent;
        }
        var disc = new Texture2D(device, DiscSize, DiscSize);
        disc.SetData(pixels);
        return disc;
    }

    private void Soften(SpriteBatch batch, RenderTarget2D mask, Point size, float reach)
    {
        var across = _across.Get(size);
        _blur.CurrentTechnique = _blur.Techniques["Blur"];
        _blur.Parameters["Step"].SetValue(new Vector2(reach / size.X, 0));
        Fill(batch, mask, across, size, _blur, SamplerState.LinearClamp);
        _blur.Parameters["Step"].SetValue(new Vector2(0, reach / size.Y));
        Fill(batch, across, mask, size, _blur, SamplerState.LinearClamp);
    }

    public override void Dispose()
    {
        _mask.Dispose();
        _across.Dispose();
        _blur.Dispose();
        _disc.Dispose();
    }
}
