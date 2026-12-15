using System.Text.Json;
using FootballGame.Core;

namespace FootballGame.Tests;

/// <summary>The ranking ladder against the Python game's.</summary>
public class RankingTests
{
    private static readonly JsonElement Exported = Read(ReferenceData.ParityPath("ranking"));
    private static readonly MatchResult[] Every = [MatchResult.Win, MatchResult.Draw, MatchResult.Loss];

    private static JsonElement Read(string path) => JsonDocument.Parse(File.ReadAllText(path)).RootElement;

    private static MatchResult ResultOf(JsonElement name) => Enum.Parse<MatchResult>(name.GetString()!, ignoreCase: true);

    private static void Close(JsonElement expected, double actual) => Assert.Equal(expected.GetDouble(), actual, 1e-9);

    private static Ranking NewLadder() => new(SettingsFile.Load(ReferenceData.SettingsPath));

    [Fact]
    public void StartOfTheLadder()
    {
        var ladder = NewLadder();
        foreach (var row in Exported.GetProperty("team_rating").EnumerateArray())
            Close(row[1], ladder.TeamRating(row[0].GetInt32()));
        Close(Exported.GetProperty("start_rating"), ladder.Rating);
        Assert.Equal(Exported.GetProperty("start_place").GetInt32(), ladder.Place);
    }

    [Fact]
    public void Changes()
    {
        foreach (var row in Exported.GetProperty("changes").EnumerateArray())
        {
            var ladder = NewLadder();
            ladder.SetRating(row.GetProperty("rating").GetDouble());
            int team = row.GetProperty("team").GetInt32();
            var result = ResultOf(row.GetProperty("result"));
            Assert.Equal(row.GetProperty("can_challenge").GetBoolean(), ladder.CanChallenge(team));
            Close(row.GetProperty("change"), ladder.Change(team, result));
            Assert.Equal(row.GetProperty("place_after").GetInt32(), ladder.PlaceAfter(team, result));
        }
    }

    [Fact]
    public void SequenceOfResults()
    {
        var ladder = NewLadder();
        foreach (var row in Exported.GetProperty("sequence").EnumerateArray())
        {
            ladder.Record(row.GetProperty("team").GetInt32(), ResultOf(row.GetProperty("result")));
            Close(row.GetProperty("rating"), ladder.Rating);
            Assert.Equal(row.GetProperty("place").GetInt32(), ladder.Place);
            Assert.Equal(row.GetProperty("at_top").GetBoolean(), ladder.AtTop);
        }
    }

    [Fact]
    public void ResultForATeam()
    {
        foreach (var row in Exported.GetProperty("result_for").EnumerateArray())
            Assert.Equal(ResultOf(row[2]),
                         Ranking.ResultFor(new Score(row[0][0].GetInt32(), row[0][1].GetInt32()), (Team)row[1].GetInt32()));
    }

    /// <summary>Other ladder settings, and the whole table. Recorded from Python, as the export
    /// only has the starting settings.</summary>
    [Fact]
    public void OtherLadders()
    {
        foreach (var data in Read(ReferenceData.TestDataPath("ladders")).EnumerateArray())
        {
            var settings = SettingsFile.Load(ReferenceData.SettingsPath);
            var used = data.GetProperty("settings");
            settings.RankingTeams = used.GetProperty("RANKING_TEAMS").GetInt32();
            settings.RankingTopRating = used.GetProperty("RANKING_TOP_RATING").GetDouble();
            settings.RankingPointsPerPlace = used.GetProperty("RANKING_POINTS_PER_PLACE").GetDouble();
            settings.RankingWinShare = used.GetProperty("RANKING_WIN_SHARE").GetDouble();
            settings.RankingMinWin = used.GetProperty("RANKING_MIN_WIN").GetDouble();
            settings.RankingDrawShare = used.GetProperty("RANKING_DRAW_SHARE").GetDouble();
            settings.RankingLossMax = used.GetProperty("RANKING_LOSS_MAX").GetDouble();
            settings.RankingLossHalfGap = used.GetProperty("RANKING_LOSS_HALF_GAP").GetDouble();
            var ladder = new Ranking(settings);

            foreach (var step in data.GetProperty("steps").EnumerateArray())
            {
                var before = step.GetProperty("before");
                Close(before.GetProperty("rating"), ladder.Rating);
                Assert.Equal(before.GetProperty("place").GetInt32(), ladder.Place);
                Assert.Equal(before.GetProperty("at_top").GetBoolean(), ladder.AtTop);
                Assert.Equal(before.GetProperty("rows").EnumerateArray().Select(row => new RankingRow(row[0].GetInt32(),
                        row[1].ValueKind == JsonValueKind.Null ? null : row[1].GetInt32(), row[2].GetString()!, row[3].GetDouble())),
                    ladder.Rows());
                Assert.Equal(before.GetProperty("can").EnumerateArray().Select(can => can.GetBoolean()),
                    Enumerable.Range(1, settings.RankingTeams).Select(ladder.CanChallenge));

                int team = step.GetProperty("team").GetInt32();
                for (int i = 0; i < Every.Length; i++)
                {
                    Close(before.GetProperty("change")[i], ladder.Change(team, Every[i]));
                    Assert.Equal(before.GetProperty("place_after")[i].GetInt32(), ladder.PlaceAfter(team, Every[i]));
                }
                var recorded = step.GetProperty("recorded");
                var (points, oldPlace, newPlace) = ladder.Record(team, ResultOf(step.GetProperty("result")));
                Close(recorded[0], points);
                Assert.Equal((recorded[1].GetInt32(), recorded[2].GetInt32()), (oldPlace, newPlace));
            }
            Close(data.GetProperty("rating"), ladder.Rating);
            Assert.Equal(data.GetProperty("results").EnumerateArray()
                             .Select(row => new RankedResult(row[0].GetInt32(), ResultOf(row[1]), row[2].GetDouble())),
                         ladder.Results);
        }
    }

    /// <summary>Changing the ladder itself needs a reset; changing the points for a result doesn't.</summary>
    [Fact]
    public void OutOfDate()
    {
        var settings = SettingsFile.Load(ReferenceData.SettingsPath);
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
