using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FootballGame.Core;

/// <summary>Settings as text for the Replay settings screen. It's written the way the Python game writes
/// it (Python's pprint, 76 characters wide), so replays from both games look the same there.</summary>
internal static class SettingsText
{
    private const int Width = 76;

    /// <summary>The settings the menus edit, each with its value as text.</summary>
    public static OrderedDictionary<string, string> Editable(Settings settings)
    {
        var values = JsonNode.Parse(SettingsFile.ToText(settings))!;
        var texts = new OrderedDictionary<string, string>();
        foreach (string name in SettingsEditing.Editable)
        {
            var text = new StringBuilder();
            Append(text, values[name], 0, 0);
            texts[name] = text.ToString();
        }
        return texts;
    }

    /// <summary>Write a value: on one line if it fits, otherwise with each item on its own line.</summary>
    /// <param name="text">Where to write it.</param>
    /// <param name="value">The value.</param>
    /// <param name="indent">How far along the line it starts.</param>
    /// <param name="after">How many characters follow it on its last line.</param>
    private static void Append(StringBuilder text, JsonNode? value, int indent, int after)
    {
        string line = OneLine(value);
        if (line.Length <= Width - indent - after || value is not (JsonObject or JsonArray))
        {
            text.Append(line);
            return;
        }
        string newLine = ",\n" + new string(' ', indent + 1);
        if (value is JsonObject obj)
        {
            text.Append('{');
            for (int i = 0; i < obj.Count; i++)
            {
                string key = Key(obj.GetAt(i).Key) + ": ";
                text.Append(i > 0 ? newLine : "").Append(key);
                Append(text, obj.GetAt(i).Value, indent + 1 + key.Length, i == obj.Count - 1 ? after + 1 : 1);
            }
            text.Append('}');
        }
        else if (value is JsonArray array)
        {
            var (open, close) = Brackets(array);
            text.Append(open);
            for (int i = 0; i < array.Count; i++)
            {
                text.Append(i > 0 ? newLine : "");
                Append(text, array[i], indent + 1, i == array.Count - 1 ? after + close.Length : 1);
            }
            text.Append(close);
        }
    }

    private static string OneLine(JsonNode? value)
    {
        switch (value)
        {
            case null:
                return "None";
            case JsonObject obj:
                return "{" + string.Join(", ", obj.Select(item => $"{Key(item.Key)}: {OneLine(item.Value)}")) + "}";
            case JsonArray array:
                var (open, close) = Brackets(array);
                return open + string.Join(", ", array.Select(OneLine)) + close;
            default:
                return value.GetValueKind() switch
                {
                    JsonValueKind.True => "True",
                    JsonValueKind.False => "False",
                    JsonValueKind.String => Quoted(value.GetValue<string>()),
                    _ => value.ToJsonString(),
                };
        }
    }

    /// <summary>Coordinates and offsets are tuples in Python, and everything else is a list.</summary>
    private static (string Open, string Close) Brackets(JsonArray array) =>
        array.Count == 2 && array.All(item => item?.GetValueKind() == JsonValueKind.Number) ? ("(", ")") : ("[", "]");

    /// <summary>Teams and distances are numbers in Python.</summary>
    private static string Key(string key) => key switch
    {
        "home" => "0",
        "away" => "1",
        _ => int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out _) ? key : Quoted(key),
    };

    private static string Quoted(string text)
    {
        char quote = text.Contains('\'') && !text.Contains('"') ? '"' : '\'';
        return quote + text.Replace("\\", @"\\").Replace($"{quote}", $"\\{quote}") + quote;
    }
}
