using FootballGame.Core;

namespace FootballGame;

/// <summary>Dark mode. DARK_MODE_COLOURS lists colours to use instead of the normal ones while DARK_MODE
/// is on. They're swapped into the settings, and everything reads its colours from there as it draws, so
/// a change shows on the next frame.</summary>
public sealed class Theme
{
    private readonly Settings _settings;
    private readonly Dictionary<string, Colour> _normal = [];

    /// <param name="settings">Just loaded, so its colours are the normal ones.</param>
    public Theme(Settings settings)
    {
        _settings = settings;
        Reloaded();
    }

    /// <summary>The settings were just read from the file again, so their colours are the normal ones.</summary>
    public void Reloaded()
    {
        _normal.Clear();
        foreach (string name in _settings.DarkModeColours.Keys)
            _normal[name] = SettingsFile.GetColour(_settings, name);
        Apply();
    }

    public bool Dark
    {
        get => _settings.DarkMode;
        set
        {
            _settings.DarkMode = value;
            Apply();
        }
    }

    private void Apply()
    {
        foreach (var (name, normal) in _normal)
            SettingsFile.SetColour(_settings, name, Dark ? _settings.DarkModeColours[name] : normal);
    }
}
