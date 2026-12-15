using Microsoft.Xna.Framework;

namespace FootballGame;

/// <summary>The game's window. Only an empty one for now: the canvas, screen
/// stack and input come with the app shell (step 8 of the port).</summary>
public class App : Microsoft.Xna.Framework.Game
{
    public App()
    {
        _ = new GraphicsDeviceManager(this);   // registers itself with the game
        IsMouseVisible = true;
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.White);
        base.Draw(gameTime);
    }
}
