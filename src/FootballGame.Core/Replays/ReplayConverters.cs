using System.Text.Json;
using System.Text.Json.Serialization;

namespace FootballGame.Core;

// Replays are laid out the way the Python game saves them, so each game can read the other's.

/// <summary>A value for each team, saved as {"0": ..., "1": ...}. Missing ones are left as null or 0.</summary>
internal sealed class ReplayTeamsConverter<T> : JsonConverter<PerTeam<T>>
{
    public override PerTeam<T> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var values = JsonSerializer.Deserialize<Dictionary<string, T>>(ref reader, options)!;
        return new() { Home = values.GetValueOrDefault("0")!, Away = values.GetValueOrDefault("1")! };
    }

    public override void Write(Utf8JsonWriter writer, PerTeam<T> value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var (team, item) in value.Each())
            if (item != null)
            {
                writer.WritePropertyName(team == Team.Home ? "0" : "1");
                JsonSerializer.Serialize(writer, item, options);
            }
        writer.WriteEndObject();
    }
}

/// <summary>{"0": 2, "1": 1}</summary>
internal sealed class ReplayScoreConverter : JsonConverter<Score>
{
    public override Score Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var goals = JsonSerializer.Deserialize<PerTeam<int>>(ref reader, options)!;
        return new(goals.Home, goals.Away);
    }

    public override void Write(Utf8JsonWriter writer, Score value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, new PerTeam<int> { Home = value.Home, Away = value.Away }, options);
}

/// <summary>[q, r, team, facing, role, 0, number]. The 0 is where shields used to be. Replays from before
/// shirt numbers stop there.</summary>
internal sealed class ReplayPlayerConverter : JsonConverter<ReplayPlayer>
{
    public override ReplayPlayer Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var item = JsonElement.ParseValue(ref reader);
        if (item.ValueKind != JsonValueKind.Array || item.GetArrayLength() < 5)
            throw new JsonException("a player must be [q, r, team, facing, role, 0, number]");
        int? number = item.GetArrayLength() > 6 && item[6].ValueKind == JsonValueKind.Number ? item[6].GetInt32() : null;
        return new(new(item[0].GetInt32(), item[1].GetInt32()), (Team)item[2].GetInt32(), item[3].GetInt32(),
                   item[4].GetString()!, number);
    }

    public override void Write(Utf8JsonWriter writer, ReplayPlayer value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.At.Q);
        writer.WriteNumberValue(value.At.R);
        writer.WriteNumberValue((int)value.Team);
        writer.WriteNumberValue(value.Facing);
        writer.WriteStringValue(value.Role);
        writer.WriteNumberValue(0);
        if (value.Number is { } number)
            writer.WriteNumberValue(number);
        writer.WriteEndArray();
    }
}

/// <summary>[team, number, {"base": ..., "head": ..., ...}]</summary>
internal sealed class ReplayLookConverter : JsonConverter<ReplayLook>
{
    public override ReplayLook Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var item = JsonElement.ParseValue(ref reader);
        if (item.ValueKind != JsonValueKind.Array || item.GetArrayLength() != 3)
            throw new JsonException("a look must be [team, number, parts]");
        return new((Team)item[0].GetInt32(), item[1].GetInt32(), item[2].Deserialize<PlayerLook>(options)!);
    }

    public override void Write(Utf8JsonWriter writer, ReplayLook value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue((int)value.Team);
        writer.WriteNumberValue(value.Number);
        JsonSerializer.Serialize(writer, value.Look, options);
        writer.WriteEndArray();
    }
}

/// <summary>{"action": "end turn"}, or {"action": ..., "from": [q, r], "to": [q, r]}</summary>
internal sealed class ReplayMoveConverter : JsonConverter<ReplayMove>
{
    public override ReplayMove Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var item = JsonElement.ParseValue(ref reader);
        Hex? Tile(string name) =>
            item.TryGetProperty(name, out var coord) && coord.ValueKind != JsonValueKind.Null ? coord.Deserialize<Hex>(options) : null;
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("action", out var action)
            || action.ValueKind != JsonValueKind.String)
            throw new JsonException("a move must be {\"action\": ...}");
        return new(action.GetString()!, Tile("from"), Tile("to"));
    }

    public override void Write(Utf8JsonWriter writer, ReplayMove value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("action", value.Action);
        if (value.From is { } from)
        {
            writer.WritePropertyName("from");
            JsonSerializer.Serialize(writer, from, options);
            writer.WritePropertyName("to");
            JsonSerializer.Serialize(writer, value.To, options);
        }
        writer.WriteEndObject();
    }
}
