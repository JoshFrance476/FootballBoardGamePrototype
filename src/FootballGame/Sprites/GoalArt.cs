using FootballGame.Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Sprites;

/// <summary>How big the goals are, in the art's pixels: the GOAL_ settings.</summary>
/// <param name="Height">From the ground to the bar.</param>
/// <param name="Width">From one post to the other.</param>
/// <param name="NetTop">How far the net goes straight back from the bar before it slopes down.</param>
/// <param name="Thickness">Of the posts and bar.</param>
public readonly record struct GoalSize(double Height, double Width, double NetTop, double Thickness);

/// <summary>Where the pitch markings put the goals, in the art's pixels from the field's top-left corner.</summary>
/// <param name="Left">The middle of the left goal line.</param>
/// <param name="Right">The middle of the right one.</param>
/// <param name="Middle">Half way along them.</param>
public readonly record struct GoalLines(double Left, double Right, double Middle);

/// <summary>Draws the goals. They're smooth lines, not pixel art, so they can slant with a tilted pitch.
///
/// Only the ground is tilted. A goal's corners are found on the flat ground and moved to where they are on the tilted
/// one, and everything above the ground is straight up the screen from there, so it stands upright like the players.
///
/// The net reaches the ground on the edge of the grass, wherever that is.</summary>
internal sealed class GoalArt(GraphicsDevice device) : IDisposable
{
    /// <summary>Everything a picture of a goal depends on.</summary>
    /// <param name="IsLeft">The left goal, or the right.</param>
    /// <param name="IsNear">The half nearest the bottom of the screen, or the half furthest away.</param>
    /// <param name="Size">The goal's size.</param>
    /// <param name="Lines">Where the goal lines are.</param>
    /// <param name="Field">The size of the field, in the art's pixels.</param>
    /// <param name="Scale">How many pixels each of the art's pixels is drawn as.</param>
    /// <param name="Bend">How the pitch is tilted. Null = it's flat.</param>
    public readonly record struct Look(bool IsLeft, bool IsNear, GoalSize Size, GoalLines Lines, Point Field, int Scale, Bend? Bend);

    /// <summary>A picture, and where its top-left corner goes from the field's, in pixels.</summary>
    public readonly record struct Picture(Texture2D Texture, Point Corner);

    // Enough for the goals on two screens, one over the other. Moving a slider makes new ones all the time, so old ones
    // have to go, but not until they can't be waiting to be drawn this frame.
    private const int MostKept = 16;

    private static readonly Color Bar = Color.White, Post = new(226, 230, 236), Shade = new(150, 158, 172), Net = new(225, 232, 240);

    private readonly List<(Look Look, Picture Picture)> _made = [];      // the oldest first

    public Picture Get(Look look)
    {
        foreach (var each in _made)
            if (each.Look == look)
                return each.Picture;
        if (_made.Count == MostKept)
        {
            _made[0].Picture.Texture.Dispose();
            _made.RemoveAt(0);
        }
        var picture = Draw(look);
        _made.Add((look, picture));
        return picture;
    }

    /// <summary>Where a point of a goal is, in pixels from the field's top-left corner.</summary>
    /// <param name="look">The goal.</param>
    /// <param name="back">How far behind the goal line it is, in the art's pixels.</param>
    /// <param name="along">How far along it: 0 = the far post, 1 = the near one.</param>
    /// <param name="up">How high it is, in the art's pixels.</param>
    public static Vector2 PointOf(Look look, double back, double along, double up)
    {
        double x = (look.IsLeft ? look.Lines.Left - back : look.Lines.Right + back) * look.Scale;
        double y = (look.Lines.Middle + look.Size.Width * (along - 0.5)) * look.Scale;
        if (look.Bend is { } bend)
            (x, y) = bend.ToScreen(x, y, new(0, 0, look.Field.X * look.Scale, look.Field.Y * look.Scale));
        return new((float)x, (float)(y - up * look.Scale));
    }

    private Picture Draw(Look look)
    {
        var (height, width, netTop, thickness) = look.Size;
        double depth = look.IsLeft ? look.Lines.Left : look.Field.X - look.Lines.Right;
        netTop = Math.Min(netTop, depth);
        Vector2 At(double back, double along, double up) => PointOf(look, back, along, up);

        // Big enough for all of it, and the edges of the lines
        Vector2[] corners = [At(0, 0, 0), At(0, 1, 0), At(depth, 0, 0), At(depth, 1, 0), At(0, 0, height), At(0, 1, height)];
        int edge = (int)Math.Ceiling((thickness / 2 + 1) * look.Scale) + 1;
        var from = new Point((int)Math.Floor(corners.Min(at => at.X)) - edge, (int)Math.Floor(corners.Min(at => at.Y)) - edge);
        var to = new Point((int)Math.Ceiling(corners.Max(at => at.X)) + edge, (int)Math.Ceiling(corners.Max(at => at.Y)) + edge);
        var lines = new SmoothLines(from, to - from);

        // A panel of net, from one edge (a to b) across to the one opposite it (c to d)
        void Panel(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int across, int down, float alpha)
        {
            void Strand(Vector2 start, Vector2 end, bool isEdge) =>
                lines.Line(start, end, (isEdge ? 0.9f : 0.6f) * look.Scale, Net, isEdge ? alpha * 1.5f : alpha);
            for (int i = 0; i <= across; i++)
                Strand(Vector2.Lerp(a, b, (float)i / across), Vector2.Lerp(c, d, (float)i / across), i == 0 || i == across);
            for (int i = 0; i <= down; i++)
                Strand(Vector2.Lerp(a, c, (float)i / down), Vector2.Lerp(b, d, (float)i / down), i == 0 || i == down);
        }

        // Grey, with a lighter part towards the top left, so it looks round
        void Pole(Vector2 start, Vector2 end, Color light)
        {
            float wide = (float)thickness * look.Scale;
            var lit = new Vector2(-0.11f, -0.047f) * wide;
            lines.Line(start, end, wide, Shade);
            lines.Line(start + lit, end + lit, wide * 0.66f, light);
        }

        int Holes(double length, int least = 1) => Math.Max(least, (int)(length / 5));       // about 5 of the art's pixels each
        void Side(double along, float alpha) =>
            Panel(At(0, along, 0), At(0, along, height), At(depth, along, 0), At(netTop, along, height), Holes(height), Holes(depth, 2), alpha);
        void Top(double start, double end) =>
            Panel(At(0, start, height), At(netTop, start, height), At(0, end, height), At(netTop, end, height),
                  Holes(netTop), Holes(width / 2), 0.4f);

        // The furthest away first
        if (look.IsNear)
        {
            Top(0.5, 1);
            Side(1, 0.45f);
            Pole(At(0, 1, 0), At(0, 1, height), Post);
            Pole(At(0, 0.5, height), At(0, 1, height), Bar);
        }
        else
        {
            Side(0, 0.3f);
            // All of the back, as whoever's in the goal is in front of it
            Panel(At(depth, 0, 0), At(netTop, 0, height), At(depth, 1, 0), At(netTop, 1, height), Holes(height), Holes(width), 0.3f);
            Top(0, 0.5);
            Pole(At(0, 0, 0), At(0, 0, height), Post);
            Pole(At(0, 0, height), At(0, 0.5, height), Bar);
        }
        return new(lines.ToTexture(device), lines.Corner);
    }

    public void Dispose()
    {
        foreach (var (_, picture) in _made)
            picture.Texture.Dispose();
        _made.Clear();
    }
}
