using FootballGame.Core;
using FootballGame.Screens;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Tests;

/// <summary>The menu screens, in a hidden window.</summary>
[Collection("app")]
public sealed class MenuScreenTests(RunningApp running)
{
    /// <summary>Save writes the edits to the app's settings file, and Reload throws them away.</summary>
    [Fact]
    public void SaveAndReloadWorkFromTheMainMenu() => running.With(app =>
    {
        app.Settings.DarkMode = SettingsFile.Load(app.SettingsPath).DarkMode;     // the tests turn it off
        var menu = new MainMenu(app);
        app.Push(menu);
        menu.Update();
        // The middles of the Save and Reload buttons, in layout units (rows 6 and 7)
        Point save = new(400, 84 + 6 * 39 + 17), reload = new(400, 84 + 7 * 39 + 17);
        string before = File.ReadAllText(app.SettingsPath);
        Click(menu, save);          // nothing to save: greyed out
        Assert.Equal(before, File.ReadAllText(app.SettingsPath));

        app.Settings.TurnsPerTeam = 21;
        Click(menu, save);
        Assert.Equal(21, SettingsFile.Load(app.SettingsPath).TurnsPerTeam);
        Assert.Equal(before, File.ReadAllText(app.SettingsPath + ".bak"));
        Assert.False(SettingsEditing.HasUnsavedChanges(app.Settings));

        app.Settings.TurnsPerTeam = 30;
        Click(menu, reload);
        Assert.Equal(30, app.Settings.TurnsPerTeam);        // the first click only asks
        Click(menu, reload);
        Assert.Equal(21, app.Settings.TurnsPerTeam);
        Assert.False(SettingsEditing.HasUnsavedChanges(app.Settings));
    });

    private static void Click(Screen screen, Point at)
    {
        screen.Handle(new(InputKind.MouseDown, at, 1));
        screen.Handle(new(InputKind.MouseUp, at, 1));
    }
}
