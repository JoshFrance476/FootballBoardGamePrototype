namespace FootballGame.Core;

/// <summary>Text as the Python game writes it, for messages that must read the same.</summary>
public static class PythonText
{
    /// <summary>A string as Python's repr() shows it, as in f"{name!r}": in single quotes, or double quotes if
    /// it has a single quote and no double one, with backslashes and that quote escaped.</summary>
    public static string Repr(string text)
    {
        char quote = text.Contains('\'') && !text.Contains('"') ? '"' : '\'';
        string escaped = text.Replace("\\", @"\\").Replace("\n", @"\n").Replace("\r", @"\r").Replace("\t", @"\t")
                             .Replace($"{quote}", $"\\{quote}");
        return quote + escaped + quote;
    }
}
