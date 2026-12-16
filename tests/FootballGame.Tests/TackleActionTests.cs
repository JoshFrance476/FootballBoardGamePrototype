using FootballGame.Core;
using FootballGame.Core.Ai;

namespace FootballGame.Tests;

/// <summary>Tackle actions: when they can be used, their chances, and what the computer makes of them.</summary>
public sealed class TackleActionTests
{
    // The carrier is Away's and faces left, so Front is in front of them and Behind is behind
    private static readonly Hex Carrier = new(4, 3), Front = new(3, 3), Behind = new(5, 3);

    private static Settings MakeSettings()
    {
        var settings = SettingsFile.Load(TestData.SettingsPath);
        (settings.TackleChance["front"], settings.TackleChance["behind"]) = (0.5, 0.25);
        (settings.TackleActionChance["front"], settings.TackleActionChance["behind"]) = (0.8, 0.4);
        return settings;
    }

    /// <summary>Home's turn, with one Home player and Away's carrier.</summary>
    private static Game Match(Settings settings, Hex at, double roll = 0, Hex? ball = null, params string[] actions)
    {
        var board = new Board(settings);
        foreach (var tile in board.Tiles)
            tile.Player = null;
        board[at].Player = new() { Team = Team.Home, Role = "outfield", Facing = Facing.Right, Actions = [.. actions] };
        board[Carrier].Player = new() { Team = Team.Away, Role = "outfield", Facing = Facing.Left, Actions = [] };
        board.Ball = ball ?? Carrier;
        return new Game(board, () => roll);
    }

    private static List<Move> Moves(Game game, string action) => [.. game.LegalMoves().Where(move => move.Action == action)];

    [Theory]
    [InlineData(true, 0.8, 0.5)]
    [InlineData(false, 0.4, 0.25)]
    public void ATackleActionHasABetterChanceThanMoving(bool front, double withAction, double byMoving)
    {
        var at = front ? Front : Behind;
        var game = Match(MakeSettings(), at, 0, null, "tackle", "reposition");
        var tackles = ActionOutcomes.For(game.Board, game.Board[at], "tackle");
        Assert.NotEmpty(tackles);
        var moves = ActionOutcomes.For(game.Board, game.Board[at], "reposition");
        foreach (var (target, outcome) in tackles)
        {
            Assert.Equal(withAction, outcome.Tackle!.Value.Chance);
            Assert.Equal(byMoving, moves[target].Tackle!.Value.Chance);
            Assert.Equal(byMoving, Challenges.MovingTackle(game.Board, game.Board[at], target)!.Value.Chance);   // a free step
        }
    }

    /// <summary>Only the tiles that tackle the carrier, where a move could go to any of them.</summary>
    [Fact]
    public void ItCanOnlyBeUsedToTackle()
    {
        var game = Match(MakeSettings(), Front, 0, null, "tackle", "reposition");
        Assert.Equal(2, Moves(game, "tackle").Count);       // round either side of them
        Assert.Equal(5, Moves(game, "reposition").Count);

        Assert.Empty(Moves(Match(MakeSettings(), new(1, 3), 0, null, "tackle"), "tackle"));             // too far away
        Assert.Empty(Moves(Match(MakeSettings(), Front, 0, new Hex(8, 0), "tackle"), "tackle"));        // a loose ball
        Assert.Empty(Moves(Match(MakeSettings(), Front, 0, Front, "tackle"), "tackle"));                // has it already
    }

    [Theory]
    [InlineData(0.7, true)]         // enough with the action, not by moving
    [InlineData(0.85, false)]
    public void WinningOrLosingIt(double roll, bool won)
    {
        var settings = MakeSettings();
        (settings.Actions["tackle"].Cost, settings.StartApOutOfPossession, settings.TackleAp) = (4, 4, 3);
        var game = Match(settings, Front, roll, null, "tackle");
        var move = Moves(game, "tackle")[0];
        game.Perform(move);
        Assert.Equal(Team.Home, game.Board[move.Target!.Value].Player?.Team);       // they end there either way
        Assert.Equal(won ? move.Target.Value : Carrier, game.Board.Ball);
        Assert.Equal(won ? 3 : 0, game.ActionPoints);
    }

    /// <summary>A carrier going past an opponent risks the moving chance, even if the opponent has a tackle action.</summary>
    [Fact]
    public void GoingPastATacklerUsesTheMovingChance()
    {
        var game = Match(MakeSettings(), Front, 0, Front, "reposition");
        game.Board[Carrier].Player = new()
        {
            Team = Team.Away, Role = "outfield", Facing = Facing.Left, Actions = ["tackle"],
        };
        var past = ActionOutcomes.For(game.Board, game.Board[Front], "reposition").Values
            .SelectMany(outcome => outcome.CarryTackles).ToList();
        Assert.NotEmpty(past);
        Assert.All(past, risk => Assert.Equal(0.5, risk.Chance));
    }

    [Fact]
    public void ItHasItsOwnTag()
    {
        var settings = MakeSettings();
        Assert.Equal(["tackle"], ActionBuilding.TagsOf(settings.Actions["tackle"]));
        Assert.Contains("tackle", settings.TagColours.Keys);
    }

    [Fact]
    public void ANewOneWorks()
    {
        var settings = MakeSettings();
        string name = SettingsEditing.NewAction(settings, "slide", ActionBuilding.Build(["tackle"]));
        SettingsValidation.Validate(settings);
        Assert.Equal(["tackle"], ActionBuilding.TagsOf(settings.Actions[name]));
        Assert.NotNull(ActionBuilding.TypeBlocked(["tackle"], "dribble"));
        Assert.NotNull(ActionBuilding.TypeBlocked(["move"], "tackle"));
        Assert.Null(ActionBuilding.TypeBlocked(["tackle"], "turn"));
    }

    // --- The computer ---

    [Fact]
    public void TheComputerCountsTheActionsItsOpponentsCanAfford()
    {
        var settings = MakeSettings();
        settings.Actions["tackle"].Cost = 4;
        var game = Match(settings, Front, 0, null, "tackle");
        double Chance(int points, bool steps, HashSet<Hex>? stepped = null) => Math.Round(TackleThreats.CombinedChance(
            TackleThreats.Attempts(game.Board, game.Board[Carrier], stepped ?? [], points, steps)), 4);

        Assert.Equal(0, Chance(3, steps: false));
        Assert.Equal(0.8, Chance(4, steps: false));
        Assert.Equal(0.5, Chance(3, steps: true));
        Assert.Equal(0.8, Chance(4, steps: true, stepped: [Front]));
        Assert.True(Chance(4, steps: true) > 0.8);      // the action, then a step back across them
    }

    /// <summary>With the free step too weak to rely on, the planner pays for the proper tackle.</summary>
    [Fact]
    public void TheComputerUsesIt()
    {
        var settings = MakeSettings();
        settings.FreeReposition = "none";
        (settings.AiPlanWidth, settings.AiPlansChecked, settings.AiReplyWidth, settings.AiRepliesChecked) = (3, 3, 1, 1);
        var game = Match(settings, Front, 0, null, "tackle", "reposition");
        Assert.Equal("tackle", new TurnPlayer().NextMove(game, 0.5).Action);
    }
}
