using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using FootballGame.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Tests;

/// <summary>The real game with a real graphics card, for the tests that draw. Its window stays hidden and
/// the game only moves on when a test tells it to.
///
/// A window belongs to the thread that made it, and xUnit runs tests on any thread, so everything goes
/// through one thread here.</summary>
public sealed class RunningApp : IDisposable
{
    private readonly BlockingCollection<Action> _jobs = [];
    private readonly Thread _thread;

    public RunningApp()
    {
        _thread = new(() =>
        {
            foreach (var job in _jobs.GetConsumingEnumerable())
                job();
        });
        _thread.Start();
    }

    /// <summary>Run something with a new app that has nothing on its stack of screens.</summary>
    /// <param name="use">What to do with it.</param>
    /// <param name="change">Changes to the settings, before the app starts.</param>
    /// <param name="size">The canvas's size. Null = 1280 x 720.</param>
    /// <param name="load">Where the settings come from. Null = the exported settings.json.</param>
    internal void With(Action<App> use, Action<Settings>? change = null, Point? size = null, Func<Settings>? load = null)
    {
        Exception? problem = null;
        using var done = new ManualResetEventSlim();
        _jobs.Add(() =>
        {
            // The real art, and a folder of its own for replays and the settings file, so tests never save into
            // the real ones
            string folder = Path.Combine(Path.GetTempPath(), "football-test-" + Guid.NewGuid().ToString("N"));
            string replays = Path.Combine(folder, "replays");
            string settingsFile = Path.Combine(folder, "settings.json");
            try
            {
                Directory.CreateDirectory(folder);
                File.Copy(ReferenceData.SettingsPath, settingsFile);
                var settings = load?.Invoke() ?? SettingsFile.Load(ReferenceData.SettingsPath);
                settings.DarkMode = false;
                change?.Invoke(settings);
                using var app = new App(ReferenceData.Folder, settings, hidden: true, ReferenceData.AssetsPath, replays,
                                        settingsFile);
                app.RunOneFrame();
                app.Painter.Size = size ?? new(1280, 720);
                use(app);
            }
            catch (Exception error)
            {
                problem = error;
            }
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
            done.Set();
        });
        done.Wait();
        if (problem != null)
            ExceptionDispatchInfo.Capture(problem).Throw();
    }

    /// <summary>What the app draws on a canvas of its painter's size.</summary>
    internal static Color[] Draw(App app)
    {
        var size = app.Painter.Size;
        using var canvas = new RenderTarget2D(app.GraphicsDevice, size.X, size.Y);
        app.GraphicsDevice.SetRenderTarget(canvas);
        app.Paint();
        app.GraphicsDevice.SetRenderTarget(null);
        var pixels = new Color[size.X * size.Y];
        canvas.GetData(pixels);
        return pixels;
    }

    /// <summary>Compare what's drawn with a picture from the Python game. The two can differ slightly where
    /// see-through colours are mixed, so a pixel only counts when a colour is out by more than that.</summary>
    /// <param name="app">The app.</param>
    /// <param name="path">The picture.</param>
    /// <param name="allowed">How many pixels can be wrong: a few are, where two letters touch.</param>
    /// <param name="ignore">Leave these areas out.</param>
    internal static void AssertLooksLike(App app, string path, int allowed, params Rectangle[] ignore)
    {
        using var picture = Texture2D.FromFile(app.GraphicsDevice, path);
        Assert.Equal(app.Painter.Size, picture.Bounds.Size);
        var expected = new Color[picture.Width * picture.Height];
        picture.GetData(expected);
        var actual = Draw(app);

        int wrong = 0;
        var area = Rectangle.Empty;
        for (int i = 0; i < expected.Length; i++)
        {
            var at = new Point(i % picture.Width, i / picture.Width);
            var (a, b) = (expected[i], actual[i]);
            if (Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B))) <= 3
                || ignore.Any(rect => rect.Contains(at)))
                continue;
            wrong++;
            var dot = new Rectangle(at, new(1, 1));
            area = area.IsEmpty ? dot : Rectangle.Union(area, dot);
        }
        if (wrong <= allowed)
            return;
        // Keep what was drawn, to look at
        string saved = Path.Combine(Path.GetTempPath(), "drawn_" + Path.GetFileName(path));
        using var drawn = new Texture2D(app.GraphicsDevice, picture.Width, picture.Height);
        drawn.SetData(actual);
        using (var file = File.Create(saved))
            drawn.SaveAsPng(file, drawn.Width, drawn.Height);
        Assert.Fail($"{Path.GetFileName(path)}: {wrong} pixels are different, in {area}. See {saved}");
    }

    public void Dispose()
    {
        _jobs.CompleteAdding();
        _thread.Join();
        _jobs.Dispose();
    }
}

/// <summary>Tests that share the one app, so they don't run at the same time.</summary>
[CollectionDefinition("app")]
public sealed class AppCollection : ICollectionFixture<RunningApp>;
