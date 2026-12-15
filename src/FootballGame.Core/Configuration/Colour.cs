namespace FootballGame.Core;

/// <summary>A colour: [r, g, b] or [r, g, b, alpha] in JSON, each 0-255. Alpha is
/// null if it wasn't given (the colour is solid), so it's saved as it was written.</summary>
public readonly record struct Colour(byte R, byte G, byte B, byte? Alpha = null);
