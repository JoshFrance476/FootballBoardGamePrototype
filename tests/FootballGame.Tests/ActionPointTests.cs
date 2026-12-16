using FootballGame.Core;
using FootballGame.Core.Ai;

namespace FootballGame.Tests;

/// <summary>Action points: what teams start with, what actions cost and what getting the ball gains.</summary>
public sealed class ActionPointTests
{
    private const int With = 6, Without = 4, Tackle = 3, First = 2;     // all different, so they can't be mixed up

    private static readonly Hex Middle = new(3, 3), Right = new(4, 3), Far = new(5, 3), Away = new(9, 0);

    private static Settings MakeSettings()
    {
        var settings = SettingsFile.Load(TestData.SettingsPath);
        (settings.StartApInPossession, settings.StartApOutOfPossession) = (With, Without);
        (settings.TackleAp, settings.FirstPossessionAp) = (Tackle, First);
        settings.InterceptChance = 0;
        return settings;
    }

    /// <summary>Home's first turn with just these players on the pitch.</summary>
    private static Game Match(Settings settings, Hex ball, double roll, params (Hex At, Team Team, string[] Actions)[] players)
    {
        var board = new Board(settings);
        foreach (var tile in board.Tiles)
            tile.Player = null;
        foreach (var (at, team, actions) in players)
            board[at].Player = new()
            {
                Team = team, Role = "outfield", Facing = team == Team.Home ? Facing.Right : Facing.Left, Actions = [.. actions],
            };
        board.Ball = ball;
        return new Game(board, () => roll);
    }

    [Fact]
    public void ATurnStartsWithPointsForHavingTheBallOrNot()
    {
        var game = Match(MakeSettings(), Middle, 0, (Middle, Team.Home, []), (Away, Team.Away, []));
        Assert.Equal(With, game.ActionPoints);
        game.EndTurn();
        Assert.Equal(Without, game.ActionPoints);
        game.EndTurn();
        Assert.Equal(With, game.ActionPoints);
    }

    [Fact]
    public void ALooseBallIsntPossession() =>
        Assert.Equal(Without, Match(MakeSettings(), Far, 0, (Middle, Team.Home, [])).ActionPoints);

    /// <summary>The "turn" action, if it can be used now.</summary>
    private static Move? Turn(Game game) =>
        game.LegalMoves().Where(move => move.Action == "turn").Select(move => (Move?)move).FirstOrDefault();

    [Fact]
    public void ActionsTakeTheirCostUntilThePointsRunOut()
    {
        var settings = MakeSettings();
        settings.Actions["turn"].Cost = 3;
        var game = Match(settings, Far, 0, (Middle, Team.Home, ["turn"]));       // 4 points
        game.Perform(Turn(game)!.Value);
        Assert.Equal(Without - 3, game.ActionPoints);
        Assert.Null(Turn(game));
        game.Selected = game.Board[Middle];
        Assert.False(game.CanUse("turn"));
    }

    [Fact]
    public void AnActionCanUseTheLastPoint()
    {
        var settings = MakeSettings();
        settings.Actions["turn"].Cost = Without;
        var game = Match(settings, Far, 0, (Middle, Team.Home, ["turn"]));
        game.Perform(Turn(game)!.Value);
        Assert.Equal(0, game.ActionPoints);
    }

    [Fact]
    public void AFreeActionCanAlwaysBeUsed()
    {
        var settings = MakeSettings();
        (settings.StartApOutOfPossession, settings.Actions["turn"].Cost) = (0, 0);
        var game = Match(settings, Far, 0, (Middle, Team.Home, ["turn"]));
        for (int i = 0; i < 5; i++)
            game.Perform(Turn(game)!.Value);
        Assert.Equal(0, game.ActionPoints);
        Assert.False(game.NothingLeft);
    }

    /// <summary>Everyone's first step is free. The reposition action after it costs what it says.</summary>
    [Fact]
    public void TheFirstRepositionIsFree()
    {
        var settings = MakeSettings();
        settings.Actions["reposition"].Cost = 3;
        var game = Match(settings, Away, 0, (Middle, Team.Home, ["reposition"]));
        game.Perform(new(Middle, Move.Step, Right));
        Assert.Equal(Without, game.ActionPoints);
        Assert.DoesNotContain(game.LegalMoves(), move => move.Action == Move.Step);
        game.Perform(new(Right, "reposition", Far));
        Assert.Equal(Without - 3, game.ActionPoints);
        Assert.True(game.NothingLeft);
    }

    [Fact]
    public void EachPlayerGettingTheBallForTheFirstTimeGainsPoints()
    {
        var settings = MakeSettings();
        settings.Actions["pass"].Cost = 1;
        var game = Match(settings, Middle, 0.999, (Middle, Team.Home, ["pass"]), (Far, Team.Home, ["pass"]));
        game.Perform(new(Middle, "pass", Far));
        Assert.Equal(With - 1 + First, game.ActionPoints);

        // Back to the first player, who had it when the turn started
        game.Board[Far].Player!.Facing = Facing.Left;
        game.Perform(new(Far, "pass", Middle));
        Assert.Equal(With - 2 + First, game.ActionPoints);
        game.Perform(new(Middle, "pass", Far));
        Assert.Equal(With - 3 + First, game.ActionPoints);
    }

    [Fact]
    public void PickingUpALooseBallGainsTheSameAsAPass()
    {
        var game = Match(MakeSettings(), Right, 0, (Middle, Team.Home, []));
        game.Perform(new(Middle, Move.Step, Right));
        Assert.Equal(Without + First, game.ActionPoints);
    }

    [Theory]
    [InlineData(0, Without + Tackle)]       // won it
    [InlineData(0.999, Without)]
    public void WinningATackleGainsPoints(double roll, int points)
    {
        var game = Match(MakeSettings(), Right, roll, (Middle, Team.Home, []), (Right, Team.Away, []));
        var across = game.LegalMoves().First(move => move.Action == Move.Step
            && Challenges.MovingTackle(game.Board, game.Board[Middle], move.Target!.Value) != null);
        game.Perform(across);
        Assert.Equal(points, game.ActionPoints);
    }

    /// <summary>Intercepting in the other team's turn gains nothing then, and only the points for having the ball
    /// when the next turn starts.</summary>
    [Fact]
    public void InterceptingInTheOtherTeamsTurnGainsNothing()
    {
        var settings = MakeSettings();
        settings.InterceptChance = 1;
        settings.Actions["pass"].Cost = 1;
        var game = Match(settings, Middle, 0, (Middle, Team.Home, ["pass"]), (new(4, 2), Team.Away, []));
        game.Perform(new(Middle, "pass", Far));
        Assert.Equal(new(4, 2), game.Board.Ball);
        Assert.Equal(With - 1, game.ActionPoints);
        game.EndTurn();
        Assert.Equal(With, game.ActionPoints);
    }

    [Fact]
    public void UnusedPointsAreLost()
    {
        var game = Match(MakeSettings(), Far, 0, (Middle, Team.Home, []), (Away, Team.Away, []));
        game.EndTurn();
        game.EndTurn();
        Assert.Equal(Without, game.ActionPoints);
    }

    [Fact]
    public void ActionsWithoutACostAreFree()
    {
        var settings = MakeSettings();
        settings.Actions["turn"].Cost = null;
        var game = Match(settings, Far, 0, (Middle, Team.Home, ["turn"]));
        Assert.Equal(0, game.CostOf("turn"));
        Assert.Equal(0, settings.Actions[SettingsEditing.NewAction(settings)].Cost);    // and a new one says so
    }

    /// <summary>The computer pays for what it does, and ends its turn even when everything's free.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(5)]
    public void TheComputerKeepsToItsPoints(int cost)
    {
        var settings = MakeSettings();
        foreach (var action in settings.Actions.Values)
            action.Cost = cost;
        (settings.AiPlanWidth, settings.AiPlansChecked, settings.AiReplyWidth, settings.AiRepliesChecked) = (3, 3, 1, 1);
        settings.TurnsPerTeam = 2;
        var game = new Game(new Board(settings), new Random(1).NextDouble);
        var player = new TurnPlayer();
        for (int moves = 0; !game.Over; moves++)
        {
            Assert.True(moves < 400, "its turns don't end");
            var move = player.NextMove(game, 0.05);
            Assert.Contains(move, game.LegalMoves());
            game.Perform(move);
            Assert.True(game.ActionPoints >= 0);
        }
    }

    /// <summary>The tree search imagines turns too, and with free actions nothing else would end them.</summary>
    [Fact]
    public async Task TheTreeSearchFinishesThinkingWhenEverythingsFree()
    {
        var settings = MakeSettings();
        foreach (var action in settings.Actions.Values)
            action.Cost = 0;
        var game = new Game(new Board(settings), new Random(2).NextDouble);
        var search = Task.Run(() =>
        {
            for (int seed = 0; seed < 8; seed++)
                Mcts.Search(game, new(ThinkingTime.Unlimited), new Random(seed), maxIterations: 20);
        });
        await search.WaitAsync(TimeSpan.FromSeconds(60));       // an error if it's still thinking
    }

    // --- Free repositions ---

    private static bool CanStep(Game game) => game.LegalMoves().Any(move => move.Action == Move.Step);

    [Theory]
    [InlineData("both", true, true, true)]
    [InlineData("in_possession", true, false, false)]
    [InlineData("out_of_possession", false, true, true)]
    [InlineData("none", false, false, false)]
    public void FreeRepositionsGoToTheTeamsChosen(string choice, bool withBall, bool without, bool looseBall)
    {
        var settings = MakeSettings();
        settings.FreeReposition = choice;
        (Hex, Team, string[])[] players = [(Middle, Team.Home, []), (Away, Team.Away, [])];
        Assert.Equal(withBall, CanStep(Match(settings, Middle, 0, players)));
        Assert.Equal(without, CanStep(Match(settings, Away, 0, players)));
        Assert.Equal(looseBall, CanStep(Match(settings, Far, 0, players)));
    }

    /// <summary>Who gets them is decided when the turn starts: winning or losing the ball changes nothing.</summary>
    [Theory]
    [InlineData("in_possession", false)]
    [InlineData("out_of_possession", true)]
    public void WinningTheBallDoesntChangeFreeRepositions(string choice, bool free)
    {
        var settings = MakeSettings();
        settings.FreeReposition = choice;
        var mate = new Hex(1, 5);
        var game = Match(settings, Right, 0, (Middle, Team.Home, ["reposition"]), (mate, Team.Home, []), (Away, Team.Away, []));
        game.StartRecording();
        Assert.Equal(free, CanStep(game));
        game.Perform(new(Middle, "reposition", Right));         // picks up the ball
        Assert.True(game.HasBall(Team.Home));
        Assert.Equal(free, game.CanStep(game.Board[mate]));

        // Copies, taking moves back and looking back at the match agree
        Assert.Equal(free, game.Clone().CanStep(game.Board[mate]));
        Assert.Equal(free, Replay.OfLiveMatch(game).GameAt(1, settings).StepsAreFree);
        var before = game.TakeSnapshot();
        game.EndTurn();
        game.EndTurn();                                         // Home's next turn starts with the ball
        Assert.Equal(!free, game.StepsAreFree);
        game.Restore(before);
        Assert.Equal(free, game.StepsAreFree);
    }

    [Theory]
    [InlineData("in_possession", true)]
    [InlineData("out_of_possession", false)]
    public void LosingTheBallDoesntChangeFreeRepositions(string choice, bool free)
    {
        var settings = MakeSettings();
        settings.FreeReposition = choice;
        settings.InterceptChance = 1;
        var game = Match(settings, Middle, 0, (Middle, Team.Home, ["pass"]), (new(4, 2), Team.Away, []));
        game.Perform(new(Middle, "pass", Far));
        Assert.Equal(new(4, 2), game.Board.Ball);               // intercepted
        Assert.Equal(free, CanStep(game));
    }

    [Fact]
    public void RepositioningStillWorksForPointsWhenNobodyGetsItFree()
    {
        var settings = MakeSettings();
        settings.FreeReposition = "none";
        settings.Actions["reposition"].Cost = 3;
        var game = Match(settings, Away, 0, (Middle, Team.Home, ["reposition"]));
        game.Perform(new(Middle, "reposition", Right));
        Assert.Equal(Without - 3, game.ActionPoints);
        Assert.True(game.NothingLeft);
    }

    /// <summary>The computer sees tackles coming from free steps only if they're given.</summary>
    [Fact]
    public void TheComputerKnowsWhoCanTackle()
    {
        var settings = MakeSettings();
        settings.Actions["reposition"].Cost = 3;
        var game = Match(settings, Middle, 0, (Middle, Team.Home, []), (Right, Team.Away, ["reposition"]));
        int Attempts(bool steps, int points) =>
            TackleThreats.Attempts(game.Board, game.Board[Middle], new HashSet<Hex>(), points, steps).Count;
        Assert.Equal(1, Attempts(true, 0));
        Assert.Equal(0, Attempts(false, 2));
        Assert.Equal(1, Attempts(false, 3));        // by paying for it
    }

    [Theory]
    [InlineData("in_possession")]
    [InlineData("out_of_possession")]
    [InlineData("none")]
    public void TheComputerPlaysLegallyWithEachChoice(string choice)
    {
        var settings = MakeSettings();
        settings.FreeReposition = choice;
        foreach (var action in settings.Actions.Values)
            action.Cost = 2;
        (settings.AiPlanWidth, settings.AiPlansChecked, settings.AiReplyWidth, settings.AiRepliesChecked) = (3, 3, 1, 1);
        settings.TurnsPerTeam = 3;
        var game = new Game(new Board(settings), new Random(3).NextDouble);
        var player = new TurnPlayer();
        for (int moves = 0; !game.Over; moves++)
        {
            Assert.True(moves < 400, "its turns don't end");
            var move = player.NextMove(game, 0.05);
            Assert.Contains(move, game.LegalMoves());
            game.Perform(move);
        }
    }
}
