using System.Text.Json;
using System.Text.Json.Nodes;
using FootballGame.Core;
using static FootballGame.Tests.Parity;

namespace FootballGame.Tests;

/// <summary>Selecting, clicking, tooltips and building actions. These aren't in the parity
/// export, so what the Python game does was recorded into Data/selection.json.</summary>
public class SelectionTests
{
    private static readonly JsonElement Recorded =
        JsonDocument.Parse(File.ReadAllText(ReferenceData.TestDataPath("selection"))).RootElement;

    public static TheoryData<string> Scenarios => ["default", "all_actions", "small_pitch"];

    private static Game GameAt(string scenario, JsonElement record, Func<double>? roll = null)
    {
        var data = Load(scenario);
        var position = data.Positions[record.GetProperty("position").GetInt32()];
        return GameFrom(data.Settings, position.GetProperty("state"), roll);
    }

    private static JsonElement Section(string scenario, string name) =>
        Recorded.GetProperty("scenarios").GetProperty(scenario).GetProperty(name);

    /// <summary>The status line, tooltips and routes for every player, action and target.</summary>
    [Theory, MemberData(nameof(Scenarios))]
    public void TextAndRoutesForEveryTarget(string scenario)
    {
        foreach (var record in Section(scenario, "hover").EnumerateArray())
        {
            var game = GameAt(scenario, record);
            Assert.Equal(record.GetProperty("result_text").GetString(), game.ResultText);
            Assert.Equal(record.GetProperty("steps_left").GetInt32(), game.StepsLeft);
            Assert.Equal(record.GetProperty("turns_left").GetInt32(), game.TurnsLeft);
            foreach (var player in record.GetProperty("players").EnumerateArray())
            {
                game.Selected = game.Board[Coord(player.GetProperty("at"))];
                game.HoverAction = null;
                string where = $"{scenario} position {record.GetProperty("position")}, {game.Selected.Coord}";
                Same(player.GetProperty("status").GetString(), game.Status, where);
                Same(player.GetProperty("opponent").GetBoolean(), game.ViewingOpponent, where);
                CheckTargets(game, player.GetProperty("steps"), game.SelectedStepTargets, where + " step");

                var actions = player.GetProperty("actions");
                Assert.Equal(actions.EnumerateArray().Select(a => a[0].GetString()), game.AvailableActions);
                foreach (var action in actions.EnumerateArray())
                {
                    game.HoverAction = action[0].GetString();
                    string at = $"{where} {game.HoverAction}";
                    Same(action[1].GetString(), game.Status, at);
                    Same(action[2].GetBoolean(), game.PreviewUsable, at);
                    CheckTargets(game, action[3], [.. game.PreviewOptions.Keys], at);
                }
            }
        }
    }

    /// <summary>Each row is [target, tooltip lines, route to draw].</summary>
    private static void CheckTargets(Game game, JsonElement rows, List<Hex> targets, string where)
    {
        Assert.Equal(rows.EnumerateArray().Select(row => Coord(row[0])), targets);
        foreach (var row in rows.EnumerateArray())
        {
            game.HoverTile = Coord(row[0]);
            string at = $"{where} to {game.HoverTile}";
            Same(string.Join("|", row[1].EnumerateArray().Select(line => line.GetString())),
                 string.Join("|", game.HoverChances()), at);
            var route = game.FindHoverRoute();
            Same(row[2].ValueKind == JsonValueKind.Null, route == null, at);
            if (route == null)
                continue;
            Assert.Equal(Coords(row[2].GetProperty("route_tiles")), route.RouteTiles);
            Assert.Equal(Coords(row[2].GetProperty("ball_tiles")), route.BallTiles);
            Assert.Equal(Coords(row[2].GetProperty("miss_tiles")), route.MissTiles);
            Assert.Equal(Coords(row[2].GetProperty("threats")), route.Threats);
        }
        game.HoverTile = null;
    }

    /// <summary>Random clicks, with the selection, status line and turn after each one.</summary>
    [Theory, MemberData(nameof(Scenarios))]
    public void Clicks(string scenario)
    {
        foreach (var record in Section(scenario, "clicks").EnumerateArray())
        {
            var rolls = new ScriptedRolls(Numbers(record.GetProperty("rolls")));
            var game = GameAt(scenario, record, rolls.Next);
            int index = 0;
            foreach (var row in record.GetProperty("events").EnumerateArray())
            {
                var input = row[0];
                switch (input[0].GetString())
                {
                    case "action": game.ChooseAction(input[1].GetString()!); break;
                    case "click": game.Click(game.Board[Coord(input[1])]); break;
                    case "off": game.Click(null); break;
                    case "end": game.EndTurn(); break;
                }
                string at = $"{scenario} position {record.GetProperty("position")}, event {index++}: {input}";
                Same(MaybeCoord(row[1]), game.Selected?.Coord, at);
                Same(row[2].GetString(), game.ChosenAction, at);
                Same(row[3].GetString(), game.Status, at);
                Same(Coord(row[4]), game.Board.Ball, at);
                Same(row[5].GetInt32(), game.ActionsRemaining, at);
                Same(row[6].GetInt32(), game.TurnNumber, at);
            }
            AssertState(record.GetProperty("final"), game, full: false, scenario);
        }
    }

    /// <summary>Every combination of types: which can be added, the action made, and its tags.</summary>
    [Fact]
    public void BuildingActions()
    {
        foreach (var row in Recorded.GetProperty("building").EnumerateArray())
        {
            List<string> types = [.. row[0].EnumerateArray().Select(t => t.GetString()!)];
            foreach (var blocked in row[1].EnumerateObject())
                Same(blocked.Value.GetString(), ActionBuilding.TypeBlocked(types, blocked.Name),
                     $"{string.Join("+", types)} then {blocked.Name}");

            var action = ActionBuilding.Build(types);
            Assert.Equal(row[3].EnumerateArray().Select(t => t.GetString()), ActionBuilding.AutoTags(action));
            // Through the settings file, to compare it the way it would be saved
            var settings = SettingsFile.Load(ReferenceData.SettingsPath);
            settings.Actions["new"] = action;
            var saved = JsonNode.Parse(SettingsFile.ToText(settings))!["ACTIONS"]!["new"];
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(row[2].GetRawText()), saved), $"{string.Join("+", types)}: {saved}");
        }
    }

    [Fact]
    public void TagsOfEveryAction()
    {
        var settings = SettingsFile.Load(ReferenceData.SettingsPath);
        foreach (var item in Recorded.GetProperty("tags").EnumerateObject())
            Assert.Equal(item.Value.EnumerateArray().Select(t => t.GetString()),
                         ActionBuilding.TagsOf(settings.Actions[item.Name]));
        Assert.Equal(["move", "pass"], ActionBuilding.TagsOf(new ActionDefinition { Tags = ["pass", "move"] }));
    }
}
