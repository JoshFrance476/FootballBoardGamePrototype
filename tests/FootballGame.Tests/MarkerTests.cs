using FootballGame.Sprites;
using Microsoft.Xna.Framework;

namespace FootballGame.Tests;

/// <summary>Markers: big pictures shrunk smoothly onto the tiles.</summary>
[Collection("app")]
public sealed class MarkerTests(RunningApp running)
{
    private static Art Filled(int width, int height, Color colour)
    {
        var art = new Art(width, height);
        Array.Fill(art.Pixels, colour);
        return art;
    }

    [Fact]
    public void ShrinkingKeepsAPlainPictureTheSame()
    {
        var (pixels, size, corner) = SmoothArt.Shrink(Filled(432, 496, Color.White), 3 / 8.0, -81, -93);
        Assert.Equal((new Point(162, 186), new Point(-81, -93)), (size, corner));
        Assert.All(pixels, pixel => Assert.Equal(Color.White, pixel));
    }

    [Fact]
    public void PartCoveredPixelsArePartlyClearButNotDarker()
    {
        // 8 pixels wide at a quarter of the size is 2, and starting half way across one covers 3
        var (pixels, size, _) = SmoothArt.Shrink(Filled(8, 4, Color.White), 1 / 4.0, 0.5, 0);
        Assert.Equal(new Point(3, 1), size);
        Assert.Equal([128, 255, 128], pixels.Select(pixel => (int)pixel.A));
        Assert.All(pixels, pixel => Assert.Equal(pixel.A, pixel.R));      // white, multiplied by its alpha
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AMarkerIsInTheMiddleOfItsTile(int scale) => running.With(app =>
    {
        string folder = Path.Combine(Path.GetTempPath(), "football-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "markers"));
        try
        {
            using (var texture = Filled(432, 496, Color.White).ToTexture(app.GraphicsDevice))
            using (var file = File.Create(Path.Combine(folder, "markers", "box.png")))
                texture.SaveAsPng(file, texture.Width, texture.Height);
            using var sprites = new SpriteLibrary(app.GraphicsDevice, folder);
            var (marker, tint) = sprites.Marker("box", scale)!.Value;
            Assert.True(tint);
            // 54 x 62 of the art's pixels, with the middle half way across the pixel it's drawn on
            Assert.Equal(new Point((int)Math.Ceiling(26.5 * scale), 31 * scale), marker.Pivot);
            Assert.Equal(62 * scale, marker.Size.Y);
            Assert.InRange(marker.Size.X, 54 * scale, 54 * scale + 1);
            Assert.Null(sprites.Marker("missing", scale));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    });
}
