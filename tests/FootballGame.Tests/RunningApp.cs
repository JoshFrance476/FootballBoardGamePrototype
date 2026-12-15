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
    /// <param name="load">Where the settings come from. Null = the tests' settings.json.</param>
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
                File.Copy(TestData.SettingsPath, settingsFile);
                var settings = load?.Invoke() ?? SettingsFile.Load(TestData.SettingsPath);
                settings.DarkMode = false;
                change?.Invoke(settings);
                using var app = new App(TestData.Folder, settings, hidden: true, TestData.AssetsPath, replays,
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
