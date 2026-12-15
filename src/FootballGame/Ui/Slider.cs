using FootballGame.Drawing;
using Microsoft.Xna.Framework;

namespace FootballGame.Ui;

/// <summary>A horizontal slider for a value between low and high, on a log scale if log: click or drag.</summary>
public sealed class Slider(Rectangle rect, string label, Func<double> get, Action<double> set, double low, double high,
                           bool log = false, Func<double, string>? show = null) : IWidget
{
    private readonly Func<double, string> _show = show ?? (value => value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    private bool _dragging;

    private double Share(double value) =>
        log ? Math.Log(value / low) / Math.Log(high / low) : (value - low) / (high - low);

    private double Value(double share)
    {
        share = Math.Max(0.0, Math.Min(1.0, share));
        return log ? low * Math.Pow(high / low, share) : low + (high - low) * share;
    }

    private Rectangle Track => new(rect.Left + 70, rect.Center.Y - 3, rect.Width - 140, 6);

    public bool Handle(InputEvent input)
    {
        if (input.IsLeftClick && rect.Contains(input.Position))
            _dragging = true;
        else if (input.IsLeftRelease && _dragging)
        {
            _dragging = false;
            return true;
        }
        else if (!(input.Kind == InputKind.MouseMove && _dragging))
            return false;
        set(Value((double)(input.Position.X - Track.Left) / Math.Max(1, Track.Width)));
        return true;
    }

    public void Draw(Painter painter)
    {
        var settings = painter.Settings;
        var track = Track;
        painter.Text(label, (rect.Left, rect.Center.Y), 15, anchor: Anchor.MidLeft);
        painter.Rect(settings.StripeColour, track, radius: 3);
        double x = track.Left + track.Width * Share(get());
        painter.Circle(settings.ButtonColour, ((int)x, track.Center.Y), 9);
        painter.Text(_show(get()), (rect.Right, rect.Center.Y), 15, anchor: Anchor.MidRight);
    }
}
