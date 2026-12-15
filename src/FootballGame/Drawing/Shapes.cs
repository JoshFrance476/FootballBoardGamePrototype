using Microsoft.Xna.Framework;

namespace FootballGame.Drawing;

/// <summary>Works out which pixels a shape covers, as rectangles that don't overlap.
///
/// The steps are the same as pygame's, so shapes come out the same to the pixel: hard edges with no
/// smoothing. Everything here is in pixels, and a width of 0 means filled in.</summary>
public static class Shapes
{
    /// <summary>Pixels collected row by row, as stretches from one x to another.</summary>
    private sealed class Pixels
    {
        private readonly SortedDictionary<int, List<(int From, int To)>> _rows = [];

        /// <summary>A stretch of a row, both ends included.</summary>
        public void Row(int y, int from, int to)
        {
            if (from > to)
                (from, to) = (to, from);
            if (!_rows.TryGetValue(y, out var row))
                _rows[y] = row = [];
            row.Add((from, to));
        }

        public void Column(int x, int from, int to)
        {
            for (int y = Math.Min(from, to); y <= Math.Max(from, to); y++)
                Row(y, x, x);
        }

        public void Dot(int x, int y) => Row(y, x, x);

        public void Block(int x, int y, int width, int height)
        {
            for (int row = y; row < y + height && width > 0; row++)
                Row(row, x, x + width - 1);
        }

        /// <summary>The pixels as rectangles: overlaps merged, and rows that are the same joined up.</summary>
        public List<Rectangle> ToRectangles()
        {
            var done = new List<Rectangle>();
            var open = new List<Rectangle>();       // reach down to the row above
            foreach (var (y, row) in _rows)
            {
                row.Sort();
                var next = new List<Rectangle>();
                for (int i = 0; i < row.Count;)
                {
                    var (from, to) = row[i++];
                    while (i < row.Count && row[i].From <= to + 1)
                        to = Math.Max(to, row[i++].To);
                    int above = open.FindIndex(box => box.X == from && box.Width == to - from + 1 && box.Bottom == y);
                    if (above >= 0)
                    {
                        next.Add(new(from, open[above].Y, to - from + 1, y + 1 - open[above].Y));
                        open.RemoveAt(above);
                    }
                    else
                        next.Add(new(from, y, to - from + 1, 1));
                }
                done.AddRange(open);
                open = next;
            }
            done.AddRange(open);
            return done;
        }
    }

    // --- Rects ---

    /// <param name="rect">The outside edge.</param>
    /// <param name="width">How thick the outline is, going inwards. 0 = filled. At most half the rect.</param>
    /// <param name="radius">How round the corners are.</param>
    public static List<Rectangle> Rect(Rectangle rect, int width = 0, int radius = 0)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
            return [];
        int shorter = Math.Min(rect.Width, rect.Height);
        if (width == 0 && radius <= 0)
            return [rect];
        var pixels = new Pixels();
        if (radius <= 0 || shorter < 2)
        {
            if (width == 0 || width * 2 > shorter)
                return [rect];
            pixels.Block(rect.X, rect.Y, rect.Width, width);
            pixels.Block(rect.X, rect.Bottom - width, rect.Width, width);
            pixels.Block(rect.X, rect.Y, width, rect.Height);
            pixels.Block(rect.Right - width, rect.Y, width, rect.Height);
            return pixels.ToRectangles();
        }

        if (radius * 2 > shorter)
            radius = (int)(radius * (shorter / (2f * radius)));
        // The last pixels, not one past them
        int left = rect.X, top = rect.Y, right = rect.Right - 1, bottom = rect.Bottom - 1;
        if (width == 0)
            Fill(pixels, [
                new(left, top + radius), new(left + radius, top), new(right - radius, top), new(right, top + radius),
                new(right, bottom - radius), new(right - radius, bottom), new(left + radius, bottom), new(left, bottom - radius),
            ]);
        else
        {
            int before = width / 2 - 1 + width % 2, after = width / 2;
            // The straight sides. They can be a single pixel long, but still need to know which way they go
            int firstX = left + radius, lastX = right - radius, firstY = top + radius, lastY = bottom - radius;
            if (firstX <= lastX)
                foreach (int y in new[] { top + before, bottom - after })
                    Segment(pixels, new(firstX, y), new(lastX, y), width, upright: false);
            if (firstY <= lastY)
                foreach (int x in new[] { left + before, right - after })
                    Segment(pixels, new(x, firstY), new(x, lastY), width, upright: true);
        }
        Corner(pixels, right - radius + 1, top + radius, radius, width, right: true, bottom: false);
        Corner(pixels, left + radius, top + radius, radius, width, right: false, bottom: false);
        Corner(pixels, left + radius, bottom - radius + 1, radius, width, right: false, bottom: true);
        Corner(pixels, right - radius + 1, bottom - radius + 1, radius, width, right: true, bottom: true);
        return pixels.ToRectangles();
    }

    // --- Circles ---

    public static List<Rectangle> Circle(Point centre, int radius, int width = 0)
    {
        var pixels = new Pixels();
        if (radius < 1 || width < 0)
            return [];
        if (width == 0 || width >= radius)
            foreach (var (x, y) in Octant(radius))
            {
                pixels.Row(centre.Y + x - 1, centre.X - y, centre.X + y - 1);
                pixels.Row(centre.Y - x, centre.X - y, centre.X + y - 1);
                pixels.Row(centre.Y + y - 1, centre.X - x, centre.X + x - 1);
                pixels.Row(centre.Y - y, centre.X - x, centre.X + x - 1);
            }
        else if (width == 1)
            foreach (bool right in new[] { true, false })
                foreach (bool bottom in new[] { true, false })
                    Corner(pixels, centre.X, centre.Y, radius, width, right, bottom);
        else
        {
            var outside = Edge(radius);
            int innerRadius = radius - width + 1;
            var inside = Edge(innerRadius);
            for (int y = 1; y <= radius; y++)
            {
                int x = outside[y].To;
                foreach (int row in new[] { centre.Y - y, centre.Y + y - 1 })
                    if (y >= innerRadius)
                        pixels.Row(row, centre.X - x, centre.X + x - 1);
                    else
                    {
                        pixels.Row(row, centre.X - x, centre.X - inside[y].From);
                        pixels.Row(row, centre.X + inside[y].From - 1, centre.X + x - 1);
                    }
            }
        }
        return pixels.ToRectangles();
    }

    /// <summary>The edge of a quarter circle, for each row y: the stretch of x it covers there. This is
    /// the way pygame draws thick outlines, which isn't quite the same as its other circles.</summary>
    private static (int From, int To)[] Edge(int radius)
    {
        var rows = new (int, int)[radius + 1];
        long square = (long)radius * radius, stepX = 0, stepY = 2 * square * radius;
        int x = 0, y = radius;
        double side = square * (1.25 - radius);     // which side of the true edge we're on
        for (; stepX < stepY; y--)                  // the flatter part: x can move several at once
        {
            int from = x;
            while (side < 0)
            {
                x++;
                stepX += 2 * square;
                side += stepX + square;
            }
            rows[y] = (from, x);
            x++;
            stepX += 2 * square;
            stepY -= 2 * square;
            side += stepX - stepY + square;
        }
        side = square * ((x + 0.5) * (x + 0.5) + (double)(y - 1) * (y - 1) - square);
        for (; y >= 0; y--)                         // the steeper part: at most one
        {
            rows[y] = (x, x);
            stepY -= 2 * square;
            if (side <= 0)
            {
                x++;
                stepX += 2 * square;
                side += stepX;
            }
            side += square - stepY;
        }
        return rows;
    }

    /// <summary>An eighth of a circle: for each step x along, the height y of its edge.</summary>
    private static IEnumerable<(int X, int Y)> Octant(int radius)
    {
        // The midpoint circle algorithm. f says which side of the true edge we're on.
        int f = 1 - radius, stepX = 0, stepY = -2 * radius;
        for (int x = 0, y = radius; x < y;)
        {
            if (f >= 0)
            {
                y--;
                stepY += 2;
                f += stepY;
            }
            x++;
            stepX += 2;
            f += stepX + 1;
            yield return (x, y);
        }
    }

    /// <summary>A quarter of a circle.</summary>
    private static void Corner(Pixels pixels, int centreX, int centreY, int radius, int width, bool right, bool bottom)
    {
        // Pixel (0, 0) touches the centre on the side the quarter is on
        void Dot(int across, int along) => pixels.Dot(right ? centreX + across : centreX - 1 - across,
                                                      bottom ? centreY + along : centreY - 1 - along);
        if (radius < 1)
            return;
        if (radius == 1)
        {
            Dot(0, 0);
            return;
        }
        if (width == 0)
        {
            foreach (var (x, y) in Octant(radius))
                for (int i = 0; i < y; i++)
                {
                    Dot(x - 1, i);
                    if (i < x)
                        Dot(y - 1, i);
                }
            return;
        }

        // The same steps for the inside edge, which keeps going until the outside one is done
        int inner = radius - width;
        int f = 1 - inner, stepX = 0, stepY = -2 * inner;
        foreach (var (x, y) in Octant(radius))
        {
            if (f >= 0)
            {
                inner--;
                stepY += 2;
                f += stepY;
            }
            stepX += 2;
            f += stepX + 1;
            if (width > 1)
                width = y - inner;
            for (int i = 0; i < width; i++)
                if (y - i >= x)
                {
                    Dot(x - 1, y - i - 1);
                    Dot(y - i - 1, x - 1);
                }
        }
    }

    // --- Polygons ---

    public static List<Rectangle> Polygon(IReadOnlyList<Point> points, int width = 0)
    {
        if (width > 0)
            return Lines(points, closed: true, width);
        var pixels = new Pixels();
        Fill(pixels, points);
        return pixels.ToRectangles();
    }

    private static void Fill(Pixels pixels, IReadOnlyList<Point> points)
    {
        int top = points.Min(point => point.Y), bottom = points.Max(point => point.Y);
        if (top == bottom)
        {
            pixels.Row(top, points.Min(point => point.X), points.Max(point => point.X));
            return;
        }
        var crossings = new List<int>();
        for (int y = top; y <= bottom; y++)
        {
            crossings.Clear();
            for (int i = 0; i < points.Count; i++)
            {
                var (from, to) = (points[(i + points.Count - 1) % points.Count], points[i]);
                if (from.Y == to.Y)
                    continue;
                if (from.Y > to.Y)
                    (from, to) = (to, from);
                // An edge counts on its top row but not its bottom one (the next edge has that), except
                // on the last row
                if (y >= from.Y && y < to.Y || y == bottom && to.Y == bottom)
                    crossings.Add((int)Math.Floor((double)(y - from.Y) * (to.X - from.X) / (to.Y - from.Y) + from.X));
            }
            crossings.Sort();
            for (int i = 0; i + 1 < crossings.Count; i += 2)
                pixels.Row(y, crossings[i], crossings[i + 1]);
        }
        // Flat edges part of the way down can be missed by that
        for (int i = 0; i < points.Count; i++)
        {
            var (from, to) = (points[(i + points.Count - 1) % points.Count], points[i]);
            if (from.Y == to.Y && from.Y > top && from.Y < bottom)
                pixels.Row(from.Y, from.X, to.X);
        }
    }

    // --- Lines ---

    public static List<Rectangle> Line(Point from, Point to, int width = 1) => Lines([from, to], closed: false, width);

    /// <summary>A line from each point to the next, and back to the first if it's closed.</summary>
    public static List<Rectangle> Lines(IReadOnlyList<Point> points, bool closed, int width = 1)
    {
        var pixels = new Pixels();
        for (int i = 1; i < points.Count; i++)
            Segment(pixels, points[i - 1], points[i], width);
        if (closed && points.Count > 2)
            Segment(pixels, points[^1], points[0], width);
        return pixels.ToRectangles();
    }

    private static void Segment(Pixels pixels, Point from, Point to, int width, bool? upright = null)
    {
        if (width < 1)
            return;
        // Steep lines get their width from side to side, and the others from top to bottom
        bool steep = upright ?? Math.Abs(from.X - to.X) <= Math.Abs(from.Y - to.Y);
        int before = width / 2 - (1 - width % 2), after = width / 2;
        void Mark(int x, int y)
        {
            if (steep)
                pixels.Row(y, x - before, x + after);
            else
                pixels.Column(x, y - before, y + after);
        }

        // Bresenham's line algorithm
        int dx = Math.Abs(to.X - from.X), dy = Math.Abs(to.Y - from.Y);
        int stepX = from.X < to.X ? 1 : -1, stepY = from.Y < to.Y ? 1 : -1;
        int error = (dx > dy ? dx : -dy) / 2;
        var (atX, atY) = (from.X, from.Y);
        while (true)
        {
            Mark(atX, atY);
            if (atX == to.X && atY == to.Y)
                break;
            int old = error;
            if (old > -dx)
            {
                error -= dy;
                atX += stepX;
            }
            if (old < dy)
            {
                error += dx;
                atY += stepY;
            }
        }
    }
}
