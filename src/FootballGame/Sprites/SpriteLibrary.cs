using System.Text.Json;
using FootballGame.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Sprites;

/// <summary>The art in the assets folder, loaded and ready to draw.
///
/// Every sprite is a png, with a json beside it holding its "pivot": the pixel that lines up with something
/// else. For the field it's where the grid's top-left corner goes. For the highlight, players and the ball
/// it's the centre of the tile they're on. A sprite without a json gets its middle pixel.
///
/// Every picture made from one (flipped, filled in, stacked into a player) is kept, so asking for it again
/// is free.
///
/// Markers are the exception: see <see cref="Marker"/>.</summary>
public sealed class SpriteLibrary(GraphicsDevice device, string folder) : IDisposable
{
    // Where the art the game uses is in the assets folder
    private const string Field = "pitch/field", Grid = "pitch/grid";
    private const string Overlay = "pitch/overlay";     // the pitch markings, over the grid. Optional
    private const string HighlightName = "ui/highlight", BallName = "ball/ball";
    private const string Shirts = "players/shirts";

    /// <summary>A player is drawn as their shirt with these parts on top, in this order. They have one of each,
    /// from the part's folder. Every picture is drawn with its pivot on the same spot, so they line up.</summary>
    private static readonly (string Folder, Func<PlayerLook, string?> Chosen)[] LookParts =
    [
        ("players/base", look => look.Base), ("players/heads", look => look.Head),
        ("players/features", look => look.Features), ("players/hair", look => look.Hair),
    ];

    private readonly Dictionary<object, Sprite> _sprites = [];
    private readonly Dictionary<string, (Art Art, Point Pivot)> _originals = [];
    private readonly Dictionary<string, List<string>> _names = [];
    private readonly Dictionary<string, JsonElement?> _info = [];

    // --- Loading ---

    private string PathOf(string name) => Path.Combine(folder, name);

    private bool Exists(string name) => File.Exists(PathOf(name) + ".png");

    /// <summary>Is all the art the pitch needs there? If not, it's drawn as coloured hexes.</summary>
    public bool IsComplete => _isComplete ??= new[] { Field, Grid, HighlightName, BallName }.All(Exists);
    private bool? _isComplete;

    /// <summary>Something from a sprite's json, or null if it doesn't say.</summary>
    private JsonElement? Info(string name, string key)
    {
        if (!_info.TryGetValue(name, out var info))
        {
            string path = PathOf(name) + ".json";
            _info[name] = info = File.Exists(path) ? JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(path)) : null;
        }
        return info is { } found && found.TryGetProperty(key, out var value) ? value : null;
    }

    private Point InfoPoint(string name, string key, Point otherwise) =>
        Info(name, key) is { } value ? new(value[0].GetInt32(), value[1].GetInt32()) : otherwise;

    private (Art Art, Point Pivot) Original(string name)
    {
        if (_originals.TryGetValue(name, out var found))
            return found;
        var art = Art.Load(device, PathOf(name) + ".png");
        return _originals[name] = (art, InfoPoint(name, "pivot", new(art.Width / 2, art.Height / 2)));
    }

    /// <summary>The sprites in a folder, in alphabetical order.</summary>
    internal List<string> Names(string part)
    {
        if (!_names.TryGetValue(part, out var names))
            _names[part] = names = !Directory.Exists(PathOf(part)) ? []
                : [.. Directory.GetFiles(PathOf(part), "*.png").Select(path => Path.GetFileNameWithoutExtension(path))
                               .Order(StringComparer.Ordinal)];
        return names;
    }

    private Sprite Make(object key, Func<(Art Art, Point Pivot)> make)
    {
        if (_sprites.TryGetValue(key, out var sprite))
            return sprite;
        var (art, pivot) = make();
        return _sprites[key] = new(art.ToTexture(device), pivot) { Bottom = art.Bottom };
    }

    // --- Sprites ---

    public Sprite Ball => Make(BallName, () => Original(BallName));

    /// <summary>The pixel-art outline of a tile in plain white, to be tinted.</summary>
    /// <param name="filled">The whole hexagon, not just its outline.</param>
    public Sprite HighlightShape(bool filled) => Make((HighlightName, filled), () =>
    {
        var (art, pivot) = Original(HighlightName);
        return (art.Shape(filled), pivot);
    });

    /// <summary>The field, with the grid (if it's shown) and then the pitch markings on it. All their pivots go
    /// on the field's.</summary>
    public Sprite Pitch(bool showGrid) => Make(("pitch", showGrid), () =>
    {
        var (field, pivot) = Original(Field);
        var picture = new Art(field.Width, field.Height);
        picture.Add(field, 0, 0);
        foreach (string layer in new[] { Grid, Overlay })
            if (layer == Grid ? showGrid : Exists(Overlay))
            {
                var (art, layerPivot) = Original(layer);
                picture.Add(art, pivot.X - layerPivot.X, pivot.Y - layerPivot.Y);
            }
        return (picture, pivot);
    });

    /// <summary>The size of the pitch art, unscaled.</summary>
    public Point PitchSize => new(Original(Field).Art.Width, Original(Field).Art.Height);

    // --- Goals and corner posts ---

    /// <summary>The goals, which are drawn by code.</summary>
    internal DrawnPictures<GoalArt.Look> Goals { get; } = new(device, GoalArt.Draw);

    /// <summary>The corner posts, which are too.</summary>
    internal DrawnPictures<CornerArt.Look> CornerPosts { get; } = new(device, CornerArt.Draw);

    /// <summary>Where the outside lines of the pitch markings are. Null if there aren't any markings.</summary>
    internal PitchLines? PitchLines
    {
        get
        {
            if (_lookedForLines || !Exists(Overlay))
                return _pitchLines;
            _lookedForLines = true;
            var (art, pivot) = Original(Overlay);
            var columns = Enumerable.Range(0, art.Width).Where(x => Enumerable.Range(0, art.Height).Any(y => art.IsDrawn(x, y))).ToList();
            var rows = Enumerable.Range(0, art.Height).Where(y => Enumerable.Range(0, art.Width).Any(x => art.IsDrawn(x, y))).ToList();
            if (columns.Count == 0)
                return null;
            var corner = Original(Field).Pivot - pivot;
            return _pitchLines = new(corner.X + columns[0] + 0.5, corner.X + columns[^1] + 0.5,
                                     corner.Y + rows[0] + 0.5, corner.Y + rows[^1] + 0.5);
        }
    }
    private PitchLines? _pitchLines;
    private bool _lookedForLines;

    // --- Markers ---

    /// <summary>Something marking a tile that isn't pixel art: a big picture from the markers folder, shrunk smoothly to
    /// the size it's needed. Null if it isn't there.
    ///
    /// Its json is optional, and can say: "scale", how many of its pixels are one of the art's (8). "pivot", the point
    /// that goes on the middle of the tile (its middle). "tint", whether the game colours it in (true).</summary>
    /// <param name="name">Its name in the markers folder.</param>
    /// <param name="artScale">How many pixels each of the art's pixels is drawn as.</param>
    /// <returns>The marker, to be drawn at scale 1 on the pixel where the tile's other art goes, and whether to tint
    /// it.</returns>
    public (Sprite Sprite, bool Tint)? Marker(string name, int artScale)
    {
        name = "markers/" + name;
        if (!_sprites.TryGetValue((name, artScale), out var sprite))
        {
            if (!Exists(name))
                return null;
            var (art, pivot) = Original(name);
            double scale = artScale / (Info(name, "scale")?.GetDouble() ?? 8);
            // Pixel art's pivot is a whole pixel, and the middle of the tile is half way across it, at its top
            var (pixels, size, corner) = SmoothArt.Shrink(art, scale, artScale / 2.0 - pivot.X * scale, -pivot.Y * scale);
            var texture = new Texture2D(device, size.X, size.Y);
            texture.SetData(pixels);
            _sprites[(name, artScale)] = sprite = new(texture, Point.Zero - corner);
        }
        return (sprite, Info(name, "tint")?.GetBoolean() ?? true);
    }

    // --- Players ---

    /// <summary>Every shirt there is, by name.</summary>
    public IReadOnlyList<string> ShirtNames => Names(Shirts);

    /// <summary>The shirt to draw: the one asked for, or the first there is if that one isn't there.</summary>
    public string ShirtOr(string? chosen) =>
        ShirtNames.Count == 0 || chosen != null && ShirtNames.Contains(chosen) ? chosen ?? "test" : ShirtNames[0];

    /// <summary>A player in their shirt, with their base, head, features and hair on top. The art faces
    /// right, so it's mirrored if they face left.</summary>
    /// <param name="shirt">The shirt's name.</param>
    /// <param name="facing">Facing.Left or Facing.Right.</param>
    /// <param name="look">The rest of them. Null, or parts that aren't there, are left out.</param>
    public Sprite Player(string shirt, int facing, PlayerLook? look = null)
    {
        string[] layers =
        [
            $"{Shirts}/{shirt}",
            .. LookParts.Where(part => look != null && part.Chosen(look) is { } name && Names(part.Folder).Contains(name))
                        .Select(part => $"{part.Folder}/{part.Chosen(look!)}"),
        ];
        bool left = facing == Facing.Left;
        return Make((string.Join("|", layers), left), () =>
        {
            // One picture big enough for every part, lined up on their pivots
            var parts = layers.Select(Original).ToList();
            var pivot = new Point(parts.Max(part => part.Pivot.X), parts.Max(part => part.Pivot.Y));
            var picture = new Art(pivot.X + parts.Max(part => part.Art.Width - part.Pivot.X),
                                  pivot.Y + parts.Max(part => part.Art.Height - part.Pivot.Y));
            foreach (var part in parts)
                picture.Add(part.Art, pivot.X - part.Pivot.X, pivot.Y - part.Pivot.Y);
            return left ? (picture.Flipped(), new(picture.Width - 1 - pivot.X, pivot.Y)) : (picture, pivot);
        });
    }

    /// <summary>Where a player holds the ball, from the centre of their tile, unscaled: in front of them and
    /// low. A shirt's json can say otherwise with "carry".</summary>
    public Point CarryOffset(string shirt, int facing)
    {
        var offset = InfoPoint($"{Shirts}/{shirt}", "carry", new(14, 18));
        return facing == Facing.Left ? new(-offset.X, offset.Y) : offset;
    }

    // --- The grid ---

    /// <summary>The pitch the art is drawn for. A grid json can say otherwise.</summary>
    public (int Cols, int Rows, string ShiftedRows) ArtPitch => (
        Info(Grid, "cols")?.GetInt32() ?? 11, Info(Grid, "rows")?.GetInt32() ?? 7, Info(Grid, "shifted_rows")?.GetString() ?? "top");

    /// <summary>Where the tiles are on the art: how far apart across and down, how much further right each row
    /// is than the one above it, and the centre of tile (0, 0) from the grid's top-left corner. A grid
    /// json can say otherwise.</summary>
    public (Point Step, int RowShift, Point FirstCentre) GridMetrics => (
        InfoPoint(Grid, "step", new(54, 47)), Info(Grid, "row_shift")?.GetInt32() ?? 27, InfoPoint(Grid, "first_centre", new(54, 32)));

    public void Dispose()
    {
        Goals.Dispose();
        CornerPosts.Dispose();
        foreach (var sprite in _sprites.Values)
            sprite.Texture.Dispose();
        _sprites.Clear();
    }
}
