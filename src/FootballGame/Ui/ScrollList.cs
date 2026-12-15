using FootballGame.Drawing;
using Microsoft.Xna.Framework;

namespace FootballGame.Ui;

/// <summary>Scrolling for a list of rows that are all the same height: with the wheel, the keys, or the
/// bar on the right, which can be dragged.</summary>
/// <param name="rect">Where the list goes.</param>
/// <param name="rowHeight">The height of each row.</param>
/// <param name="count">The number of rows.</param>
public sealed class ScrollList(Rectangle rect, int rowHeight, Func<int> count)
{
    private bool _dragging;

    public Rectangle Rect { get; } = rect;
    public Rectangle Bar { get; } = new(rect.Right - 12, rect.Top, 12, rect.Height);

    /// <summary>How far down the list is scrolled.</summary>
    public int Scroll { get; private set; }

    private int MaxScroll => Math.Max(0, count() * rowHeight - Rect.Height);

    public void ScrollTo(double position) => Scroll = Math.Max(0, Math.Min(MaxScroll, (int)position));

    /// <summary>The part of the bar you drag, or null if everything fits.</summary>
    public Rectangle? Thumb()
    {
        int total = count() * rowHeight;
        if (total <= Rect.Height)
            return null;
        int height = Math.Max(30, Bar.Height * Rect.Height / total);
        return new(Bar.Left, Bar.Top + (Bar.Height - height) * Scroll / MaxScroll, Bar.Width, height);
    }

    public int RowTop(int index) => Rect.Top + index * rowHeight - Scroll;

    /// <summary>The row at a position, or null.</summary>
    public int? RowAt(Point position)
    {
        if (!Rect.Contains(position) || position.X >= Bar.Left)
            return null;
        int index = (position.Y - Rect.Top + Scroll) / rowHeight;
        return index < count() ? index : null;
    }

    public bool Handle(InputEvent input)
    {
        if (input.Kind == InputKind.Wheel)
        {
            ScrollTo(Scroll - input.Wheel * rowHeight);
            return true;
        }
        if (input.Kind == InputKind.KeyDown)
        {
            int page = Rect.Height - rowHeight;
            int? move = input.Key switch
            {
                Key.Up => -rowHeight, Key.Down => rowHeight, Key.PageUp => -page, Key.PageDown => page, _ => null,
            };
            if (move is not { } distance)
                return false;
            ScrollTo(Scroll + distance);
            return true;
        }
        if (input.Clicked(Bar))
        {
            _dragging = true;
            Drag(input.Position.Y);
            return true;
        }
        if (!_dragging)
            return false;
        if (input.IsLeftRelease)
        {
            _dragging = false;
            return true;
        }
        if (input.Kind != InputKind.MouseMove)
            return false;
        Drag(input.Position.Y);
        return true;
    }

    private void Drag(int y)
    {
        if (Thumb() is { } thumb)
            ScrollTo((y - Bar.Top - thumb.Height / 2.0) / Math.Max(1, Bar.Height - thumb.Height) * MaxScroll);
    }

    public void DrawBar(Painter painter)
    {
        painter.Rect(painter.Settings.StripeColour, Bar, radius: 6);
        if (Thumb() is { } thumb)
            painter.Rect(painter.Settings.MidGrey, thumb, radius: 6);
    }
}
