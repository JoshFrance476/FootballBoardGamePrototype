using FootballGame.Core;
using FootballGame.Effects;
using FootballGame.Sprites;
using Microsoft.Xna.Framework;

namespace FootballGame.Drawing;

/// <summary>Where each tile of the pitch is on the screen. Drawing and clicks both use it, so they always
/// agree.
///
/// The pitch is drawn with the art, at a whole-number scale, when USE_SPRITES is on and the pitch is the one
/// the art is drawn for. Otherwise it's coloured hexes, shrunk if it's too big to fit.
///
/// The Tilt effect can bend the art's pitch. The ground is drawn flat and bent afterwards, so Centre and
/// CentrePixel are always places on the flat pitch. What's drawn after that goes through OnScreen.</summary>
public sealed class PitchLayout
{
    private const int ArtHexSize = 31;      // the art's hexes are 54 pixels across, so about 31 to a corner

    private readonly View _view;
    private readonly SpriteLibrary _sprites;

    // With the art, in pixels
    private readonly Point _grid;
    // With coloured hexes, in layout units
    private readonly double _gap, _hexSetting;
    private readonly Pixel _origin;

    /// <summary>Does the art suit this pitch?</summary>
    public static bool CanUseArt(Settings settings, SpriteLibrary sprites) =>
        settings.UseSprites && sprites.IsComplete
        && (settings.BoardCols, settings.BoardRows, settings.ShiftedRows) == sprites.ArtPitch;

    /// <param name="settings">For the pitch's size.</param>
    /// <param name="sprites">The art.</param>
    /// <param name="view">What turns layout units into pixels.</param>
    /// <param name="sizes">The sizes for what's being drawn.</param>
    /// <param name="space">The space to fit it into. Null = between the score and the turn info.</param>
    /// <param name="artScale">How big to draw the art. Null = the biggest whole number that fits.</param>
    /// <param name="useArt">False for coloured hexes even if the art would do.</param>
    /// <param name="bend">How the pitch is bent. Null = flat. Coloured hexes are always flat.</param>
    public PitchLayout(Settings settings, SpriteLibrary sprites, View view, Sizes sizes, Rectangle? space = null,
                       int? artScale = null, bool useArt = true, Bend? bend = null)
    {
        (_view, _sprites) = (view, sprites);
        var area = space ?? sizes.PitchSpace;
        UsesArt = useArt && CanUseArt(settings, sprites);
        if (UsesArt)
        {
            var pixels = view.ToPixels(area);
            var art = sprites.PitchSize;
            int biggest = Math.Max(1, Math.Min(HexMath.FloorDiv(pixels.Width, art.X), HexMath.FloorDiv(pixels.Height, art.Y)));
            ArtScale = artScale ?? Math.Min(biggest, settings.SpriteScale ?? biggest);
            Field = new(pixels.X + HexMath.FloorDiv(pixels.Width - art.X * ArtScale, 2),
                        pixels.Y + HexMath.FloorDiv(pixels.Height - art.Y * ArtScale, 2));
            var corner = sprites.Pitch(settings.ShowGrid).Pivot;
            _grid = new(Field.X + corner.X * ArtScale, Field.Y + corner.Y * ArtScale);
            HexSize = ArtHexSize * ArtScale / view.Scale;
            Area = new(Field.X, Field.Y, art.X * ArtScale, art.Y * ArtScale);
            Bend = bend;
            return;
        }

        double size = sizes.Hex, gap = sizes.HexGap;
        var points = HexMath.RectangleCoords(settings.BoardCols, settings.BoardRows, settings.ShiftedRows == "top")
                            .Select(coord => HexMath.ToPixel(coord, size, gap)).ToList();
        double halfWidth = size * Math.Sqrt(3) / 2;
        double left = points.Min(point => point.X) - halfWidth, right = points.Max(point => point.X) + halfWidth;
        double top = points.Min(point => point.Y) - size, bottom = points.Max(point => point.Y) + size;
        double scale = Math.Min(1, Math.Min(area.Width / (right - left), area.Height / (bottom - top)));
        (HexSize, _gap, _hexSetting) = (size * scale, gap * scale, sizes.Hex);
        _origin = new(area.X + area.Width / 2.0 - (left + right) / 2 * scale,
                      (area.Y + (area.Y + area.Height)) / 2.0 - (top + bottom) / 2 * scale);
        var from = view.ToPixels(new Spot(left * scale + _origin.X, top * scale + _origin.Y));
        var to = view.ToPixels(new Spot(right * scale + _origin.X, bottom * scale + _origin.Y));
        Area = new(from.X, from.Y, to.X - from.X + 1, to.Y - from.Y + 1);      // + 1 for the pixels it ends on
    }

    public bool UsesArt { get; }

    /// <summary>How many pixels each of the art's pixels is drawn as.</summary>
    public int ArtScale { get; } = 1;

    /// <summary>With the art: where the field's top-left corner goes, in pixels.</summary>
    public Point Field { get; }

    /// <summary>What the pitch covers, in pixels.</summary>
    public Rectangle Area { get; }

    /// <summary>How the pitch is bent. Null = it's flat.</summary>
    public Bend? Bend { get; }

    /// <summary>Where a place on the flat pitch is on the screen, in pixels.</summary>
    public Point OnScreen(Point pixel)
    {
        if (Bend is not { } bend)
            return pixel;
        var (x, y) = bend.ToScreen(pixel.X, pixel.Y, Area);
        return new((int)Math.Round(x), (int)Math.Round(y));
    }

    /// <summary>Where the left or right edge of the pitch is on a row of the screen, in pixels: slanted if it's bent.</summary>
    public int EdgeAt(int y, bool left)
    {
        int edge = left ? Area.Left : Area.Right;
        if (Bend is not { } bend)
            return edge;
        return (int)Math.Round(bend.ToScreen(edge, bend.ToGround(edge, y, Area).Y, Area).X);
    }

    /// <summary>How far corner posts and goals stick up past the top of the pitch, in pixels, once they've been drawn.</summary>
    public int Overhang { get; set; }

    /// <summary>From the centre of a tile to its corners, in layout units.</summary>
    public double HexSize { get; }

    /// <summary>How far up the screen something is drawn if it's this high above the ground, in layout units.</summary>
    /// <param name="height">In the art's pixels, with or without the art.</param>
    public double Lift(double height) => height * HexSize / ArtHexSize;

    /// <summary>The size of a marker from the settings, in layout units: as big or small as the tiles.</summary>
    public double Marker(double size)
    {
        if (!UsesArt)       // size * hex size / HEX_SIZE, in that order as in Python, so it rounds the same
            return Math.Max(1, Math.Round(size * HexSize / _hexSetting, MidpointRounding.ToEven));
        double marker = size * ArtScale / _view.Scale;
        return _view.Scale == 1 ? Math.Max(1, Math.Round(marker, MidpointRounding.ToEven)) : marker;
    }

    /// <summary>The centre of a tile, in layout units.</summary>
    public Spot Centre(Hex coord)
    {
        if (UsesArt)
            return _view.FromPixels(CentrePixel(coord));
        var point = HexMath.ToPixel(coord, HexSize, _gap, _origin);
        return new(point.X, point.Y);
    }

    /// <summary>The centre of a tile, in pixels: where its art goes.</summary>
    public Point CentrePixel(Hex coord)
    {
        if (!UsesArt)
            return _view.ToPixels(Centre(coord));
        var (step, shift, first) = _sprites.GridMetrics;
        return new(_grid.X + (first.X + step.X * coord.Q + shift * coord.R) * ArtScale,
                   _grid.Y + (first.Y + step.Y * coord.R) * ArtScale);
    }

    /// <summary>The coordinate at a position in layout units. It may be off the board.</summary>
    public Hex CoordAt(Spot position)
    {
        if (!UsesArt)
            return HexMath.FromPixel(new(position.X, position.Y), HexSize, _gap, _origin);
        // CentrePixel's sum backwards, which gives fractions of a tile, and then the nearest whole one
        var (step, shift, first) = _sprites.GridMetrics;
        var pixel = _view.ToPixels(position);
        var (flatX, flatY) = Bend is { } bend ? bend.ToGround(pixel.X, pixel.Y, Area) : (pixel.X, pixel.Y);
        double x = (flatX - _grid.X) / ArtScale, y = (flatY - _grid.Y) / ArtScale;
        double r = (y - first.Y) / step.Y;
        return HexMath.Round((x - first.X - shift * r) / step.X, r);
    }

    /// <summary>The tile at a position in layout units. Null if it's off the board, or in a gap between
    /// coloured hexes.</summary>
    public Tile? TileAt(Spot position, Board board)
    {
        var coord = CoordAt(position);
        if (board.Find(coord) is not { } tile)
            return null;
        var centre = Centre(coord);
        return UsesArt || HexMath.PointInHex(new(position.X, position.Y), new(centre.X, centre.Y), HexSize) ? tile : null;
    }
}
