using System.Globalization;
using FootballGame.Core;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>Who plays, how long a match lasts, the computer's thinking time and the pitch grid
/// (menu.MatchScreen).</summary>
public sealed class SettingsScreen : Screen
{
    public SettingsScreen(App app) : base(app)
    {
        const int x = 140, w = 520, h = 36;
        int row = 84;
        Rectangle Next()
        {
            var rect = new Rectangle(x, row, w, h);
            row += 42;
            return rect;
        }

        // Python's controller choice doesn't call settings.changed(): nothing is cached from it
        Choice<string> Controller(Team team) => new(
            Next(), $"{Settings.TeamNames[team]} played by", [("human", "Human"), ("ai", "Computer")],
            () => Settings.Controllers[team], value => Settings.Controllers[team] = value);

        Stepper ActionsPerTurn(Team team) => new(
            Next(), $"{Settings.TeamNames[team]} actions per turn", () => Settings.ActionsPerTurn[team],
            value => Change(() => Settings.ActionsPerTurn[team] = (int)value), 1, 0, 9);

        Widgets.AddRange([
            Controller(Team.Home),
            Controller(Team.Away),
            ActionsPerTurn(Team.Home),
            ActionsPerTurn(Team.Away),
            new Stepper(Next(), "Action slots per player", () => Settings.ActionSlots,
                        value => SettingsEditing.SetActionSlots(Settings, (int)value), 1, 0, 12),
            new Stepper(Next(), "Turns per team", () => Settings.TurnsPerTeam,
                        value => Change(() => Settings.TurnsPerTeam = (int)value), 1, 0, 99,
                        value => value == 0 ? "No limit" : Show(value)),
            new Choice<string>(Next(), "Computer player", [("planner", "Planner"), ("mcts", "MCTS")],
                               () => Settings.AiEngine, value => Change(() => Settings.AiEngine = value)),
            new Stepper(Next(), "Planner thinking time per turn", () => Settings.AiPlanSeconds,
                        value => Change(() => Settings.AiPlanSeconds = value), 0.5, 0.5, 30.0, Seconds,
                        () => Settings.AiEngine == "planner"),
            new Stepper(Next(), "MCTS thinking time per move", () => Settings.AiThinkSeconds,
                        value => Change(() => Settings.AiThinkSeconds = value), 0.2, 0.2, 10.0, Seconds,
                        () => Settings.AiEngine == "mcts"),
            new Stepper(Next(), "Pause to show each computer move", () => Settings.AiMoveDelay,
                        value => Change(() => Settings.AiMoveDelay = value), 0.1, 0.0, 3.0, Seconds),
            new Choice<bool>(Next(), "Pitch grid", [(true, "Show"), (false, "Hide")],
                             () => Settings.ShowGrid, value => Change(() => Settings.ShowGrid = value)),
            new Button(BackRect, "Back", Back),
        ]);
    }

    protected override string Title => "Settings";

    /// <summary>Make an edit, then drop whatever was worked out from the old settings.</summary>
    private void Change(Action edit)
    {
        edit();
        Settings.Changed();
    }

    /// <summary>A number as Python's str() shows it.</summary>
    internal static string Show(double value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Python's f"{v:g} s": no trailing zeros.</summary>
    internal static string Seconds(double value) => value.ToString("0.#####", CultureInfo.InvariantCulture) + " s";
}
