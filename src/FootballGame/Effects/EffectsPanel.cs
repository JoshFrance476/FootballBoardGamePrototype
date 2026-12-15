using FootballGame.Drawing;
using FootballGame.Effects;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame;

/// <summary>Sliders and presets for the effects, over the game, which carries on underneath. It's laid out in the
/// menus' 800 x 600 units, but against one side of the window.</summary>
internal sealed class EffectsPanel
{
    private const int Wide = 300, Margin = 10, Padding = 12, Row = 22, Small = 13;

    private readonly GameEffects _effects;
    private readonly Painter _painter;
    private readonly TextBox _name;
    private readonly List<IWidget> _widgets = [];
    private readonly List<(string Text, Point At)> _headings = [], _labels = [];
    private readonly List<IWidget> _effectWidgets = [];
    private readonly Point _messageAt;
    private readonly int _effectsTop;
    private Rectangle _box;
    private ScreenEffect? _open;        // the one showing its sliders
    private string _newName = "", _preset = "", _message = "";
    private bool _onLeft;

    public EffectsPanel(GameEffects effects, Painter painter)
    {
        (_effects, _painter) = (effects, painter);
        const int left = Margin + Padding, width = Wide - 2 * Padding;
        int y = Margin + Padding;
        Rectangle Part(int from, int wide, int high = Row) => new(left + from, y, wide, high);
        void Heading(string text) => _headings.Add((text, new(left, y + Row / 2)));

        Heading("Effects");
        _widgets.Add(new Button(Part(width - 148, 70), () => _onLeft ? "Move >" : "< Move", () => _onLeft = !_onLeft, size: Small));
        _widgets.Add(new Button(Part(width - 70, 70), "Close", () => _effects.ShowPanel(false), size: Small));
        y += Row + 8;
        var layer = effects.Layer;
        _widgets.Add(new Button(Part(0, width, 26), () => layer.On ? "Effects are on (F9)" : "Effects are off (F9)",
                                () => layer.On = !layer.On, active: () => layer.On, size: 14));
        y += 26 + 12;

        Heading("Presets");
        _widgets.Add(new Button(Part(width - 70, 70), "Reset", Reset, size: Small));
        y += Row + 6;
        // Stepping through them shows each straight away, to compare them
        _widgets.Add(new Button(Part(0, 24), "<", () => Step(-1), HasPresets, size: Small));
        _widgets.Add(new Button(Part(28, width - 126), () => _preset == "" ? "None chosen" : _preset, () => Use(_preset),
                                () => _preset != "", size: Small));
        _widgets.Add(new Button(Part(width - 94, 24), ">", () => Step(1), HasPresets, size: Small));
        _widgets.Add(new Confirm(Part(width - 66, 66), "Delete", "Sure?", Delete, () => _preset != "", Small));
        y += Row + 6;
        // The text box comes first, so a click on Save finishes the typing before it saves
        _name = new(Part(0, width - 70, 26), () => _newName, name => _newName = name);
        _widgets.Add(_name);
        _widgets.Add(new Button(Part(width - 66, 66, 26), "Save", Save, size: Small));
        y += 26 + 6;
        _messageAt = new(left, y + 8);
        _effectsTop = y + 18 + 6;
        ArrangeEffects();
    }

    /// <summary>Put the effects under the rest. Only one shows its sliders at a time, as there isn't room for them
    /// all.</summary>
    private void ArrangeEffects()
    {
        _effectWidgets.Clear();
        _labels.Clear();
        const int left = Margin + Padding, width = Wide - 2 * Padding;
        int y = _effectsTop;
        Rectangle Part(int from, int wide) => new(left + from, y, wide, Row);
        foreach (var effect in _effects.Layer.Effects)
        {
            bool open = effect == _open;
            _effectWidgets.Add(new Button(Part(0, 102), (open ? "- " : "+ ") + effect.Name, () => Open(open ? null : effect),
                                          size: 14));
            if (!effect.OnGround)       // those are always just for the pitch
                _effectWidgets.Add(new Button(Part(width - 170, 114), () => effect.PitchOnly ? "Just the pitch" : "Whole screen",
                                              () => effect.PitchOnly = !effect.PitchOnly, size: Small));
            _effectWidgets.Add(new Button(Part(width - 50, 50), () => effect.On ? "On" : "Off", () => Switch(effect),
                                          active: () => effect.On, size: Small));
            y += Row + 4;
            if (!open)
                continue;
            foreach (var setting in effect.Settings)
            {
                _labels.Add((setting.Name, new(left + 8, y + Row / 2)));
                // A slider leaves 70 for a label, which isn't enough for these, so they're drawn separately
                _effectWidgets.Add(new Slider(Part(30, width - 30), "", () => setting.Value, value => setting.Value = value,
                                              setting.Low, setting.High, show: _ => setting.Text));
                y += Row;
            }
            y += 8;
        }
        _box = new(Margin, Margin, Wide, y + Padding - 4 - Margin);
    }

    private void Open(ScreenEffect? effect)
    {
        _open = effect;
        ArrangeEffects();
    }

    /// <summary>Turn an effect on or off. Turning it on opens it, as its sliders are probably wanted next.</summary>
    private void Switch(ScreenEffect effect)
    {
        effect.On = !effect.On;
        if (effect.On)
            Open(effect);
    }


    /// <summary>The panel's layout, against the side of the window it's on.</summary>
    private View View
    {
        get
        {
            var menu = App.MenuView(_painter.Settings.ScreenSize, _painter.Size);
            return new(menu.Scale, _onLeft ? 0 : (int)(_painter.Size.X - (Wide + 2 * Margin) * menu.Scale), menu.Top);
        }
    }

    // --- What the buttons do ---

    private bool HasPresets() => _effects.Presets.Names().Count > 0;

    private void Reset()
    {
        foreach (var effect in _effects.Layer.Effects)
            effect.Reset();
        (_preset, _message) = ("", "Back to the starting settings");
    }

    private void Step(int by)
    {
        var names = _effects.Presets.Names().ToList();
        if (names.Count == 0)
            return;
        int at = names.IndexOf(_preset);
        Use(names[at < 0 ? (by > 0 ? 0 : names.Count - 1) : (at + by + names.Count) % names.Count]);
    }

    private void Use(string name)
    {
        if (_effects.Presets.Load(name))
        {
            (_newName, _effects.Layer.On) = (name, true);
            _message = $"Using {name}";
        }
        else
            _message = $"{name} can't be read";
        _preset = name;     // even if it can't be read, so the arrows can get past it
    }

    private void Save()
    {
        string name = _newName.Trim();
        if (Presets.Problem(name) is { } problem)
            _message = problem;
        else if (Try(() => _effects.Presets.Save(name)))
            (_preset, _message) = (name, $"Saved {name}");
    }

    private void Delete()
    {
        if (Try(() => _effects.Presets.Delete(_preset)))
            (_preset, _message) = ("", $"Deleted {_preset}");
    }

    /// <summary>Do something with a file. False, saying why, if it can't be done.</summary>
    private bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _message = error.Message;
            return false;
        }
    }

    // --- Input and drawing ---

    /// <summary>A copy, as a click can change them.</summary>
    private List<IWidget> AllWidgets() => [.. _widgets, .. _effectWidgets];

    /// <summary>Use an event, with its position in the window's pixels. True if it did.</summary>
    public bool Handle(InputEvent input)
    {
        if (input.HasPosition)
        {
            var at = View.FromPixels(input.Position);
            input = input with { Position = new((int)Math.Floor(at.X), (int)Math.Floor(at.Y)) };
        }
        bool typed = _name.Editing && input.Pressed(Key.Enter);
        using (_painter.Use(View))
            foreach (var widget in AllWidgets())
                if (widget.Handle(input))
                {
                    if (typed)
                        Save();
                    return true;
                }
        if (input.Pressed(Key.Escape))
        {
            _effects.ShowPanel(false);
            return true;
        }
        // Clicks on the panel itself mustn't reach the game behind it
        return input.Kind == InputKind.MouseDown && _box.Contains(input.Position);
    }

    public void Draw()
    {
        var settings = _painter.Settings;
        using (_painter.Use(View))
        {
            _painter.Rect(settings.FullTimePanelColour, _box, radius: settings.ButtonRadius);
            _painter.Rect(settings.TooltipBorderColour, _box, 1, settings.ButtonRadius);
            foreach (var (text, at) in _headings)
                _painter.Text(text, at, 17, anchor: Anchor.MidLeft, bold: true);
            foreach (var (text, at) in _labels)
                _painter.Text(text, at, 14, anchor: Anchor.MidLeft);
            foreach (var widget in AllWidgets())
                widget.Draw(_painter);
            if (_newName == "" && !_name.Editing)
                _painter.Text("Name for a new preset", (_box.Left + Padding + 8, _messageAt.Y - 27), 14,
                              settings.FaintTextColour, Anchor.MidLeft);
            _painter.Text(_painter.Fit(_message, Wide - 2 * Padding, Small), _messageAt, Small, settings.FaintTextColour,
                          Anchor.MidLeft);
        }
    }
}
