using System.Text.Json;
using FootballGame.Core;
using static FootballGame.Tests.Parity;

namespace FootballGame.Tests;

/// <summary>The rules against what the Python game did: every position and every recorded
/// game in every scenario.</summary>
public class RulesParityTests
{
    public static TheoryData<string> Scenarios => ["default", "all_actions", "small_pitch"];
    public static TheoryData<string> WithCrowded => [.. new[] { "default", "all_actions", "small_pitch", "crowded" }];

    /// <summary>Run a check on each of a scenario's positions.</summary>
    private static void EachPosition(string scenario, Action<JsonElement, Game, string> check)
    {
        var data = Load(scenario);
        Assert.NotEqual(0, data.Positions.GetArrayLength());
        int index = 0;
        foreach (var position in data.Positions.EnumerateArray())
            check(position, GameFrom(data.Settings, position.GetProperty("state")), $"{scenario} position {index++}");
    }

    [Theory, MemberData(nameof(WithCrowded))]
    public void PositionsLoadAsTheyWere(string scenario) => EachPosition(scenario, (position, game, where) =>
    {
        AssertState(position.GetProperty("state"), game, full: true, where);
        AssertState(position.GetProperty("state"), game.Clone(), full: true, where + " cloned");
    });

    /// <summary>The same moves in the same order: the AI breaks ties by it.</summary>
    [Theory, MemberData(nameof(WithCrowded))]
    public void LegalMoves(string scenario) => EachPosition(scenario, (position, game, where) =>
    {
        var expected = position.GetProperty("legal_moves").EnumerateArray().Select(ReadMove).ToList();
        var actual = game.LegalMoves();
        for (int i = 0; i < Math.Min(expected.Count, actual.Count); i++)
            Same(expected[i], actual[i], $"{where} move {i}");
        Same(expected.Count, actual.Count, $"{where} number of moves");
    });

    [Theory, MemberData(nameof(WithCrowded))]
    public void OutcomesAndEveryDiceBranch(string scenario) => EachPosition(scenario, (position, game, where) =>
    {
        foreach (var item in position.GetProperty("moves").EnumerateArray())
        {
            var move = ReadMove(item.GetProperty("move"));
            string at = $"{where}: {move}";
            var branches = item.GetProperty("branches");
            if (item.TryGetProperty("outcome", out var expected))
            {
                var outcome = ActionOutcomes.For(game.Board, game.Board[move.From!.Value], move.Action)[move.Target!.Value];
                AssertOutcome(expected, outcome, at);

                var dice = ActionDice.Branches(outcome);
                Same(branches.GetArrayLength(), dice.Count, $"{at}: number of branches");
                for (int i = 0; i < dice.Count; i++)
                {
                    Close(branches[i].GetProperty("probability").GetDouble(), dice[i].Probability, $"{at}: branch {i}");
                    Assert.Equal(Numbers(branches[i].GetProperty("rolls")), dice[i].Rolls);
                }
            }

            // Play each branch twice: on a copy, and on the game itself and then taken back
            foreach (var branch in branches.EnumerateArray())
            {
                double[] values = Numbers(branch.GetProperty("rolls"));
                var rolls = new ScriptedRolls(values);
                var trial = game.Clone(rolls.Next);
                string before = StateText(trial, full: true);
                var snapshot = trial.TakeSnapshot();

                var result = trial.Perform(move);
                Same(values.Length, rolls.Used, $"{at}: rolls used");
                AssertResult(branch.GetProperty("result"), move, result, trial, at);
                AssertState(branch.GetProperty("state"), trial, full: false, at);

                trial.Restore(snapshot);
                Same(before, StateText(trial, full: true), $"{at}: taken back");
            }
        }
    });

    [Theory, MemberData(nameof(WithCrowded))]
    public void Previews(string scenario) => EachPosition(scenario, (position, game, where) =>
    {
        foreach (var item in position.GetProperty("previews").EnumerateArray())
        {
            var tile = game.Board[Coord(item.GetProperty("at"))];
            string action = item.GetProperty("action").GetString()!;
            string at = $"{where}: {action} from {tile.Coord}";
            var actual = ActionOutcomes.Preview(game.Board, tile, action);
            var expected = item.GetProperty("targets");
            Same(expected.GetArrayLength(), actual.Count, $"{at}: number of targets");
            foreach (var target in expected.EnumerateArray())
                AssertOutcome(target[1], actual[Coord(target[0])], at);
        }
        AssertState(position.GetProperty("state"), game, full: true, where + " after previews");
    });

    [Theory, MemberData(nameof(Scenarios))]
    public void RecordedGamesReplayMoveByMove(string scenario)
    {
        var data = Load(scenario);
        Assert.NotEqual(0, data.Games.GetArrayLength());
        foreach (var record in data.Games.EnumerateArray())
        {
            string where = $"{scenario} game {record.GetProperty("seed")}";
            double[] values = [.. record.GetProperty("steps").EnumerateArray().SelectMany(s => Numbers(s.GetProperty("rolls")))];
            var rolls = new ScriptedRolls(values);
            // A new game from the settings, not from the recorded state: kick-off is checked too
            var game = new Game(new Board(data.Settings), rolls.Next);
            AssertState(record.GetProperty("start"), game, full: true, where + " kick-off");
            int index = 0;
            foreach (var step in record.GetProperty("steps").EnumerateArray())
            {
                var move = ReadMove(step.GetProperty("move"));
                string at = $"{where} step {index++}: {move}";
                int before = rolls.Used;
                var result = game.Perform(move);
                Same(step.GetProperty("rolls").GetArrayLength(), rolls.Used - before, $"{at}: rolls used");
                AssertResult(step.GetProperty("result"), move, result, game, at);
                AssertState(step.GetProperty("state"), game, full: false, at);
            }
            Same(values.Length, rolls.Used, $"{where}: rolls used");
        }
    }
}
