using Microsoft.Xna.Framework;

namespace FootballGame.Sprites;

/// <summary>How big the goals are, in the art's pixels: the GOAL_ settings.</summary>
/// <param name="Height">From the ground to the bar.</param>
/// <param name="Width">From one post to the other.</param>
/// <param name="NetTop">How far the net goes straight back from the bar before it slopes down.</param>
/// <param name="Thickness">Of the posts and bar.</param>
public readonly record struct GoalSize(double Height, double Width, double NetTop, double Thickness);

/// <summary>Draws the goals. They're smooth lines, not pixel art, so they can slant with a tilted pitch, and they stand
/// upright on it (see <see cref="Ground"/>).
///
/// The net reaches the ground on the edge of the grass, wherever that is.</summary>
internal static class GoalArt
{
    /// <summary>Everything a picture of a goal depends on.</summary>
    /// <param name="IsLeft">The left goal, or the right.</param>
    /// <param name="IsNear">The half nearest the bottom of the screen, or the half furthest away.</param>
    /// <param name="Size">The goal's size.</param>
    /// <param name="Ground">What it stands on.</param>
    public readonly record struct Look(bool IsLeft, bool IsNear, GoalSize Size, Ground Ground);

    private static readonly Color Bar = Color.White, Post = new(226, 230, 236), Net = new(225, 232, 240);

    /// <summary>Where a point of a goal is, in pixels from the field's top-left corner.</summary>
    /// <param name="look">The goal.</param>
    /// <param name="back">How far behind the goal line it is, in the art's pixels.</param>
    /// <param name="along">How far along it: 0 = the far post, 1 = the near one.</param>
    /// <param name="up">How high it is, in the art's pixels.</param>
    public static Vector2 PointOf(Look look, double back, double along, double up)
    {
        var lines = look.Ground.Lines;
        return look.Ground.PointOf(look.IsLeft ? lines.Left - back : lines.Right + back,
                                   lines.Middle + look.Size.Width * (along - 0.5), up);
    }

    public static SmoothLines Draw(Look look)
    {
        var (height, width, netTop, thickness) = look.Size;
        int scale = look.Ground.Scale;
        double depth = look.IsLeft ? look.Ground.Lines.Left : look.Ground.Field.X - look.Ground.Lines.Right;
        netTop = Math.Min(netTop, depth);
        Vector2 At(double back, double along, double up) => PointOf(look, back, along, up);

        var picture = SmoothLines.Around([At(0, 0, 0), At(0, 1, 0), At(depth, 0, 0), At(depth, 1, 0), At(0, 0, height), At(0, 1, height)],
                                         (float)thickness * scale);

        // A panel of net, from one edge (a to b) across to the one opposite it (c to d)
        void Panel(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int across, int down, float alpha)
        {
            void Strand(Vector2 start, Vector2 end, bool isEdge) =>
                picture.Line(start, end, (isEdge ? 0.9f : 0.6f) * scale, Net, isEdge ? alpha * 1.5f : alpha);
            for (int i = 0; i <= across; i++)
                Strand(Vector2.Lerp(a, b, (float)i / across), Vector2.Lerp(c, d, (float)i / across), i == 0 || i == across);
            for (int i = 0; i <= down; i++)
                Strand(Vector2.Lerp(a, c, (float)i / down), Vector2.Lerp(b, d, (float)i / down), i == 0 || i == down);
        }

        void Pole(Vector2 start, Vector2 end, Color light) => picture.Pole(start, end, (float)thickness * scale, light);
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
        return picture;
    }
}
