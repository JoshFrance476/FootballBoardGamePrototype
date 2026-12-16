using FootballGame.Core;
using FootballGame.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Tests;

/// <summary>Tile highlights stop at the white lines round the pitch.</summary>
[Collection("app")]
public sealed class HighlightTests(RunningApp running)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HighlightsStopInsideTheWhiteLines(bool filled) => running.With(app =>
    {
        var (art, ui) = Sizes.PickMatchScales(app.Settings, app.Sprites, app.Painter.Size);
        var layout = new PitchLayout(app.Settings, app.Sprites, View.Pixels, Sizes.ForMatch(app.Settings, app.Painter.Size, ui), artScale: art);
        Assert.True(layout.UsesArt);
        var board = new Board(app.Settings);
        var pitch = new PitchPainter(app.Painter, app.Settings, app.Sprites, layout);
        var tiles = board.Tiles.Select(tile => tile.Coord).ToList();
        var colour = new Colour(255, 0, 255);
        Color[] Draw(bool highlighted)
        {
            var size = app.Painter.Size;
            using var window = new RenderTarget2D(app.GraphicsDevice, size.X, size.Y);
            app.GraphicsDevice.SetRenderTarget(window);
            app.GraphicsDevice.Clear(Color.Black);
            app.Painter.Begin();
            pitch.DrawBoard(board, highlighted && !filled ? [.. tiles.Select(tile => (tile, new TileBorder(colour, 1)))] : [],
                            shaded: highlighted && filled ? tiles : null, shade: colour, players: false);
            app.Painter.End();
            app.GraphicsDevice.SetRenderTarget(null);
            var pixels = new Color[size.X * size.Y];
            window.GetData(pixels);
            return pixels;
        }
        Color[] before = Draw(false), after = Draw(true);
        var changed = Enumerable.Range(0, before.Length).Where(i => before[i] != after[i])
                                .Select(i => new Point(i % app.Painter.Size.X, i / app.Painter.Size.X)).ToList();
        // Right up to the lines on every side, and no further
        int scale = layout.ArtScale;
        Assert.Equal(layout.Field.X + 18 * scale, changed.Min(at => at.X));
        Assert.Equal(layout.Field.X + 585 * scale - 1, changed.Max(at => at.X));
        Assert.Equal(layout.Field.Y + 14 * scale, changed.Min(at => at.Y));
        Assert.Equal(layout.Field.Y + 342 * scale - 1, changed.Max(at => at.Y));
    });
}
