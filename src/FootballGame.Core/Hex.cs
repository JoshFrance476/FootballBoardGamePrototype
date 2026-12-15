namespace FootballGame.Core;

/// <summary>A tile's axial coordinate, or an offset between two tiles.
/// [q, r] in JSON.</summary>
public readonly record struct Hex(int Q, int R)
{
    public override string ToString() => $"[{Q}, {R}]";
}
