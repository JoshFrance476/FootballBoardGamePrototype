using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Effects;
using FootballGame.Screens;
using FootballGame.Sprites;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Tests;

/// <summary>The goals and corner posts: where they stand, and what's in front of them.</summary>
[Collection("app")]
public sealed class GoalTests(RunningApp running)
{
    private static readonly GoalSize Size = new(22.5, 41.5, 6, 3.2);

    private static Color[] Picture(App app)
    {
        var size = app.Painter.Size;
        using var window = new RenderTarget2D(app.GraphicsDevice, size.X, size.Y);
        app.GraphicsDevice.SetRenderTarget(window);
        app.Paint();
        app.GraphicsDevice.SetRenderTarget(null);
        var pixels = new Color[size.X * size.Y];
        window.GetData(pixels);
        return pixels;
    }

    private static GoalArt.Look Look(App app, bool left, bool near, Bend? bend = null, int scale = 2) =>
        new(left, near, Size, new(app.Sprites.PitchLines!.Value, app.Sprites.PitchSize, scale, bend));

    private static bool IsPale(Color colour) => Math.Min(colour.R, Math.Min(colour.G, colour.B)) > 140;

    [Fact]
    public void TheLinesComeFromThePitchMarkings() => running.With(app =>
    {
        Assert.Equal(new PitchLines(17.5, 585.5, 13.5, 342.5), app.Sprites.PitchLines);
        Assert.Equal(178, app.Sprites.PitchLines!.Value.Middle);
    });

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.05, 1)]
    [InlineData(0.2, 0.5)]
    public void TheNetReachesTheEdgeOfTheGrassAndThePostsAreUpright(double narrower, double squash) => running.With(app =>
    {
        Bend? bend = narrower > 0 ? new Bend(narrower, squash) : null;
        var field = new Rectangle(0, 0, app.Sprites.PitchSize.X * 2, app.Sprites.PitchSize.Y * 2);
        foreach (bool left in new[] { true, false })
        {
            var look = Look(app, left, near: true, bend);
            var ground = look.Ground;
            double depth = left ? ground.Lines.Left : ground.Field.X - ground.Lines.Right;
            foreach (double along in new[] { 0, 0.5, 1 })
            {
                double y = (ground.Lines.Middle + Size.Width * (along - 0.5)) * 2, x = left ? 0 : field.Width;
                if (bend is { } tilt)
                    (x, y) = tilt.ToScreen(x, y, field);
                var net = GoalArt.PointOf(look, depth, along, 0);
                Assert.Equal(x, net.X, 2);
                Assert.Equal(y, net.Y, 2);
                var (foot, top) = (GoalArt.PointOf(look, 0, along, 0), GoalArt.PointOf(look, 0, along, Size.Height));
                Assert.Equal(foot.X, top.X, 3);
                Assert.Equal(Size.Height * 2, foot.Y - top.Y, 2);
            }
        }
    });

    [Fact]
    public void TheGoalkeeperIsBetweenTheTwoHalves() => running.With(app =>
    {
        var match = new GameScreen(app);
        app.Push(match);
        var layout = match.Match().Pitch.Layout;
        var pixels = Picture(app);
        Color At(Vector2 point) => pixels[(layout.Field.Y + (int)point.Y) * app.Painter.Size.X + layout.Field.X + (int)point.X];
        foreach (bool left in new[] { true, false })
        {
            var look = Look(app, left, near: true, scale: layout.ArtScale);
            // The near post is over their base, which is dark
            Assert.True(IsPale(At(GoalArt.PointOf(look, 0, 1, 8))));
            // The bar crosses their back at first, where it's in front, and then goes behind them
            Assert.True(IsPale(At(GoalArt.PointOf(look, 0, 0.9, Size.Height))));
            Assert.True(IsPale(At(GoalArt.PointOf(look, 0, 0.02, Size.Height))));
        }
    }, size: new(1920, 1080));

    [Fact]
    public void EveryPitchHasGoalsAndTheirSizeCanChange() => running.With(app =>
    {
        foreach (Func<Screen> screen in new Func<Screen>[] { () => new GameScreen(app), () => new FormationScreen(app) })
        {
            app.Push(screen());
            app.Settings.GoalHeight = 22.5;
            var before = Picture(app);
            app.Settings.GoalHeight = 40;
            Assert.NotEqual(before, Picture(app));
        }
    });

    [Theory]
    [InlineData(0)]
    [InlineData(0.1)]
    public void ACornerPostStandsOnEachCorner(double narrower) => running.With(app =>
    {
        var size = new CornerSize(16, 2, 9);
        Bend? bend = narrower > 0 ? new Bend(narrower, 1) : null;
        var ground = new Ground(app.Sprites.PitchLines!.Value, app.Sprites.PitchSize, 2, bend);
        foreach (bool left in new[] { true, false })
            foreach (bool near in new[] { true, false })
            {
                var look = new CornerArt.Look(left, near, size, ground);
                Vector2 foot = CornerArt.PointOf(look, 0), top = CornerArt.PointOf(look, 16);
                Assert.Equal(ground.PointOf(left ? 17.5 : 585.5, near ? 342.5 : 13.5, 0), foot);
                Assert.Equal(foot.X, top.X, 3);
                Assert.Equal(32, foot.Y - top.Y, 3);
                var (texture, corner) = app.Sprites.CornerPosts.Get(look);
                var pixels = new Color[texture.Width * texture.Height];
                texture.GetData(pixels);
                Color At(Vector2 point) => pixels[((int)point.Y - corner.Y) * texture.Width + (int)point.X - corner.X];
                Assert.True(IsPale(At((foot + top) / 2)));
                // The flag is always to the right
                var flag = At(top + new Vector2(6, 6));
                Assert.True(flag.R > 200 && flag.G < 60);
                Assert.Equal(0, At(top + new Vector2(-4, 6)).A);
            }
    });

    [Fact]
    public void ACornerPostCanBeWithoutAFlag() => running.With(app =>
    {
        var ground = new Ground(app.Sprites.PitchLines!.Value, app.Sprites.PitchSize, 2, null);
        var (texture, _) = app.Sprites.CornerPosts.Get(new(true, true, new(16, 2, 0), ground));
        var pixels = new Color[texture.Width * texture.Height];
        texture.GetData(pixels);
        Assert.DoesNotContain(pixels, pixel => pixel.R > pixel.B + 40);
    });

    /// <summary>The net is drawn over a ball that's in the goal, but not over one that's going over the bar.</summary>
    [Theory]
    [InlineData(1, 0.38, 12, true)]
    [InlineData(-1, 0.38, 12, true)]
    [InlineData(1, 0.38, 35, false)]
    [InlineData(1, 0.1, 12, false)]         // not over the line yet
    public void ABallInTheGoalIsBehindTheNet(int side, double beyond, double height, bool behind) => running.With(app =>
    {
        var (art, ui) = Sizes.PickMatchScales(app.Settings, app.Sprites, app.Painter.Size);
        var layout = new PitchLayout(app.Settings, app.Sprites, View.Pixels, Sizes.ForMatch(app.Settings, app.Painter.Size, ui), artScale: art);
        var board = new Board(app.Settings);
        foreach (var tile in board.Tiles)
            tile.Player = null;
        var pitch = new PitchPainter(app.Painter, app.Settings, app.Sprites, layout);
        var goal = side < 0 ? board.Goals.Left : board.Goals.Right;
        var size = app.Painter.Size;
        using var window = new RenderTarget2D(app.GraphicsDevice, size.X, size.Y);
        app.GraphicsDevice.SetRenderTarget(window);
        app.Painter.Begin();
        pitch.DrawBoard(board, [], ball: PitchPainter.BallAt.Between(goal, goal, 1, 0, height, beyond * side));
        app.Painter.End();
        app.GraphicsDevice.SetRenderTarget(null);
        var pixels = new Color[size.X * size.Y];
        window.GetData(pixels);

        // Is every pixel of the ball as it was drawn, or is something over it?
        var ball = app.Sprites.Ball;
        var drawn = new Color[ball.Size.X * ball.Size.Y];
        ball.Texture.GetData(drawn);
        var centre = layout.CentrePixel(goal);
        double across = layout.CentrePixel(goal + new Hex(1, 0)).X - centre.X;
        var corner = ball.Covers(new(View.Pixels.ToPixels(new Spot(centre.X + beyond * side * across, 0)).X, centre.Y - (int)(height * art)), art).Location;
        int covered = 0;
        for (int y = 0; y < ball.Size.Y; y++)
            for (int x = 0; x < ball.Size.X; x++)
                if (drawn[y * ball.Size.X + x] is { A: 255 } colour && pixels[(corner.Y + y * art) * size.X + corner.X + x * art] != colour)
                    covered++;
        Assert.Equal(behind, covered > 0);
    });

    /// <summary>A miss goes out of sight behind the space beside the pitch, whichever way its edge slants.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    [InlineData(1, 0.2)]
    [InlineData(-1, 0.2)]
    public void AMissGoesBehindTheEdgeOfThePitch(int side, double narrower) => running.With(app =>
    {
        var (art, ui) = Sizes.PickMatchScales(app.Settings, app.Sprites, app.Painter.Size);
        Bend? bend = narrower > 0 ? new Bend(narrower, 1) : null;
        var layout = new PitchLayout(app.Settings, app.Sprites, View.Pixels, Sizes.ForMatch(app.Settings, app.Painter.Size, ui), artScale: art, bend: bend);
        var board = new Board(app.Settings);
        foreach (var tile in board.Tiles)
            tile.Player = null;
        var goal = side < 0 ? board.Goals.Left : board.Goals.Right;
        var size = app.Painter.Size;
        Color[] Draw(PitchPainter.BallAt ball)
        {
            using var window = new RenderTarget2D(app.GraphicsDevice, size.X, size.Y);
            app.GraphicsDevice.SetRenderTarget(window);
            app.Painter.Begin();
            new PitchPainter(app.Painter, app.Settings, app.Sprites, layout).DrawPlayers(board, ball: ball);
            app.Painter.End();
            app.GraphicsDevice.SetRenderTarget(null);
            var pixels = new Color[size.X * size.Y];
            window.GetData(pixels);
            return pixels;
        }
        var without = Draw(PitchPainter.BallAt.Nowhere);
        List<Point> Ball(double beyond)
        {
            var with = Draw(PitchPainter.BallAt.Between(goal, goal, 1, 0.1, 35, beyond * side));
            return [.. Enumerable.Range(0, with.Length).Where(i => with[i] != without[i]).Select(i => new Point(i % size.X, i / size.X))];
        }
        // It's up the screen, where a tilted pitch is narrower, so it gets to the edge sooner
        int whole = Ball(0.3).Count;
        var partly = Ball(narrower > 0 ? 0.48 : 0.55);
        Assert.InRange(partly.Count, whole / 5, whole * 4 / 5);
        Assert.All(partly, at => Assert.True(side < 0 ? at.X >= layout.EdgeAt(at.Y, true) - 1 : at.X <= layout.EdgeAt(at.Y, false)));
        Assert.Empty(Ball(0.8));
    });

    [Fact]
    public void ColouredHexesHaveNeither() => running.With(app =>
    {
        app.Push(new GameScreen(app));
        var before = Picture(app);
        app.Settings.GoalHeight = app.Settings.CornerHeight = 40;
        Assert.Equal(before, Picture(app));
    }, settings => settings.UseSprites = false);

    [Fact]
    public void MovingASliderDoesntKeepEveryPicture() => running.With(app =>
    {
        var first = app.Sprites.Goals.Get(Look(app, true, true)).Texture;
        Assert.Same(first, app.Sprites.Goals.Get(Look(app, true, true)).Texture);
        for (int i = 0; i < 40; i++)
            app.Sprites.Goals.Get(Look(app, true, true) with { Size = Size with { Height = 10 + i } });
        Assert.True(first.IsDisposed);
    });

    [Fact]
    public void LinesHaveSmoothEdges() => running.With(app =>
    {
        // 2 pixels wide and starting half way across one, so it covers one whole pixel and half of each side
        var lines = new SmoothLines(new(10, 10), new(5, 9));
        lines.Line(new(12.5f, 8), new(12.5f, 22), 2, Color.White);
        using var texture = lines.ToTexture(app.GraphicsDevice);
        var pixels = new Color[5 * 9];
        texture.GetData(pixels);
        Assert.Equal([0, 127, 255, 127, 0], pixels.Skip(20).Take(5).Select(pixel => (int)pixel.A));
        Assert.All(pixels, pixel => Assert.Equal(pixel.A, pixel.R));        // white, multiplied by its alpha
    });
}
