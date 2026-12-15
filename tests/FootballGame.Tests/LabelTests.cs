using System.Text.Json;
using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Sprites;
using Microsoft.Xna.Framework;

namespace FootballGame.Tests;

/// <summary>Shrinking pictures and button labels, against pygame's smoothscale and the Python game's
/// fit_label (recorded by tests/recording/record_labels.py).</summary>
[Collection("app")]
public sealed class LabelTests(RunningApp running)
{
    private static readonly JsonElement Recorded =
        JsonDocument.Parse(File.ReadAllText(ReferenceData.TestDataPath("labels"))).RootElement;

    private static Art Load(App app, string name) =>
        Art.Load(app.GraphicsDevice, Path.Combine(Path.GetDirectoryName(ReferenceData.TestDataPath("labels"))!,
                                                  "labels", name + ".png"));

    /// <summary>Exactly the same pixels. A clear pixel's colour doesn't matter: loading the picture may
    /// have cleared it.</summary>
    private static void AssertSame(Art expected, Art actual, string name)
    {
        Assert.Equal((expected.Width, expected.Height), (actual.Width, actual.Height));
        for (int y = 0; y < expected.Height; y++)
            for (int x = 0; x < expected.Width; x++)
            {
                var (a, b) = (expected[x, y], actual[x, y]);
                if (a.A != b.A || a.A != 0 && (a.R, a.G, a.B) != (b.R, b.G, b.B))
                    Assert.Fail($"{name}: pixel ({x}, {y}) is {b}, not {a}");
            }
    }

    [Fact]
    public void ShrinksLikeSmoothscale() => running.With(app =>
    {
        foreach (var shrunk in Recorded.GetProperty("smoothscale").EnumerateArray())
        {
            var picture = Load(app, shrunk.GetProperty("from").GetString()!);
            var size = shrunk.GetProperty("size");
            string name = shrunk.GetProperty("picture").GetString()!;
            AssertSame(Load(app, name), SmoothScale.Shrink(picture, size[0].GetInt32(), size[1].GetInt32()), name);
        }
    });

    [Fact]
    public void LabelsFitLikePythons() => running.With(app =>
    {
        foreach (var label in Recorded.GetProperty("labels").EnumerateArray())
        {
            var area = label.GetProperty("area");
            var colour = label.GetProperty("colour");
            string name = label.GetProperty("picture").GetString()!;
            var actual = app.Painter.FitLabelPicture(label.GetProperty("label").GetString()!,
                new Colour(colour[0].GetByte(), colour[1].GetByte(), colour[2].GetByte()),
                new Rectangle(0, 0, area[0].GetInt32(), area[1].GetInt32()), label.GetProperty("size").GetInt32());
            Assert.NotNull(actual);
            AssertSame(Load(app, name), actual, name);
        }
    });
}
