namespace FootballGame.Effects;

/// <summary>A number that can be changed while the game runs. The panel makes a slider for each one, and
/// presets save them by name.</summary>
public sealed class EffectSetting(string name, double start, double low, double high, double step = 0.05,
                                  Func<double, string>? show = null)
{
    private double _value = start;

    public string Name { get; } = name;
    public double Start { get; } = start;
    public double Low { get; } = low;
    public double High { get; } = high;

    /// <summary>Kept between the limits, and to a whole number of steps.</summary>
    public double Value
    {
        get => _value;
        set => _value = double.IsFinite(value)
            ? Math.Clamp(Math.Round(Low + Math.Round((value - Low) / step) * step, 4), Low, High) : Start;
    }

    public string Text => show?.Invoke(Value) ?? Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
