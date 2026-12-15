namespace FootballGame.Tests;

/// <summary>Finds the files the tests use.</summary>
internal static class TestData
{
    private static readonly string Project = Find();

    public static string Folder => Path.Combine(Project, "tests", "FootballGame.Tests", "Data");

    /// <summary>The tests' own settings, so editing the game's settings.json can't break them.</summary>
    public static string SettingsPath => PathOf("settings.json");

    /// <summary>The game's real art.</summary>
    public static string AssetsPath => Path.Combine(Project, "assets");

    public static string PathOf(string name) => Path.Combine(Folder, name);

    /// <summary>Tests run from a bin folder deep inside the project: look upwards.</summary>
    private static string Find()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "FootballGame.sln")))
                return folder.FullName;
        }
        throw new DirectoryNotFoundException("Can't find FootballGame.sln above the tests");
    }
}
