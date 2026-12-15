using System.Text.Json;
using System.Text.Json.Nodes;

namespace FootballGame.Effects;

/// <summary>Saves and loads the effects' settings, in a folder of their own:
///
/// presets/NAME.json   a set of settings, saved from the panel
/// current.json        how things were left, and whether effects are on
///
/// A file that can't be read is ignored, and so are settings that don't exist any more.</summary>
public sealed class Presets(EffectsLayer layer, string folder)
{
    private const string PitchOnly = "Pitch only";
    private static readonly JsonSerializerOptions Readable = new() { WriteIndented = true };

    private string PresetFolder => Path.Combine(folder, "presets");
    private string CurrentPath => Path.Combine(folder, "current.json");
    private string PathOf(string name) => Path.Combine(PresetFolder, name + ".json");

    /// <summary>The presets there are, in alphabetical order.</summary>
    public IReadOnlyList<string> Names() =>
        !Directory.Exists(PresetFolder) ? []
        : [.. Directory.GetFiles(PresetFolder, "*.json").Select(path => Path.GetFileNameWithoutExtension(path))
                       .Order(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Why a name can't be used, or null if it can.</summary>
    public static string? Problem(string name) =>
        name.Trim() == "" ? "Type a name first"
        : name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ? "That name has a character files can't have"
        : null;

    // --- Presets ---

    /// <summary>Save the settings as they are. Replaces a preset with the same name.</summary>
    public void Save(string name) => Write(PathOf(name.Trim()), Settings());

    /// <summary>Use a preset. Anything it doesn't mention goes back to how it started. False, changing nothing, if
    /// it can't be read.</summary>
    public bool Load(string name)
    {
        if (Read(PathOf(name)) is not { } saved)
            return false;
        Use(saved);
        return true;
    }

    public void Delete(string name) => File.Delete(PathOf(name));

    // --- How things were left ---

    public void SaveCurrent()
    {
        var current = new JsonObject { ["On"] = layer.On };
        current["Effects"] = Settings();
        Write(CurrentPath, current);
    }

    public void LoadCurrent()
    {
        if (Read(CurrentPath) is not { } current)
            return;
        layer.On = Flag(current["On"]) ?? false;
        if (current["Effects"] is JsonObject effects)
            Use(effects);
    }

    // --- Files ---

    private JsonObject Settings()
    {
        var all = new JsonObject();
        foreach (var effect in layer.Effects)
        {
            var one = new JsonObject { ["On"] = effect.On };
            if (!effect.OnGround)
                one[PitchOnly] = effect.PitchOnly;
            foreach (var setting in effect.Settings)
                one[setting.Name] = setting.Value;
            all[effect.Name] = one;
        }
        return all;
    }

    private void Use(JsonObject saved)
    {
        foreach (var effect in layer.Effects)
        {
            effect.Reset();
            if (saved[effect.Name] is not JsonObject one)
            {
                effect.On = false;      // it was added after the preset was saved
                continue;
            }
            effect.On = Flag(one["On"]) ?? true;
            effect.PitchOnly = Flag(one[PitchOnly]) ?? false;
            foreach (var setting in effect.Settings)
                if (one[setting.Name] is JsonValue value && value.TryGetValue(out double number))
                    setting.Value = number;
        }
    }

    private static bool? Flag(JsonNode? node) => node is JsonValue value && value.TryGetValue(out bool flag) ? flag : null;

    private static JsonObject? Read(string path)
    {
        try
        {
            return JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static void Write(string path, JsonObject value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, value.ToJsonString(Readable) + "\n");
    }
}
