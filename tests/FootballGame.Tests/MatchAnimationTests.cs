using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Screens;
using FootballGame.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Game = FootballGame.Core.Game;

namespace FootballGame.Tests;

/// <summary>The ball moving when it's passed, players sliding when they move, and the Polish panel.</summary>
[Collection("app")]
public sealed class MatchAnimationTests(RunningApp running)
{
    private const double Speed = 4;

    private static Settings MakeSettings()
    {
        var settings = SettingsFile.Load(TestData.SettingsPath);
        (settings.BallPassAnimation, settings.BallPassSpeed, settings.BallPassSpin) = (true, Speed, 0.5);
        (settings.BallLobAnimation, settings.BallLobSpeed, settings.BallLobHeight) = (true, Speed, 10);
        (settings.BallShotAnimation, settings.BallShotSpeed, settings.BallShotHeight, settings.BallShotDelay) = (true, Speed, 12, 1);
        settings.BallShotMissDelay = 0.5;
        (settings.PlayerMoveAnimation, settings.PlayerMoveSpeed) = (true, Speed);
        settings.InterceptChance = 0;       // so a pass always gets there
        return settings;
    }

    /// <summary>A game where the player with the ball has just used an action, and what it did to the ball.</summary>
    private static (Game Game, Replay Record, Hex From, Hex To) After(Settings settings, string action, Func<double>? roll = null)
    {
        var game = new Game(new Board(settings), roll ?? (() => 0.999));
        var carrier = game.Board.Tiles.First(tile => tile.Player is { Team: Team.Home, Role: "outfield" });
        var player = carrier.Player!;
        carrier.Player = new() { Team = player.Team, Role = player.Role, Facing = player.Facing, Actions = [action] };
        game.Board.Ball = carrier.Coord;
        game.StartRecording();
        var record = Replay.OfLiveMatch(game);
        var move = game.LegalMoves().First(move => move.From == carrier.Coord && move.Action == action);
        game.Perform(move);
        return (game, record, carrier.Coord, game.Board.Ball);
    }

    private static PitchPainter.BallOnItsWay Moving(PitchPainter.BallAt ball) =>
        Assert.NotNull(ball.Moving);

    [Fact]
    public void APassGoesFromOneTileToTheOtherSlowingDown()
    {
        var settings = MakeSettings();
        var (_, record, from, to) = After(settings, "pass");
        var animation = new MatchAnimation(settings);
        Assert.Equal(PitchPainter.BallAt.Board, animation.Show(record, 0).Ball);

        var shares = new List<double>();
        for (int i = 0; i < 1000 && animation.Show(record, 1).Ball.Moving is { } ball; i++)
        {
            Assert.Equal((from, to), (ball.From, ball.To));
            shares.Add(ball.Share);
            Clock.Skipped += 0.05;
        }
        Assert.InRange(shares.Count, 4, 60);        // 1 to 3 tiles, at 4 tiles a second
        Assert.InRange(shares[0], 0, 0.1);
        Assert.InRange(shares[^1], 0.9, 1);
        var steps = shares.Zip(shares.Skip(1), (a, b) => b - a).ToList();
        Assert.All(steps, step => Assert.True(step > 0));
        Assert.True(steps[^1] < steps[0] / 2, "didn't slow down");
        Assert.Equal(PitchPainter.BallAt.Board, animation.Show(record, 1).Ball);     // and it stays there
    }

    [Fact]
    public void ItArrivesTheRightWayUp()
    {
        var settings = MakeSettings();
        settings.BallPassSpin = 0.37;
        var (_, record, _, _) = After(settings, "pass");
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        var ball = Moving(animation.Show(record, 1).Ball);
        while (animation.Show(record, 1).Ball.Moving is { } next)
        {
            ball = next;
            Clock.Skipped += 0.02;
        }
        double whole = ball.Turns / ball.Share;
        Assert.Equal(Math.Round(whole), whole, 6);
        Assert.NotEqual(0, Math.Round(whole));
    }

    [Fact]
    public void NoSpinMeansNoTurning()
    {
        var settings = MakeSettings();
        settings.BallPassSpin = 0;
        var (_, record, _, _) = After(settings, "pass");
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        animation.Show(record, 1);
        Clock.Skipped += 0.1;
        Assert.Equal(0, Moving(animation.Show(record, 1).Ball).Turns);
    }

    [Fact]
    public void TurnedOffTheBallJumps()
    {
        var settings = MakeSettings();
        settings.BallPassAnimation = false;
        var (_, record, _, _) = After(settings, "pass");
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        Assert.Equal(PitchPainter.BallAt.Board, animation.Show(record, 1).Ball);
    }

    [Fact]
    public void AnInterceptedPassGoesToWhoeverTookIt()
    {
        var settings = MakeSettings();
        var (_, record, from, _) = After(settings, "pass");
        // The same move, but the ball ended up somewhere else
        var taken = new Hex(0, 0);
        var before = record.Frames[1];
        record.Frames[1] = new()
        {
            Move = before.Move, By = before.By, Message = before.Message,
            State = new()
            {
                Players = before.State.Players, Ball = taken, Score = before.State.Score, Team = before.State.Team,
                Turn = before.State.Turn, Actions = before.State.Actions, Over = before.State.Over,
            },
        };
        Assert.Equal((from, taken), record.PassInto(1, settings));
    }

    [Theory]
    [InlineData("pass", true)]
    [InlineData("lob", true)]
    [InlineData("dribble", false)]
    [InlineData("reposition", false)]
    [InlineData("turn", false)]
    public void OnlyPassesAreShown(string action, bool shown)
    {
        var settings = MakeSettings();
        var (_, record, _, _) = After(settings, action);
        Assert.Null(record.PassInto(0, settings));
        Assert.Equal(shown, record.PassInto(1, settings) != null);
    }

    [Fact]
    public void AnActionThatsGoneFromTheSettingsIsntAPass()
    {
        var settings = MakeSettings();
        var (_, record, _, _) = After(settings, "pass");
        settings.Actions.Remove("pass");
        Assert.Null(record.PassInto(1, settings));
    }

    /// <summary>Looking back goes to earlier frames, which shouldn't play passes backwards.</summary>
    [Fact]
    public void GoingBackStopsIt()
    {
        var settings = MakeSettings();
        var (game, record, _, _) = After(settings, "pass");
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        Moving(animation.Show(record, 1).Ball);
        Assert.Equal(PitchPainter.BallAt.Board, animation.Show(record, 0).Ball);
        Moving(animation.Show(record, 1).Ball);          // forward again plays it again
        game.EndTurn();                             // and nothing waits for it
        Moving(animation.Show(record, 2).Ball);
    }

    // --- Lobs and shots ---

    /// <summary>Every place the ball is on its way, until it's on the board again.</summary>
    private static List<PitchPainter.BallOnItsWay> Flight(MatchAnimation animation, Replay record)
    {
        var flight = new List<PitchPainter.BallOnItsWay>();
        while (flight.Count < 1000 && animation.Show(record, 1).Ball.Moving is { } ball)
        {
            flight.Add(ball);
            Clock.Skipped += 0.02;
        }
        return flight;
    }

    [Fact]
    public void ALobGoesUpAndComesDownAtASteadySpeed()
    {
        var settings = MakeSettings();
        settings.LoftedMissChance = 0;
        var (_, record, from, to) = After(settings, "lob");
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        var flight = Flight(animation, record);
        Assert.Equal((from, to), (flight[0].From, flight[0].To));
        Assert.InRange(flight[0].Height, 0, 3);
        Assert.InRange(flight[^1].Height, 0, 3);
        var highest = flight.MaxBy(ball => ball.Height);
        Assert.InRange(highest.Share, 0.4, 0.6);
        var (a, b) = (HexMath.ToPixel(from, 1), HexMath.ToPixel(to, 1));
        double tiles = Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2)) / Math.Sqrt(3);
        Assert.Equal(10 * tiles, highest.Height, 0.5);
        double first = flight[flight.Count / 4].Share - flight[0].Share, later = flight[flight.Count / 4 * 3].Share - flight[flight.Count / 4 * 2].Share;
        Assert.InRange(later / first, 0.7, 1.4);
    }

    [Fact]
    public void PassesStayOnTheGround()
    {
        var settings = MakeSettings();
        var (_, record, _, _) = After(settings, "pass");
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        Assert.All(Flight(animation, record), ball => Assert.Equal(0, ball.Height));
    }

    /// <summary>A home player two tiles from the goal shoots, with the away goalkeeper on the goal's tile.</summary>
    /// <param name="rolls">For being on target, then for the save.</param>
    private static (Game Game, Replay Record, Hex From, Hex Goal) AfterShot(Settings settings, params double[] rolls)
    {
        var board = new Board(settings);
        var goal = board.GoalAttackedBy(Team.Home);
        var from = goal + new Hex(-2, 0);
        foreach (var tile in board.Tiles)
            tile.Player = null;
        board[from].Player = new() { Team = Team.Home, Role = "outfield", Facing = Facing.Right, Actions = ["shoot"] };
        board[goal].Player = new() { Team = Team.Away, Role = "goalkeeper", Facing = Facing.Left, Actions = [] };
        board.Ball = from;
        var left = new Queue<double>(rolls);
        var game = new Game(board, () => left.Count > 0 ? left.Dequeue() : 0.999);
        game.StartRecording();
        var record = Replay.OfLiveMatch(game);
        game.Perform(game.LegalMoves().First(move => move.Action == "shoot"));
        return (game, record, from, goal);
    }

    [Theory]
    [InlineData(ShotEnd.Missed, 0.999)]
    [InlineData(ShotEnd.Saved, 0.0, 0.0)]
    [InlineData(ShotEnd.Goal, 0.0, 0.999)]
    public void AShotIsFoundWithHowItWent(ShotEnd end, params double[] rolls)
    {
        var settings = MakeSettings();
        var (_, record, from, goal) = AfterShot(settings, rolls);
        Assert.Equal(new Shot(from, goal, end, AtLeft: false), record.ShotInto(1, settings));
        Assert.Null(record.ShotInto(0, settings));
        Assert.Null(record.PassInto(1, settings));
    }

    [Fact]
    public void ASaveEndsAboveTheGoalkeepersTileThenInTheirHands()
    {
        var settings = MakeSettings();
        var (_, record, _, _) = AfterShot(settings, 0, 0);
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        var flight = Flight(animation, record);
        Assert.All(flight, ball => Assert.Equal(0, ball.Beyond));
        Assert.InRange(flight[^1].Height, 11, 12);
        Assert.Equal(PitchPainter.BallAt.Board, animation.Show(record, 1).Ball);
    }

    [Fact]
    public void AMissClearsTheBar()
    {
        var settings = MakeSettings();
        var (_, record, _, _) = AfterShot(settings, 0.999);
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        var flight = Flight(animation, record);
        // The goal line is 0.23 of a tile past the middle of the goal's tile, which is two tiles away
        var over = flight.Where(ball => ball.Share * (2 + ball.Beyond) >= 2.23).ToList();
        Assert.NotEmpty(over);
        Assert.All(over, ball => Assert.True(ball.Height >= settings.GoalHeight + 9.9));
        // It's shown until it's right off the pitch, and is still moving then
        Assert.InRange(flight[^1].Share * (2 + flight[^1].Beyond), 2.6, 2.73);
        Assert.True(flight[^1].Share - flight[^2].Share > 0.005);
        Assert.Equal(1, animation.Show(record, 1).Frame);
        // Then it's out of sight for a while
        Assert.Equal(PitchPainter.BallAt.Nowhere, animation.Show(record, 1).Ball);
        Clock.Skipped += 0.3;
        Assert.Equal(PitchPainter.BallAt.Nowhere, animation.Show(record, 1).Ball);
        Clock.Skipped += 0.2;
        Assert.Equal(PitchPainter.BallAt.Board, animation.Show(record, 1).Ball);
    }

    [Fact]
    public void TheNextMoveDoesntWaitForAMissedBall()
    {
        var settings = MakeSettings();
        var (game, record, _, goal) = AfterShot(settings, 0.999);
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        animation.Show(record, 1);
        Clock.Skipped += 0.6;
        Assert.Equal(PitchPainter.BallAt.Nowhere, animation.Show(record, 1).Ball);
        // The goalkeeper has it, and sets off with it
        game.EndTurn();
        animation.Show(record, 2);
        game.Perform(game.LegalMoves().First(move => move.From == goal && move.Action == Move.Step));
        Assert.Equal(PitchPainter.BallAt.Board, animation.Show(record, 3).Ball);
    }

    [Fact]
    public void AGoalDropsInTheNetAndWaitsBeforeKickOff()
    {
        var settings = MakeSettings();
        var (_, record, from, goal) = AfterShot(settings, 0, 0.999);
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        var shown = animation.Show(record, 1);
        Assert.Equal(0, shown.Frame);       // still where everyone was
        Assert.True(animation.ShowingGoal);
        Clock.Skipped += 0.61;              // a bit over two tiles at 4 a second, so it's just in the net
        shown = animation.Show(record, 1);
        var ball = Moving(shown.Ball);
        Assert.Equal((from, goal, 1.0), (ball.From, ball.To, ball.Share));
        Assert.InRange(ball.Height, 11, 12);
        Assert.True(ball.Beyond > 0.23);    // over the line
        // It falls faster and faster
        Clock.Skipped += 0.2;
        double first = ball.Height - Moving(animation.Show(record, 1).Ball).Height;
        Clock.Skipped += 0.2;
        double both = ball.Height - Moving(animation.Show(record, 1).Ball).Height;
        Assert.InRange(first, 0.5, 5);
        Assert.True(both > 2.5 * first);
        // The delay is from when it's on the ground
        Clock.Skipped += 0.2;
        Assert.Equal(0, Moving(animation.Show(record, 1).Ball).Height);
        Clock.Skipped += 0.8;
        Assert.Equal(0, animation.Show(record, 1).Frame);
        Clock.Skipped += 0.2;
        shown = animation.Show(record, 1);
        Assert.Equal((1, PitchPainter.BallAt.Board), (shown.Frame, shown.Ball));
        Assert.False(animation.ShowingGoal);
    }

    [Fact]
    public void TheMatchMovingOnEndsAGoal()
    {
        var settings = MakeSettings();
        var (game, record, _, _) = AfterShot(settings, 0, 0.999);
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        animation.Show(record, 1);
        game.EndTurn();
        Assert.Equal(2, animation.Show(record, 2).Frame);
        Assert.False(animation.ShowingGoal);
    }

    [Fact]
    public void TurnedOffLobsAndShotsJump()
    {
        var settings = MakeSettings();
        settings.BallLobAnimation = settings.BallShotAnimation = false;
        foreach (var record in new[] { After(settings, "lob").Record, AfterShot(settings, 0, 0.999).Record })
        {
            var animation = new MatchAnimation(settings);
            animation.Show(record, 0);
            var shown = animation.Show(record, 1);
            Assert.Equal((1, PitchPainter.BallAt.Board), (shown.Frame, shown.Ball));
        }
    }

    /// <summary>A click while a goal's on show is for skipping it, and nothing else.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AClickSkipsToKickOff(bool art) => running.With(app =>
    {
        var screen = new GameScreen(app);
        app.Push(screen);
        var goal = screen.Game.Board.GoalAttackedBy(Team.Home);
        var shooter = goal + new Hex(-1, 0);
        screen.Game.Board[shooter].Player = new() { Team = Team.Home, Role = "outfield", Facing = Facing.Right, Actions = ["shoot"] };
        screen.Game.Board.Ball = shooter;
        Picture(app);
        screen.Game.Perform(screen.Game.LegalMoves().First(move => move.Action == "shoot"));
        Assert.Equal(1, screen.Game.Score[Team.Home]);
        Picture(app);
        Clock.Skipped += 0.5;
        var inTheNet = Picture(app);
        // Somewhere one of the away team, whose turn it is now, could be selected
        var theirs = screen.Game.Board.Tiles.First(tile => tile.Player is { Team: Team.Away });
        var layout = screen.Match().Pitch.Layout;
        var at = layout.OnScreen(layout.CentrePixel(theirs.Coord));
        void Click()
        {
            app.Dispatch(new(InputKind.MouseDown, at, Button: 1));
            app.Dispatch(new(InputKind.MouseUp, at, Button: 1));
        }
        Click();
        Assert.Null(screen.Game.Selected);
        Assert.NotEqual(inTheNet, Picture(app));
        Click();
        Assert.Equal(theirs, screen.Game.Selected);
    }, settings =>
    {
        settings.UseSprites = art;
        settings.BallShotDelay = 30;
        settings.ShotChance = new() { [1] = 1 };
        settings.KeeperSaveChance = new() { [0] = 0 };
        settings.Controllers = new() { Home = "human", Away = "human" };
    }, new(1920, 1009));

    // --- Players ---

    /// <summary>A match with just these players on the pitch, recording.</summary>
    private static (Game Game, Replay Record) With(Settings settings, Hex ball, double roll, params (Hex At, Team Team, string[] Actions)[] players)
    {
        var board = new Board(settings);
        foreach (var tile in board.Tiles)
            tile.Player = null;
        foreach (var (at, team, actions) in players)
            board[at].Player = new() { Team = team, Role = "outfield", Facing = team == Team.Home ? Facing.Right : Facing.Left, Actions = [.. actions] };
        board.Ball = ball;
        var game = new Game(board, () => roll);
        game.StartRecording();
        return (game, Replay.OfLiveMatch(game));
    }

    private static readonly Hex Middle = new(3, 3), Right = new(4, 3);

    [Fact]
    public void APlayerSlidesAtTheSameSpeedAllTheWay()
    {
        var settings = MakeSettings();
        var (game, record) = With(settings, new(0, 0), 0, (Middle, Team.Home, ["sprint"]));
        var animation = new MatchAnimation(settings);
        Assert.Empty(animation.Show(record, 0).Players);
        var to = new Hex(5, 3);         // two tiles, so half a second at 4 tiles a second
        game.Perform(new(Middle, "sprint", to));

        var start = animation.Show(record, 1).Players[to];
        Assert.Equal((Middle, to), (start.From, start.To));
        Assert.InRange(start.Share, 0, 0.05);
        foreach (double expected in new[] { 0.25, 0.5, 0.75 })
        {
            Clock.Skipped += 0.125;
            Assert.InRange(animation.Show(record, 1).Players[to].Share, expected, expected + 0.1);
        }
        Clock.Skipped += 0.125;
        Assert.Empty(animation.Show(record, 1).Players);
    }

    [Fact]
    public void TurnedOffPlayersJump()
    {
        var settings = MakeSettings();
        settings.PlayerMoveAnimation = false;
        var (game, record) = With(settings, Right, 0, (Middle, Team.Home, []));
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        game.Perform(new(Middle, Move.Step, Right));
        var shown = animation.Show(record, 1);
        Assert.Empty(shown.Players);
        Assert.Equal(PitchPainter.BallAt.Board, shown.Ball);        // and the ball doesn't wait for them
    }

    [Fact]
    public void ACarriedBallGoesWithThePlayer()
    {
        var settings = MakeSettings();
        var (game, record) = With(settings, Middle, 0, (Middle, Team.Home, []));
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        game.Perform(new(Middle, Move.Step, Right));
        var shown = animation.Show(record, 1);
        Assert.Contains(Right, shown.Players);
        Assert.Equal(PitchPainter.BallAt.Board, shown.Ball);
    }

    [Fact]
    public void ALooseBallWaitsForThePlayerToReachIt()
    {
        var settings = MakeSettings();
        var (game, record) = With(settings, Right, 0, (Middle, Team.Home, []));
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        game.Perform(new(Middle, Move.Step, Right));
        var ball = Moving(animation.Show(record, 1).Ball);
        Assert.Equal((Right, Right), (ball.From, ball.To));
        Clock.Skipped += 1;
        Assert.Equal(PitchPainter.BallAt.Board, animation.Show(record, 1).Ball);
    }

    [Fact]
    public void AWonBallStaysWithTheOtherPlayerUntilTheTacklerArrives()
    {
        var settings = MakeSettings();
        // Every step that can tackle the carrier: a roll of 0 always wins
        var (game, record) = With(settings, Right, 0, (Middle, Team.Home, []), (Right, Team.Away, []));
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        var tackle = game.LegalMoves().First(move => move.Action == Move.Step
                                                     && Challenges.MovingTackle(game.Board, game.Board[Middle], move.Target!.Value) != null);
        game.Perform(tackle);
        Assert.Equal(tackle.Target, game.Board.Ball);
        Assert.Equal(PitchPainter.BallAt.On(Right), animation.Show(record, 1).Ball);
        Clock.Skipped += 1;
        Assert.Equal(PitchPainter.BallAt.Board, animation.Show(record, 1).Ball);
    }

    [Fact]
    public void AShoveMovesBothPlayers()
    {
        var settings = MakeSettings();
        var (game, record) = With(settings, new(0, 0), 0.999, (Middle, Team.Home, ["shove"]), (Right, Team.Away, []));
        game.Perform(new(Middle, "shove", Right));
        var behind = new Hex(5, 3);
        Assert.Equal([(Middle, Right), (Right, behind)], record.PlayersMovedInto(1));
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        Assert.Equal(new HashSet<Hex> { Right, behind }, animation.Show(record, 1).Players.Keys.ToHashSet());
    }

    /// <summary>Nothing waits, so a player can set off again, or another one can, before they've arrived.</summary>
    [Fact]
    public void PlayersSlideAtTheSameTimeAndCanSetOffAgain()
    {
        var settings = MakeSettings();
        var other = new Hex(3, 1);
        var (game, record) = With(settings, new(0, 0), 0, (Middle, Team.Home, ["sprint"]), (other, Team.Home, []));
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        game.Perform(new(Middle, Move.Step, Right));
        animation.Show(record, 1);
        game.Perform(new(other, Move.Step, new(4, 1)));
        Assert.Equal(2, animation.Show(record, 2).Players.Count);
        game.Perform(new(Right, "sprint", new(6, 3)));
        var players = animation.Show(record, 3).Players;
        Assert.Equal(2, players.Count);
        Assert.Equal(Right, players[new(6, 3)].From);
        Assert.Empty(animation.Show(record, 2).Players);        // going back stops them all
    }

    [Fact]
    public void NobodySlidesBackAfterAGoal()
    {
        var settings = MakeSettings();
        var (game, record) = With(settings, new(0, 0), 0, (Middle, Team.Home, []));
        game.Perform(new(Middle, Move.Step, Right));
        var last = record.Frames[1];
        record.Frames.Add(new()
        {
            Move = last.Move, By = last.By, Message = "Goal!",
            State = new()
            {
                Players = record.Frames[0].State.Players, Ball = last.State.Ball, Score = new(1, 0), Team = Team.Away,
                Turn = 2, Actions = 1, Over = false,
            },
        });
        var animation = new MatchAnimation(settings);
        animation.Show(record, 0);
        Assert.Single(animation.Show(record, 1).Players);
        Assert.Empty(animation.Show(record, 2).Players);
        Assert.Empty(record.PlayersMovedInto(2));
    }

    // --- The panel ---

    private static void Press(App app, Key key) => app.Dispatch(new(InputKind.KeyDown, Key: key));

    /// <summary>Somewhere in the panel, which is laid out in the menus' units against the left of the window.</summary>
    private static Point InPanel(App app, int x, int y)
    {
        var view = App.MenuView(app.Settings.ScreenSize, app.Painter.Size);
        return new((int)(x * view.Scale), view.Top + (int)(y * view.Scale));
    }

    /// <summary>Click the middle of the ball speed slider's track: under the two headings.</summary>
    private static void ChangeSpeed(App app)
    {
        double speed = app.Settings.BallPassSpeed;
        var middle = InPanel(app, 22 + 30 + 70 + 53, 22 + 19 + 14 + 19 + 4 + 9);
        app.Dispatch(new(InputKind.MouseDown, middle, Button: 1));
        app.Dispatch(new(InputKind.MouseUp, middle, Button: 1));
        Assert.NotEqual(speed, app.Settings.BallPassSpeed);
    }

    /// <summary>The panel's changes wait for the main menu's Save, like any other setting's.</summary>
    [Fact]
    public void ThePanelsChangesAreSavedByTheMainMenu() => running.With(app =>
    {
        app.Push(new MainMenu(app));
        SettingsEditing.RememberSaved(app.Settings);        // the app may have filled in players' looks
        double speed = app.Settings.BallPassSpeed;
        Press(app, Key.F8);
        ChangeSpeed(app);
        Press(app, Key.Escape);
        Assert.IsType<MainMenu>(app.Top);       // Esc only closed the panel
        Assert.Equal(speed, SettingsFile.Load(app.SettingsPath).BallPassSpeed);
        Assert.True(SettingsEditing.HasUnsavedChanges(app.Settings));

        Assert.Equal(["BALL_PASS_SPEED"], SettingsEditing.Save(app.Settings, app.SettingsPath));
        Assert.Equal(app.Settings.BallPassSpeed, SettingsFile.Load(app.SettingsPath).BallPassSpeed);
        Assert.False(SettingsEditing.HasUnsavedChanges(app.Settings));
    });

    [Fact]
    public void ReloadThrowsAwayThePanelsChanges() => running.With(app =>
    {
        app.Push(new MainMenu(app));
        double speed = app.Settings.BallPassSpeed;
        Press(app, Key.F8);
        ChangeSpeed(app);
        app.RevertSettings();
        Assert.Equal(speed, app.Settings.BallPassSpeed);
    });

    /// <summary>They don't change what happened in the match, so replays leave them out.</summary>
    [Fact]
    public void ReplaysDontStoreThem()
    {
        var (game, _, _, _) = After(MakeSettings(), "pass");
        var stored = Replay.Of(game, new() { Home = "human", Away = "human" }).Settings!;
        Assert.Contains("TURNS_PER_TEAM", stored.Keys);
        Assert.Empty(stored.Keys.Intersect(SettingsEditing.PolishSettings));
    }

    /// <summary>A match draws the ball on its way, whichever way the pitch is drawn: the picture keeps changing until
    /// it arrives.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMatchDrawsTheBallOnItsWay(bool art) => running.With(app =>
    {
        // The ball starts with a player who can pass it
        var carrier = new Board(app.Settings).Tiles.First(tile => tile.Player is { Team: Team.Home, Role: "outfield" });
        app.Settings.InitialBall = carrier.Coord;
        var screen = new GameScreen(app);
        app.Push(screen);
        Picture(app);
        screen.Game.Perform(screen.Game.LegalMoves().First(move => move.From == carrier.Coord && move.Action == "pass"));
        var leaving = Picture(app);
        Clock.Skipped += 0.3;
        var onItsWay = Picture(app);
        Clock.Skipped += 60;
        var arrived = Picture(app);
        Assert.NotEqual(leaving, onItsWay);
        Assert.NotEqual(onItsWay, arrived);
        Clock.Skipped += 1;
        Assert.Equal(arrived, Picture(app));
    }, settings =>
    {
        settings.UseSprites = art;
        settings.BallPassSpeed = 1;
        settings.InterceptChance = 0;
        settings.Controllers = new() { Home = "human", Away = "human" };
    }, new(1920, 1009));

    /// <summary>A sliding player is drawn on their way, whichever way the pitch is drawn.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMatchDrawsAPlayerOnTheirWay(bool art) => running.With(app =>
    {
        var screen = new GameScreen(app);
        app.Push(screen);
        var before = Picture(app);
        screen.Game.Perform(screen.Game.LegalMoves().First(move => move.Action == Move.Step));
        Clock.Skipped += 0.5;
        var onTheirWay = Picture(app);      // it only starts now, as this is the first time it's shown
        Clock.Skipped += 0.5;
        var halfway = Picture(app);
        Clock.Skipped += 60;
        var arrived = Picture(app);
        Assert.NotEqual(before, onTheirWay);
        Assert.NotEqual(onTheirWay, halfway);
        Assert.NotEqual(halfway, arrived);
        app.Settings.PlayerMoveAnimation = false;
        Assert.Equal(arrived, Picture(app));
    }, settings =>
    {
        settings.UseSprites = art;
        settings.PlayerMoveSpeed = 1;
        settings.Controllers = new() { Home = "human", Away = "human" };
    }, new(1920, 1009));

    private static Color[] Picture(App app)
    {
        using var target = new RenderTarget2D(app.GraphicsDevice, app.Painter.Size.X, app.Painter.Size.Y);
        app.GraphicsDevice.SetRenderTarget(target);
        app.Paint();
        app.GraphicsDevice.SetRenderTarget(null);
        var pixels = new Color[target.Width * target.Height];
        target.GetData(pixels);
        return pixels;
    }
}
