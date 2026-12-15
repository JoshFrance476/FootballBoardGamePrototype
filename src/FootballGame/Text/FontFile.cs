using System.Runtime.InteropServices;
using FreeTypeSharp;
using HarfBuzzSharp;
using static FreeTypeSharp.FT;

namespace FootballGame.Text;

/// <summary>One letter drawn at one size: how much each pixel is covered (0-255), and where it goes.</summary>
/// <param name="Left">From the pen position to the picture's left edge.</param>
/// <param name="Top">From the baseline up to the picture's top edge.</param>
/// <param name="Width">The picture's width.</param>
/// <param name="Height">The picture's height.</param>
/// <param name="Advance">How far the pen moves on, in 64ths of a pixel.</param>
/// <param name="Coverage">The picture, row by row.</param>
internal sealed record Glyph(int Left, int Top, int Width, int Height, int Advance, byte[] Coverage);

/// <summary>A font file, read by FreeType (which draws the letters) and HarfBuzz (which spaces them).
///
/// FontStashSharp's own way of drawing letters is blurrier and spaces them differently from the Python
/// game. These two libraries are what pygame uses, so with the same steps as pygame's text code
/// (SDL_ttf) the text comes out the same to the pixel.</summary>
internal sealed unsafe class FontFile : IDisposable
{
    private static readonly FT_LibraryRec_* Library = StartFreeType();

    private readonly GCHandle _data;
    private readonly FT_FaceRec_* _face;
    private readonly Blob _shaperData;
    private readonly Face _shaperFace;
    private readonly Font _shaper;
    private readonly int _unitsPerEm;
    private readonly Dictionary<(uint Id, int Size, bool Bold), Glyph> _glyphs = [];
    private int _size;

    public FontFile(byte[] data)
    {
        // Both libraries read from the data as they go, so it has to stay where it is until Dispose. The
        // same goes for HarfBuzz's blob and face: it crashes if they're let go while the font is in use.
        _data = GCHandle.Alloc(data, GCHandleType.Pinned);
        FT_FaceRec_* face;
        Check(FT_New_Memory_Face(Library, (byte*)_data.AddrOfPinnedObject(), data.Length, 0, &face));
        _face = face;
        _unitsPerEm = face->units_per_EM;

        _shaperData = new Blob(_data.AddrOfPinnedObject(), data.Length, MemoryMode.ReadOnly);
        _shaperFace = new Face(_shaperData, 0);
        _shaper = new Font(_shaperFace);
        _shaper.SetScale(_unitsPerEm, _unitsPerEm);             // answers in the font's own units
        _shaper.SetFunctionsOpenType();
    }

    private static FT_LibraryRec_* StartFreeType()
    {
        FT_LibraryRec_* library;
        Check(FT_Init_FreeType(&library));
        return library;
    }

    private static void Check(FT_Error error)
    {
        if (error != FT_Error.FT_Err_Ok)
            throw new InvalidOperationException($"FreeType couldn't read the font: {error}");
    }

    private void SetSize(int size)
    {
        if (size == _size)
            return;
        Check(FT_Set_Char_Size(_face, 0, size * 64, 0, 0));
        _size = size;
    }

    /// <summary>In pixels: from the top of a line to the baseline, the height of a line of text, and the
    /// distance from one line to the next.</summary>
    public (int Ascent, int Height, int LineSize) Metrics(int size)
    {
        SetSize(size);
        long scale = _face->size->metrics.y_scale;      // a 16.16 fixed-point number
        // To 64ths of a pixel, rounded with halves going away from zero, and then up to a whole pixel
        int Pixels(long units) => ((int)Math.Round(units * scale / 65536.0, MidpointRounding.AwayFromZero) + 63) >> 6;
        int ascent = Pixels(_face->ascender);
        return (ascent, ascent - Pixels(_face->descender), Pixels(_face->height));
    }

    public uint GlyphId(int codepoint) => FT_Get_Char_Index(_face, (nuint)codepoint);

    public Glyph Glyph(uint id, int size, bool bold)
    {
        if (_glyphs.TryGetValue((id, size, bold), out var glyph))
            return glyph;
        SetSize(size);
        Check(FT_Load_Glyph(_face, id, FT_LOAD.FT_LOAD_DEFAULT));
        Check(FT_Render_Glyph(_face->glyph, FT_Render_Mode_.FT_RENDER_MODE_NORMAL));
        var slot = _face->glyph;
        int width = (int)slot->bitmap.width, height = (int)slot->bitmap.rows;

        // Bold is drawn by smearing each letter to the right, a pixel at a time
        int extra = bold ? _face->size->metrics.y_ppem / 10 : 0;
        int full = width + extra;
        var coverage = new byte[full * height];
        for (int y = 0; y < height; y++)
        {
            var row = coverage.AsSpan(y * full, full);
            new Span<byte>(slot->bitmap.buffer + y * slot->bitmap.pitch, width).CopyTo(row);
            for (int i = 0; i < extra; i++)
                for (int x = full - 1; x > 0; x--)
                    row[x] = (byte)Math.Min(255, row[x] + row[x - 1]);
        }
        glyph = new(slot->bitmap_left, slot->bitmap_top, full, height, (int)slot->advance.x, coverage);
        return _glyphs[(id, size, bold)] = glyph;
    }

    /// <summary>The letters of a line of text, and how far the pen moves after each, in 64ths of a pixel.</summary>
    public List<(uint Id, int Cluster, int Advance)> Shape(string text, int size)
    {
        var letters = new List<(uint, int, int)>();
        if (text == "")
            return letters;
        using var buffer = new HarfBuzzSharp.Buffer();
        buffer.AddUtf16(text);
        buffer.GuessSegmentProperties();
        buffer.Direction = Direction.LeftToRight;
        _shaper.Shape(buffer);
        var found = buffer.GlyphInfos;
        var spaces = buffer.GlyphPositions;
        for (int i = 0; i < found.Length; i++)
        {
            // The letter's own width comes from FreeType, which fits it to whole pixels. HarfBuzz
            // adds the kerning (moving pairs like "To" closer together), which is rounded down.
            uint id = found[i].Codepoint;
            long kerning = spaces[i].XAdvance - _shaper.GetHorizontalGlyphAdvance(id);
            letters.Add((id, (int)found[i].Cluster,
                         Glyph(id, size, bold: false).Advance + (int)Math.Floor((double)kerning * size * 64 / _unitsPerEm)));
        }
        return letters;
    }

    public void Dispose()
    {
        _shaper.Dispose();
        _shaperFace.Dispose();
        _shaperData.Dispose();
        FT_Done_Face(_face);
        _data.Free();
    }
}
