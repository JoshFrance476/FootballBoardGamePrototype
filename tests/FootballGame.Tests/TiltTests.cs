using FootballGame.Core;
using FootballGame.Effects;
using FootballGame.Screens;
using FootballGame.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Tests;

/// <summary>The Tilt effect: the bent picture, the places of things on it and the mouse all have to agree.</summary>
[Collection("app")]
public sealed class TiltTests(RunningApp running)
{
    private static readonly Rectangle Ground = new(357, 105, 1204, 722);

    /// <summary>Give an app effects, with just the tilt on. They're saved in its temporary folder, and it disposes of
    /// them.</summary>
    private static EffectsLayer Tilt(App app, double narrower, double squash)
    {
        app.Effects = new(app, Path.Combine(Path.GetDirectoryName(app.SettingsPath)!, "effects"));
        var layer = app.Effects.Layer;
        foreach (var effect in layer.Effects)
            effect.On = effect == layer.Tilt;
        layer.Tilt.Settings[0].Value = narrower;
        layer.Tilt.Settings[1].Value = squash;
        layer.On = true;
        return layer;
    }

    [Theory]
    [InlineData(0.05, 0)]
    [InlineData(0.1, 0.5)]
    [InlineData(0.2, 1)]
    public void TheTopIsNarrowerAndTheBottomIsnt(double narrower, double squash)
    {
        var bend = new Bend(narrower, squash);
        double cut = Ground.Width * narrower / 2;
        var (x, y) = bend.ToScreen(Ground.Left, Ground.Top, Ground);
        Assert.Equal(Ground.Left + cut, x, 6);
        Assert.Equal(Ground.Top, y, 6);
        (x, y) = bend.ToScreen(Ground.Right, Ground.Bottom, Ground);
        Assert.Equal(Ground.Right, x, 6);
        Assert.Equal(Ground.Bottom, y, 6);
    }

    [Fact]
    public void SquashMovesTheRowsUpAndNoneLeavesThem()
    {
        double middle = Ground.Center.Y;
        Assert.Equal(middle, new Bend(0.1, 0).ToScreen(500, middle, Ground).Y, 6);
        double half = new Bend(0.1, 0.5).ToScreen(500, middle, Ground).Y, full = new Bend(0.1, 1).ToScreen(500, middle, Ground).Y;
        Assert.True(full < half && half < middle);
    }

    [Theory]
    [InlineData(0.05, 0)]
    [InlineData(0.1, 0.5)]
    [InlineData(0.2, 1)]
    public void GoingThereAndBackEndsWhereItStarted(double narrower, double squash)
    {
        var bend = new Bend(narrower, squash);
        for (int x = Ground.Left; x <= Ground.Right; x += 43)
            for (int y = Ground.Top; y <= Ground.Bottom; y += 38)
            {
                var (screenX, screenY) = bend.ToScreen(x, y, Ground);
                var (backX, backY) = bend.ToGround(screenX, screenY, Ground);
                Assert.Equal(x, backX, 6);
                Assert.Equal(y, backY, 6);
            }
    }

    [Theory]
    [InlineData(0.1, 0)]
    [InlineData(0.2, 1)]
    public void ThePictureIsBentTheSameWay(double narrower, double squash) => running.With(app =>
    {
        var bend = new Bend(narrower, squash);
        var size = new Point(400, 240);
        var ground = new Rectangle(Point.Zero, size);
        // Red says how far across a pixel started, and green how far down
        var pixels = new Color[size.X * size.Y];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color(i % size.X * 255 / size.X, i / size.X * 255 / size.Y, 0);
        using var picture = new Texture2D(app.GraphicsDevice, size.X, size.Y);
        picture.SetData(pixels);
        using var output = new RenderTarget2D(app.GraphicsDevice, size.X, size.Y);
        using var batch = new SpriteBatch(app.GraphicsDevice);
        Tilt(app, narrower, squash).Tilt.Apply(batch, picture, new() { Bend = bend, Background = Color.Blue }, output);
        app.GraphicsDevice.SetRenderTarget(null);
        output.GetData(pixels);

        Assert.Equal(Color.Blue, pixels[0]);        // the top corners are beside the ground now
        Assert.Equal(Color.Blue, pixels[size.X - 1]);
        for (int y = 2; y < size.Y; y += 17)
            for (int x = 50; x < size.X - 50; x += 23)
            {
                var (fromX, fromY) = bend.ToGround(x + 0.5, y + 0.5, ground);
                var colour = pixels[y * size.X + x];
                Assert.InRange(colour.R - fromX * 255 / size.X, -2, 2);
                Assert.InRange(colour.G - fromY * 255 / size.Y, -2, 2);
            }
    });

    [Theory]
    [InlineData(0.1, 0)]
    [InlineData(0.2, 1)]
    public void ClickingWhereATileIsDrawnFindsIt(double narrower, double squash) => running.With(app =>
    {
        Tilt(app, narrower, squash);
        var match = new GameScreen(app);
        app.Push(match);
        var layout = match.Match().Pitch.Layout;
        Assert.NotNull(layout.Bend);
        foreach (var tile in match.Game.Board.Tiles)
        {
            var at = layout.OnScreen(layout.CentrePixel(tile.Coord));
            Assert.Equal(tile, layout.TileAt(new(at.X, at.Y), match.Game.Board));
            // and so does the match, with the mouse there
            match.Handle(new InputEvent(InputKind.MouseMove, at));
            Assert.Equal(tile.Coord, match.Game.HoverTile);
        }
        // The flat pitch's corner is beside the bent one
        Assert.Null(layout.TileAt(new(layout.Area.Left + 2, layout.Area.Top + 2), match.Game.Board));
    }, size: new(1920, 1080));

    [Fact]
    public void ThePitchIsFlatUnlessItsTilted() => running.With(app =>
    {
        var match = new GameScreen(app);
        app.Push(match);
        Assert.Null(match.Match().Pitch.Layout.Bend);       // no effects at all
        var layer = Tilt(app, 0, 1);
        Assert.Null(match.Match().Pitch.Layout.Bend);
        layer.Tilt.Settings[0].Value = 0.1;
        Assert.NotNull(match.Match().Pitch.Layout.Bend);
        layer.Tilt.On = false;
        Assert.Null(match.Match().Pitch.Layout.Bend);
        (layer.Tilt.On, layer.On) = (true, false);          // F9
        Assert.Null(match.Match().Pitch.Layout.Bend);
    });

    [Fact]
    public void EffectsOnThePitchLeaveTheSpaceBesideItAlone() => running.With(app =>
    {
        var layer = Tilt(app, 0.2, 1);
        foreach (var effect in layer.Effects)
            (effect.On, effect.PitchOnly) = (true, true);
        var match = new GameScreen(app);
        app.Push(match);
        var area = match.Match().Pitch.Layout.Area;
        var size = app.Painter.Size;
        using var window = new RenderTarget2D(app.GraphicsDevice, size.X, size.Y);
        app.GraphicsDevice.SetRenderTarget(window);
        app.Effects!.Draw(app.Paint);
        app.GraphicsDevice.SetRenderTarget(null);
        var pixels = new Color[size.X * size.Y];
        window.GetData(pixels);

        var background = pixels[(area.Top + 100) * size.X + area.Left - 5];      // beside the rectangle
        for (int down = 0; down < area.Height / 4; down++)      // above the goalkeepers, who can stick out
        {
            int gap = (int)(area.Width * 0.1 * (1 - (double)down / area.Height)) - 3;
            for (int across = 0; across < gap; across++)
            {
                Assert.Equal(background, pixels[(area.Top + down) * size.X + area.Left + across]);
                Assert.Equal(background, pixels[(area.Top + down) * size.X + area.Right - 1 - across]);
            }
        }
        // Above it too, where the effects reach up to cover the corner flags
        Assert.Equal(background, pixels[(area.Top - 3) * size.X + area.Center.X]);
        // but they're on the pitch
        Assert.NotEqual(background, pixels[(area.Top + 5) * size.X + area.Center.X]);
    }, size: new(1920, 1080));

    [Fact]
    public void ColouredHexesStayFlat() => running.With(app =>
    {
        Tilt(app, 0.2, 1);
        var match = new GameScreen(app);
        app.Push(match);
        Assert.Null(match.Match().Pitch.Layout.Bend);
    }, settings => settings.UseSprites = false);
}
