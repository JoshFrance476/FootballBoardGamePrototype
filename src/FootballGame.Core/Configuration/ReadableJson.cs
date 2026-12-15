using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FootballGame.Core;

/// <summary>Writes JSON laid out for reading and editing by hand: lists of plain values
/// (names, coordinates, colours) stay on one line. The same layout as readable() in
/// the Python game's export_parity.py.</summary>
internal static class ReadableJson
{
    // Keeps apostrophes and accents as they are: the default turns them into codes
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Write(JsonNode? node)
    {
        var text = new StringBuilder();
        Append(text, node, 0);
        return text.Append('\n').ToString();
    }

    private static void Append(StringBuilder text, JsonNode? node, int indent)
    {
        string inner = new(' ', 2 * (indent + 1));
        string end = "\n" + new string(' ', 2 * indent);
        switch (node)
        {
            case JsonObject { Count: 0 }:
                text.Append("{}");
                break;
            case JsonObject obj:
                string before = "{\n";
                foreach (var (key, value) in obj)
                {
                    text.Append(before).Append(inner).Append(JsonSerializer.Serialize(key, Plain)).Append(": ");
                    Append(text, value, indent + 1);
                    before = ",\n";
                }
                text.Append(end).Append('}');
                break;
            case JsonArray array when FitsOneLine(array):
                AppendOneLine(text, array);
                break;
            case JsonArray array:
                for (int i = 0; i < array.Count; i++)
                {
                    text.Append(i == 0 ? "[\n" : ",\n").Append(inner);
                    Append(text, array[i], indent + 1);
                }
                text.Append(end).Append(']');
                break;
            default:
                text.Append(node == null ? "null" : node.ToJsonString(Plain));
                break;
        }
    }

    /// <summary>A list of plain values, or a list of lists of them (some offsets).</summary>
    private static bool FitsOneLine(JsonArray array) =>
        array.All(IsPlain) || array.All(item => item is JsonArray inner && inner.All(IsPlain));

    private static bool IsPlain(JsonNode? node) => node is null or JsonValue;

    private static void AppendOneLine(StringBuilder text, JsonArray array)
    {
        text.Append('[');
        for (int i = 0; i < array.Count; i++)
        {
            if (i > 0) text.Append(", ");
            if (array[i] is JsonArray inner) AppendOneLine(text, inner);
            else Append(text, array[i], 0);
        }
        text.Append(']');
    }
}
