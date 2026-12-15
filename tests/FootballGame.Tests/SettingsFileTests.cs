using System.Text.Json;
using System.Text.Json.Nodes;
using FootballGame.Core;

namespace FootballGame.Tests;

/// <summary>Reading settings.json and writing it back.</summary>
public class SettingsFileTests
{
    private static readonly string Original = File.ReadAllText(ReferenceData.SettingsPath);

    [Fact]
    public void WritesTheFileBackUnchanged() =>
        Assert.Equal(Original, SettingsFile.ToText(SettingsFile.Load(ReferenceData.SettingsPath)));

    /// <summary>The round trip keeps unchanged values as they were in the file, which would hide
    /// a value that was read wrongly. So also write from the typed values alone.</summary>
    [Fact]
    public void ReadsEveryValueCorrectly()
    {
        var settings = SettingsFile.Parse(Original);
        settings.Source = [];
        var written = JsonNode.Parse(SettingsFile.ToText(settings));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Original), written));
    }

    [Fact]
    public void HasExactlyTheSettingsThePythonGameHas() =>
        Assert.Equal(JsonNode.Parse(Original)!.AsObject().Select(item => item.Key).Order(StringComparer.Ordinal),
                     SettingsFile.Names);

    [Theory]
    [InlineData("default")]
    [InlineData("all_actions")]
    [InlineData("small_pitch")]
    public void ReadsEveryScenariosSettings(string scenario)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(ReferenceData.ParityPath(scenario)));
        string json = file.RootElement.GetProperty("settings").GetRawText();
        var settings = SettingsFile.Parse(json);
        SettingsValidation.Validate(settings);
        settings.Source = [];
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(json), JsonNode.Parse(SettingsFile.ToText(settings))));
    }

    [Fact]
    public void ReadsTypedValues()
    {
        var settings = SettingsFile.Parse(Original);
        Assert.Equal(11, settings.BoardCols);
        Assert.Equal(new Hex(-2, 3), settings.InitialSetup[Team.Home][0].Position);
        Assert.Equal("goalkeeper", settings.InitialSetup.Home[0].Role);
        Assert.Equal(Facing.Left, settings.TeamFacing[Team.Away]);
        Assert.Equal(0.6, settings.ShotChance[2]);
        Assert.Equal(new Colour(0, 0, 0, 120), settings.FullTimeShade);
        Assert.Null(settings.SpriteScale);
        Assert.Null(settings.AiProgressStop);
        Assert.True(settings.Actions["dribble"].Ball!.WithPlayer);
        Assert.False(settings.Actions["pass and move"].Self!.IsChoice);
        Assert.True(settings.Actions["pass and move"].Ball!.IsChoice);
        Assert.Equal("reposition", settings.Actions.GetAt(0).Key);
    }

    [Fact]
    public void AChangeOnlyTouchesItsOwnLine()
    {
        var settings = SettingsFile.Parse(Original);
        settings.TurnsPerTeam = 20;
        settings.AiPlanSeconds = 2;        // written with a decimal point, like it was
        settings.RankingMinWin = 12;       // and without one, like it was
        string expected = Original.Replace("\"TURNS_PER_TEAM\": 15", "\"TURNS_PER_TEAM\": 20")
            .Replace("\"AI_PLAN_SECONDS\": 5.0", "\"AI_PLAN_SECONDS\": 2.0")
            .Replace("\"RANKING_MIN_WIN\": 10", "\"RANKING_MIN_WIN\": 12");
        Assert.Equal(expected, SettingsFile.ToText(settings));
    }

    [Fact]
    public void ReorderingActionsIsSaved()
    {
        var settings = SettingsFile.Parse(Original);
        var pass = settings.Actions["pass"];
        settings.Actions.Remove("pass");
        settings.Actions.Insert(0, "pass", pass);
        var again = SettingsFile.Parse(SettingsFile.ToText(settings));
        Assert.Equal("pass", again.Actions.GetAt(0).Key);
    }

    [Fact]
    public void KeepsSettingsItDoesntKnowAndTheFilesOrder()
    {
        string json = Original.Replace("\"YELLOW\": [255, 255, 0]", "\"YELLOW\": [255, 255, 0],\n  \"MY NOTE\": \"it's mine\"");
        Assert.NotEqual(Original, json);
        Assert.Equal(json, SettingsFile.ToText(SettingsFile.Parse(json)));
    }

    [Fact]
    public void FillsInSettingsAnOlderFileDoesntHave()
    {
        var json = JsonNode.Parse(Original)!.AsObject();
        foreach (string name in new[] { "SHIFTED_ROWS", "TURNS_PER_TEAM", "KEEPER_BASE_ACTIONS", "TEAM_SHIRTS" })
            json.Remove(name);
        json["ACTIONS"]!.AsObject().Remove("throw");
        var settings = SettingsFile.Parse(json.ToJsonString());
        Assert.Equal("second", settings.ShiftedRows);
        Assert.Equal(0, settings.TurnsPerTeam);
        Assert.Equal("test", settings.TeamShirts.Home);
        Assert.Equal(["reposition", "pass", "turn"], settings.KeeperBaseActions);

        var written = JsonNode.Parse(SettingsFile.ToText(settings))!.AsObject().Select(item => item.Key).ToList();
        Assert.Equal(SettingsFile.Names, written);
    }

    // Each message has to name the setting, so it can be found in the file
    [Theory]
    [InlineData("\"BOARD_COLS\": 11", "\"BOARD_COLS\": \"wide\"", "BOARD_COLS must be a whole number")]
    [InlineData("\"BOARD_COLS\": 11", "\"BOARD_COLS\": 11.5", "BOARD_COLS must be a whole number")]
    [InlineData("\"BOARD_COLS\": 11", "\"BOARD_COLS\": null", "BOARD_COLS is null")]
    [InlineData("\"BOARD_COLS\": 11,", "", "missing BOARD_COLS")]
    [InlineData("\"BOARD_COLS\": 11,", "\"BOARD_COLS\": 11", "isn't valid JSON (line")]
    [InlineData("\"BOARD_COLS\": 11,", "\"BOARD_COLS\": 11, \"BOARD_COLS\": 9,", "isn't valid JSON")]
    [InlineData("\"DARK_MODE\": true", "\"DARK_MODE\": 1", "DARK_MODE must be true or false")]
    [InlineData("\"WHITE\": [255, 255, 255]", "\"WHITE\": [255, 255, 256]", "WHITE must be [r, g, b]")]
    [InlineData("\"WHITE\": [255, 255, 255]", "\"WHITE\": 7", "WHITE must be [r, g, b]")]
    [InlineData("\"INITIAL_BALL\": [3, 3]", "\"INITIAL_BALL\": [3]", "INITIAL_BALL must be a coordinate")]
    [InlineData("\"SPRITE_SCALE\": \"auto\"", "\"SPRITE_SCALE\": 0", "SPRITE_SCALE must be \"auto\"")]
    [InlineData("\"INTERCEPT_CHANCE\": 0.2", "\"INTERCEPT_CHANCE\": \"x\"", "INTERCEPT_CHANCE must be a number")]
    [InlineData("\"number\": 13", "\"number\": \"x\"", "INITIAL_SETUP.home[0].number isn't right")]
    [InlineData("\"position\": [-2, 3],", "", "INITIAL_SETUP.home[0] isn't right")]
    [InlineData("\"self\": [-2, 0]", "\"self\": \"left\"", "must be an offset like [1, 0]")]
    [InlineData("\"requires\": [\"no_possession\"]", "\"requires\": [null]", "ACTIONS.sprint.requires[0] is null")]
    public void ExplainsWhatCantBeRead(string from, string to, string message)
    {
        Assert.Contains(from, Original);
        string json = Original.Replace(from, to);
        var error = Assert.Throws<SettingsException>(() => SettingsFile.Parse(json));
        Assert.Contains(message, error.Message);
    }

    [Fact]
    public void ExplainsAMissingFile() =>
        Assert.Throws<SettingsException>(() => SettingsFile.Load("no such file.json"));
}
