using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Sprites;

/// <summary>A picture drawn by code, and where its top-left corner goes from the field's, in pixels.</summary>
internal readonly record struct DrawnPicture(Texture2D Texture, Point Corner);

/// <summary>Pictures drawn by code, kept so they're only drawn again when something about them changes.</summary>
/// <typeparam name="TLook">Everything a picture depends on.</typeparam>
/// <param name="device">The graphics card.</param>
/// <param name="draw">Draws one.</param>
internal sealed class DrawnPictures<TLook>(GraphicsDevice device, Func<TLook, SmoothLines> draw) : IDisposable
    where TLook : struct, IEquatable<TLook>
{
    // Enough for two screens, one over the other. Moving a slider makes new ones all the time, so old ones have to go,
    // but not until they can't be waiting to be drawn this frame.
    private const int MostKept = 16;

    private readonly List<(TLook Look, DrawnPicture Picture)> _made = [];       // the oldest first

    public DrawnPicture Get(TLook look)
    {
        foreach (var each in _made)
            if (each.Look.Equals(look))
                return each.Picture;
        if (_made.Count == MostKept)
        {
            _made[0].Picture.Texture.Dispose();
            _made.RemoveAt(0);
        }
        var lines = draw(look);
        var picture = new DrawnPicture(lines.ToTexture(device), lines.Corner);
        _made.Add((look, picture));
        return picture;
    }

    public void Dispose()
    {
        foreach (var (_, picture) in _made)
            picture.Texture.Dispose();
        _made.Clear();
    }
}
