using System.Text.Json;
using FootballGame.Core;

namespace FootballGame.Tests;

/// <summary>Reads the states, moves and results the Python game recorded, and compares them
/// with the C# game's.</summary>
internal static class Parity
{
    public const double Tolerance = 1e-9;

    private static readonly Dictionary<string, Scenario> Scenarios = [];

    /// <summary>A scenario's file: the settings it was played with, games and positions.</summary>
    public sealed record Scenario(Settings Settings, JsonElement Games, JsonElement Positions);

    /// <summary>Load a scenario from the export, or "crowded": random positions recorded for these
    /// tests, with players packed together and unusual actions. The export's games never
    /// reach some situations, such as a tackle whose routes have different chances.</summary>
    public static Scenario Load(string name)
    {
        lock (Scenarios)
        {
            if (!Scenarios.TryGetValue(name, out var scenario))
            {
                var root = JsonDocument.Parse(File.ReadAllText(PathOf(name))).RootElement;
                scenario = new Scenario(SettingsFile.Parse(root.GetProperty("settings").GetRawText()),
                                        root.GetProperty("games"), root.GetProperty("positions"));
                Scenarios[name] = scenario;
            }
            return scenario;
        }
    }

    private static string PathOf(string name) =>
        name == "crowded" ? Environment.GetEnvironmentVariable("CROWDED_POSITIONS") ?? ReferenceData.TestDataPath(name)
                          : ReferenceData.ParityPath(name);

    // --- Reading ---

    public static Hex Coord(JsonElement e) => new(e[0].GetInt32(), e[1].GetInt32());
    public static Hex? MaybeCoord(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : Coord(e);
    public static Hex[] Coords(JsonElement e) => [.. e.EnumerateArray().Select(Coord)];

    public static Move ReadMove(JsonElement e) =>
        e.TryGetProperty("from", out var from)
            ? new Move(Coord(from), e.GetProperty("action").GetString()!, Coord(e.GetProperty("target")))
            : Move.EndTurn;

    public static double[] Numbers(JsonElement e) => [.. e.EnumerateArray().Select(x => x.GetDouble())];

    /// <summary>A game in the position a full state describes.</summary>
    public static Game GameFrom(Settings settings, JsonElement state, Func<double>? roll = null)
    {
        var game = new Game(new Board(settings), roll);
        foreach (var tile in game.Board.Tiles)
            tile.Player = null;
        foreach (var p in state.GetProperty("players").EnumerateArray())
            game.Board[new Hex(p.GetProperty("q").GetInt32(), p.GetProperty("r").GetInt32())].Player = new Player
            {
                Team = (Team)p.GetProperty("team").GetInt32(),
                Number = p.GetProperty("number").GetInt32(),
                Facing = p.GetProperty("facing").GetInt32(),
                Role = p.GetProperty("role").GetString()!,
                Actions = [.. p.GetProperty("actions").EnumerateArray().Select(a => a.GetString()!)],
            };
        game.Board.Ball = Coord(state.GetProperty("ball"));
        game.Score = new Score(state.GetProperty("score")[0].GetInt32(), state.GetProperty("score")[1].GetInt32());
        game.ActiveTeam = (Team)state.GetProperty("team").GetInt32();
        game.TurnNumber = state.GetProperty("turn").GetInt32();
        game.ActionsRemaining = state.GetProperty("actions_remaining").GetInt32();
        game.Over = state.GetProperty("over").GetBoolean();
        var limit = state.GetProperty("turn_limit");
        game.TurnLimit = limit.ValueKind == JsonValueKind.Null ? null : limit.GetInt32();

        game.HadBall.Clear();
        game.HadBall.UnionWith(Coords(state.GetProperty("had_ball")));
        game.Stepped.Clear();
        game.Stepped.UnionWith(Coords(state.GetProperty("stepped")));
        game.LastActions.Clear();
        foreach (var item in state.GetProperty("last_actions").EnumerateArray())
            game.LastActions[Coord(item)] = item[2].GetString()!;
        return game;
    }

    // --- Comparing ---

    /// <summary>A game's state as the file writes it. full: with each player's role and actions
    /// and the turn limit.</summary>
    public static string StateText(Game game, bool full)
    {
        var state = new Dictionary<string, object?>
        {
            ["players"] = game.Board.Tiles.Where(t => t.Player != null)
                .OrderBy(t => t.Player!.Team).ThenBy(t => t.Player!.Number)
                .Select(t =>
                {
                    var player = new Dictionary<string, object?>
                    {
                        ["team"] = (int)t.Player!.Team, ["number"] = t.Player.Number,
                        ["q"] = t.Coord.Q, ["r"] = t.Coord.R, ["facing"] = t.Player.Facing,
                    };
                    if (full)
                    {
                        player["role"] = t.Player.Role;
                        player["actions"] = t.Player.Actions;
                    }
                    return player;
                }),
            ["ball"] = Plain(game.Board.Ball),
            ["score"] = new[] { game.Score.Home, game.Score.Away },
            ["team"] = (int)game.ActiveTeam,
            ["turn"] = game.TurnNumber,
            ["actions_remaining"] = game.ActionsRemaining,
            ["over"] = game.Over,
            ["had_ball"] = game.HadBall.Order().Select(Plain),
            ["stepped"] = game.Stepped.Order().Select(Plain),
            ["last_actions"] = game.LastActions.OrderBy(item => item.Key)
                .Select(item => new object[] { item.Key.Q, item.Key.R, item.Value }),
        };
        if (full)
            state["turn_limit"] = game.TurnLimit;
        return JsonSerializer.Serialize(state);
    }

    private static int[] Plain(Hex coord) => [coord.Q, coord.R];

    public static void AssertState(JsonElement expected, Game game, bool full, string where)
    {
        string actual = StateText(game, full);
        if (!JsonElement.DeepEquals(expected, JsonDocument.Parse(actual).RootElement))
            Assert.Fail($"{where}\nexpected {expected.GetRawText()}\nactual   {actual}");
    }

    public static void AssertResult(JsonElement expected, Move move, Result? result, Game game, string where)
    {
        string kind = expected.GetProperty("kind").GetString()!;
        Assert.True(kind == (move.IsEndTurn ? "end turn" : move.Action == Move.Step ? "step" : "action"), where);
        Same(expected.GetProperty("message").GetString(), game.Message, where);
        if (kind == "end turn")
        {
            Assert.Null(result);
            return;
        }
        Same(Coord(expected.GetProperty("tile")), result!.Tile.Coord, where);
        if (kind == "step")
            return;
        var goal = expected.GetProperty("goal_for");
        Same(expected.GetProperty("result_message").GetString(), result.Message, where);
        Same(goal.ValueKind == JsonValueKind.Null ? null : (Team?)goal.GetInt32(), result.GoalFor, where);
        Same(expected.GetProperty("tackle_won").GetBoolean(), result.TackleWon, where);
        Same(expected.GetProperty("lost_ball").GetBoolean(), result.LostBall, where);
    }

    /// <summary>Compare every field Python's Outcome has.</summary>
    public static void AssertOutcome(JsonElement expected, Outcome outcome, string where)
    {
        int checkedFields = 0;
        JsonElement Field(string name)
        {
            checkedFields++;
            return expected.GetProperty(name);
        }
        void Coordinate(string name, Hex? actual) => Same(MaybeCoord(Field(name)), actual, $"{where}: {name}");
        void Number(string name, double actual) => Close(Field(name).GetDouble(), actual, $"{where}: {name}");
        void Tiles(string name, IReadOnlyList<Hex> actual)
        {
            var wanted = Coords(Field(name));
            Assert.True(wanted.SequenceEqual(actual),
                        $"{where}: {name} expected {string.Join(" ", wanted)}, got {string.Join(" ", actual)}");
        }
        void Risks(string name, IReadOnlyList<Risk> actual)
        {
            var wanted = Field(name);
            Same(wanted.GetArrayLength(), actual.Count, $"{where}: {name}");
            for (int i = 0; i < actual.Count; i++)
                SameRisk(wanted[i], actual[i], $"{where}: {name}");
        }
        static void SameRisk(JsonElement wanted, Risk actual, string at)
        {
            Same(Coord(wanted[0]), actual.At, at);
            Close(wanted[1].GetDouble(), actual.Chance, at);
        }

        Coordinate("player_to", outcome.PlayerTo);
        Same(Field("facing").GetInt32(), outcome.Facing, $"{where}: facing");
        Coordinate("ball_to", outcome.BallTo);
        Coordinate("tackle_from", outcome.Tackle?.At);
        Number("tackle_chance", outcome.Tackle?.Chance ?? 1);
        Coordinate("shot_at", outcome.ShotAt);
        Number("shot_chance", outcome.ShotChance);
        Number("save_chance", outcome.SaveChance);
        Coordinate("keeper_at", outcome.KeeperAt);
        Risks("carry_tackles", outcome.CarryTackles);
        Risks("intercepts", outcome.Intercepts);
        Tiles("route", outcome.Route);
        Tiles("ball_route", outcome.BallRoute);
        Coordinate("shoved", outcome.Shoved);
        Coordinate("shove_to", outcome.ShoveTo);
        var push = Field("push_tackle");
        Same(push.ValueKind == JsonValueKind.Null, outcome.PushTackle == null, $"{where}: push_tackle");
        if (outcome.PushTackle is { } risk)
            SameRisk(push, risk, $"{where}: push_tackle");
        Number("miss_chance", outcome.MissChance);
        Tiles("miss_tiles", outcome.MissTiles);
        Number("score_chance", outcome.ScoreChance);
        Number("loss_chance", outcome.LossChance);
        Same(expected.EnumerateObject().Count(), checkedFields, $"{where}: fields in the file");
    }

    public static void Same<T>(T expected, T actual, string where) =>
        Assert.True(EqualityComparer<T>.Default.Equals(expected, actual), $"{where}: expected {expected}, got {actual}");

    public static void Close(double expected, double actual, string where) =>
        Assert.True(Math.Abs(expected - actual) <= Tolerance, $"{where}: expected {expected}, got {actual}");
}

/// <summary>A roll function that hands out given values, and fails if asked for more.</summary>
internal sealed class ScriptedRolls(double[] values)
{
    public int Used { get; private set; }

    public double Next() =>
        Used < values.Length ? values[Used++] : throw new InvalidOperationException("More rolls asked for than scripted");
}
