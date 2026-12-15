using System.Text.Json.Nodes;

namespace FootballGame.Core;

// Saving the menus' edits to settings.json, telling whether there are any to save, and throwing them away:
// settings.py's save_to_config, has_unsaved_changes, revert and autosave_actions.
public static partial class SettingsEditing
{
    /// <summary>What the Actions editor changes. It saves these as soon as they change; other settings wait for
    /// the main menu's Save.</summary>
    public static readonly IReadOnlyList<string> ActionSettings = ["ACTIONS", "BASE_ACTIONS", "KEEPER_BASE_ACTIONS"];

    /// <summary>Note the current values as saved: all of Editable, or just names.</summary>
    public static void RememberSaved(Settings settings, IEnumerable<string>? names = null)
    {
        if (names == null)
        {
            settings.Saved.Clear();
            names = Editable;
        }
        foreach (string name in names)
            settings.Saved[name] = SettingsFile.ValueNode(settings, name);
    }

    private static bool IsUnsaved(Settings settings, string name) =>
        !settings.Saved.TryGetValue(name, out var saved) || !JsonNode.DeepEquals(saved, SettingsFile.ValueNode(settings, name));

    /// <summary>Has any editable setting (or just any of names) changed since the file was read or saved?</summary>
    public static bool HasUnsavedChanges(Settings settings, IEnumerable<string>? names = null) => (names ?? Editable).Any(name => IsUnsaved(settings, name));

    /// <summary>Write every edited setting (or just those in only) into the settings file, leaving the rest of
    /// it as it is. That includes anything changed by hand while the game was running, unless the same setting
    /// was edited here too: then the edit made here is kept. The previous file is kept as settings.json.bak unless backup is false. Returns the names
    /// written.
    ///
    /// Throws SettingsException if the file can't be read or written, and never writes a file that wouldn't
    /// read back as these settings.</summary>
    public static List<string> Save(Settings settings, string path, IEnumerable<string>? only = null, bool backup = true)
    {
        var chosen = (only ?? Editable).ToList();
        string text = ReadFile(path);
        var onDisk = SettingsFile.Parse(text);
        // What was edited here. A setting that only differs from the file was edited there, by hand.
        var names = chosen.Where(name => !onDisk.Source.ContainsKey(name)
                                         || IsUnsaved(settings, name)
                                         && !JsonNode.DeepEquals(SettingsFile.ValueNode(onDisk, name),
                                                                 SettingsFile.ValueNode(settings, name))).ToList();
        if (names.Count == 0)
        {
            RememberSaved(settings, only == null ? null : chosen);
            return [];
        }

        string written = SettingsFile.ToText(settings, onDisk.Source, names);
        var check = SettingsFile.Parse(written);
        foreach (string name in names)
            if (!JsonNode.DeepEquals(SettingsFile.ValueNode(check, name), SettingsFile.ValueNode(settings, name)))
                throw new SettingsException($"Writing {name} to settings.json didn't round-trip");
        CheckHandEdits(settings, onDisk, check, names);
        try
        {
            if (backup)
                File.WriteAllText(path + ".bak", text);
            File.WriteAllText(path, written);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new SettingsException($"Can't write the settings file: {error.Message}");
        }
        RememberSaved(settings, only == null ? null : chosen);
        return names;
    }

    /// <summary>Edits made here and edits made by hand can each be fine but not go together: a formation using
    /// an action that's been taken out of the file, say. Saving that would stop the game starting.</summary>
    private static void CheckHandEdits(Settings settings, Settings onDisk, Settings merged, List<string> names)
    {
        bool editedByHand = Editable.Except(names).Any(name =>
            !JsonNode.DeepEquals(SettingsFile.ValueNode(onDisk, name), SettingsFile.ValueNode(settings, name)));
        if (!editedByHand)
            return;
        try
        {
            SettingsValidation.Validate(merged);
        }
        catch (SettingsException error)
        {
            throw new SettingsException("settings.json was changed by hand, and that doesn't go with the changes made here: "
                                        + error.Message);
        }
    }

    private static string ReadFile(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new SettingsException($"Can't read the settings file: {error.Message}");
        }
    }

    /// <summary>Throw away every edit: read the settings file again, into the same settings object (so every
    /// screen sees it). Throws SettingsException, leaving the settings as they were, if the file can't be
    /// read. The caller gives players their numbers and looks again, and puts the theme's colours back.</summary>
    public static void Revert(Settings settings, string path) => SettingsFile.CopyInto(SettingsFile.Load(path), settings);

    // --- Saving the Actions editor's changes straight away ---

    /// <summary>The ActionSettings that differ from the file.</summary>
    public static List<string> UnsavedActions(Settings settings) => [.. ActionSettings.Where(name => IsUnsaved(settings, name))];

    /// <summary>Every action name a formation (INITIAL_SETUP) or ACTION_PRESETS, as saved, uses.</summary>
    private static HashSet<string> ActionNamesIn(string name, JsonNode? value)
    {
        var found = new HashSet<string>();
        void Add(JsonNode? names)
        {
            if (names is JsonArray array)
                found.UnionWith(array.Select(item => item?.GetValue<string>() ?? ""));
        }
        if (value is not JsonObject groups)
            return found;
        foreach (var (_, group) in groups)
            if (name == "ACTION_PRESETS")
                Add(group);
            else if (group is JsonArray entries)
                foreach (var entry in entries.OfType<JsonObject>())
                {
                    Add(entry["slots"]);
                    Add(entry["actions"]);
                }
        return found;
    }

    /// <summary>INITIAL_SETUP and ACTION_PRESETS, if renaming or deleting an action changed them and the file's
    /// copy names an action that's gone: they have to be saved with the actions, or the file wouldn't load.</summary>
    public static List<string> BrokenByActions(Settings settings) =>
        [.. new[] { "INITIAL_SETUP", "ACTION_PRESETS" }.Where(name =>
            IsUnsaved(settings, name)
            && ActionNamesIn(name, settings.Saved.GetValueOrDefault(name)).Any(action => !settings.Actions.ContainsKey(action)))];

    /// <summary>Save any changed ActionSettings (plus whatever BrokenByActions needs), without a .bak. Returns
    /// the names written.
    ///
    /// Waits while the settings aren't valid (a new action that doesn't do anything yet, say): written then,
    /// the file would stop the game starting. The Actions editor shows what's wrong meanwhile.</summary>
    public static List<string> AutosaveActions(Settings settings, string path)
    {
        var names = UnsavedActions(settings);
        if (names.Count == 0)
            return [];
        try
        {
            SettingsValidation.Validate(settings);
        }
        catch (SettingsException)
        {
            return [];
        }
        return Save(settings, path, [.. names, .. BrokenByActions(settings)], backup: false);
    }
}
