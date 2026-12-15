using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Effects;

/// <summary>What the game tells the effects about a frame, besides its picture.</summary>
public sealed record Scene
{
    /// <summary>How high the window is, in pixels. The picture can be smaller: just the pitch.</summary>
    public int WindowHeight { get; init; } = 1080;

    /// <summary>How many of the window's pixels one pixel of the art is, across and down.</summary>
    public int ArtPixel { get; init; } = 1;

    /// <summary>A place where one of the art's pixels has its top-left corner, in the picture's pixels.</summary>
    public Point ArtCorner { get; init; }

    // For effects that need more than the finished picture, such as shadows and lights. The game doesn't fill
    // these in yet, as nothing uses them.

    /// <summary>Parts of the frame on pictures of their own, by name.</summary>
    public IReadOnlyDictionary<string, Texture2D> Layers { get; init; } = new Dictionary<string, Texture2D>();

    /// <summary>The things standing on the ground, the furthest back first.</summary>
    public IReadOnlyList<SceneObject> Objects { get; init; } = [];
}

/// <summary>Something standing on the ground.</summary>
/// <param name="Picture">What it looks like.</param>
/// <param name="Area">Where it's drawn, in the window's pixels.</param>
/// <param name="Ground">Where it touches the ground, in the window's pixels.</param>
/// <param name="Flipped">It's drawn facing the other way.</param>
public readonly record struct SceneObject(Texture2D Picture, Rectangle Area, Point Ground, bool Flipped = false);
