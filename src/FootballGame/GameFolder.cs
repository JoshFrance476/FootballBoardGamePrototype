namespace FootballGame;

/// <summary>Finds the game's files: settings.json, and the folders next to it.</summary>
internal static class GameFolder
{
    /// <summary>The folder with settings.json in: the program's own folder, or while it's being developed,
    /// the project's (the program is then in a bin folder deep inside it).</summary>
    public static string Find()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, "settings.json")))
                return folder.FullName;
        throw new Core.SettingsException($"Can't find settings.json in {AppContext.BaseDirectory}, or in any folder above it.");
    }
}
