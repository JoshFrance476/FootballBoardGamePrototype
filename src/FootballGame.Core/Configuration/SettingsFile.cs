using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace FootballGame.Core;

/// <summary>Reads settings.json into <see cref="Settings"/> and turns them back into text.
///
/// The text keeps whatever hasn't changed exactly as it was in the file: the order of
/// the settings, how numbers were written, and settings this game doesn't know.</summary>
public static class SettingsFile
{
    /// <summary>Every setting: its name in the file, and the property that holds it.</summary>
    private static readonly SortedDictionary<string, PropertyInfo> Properties = new(
        typeof(Settings).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .ToDictionary(p => JsonNamingPolicy.SnakeCaseUpper.ConvertName(p.Name)),
        StringComparer.Ordinal);

    /// <summary>How settings are read and written, for copying parts of them.</summary>
    internal static JsonSerializerOptions JsonOptions => Options;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,   // only the keys that were there
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,   // a misspelt key is a mistake
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters =
        {
            new HexConverter(), new PairConverter(), new ColourConverter(), new OffsetsConverter(),
            new DecimalConverter(),
        },
    };

    /// <summary>The names of all the settings, in alphabetical order.</summary>
    public static IReadOnlyCollection<string> Names => Properties.Keys;

    /// <summary>Is there a setting with this name that holds a colour?</summary>
    internal static bool IsColour(string name) =>
        Properties.TryGetValue(name, out var property) && property.PropertyType == typeof(Colour);

    /// <summary>A colour setting by its name in the file, like "BUTTON_COLOUR".</summary>
    public static Colour GetColour(Settings settings, string name) => (Colour)Properties[name].GetValue(settings)!;

    public static void SetColour(Settings settings, string name, Colour value) => Properties[name].SetValue(settings, value);

    // --- Reading ---

    /// <summary>Read a settings file. Throws SettingsException, saying what's wrong, if it
    /// can't be read. Call <see cref="SettingsValidation.Validate"/> to check the values
    /// make sense together.</summary>
    public static Settings Load(string path)
    {
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new SettingsException($"Can't read the settings file: {error.Message}");
        }
        return Parse(text);
    }

    /// <summary>Read settings from the text of a settings file.</summary>
    public static Settings Parse(string json)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions
            {
                AllowTrailingCommas = true,         // easy to leave behind when editing by hand
                AllowDuplicateProperties = false,   // one of the two would be ignored
            });
        }
        catch (JsonException error)
        {
            string line = error.LineNumber is { } n ? $" (line {n + 1})" : "";
            throw new SettingsException($"settings.json isn't valid JSON{line}: {WithoutPosition(error.Message)}");
        }
        if (root is not JsonObject source)
            throw new SettingsException("settings.json must hold settings between { and }");

        var settings = new Settings { Source = source };
        var missing = new List<string>();
        foreach (var (name, property) in Properties)
        {
            if (source.TryGetPropertyValue(name, out var node))
                property.SetValue(settings, ReadValue(name, property, node));
            else
                missing.Add(name);
        }
        // After the rest, because some defaults depend on ACTIONS
        var required = missing.Where(name => !SettingsDefaults.Has(name)).ToList();
        if (required.Count > 0)
            throw new SettingsException($"settings.json is missing {string.Join(", ", required)}");
        foreach (string name in missing)
            SettingsDefaults.Apply(settings, name);
        SettingsEditing.RememberSaved(settings);    // as it is in the file: nothing to save yet
        return settings;
    }

    private static object? ReadValue(string name, PropertyInfo property, JsonNode? node)
    {
        var type = property.PropertyType;
        var converter = property.GetCustomAttribute<JsonConverterAttribute>();
        if (node == null && converter == null && Nullable.GetUnderlyingType(type) != null)
            return null;
        if (FindNull(node) is { } empty)
            throw new SettingsException($"{name}{empty} is null: give it a value, or take it out");
        try
        {
            return node.Deserialize(type, OptionsFor(converter));
        }
        catch (JsonException error)
        {
            string path = error.Path is null or "$" ? "" : error.Path[1..];
            string problem = error is SettingValueException ? error.Message
                : path == "" ? $"must be {Describe(type)}"
                : $"isn't right: {WithoutPosition(error.Message)}";
            throw new SettingsException($"{name}{path} {problem}");
        }
    }

    /// <summary>Where the first null is ("" for the value itself), or null if there isn't one.</summary>
    private static string? FindNull(JsonNode? node) => node switch
    {
        null => "",
        JsonObject obj => obj.Select(item => FindNull(item.Value) is { } rest ? $".{item.Key}{rest}" : null)
                             .FirstOrDefault(found => found != null),
        JsonArray array => array.Select((item, i) => FindNull(item) is { } rest ? $"[{i}]{rest}" : null)
                                .FirstOrDefault(found => found != null),
        _ => null,
    };

    private static JsonSerializerOptions OptionsFor(JsonConverterAttribute? converter)
    {
        if (converter == null)
            return Options;
        var options = new JsonSerializerOptions(Options);
        options.Converters.Add((JsonConverter)Activator.CreateInstance(converter.ConverterType!)!);
        return options;
    }

    /// <summary>What a setting of this type looks like in the file, for error messages.</summary>
    private static string Describe(Type type)
    {
        type = Nullable.GetUnderlyingType(type) is { } inner ? inner : type;
        if (type == typeof(bool)) return "true or false";
        if (type == typeof(int)) return "a whole number";
        if (type == typeof(double)) return "a number";
        if (type == typeof(string)) return "text in quotes";
        if (type == typeof(List<string>)) return "a list of names like [\"pass\", \"turn\"]";
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(PerTeam<>))
            return "like {\"home\": ..., \"away\": ...}, with a value for both teams";
        return "a group of named values like {\"name\": ...}";
    }

    /// <summary>A JSON error message without the technical position on the end.</summary>
    private static string WithoutPosition(string message)
    {
        foreach (string marker in new[] { " Path: ", " LineNumber: " })
            if (message.IndexOf(marker, StringComparison.Ordinal) is var at and >= 0)
                message = message[..at];
        return message;
    }

    /// <summary>Put every setting of from into to (both the values and what the file held), so whatever
    /// holds the settings object sees the new values.</summary>
    internal static void CopyInto(Settings from, Settings to)
    {
        foreach (var property in Properties.Values)
            property.SetValue(to, property.GetValue(from));
        to.Source = from.Source;
        to.Saved = from.Saved;
        to.Changed();
    }

    // --- Writing ---

    /// <summary>The settings as the text of a settings file.</summary>
    public static string ToText(Settings settings) => ToText(settings, settings.Source, Properties.Keys);

    /// <summary>A file's settings (source) with just some of them (names) set to these settings' values.
    /// Everything else is left as the file has it.</summary>
    internal static string ToText(Settings settings, JsonObject source, IEnumerable<string> names)
    {
        var writing = names.ToHashSet();
        var result = new JsonObject();
        foreach (var (name, original) in source)
            result[name] = writing.Contains(name) && Properties.ContainsKey(name)
                ? Merge(original, ValueNode(settings, name), keyOrderMatters: true)
                : original?.DeepClone();   // not being written, or not one of ours: leave it alone

        // Settings the file didn't have go in alphabetically, like the rest
        foreach (string name in Properties.Keys.Where(name => writing.Contains(name) && !source.ContainsKey(name)))
        {
            int at = 0;
            while (at < result.Count && string.CompareOrdinal(result.GetAt(at).Key, name) < 0)
                at++;
            result.Insert(at, name, ValueNode(settings, name));
        }
        return ReadableJson.Write(result);
    }

    /// <summary>A setting's value as JSON, by its name in the file.</summary>
    internal static JsonNode? ValueNode(Settings settings, string name)
    {
        var property = Properties[name];
        var options = OptionsFor(property.GetCustomAttribute<JsonConverterAttribute>());
        return JsonSerializer.SerializeToNode(property.GetValue(settings), property.PropertyType, options);
    }

    /// <summary>The new value, with every part of it that hasn't changed written the way it
    /// was. keyOrderMatters: the keys are a list someone put in order (ACTIONS), so a
    /// different order is a change.</summary>
    private static JsonNode? Merge(JsonNode? original, JsonNode? value, bool keyOrderMatters = false)
    {
        bool sameOrder = !keyOrderMatters || original is not JsonObject a || value is not JsonObject b
                         || a.Select(item => item.Key).SequenceEqual(b.Select(item => item.Key));
        if (sameOrder && JsonNode.DeepEquals(original, value))
            return original?.DeepClone();

        if (original is JsonObject oldObject && value is JsonObject newObject)
        {
            var merged = new JsonObject();
            foreach (var (key, item) in newObject)
                merged[key] = oldObject.TryGetPropertyValue(key, out var old) ? Merge(old, item) : item?.DeepClone();
            return merged;
        }
        // A number written without a decimal point (RANKING_MIN_WIN: 10) stays that way if it can
        if (original is JsonValue && value is JsonValue && value.GetValueKind() == JsonValueKind.Number
            && original.GetValueKind() == JsonValueKind.Number
            && !original.ToJsonString().Contains('.') && value.ToJsonString() is var text && text.EndsWith(".0"))
            return JsonNode.Parse(text[..^2]);
        return value?.DeepClone();
    }
}
