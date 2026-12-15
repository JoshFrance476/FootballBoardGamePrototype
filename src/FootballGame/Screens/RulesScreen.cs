using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>The pitch size, tackles, passes, possession bonuses, keeper saves and shots (menu.RulesScreen).</summary>
public sealed class RulesScreen : Screen
{
    private const int MaxShotDistance = 5;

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

        Stepper Count(int y, string label, Func<int> get, Action<int> set) => new(
            new(rightX, y, rightW, h), label, () => get(), value => Change(() => set((int)value)), 1, 0, 5);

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
            Chance(new(leftX, 200, leftW, h), "Tackle from the front", Settings.TackleChance, "front"),
            Chance(new(leftX, 234, leftW, h), "Tackle from behind", Settings.TackleChance, "behind"),
            new Stepper(new(leftX, 290, leftW, h), "Interception, per tile passed", () => Settings.InterceptChance,
                        value => Change(() => Settings.InterceptChance = value), 0.05, 0.0, 1.0, Percent.Of),
            new Stepper(new(leftX, 324, leftW, h), "Lofted ball misses target", () => Settings.LoftedMissChance,
                        value => Change(() => Settings.LoftedMissChance = value), 0.05, 0.0, 1.0, Percent.Of),
            Count(128, "Starting a turn with the ball", () => Settings.StartPossessionActions,
                  value => Settings.StartPossessionActions = value),
            Count(164, "Winning the ball with a tackle", () => Settings.TacklePossessionActions,
                  value => Settings.TacklePossessionActions = value),
            Count(200, "Receiving a pass or loose ball", () => Settings.ReceivePossessionActions,
                  value => Settings.ReceivePossessionActions = value),
        ]);

        int y = 400;
        foreach (int distance in Settings.KeeperSaveChance.Keys.Order())
        {
            string label = distance == 0 ? "On the goal tile" : $"{distance} tile{(distance > 1 ? "s" : "")} out";
            Widgets.Add(Chance(new(leftX, y, leftW, h), label, Settings.KeeperSaveChance, distance));
            y += 34;
        }

        y = 278;
        foreach (int distance in Settings.ShotChance.Keys.Order())
        {
            Widgets.Add(Chance(new(rightX, y, rightW, h), $"From {distance} tile{(distance > 1 ? "s" : "")}",
                               Settings.ShotChance, distance));
            y += 36;
        }
        Widgets.AddRange([
            new Button(new(rightX, y + 6, 165, h), "Add distance", AddDistance,
                       enabled: () => Settings.ShotChance.Count < MaxShotDistance),
            new Button(new(rightX + 175, y + 6, 165, h), "Remove furthest", RemoveDistance,
                       enabled: () => Settings.ShotChance.Count > 1),
            new Choice<string>(new(rightX, 508, rightW, h), "Shifted rows", [("top", "Top row"), ("second", "Second row")],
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
        painter.Text("Keeper save chance (shots on target)", (30, 376), bold: true);
        painter.Text("Extra actions for a first possession", (430, 100), bold: true);
        painter.Text("Shot on target, by distance from goal", (430, 250), bold: true);
        string hint = PitchUnlocked(Settings)
            ? "Changing the pitch size stretches the starting positions to fit: check them on the Formation page."
            : "Pitch size and shifted rows are set by the pitch art (USE_SPRITES in settings.json).";
        painter.Text(hint, (Width / 2, 62), 15, Settings.FaintTextColour, Anchor.MidTop);
    }
}
