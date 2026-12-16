using FootballGame.Core;

namespace FootballGame.Tests;

/// <summary>Goalkeepers' shirts, which are chosen separately from their team's.</summary>
public sealed class KeeperShirtTests
{
    private static Settings MakeSettings()
    {
        var settings = SettingsFile.Load(TestData.SettingsPath);
        settings.TeamShirts = new() { Home = "shirt1", Away = "shirt2" };
        settings.KeeperShirts = new() { Home = "shirt3", Away = "shirt4" };
        return settings;
    }

    private static void CheckShirts(Board board, PerTeam<string> keepers, PerTeam<string> players)
    {
        foreach (var tile in board.Tiles)
            if (tile.Player is { } player)
                Assert.Equal((player.IsKeeper ? keepers : players)[player.Team], player.Shirt);
        Assert.Equal(2, board.Tiles.Count(tile => tile.Player?.IsKeeper == true));
    }

    [Fact]
    public void GoalkeepersWearTheirOwnShirt()
    {
        var settings = MakeSettings();
        CheckShirts(new Board(settings), settings.KeeperShirts, settings.TeamShirts);
    }

    /// <summary>A replay shows the shirts worn in the match, whatever's chosen now.</summary>
    [Fact]
    public void ReplaysRememberThem()
    {
        var worn = MakeSettings();
        var game = new Game(new Board(worn), () => 0);
        game.StartRecording();
        string text = ReplayFiles.ToText(Replay.Of(game, new() { Home = "human", Away = "human" }));
        var now = MakeSettings();
        now.KeeperShirts = new() { Home = "shirt5", Away = "shirt5" };
        CheckShirts(ReplayFiles.Parse(text).GameAt(0, now).Board, worn.KeeperShirts, worn.TeamShirts);
    }

    /// <summary>Goalkeepers used to wear the same as their team, so they still do in those replays.</summary>
    [Fact]
    public void OlderReplaysKeepTheirTeamsShirt()
    {
        var replay = ReplayFiles.Parse(File.ReadAllText(TestData.PathOf("replay.json")));
        Assert.Null(replay.Kits!.KeeperShirts);
        CheckShirts(replay.GameAt(0, MakeSettings()).Board, replay.Kits.Shirts!, replay.Kits.Shirts!);
    }
}
