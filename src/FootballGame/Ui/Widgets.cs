using FootballGame.Core;
using FootballGame.Drawing;
using Microsoft.Xna.Framework;

namespace FootballGame.Ui;

// The widgets the menus are made of. Values are read and written through get and set functions, so a
// widget always shows the current setting even if something else changed it.

public interface IWidget
{
    /// <summary>Use an event. True if it did, so nothing else should.</summary>
    bool Handle(InputEvent input);
    void Draw(Painter painter);
}

/// <summary>How boxes with a label are drawn.</summary>
public static class Boxes
{
    /// <summary>A button's fill and text colours.</summary>
    public static (Colour Fill, Colour Text) Colours(Settings settings, bool enabled = true, bool active = false) =>
        !enabled ? (settings.ButtonDisabledColour, settings.ButtonDisabledTextColour)
        : active ? (settings.ButtonActiveColour, settings.ButtonActiveTextColour)
        : (settings.ButtonColour, settings.ButtonTextColour);

    /// <param name="painter">Draws it.</param>
    /// <param name="rect">The box.</param>
    /// <param name="label">Its label, shrunk if it's too wide.</param>
    /// <param name="colours">Its fill and text colours.</param>
    /// <param name="size">The font size. Null = BUTTON_FONT_SIZE.</param>
    /// <param name="sizes">The match's sizes, in the match: its buttons are rounder and its padding and font
    /// bigger than the settings say. Null = the settings'.</param>
    public static void DrawBox(this Painter painter, Rectangle rect, string label, (Colour Fill, Colour Text) colours,
                               int? size = null, Sizes? sizes = null)
    {
        var settings = painter.Settings;
        int padding = sizes?.ButtonPadding ?? settings.ButtonPadding;
        size ??= sizes?.ButtonFont;
        painter.Rect(colours.Fill, rect, radius: sizes?.ButtonRadius ?? settings.ButtonRadius);
        // Shrink the label if it's too wide
        while (painter.TextSize(label, size).X > rect.Width - 2 * padding && painter.FontHeight(size) > 10)
            size = (size ?? settings.ButtonFontSize) - 1;
        painter.PixelText(label, painter.View.ToPixels(rect).Center, size, colours.Text, Anchor.Centre);
    }
}

public class Button(Rectangle rect, Func<string> label, Action onClick,
                    Func<bool>? enabled = null, Func<bool>? active = null, int? size = null) : IWidget
{
    public Button(Rectangle rect, string label, Action onClick,
                  Func<bool>? enabled = null, Func<bool>? active = null, int? size = null)
        : this(rect, () => label, onClick, enabled, active, size)
    {
    }

    public Rectangle Rect { get; } = rect;
    public bool Enabled => enabled?.Invoke() ?? true;
    public bool Active => active?.Invoke() ?? false;

    public bool Handle(InputEvent input)
    {
        if (!input.Clicked(Rect) || !Enabled)
            return false;
        onClick();
        return true;
    }

    public void Draw(Painter painter) =>
        painter.DrawBox(Rect, label(), Boxes.Colours(painter.Settings, Enabled, Active), size);
}

/// <summary>A button that's highlighted while its setting is on. Click to flip it.</summary>
public sealed class Toggle(Rectangle rect, string label, Func<bool> get, Action<bool> set,
                           Func<bool>? enabled = null, int? size = null)
    : Button(rect, label, () => set(!get()), enabled, get, size);

/// <summary>A button that needs a second click within a few seconds.</summary>
public sealed class Confirm : IWidget
{
    private const double Seconds = 3;
    private readonly Button _button;
    private readonly Action _onConfirm;
    private double _armedUntil;

    public Confirm(Rectangle rect, string label, string confirmLabel, Action onConfirm, Func<bool>? enabled = null,
                   int? size = null)
    {
        _button = new(rect, () => Armed ? confirmLabel : label, Click, enabled, () => Armed, size);
        _onConfirm = onConfirm;
    }

    private bool Armed => Clock.Now < _armedUntil;

    private void Click()
    {
        if (Armed)
        {
            _armedUntil = 0;
            _onConfirm();
        }
        else
            _armedUntil = Clock.Now + Seconds;
    }

    public bool Handle(InputEvent input) => _button.Handle(input);
    public void Draw(Painter painter) => _button.Draw(painter);
}

/// <summary>label ......  [-]  value  [+]</summary>
public class Stepper : IWidget
{
    private readonly string _label;
    private readonly Func<double> _get;
    private readonly Action<double> _set;
    private readonly double _step;
    private readonly double? _low, _high;
    private readonly Func<double, string> _show;
    private readonly Func<bool> _enabled;

    /// <param name="rect">Where it goes. The buttons are at the right end.</param>
    /// <param name="label">What it changes.</param>
    /// <param name="get">The current value.</param>
    /// <param name="set">Change the value.</param>
    /// <param name="step">How much a click changes it.</param>
    /// <param name="low">The lowest value. Null = no limit.</param>
    /// <param name="high">The highest value. Null = no limit.</param>
    /// <param name="show">How to show the value. Null = as it is.</param>
    /// <param name="enabled">Null = always.</param>
    public Stepper(Rectangle rect, string label, Func<double> get, Action<double> set, double step = 1,
                   double? low = null, double? high = null, Func<double, string>? show = null, Func<bool>? enabled = null)
    {
        (Rect, _label, _get, _set, _step, _low, _high) = (rect, label, get, set, step, low, high);
        _show = show ?? (value => value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        _enabled = enabled ?? (() => true);
        int h = rect.Height;
        Plus = new(rect.Right - h, rect.Top, h, h);
        ValueRect = new(Plus.Left - 90, rect.Top, 90, h);
        Minus = new(ValueRect.Left - h, rect.Top, h, h);
    }

    public Rectangle Rect { get; }
    public Rectangle Plus { get; protected init; }
    public Rectangle ValueRect { get; protected init; }
    public Rectangle Minus { get; protected init; }

    protected double? Low => _low;
    protected double? High => _high;
    protected Func<double> Get => _get;
    protected Func<double, string> Show => _show;

    /// <summary>Change the value by a number of steps.</summary>
    protected void Change(int steps) => Change(steps, _step);

    /// <summary>Change the value by a number of steps of a given size.</summary>
    protected void Change(int steps, double step)
    {
        // Rounded, because adding 0.05 over and over drifts
        double value = Math.Round(_get() + steps * step, 4, MidpointRounding.ToEven);
        value = Math.Min(_high ?? value, Math.Max(_low ?? value, value));
        if (value != _get())
            _set(value);
    }

    public virtual bool Handle(InputEvent input)
    {
        if (!_enabled())
            return false;
        foreach (var (rect, steps) in new[] { (Minus, -1), (Plus, 1) })
            if (input.Clicked(rect))
            {
                Change(steps);
                return true;
            }
        return false;
    }

    public virtual void Draw(Painter painter)
    {
        var settings = painter.Settings;
        bool enabled = _enabled();
        var colour = enabled ? settings.TextColour : settings.FaintTextColour;
        painter.Text(_label, (Rect.Left, Rect.Center.Y), colour: colour, anchor: Anchor.MidLeft);
        double value = _get();
        painter.DrawBox(Minus, "-", Boxes.Colours(settings, enabled && (_low == null || value > _low)));
        painter.DrawBox(Plus, "+", Boxes.Colours(settings, enabled && (_high == null || value < _high)));
        painter.Text(_show(value), ValueRect.Center, colour: colour, anchor: Anchor.Centre);
    }
}

/// <summary>label ......  [option][option][option], with the current one highlighted.</summary>
public sealed class Choice<T> : IWidget
{
    private const int Gap = 4;
    private readonly Rectangle _rect;
    private readonly string _label;
    private readonly Func<T> _get;
    private readonly Action<T> _set;
    private readonly Func<bool> _enabled;
    private readonly List<(T Value, string Name, Rectangle Rect)> _buttons = [];

    public Choice(Rectangle rect, string label, IReadOnlyList<(T Value, string Name)> options, Func<T> get, Action<T> set,
                  int optionWidth = 90, Func<bool>? enabled = null)
    {
        (_rect, _label, _get, _set, _enabled) = (rect, label, get, set, enabled ?? (() => true));
        int x = rect.Right - options.Count * optionWidth - (options.Count - 1) * Gap;
        foreach (var (value, name) in options)
        {
            _buttons.Add((value, name, new(x, rect.Top, optionWidth, rect.Height)));
            x += optionWidth + Gap;
        }
    }

    public bool Handle(InputEvent input)
    {
        if (!_enabled())
            return false;
        foreach (var (value, _, rect) in _buttons)
            if (input.Clicked(rect))
            {
                if (!Equals(value, _get()))
                    _set(value);
                return true;
            }
        return false;
    }

    public void Draw(Painter painter)
    {
        var settings = painter.Settings;
        bool enabled = _enabled();
        if (_label != "")
            painter.Text(_label, (_rect.Left, _rect.Center.Y), anchor: Anchor.MidLeft,
                         colour: enabled ? settings.TextColour : settings.FaintTextColour);
        var current = _get();
        foreach (var (value, name, rect) in _buttons)
            painter.DrawBox(rect, name, Boxes.Colours(settings, enabled, Equals(value, current)));
    }
}

/// <summary>Click to edit. Enter, or clicking somewhere else, keeps the change, and Esc cancels it.</summary>
public sealed class TextBox(Rectangle rect, Func<string> get, Action<string> onSubmit) : IWidget
{
    public bool Editing { get; set; }

    /// <summary>What's been typed so far.</summary>
    public string Draft { get; set; } = "";

    public bool Handle(InputEvent input)
    {
        if (input.IsLeftClick)
        {
            if (rect.Contains(input.Position))
            {
                if (!Editing)
                    (Editing, Draft) = (true, get());
                return true;
            }
            if (Editing)
                Commit();
            return false;       // whatever was clicked gets the click too
        }
        if (!Editing)
            return false;
        if (input.Kind == InputKind.Text)
        {
            Draft += input.Text;
            return true;
        }
        if (input.Kind != InputKind.KeyDown)
            return false;
        if (input.Key == Key.Enter)
            Commit();
        else if (input.Key == Key.Escape)
            Editing = false;
        else if (input.Key == Key.Backspace && Draft != "")
            Draft = Draft[..^(char.IsLowSurrogate(Draft[^1]) ? 2 : 1)];     // emoji are two chars long
        return true;
    }

    /// <summary>Keep what was typed, and stop editing.</summary>
    public void Commit()
    {
        Editing = false;
        if (Draft != get())
            onSubmit(Draft);
    }

    public void Draw(Painter painter)
    {
        var settings = painter.Settings;
        painter.Rect(settings.InputColour, rect, radius: 4);
        painter.Rect(Editing ? settings.ButtonActiveColour : settings.MidGrey, rect, 2, 4);
        painter.Text(Editing ? Draft + "|" : get(), (rect.Left + 8, rect.Center.Y), anchor: Anchor.MidLeft);
    }
}
