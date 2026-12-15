using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FootballGame.Core;

/// <summary>A value in the file that isn't what the setting needs. The message follows
/// the setting's name: "must be ...".</summary>
internal sealed class SettingValueException(string message) : JsonException(message);

/// <summary>Reads and writes [q, r].</summary>
internal sealed class HexConverter : JsonConverter<Hex>
{
    public override Hex Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        TryRead(JsonElement.ParseValue(ref reader)) ?? throw new SettingValueException("must be a coordinate like [3, 3]");

    public override void Write(Utf8JsonWriter writer, Hex value, JsonSerializerOptions options) =>
        Write(writer, value);

    /// <summary>The element as [q, r], or null if it's anything else.</summary>
    public static Hex? TryRead(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() != 2)
            return null;
        return TryInt(element[0], out int q) && TryInt(element[1], out int r) ? new Hex(q, r) : null;
    }

    public static void Write(Utf8JsonWriter writer, Hex value)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.Q);
        writer.WriteNumberValue(value.R);
        writer.WriteEndArray();
    }

    private static bool TryInt(JsonElement element, out int value)
    {
        value = 0;
        return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value);
    }
}

/// <summary>Reads and writes [x, y].</summary>
internal sealed class PairConverter : JsonConverter<Pair>
{
    public override Pair Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        HexConverter.TryRead(JsonElement.ParseValue(ref reader)) is { } pair
            ? new Pair(pair.Q, pair.R)
            : throw new SettingValueException("must be two whole numbers like [120, 44]");

    public override void Write(Utf8JsonWriter writer, Pair value, JsonSerializerOptions options) =>
        HexConverter.Write(writer, new Hex(value.X, value.Y));
}

/// <summary>Reads and writes [r, g, b] or [r, g, b, alpha].</summary>
internal sealed class ColourConverter : JsonConverter<Colour>
{
    public override Colour Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var element = JsonElement.ParseValue(ref reader);
        var values = new List<byte>();
        if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray())
                if (item.ValueKind == JsonValueKind.Number && item.TryGetByte(out byte value))
                    values.Add(value);
        if (values.Count is not (3 or 4) || values.Count != element.GetArrayLength())
            throw new SettingValueException("must be [r, g, b] or [r, g, b, alpha] with values 0-255");
        return new Colour(values[0], values[1], values[2], values.Count == 4 ? values[3] : null);
    }

    public override void Write(Utf8JsonWriter writer, Colour value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.R);
        writer.WriteNumberValue(value.G);
        writer.WriteNumberValue(value.B);
        if (value.Alpha is { } alpha)
            writer.WriteNumberValue(alpha);
        writer.WriteEndArray();
    }
}

/// <summary>Reads and writes an action's "self" or "ball", keeping the difference
/// between one offset and a list with one offset in it.</summary>
internal sealed class OffsetsConverter : JsonConverter<Offsets>
{
    public override Offsets Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var element = JsonElement.ParseValue(ref reader);
        if (element.ValueKind == JsonValueKind.String && element.GetString() == Offsets.WithPlayerText)
            return Offsets.CarriedBall;
        if (HexConverter.TryRead(element) is { } single)
            return Offsets.Single(single);
        if (element.ValueKind == JsonValueKind.Array)
        {
            var offsets = element.EnumerateArray().Select(HexConverter.TryRead).ToList();
            if (offsets.All(o => o != null))
                return Offsets.Choice(offsets.Select(o => o!.Value));
        }
        throw new SettingValueException("must be an offset like [1, 0] or a list of them like [[1, 0], [0, 1]] " +
                                        "(\"ball\" can also be \"with_player\")");
    }

    public override void Write(Utf8JsonWriter writer, Offsets value, JsonSerializerOptions options)
    {
        if (value.WithPlayer)
            writer.WriteStringValue(Offsets.WithPlayerText);
        else if (!value.IsChoice)
            HexConverter.Write(writer, value.List[0]);
        else
        {
            writer.WriteStartArray();
            foreach (var offset in value.List)
                HexConverter.Write(writer, offset);
            writer.WriteEndArray();
        }
    }
}

/// <summary>Writes whole numbers as 1.0, like Python does. C# would write 1, and the
/// Python game and the file's reader can tell a number that can have decimals.</summary>
internal sealed class DecimalConverter : JsonConverter<double>
{
    public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Number ? reader.GetDouble() : throw new SettingValueException("must be a number");

    public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
    {
        string text = value.ToString("R", CultureInfo.InvariantCulture);
        writer.WriteRawValue(text.Contains('.') || text.Contains('E') ? text : text + ".0");
    }
}

/// <summary>SPRITE_SCALE: "auto" (null in code) or a whole number, 1 or more.</summary>
internal sealed class AutoScaleConverter : JsonConverter<int?>
{
    public override bool HandleNull => true;

    public override int? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var element = JsonElement.ParseValue(ref reader);
        if (element.ValueKind == JsonValueKind.String && element.GetString() == "auto")
            return null;
        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int scale) && scale >= 1)
            return scale;
        throw new SettingValueException("must be \"auto\" or a whole number, 1 or more");
    }

    public override void Write(Utf8JsonWriter writer, int? value, JsonSerializerOptions options)
    {
        if (value is { } scale) writer.WriteNumberValue(scale);
        else writer.WriteStringValue("auto");
    }
}
