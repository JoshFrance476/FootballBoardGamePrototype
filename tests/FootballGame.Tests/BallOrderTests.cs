using FootballGame.Core;
using FootballGame.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Tests;

/// <summary>The ball goes behind players further down the pitch than it, and in front of the others.</summary>
[Collection("app")]
public sealed class BallOrderTests(RunningApp running)
{
    private static readonly Hex Middle = new(4, 3), Above = new(5, 2), Below = new(3, 4);

    /// <summary>How many of the ball's pixels have something drawn over them.</summary>
    private static int Covered(App app, PitchPainter.BallAt ball, Func<PitchLayout, Point> ballPixel, params Hex[] players)
    {
        var (art, ui) = Sizes.PickMatchScales(app.Settings, app.Sprites, app.Painter.Size);
        var layout = new PitchLayout(app.Settings, app.Sprites, View.Pixels, Sizes.ForMatch(app.Settings, app.Painter.Size, ui), artScale: art);
        var board = new Board(app.Settings);
        var someone = board.Tiles.First(tile => tile.Player is { Team: Team.Home, IsKeeper: false }).Player;
        foreach (var tile in board.Tiles)
            tile.Player = players.Contains(tile.Coord) ? someone : null;
        var size = app.Painter.Size;
        using var window = new RenderTarget2D(app.GraphicsDevice, size.X, size.Y);
        app.GraphicsDevice.SetRenderTarget(window);
        app.Painter.Begin();
        new PitchPainter(app.Painter, app.Settings, app.Sprites, layout).DrawBoard(board, [], ball: ball);
        app.Painter.End();
        app.GraphicsDevice.SetRenderTarget(null);
        var pixels = new Color[size.X * size.Y];
        window.GetData(pixels);

        var sprite = app.Sprites.Ball;
        var drawn = new Color[sprite.Size.X * sprite.Size.Y];
        sprite.Texture.GetData(drawn);
        var corner = sprite.Covers(ballPixel(layout), art).Location;
        int covered = 0;
        for (int y = 0; y < sprite.Size.Y; y++)
            for (int x = 0; x < sprite.Size.X; x++)
                if (drawn[y * sprite.Size.X + x] is { A: 255 } colour && pixels[(corner.Y + y * art) * size.X + corner.X + x * art] != colour)
                    covered++;
        return covered;
    }

    /// <summary>A pass that's nearly reached the player in the middle.</summary>
    private static int NearlyThere(App app, Hex from, double height = 0)
    {
        const double share = 0.85;
        return Covered(app, PitchPainter.BallAt.Between(from, Middle, share, 0, height), layout =>
        {
            var (start, end) = (layout.Centre(from), layout.Centre(Middle));
            var at = View.Pixels.ToPixels(new Spot(start.X + (end.X - start.X) * share, start.Y + (end.Y - start.Y) * share));
            return new(at.X, at.Y - (int)Math.Round(height * layout.ArtScale));
        }, Middle);
    }

    [Fact]
    public void APassFromAboveIsBehindThePlayer() => running.With(app => Assert.True(NearlyThere(app, Above) > 20));

    [Fact]
    public void APassFromBelowIsInFront() => running.With(app => Assert.Equal(0, NearlyThere(app, Below)));

    [Fact]
    public void APassAlongTheRowIsInFront() => running.With(app => Assert.Equal(0, NearlyThere(app, Middle + new Hex(-1, 0))));

    /// <summary>In the air, it's the ground under it that counts.</summary>
    [Fact]
    public void ALobIsTheSame() => running.With(app =>
    {
        Assert.True(NearlyThere(app, Above, 8) > 20);
        Assert.Equal(0, NearlyThere(app, Below, 8));
    });

    [Fact]
    public void ACarriedBallIsInFrontOfItsPlayer() => running.With(app =>
    {
        var offset = app.Sprites.CarryOffset(new Board(app.Settings).Tiles.First(tile => tile.Player is { Team: Team.Home, IsKeeper: false }).Player!.Shirt!, Facing.Right);
        Assert.Equal(0, Covered(app, PitchPainter.BallAt.On(Middle), layout => layout.CentrePixel(Middle)
            + new Point(offset.X * layout.ArtScale, offset.Y * layout.ArtScale), Middle));
    });
}
