using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Screens;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Tests;

/// <summary>The match screen, in a hidden window.</summary>
[Collection("app")]
public sealed class MatchScreenTests(RunningApp running)
{
    private static readonly Point WindowSize = new(1920, 1009);

    private static void BothHuman(Settings settings) => settings.Controllers = new() { Home = "human", Away = "human" };

    private void WithMatch(Action<App, GameScreen> use) => running.With(app =>
    {
        var screen = new GameScreen(app);
        app.Push(screen);
        use(app, screen);
    }, BothHuman, WindowSize);

    /// <summary>Each timestamp is counted once, before and after the replay is saved at full time.</summary>
    [Fact]
    public void TimestampsAreCountedOnce() => WithMatch((app, screen) =>
    {
        void Mark(string note)
        {
            app.Dispatch(new(InputKind.MouseDown, screen.MarkRect.Center, Button: 1));
            app.Dispatch(new(InputKind.Text, Text: note));
            app.Dispatch(new(InputKind.KeyDown, Key: Key.Enter));
        }
        Mark("early");
        Assert.Equal(1, screen.TimestampCount);
        screen.Game.Over = true;
        app.Top!.Update();          // saves the replay
        Assert.Equal(1, screen.TimestampCount);
        Mark("late");
        Assert.Equal(2, screen.TimestampCount);
        Assert.Equal(["early", "late"], Assert.Single(app.Replays.List()).Replay.Timestamps.Select(mark => mark.Note));
    });

    /// <summary>Call Update until a condition holds, for up to some seconds. True if it did.</summary>
    private static bool UpdateUntil(App app, Func<bool> done, double seconds)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (!done() && DateTime.UtcNow < until)
        {
            app.Top!.Update();
            Thread.Sleep(10);
        }
        return done();
    }

    /// <summary>Pausing stops the computer's search, and it starts again, and plays, once the match
    /// carries on. Leaving the match stops it too.</summary>
    [Fact]
    public void TheComputerStopsThinkingWhilePausedAndCarriesOnAfter() => running.With(app =>
    {
        var screen = new GameScreen(app);
        app.Push(screen);
        screen.Update();
        Assert.True(screen.Ai.IsThinking);

        app.Push(new PauseScreen(app, screen));
        Assert.True(SpinWait.SpinUntil(() => !screen.Ai.IsThinking, TimeSpan.FromSeconds(5)), "still thinking while paused");
        int frames = screen.Game.Frames!.Count;
        app.Pop();      // Resume
        Assert.True(UpdateUntil(app, () => screen.Game.Frames!.Count > frames, 10), "didn't play after the pause");

        Assert.True(UpdateUntil(app, () => screen.Ai.IsThinking, 5));
        screen.Leave();
        Assert.True(SpinWait.SpinUntil(() => !screen.Ai.IsThinking, TimeSpan.FromSeconds(5)), "still thinking after leaving");
    }, settings =>
    {
        settings.Controllers = new() { Home = "ai", Away = "ai" };
        settings.AiEngine = "planner";
        settings.AiPlanSeconds = 0.5;
        settings.AiMoveDelay = 0;
    }, WindowSize);
}
