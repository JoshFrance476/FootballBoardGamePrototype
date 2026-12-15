using System.Text.Json.Nodes;
using FootballGame.Core;

namespace FootballGame.Tests;

/// <summary>Saving the menus' edits to settings.json, unsaved changes, reloading, and the Actions editor's autosave
/// (settings.py's save_to_config, has_unsaved_changes, revert and autosave_actions). Each test works on its own
/// copy of the tests' settings.json.</summary>
public sealed class SettingsSavingTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "football-saving-" + Guid.NewGuid().ToString("N"));
    private readonly string _path;
    private readonly string _original;

    public SettingsSavingTests()
    {
        Directory.CreateDirectory(_folder);
        _path = Path.Combine(_folder, "settings.json");
        File.Copy(TestData.SettingsPath, _path);
        _original = File.ReadAllText(_path);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private Settings Load() => SettingsFile.Load(_path);

    private static JsonObject Json(string text) => JsonNode.Parse(text)!.AsObject();

    /// <summary>The settings whose text differs between two files.</summary>
    private static List<string> Differences(string before, string after)
    {
        JsonObject a = Json(before), b = Json(after);
        return [.. a.Select(item => item.Key).Union(b.Select(item => item.Key))
                    .Where(name => !JsonNode.DeepEquals(a[name], b[name]))];
    }

    [Fact]
    public void ASettingsFileJustReadHasNothingToSave()
    {
        var settings = Load();
        Assert.False(SettingsEditing.HasUnsavedChanges(settings));
        settings.TurnsPerTeam++;
        Assert.True(SettingsEditing.HasUnsavedChanges(settings));
        settings.TurnsPerTeam--;
        Assert.False(SettingsEditing.HasUnsavedChanges(settings));
    }

    [Fact]
    public void EditsInsideListsAndGroupsCount()
    {
        var settings = Load();
        settings.ActionPresets.GetAt(0).Value.Add("turn");
        Assert.True(SettingsEditing.HasUnsavedChanges(settings));
    }

    [Fact]
    public void SaveWritesOnlyTheChangedSettingsAndKeepsABackup()
    {
        var settings = Load();
        settings.TurnsPerTeam = 20;
        settings.ActionPresets["new"] = ["pass", "turn"];

        Assert.Equal(["TURNS_PER_TEAM", "ACTION_PRESETS"], SettingsEditing.Save(settings, _path));
        string saved = File.ReadAllText(_path);
        Assert.Equal(["ACTION_PRESETS", "TURNS_PER_TEAM"], Differences(_original, saved).Order());
        Assert.Equal(_original, File.ReadAllText(_path + ".bak"));
        Assert.False(SettingsEditing.HasUnsavedChanges(settings));
        // The rest of the file is laid out exactly as it was
        Assert.Contains("  \"TURNS_PER_TEAM\": 20,\n", saved.ReplaceLineEndings("\n"));
        var again = Load();
        Assert.Equal(20, again.TurnsPerTeam);
        Assert.Equal(["pass", "turn"], again.ActionPresets["new"]);
    }

    [Fact]
    public void SaveWithNothingChangedWritesNothing()
    {
        var settings = Load();
        Assert.Empty(SettingsEditing.Save(settings, _path));
        Assert.False(File.Exists(_path + ".bak"));
        Assert.Equal(_original, File.ReadAllText(_path));
    }

    /// <summary>A setting edited by hand while the game runs is kept, whether or not the menus can change it, by
    /// this save and later ones. If it was edited in the game too, the game's edit is the one saved.</summary>
    [Fact]
    public void SaveKeepsHandEdits()
    {
        var settings = Load();
        settings.TurnsPerTeam = 20;
        settings.BoardRows = 9;
        // Edited by hand while the game was running
        File.WriteAllText(_path, _original.Replace("\"BORDER_WIDTH\": 4", "\"BORDER_WIDTH\": 5")
                                          .Replace("\"BOARD_COLS\": 11", "\"BOARD_COLS\": 13")
                                          .Replace("\"BOARD_ROWS\": 7", "\"BOARD_ROWS\": 11"));
        Assert.Equal(["BOARD_ROWS", "TURNS_PER_TEAM"], SettingsEditing.Save(settings, _path).Order());
        settings.TurnsPerTeam = 25;
        Assert.Equal(["TURNS_PER_TEAM"], SettingsEditing.Save(settings, _path));
        var saved = Load();
        Assert.Equal((5, 13, 9, 25), (saved.BorderWidth, saved.BoardCols, saved.BoardRows, saved.TurnsPerTeam));
    }

    /// <summary>Nothing is written if the result wouldn't load.</summary>
    [Fact]
    public void SaveRefusesHandEditsThatDontGoWithTheGames()
    {
        var settings = Load();
        settings.InitialSetup.Home[^1].Slots = ["lob"];
        var json = Json(_original);
        json["ACTIONS"]!.AsObject().Remove("lob");
        foreach (var team in json["INITIAL_SETUP"]!.AsObject())
            foreach (var player in team.Value!.AsArray())
                player!["slots"] = new JsonArray();
        foreach (var (name, _) in json["ACTION_PRESETS"]!.AsObject().ToList())
            json["ACTION_PRESETS"]![name] = new JsonArray();
        string edited = json.ToJsonString();
        File.WriteAllText(_path, edited);
        SettingsValidation.Validate(Load());        // fine as it is
        var error = Assert.Throws<SettingsException>(() => SettingsEditing.Save(settings, _path));
        Assert.Contains("changed by hand", error.Message);
        Assert.Equal(edited, File.ReadAllText(_path));
        Assert.True(SettingsEditing.HasUnsavedChanges(settings));
    }

    [Fact]
    public void ASettingTheFileDidntHaveIsAddedInItsPlace()
    {
        var json = Json(_original);
        json.Remove("SHOW_GRID");
        File.WriteAllText(_path, json.ToJsonString());
        var settings = Load();
        Assert.Contains("SHOW_GRID", SettingsEditing.Save(settings, _path));
        var keys = Json(File.ReadAllText(_path)).Select(item => item.Key).ToList();
        Assert.Contains("SHOW_GRID", keys);
    }

    [Fact]
    public void SaveRefusesAFileThatIsntValidAnyMore()
    {
        var settings = Load();
        settings.TurnsPerTeam = 20;
        File.WriteAllText(_path, "{ not json");
        Assert.Throws<SettingsException>(() => SettingsEditing.Save(settings, _path));
        Assert.Equal("{ not json", File.ReadAllText(_path));
        Assert.True(SettingsEditing.HasUnsavedChanges(settings));
    }

    [Fact]
    public void RevertThrowsAwayEveryEditInTheSameObject()
    {
        var settings = Load();
        var same = settings;
        settings.TurnsPerTeam = 20;
        settings.Actions.Remove("lob");
        SettingsEditing.Revert(settings, _path);
        Assert.Same(same, settings);
        Assert.Equal(15, settings.TurnsPerTeam);
        Assert.True(settings.Actions.ContainsKey("lob"));
        Assert.False(SettingsEditing.HasUnsavedChanges(settings));
    }

    [Fact]
    public void AutosaveWritesTheActionsWithoutABackup()
    {
        var settings = Load();
        SettingsEditing.SetOffsets(settings, settings.Actions["sprint"], "self", [new(3, 0)]);
        settings.TurnsPerTeam = 20;      // waits for Save

        Assert.Equal(["ACTIONS"], SettingsEditing.AutosaveActions(settings, _path));
        Assert.False(File.Exists(_path + ".bak"));
        Assert.Equal(["ACTIONS"], Differences(_original, File.ReadAllText(_path)));
        Assert.True(SettingsEditing.HasUnsavedChanges(settings));       // TURNS_PER_TEAM still
        Assert.Empty(SettingsEditing.UnsavedActions(settings));
    }

    [Fact]
    public void AutosaveAlsoSavesWhatARenameWouldBreak()
    {
        var settings = Load();
        Assert.Null(SettingsEditing.RenameAction(settings, "sprint", "dash"));
        var broken = SettingsEditing.BrokenByActions(settings);
        Assert.Contains("ACTION_PRESETS", broken);
        Assert.Equal(UsesSprint(), broken.Contains("INITIAL_SETUP"));
        var written = SettingsEditing.AutosaveActions(settings, _path);
        Assert.Contains("ACTIONS", written);
        Assert.Contains("ACTION_PRESETS", written);
        // The file still loads, and passes validation
        SettingsValidation.Validate(Load());
    }

    // Whether anyone's slots in the formation have sprint, so renaming it changes INITIAL_SETUP
    private static bool UsesSprint() =>
        SettingsFile.Load(TestData.SettingsPath).InitialSetup.Each()
            .Any(team => team.Value.Any(player => (player.Slots ?? player.Actions ?? []).Contains("sprint")));

    [Fact]
    public void AutosaveWaitsWhileTheSettingsArentValid()
    {
        var settings = Load();
        string name = SettingsEditing.NewAction(settings, "nothing yet", new ActionDefinition { Requires = ["flying"] });
        settings.BaseActions.Add(name);
        Assert.Throws<SettingsException>(() => SettingsValidation.Validate(settings));
        Assert.Empty(SettingsEditing.AutosaveActions(settings, _path));
        Assert.Equal(_original, File.ReadAllText(_path));
    }
}
