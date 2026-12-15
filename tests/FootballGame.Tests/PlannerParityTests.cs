using System.Text.Json;
using FootballGame.Core;
using FootballGame.Core.Ai;
using static FootballGame.Tests.Parity;

namespace FootballGame.Tests;

/// <summary>The planner against the Python game's. Both have a time limit in a match, but use no
/// random numbers, so with all the time they want they choose the same turn. Recorded from
/// Python into Data/planner.json.</summary>
public class PlannerParityTests
{
    private static readonly JsonElement Recorded =
        JsonDocument.Parse(File.ReadAllText(ReferenceData.TestDataPath("planner"))).RootElement;

    public static TheoryData<string> Scenarios => ["default", "all_actions", "small_pitch"];

    private static IEnumerable<(JsonElement Row, Game Game, string Where)> Positions(string scenario)
    {
        var settings = Load(scenario).Settings;
        int index = 0;
        foreach (var row in Recorded.GetProperty(scenario).EnumerateArray())
            yield return (row, GameFrom(settings, row.GetProperty("state")), $"{scenario} position {index++}");
    }

    private static Move? MoveFrom(JsonElement move) => move.ValueKind switch
    {
        JsonValueKind.Null => null,
        JsonValueKind.String => Move.EndTurn,
        _ => new Move(Coord(move[0]), move[1].GetString()!, Coord(move[2])),
    };

    /// <summary>Which moves are considered, whether they roll dice, and what a quick look says they're
    /// worth to the tree search and to the planner.</summary>
    [Theory, MemberData(nameof(Scenarios))]
    public void MovesAndQuickValues(string scenario)
    {
        foreach (var (row, game, where) in Positions(scenario))
        {
            var rows = row.GetProperty("moves").EnumerateArray().ToList();
            var moves = MoveHelpers.SearchMoves(game);
            Assert.Equal(rows.Select(item => MoveFrom(item[0])!.Value), moves);
            Assert.Equal(row.GetProperty("kinds").EnumerateArray().Select(kind => (Coord(kind[0]), kind[1].GetString()!)),
                         MoveHelpers.Kinds(game).Select(kind => (kind.Tile.Coord, kind.Action)));

            var ranked = Mcts.RankMoves(game, moves).ToDictionary(item => item.Move, item => item.Value);
            foreach (var (item, move) in rows.Zip(moves))
            {
                bool noDice = MoveHelpers.Branches(game, move).RollNoDice();
                Same(item[1].GetBoolean(), noDice, $"{where} {move}");
                // Ranking a carrier's step past an opponent rolls real dice, so it can't be compared
                if (noDice || move.Action != Move.Step || move.From != game.Board.Ball)
                    Assert.Equal(item[2].GetDouble(), ranked[move], Tolerance);
                Assert.Equal(item[3].GetDouble(), Planner.QuickValue(game, move), Tolerance);
            }
            AssertState(row.GetProperty("state"), game, full: true, where + " afterwards");
        }
    }

    [Theory, MemberData(nameof(Scenarios))]
    public void PositioningSteps(string scenario)
    {
        foreach (var (row, game, where) in Positions(scenario))
            Assert.True(row.GetProperty("positioning").EnumerateArray()
                            .Any(answer => MoveFrom(answer) == MoveHelpers.PositioningStep(game)), where);
    }

    /// <summary>The whole turn: the same moves, judged to be worth the same. Python adds up the
    /// evaluation in an order that changes from run to run, which can decide a tie in the last
    /// decimal place and change the answer. So a few positions have more than one right answer.</summary>
    [Theory, MemberData(nameof(Scenarios))]
    public void BestTurn(string scenario)
    {
        var planned = Positions(scenario).Where(item => item.Row.TryGetProperty("turn", out _)).ToList();
        Assert.NotEmpty(planned);
        Parallel.ForEach(planned, item =>
        {
            var (moves, info) = Planner.BestTurn(item.Game, new(ThinkingTime.Unlimited));
            Same(info.Plans, info.Checked, item.Where);
            Assert.True(item.Row.GetProperty("turn").EnumerateArray().Any(answer =>
                Math.Abs(answer.GetProperty("value").GetDouble() - info.Value) <= Tolerance
                && answer.GetProperty("plans").GetInt32() == info.Plans
                && answer.GetProperty("kind").GetString() == info.Kind.ToString().ToLowerInvariant()
                && answer.GetProperty("moves").EnumerateArray().Select(move => MoveFrom(move)!.Value).SequenceEqual(moves)),
                $"{item.Where}: {string.Join("; ", moves)} {info}");
        });
    }
}
