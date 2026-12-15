using FootballGame;
using FootballGame.Core;

try
{
    string folder = GameFolder.Find();
    var settings = SettingsFile.Load(Path.Combine(folder, "settings.json"));
    SettingsValidation.Validate(settings);      // fail early, with a clear message, if the file is wrong
    using var app = new App(folder, settings);
    app.Run();
}
catch (SettingsException error)
{
    Sdl.ShowError("Football Board Game can't start", error.Message);
}
