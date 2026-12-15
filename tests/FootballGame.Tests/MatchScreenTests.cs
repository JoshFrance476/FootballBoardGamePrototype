using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Screens;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Tests;

/// <summary>The match against the Python game's screenshots (reference/export/screens/13 to 17), made the same
/// way as its tools/export_screens.py made them: both teams human, at 1920 x 1009, in light colours.</summary>
[Collection("app")]
public sealed class MatchScreenTests(RunningApp running)
{
    private static readonly Point WindowSize = new(1920, 1009);

    private static void BothHuman(Settings settings) => settings.Controllers = new() { Home = "human", Away = "human" };

    private void WithMatch(Action<App, GameScreen> use) => running.With(app =>
    {
        // Josh's settings have dark mode on, but the screenshot tool never swaps its colours in, so the
        // pause menu says "Dark mode: On" over light colours
        app.Settings.DarkMode = true;
        var screen = new GameScreen(app);
        app.Push(screen);
        use(app, screen);
    }, BothHuman, WindowSize);

    /// <summary>Update the top screen and compare what's drawn with a screenshot.</summary>
    private static void AssertLooksLike(App app, string name, int allowed = 20)
    {
        app.Top!.Update();
        RunningApp.AssertLooksLike(app, ReferenceData.ScreenPath(name), allowed);
    }

    /// <summary>Where a tile's centre is on the screen, rounded, as export_screens works it out.</summary>
    private static Point TilePoint(GameScreen screen, Hex coord)
    {
        var centre = screen.Match().Pitch.Layout.Centre(coord);
        return new((int)Math.Round(centre.X, MidpointRounding.ToEven), (int)Math.Round(centre.Y, MidpointRounding.ToEven));
    }

    /// <summary>The first outfield player of the team to play gets the ball and is clicked on, their first
    /// passing action is chosen, and the mouse goes over its first target.</summary>
    internal static void AimPass(App app, GameScreen screen)
    {
        var game = screen.Game;
        var carrier = game.Board.Tiles.First(tile => tile.Player is { IsKeeper: false } player && player.Team == game.ActiveTeam);
        game.Board.Ball = carrier.Coord;
        var at = TilePoint(screen, carrier.Coord);
        app.Dispatch(new(InputKind.MouseDown, at, Button: 1));
        app.Dispatch(new(InputKind.MouseUp, at, Button: 1));
        var pass = carrier.Player!.Actions.FirstOrDefault(name => name.Contains("pass"));
        Assert.NotNull(pass);
        game.ChooseAction(pass);
        var target = game.Options.Keys.Order().First();
        app.Dispatch(new(InputKind.MouseMove, TilePoint(screen, target)));
    }

    [Fact]
    public void KickOffLooksLikePythons() => WithMatch((app, _) => AssertLooksLike(app, "13_match_kickoff"));

    [Fact]
    public void AimingAPassLooksLikePythons() => WithMatch((app, screen) =>
    {
        AimPass(app, screen);
        AssertLooksLike(app, "14_match_pass_aimed");
    });

    [Fact]
    public void PausedLooksLikePythons() => WithMatch((app, screen) =>
    {
        AimPass(app, screen);
        app.Push(new PauseScreen(app, screen));
        AssertLooksLike(app, "15_match_paused");
    });

    [Fact]
    public void TimestampNoteLooksLikePythons() => WithMatch((app, screen) =>
    {
        AimPass(app, screen);
        app.Push(new NoteScreen(app, "Add a timestamp", "", _ => { }, screen));
        AssertLooksLike(app, "16_match_timestamp_note");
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

    /// <summary>What export_screens does after aiming the pass: three turns of one step each.</summary>
    internal static void PlayAFewSteps(Core.Game game)
    {
        game.Selected = null;
        game.ChosenAction = null;
        for (int i = 0; i < 3; i++)
        {
            var tile = game.OwnTiles().FirstOrDefault(tile => game.CanStep(tile) && game.StepTargets(tile).Count > 0);
            if (tile == null)
                break;
            game.Perform(new(tile.Coord, Move.Step, game.StepTargets(tile)[0]));
            game.EndTurn();
        }
    }

    /// <summary>A few steps and ends of turn, then full time.</summary>
    [Fact]
    public void FullTimeLooksLikePythons() => WithMatch((app, screen) =>
    {
        AimPass(app, screen);
        PlayAFewSteps(screen.Game);
        screen.Game.Over = true;
        AssertLooksLike(app, "17_match_full_time");
        Assert.Single(Directory.GetFiles(app.Replays.Folder));      // saved at full time, and only once
    });
}
