using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>Buttons more than one screen has.</summary>
internal static class CommonButtons
{
    /// <summary>Switches dark mode on and off.</summary>
    public static Button DarkMode(App app, Rectangle rect) => new(
        rect, () => "Dark mode: " + (app.Theme.Dark ? "On" : "Off"),
        () =>
        {
            app.Theme.Dark = !app.Theme.Dark;
            app.Settings.Changed();
        },
        active: () => app.Theme.Dark);

    /// <summary>Switches fullscreen on and off. F11 does too.</summary>
    public static Button Fullscreen(App app, Rectangle rect) => new(
        rect, () => "Fullscreen: " + (app.Settings.Fullscreen ? "On" : "Off"),
        () =>
        {
            app.ToggleFullscreen();
            app.Settings.Changed();
        },
        active: () => app.Settings.Fullscreen);
}
