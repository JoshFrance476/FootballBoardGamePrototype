using System.Text.Json;
using FootballGame.Core;

namespace FootballGame.Tests;

/// <summary>Every hex function against the results the Python game recorded in
/// parity/hex_math.json. The pixel functions aren't in that file: their results were
/// recorded from the same hex_math.py into Data/hex_pixels.json.</summary>
public class HexMathTests
{
    private static readonly JsonElement Parity = Read(ReferenceData.ParityPath("hex_math"));
    private static readonly JsonElement Pixels = Read(ReferenceData.TestDataPath("hex_pixels"));

    private static JsonElement Read(string path) => JsonDocument.Parse(File.ReadAllText(path)).RootElement;

    /// <summary>Check every recorded case: [inputs..., result].</summary>
    private static void Check(JsonElement cases, Action<JsonElement> check)
    {
        Assert.NotEqual(0, cases.GetArrayLength());
        foreach (var item in cases.EnumerateArray())
            check(item);
    }

    private static Hex Coord(JsonElement e) => new(e[0].GetInt32(), e[1].GetInt32());
    private static List<Hex> Coords(JsonElement e) => [.. e.EnumerateArray().Select(Coord)];
    private static Pixel Point(JsonElement e) => new(e[0].GetDouble(), e[1].GetDouble());

    private static void AssertClose(Pixel expected, Pixel actual)
    {
        Assert.Equal(expected.X, actual.X, 1e-9);
        Assert.Equal(expected.Y, actual.Y, 1e-9);
    }

    [Fact]
    public void ChecksEverythingInTheParityFile() =>
        Assert.Equal(["directions", "rectangle_coords", "row_start", "row_is_short", "hex_distance", "neighbours",
                      "tiles_between", "direction_toward", "rotate_offset", "mirror_offset", "offset_for_facing",
                      "flipped", "is_in_front", "facing_after_move", "hex_round"],
                     Parity.EnumerateObject().Select(item => item.Name));

    [Fact]
    public void Directions() => Assert.Equal(Coords(Parity.GetProperty("directions")), HexMath.Directions);

    [Fact]
    public void RectangleCoords() => Check(Parity.GetProperty("rectangle_coords"), c =>
        Assert.Equal(Coords(c.GetProperty("coords")),
                     HexMath.RectangleCoords(c.GetProperty("cols").GetInt32(), c.GetProperty("rows").GetInt32(),
                                             c.GetProperty("shift_top").GetBoolean())));

    [Fact]
    public void RowStart() => Check(Parity.GetProperty("row_start"), c =>
        Assert.Equal(c[2].GetInt32(), HexMath.RowStart(c[0].GetInt32(), c[1].GetBoolean())));

    [Fact]
    public void RowIsShort() => Check(Parity.GetProperty("row_is_short"), c =>
        Assert.Equal(c[2].GetBoolean(), HexMath.RowIsShort(c[0].GetInt32(), c[1].GetBoolean())));

    [Fact]
    public void Distance() => Check(Parity.GetProperty("hex_distance"), c =>
        Assert.Equal(c[2].GetInt32(), HexMath.Distance(Coord(c[0]), Coord(c[1]))));

    [Fact]
    public void Neighbours() => Check(Parity.GetProperty("neighbours"), c =>
        Assert.Equal(Coords(c[1]), HexMath.Neighbours(Coord(c[0]))));

    /// <summary>A set, so only what's in it matters. The file has it sorted.</summary>
    [Fact]
    public void TilesBetween() => Check(Parity.GetProperty("tiles_between"), c =>
        Assert.Equal(Coords(c[2]), HexMath.TilesBetween(Coord(c[0]), Coord(c[1])).OrderBy(t => t.Q).ThenBy(t => t.R)));

    [Fact]
    public void DirectionToward() => Check(Parity.GetProperty("direction_toward"), c =>
        Assert.Equal(c[3].GetInt32(), HexMath.DirectionToward(
            Coord(c[0]), Coord(c[1]), c[2].ValueKind == JsonValueKind.Null ? null : c[2].GetInt32())));

    [Fact]
    public void RotateOffset() => Check(Parity.GetProperty("rotate_offset"), c =>
    {
        Assert.Equal(Coord(c[2]), HexMath.RotateOffset(Coord(c[0]), c[1].GetInt32()));
        // A whole turn back is the same, and gives a negative number of steps
        Assert.Equal(Coord(c[2]), HexMath.RotateOffset(Coord(c[0]), c[1].GetInt32() - 6));
    });

    [Fact]
    public void MirrorOffset() => Check(Parity.GetProperty("mirror_offset"), c =>
        Assert.Equal(Coord(c[1]), HexMath.MirrorOffset(Coord(c[0]))));

    [Fact]
    public void OffsetForFacing() => Check(Parity.GetProperty("offset_for_facing"), c =>
        Assert.Equal(Coord(c[2]), HexMath.OffsetForFacing(Coord(c[0]), c[1].GetInt32())));

    [Fact]
    public void Flipped() => Check(Parity.GetProperty("flipped"), c =>
        Assert.Equal(c[1].GetInt32(), HexMath.Flipped(c[0].GetInt32())));

    [Fact]
    public void IsInFront() => Check(Parity.GetProperty("is_in_front"), c =>
        Assert.Equal(c[2].GetBoolean(), HexMath.IsInFront(c[0].GetInt32(), c[1].GetInt32())));

    [Fact]
    public void FacingAfterMove() => Check(Parity.GetProperty("facing_after_move"), c =>
        Assert.Equal(c[3].GetInt32(), HexMath.FacingAfterMove(Coord(c[0]), Coord(c[1]), c[2].GetInt32())));

    [Fact]
    public void Round() => Check(Parity.GetProperty("hex_round"), c =>
        Assert.Equal(Coord(c[2]), HexMath.Round(c[0].GetDouble(), c[1].GetDouble())));

    // --- Pixels. A layout is [size, gap, origin]. ---

    [Fact]
    public void ToPixel() => Check(Pixels.GetProperty("hex_to_pixel"), c =>
        AssertClose(Point(c[2]), HexMath.ToPixel(Coord(c[0]), c[1][0].GetDouble(), c[1][1].GetDouble(), Point(c[1][2]))));

    [Fact]
    public void FromPixel() => Check(Pixels.GetProperty("pixel_to_hex"), c =>
        Assert.Equal(Coord(c[2]),
                     HexMath.FromPixel(Point(c[0]), c[1][0].GetDouble(), c[1][1].GetDouble(), Point(c[1][2]))));

    [Fact]
    public void PointInHex() => Check(Pixels.GetProperty("point_in_hex"), c =>
        Assert.Equal(c[3].GetBoolean(), HexMath.PointInHex(Point(c[0]), Point(c[1]), c[2].GetDouble())));

    [Fact]
    public void Corners() => Check(Pixels.GetProperty("hex_corners"), c =>
    {
        var corners = HexMath.Corners(Point(c[0]), c[1].GetDouble());
        Assert.Equal(6, corners.Length);
        for (int i = 0; i < 6; i++)
            AssertClose(Point(c[2][i]), corners[i]);
    });

    // --- Python's rounding down ---

    [Theory]
    [InlineData(-3, 2, -2, 1)]
    [InlineData(-4, 2, -2, 0)]
    [InlineData(3, 2, 1, 1)]
    public void DividesLikePython(int a, int b, int quotient, int remainder)
    {
        Assert.Equal(quotient, HexMath.FloorDiv(a, b));
        Assert.Equal(remainder, HexMath.Mod(a, b));
        Assert.Equal(remainder, HexMath.Mod((double)a, b));
    }
}
