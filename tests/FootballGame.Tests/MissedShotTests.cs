using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;

namespace FootballGame.Tests;

/// <summary>After a missed shot the goalkeeper is back on the goal tile with the ball.</summary>
public sealed class MissedShotTests
{
    private const string Shoot = "shoot";

    /// <summary>A home player two tiles from the goal about to miss.</summary>
    private static (Game Game, Hex Shooter, Hex Goal) BeforeMiss(params (Hex FromGoal, Team Team, string Role)[] others)
    {
        var settings = SettingsFile.Load(TestData.SettingsPath);
        (settings.BallShotAnimation, settings.BallShotSpeed, settings.BallShotMissDelay) = (true, 10, 0.5);
        (settings.PlayerMoveAnimation, settings.PlayerMoveSpeed) = (true, 10);
        var board = new Board(settings);
        foreach (var tile in board.Tiles)
            tile.Player = null;
        var goal = board.GoalAttackedBy(Team.Home);
        var shooter = goal + new Hex(-2, 0);
        board[shooter].Player = new() { Team = Team.Home, Role = "outfield", Facing = Facing.Right, Actions = [Shoot] };
        foreach (var (at, team, role) in others)
            board[goal + at].Player = new() { Team = team, Role = role, Facing = Facing.Left, Actions = [] };
        board.Ball = shooter;
        var game = new Game(board, () => 0.999);
        game.StartRecording();
        return (game, shooter, goal);
    }

    private static void Miss(Game game, Hex shooter)
    {
        game.Perform(game.LegalMoves().First(move => move.From == shooter && move.Action == Shoot));
        Assert.StartsWith("Shot missed", game.Message);
    }

    private static readonly Hex OnGoal = new(0, 0), Nearby = new(-1, 1), FarAway = new(-7, 0);

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(-7, 0)]     // even from the other end
    [InlineData(0, 0)]
    public void TheGoalkeeperHasTheBallOnTheGoalTile(int q, int r)
    {
        var (game, shooter, goal) = BeforeMiss((new(q, r), Team.Away, "goalkeeper"));
        Miss(game, shooter);
        Assert.Equal(goal, game.Board.Ball);
        Assert.Equal(goal, game.Board.KeeperTile(Team.Away)!.Coord);
        Assert.Equal(2, game.Board.Tiles.Count(tile => tile.Player != null));
        Assert.Equal(Team.Home, game.ActiveTeam);       // it's still their turn
    }

    [Theory]
    [InlineData(Team.Home)]
    [InlineData(Team.Away)]
    public void WhoeverIsOnTheGoalTileSwapsPlaces(Team team)
    {
        var (game, shooter, goal) = BeforeMiss((FarAway, Team.Away, "goalkeeper"), (OnGoal, team, "outfield"));
        var other = game.Board[goal].Player;
        Miss(game, shooter);
        Assert.Equal(goal, game.Board.KeeperTile(Team.Away)!.Coord);
        Assert.Same(other, game.Board[goal + FarAway].Player);
    }

    /// <summary>A teammate who's used their free reposition has still used it on the tile they're swapped to.</summary>
    [Fact]
    public void TheirRecordsGoWithThem()
    {
        var (game, shooter, goal) = BeforeMiss((FarAway, Team.Away, "goalkeeper"), (new(-1, 0), Team.Home, "outfield"));
        game.Perform(new(goal + new Hex(-1, 0), Move.Step, goal));
        Assert.Contains(goal, game.Stepped);
        Miss(game, shooter);
        Assert.Contains(goal + FarAway, game.Stepped);
        Assert.DoesNotContain(goal, game.Stepped);
    }

    [Fact]
    public void WithoutAGoalkeeperItsLoose()
    {
        var (game, shooter, goal) = BeforeMiss();
        Miss(game, shooter);
        Assert.Equal(goal, game.Board.Ball);
        Assert.Null(game.Board[goal].Player);
    }

    /// <summary>The AI tries shots and takes them back.</summary>
    [Fact]
    public void ItCanBeTakenBack()
    {
        var (game, shooter, goal) = BeforeMiss((Nearby, Team.Away, "goalkeeper"), (OnGoal, Team.Home, "outfield"));
        var snapshot = game.TakeSnapshot();
        Miss(game, shooter);
        game.Restore(snapshot);
        Assert.Equal(shooter, game.Board.Ball);
        Assert.Equal(goal + Nearby, game.Board.KeeperTile(Team.Away)!.Coord);
        Assert.Equal(Team.Home, game.Board[goal].Player!.Team);
    }

    /// <summary>They're shown where they were until the delay's over, then on their new tiles, without sliding.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(Team.Home)]
    [InlineData(Team.Away)]
    public void TheyreShownThereAfterTheDelay(Team? onGoal)
    {
        (Hex, Team, string) keeper = (Nearby, Team.Away, "goalkeeper");
        var (game, shooter, goal) = onGoal is { } team ? BeforeMiss(keeper, (OnGoal, team, "outfield")) : BeforeMiss(keeper);
        var record = Replay.OfLiveMatch(game);
        var animation = new MatchAnimation(game.Settings);
        animation.Show(record, 0);
        Miss(game, shooter);
        var left = goal + Nearby;
        var expected = new Dictionary<Hex, PitchPainter.OnTheWay> { [goal] = new(left, goal, 0) };
        if (onGoal != null)
            expected[left] = new(goal, left, 0);
        Assert.Equal(expected, animation.Show(record, 1).Players);
        Clock.Skipped += 0.6;           // the ball's gone over, but the delay isn't up
        var shown = animation.Show(record, 1);
        Assert.Equal(expected, shown.Players);
        Assert.Equal(PitchPainter.BallAt.Nowhere, shown.Ball);
        Clock.Skipped += 0.2;
        shown = animation.Show(record, 1);
        Assert.Empty(shown.Players);
        Assert.Equal(PitchPainter.BallAt.Board, shown.Ball);
    }

    [Fact]
    public void TheyreThereAtOnceWithoutTheAnimation()
    {
        var (game, shooter, _) = BeforeMiss((Nearby, Team.Away, "goalkeeper"));
        game.Settings.BallShotAnimation = false;
        var record = Replay.OfLiveMatch(game);
        var animation = new MatchAnimation(game.Settings);
        animation.Show(record, 0);
        Miss(game, shooter);
        Assert.Empty(animation.Show(record, 1).Players);
    }
}
