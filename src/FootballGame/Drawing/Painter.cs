using FontStashSharp;
using FootballGame.Core;
using FootballGame.Sprites;
using FootballGame.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Drawing;

/// <summary>A player or the ball, standing on the pitch.</summary>
/// <param name="Sprite">What it looks like.</param>
/// <param name="At">Where its pivot goes, in pixels.</param>
/// <param name="FootRise">How far above its lowest pixel the middle of its foot is, in the art's pixels. It's seen
/// a little from above, so the front edge is lower.</param>
/// <param name="Turns">How far round it's been turned, clockwise. 1 = all the way.</param>
/// <param name="Lift">How far up the screen it's drawn from there, in pixels, because it's in the air.</param>
internal readonly record struct Standing(Sprite Sprite, Point At, int FootRise, double Turns = 0, int Lift = 0)
{
    /// <summary>Where its pivot is drawn.</summary>
    public Point DrawnAt => new(At.X, At.Y - Lift);
}

/// <summary>Draws shapes and text on the canvas.
///
/// Positions, sizes and font sizes are in layout units, and the <see cref="View"/> turns them into pixels.
/// A width of 0 means filled in.</summary>
public sealed class Painter : IDisposable
{
    // Clipping is done by the graphics card, and needs switching on
    private readonly RasterizerState _clipping = new() { ScissorTestEnable = true, CullMode = CullMode.None };

    private readonly GraphicsDevice _device;
    private readonly SpriteBatch _batch;
    private readonly Texture2D _white;
    private readonly string _fontsFolder;
    private Typeface? _typeface;
    private string _typefaceName = "";
    private Rectangle? _clip;

    internal Painter(GraphicsDevice device, Settings settings, string fontsFolder)
    {
        (_device, Settings, _fontsFolder) = (device, settings, fontsFolder);
        _batch = new(device);
        _white = new(device, 1, 1);
        _white.SetData([Color.White]);
    }

    public Settings Settings { get; set; }

    /// <summary>The size of the canvas, in pixels.</summary>
    public Point Size { get; set; }

    public View View { get; private set; } = View.Pixels;

    /// <summary>Use another view until the result is disposed.</summary>
    public Restore Use(View view)
    {
        var restore = new Restore(this, View);
        View = view;
        return restore;
    }

    public readonly struct Restore(Painter painter, View view) : IDisposable
    {
        public void Dispose() => painter.View = view;
    }

    // --- Starting and finishing a frame ---

    public void Begin()
    {
        _clip = null;
        StartBatch();
    }

    public void End() => _batch.End();

    private void StartBatch()
    {
        var all = new Rectangle(Point.Zero, Size);
        _device.ScissorRectangle = _clip is { } clip ? Rectangle.Intersect(clip, all) : all;
        // PointClamp: no smoothing, so pixel art stays sharp
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, _clipping);
    }

    /// <summary>Only draw inside this rect from now on. Null = anywhere.</summary>
    public void Clip(Rectangle? rect) => SetClip(rect is { } area ? View.ToPixels(area) : null);

    /// <summary>Only draw inside this rect, which is already in pixels, until the result is disposed.</summary>
    public RestoreClip ClipPixels(Rectangle rect)
    {
        var restore = new RestoreClip(this, _clip);
        SetClip(_clip is { } outer ? Rectangle.Intersect(outer, rect) : rect);
        return restore;
    }

    public readonly struct RestoreClip(Painter painter, Rectangle? clip) : IDisposable
    {
        public void Dispose() => painter.SetClip(clip);
    }

    private void SetClip(Rectangle? pixels)
    {
        _batch.End();       // what's been drawn so far used the old clip
        _clip = pixels;
        StartBatch();
    }

    /// <summary>Called when a screen has finished its pitch, before it draws anything over it. For effects that only
    /// change the pitch. Null = none.</summary>
    internal Action<PitchLayout>? AfterPitch { get; set; }

    /// <summary>Called when the ground is finished, before the players and ball are drawn on it, with what they'll
    /// be. For shadows. Null = none.</summary>
    internal Action<PitchLayout, IReadOnlyList<Standing>>? AfterGround { get; set; }

    /// <summary>The ground is finished, and these will be drawn on it.</summary>
    internal void GroundDone(PitchLayout layout, IReadOnlyList<Standing> standing)
    {
        if (AfterGround == null)
            return;
        _batch.End();
        AfterGround(layout, standing);
        StartBatch();
    }

    /// <summary>The pitch is finished.</summary>
    public void PitchDone(PitchLayout layout)
    {
        if (AfterPitch == null)
            return;
        _batch.End();       // what's been drawn so far has to be there
        AfterPitch(layout);
        StartBatch();
    }

    // --- Shapes ---

    private static Color Blend(Colour colour) => Color.FromNonPremultiplied(colour.R, colour.G, colour.B, colour.Alpha ?? 255);

    /// <summary>Fill the whole canvas. With a see-through colour, dim or tint what's there.</summary>
    public void Fill(Colour colour) => _batch.Draw(_white, new Rectangle(Point.Zero, Size), Blend(colour));

    private void Draw(List<Rectangle> pixels, Colour colour)
    {
        var blend = Blend(colour);
        foreach (var box in pixels)
            _batch.Draw(_white, box, blend);
    }

    public void Rect(Colour colour, Rectangle rect, int width = 0, int radius = 0) =>
        PixelRect(colour, View.ToPixels(rect), View.Length(width), View.Length(radius));

    /// <summary>A rect that's already in pixels.</summary>
    public void PixelRect(Colour colour, Rectangle rect, int width = 0, int radius = 0) =>
        Draw(Shapes.Rect(rect, width, radius), colour);

    public void Circle(Colour colour, Spot centre, double radius, double width = 0) =>
        Draw(Shapes.Circle(View.ToPixels(centre), Math.Max(1, View.Length(radius)), View.Length(width)), colour);

    public void Polygon(Colour colour, IEnumerable<Spot> points, double width = 0) =>
        Draw(Shapes.Polygon([.. points.Select(View.ToPixels)], View.Length(width)), colour);

    /// <summary>A polygon whose corners are already in pixels.</summary>
    public void PixelPolygon(Colour colour, IReadOnlyList<Point> points, int width = 0) =>
        Draw(Shapes.Polygon(points, width), colour);

    public void Line(Colour colour, Spot from, Spot to, double width = 1) =>
        Draw(Shapes.Line(View.ToPixels(from), View.ToPixels(to), View.Length(width)), colour);

    public void Lines(Colour colour, bool closed, IEnumerable<Spot> points, double width = 1) =>
        Draw(Shapes.Lines([.. points.Select(View.ToPixels)], closed, View.Length(width)), colour);

    // --- Pictures ---

    /// <summary>Draw a picture with its top-left corner on a pixel.</summary>
    /// <param name="texture">The picture.</param>
    /// <param name="topLeft">Where its top-left corner goes, in pixels.</param>
    /// <param name="scale">How many pixels each of its pixels is drawn as. A whole number, and the
    /// sampling is PointClamp, so pixel art stays crisp.</param>
    /// <param name="tint">For plain white shapes: the colour to draw them in, maybe see-through. Null =
    /// the picture's own colours.</param>
    public void Picture(Texture2D texture, Point topLeft, int scale = 1, Colour? tint = null) =>
        _batch.Draw(texture, new Rectangle(topLeft.X, topLeft.Y, texture.Width * scale, texture.Height * scale),
                    tint is { } colour ? Blend(colour) : Color.White);

    /// <summary>Draw a sprite turned round its middle: the middle of its pivot pixel.</summary>
    /// <param name="sprite">The sprite.</param>
    /// <param name="at">Where its pivot goes, in pixels, as if it wasn't turned.</param>
    /// <param name="scale">How many pixels each of its pixels is drawn as.</param>
    /// <param name="turns">How far round, clockwise. 1 = all the way.</param>
    public void Turned(Sprite sprite, Point at, int scale, double turns) =>
        _batch.Draw(sprite.Texture, at.ToVector2() + new Vector2(scale / 2f), null, Color.White,
                    (float)(turns % 1 * Math.Tau), sprite.Pivot.ToVector2() + new Vector2(0.5f), scale, SpriteEffects.None, 0);

    // --- Text ---

    private Typeface Typeface
    {
        get
        {
            if (_typeface == null || _typefaceName != Settings.FontName)
            {
                _typeface?.Dispose();
                _typeface = null;
                _typeface = Typeface.Find(_typefaceName = Settings.FontName, _fontsFolder);
            }
            return _typeface;
        }
    }

    /// <summary>A font size in pixels. Null = BUTTON_FONT_SIZE.</summary>
    private int PixelSize(int? size) =>
        Math.Max(1, (int)Math.Round((size ?? Settings.ButtonFontSize) * View.Scale, MidpointRounding.ToEven));

    private int FromPixels(int length) => (int)Math.Round(length / View.Scale, MidpointRounding.ToEven);

    /// <summary>The size of a line of text, in layout units.</summary>
    public Point TextSize(string text, int? size = null, bool bold = false)
    {
        var bounds = Typeface.Measure(text, PixelSize(size), bold);
        return new(FromPixels(bounds.Width), FromPixels(bounds.Height));
    }

    /// <summary>The height of a font's letters, in layout units.</summary>
    public int FontHeight(int? size = null) => FromPixels(Typeface.Metrics(PixelSize(size)).Height);

    /// <summary>The distance from one line of text to the next, in layout units.</summary>
    public int LineSize(int? size = null) => FromPixels(Typeface.Metrics(PixelSize(size)).LineSize);

    /// <summary>Draw a line of text. Returns where it went, in layout units.</summary>
    /// <param name="text">The text.</param>
    /// <param name="at">Where its anchor goes.</param>
    /// <param name="size">The font size. Null = BUTTON_FONT_SIZE.</param>
    /// <param name="colour">Null = TEXT_COLOUR.</param>
    /// <param name="anchor">Which point of the text goes on the position.</param>
    /// <param name="bold">Thicker letters.</param>
    public Rectangle Text(string text, Spot at, int? size = null, Colour? colour = null,
                          Anchor anchor = Anchor.TopLeft, bool bold = false) =>
        View.FromPixels(PixelText(text, View.ToPixels(at), size, colour, anchor, bold));

    /// <summary>The same, but the position is in pixels, and so is the result.</summary>
    public Rectangle PixelText(string text, Point at, int? size = null, Colour? colour = null,
                               Anchor anchor = Anchor.TopLeft, bool bold = false)
    {
        int pixels = PixelSize(size);
        var bounds = Typeface.Measure(text, pixels, bold);
        var rect = anchor.Place(at, bounds.Width, bounds.Height);
        if (text != "")
            Typeface.Font(pixels, bold).DrawText(_batch, text, new Vector2(rect.X + bounds.Left, rect.Y + bounds.Top),
                                                 Blend(colour ?? Settings.TextColour));
        return rect;
    }

    /// <summary>Draw text, wrapped to fit inside a rect. Lines that don't fit are left out.</summary>
    public void Wrapped(string text, Rectangle rect, int? size = null, Colour? colour = null)
    {
        int y = rect.Top, lineSize = LineSize(size);
        foreach (string paragraph in text.Split('\n'))
        {
            string line = "";
            foreach (string word in paragraph.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                string trial = line == "" ? word : $"{line} {word}";
                if (line != "" && TextSize(trial, size).X > rect.Width)
                {
                    if (!Print(line))
                        return;
                    line = word;
                }
                else
                    line = trial;
            }
            if (line != "" && !Print(line))
                return;
        }

        bool Print(string line)
        {
            if (y + lineSize > rect.Bottom)
                return false;
            Text(line, (rect.Left, y), size, colour);
            y += lineSize;
            return true;
        }
    }

    /// <summary>Text cut short with "..." to fit in a width.</summary>
    public string Fit(string text, double width, int size = 15, bool bold = false)
    {
        if (TextSize(text, size, bold).X <= width)
            return text;
        while (text != "" && TextSize(text + "...", size, bold).X > width)
            text = text[..^1];
        return text + "...";
    }

    // --- Labels that shrink to fit ---

    // Shrunk labels, made once: a match draws the same ones every frame
    private readonly Dictionary<(string Label, Colour Colour, int Size, int Width, int Height), Texture2D?> _shrunk = [];

    /// <summary>A button label that fits inside an area (render.fit_label): on one line if it fits, otherwise
    /// split over two lines at the space that makes them most even, and shrunk if it's still too big.
    /// Everything here is in pixels.</summary>
    /// <param name="label">The label.</param>
    /// <param name="colour">Its colour.</param>
    /// <param name="area">The space it has to fit in.</param>
    /// <param name="size">The font size.</param>
    /// <param name="centre">Where the middle of the label goes.</param>
    public void FitLabel(string label, Colour colour, Rectangle area, int size, Point centre)
    {
        var (lines, sizes, width, height, scale) = LayOutLabel(label, area, size);
        if (width == 0 || height == 0)
            return;
        if (scale >= 1)
        {
            // Python draws the lines on one picture, centred, and the picture's middle on the centre
            int left = centre.X - width / 2, y = centre.Y - height / 2;
            for (int i = 0; i < lines.Count; i++)
            {
                PixelText(lines[i], new(left + (width - sizes[i].Width) / 2, y), size, colour);
                y += sizes[i].Height;
            }
            return;
        }

        int newWidth = (int)(width * scale), newHeight = (int)(height * scale);
        var key = (label, colour, PixelSize(size), newWidth, newHeight);
        if (!_shrunk.TryGetValue(key, out var texture))
        {
            if (_shrunk.Count > 500)        // labels that keep changing mustn't pile up
                ForgetShrunkLabels();
            _shrunk[key] = texture = FitLabelPicture(label, colour, area, size)?.ToTexture(_device);
        }
        if (texture != null)
            Picture(texture, new(centre.X - newWidth / 2, centre.Y - newHeight / 2));
    }

    /// <summary>The label as fit_label makes it, as a picture. Null if it's too small to see.</summary>
    internal Sprites.Art? FitLabelPicture(string label, Colour colour, Rectangle area, int size)
    {
        var (lines, _, width, height, scale) = LayOutLabel(label, area, size);
        int newWidth = (int)(width * Math.Min(1, scale)), newHeight = (int)(height * Math.Min(1, scale));
        if (newWidth <= 0 || newHeight <= 0)
            return null;
        var picture = LinesPicture(lines, PixelSize(size), colour);
        return scale >= 1 ? picture : SmoothScale.Shrink(picture, newWidth, newHeight);
    }

    /// <summary>fit_label's lines, their sizes, the size of them all together, and how much that has to
    /// shrink by to fit (1 or more if it doesn't).</summary>
    private (List<string> Lines, List<TextBounds> Sizes, int Width, int Height, double Scale) LayOutLabel(
        string label, Rectangle area, int size)
    {
        int pixels = PixelSize(size);
        int Width(string line) => Typeface.Measure(line, pixels, false).Width;
        List<string> lines = [label];
        string[] words = label.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (Width(label) > area.Width && words.Length > 1)
        {
            // The first of the most even splits, as Python's min() picks
            var splits = Enumerable.Range(1, words.Length - 1)
                                   .Select(i => (string.Join(" ", words[..i]), string.Join(" ", words[i..])));
            var (top, bottom) = splits.MinBy(pair => Math.Max(Width(pair.Item1), Width(pair.Item2)));
            lines = [top, bottom];
        }
        var sizes = lines.Select(line => Typeface.Measure(line, pixels, false)).ToList();
        int width = sizes.Max(bounds => bounds.Width), height = sizes.Sum(bounds => bounds.Height);
        double scale = width == 0 || height == 0 ? 1
            : Math.Min(1, Math.Min((double)area.Width / width, (double)area.Height / height));
        return (lines, sizes, width, height, scale);
    }

    /// <summary>Lines of text on one picture, each centred across it, as fit_label makes it.</summary>
    private Sprites.Art LinesPicture(List<string> lines, int pixels, Colour colour)
    {
        var rendered = lines.Select(line => Typeface.Render(line, pixels, false, new(colour.R, colour.G, colour.B))).ToList();
        var picture = new Sprites.Art(rendered.Max(art => art.Width), rendered.Sum(art => art.Height));
        int y = 0;
        foreach (var art in rendered)
        {
            // Onto clear pixels, pygame's blit copies the letters' pixels as they are
            int left = (picture.Width - art.Width) / 2;
            for (int row = 0; row < art.Height; row++)
                Array.Copy(art.Pixels, row * art.Width, picture.Pixels, (y + row) * picture.Width + left, art.Width);
            y += art.Height;
        }
        return picture;
    }

    private void ForgetShrunkLabels()
    {
        foreach (var texture in _shrunk.Values)
            texture?.Dispose();
        _shrunk.Clear();
    }

    public void Dispose()
    {
        ForgetShrunkLabels();
        _typeface?.Dispose();
        _clipping.Dispose();
        _white.Dispose();
        _batch.Dispose();
    }
}
