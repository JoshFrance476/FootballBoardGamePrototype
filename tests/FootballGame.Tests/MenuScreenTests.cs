using FootballGame.Core;
using FootballGame.Screens;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Tests;

/// <summary>The menu screens against the Python game's screenshots (reference/export/screens), made the way its
/// tools/export_screens.py made them: over a main menu, at 1920 x 1009, with Josh's settings.</summary>
[Collection("app")]
public sealed class MenuScreenTests(RunningApp running)
{
    private static readonly Point WindowSize = new(1920, 1009);

    /// <summary>Put screens on the stack over a main menu, update the top one, and compare it with a screenshot.</summary>
    /// <param name="name">The screenshot.</param>
    /// <param name="stack">The screens to show.</param>
    /// <param name="allowed">How many pixels can differ: more where bold letters touch (see CLAUDE.md, step 8).</param>
    /// <param name="ignore">Areas to leave out.</param>
    private void AssertLooksLike(string name, Func<App, Screen[]> stack, int allowed = 20, params Rectangle[] ignore) => running.With(app =>
    {
        // Josh's settings have dark mode on, but the screenshot tool never swaps its colours in
        app.Settings.DarkMode = true;
        app.Push(new MainMenu(app));
        foreach (var screen in stack(app))
            app.Push(screen);
        app.Top!.Update();
        RunningApp.AssertLooksLike(app, ReferenceData.ScreenPath(name), allowed, ignore);
    }, size: WindowSize);

    /// <summary>The replay export_screens saved: the match from the match screenshots, saved at the time in
    /// its pictures. Returns its file.</summary>
    private static string SaveReplay(App app)
    {
        var controllers = app.Settings.Controllers;
        app.Settings.Controllers = new() { Home = "human", Away = "human" };
        var screen = new GameScreen(app);
        app.Push(screen);
        MatchScreenTests.AimPass(app, screen);
        MatchScreenTests.PlayAFewSteps(screen.Game);
        app.Pop();
        // Saved while both teams are human, so its settings say so
        var record = Replay.Of(screen.Game, new() { Home = "human", Away = "human" }, now: new DateTime(2026, 12, 15, 11, 34, 25));
        app.Settings.Controllers = controllers;
        return app.Replays.Save(record);
    }

    private static ReplayScreen Viewer(App app, string path)
    {
        var viewer = new ReplayScreen(app, path, ReplayFiles.Load(path));
        viewer.Go(Math.Min(2, viewer.Record.Frames.Count - 1));
        return viewer;
    }

    [Fact]
    public void ReplaysLookLikePythons() => AssertLooksLike("18_replays", app =>
    {
        SaveReplay(app);
        return [new ReplayListScreen(app)];
    });

    [Fact]
    public void ReplayViewerLooksLikePythons() => AssertLooksLike("19_replay_viewer", app => [Viewer(app, SaveReplay(app))]);

    [Fact]
    public void ReplayTimestampsLookLikePythons() => AssertLooksLike("20_replay_timestamps", app =>
    {
        var viewer = Viewer(app, SaveReplay(app));
        return [new ReplayListScreen(app), viewer, new TimestampsScreen(app, viewer)];
    });

    [Fact]
    public void ReplaySettingsLookLikePythons() => AssertLooksLike("21_replay_settings", app =>
    {
        var viewer = Viewer(app, SaveReplay(app));
        return [new ReplayListScreen(app), viewer, new ReplaySettingsScreen(app, viewer.Record)];
    });

    // Save and Reload name settings.json instead of config.py
    [Fact]
    public void MainMenuLooksLikePythons() => AssertLooksLike("01_main_menu", _ => [], 20, new Rectangle(720, 530, 480, 135));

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

    // "config.py" in Python's hint says settings.json here
    [Fact]
    public void ActionsEditorLooksLikePythons() =>
        AssertLooksLike("06_actions_editor", app => [new ActionsScreen(app)], 40, new Rectangle(600, 30, 400, 50));

    [Fact]
    public void NewActionLooksLikePythons() => AssertLooksLike("07_new_action", app =>
    {
        var editor = new ActionsScreen(app);
        return [editor, new NewActionScreen(app, editor)];
    }, 40, new Rectangle(600, 30, 400, 50));

    [Fact]
    public void FormationLooksLikePythons() => AssertLooksLike("08_formation", app => [new FormationScreen(app)]);

    /// <summary>The first outfield player, selected, with their panel open.</summary>
    [Fact]
    public void FormationWithAPlayerSelectedLooksLikePythons() => AssertLooksLike("09_formation_player_selected", app =>
    {
        var screen = new FormationScreen(app);
        var first = SettingsEditing.AllPlayers(app.Settings).First(each => each.Player.Role != PlayerSetup.Goalkeeper);
        screen.Select(first);
        return [screen];
    });

    [Fact]
    public void CampaignTeamLooksLikePythons() => AssertLooksLike("10_campaign_team", app => [new FormationScreen(app, [Team.Home])]);

    [Fact]
    public void QuickPlayLooksLikePythons() => AssertLooksLike("02_quick_play", app => [new QuickPlayScreen(app)]);

    [Fact]
    public void CampaignLooksLikePythons() => AssertLooksLike("03_campaign", app => [new CampaignScreen(app)]);

    [Fact]
    public void SettingsLooksLikePythons() => AssertLooksLike("04_settings", app => [new SettingsScreen(app)]);

    /// <summary>All but the hint at the top, which names settings.json instead of config.py. Its three bold
    /// headings differ by a few pixels.</summary>
    [Fact]
    public void PitchAndRulesLookLikePythons() =>
        AssertLooksLike("05_pitch_and_rules", app => [new RulesScreen(app)], 40, new Rectangle(0, 100, 1920, 40));

    [Fact]
    public void RankingsLookLikePythons() => AssertLooksLike("11_rankings", app => [new RankingsScreen(app)]);

    [Fact]
    public void TeamViewLooksLikePythons() => AssertLooksLike("12_ranked_team_view", app => [new TeamViewScreen(app, 1)]);

    [Fact]
    public void RankingSettingsLookLikePythons() =>
        AssertLooksLike("22_ranking_settings", app => [new RankingsScreen(app), new RankingSettingsScreen(app)]);
}
