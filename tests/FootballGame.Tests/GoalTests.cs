using FootballGame.Core;
using FootballGame.Effects;
using FootballGame.Screens;
using FootballGame.Sprites;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Tests;

/// <summary>The goals: where they stand, and what's in front of them.</summary>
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
        new(left, near, Size, app.Sprites.GoalLines!.Value, app.Sprites.PitchSize, scale, bend);

    private static bool IsPale(Color colour) => Math.Min(colour.R, Math.Min(colour.G, colour.B)) > 140;

    [Fact]
    public void TheGoalLinesComeFromThePitchMarkings() => running.With(app =>
        Assert.Equal(new GoalLines(17.5, 585.5, 178), app.Sprites.GoalLines));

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
            double depth = left ? look.Lines.Left : look.Field.X - look.Lines.Right;
            foreach (double along in new[] { 0, 0.5, 1 })
            {
                double y = (look.Lines.Middle + Size.Width * (along - 0.5)) * 2, x = left ? 0 : field.Width;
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

    [Fact]
    public void ColouredHexesHaveNoGoals() => running.With(app =>
    {
        app.Push(new GameScreen(app));
        var before = Picture(app);
        app.Settings.GoalHeight = 40;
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
