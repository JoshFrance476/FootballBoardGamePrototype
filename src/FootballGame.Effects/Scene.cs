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

    /// <summary>How the ground is bent. Null = it's flat. Only the pitch's effects are told.</summary>
    public Bend? Bend { get; init; }

    /// <summary>Where the pitch is in the picture, if the picture's bigger because things on the pitch stick out over
    /// its edge. Null = it's all of it.</summary>
    public Rectangle? Ground { get; init; }

    /// <summary>The colour beside the pitch.</summary>
    public Color Background { get; init; } = Color.Black;

    /// <summary>The things standing on the ground, the furthest back first. Only effects on the ground are told.</summary>
    public IReadOnlyList<SceneObject> Objects { get; init; } = [];
}

/// <summary>Something standing on the ground.</summary>
/// <param name="Picture">What it looks like.</param>
/// <param name="Area">Where it's drawn, in the picture's pixels.</param>
/// <param name="Ground">Where the middle of it touches the ground, in the picture's pixels.</param>
/// <param name="Flipped">It's drawn facing the other way.</param>
public readonly record struct SceneObject(Texture2D Picture, Rectangle Area, Point Ground, bool Flipped = false);
