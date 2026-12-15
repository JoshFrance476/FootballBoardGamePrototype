namespace FootballGame.Core;

/// <summary>Two whole numbers: a position or a size on screen. [x, y] in JSON.</summary>
public readonly record struct Pair(int X, int Y);
