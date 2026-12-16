using FootballGame.Core;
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
