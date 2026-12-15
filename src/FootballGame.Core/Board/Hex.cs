namespace FootballGame.Core;

/// <summary>A tile's axial coordinate, or an offset between two tiles.
/// [q, r] in JSON. They sort by q, then r.</summary>
public readonly record struct Hex(int Q, int R) : IComparable<Hex>
{
    public static Hex operator +(Hex a, Hex b) => new(a.Q + b.Q, a.R + b.R);

    public int CompareTo(Hex other) => Q != other.Q ? Q.CompareTo(other.Q) : R.CompareTo(other.R);

    public override string ToString() => $"[{Q}, {R}]";
}
