using System.Text.Json;
using FootballGame.Core;

namespace FootballGame.Tests;

/// <summary>Replays: recording, saving, listing and reading them back.</summary>
public sealed class ReplayTests : IDisposable
{
    /// <summary>A match on a 9 x 5 pitch, with timestamps at moves 4, 30 and 30.</summary>
    private static readonly string SmallPitch = File.ReadAllText(TestData.PathOf("replay.json"));

    private readonly string _folder = Directory.CreateTempSubdirectory("replays").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>A replay from before shirt numbers and kits still loads, shows every position, and loses nothing
    /// when it's saved again (after adding a timestamp, say).</summary>
    [Fact]
    public void ReadsOldReplays()
    {
        string before = File.ReadAllText(TestData.PathOf("old_replay.json"));
        var replay = ReplayFiles.Parse(before);
        var settings = SettingsFile.Load(TestData.SettingsPath);
        Assert.Equal(171, replay.Frames.Count);
        for (int i = 0; i < replay.Frames.Count; i++)
        {
            var shown = Replay.StateOf(replay.GameAt(i, settings));
            var state = replay.Frames[i].State;
            Assert.Equal(state.Players.OrderBy(player => player.At), shown.Players.OrderBy(player => player.At));
            Assert.Equal((state.Ball, state.Score, state.Team, state.Turn, state.Actions, state.Over),
                         (shown.Ball, shown.Score, shown.Team, shown.Turn, shown.Actions, shown.Over));
        }

        using var expected = JsonDocument.Parse(before);
        using var saved = JsonDocument.Parse(ReplayFiles.ToText(replay));
        Assert.True(JsonElement.DeepEquals(expected.RootElement, saved.RootElement));
    }

    /// <summary>Showing a replay from another pitch leaves the game's own settings alone.</summary>
    [Fact]
    public void ShowingAReplayLeavesTheSettingsAlone()
    {
        var replay = ReplayFiles.Parse(SmallPitch);
        var settings = SettingsFile.Load(TestData.SettingsPath);
        string before = SettingsFile.ToText(settings);
        Assert.NotEqual(settings.BoardCols, replay.GameAt(0, settings).Settings.BoardCols);
        Assert.Equal(before, SettingsFile.ToText(settings));
    }

    // --- Recording ---

    /// <summary>Moves tried and taken back, and moves on copies, leave no frames.</summary>
    [Fact]
    public void OnlyRecordsRealMoves()
    {
        var game = new Game(new Board(SettingsFile.Load(TestData.SettingsPath)), () => 0);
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
        ReplayFiles.Parse(SmallPitch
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
