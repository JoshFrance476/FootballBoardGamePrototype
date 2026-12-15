using FootballGame.Core;

namespace FootballGame.Tests;

/// <summary>The ranking ladder, and how halves are rounded.</summary>
public class RankingTests
{
    [Theory]
    [InlineData(0.125, "13%")]
    [InlineData(0.135, "14%")]
    [InlineData(0.145, "15%")]      // 14.499999999999998 as a float
    [InlineData(0.1249, "12%")]
    [InlineData(0, "0%")]
    [InlineData(1, "100%")]
    public void HalvesRoundUp(double chance, string text) => Assert.Equal(text, Percent.Of(chance));

    [Fact]
    public void HalfPointsRoundUp()
    {
        var settings = SettingsFile.Load(TestData.SettingsPath);
        (settings.RankingPointsPerPlace, settings.RankingMinWin, settings.RankingWinShare) = (10, 0, 0.25);
        (settings.RankingDrawShare, settings.RankingLossMax, settings.RankingLossHalfGap) = (0.05, 5, 10);
        var ladder = new Ranking(settings);
        int next = settings.RankingTeams;           // 10 points above
        Assert.Equal((3, 1, -3), (ladder.Change(next, MatchResult.Win), ladder.Change(next, MatchResult.Draw),
                                  ladder.Change(next, MatchResult.Loss)));
    }

    /// <summary>Changing the ladder itself needs a reset; changing the points for a result doesn't.</summary>
    [Fact]
    public void OutOfDate()
    {
        var settings = SettingsFile.Load(TestData.SettingsPath);
        var ladder = new Ranking(settings);
        ladder.Record(1, MatchResult.Win);
        settings.RankingWinShare = 0.9;
        Assert.False(ladder.OutOfDate);

        Action[] changes = [() => settings.RankingTeams = 20, () => settings.RankingTopRating = 500,
                            () => settings.RankingPointsPerPlace = 5];
        foreach (var change in changes)
        {
            change();
            Assert.True(ladder.OutOfDate);
            ladder.Reset();
            Assert.False(ladder.OutOfDate);
        }
        Assert.Empty(ladder.Results);
        Assert.Equal(400, ladder.Rating);       // one place below team 20, rated 500 - 19 * 5
        Assert.Equal(21, ladder.Place);
    }
}
