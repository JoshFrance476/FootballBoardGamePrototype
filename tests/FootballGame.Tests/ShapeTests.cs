using System.Text.Json;
using FootballGame.Drawing;
using Microsoft.Xna.Framework;

namespace FootballGame.Tests;

/// <summary>Shapes cover exactly the pixels pygame's do.</summary>
public class ShapeTests
{
    [Fact]
    public void ShapesMatchPygame()
    {
        var wrong = new List<string>();
        foreach (var shape in JsonDocument.Parse(File.ReadAllText(ReferenceData.TestDataPath("shapes"))).RootElement.EnumerateArray())
        {
            var args = shape.GetProperty("args");
            int Arg(int i) => args[i].GetInt32();
            List<Point> Points() => [.. args[0].EnumerateArray().Select(point => new Point(point[0].GetInt32(), point[1].GetInt32()))];
            var boxes = shape.GetProperty("kind").GetString() switch
            {
                "rect" => Shapes.Rect(new(Arg(0), Arg(1), Arg(2), Arg(3)), Arg(4), Arg(5)),
                "circle" => Shapes.Circle(new(Arg(0), Arg(1)), Arg(2), Arg(3)),
                "polygon" => Shapes.Polygon(Points(), Arg(1)),
                _ => Shapes.Lines(Points(), args[1].GetBoolean(), Arg(2)),
            };

            var expected = new HashSet<Point>();
            foreach (var row in shape.GetProperty("rows").EnumerateArray())
                for (int x = row[1].GetInt32(); x <= row[2].GetInt32(); x++)
                    expected.Add(new(x, row[0].GetInt32()));
            var covered = new List<Point>();
            foreach (var box in boxes)
                for (int y = box.Top; y < box.Bottom; y++)
                    for (int x = box.Left; x < box.Right; x++)
                        covered.Add(new(x, y));
            var actual = covered.ToHashSet();
            if (actual.Count != covered.Count)
                wrong.Add($"{shape.GetProperty("kind")} {args}: overlaps itself");
            if (!actual.SetEquals(expected))
                wrong.Add($"{shape.GetProperty("kind")} {args}: {actual.Except(expected).Count()} extra, {expected.Except(actual).Count()} missing");
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} wrong:\n{string.Join("\n", wrong)}");
    }
}
