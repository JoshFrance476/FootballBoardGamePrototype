using System.Diagnostics;

namespace FootballGame.Core.Ai;

/// <summary>How long a search may take, and a way to stop it early.
///
/// Running out of time makes the search settle for the best it has. Cancelling (pausing, leaving
/// the match, rewinding) throws instead, as nobody wants the answer any more.</summary>
public sealed class ThinkingTime(double seconds, CancellationToken cancel = default)
{
    private readonly long _started = Stopwatch.GetTimestamp();

    /// <summary>For searching without a time limit.</summary>
    public const double Unlimited = double.PositiveInfinity;

    public double Elapsed => Stopwatch.GetElapsedTime(_started).TotalSeconds;

    /// <summary>True once this much of the time is gone (1 = all of it).</summary>
    public bool IsUp(double share = 1)
    {
        cancel.ThrowIfCancellationRequested();
        return Elapsed > seconds * share;
    }

    public void StopIfCancelled() => cancel.ThrowIfCancellationRequested();
}
