using System.Diagnostics;

namespace FootballGame.Ui;

/// <summary>Seconds since the game started, for anything timed.</summary>
internal static class Clock
{
    private static readonly Stopwatch Running = Stopwatch.StartNew();

    /// <summary>Added to the time, so tests don't have to wait.</summary>
    internal static double Skipped { get; set; }

    public static double Now => Running.Elapsed.TotalSeconds + Skipped;
}
