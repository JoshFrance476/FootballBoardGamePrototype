using System.Globalization;
using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>How big the ladder is and how far results move you. Changing the number of teams, the top rating or
/// the points per place starts the ladder again.</summary>
public sealed class RankingSettingsScreen : Screen
{
    public RankingSettingsScreen(App app) : base(app)
    {
        const int x = 60, w = 680, h = 34;
        int row = 80;

        static string Points(double value) => value.ToString("0.#####", CultureInfo.InvariantCulture);

        FastStepper Stepper(string label, Func<double> get, Action<double> set, double step, double big, double low,
                            double high, Func<double, string>? show = null)
        {
            var stepper = new FastStepper(new(x, row, w, h), label, get, value =>
            {
                set(value);
                Settings.Changed();
            }, step, big, low, high, show ?? Points);
            row += 44;
            return stepper;
        }

        Widgets.AddRange([
            Stepper("Computer teams (starts the ladder again)", () => Settings.RankingTeams,
                    value => Settings.RankingTeams = (int)value, 1, 10, 1, 100),
            Stepper("Top team's rating (starts again)", () => Settings.RankingTopRating,
                    value => Settings.RankingTopRating = value, 50, 500, 0, 10000),
            Stepper("Points between places (starts again)", () => Settings.RankingPointsPerPlace,
                    value => Settings.RankingPointsPerPlace = value, 1, 10, 1, 500),
            Stepper("Win: share of the rating gap gained", () => Settings.RankingWinShare,
                    value => Settings.RankingWinShare = value, 0.05, 0.25, 0.0, 2.0, Percent.Of),
            Stepper("Win: fewest points gained", () => Settings.RankingMinWin,
                    value => Settings.RankingMinWin = value, 1, 10, 0, 1000),
            Stepper("Draw: share of the rating gap gained", () => Settings.RankingDrawShare,
                    value => Settings.RankingDrawShare = value, 0.05, 0.25, 0.0, 1.0, Percent.Of),
            Stepper("Loss: most points lost (to a team just above)", () => Settings.RankingLossMax,
                    value => Settings.RankingLossMax = value, 1, 10, 0, 1000),
            Stepper("Loss: rating gap that halves the loss", () => Settings.RankingLossHalfGap,
                    value => Settings.RankingLossHalfGap = value, 10, 100, 0, 10000),
            new Button(BackRect, "Back", Back),
        ]);
    }

    protected override string Title => "Ranking settings";

    /// <summary>What results would do against teams some places above you, as text. Places are points divided by
    /// the points between places (from the bottom you can't actually drop any lower).</summary>
    private string Examples()
    {
        var sample = new Ranking(Settings);
        int size = sample.Size;
        var lines = new List<string> { "Against a team this far above you (starting from the bottom):" };
        foreach (int n in new[] { size, Math.Max(1, size - 19), 1 }.Distinct())
        {
            int above = size + 1 - n;
            var parts = new List<string>();
            foreach (var (result, label) in new[] { (MatchResult.Win, "win"), (MatchResult.Draw, "draw"), (MatchResult.Loss, "lose") })
            {
                double points = sample.Change(n, result);
                int places = (int)Math.Round(points / sample.PerPlace, MidpointRounding.ToEven);
                string signed = (places >= 0 ? "+" : "") + places;
                parts.Add($"{label} {RankingsScreen.Signed(points)} pts ({signed} place{(Math.Abs(places) == 1 ? "" : "s")})");
            }
            lines.Add($"{above} place{(above == 1 ? "" : "s")} above: " + string.Join(",  ", parts));
        }
        return string.Join("\n", lines);
    }

    public override void Draw(Painter painter)
    {
        base.Draw(painter);
        painter.Wrapped(Examples(), new(60, 438, Width - 120, 100), 15, Settings.FaintTextColour);
    }
}

/// <summary>A stepper with extra big-step buttons:  label ...  [--] [-] value [+] [++]</summary>
public sealed class FastStepper : Stepper
{
    private readonly double _bigStep;
    private readonly Rectangle _bigMinus, _bigPlus;

    public FastStepper(Rectangle rect, string label, Func<double> get, Action<double> set, double step, double bigStep,
                       double? low = null, double? high = null, Func<double, string>? show = null)
        : base(rect, label, get, set, step, low, high, show)
    {
        _bigStep = bigStep;
        const int gap = 4;
        int h = rect.Height;
        _bigPlus = new(rect.Right - h, rect.Top, h, h);
        Plus = new(_bigPlus.X - h - gap, rect.Top, h, h);
        ValueRect = new(Plus.Left - 90, rect.Top, 90, h);
        Minus = new(ValueRect.Left - h, rect.Top, h, h);
        _bigMinus = new(Minus.X - h - gap, rect.Top, h, h);
    }

    public override bool Handle(InputEvent input)
    {
        foreach (var (rect, steps) in new[] { (_bigMinus, -1), (_bigPlus, 1) })
            if (input.Clicked(rect))
            {
                Change(steps, _bigStep);
                return true;
            }
        return base.Handle(input);
    }

    public override void Draw(Painter painter)
    {
        base.Draw(painter);
        double value = Get();
        string big = Show(_bigStep);
        painter.DrawBox(_bigMinus, "-" + big, Boxes.Colours(painter.Settings, Low == null || value > Low), 14);
        painter.DrawBox(_bigPlus, "+" + big, Boxes.Colours(painter.Settings, High == null || value < High), 14);
    }
}
