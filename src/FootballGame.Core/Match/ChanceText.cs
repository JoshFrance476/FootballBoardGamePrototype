namespace FootballGame.Core;

/// <summary>Tooltip lines with the exact chances of a move.</summary>
public static class ChanceText
{
    /// <summary>The line for the tackles of opponents a carrier goes past.</summary>
    public static string GoingPast(IReadOnlyList<Risk> tackles)
    {
        string line = $"Tackled going past: {Percent.Of(1 - Challenges.KeepChance(tackles))}";
        if (tackles.Count > 1)
            line += $" ({string.Join(" then ", tackles.Select(risk => Percent.Of(risk.Chance)))})";
        return line;
    }

    /// <summary>The chances in one outcome: a tackle by moving across the carrier, being tackled
    /// going past opponents, the pass being intercepted, a lofted ball missing the target (with
    /// board and team: and landing on an opponent), and a shot scoring.</summary>
    public static List<string> Lines(Outcome outcome, Board? board = null, Team? team = null)
    {
        var lines = new List<string>();
        if (outcome.Tackle is { } tackle)
            lines.Add($"Tackle: {Percent.Of(tackle.Chance)} to win the ball");
        if (outcome.PushTackle is { } push)
            lines.Add($"Pushes them across your carrier: {Percent.Of(push.Chance)} they win the ball");
        if (outcome.CarryTackles.Count > 0)
            lines.Add(GoingPast(outcome.CarryTackles));
        if (outcome.Intercepts.Count > 0)
        {
            string line = $"Intercepted: {Percent.Of(1 - Challenges.KeepChance(outcome.Intercepts))}";
            if (outcome.Intercepts.Count > 1)
                line += $" ({outcome.Intercepts.Count} chances of {Percent.Of(outcome.Intercepts[0].Chance)})";
            lines.Add(line);
        }
        if (outcome.MissTiles.Count > 0 && outcome.MissChance > 0)
        {
            lines.Add($"Misses the target: {Percent.Of(outcome.MissChance)} (lands next to it)");
            if (board != null && team != null)
            {
                int opponents = outcome.MissTiles.Count(tile => board.PlayerAt(tile) is { } player && player.Team != team);
                if (opponents > 0)
                    lines.Add("Lands on an opponent: " +
                              Percent.Of(outcome.MissChance * opponents / outcome.MissTiles.Count));
            }
        }
        if (outcome.ShotAt != null)
        {
            lines.Add($"Scores: {Percent.Of(outcome.ScoreChance)}");
            var details = new List<string>();
            if (outcome.ShotChance < 1)
                details.Add($"on target {Percent.Of(outcome.ShotChance)}");
            if (outcome.SaveChance > 0)
                details.Add($"keeper saves {Percent.Of(outcome.SaveChance)}");
            if (details.Count > 0)
                lines.Add($"({string.Join(", ", details)})");
        }
        return lines;
    }
}
