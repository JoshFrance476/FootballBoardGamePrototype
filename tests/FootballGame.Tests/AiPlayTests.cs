using System.Diagnostics;
using FootballGame.Core;
using FootballGame.Core.Ai;

namespace FootballGame.Tests;

/// <summary>How the AI plays. Its searches run against the clock (and the tree search uses random
/// numbers), so these check that it plays sensibly, not which exact moves it makes.</summary>
[Collection("needs the whole processor")]
public class AiPlayTests
{
    private static Settings NewSettings() => SettingsFile.Load(TestData.SettingsPath);

    // --- Whole matches ---

    /// <summary>Something that chooses moves, newly made for each match.</summary>
    private delegate Func<Game, Move> PlayerMaker(int seed);

    private static Func<Game, Move> RandomPlayer(int seed)
    {
        var random = new Random(seed);
        return game => Playouts.RandomMove(game, random);
    }

    private static PlayerMaker PlannerPlayer(double seconds) => _ =>
    {
        var player = new TurnPlayer();
        return game => player.NextMove(game, seconds);
    };

    private static PlayerMaker TreePlayer(int iterations) => seed =>
    {
        var random = new Random(seed);
        return game => Mcts.Choose(game, new(ThinkingTime.Unlimited), random, maxIterations: iterations).Move;
    };

    /// <summary>Matches with seeded dice, each player taking turns to be home. Every move is checked to
    /// be legal.</summary>
    private static (int Won, int Lost) Play(PlayerMaker first, PlayerMaker second, int matches, Settings? settings = null)
    {
        settings ??= NewSettings();
        int won = 0, lost = 0;
        Parallel.For(0, matches, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, match =>
        {
            var game = new Game(new Board(settings), new Random(1000 + match).NextDouble);
            var side = match % 2 == 0 ? Team.Home : Team.Away;
            Func<Game, Move> us = first(2 * match), them = second(2 * match + 1);
            while (!game.Over)
            {
                var move = (game.ActiveTeam == side ? us : them)(game);
                Assert.Contains(move, game.LegalMoves());
                game.Perform(move);
            }
            int lead = game.Score[side] - game.Score[side.Other()];
            if (lead > 0)
                Interlocked.Increment(ref won);
            else if (lead < 0)
                Interlocked.Increment(ref lost);
        });
        return (won, lost);
    }

    /// <summary>With no time limit but few plans to look at, so it plays the same on a slow or busy
    /// computer.</summary>
    [Fact]
    public void PlannerBeatsRandomPlay()
    {
        var settings = NewSettings();
        settings.AiPlanWidth = 4;
        settings.AiPlansChecked = 4;
        settings.AiReplyWidth = 1;
        settings.AiRepliesChecked = 1;
        var (won, lost) = Play(PlannerPlayer(ThinkingTime.Unlimited), RandomPlayer, 8, settings);
        Assert.True(won >= 6 && lost == 0, $"won {won}, lost {lost} of 8");
    }

    [Fact]
    public void TreeSearchBeatsRandomPlay()
    {
        var (won, lost) = Play(TreePlayer(15), RandomPlayer, 16);
        Assert.True(won >= 13 && lost == 0, $"won {won}, lost {lost} of 16");
    }

    [Fact]
    public void PlannerPlaysBetterWithMoreTime()
    {
        var (won, lost) = Play(PlannerPlayer(0.4), PlannerPlayer(0.001), 10);
        Assert.True(won > lost, $"won {won}, lost {lost} of 10");
    }

    // --- Clear positions ---

    /// <summary>A position with only these players on the pitch.</summary>
    private static Game Position(Hex ball, int actions, params (Hex At, Team Team, string[] Actions)[] players)
    {
        var game = new Game(new Board(NewSettings()), () => 0);
        foreach (var tile in game.Board.Tiles)
            tile.Player = null;
        int number = 1;
        foreach (var (at, team, names) in players)
            game.Board[at].Player = new Player
            {
                Team = team, Actions = names, Number = number++, Facing = team == Team.Home ? Facing.Right : Facing.Left,
            };
        game.Board.Ball = ball;
        game.ActiveTeam = Team.Home;
        game.ActionPoints = actions;      // in the tests' settings, everything costs 1
        game.HadBall.Clear();
        game.HadBall.Add(ball);
        return game;
    }

    private static Move PlannerChoice(Game game) => new TurnPlayer().NextMove(game, 20);

    private static Move TreeChoice(Game game) => Mcts.Search(game, new(ThinkingTime.Unlimited), new Random(1), maxIterations: 300).Move;

    public static TheoryData<string> Engines => ["planner", "mcts"];

    private static Move Choice(string engine, Game game) => engine == "planner" ? PlannerChoice(game) : TreeChoice(game);

    /// <summary>One tile from goal with one action left: shoot.</summary>
    [Theory, MemberData(nameof(Engines))]
    public void ShootsFromOneTile(string engine)
    {
        var board = new Board(NewSettings());
        var goal = board.GoalAttackedBy(Team.Home);
        var spot = HexMath.Neighbours(goal).First(board.Contains);
        var far = board.Tiles.First(tile => HexMath.Distance(tile.Coord, goal) > 8).Coord;
        var game = Position(spot, 1, (spot, Team.Home, ["shoot", "pass"]), (far, Team.Away, ["pass"]));
        Assert.Equal(new Move(spot, "shoot", goal), Choice(engine, game));
    }

    /// <summary>The carrier is boxed in by opponents with a free teammate up the pitch: they don't
    /// keep the ball there.</summary>
    [Theory, MemberData(nameof(Engines))]
    public void PassesInsteadOfBeingTackled(string engine)
    {
        Hex at = new(3, 3);
        var game = Position(at, 1,
            (at, Team.Home, ["pass"]),
            (new(1, 2), Team.Home, ["pass"]), (new(6, 1), Team.Home, ["pass"]), (new(5, 3), Team.Home, ["pass"]),
            (new(2, 3), Team.Away, ["reposition"]), (new(3, 2), Team.Away, ["reposition"]), (new(2, 4), Team.Away, ["reposition"]));
        var targets = ActionOutcomes.For(game.Board, game.Board[at], "pass");
        Assert.Contains(targets.Values, pass => pass.Intercepts.Count == 0);

        // Whatever else it does first, it passes to a teammate without risking the ball
        var player = new TurnPlayer();
        for (int moves = 0; game.ActiveTeam == Team.Home && moves < 20; moves++)
        {
            var move = engine == "planner" ? player.NextMove(game, 20) : TreeChoice(game);
            if (move.Action == "pass" && move.From == game.Board.Ball)
            {
                var pass = ActionOutcomes.For(game.Board, game.Board[move.From!.Value], "pass")[move.Target!.Value];
                Assert.Empty(pass.Intercepts);
                return;
            }
            game.Perform(move);
        }
        Assert.Fail("It never passed");
    }

    // --- In the live game ---

    private static Settings QuickAi(string engine)
    {
        var settings = NewSettings();
        settings.AiEngine = engine;
        settings.AiPlanSeconds = settings.AiThinkSeconds = 0.005;
        settings.AiMoveDelay = 0;
        settings.Controllers = new() { Home = "ai", Away = "ai" };
        return settings;
    }

    private static void UpdateUntil(AiController ai, Game game, Func<bool> done)
    {
        var watch = Stopwatch.StartNew();
        while (!done())
        {
            ai.Update(game);
            Assert.True(watch.Elapsed.TotalSeconds < 120, "It took too long");
            Thread.Sleep(0);
        }
    }

    /// <summary>The computer plays a whole match against itself through the controller.</summary>
    [Theory, MemberData(nameof(Engines))]
    public void ControllerPlaysAMatch(string engine)
    {
        var settings = QuickAi(engine);
        settings.TurnsPerTeam = 3;
        var game = new Game(new Board(settings), new Random(1).NextDouble);
        var ai = new AiController(settings);
        UpdateUntil(ai, game, () => game.Over);
        Assert.Null(ai.Highlight);
    }

    /// <summary>The chosen move is shown on the real game, and only played after AI_MOVE_DELAY.</summary>
    [Fact]
    public void ControllerShowsTheMoveFirst()
    {
        var settings = QuickAi("planner");
        settings.AiMoveDelay = 1000;
        settings.AiPlanSeconds = 3;         // enough to find something better than End turn
        var game = new Game(new Board(settings), () => 0);
        string before = PositionKey.Of(game);
        var ai = new AiController(settings);
        UpdateUntil(ai, game, () => ai.Highlight != null);
        Assert.Equal(Team.Home, game.Selected!.Player!.Team);
        ai.Update(game);
        Assert.Equal(before, PositionKey.Of(game));

        settings.AiMoveDelay = 0;
        ai.Update(game);
        Assert.NotEqual(before, PositionKey.Of(game));
        Assert.Null(game.Selected);
        Assert.Null(ai.Highlight);
    }

    [Fact]
    public void ControllerLeavesHumanTeamsAlone()
    {
        var settings = QuickAi("planner");
        var game = new Game(new Board(settings), () => 0);
        var ai = new AiController(settings, new() { Home = "human", Away = "ai" });
        string before = PositionKey.Of(game);
        for (int i = 0; i < 5; i++)
            ai.Update(game);
        Assert.False(ai.IsThinking);
        Assert.Equal(before, PositionKey.Of(game));
        game.EndTurn();
        ai.Update(game);
        UpdateUntil(ai, game, () => game.ActiveTeam == Team.Home);
    }

    /// <summary>Pausing stops the thinking promptly, and it carries on afterwards. Update never waits for
    /// the search, so the window keeps redrawing.</summary>
    [Theory, MemberData(nameof(Engines))]
    public void ControllerCanBeStopped(string engine)
    {
        var settings = QuickAi(engine);
        settings.AiPlanSeconds = settings.AiThinkSeconds = 1000;
        settings.AiPlansChecked = 1000;
        settings.AiPlanWidth = 1000;
        settings.AiPositionMinGain = 1000;          // no instant positioning steps: it has to search
        var game = new Game(new Board(settings), () => 0);
        var ai = new AiController(settings);
        var longest = TimeSpan.Zero;
        for (int i = 0; i < 20; i++)
        {
            var watch = Stopwatch.StartNew();
            ai.Update(game);
            longest = watch.Elapsed > longest ? watch.Elapsed : longest;
            Thread.Sleep(10);
        }
        Assert.True(ai.IsThinking);
        Assert.True(longest.TotalMilliseconds < 100, $"Update took {longest.TotalMilliseconds} ms");

        ai.Stop();
        Assert.True(SpinWait.SpinUntil(() => !ai.IsThinking, 5000), "It kept thinking");
        Assert.Null(ai.Highlight);

        settings.AiPlanSeconds = settings.AiThinkSeconds = 0.01;
        settings.AiPlanWidth = 5;
        string before = PositionKey.Of(game);
        UpdateUntil(ai, game, () => PositionKey.Of(game) != before);
        ai.Stop();
    }
}

/// <summary>The AI plays worse when other tests are using the processor, so these run on their own.</summary>
[CollectionDefinition("needs the whole processor", DisableParallelization = true)]
public sealed class WholeProcessor;
