using FontStashSharp;
using Microsoft.Win32;

namespace FootballGame.Text;

/// <summary>The font the settings ask for, at any size, normal and bold.</summary>
internal sealed class Typeface : IDisposable
{
    private readonly FontFile _file;
    private readonly FontSystem _normal, _bold;
    private readonly Dictionary<(string Text, int Size, bool Bold), TextBounds> _measured = [];

    public Typeface(byte[] data)
    {
        _file = new(data);
        FontSystem System(bool bold)
        {
            var system = new FontSystem(new FontSystemSettings
            {
                FontLoader = new FontSource(_file, bold),
                TextShaper = new TextShaper(_file),
            });
            system.AddFont(data);
            return system;
        }
        (_normal, _bold) = (System(false), System(true));
    }

    /// <summary>Find the font called name: a .ttf or .otf file in the game's fonts folder, or else one
    /// installed on this computer.</summary>
    public static Typeface Find(string name, string fontsFolder)
    {
        string path = new[] { fontsFolder, Environment.GetFolderPath(Environment.SpecialFolder.Fonts) }
            .Where(Directory.Exists)
            .SelectMany(folder => new[] { ".ttf", ".otf" }.Select(type => Path.Combine(folder, name + type)))
            .FirstOrDefault(File.Exists)
            ?? Installed(name)
            ?? throw new Core.SettingsException($"Can't find the font {name} (FONT_NAME). Put {name}.ttf in {fontsFolder}, " +
                                                "or choose another font.");
        return new(File.ReadAllBytes(path));
    }

    /// <summary>A Windows font by the name it's listed under, which often isn't its file's name
    /// ("Times New Roman" is times.ttf).</summary>
    private static string? Installed(string name)
    {
        if (!OperatingSystem.IsWindows())
            return null;
        static string Plain(string text) => new([.. text.ToLowerInvariant().Where(char.IsLetterOrDigit)]);
        using var fonts = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts");
        foreach (string listed in fonts?.GetValueNames() ?? [])
            if (Plain(listed.Split('(')[0]) == Plain(name) && fonts!.GetValue(listed) is string file
                && Path.GetExtension(file).ToLowerInvariant() is ".ttf" or ".otf")
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), file);
        return null;
    }

    public SpriteFontBase Font(int size, bool bold) => (bold ? _bold : _normal).GetFont(size);

    public (int Ascent, int Height, int LineSize) Metrics(int size) => _file.Metrics(size);

    /// <summary>The space a line of text takes up, in pixels.</summary>
    public TextBounds Measure(string text, int size, bool bold)
    {
        if (_measured.TryGetValue((text, size, bold), out var bounds))
            return bounds;
        if (_measured.Count > 5000)     // text that keeps changing, like a score, mustn't pile up
            _measured.Clear();
        var (ascent, height, _) = _file.Metrics(size);
        int pen = 0, left = 0, right = 0, top = 0, bottom = 0;
        foreach (var letter in _file.Shape(text, size))
        {
            var glyph = _file.Glyph(letter.Id, size, bold);
            int x = (pen >> 6) + glyph.Left, y = ascent - glyph.Top;
            left = Math.Min(left, x);
            right = Math.Max(right, x + glyph.Width);
            top = Math.Min(top, y);
            bottom = Math.Max(bottom, y + glyph.Height);
            pen += letter.Advance;
        }
        right = Math.Max(right, pen >> 6);
        return _measured[(text, size, bold)] = new(right - left, Math.Max(height, bottom - top), -left, -top);
    }

    public void Dispose()
    {
        _normal.Dispose();
        _bold.Dispose();
        _file.Dispose();
    }
}

/// <param name="Width">Including any part of the letters that sticks out past the pen.</param>
/// <param name="Height">Usually the font's height, but more if a letter sticks out.</param>
/// <param name="Left">How far right of the left edge the pen starts.</param>
/// <param name="Top">How far down the top of the line starts.</param>
internal readonly record struct TextBounds(int Width, int Height, int Left, int Top);
