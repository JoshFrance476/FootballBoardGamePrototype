using System.Text.Json;
using FootballGame.Core;
using FootballGame.Core.Ai;
using static FootballGame.Tests.Parity;

namespace FootballGame.Tests;

/// <summary>The AI's evaluation against the Python game's, in every recorded position.</summary>
public class EvaluationTests
{
    [Theory, MemberData(nameof(RulesParityTests.WithCrowded), MemberType = typeof(RulesParityTests))]
    public void TermsAndValue(string scenario)
    {
        var data = Load(scenario);
        var wrong = new List<string>();
        int index = 0;
        foreach (var position in data.Positions.EnumerateArray())
        {
            var game = GameFrom(data.Settings, position.GetProperty("state"));
            foreach (var team in new[] { Team.Home, Team.Away })
            {
                var expected = position.GetProperty("evaluation").GetProperty(((int)team).ToString());
                var terms = Evaluation.Terms(game, team, game.Score).Named().ToDictionary();
                var wanted = expected.GetProperty("terms").EnumerateObject().ToDictionary(t => t.Name, t => t.Value.GetDouble());
                Assert.Equal(wanted.Keys.Order(), terms.Keys.Order());

                void Compare(string name, double want, double got)
                {
                    if (!(Math.Abs(want - got) <= Tolerance))
                        wrong.Add($"{scenario} position {index} {team} {name}: expected {want}, got {got}");
                }
                foreach (var (name, amount) in wanted)
                    Compare(name, amount, terms[name]);
                Compare("value", expected.GetProperty("value").GetDouble(), Evaluation.Evaluate(game, team, game.Score));
            }
            AssertState(position.GetProperty("state"), game, full: true, $"{scenario} position {index} afterwards");
            index++;
        }
        Assert.True(index > 0 && wrong.Count == 0, $"{wrong.Count} wrong of {index * 26}\n" + string.Join("\n", wrong.Take(20)));
    }

    /// <summary>Goals scored since the search started, chasing the game, full time, and other AI
    /// settings. The export has none of these.</summary>
    [Fact]
    public void OtherScoresAndSettings()
    {
        var data = Load("crowded");
        int index = 0;
        foreach (var position in data.Positions.EnumerateArray())
        {
            foreach (var row in position.GetProperty("scores").EnumerateArray())
            {
                // A copy, as other tests share the scenario's settings
                var settings = SettingsFile.Parse(SettingsFile.ToText(data.Settings));
                settings.AiProgressStop = MaybeNumber(row[4]);
                foreach (var weight in row[5].EnumerateArray())
                    settings.AiWeights.Remove(weight.GetString()!);
                var game = GameFrom(settings, position.GetProperty("state"));
                game.Score = new Score(row[0][0].GetInt32(), row[0][1].GetInt32());
                game.Over = row[2].GetBoolean();
                game.TurnLimit = MaybeNumber(row[3]);
                var start = new Score(row[1][0].GetInt32(), row[1][1].GetInt32());
                foreach (var team in new[] { Team.Home, Team.Away })
                {
                    double want = row[6][(int)team].GetDouble(), got = Evaluation.Evaluate(game, team, start);
                    Assert.True(Math.Abs(want - got) <= Tolerance, $"position {index} {team} {row}: got {got}");
                }
            }
            index++;
        }
    }

    private static int? MaybeNumber(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetInt32();

    /// <summary>An action that moves the player and the ball by the same offsets carries it, just like
    /// one whose ball goes "with player". A pass on the run doesn't.</summary>
    [Fact]
    public void CarryRange()
    {
        var settings = SettingsFile.Load(ReferenceData.SettingsPath);
        settings.Actions.Clear();
        settings.Actions["pass on the run"] = new ActionDefinition { Self = Offsets.Single(new Hex(5, 0)), Ball = Offsets.Single(new Hex(6, 0)) };
        settings.Changed();
        Assert.Equal(0, ActionFacts.Of(settings).CarryRange);
        settings.Actions["dribble"] = new ActionDefinition { Self = Offsets.Single(new Hex(1, 0)), Ball = Offsets.CarriedBall };
        settings.Changed();
        Assert.Equal(1, ActionFacts.Of(settings).CarryRange);
        settings.Actions["long dribble"] = new ActionDefinition { Self = Offsets.Single(new Hex(3, 0)), Ball = Offsets.Single(new Hex(3, 0)) };
        settings.Changed();
        Assert.Equal(3, ActionFacts.Of(settings).CarryRange);
    }

    /// <summary>The order that decides between two equally likely tackles.</summary>
    [Fact]
    public void SetOrder()
    {
        var rows = JsonDocument.Parse(File.ReadAllText(ReferenceData.TestDataPath("set_order"))).RootElement;
        foreach (var row in rows.EnumerateArray())
            Assert.Equal(Coords(row[2]), PythonSetOrder.Difference([.. Coords(row[0])], [.. Coords(row[1])]));
    }
}
