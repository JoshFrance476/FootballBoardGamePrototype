using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FootballGame.Effects;

/// <summary>A picture to draw on that isn't the window. It's kept from frame to frame, and only made again when
/// a different size is needed.</summary>
/// <param name="device">The graphics card.</param>
/// <param name="keeps">It keeps what's on it while something else is drawn on. Otherwise going back to it clears
/// it, which is quicker.</param>
internal sealed class Canvas(GraphicsDevice device, bool keeps = false) : IDisposable
{
    private RenderTarget2D? _target;

    public RenderTarget2D Get(Point size)
    {
        if (_target?.Bounds.Size != size)
        {
            _target?.Dispose();
            _target = new(device, size.X, size.Y, false, SurfaceFormat.Color, DepthFormat.None, 0,
                          keeps ? RenderTargetUsage.PreserveContents : RenderTargetUsage.DiscardContents);
        }
        return _target;
    }

    public void Dispose() => _target?.Dispose();
}
