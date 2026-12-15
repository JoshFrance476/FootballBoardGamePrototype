using System.Text.Json;
using FootballGame.Core;
using static FootballGame.Tests.Parity;

namespace FootballGame.Tests;

/// <summary>Replays against the Python game's: the files it saves, what it says about them, and the
/// positions it shows.</summary>
public sealed class ReplayTests : IDisposable
{
    private static readonly JsonElement Recorded =
        JsonDocument.Parse(File.ReadAllText(ReferenceData.TestDataPath("replays"))).RootElement;

    private static readonly string PythonReplays = Path.Combine(ReferenceData.PythonPath, "replays");

    private readonly string _folder = Directory.CreateTempSubdirectory("replays").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    public static TheoryData<string> Scenarios => ["default", "all_actions", "small_pitch"];
    public static TheoryData<string> Existing =>
        [.. Directory.GetFiles(PythonReplays, "*.json").Select(path => Path.GetFileName(path))];

    /// <summary>The scenario's first recorded game, played again while recording.</summary>
    private static (Game Game, Settings Settings) PlayRecordedGame(string scenario)
    {
        var data = Load(scenario);
        var recorded = data.Games[0];
        var steps = recorded.GetProperty("steps").EnumerateArray().ToList();
        var rolls = new ScriptedRolls([.. steps.SelectMany(step => Numbers(step.GetProperty("rolls")))]);
        var game = new Game(new Board(data.Settings), rolls.Next);
        game.StartRecording();
        foreach (var step in steps)
            game.Perform(ReadMove(step.GetProperty("move")));
        return (game, data.Settings);
    }

    /// <summary>The file is the same as Python's for the same match, character for character.</summary>
    [Theory, MemberData(nameof(Scenarios))]
    public void SavesTheSameFileAsPython(string scenario)
    {
        var (game, settings) = PlayRecordedGame(scenario);
        var replay = Replay.Of(game, new() { Home = "human", Away = "ai" }, scenario == "default" ? "Team 37" : null,
                               new DateTime(2026, 1, 2, 3, 4, 5, 678));
        replay.AddTimestamp(30, "second");
        replay.AddTimestamp(4, "first");
        replay.AddTimestamp(30, "third");

        var expected = Recorded.GetProperty("saved").GetProperty(scenario);
        var theirs = ReplayFiles.Parse(expected.GetProperty("text").GetString()!);
        foreach (var (name, text) in theirs.Settings!)      // first, as a difference here is easier to read
            Assert.Equal(text, replay.Settings![name]);
        Assert.Equal(expected.GetProperty("text").GetString(), ReplayFiles.ToText(replay));
        CheckDescriptions(expected.GetProperty("described"), replay, settings);
        CheckDescriptions(expected.GetProperty("described"), theirs, settings);
    }

    /// <summary>Josh's replays, including ones from before shirt numbers and kits: what they say, what they
    /// show, and that saving one again (after adding a timestamp, say) loses nothing.</summary>
    [Theory, MemberData(nameof(Existing))]
    public void ReadsExistingReplays(string file)
    {
        string path = Path.Combine(PythonReplays, file);
        var replay = ReplayFiles.Load(path);
        CheckDescriptions(Recorded.GetProperty("existing").GetProperty(file), replay, SettingsFile.Load(ReferenceData.SettingsPath));

        string again = ReplayFiles.ToText(replay);
        using var before = JsonDocument.Parse(File.ReadAllText(path));
        using var after = JsonDocument.Parse(again);
        Assert.True(JsonElement.DeepEquals(before.RootElement, after.RootElement), file);
    }

    private static void CheckDescriptions(JsonElement expected, Replay replay, Settings settings)
    {
        Assert.Equal(expected.GetProperty("headline").GetString(), replay.Headline);
        Assert.Equal(expected.GetProperty("who_played").GetString(), replay.WhoPlayed);
        Assert.Equal(new Score(expected.GetProperty("final_score")[0].GetInt32(), expected.GetProperty("final_score")[1].GetInt32()),
                     replay.FinalScore);
        Assert.Equal(expected.GetProperty("turn_starts").EnumerateArray().Select(i => i.GetInt32()), replay.TurnStarts());

        Assert.Equal(expected.GetProperty("moves").GetArrayLength(), replay.Frames.Count);
        for (int i = 0; i < replay.Frames.Count; i++)
        {
            Assert.Equal(expected.GetProperty("moves")[i].GetString(), replay.DescribeMove(i));
            Assert.Equal(expected.GetProperty("positions")[i].GetString(), replay.PositionText(i));
            var mover = expected.GetProperty("movers")[i];
            Assert.Equal(mover.ValueKind == JsonValueKind.Null ? null : mover.GetInt32(), replay.MoverNumber(i));

            // The position, read back off the board
            var game = replay.GameAt(i, settings);
            var shown = Replay.StateOf(game);
            var state = replay.Frames[i].State;
            Assert.Equal(state.Players.OrderBy(player => player.At), shown.Players.OrderBy(player => player.At));
            Assert.Equal((state.Ball, state.Score, state.Team, state.Turn, state.Actions, state.Over),
                         (shown.Ball, shown.Score, shown.Team, shown.Turn, shown.Actions, shown.Over));
            Assert.Equal(expected.GetProperty("turns_left")[i].GetInt32(), game.TurnsLeft);
            Assert.Equal((replay.Pitch.Cols, replay.Pitch.Rows, replay.Pitch.ShiftedRows, replay.Pitch.BoxRadius),
                         (game.Settings.BoardCols, game.Settings.BoardRows, game.Settings.ShiftedRows, game.Settings.KeeperBoxRadius));
            Assert.Equal(replay.Pitch.Goals, game.Board.Goals);
        }
        Assert.Equal(expected.GetProperty("result_text").GetString(), replay.GameAt(replay.Frames.Count - 1, settings).ResultText);

        // How the players look
        var first = replay.GameAt(0, settings);
        foreach (var row in expected.GetProperty("players")[0].EnumerateArray())
        {
            var player = first.Board[new(row[0].GetInt32(), row[1].GetInt32())].Player!;
            Assert.Equal(row[7].GetString(), player.Shirt);
            string? Part(string name) => row[6].ValueKind == JsonValueKind.Null ? null : row[6].GetProperty(name).GetString();
            Assert.Equal((Part("base"), Part("head"), Part("features"), Part("hair")),
                         (player.Look?.Base, player.Look?.Head, player.Look?.Features, player.Look?.Hair));
        }
    }

    /// <summary>Showing a replay from another pitch leaves the game's own settings alone.</summary>
    [Fact]
    public void ShowingAReplayLeavesTheSettingsAlone()
    {
        var replay = ReplayFiles.Parse(Recorded.GetProperty("saved").GetProperty("small_pitch").GetProperty("text").GetString()!);
        var settings = SettingsFile.Load(ReferenceData.SettingsPath);
        string before = SettingsFile.ToText(settings);
        Assert.NotEqual(settings.BoardCols, replay.GameAt(0, settings).Settings.BoardCols);
        Assert.Equal(before, SettingsFile.ToText(settings));
    }

    [Fact]
    public void SettingsTextWrapsLikePythons()
    {
        var settings = SettingsFile.Load(ReferenceData.SettingsPath);
        int length = 0;
        foreach (var row in Recorded.GetProperty("wrapping").EnumerateArray())
        {
            settings.ActionPresets.Clear();
            foreach (var preset in row[0].EnumerateObject())
                settings.ActionPresets[preset.Name] = [.. preset.Value.EnumerateArray().Select(name => name.GetString()!)];
            string slot = new('e', ++length);
            settings.InitialSetup = new()
            {
                Home = [new() { Slots = [slot], Position = new(1, 2) }], Away = [new() { Slots = [slot], Position = new(1, 2) }],
            };
            var text = SettingsText.Editable(settings);
            Assert.Equal(row[1].GetString(), text["ACTION_PRESETS"]);
            Assert.Equal(row[2].GetString(), text["INITIAL_SETUP"]);
        }
    }

    // --- Recording ---

    /// <summary>Moves tried and taken back, and moves on copies, leave no frames.</summary>
    [Fact]
    public void OnlyRecordsRealMoves()
    {
        var game = new Game(new Board(SettingsFile.Load(ReferenceData.SettingsPath)), () => 0);
        game.StartRecording();
        var live = Replay.OfLiveMatch(game);
        game.Perform(Move.EndTurn);
        Assert.Equal(2, live.Frames.Count);         // the live view keeps up

        var saved = game.TakeSnapshot();
        game.Perform(game.LegalMoves()[^1]);
        game.Perform(Move.EndTurn);
        Assert.Equal(4, live.Frames.Count);
        game.Restore(saved);
        game.Clone().Perform(Move.EndTurn);
        Assert.Equal(2, live.Frames.Count);
        Assert.Equal("Away: end turn", Describe(game));

        static string Describe(Game game)
        {
            game.EndTurn();
            return Replay.OfLiveMatch(game).DescribeMove(2);
        }
    }

    // --- Files ---

    private static Replay SomeReplay(string saved, string title = "") =>
        ReplayFiles.Parse(Recorded.GetProperty("saved").GetProperty("small_pitch").GetProperty("text").GetString()!
            .Replace("2026-01-02T03:04:05", saved).Replace("\"title\":\"\"", $"\"title\":\"{title}\""));

    [Fact]
    public void SavesListsAndDeletes()
    {
        var files = new ReplayFiles(Path.Combine(_folder, "new folder"));
        Assert.Empty(files.List());
        string older = files.Save(SomeReplay("2026-01-02T03:04:05", "café \\\"final\\\""));
        string newer = files.Save(SomeReplay("2026-11-02T03:04:05"));
        string same = files.Save(SomeReplay("2026-01-02T03:04:05"));
        Assert.Equal(["match_20260102T030405.json", "match_20261102T030405.json", "match_20260102T030405_2.json"],
                     new[] { older, newer, same }.Select(path => Path.GetFileName(path)));
        Assert.Empty(Directory.GetFiles(files.Folder, "*.tmp"));

        // Files that aren't replays are skipped
        string good = ReplayFiles.ToText(SomeReplay("2026-01-02T03:04:05"));
        File.WriteAllText(Path.Combine(files.Folder, "f.json"), good.Replace("\"turn\":1,", "\"turn\":\"one\","));
        File.WriteAllText(Path.Combine(files.Folder, "g.json"), good.Replace(",0,0,\"outfield\"", ",\"x\",0,\"outfield\""));
        File.WriteAllText(Path.Combine(files.Folder, "h.json"), good.Replace(",0,0,\"outfield\"", ",0.5,0,\"outfield\""));
        foreach (var (name, text) in new[] { ("a", "{"), ("b", "[1]"), ("c", "{\"frames\": []}"), ("d", "{\"frames\": 3}"), ("e", "") })
            File.WriteAllText(Path.Combine(files.Folder, name + ".json"), text);
        File.WriteAllText(Path.Combine(files.Folder, "notes.txt"), "hello");
        Assert.Equal([newer, older, same], files.List().Select(item => item.Path));
        Assert.Equal("café \"final\"", files.List()[1].Replay.Title);

        ReplayFiles.Delete(older);
        Assert.Equal([newer, same], files.List().Select(item => item.Path));
    }

    [Fact]
    public void KeepsChangesToASavedReplay()
    {
        var files = new ReplayFiles(_folder);
        string path = files.Save(SomeReplay("2026-01-02T03:04:05"));
        var replay = ReplayFiles.Load(path);
        replay.Title = "Cup final";
        replay.AddTimestamp(7, "what a goal");
        replay.Timestamps[0].Note = "edited";
        ReplayFiles.Write(path, replay);
        var again = ReplayFiles.Load(path);
        Assert.StartsWith("Cup final   ", again.Headline);
        Assert.Equal([(4, "edited"), (7, "what a goal"), (30, "second"), (30, "third")],
                     again.Timestamps.Select(mark => (mark.Frame, mark.Note)));
        Assert.Equal(again.TurnAt(7), again.Timestamps[1].Turn);
    }
}
