namespace FootballGame.Tests;

/// <summary>Finds the files the Python game exported, in reference/export.</summary>
internal static class ReferenceData
{
    public static readonly string Folder = Find();

    public static string SettingsPath => Path.Combine(Folder, "settings.json");

    /// <summary>The Python game itself.</summary>
    public static string PythonPath => Path.Combine(Folder, "..", "python");

    /// <summary>The game's art, which the Python game's is a copy of.</summary>
    public static string AssetsPath => Path.Combine(Folder, "..", "..", "assets");

    /// <summary>The Python game's screenshots.</summary>
    public static string ScreenPath(string name) => Path.Combine(Folder, "screens", name + ".png");

    public static string ParityPath(string name) => Path.Combine(Folder, "parity", name + ".json");

    /// <summary>Results recorded from the Python game for these tests, where the export has none.</summary>
    public static string TestDataPath(string name) =>
        Path.Combine(Folder, "..", "..", "tests", "FootballGame.Tests", "Data", name + ".json");

    /// <summary>Tests run from a bin folder deep inside the project: look upwards.</summary>
    private static string Find()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            string export = Path.Combine(folder.FullName, "reference", "export");
            if (Directory.Exists(export))
                return export;
        }
        throw new DirectoryNotFoundException("Can't find reference/export above the tests");
    }
}
