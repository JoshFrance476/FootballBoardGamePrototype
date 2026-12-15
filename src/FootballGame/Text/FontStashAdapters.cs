using FontStashSharp.Interfaces;

namespace FootballGame.Text;

// These plug a FontFile into FontStashSharp, which keeps the letters in a texture and draws them.

/// <summary>Gives FontStashSharp the letters' pictures.</summary>
internal sealed class FontSource(FontFile file, bool bold) : IFontSource, IFontLoader
{
    public IFontSource Load(byte[] data) => this;

    public void GetMetricsForSize(float fontSize, out int ascent, out int descent, out int lineHeight)
    {
        var (above, height, line) = file.Metrics((int)fontSize);
        (ascent, descent, lineHeight) = (above, above - height, line);
    }

    public int? GetGlyphId(int codepoint) => (int)file.GlyphId(codepoint);

    public void GetGlyphMetrics(int glyphId, float fontSize, out int advance, out int x0, out int y0, out int x1, out int y1)
    {
        var glyph = file.Glyph((uint)glyphId, (int)fontSize, bold);
        (advance, x0, y0) = (glyph.Advance >> 6, glyph.Left, -glyph.Top);
        (x1, y1) = (x0 + glyph.Width, y0 + glyph.Height);
    }

    public void RasterizeGlyphBitmap(int glyphId, float fontSize, byte[] buffer, int startIndex,
                                     int outWidth, int outHeight, int outStride)
    {
        var glyph = file.Glyph((uint)glyphId, (int)fontSize, bold);
        for (int y = 0; y < glyph.Height; y++)
            Array.Copy(glyph.Coverage, y * glyph.Width, buffer, startIndex + y * outStride, glyph.Width);
    }

    public void RasterizeGlyphSDF(int glyphId, float fontSize, byte[] buffer, int startIndex, int outStride, byte edge, float scale) =>
        throw new NotSupportedException();      // another way of drawing letters, which isn't used

    public int GetGlyphKernAdvance(int previous, int glyphId, float fontSize) => 0;     // the shaper does it

    public float CalculateScaleForTextShaper(float fontSize) => 1;

    public void Dispose()
    {
    }
}

/// <summary>Tells FontStashSharp which letters a line of text has, and where each goes.</summary>
internal sealed class TextShaper(FontFile file) : ITextShaper
{
    public int RegisterTtfFont(byte[] data) => 0;

    public void RemoveFont(int id)
    {
    }

    public ShapedText Shape(string text, float fontSize, ITextShapingInfoProvider provider)
    {
        // Letters are drawn on whole pixels: each goes where the pen is, rounded down
        int pen = 0;
        var glyphs = file.Shape(text, (int)fontSize).Select(letter =>
        {
            int start = pen >> 6;
            pen += letter.Advance;
            return new ShapedGlyph
            {
                GlyphId = (int)letter.Id, Cluster = letter.Cluster, XAdvance = (pen >> 6) - start,
            };
        });
        return new ShapedText { Glyphs = [.. glyphs], OriginalText = text, FontSize = fontSize };
    }

    public void Dispose()
    {
    }
}
