using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>The pitch size, tackles, passes, action points, keeper saves and shots (menu.RulesScreen).</summary>
public sealed class RulesScreen : Screen
{
    private const int MaxShotDistance = 5;

    /// <summary>For Settings.FreeRepositionChoices, in order.</summary>
    private static readonly string[] FreeRepositionNames = ["Both", "Has ball", "No ball", "None"];

    public RulesScreen(App app) : base(app) => Build();

    protected override string Title => "Pitch and rules";

    /// <summary>The pitch size and shifted rows can be changed, but not while the pitch is drawn with art made
    /// for one size (USE_SPRITES).</summary>
    internal static bool PitchUnlocked(Settings settings) => !settings.UseSprites;

    /// <summary>Lay out the widgets. Done again when a row of chances is added or taken away.</summary>
    private void Build()
    {
        const int h = 32, leftX = 30, leftW = 350, rightX = 430, rightW = 340;
        bool Unlocked() => PitchUnlocked(Settings);

        Stepper Chance<TKey>(Rectangle rect, string label, OrderedDictionary<TKey, double> table, TKey key)
            where TKey : notnull => new(
            rect, label, () => table[key], value => Change(() => table[key] = value), 0.05, 0.0, 1.0, Percent.Of);

        Stepper Points(int y, string label, Func<int> get, Action<int> set) => new(
            new(rightX, y, rightW, h), label, () => get(), value => Change(() => set((int)value)), 1, 0, FootballGame.Core.Settings.MaxActionPoints);

        Widgets.Clear();
        Widgets.AddRange([
            new Stepper(new(leftX, 92, leftW, h), "Pitch width (tiles)", () => Settings.BoardCols,
                        value => SettingsEditing.ResizePitch(Settings, (int)value, Settings.BoardRows), 2, 7, 25,
                        enabled: Unlocked),
            new Stepper(new(leftX, 126, leftW, h), "Pitch height (tiles)", () => Settings.BoardRows,
                        value => SettingsEditing.ResizePitch(Settings, Settings.BoardCols, (int)value), 2, 5, 17,
                        enabled: Unlocked),
            new Stepper(new(leftX, 160, leftW, h), "Keeper's box radius", () => Settings.KeeperBoxRadius,
                        value => SetBoxRadius((int)value), 1, 0, 4),
            Chance(new(leftX, 196, leftW, h), "Tackle action, front", Settings.TackleActionChance, "front"),
            Chance(new(leftX, 230, leftW, h), "Tackle action, behind", Settings.TackleActionChance, "behind"),
            Chance(new(leftX, 264, leftW, h), "Moving tackle, front", Settings.TackleChance, "front"),
            Chance(new(leftX, 298, leftW, h), "Moving tackle, behind", Settings.TackleChance, "behind"),
            new Stepper(new(leftX, 332, leftW, h), "Interception, per tile passed", () => Settings.InterceptChance,
                        value => Change(() => Settings.InterceptChance = value), 0.05, 0.0, 1.0, Percent.Of),
            new Stepper(new(leftX, 366, leftW, h), "Lofted ball misses target", () => Settings.LoftedMissChance,
                        value => Change(() => Settings.LoftedMissChance = value), 0.05, 0.0, 1.0, Percent.Of),
            Points(114, "Start with the ball", () => Settings.StartApInPossession,
                   value => Settings.StartApInPossession = value),
            Points(148, "Start without the ball", () => Settings.StartApOutOfPossession,
                   value => Settings.StartApOutOfPossession = value),
            Points(182, "Winning a tackle", () => Settings.TackleAp, value => Settings.TackleAp = value),
            Points(216, "Receiving the ball", () => Settings.FirstPossessionAp,
                   value => Settings.FirstPossessionAp = value),
            // A stepper, as there isn't room for four buttons
            new Stepper(new(rightX, 250, rightW, h), "Free repositions",
                        () => Array.IndexOf(FootballGame.Core.Settings.FreeRepositionChoices, Settings.FreeReposition),
                        value => Change(() => Settings.FreeReposition = FootballGame.Core.Settings.FreeRepositionChoices[(int)value]),
                        1, 0, FreeRepositionNames.Length - 1, value => FreeRepositionNames[(int)value]),
        ]);

        int y = 424;
        foreach (int distance in Settings.KeeperSaveChance.Keys.Order())
        {
            string label = distance == 0 ? "On the goal tile" : $"{distance} tile{(distance > 1 ? "s" : "")} out";
            Widgets.Add(Chance(new(leftX, y, leftW, h), label, Settings.KeeperSaveChance, distance));
            y += 34;
        }

        y = 306;
        foreach (int distance in Settings.ShotChance.Keys.Order())
        {
            Widgets.Add(Chance(new(rightX, y, rightW, h), $"From {distance} tile{(distance > 1 ? "s" : "")}",
                               Settings.ShotChance, distance));
            y += 34;
        }
        Widgets.AddRange([
            new Button(new(rightX, y + 2, 165, h), "Add distance", AddDistance,
                       enabled: () => Settings.ShotChance.Count < MaxShotDistance),
            new Button(new(rightX + 175, y + 2, 165, h), "Remove furthest", RemoveDistance,
                       enabled: () => Settings.ShotChance.Count > 1),
            new Choice<string>(new(rightX, 513, rightW, h), "Shifted rows", [("top", "Top row"), ("second", "Second row")],
                               () => Settings.ShiftedRows, value => SettingsEditing.SetShiftedRows(Settings, value),
                               optionWidth: 100, enabled: Unlocked),
            new Button(new(Width - 140, Height - 50, 120, 40), "Back", Back),
        ]);
    }

    private void Change(Action edit)
    {
        edit();
        Settings.Changed();
    }

    /// <summary>Half a chance, to the nearest 5%: the starting value of a new row.</summary>
    private static double Halved(double chance) =>
        Math.Round(Math.Round(chance / 2 / 0.05, MidpointRounding.ToEven) * 0.05, 2, MidpointRounding.ToEven);

    /// <summary>Change the box, keeping one keeper-save chance per distance inside it.</summary>
    private void SetBoxRadius(int radius)
    {
        var table = Settings.KeeperSaveChance;
        foreach (int distance in table.Keys.ToList())
            if (distance > radius)
                table.Remove(distance);
        for (int distance = 0; distance <= radius; distance++)
            if (!table.ContainsKey(distance))
                table[distance] = Halved(table.TryGetValue(distance - 1, out double previous) ? previous : 0.2);
        Settings.KeeperSaveChance = new(table.OrderBy(pair => pair.Key));
        Settings.KeeperBoxRadius = radius;
        Settings.Changed();
        Build();
    }

    private void AddDistance()
    {
        var table = Settings.ShotChance;
        int furthest = table.Keys.Max();
        table[furthest + 1] = Halved(table[furthest]);
        Settings.Changed();
        Build();
    }

    private void RemoveDistance()
    {
        Settings.ShotChance.Remove(Settings.ShotChance.Keys.Max());
        Settings.Changed();
        Build();
    }

    public override void Draw(Painter painter)
    {
        base.Draw(painter);
        painter.Text("Keeper save chance (shots on target)", (30, 402), bold: true);
        painter.Text("Action points", (430, 90), bold: true);
        painter.Text("Shot on target, by distance from goal", (430, 284), bold: true);
        string hint = PitchUnlocked(Settings)
            ? "Changing the pitch size stretches the starting positions to fit: check them on the Formation page."
            : "Pitch size and shifted rows are set by the pitch art (USE_SPRITES in settings.json).";
        painter.Text(hint, (Width / 2, 62), 15, Settings.FaintTextColour, Anchor.MidTop);
    }
}
