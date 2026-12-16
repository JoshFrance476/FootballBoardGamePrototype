using System.Text.Json;

namespace FootballGame.Core;

// The Actions editor's edits: settings.py's action edits.
public static partial class SettingsEditing
{
    /// <summary>Every list of action names: the base lists, the presets, and every player's slots (or old-style
    /// actions list). A list shared by more than one of them is only in it once.</summary>
    private static List<List<string>> NameLists(Settings settings)
    {
        List<List<string>> lists = [settings.BaseActions, settings.KeeperBaseActions, .. settings.ActionPresets.Values];
        foreach (var (_, player) in AllPlayers(settings))
            foreach (var names in new[] { player.Slots, player.Actions })
                if (names != null && !lists.Any(existing => ReferenceEquals(existing, names)))
                    lists.Add(names);
        return lists;
    }

    /// <summary>The name, or the name followed by 2, 3..., whichever isn't an action yet.</summary>
    public static string UnusedActionName(Settings settings, string name = "new action")
    {
        string found = name;
        for (int n = 2; settings.Actions.ContainsKey(found); n++)
            found = $"{name} {n}";
        return found;
    }

    /// <summary>Why a name can't be a new action's name, or null.</summary>
    public static string? ActionNameError(Settings settings, string name)
    {
        if (name.Trim() == "")
            return "A name can't be empty";
        if (settings.Actions.ContainsKey(name.Trim()))
            return $"There's already an action called {PythonText.Repr(name.Trim())}";
        return null;
    }

    /// <summary>Add an action (empty unless one is given), costing 0 unless it says, and return its name: an unused "new action N" unless
    /// a name is given.</summary>
    public static string NewAction(Settings settings, string? name = null, ActionDefinition? action = null)
    {
        name = string.IsNullOrEmpty(name) ? UnusedActionName(settings) : name.Trim();
        var added = action == null ? new() : Copied(action);
        added.Cost ??= 0;       // so it's in the file to edit by hand
        settings.Actions[name] = added;
        settings.Changed();
        return name;
    }

    /// <summary>A copy of an action that shares nothing with it.</summary>
    public static ActionDefinition Copied(ActionDefinition action) =>
        JsonSerializer.Deserialize<ActionDefinition>(JsonSerializer.Serialize(action, SettingsFile.JsonOptions),
                                                     SettingsFile.JsonOptions)!;

    /// <summary>Copy an action, destinations and all, as "name copy" (or copy 2...), placed right after it.
    /// Returns the new name.</summary>
    public static string DuplicateAction(Settings settings, string name)
    {
        string copy = UnusedActionName(settings, $"{name} copy");
        var copied = Copied(settings.Actions[name]);
        var actions = new OrderedDictionary<string, ActionDefinition>();
        foreach (var (key, value) in settings.Actions)
        {
            actions[key] = value;
            if (key == name)
                actions[copy] = copied;
        }
        settings.Actions = actions;
        settings.Changed();
        return copy;
    }

    /// <summary>Rename an action everywhere it's used. Returns an error message or null.</summary>
    public static string? RenameAction(Settings settings, string old, string name)
    {
        name = name.Trim();
        if (name == "")
            return "A name can't be empty";
        if (name != old && settings.Actions.ContainsKey(name))
            return $"There's already an action called {PythonText.Repr(name)}";
        var actions = new OrderedDictionary<string, ActionDefinition>();
        foreach (var (key, value) in settings.Actions)
            actions[key == old ? name : key] = value;
        settings.Actions = actions;
        foreach (var names in NameLists(settings))
            for (int i = 0; i < names.Count; i++)
                if (names[i] == old)
                    names[i] = name;
        settings.Changed();
        return null;
    }

    public static void DeleteAction(Settings settings, string name)
    {
        settings.Actions.Remove(name);
        foreach (var names in NameLists(settings))
            names.RemoveAll(each => each == name);
        settings.Changed();
    }

    /// <summary>An action's "self" or "ball" offsets as a list (empty for none or "with_player").</summary>
    public static List<Hex> OffsetsOf(Offsets? offsets) => offsets is { WithPlayer: false } ? [.. offsets.List] : [];

    /// <summary>Store offsets the way settings.json has them: a single offset on its own, several as a list. No
    /// "self" offsets takes the key away; no "ball" offsets leaves an empty list (the action can't be used until
    /// it has some).</summary>
    public static void SetOffsets(Settings settings, ActionDefinition action, string key, List<Hex> offsets)
    {
        Offsets? value = offsets.Count == 1 ? Offsets.Single(offsets[0])
            : offsets.Count > 0 || key == "ball" ? Offsets.Choice(offsets) : null;
        if (key == "self")
            action.Self = value;
        else
            action.Ball = value;
        settings.Changed();
    }
}
