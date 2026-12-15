using FontStashSharp;
using FootballGame.Core;
using FootballGame.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Drawing;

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
    public void Clip(Rectangle? rect)
    {
        _batch.End();       // what's been drawn so far used the old clip
        _clip = rect is { } area ? View.ToPixels(area) : null;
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

    public void Line(Colour colour, Spot from, Spot to, double width = 1) =>
        Draw(Shapes.Line(View.ToPixels(from), View.ToPixels(to), View.Length(width)), colour);

    public void Lines(Colour colour, bool closed, IEnumerable<Spot> points, double width = 1) =>
        Draw(Shapes.Lines([.. points.Select(View.ToPixels)], closed, View.Length(width)), colour);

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
    public string Fit(string text, int width, int size = 15, bool bold = false)
    {
        if (TextSize(text, size, bold).X <= width)
            return text;
        while (text != "" && TextSize(text + "...", size, bold).X > width)
            text = text[..^1];
        return text + "...";
    }

    public void Dispose()
    {
        _typeface?.Dispose();
        _clipping.Dispose();
        _white.Dispose();
        _batch.Dispose();
    }
}
