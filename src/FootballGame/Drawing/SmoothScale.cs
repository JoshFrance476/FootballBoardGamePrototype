using FootballGame.Sprites;
using Microsoft.Xna.Framework;

namespace FootballGame.Drawing;

/// <summary>pygame's transform.smoothscale, for shrinking a picture. The Python game uses it for button labels
/// too big for their button, so the same sums are done here to get the same pixels.
///
/// It shrinks across first, then down. Each new pixel is the average of the old pixels it covers, part
/// pixels counting in proportion. The colours aren't multiplied by their alpha first, as in pygame.
///
/// On a PC pygame uses its "SSE" version (transform.get_smoothscale_backend()), not its plain C one, and
/// they round differently. This copies the SSE one: fixed point with 14 bits after the point, the sums
/// kept in 16 bits, and a multiply that keeps only the top 16 bits of the answer. The spacing between
/// new pixels isn't cut to 16 bits, which matters when shrinking to a quarter or less.</summary>
internal static class SmoothScale
{
    private const int One = 0x4000;     // 1 in pygame's fixed point

    /// <summary>The picture shrunk to width x height. Neither may be bigger than the picture's own.</summary>
    public static Art Shrink(Art picture, int width, int height)
    {
        if (width > picture.Width || height > picture.Height)
            throw new ArgumentException("SmoothScale only shrinks pictures.");
        var across = width < picture.Width ? ShrinkAcross(picture, width) : picture;
        return height < across.Height ? ShrinkDown(across, height) : across;
    }

    /// <summary>SSE2's multiply that keeps the top half: two 16-bit numbers in, the top 16 bits of the
    /// 32-bit answer out.</summary>
    private static int HighHalf(int a, int b) => (ushort)a * (ushort)b >> 16;

    /// <summary>A 16-bit sum, as a signed number, squeezed into a byte the way SSE2's packus does.</summary>
    private static byte Saturate(int value) => (byte)Math.Clamp((int)(short)value, 0, 255);

    private static int Channel(Color colour, int c) => c switch { 0 => colour.R, 1 => colour.G, 2 => colour.B, _ => colour.A };

    private static Art ShrinkAcross(Art picture, int width)
    {
        var result = new Art(width, picture.Height);
        int space = One * picture.Width / width, recip = (ushort)(0x40000000 / space);
        Span<int> sum = stackalloc int[4], made = stackalloc int[4];
        for (int y = 0; y < picture.Height; y++)
        {
            sum.Clear();
            int counter = space, x = 0;
            for (int from = 0; from < picture.Width; from++)
            {
                var pixel = picture[from, y];
                if (counter > One)
                {
                    for (int c = 0; c < 4; c++)
                        sum[c] = (ushort)(sum[c] + Channel(pixel, c));
                    counter -= One;
                    continue;
                }
                // The part of this old pixel that finishes a new one, and what's left of it starts the next
                int fraction = One - counter;
                for (int c = 0; c < 4; c++)
                {
                    int shifted = Channel(pixel, c) << 2;
                    int total = (ushort)(HighHalf(shifted, counter) + sum[c]);
                    sum[c] = HighHalf(shifted, fraction);
                    made[c] = Saturate(HighHalf(total, recip));
                }
                if (x < width)
                    result[x++, y] = new((byte)made[0], (byte)made[1], (byte)made[2], (byte)made[3]);
                counter = space - fraction;
            }
        }
        return result;
    }

    private static Art ShrinkDown(Art picture, int height)
    {
        var result = new Art(picture.Width, height);
        int space = One * picture.Height / height, recip = (ushort)(0x40000000 / space);
        var sums = new int[picture.Width * 4];
        Span<int> made = stackalloc int[4];
        int counter = space, y = 0;
        for (int from = 0; from < picture.Height; from++)
        {
            if (counter > One)
            {
                for (int x = 0; x < picture.Width; x++)
                    for (int c = 0; c < 4; c++)
                        sums[x * 4 + c] = (ushort)(sums[x * 4 + c] + Channel(picture[x, from], c));
                counter -= One;
                continue;
            }
            int fraction = One - counter;
            for (int x = 0; x < picture.Width; x++)
            {
                for (int c = 0; c < 4; c++)
                {
                    int shifted = Channel(picture[x, from], c) << 2;
                    int total = (ushort)(HighHalf(shifted, counter) + sums[x * 4 + c]);
                    sums[x * 4 + c] = HighHalf(shifted, fraction);
                    made[c] = Saturate(HighHalf(total, recip));
                }
                if (y < height)
                    result[x, y] = new((byte)made[0], (byte)made[1], (byte)made[2], (byte)made[3]);
            }
            y++;
            counter = space - fraction;
        }
        return result;
    }
}
