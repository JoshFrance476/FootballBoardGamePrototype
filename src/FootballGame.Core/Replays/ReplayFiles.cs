using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FootballGame.Core;

/// <summary>The replay folder: one JSON file per match, which the Python game can read too.</summary>
public sealed class ReplayFiles(string folder)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        IgnoreReadOnlyProperties = true,        // text worked out from the rest, like Headline
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters =
        {
            new HexConverter(), new ReplayTeamsConverter<string>(), new ReplayTeamsConverter<int>(), new ReplayScoreConverter(),
            new ReplayPlayerConverter(), new ReplayLookConverter(), new ReplayMoveConverter(),
        },
    };

    public string Folder { get; } = folder;

    /// <summary>Write a replay to a new file in the folder. Returns its path.</summary>
    public string Save(Replay replay)
    {
        Directory.CreateDirectory(Folder);
        string stamp = (replay.Saved ?? "").Replace(":", "").Replace("-", "");
        string path = Path.Combine(Folder, $"match_{stamp}.json");
        for (int n = 2; File.Exists(path); n++)
            path = Path.Combine(Folder, $"match_{stamp}_{n}.json");
        Write(path, replay);
        return path;
    }

    /// <summary>Write a replay to a file, for example after adding a timestamp. The old file is only
    /// replaced once the new one is complete.</summary>
    public static void Write(string path, Replay replay)
    {
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, ToText(replay));
        File.Move(temporary, path, overwrite: true);
    }

    /// <summary>Read a replay. Throws JsonException or IOException if it can't be read.</summary>
    public static Replay Load(string path) => Parse(File.ReadAllText(path));

    public static void Delete(string path) => File.Delete(path);

    /// <summary>Every readable replay in the folder, newest first. Files that aren't replays are skipped.</summary>
    public List<(string Path, Replay Replay)> List()
    {
        var found = new List<(string Path, Replay Replay)>();
        if (!Directory.Exists(Folder))
            return found;
        foreach (string path in Directory.GetFiles(Folder, "*.json").Order(StringComparer.Ordinal))
            try
            {
                found.Add((path, Load(path)));
            }
            catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
            {
            }
        return [.. found.OrderByDescending(item => item.Replay.Saved ?? "", StringComparer.Ordinal)];
    }

    internal static string ToText(Replay replay) => JsonSerializer.Serialize(replay, Options);

    internal static Replay Parse(string json)
    {
        var replay = JsonSerializer.Deserialize<Replay>(json, Options);
        return replay is { Frames.Count: > 0 } ? replay : throw new JsonException("The replay has no frames");
    }
}
