using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Screens;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame;

/// <summary>Runs the window and a stack of screens. The top screen gets the input and is drawn, and Esc or
/// Back takes it off.
///
/// Everything is drawn at the window's real size (the monitor's in fullscreen) and never stretched, so
/// the pixel art stays crisp. The match lays itself out in pixels (its IsNative is true). The other
/// screens are laid out for 800 x 600 and drawn as big as fits, centred. A screen over another one (the
/// pause menu, a note box...) has it as its Under, and it's drawn dimmed behind.</summary>
public sealed class App : Microsoft.Xna.Framework.Game
{
    /// <summary>The biggest a window starts at.</summary>
    private static readonly Point WindowSize = new(1920, 1080);

    private readonly GraphicsDeviceManager _graphics;
    private readonly List<Screen> _stack = [];
    private Painter? _painter;
    private Sprites.SpriteLibrary? _sprites;
    private GameEffects? _effects;       // null = none: take this out, and where it's used, to remove them
    private PolishPanel? _polish;
    private Point _mouse;       // in the window's pixels

    private readonly bool _hidden;

    /// <param name="folder">The folder with the game's files in.</param>
    /// <param name="settings">The settings, which the menus change.</param>
    /// <param name="hidden">For tests: no window to see, no input, and no screen to start with.</param>
    /// <param name="assets">The art and fonts. Null = the assets folder in the game's folder.</param>
    /// <param name="replays">Where finished matches are saved. Null = the replays folder in the game's folder.</param>
    /// <param name="settingsFile">Where Save writes the settings. Null = settings.json in the game's folder.</param>
    public App(string folder, Settings settings, bool hidden = false, string? assets = null, string? replays = null,
               string? settingsFile = null)
    {
        _hidden = hidden;
        Folder = folder;
        SettingsPath = settingsFile ?? Path.Combine(folder, "settings.json");
        AssetsFolder = assets ?? Path.Combine(folder, "assets");
        Replays = new(replays ?? Path.Combine(folder, "replays"));
        Settings = settings;
        Theme = new(settings);
        _graphics = new(this) { HardwareModeSwitch = false };    // fullscreen at the monitor's own size
        IsMouseVisible = true;
        IsFixedTimeStep = true;                                  // 60 updates a second
        Window.AllowUserResizing = true;
        Window.Title = "Football Board Game Prototype";
    }

    /// <summary>The folder with the game's files in.</summary>
    public string Folder { get; }
    public string AssetsFolder { get; }
    /// <summary>The settings file, which Save writes and Reload reads.</summary>
    public string SettingsPath { get; }
    /// <summary>The replay files.</summary>
    public ReplayFiles Replays { get; }
    public Settings Settings { get; }
    public Theme Theme { get; }
    public Painter Painter => _painter!;

    /// <summary>The screen effects. Null = there aren't any: a hidden app has none unless a test gives it some.</summary>
    internal GameEffects? Effects { get => _effects; set => _effects = value; }

    /// <summary>How the effects bend the pitch, for the screens that show it tilted. Null = it's flat.</summary>
    internal FootballGame.Effects.Bend? Bend => _effects?.Layer.Bend;
    /// <summary>The art.</summary>
    public Sprites.SpriteLibrary Sprites => _sprites!;

    // --- The stack of screens ---

    private Ranking? _ranking;

    /// <summary>The ranking ladder (menu.ladder): made on first use, and started again if the settings it was made
    /// from have changed. Rankings aren't saved, so a new ladder starts each time the game does.</summary>
    public Ranking Ladder()
    {
        if (_ranking == null || _ranking.OutOfDate)
            _ranking = new Ranking(Settings);
        return _ranking;
    }

    public Screen? Top => _stack.Count > 0 ? _stack[^1] : null;

    public void Push(Screen screen) => _stack.Add(screen);

    public void Pop()
    {
        _stack.RemoveAt(_stack.Count - 1);
        if (_stack.Count == 0)
            Quit();
    }

    public void Quit() => Exit();

    // --- The window ---

    // Players without a valid shirt number get a free one, and players without a look, or whose look isn't in the
    // art any more, get a random one. They count as unsaved changes.
    private void FillPlayers()
    {
        SettingsEditing.AssignNumbers(Settings, Random.Shared);
        FootballGame.Sprites.Looks.Fill(Settings, Sprites, Random.Shared);
    }

    /// <summary>Throw away every edit: read the settings file again. Throws SettingsException, changing nothing,
    /// if it can't be read.</summary>
    public void RevertSettings()
    {
        SettingsEditing.Revert(Settings, SettingsPath);
        Theme.Reloaded();
        FillPlayers();
    }

    protected override void Initialize()
    {
        base.Initialize();
        _painter = new(GraphicsDevice, Settings, Path.Combine(AssetsFolder, "fonts"));
        _sprites = new(GraphicsDevice, AssetsFolder);
        FillPlayers();
        _polish = new(this);
        if (_hidden)
            return;
        Sdl.WatchInput();
        OpenWindow();
        _effects = new(this, Path.Combine(Folder, "effects"));
        Push(new MainMenu(this));
    }

    private void OpenWindow()
    {
        if (Settings.Fullscreen)
            SetFullscreen(true);
        else if (SetWindowed() != WindowSize)       // the monitor's too small for a full-size window
            Sdl.Maximise(Window.Handle);
    }

    /// <summary>Make it a window, as big as fits with room for the taskbar and title bar. Returns its size.</summary>
    private Point SetWindowed()
    {
        var desktop = _graphics.GraphicsDevice.Adapter.CurrentDisplayMode;
        var size = new Point(Math.Min(WindowSize.X, (int)(desktop.Width * 0.95)),
                             Math.Min(WindowSize.Y, (int)(desktop.Height * 0.88)));
        (_graphics.PreferredBackBufferWidth, _graphics.PreferredBackBufferHeight) = (size.X, size.Y);
        _graphics.IsFullScreen = false;
        _graphics.ApplyChanges();
        return size;
    }

    public void SetFullscreen(bool on)
    {
        Settings.Fullscreen = on;
        if (!on)
        {
            SetWindowed();
            return;
        }
        var desktop = _graphics.GraphicsDevice.Adapter.CurrentDisplayMode;
        (_graphics.PreferredBackBufferWidth, _graphics.PreferredBackBufferHeight) = (desktop.Width, desktop.Height);
        _graphics.IsFullScreen = true;
        _graphics.ApplyChanges();
    }

    public void ToggleFullscreen() => SetFullscreen(!Settings.Fullscreen);

    // --- Where things are ---

    /// <summary>The view for a menu screen: its 800 x 600 layout as big as fits the canvas, centred.</summary>
    internal static View MenuView(Pair layout, Point canvas)
    {
        double scale = Math.Min((double)canvas.X / layout.X, (double)canvas.Y / layout.Y);
        int width = (int)Math.Round(layout.X * scale, MidpointRounding.ToEven);
        int height = (int)Math.Round(layout.Y * scale, MidpointRounding.ToEven);
        return new((double)width / layout.X, (canvas.X - width) / 2, (canvas.Y - height) / 2);
    }

    /// <summary>The view a screen is drawn in. Its input and updates use it too, so they agree with what's
    /// drawn about how big things are.</summary>
    private View ViewFor(Screen screen) =>
        screen.IsNative ? View.Pixels : MenuView(Settings.ScreenSize, Painter.Size);

    private Point ToScreen(Point window, Screen screen)
    {
        var (x, y) = ViewFor(screen).FromPixels(window);
        return new((int)Math.Floor(x), (int)Math.Floor(y));
    }

    /// <summary>Where the mouse is on the top screen, in its layout units.</summary>
    public Point MousePosition => Top is { } top ? ToScreen(_mouse, top) : _mouse;

    // --- Each frame ---

    /// <summary>Give something the player did to the top screen, in its own layout.</summary>
    internal void Dispatch(InputEvent input)
    {
        if (input.HasPosition)
            _mouse = input.Position;
        if (input.Pressed(Key.F11))
            ToggleFullscreen();
        else if (_polish!.Handle(input))
            return;
        else if (_effects?.Handle(input) == true)
            return;
        else if (Top is { } top)
            using (Painter.Use(ViewFor(top)))
                top.Handle(input.HasPosition ? input with { Position = ToScreen(input.Position, top) } : input);
    }

    protected override void Update(GameTime gameTime)
    {
        FollowWindowSize();
        while (Sdl.NextInput(out var input))
            Dispatch(input);
        if (Top is { } top)
            using (Painter.Use(ViewFor(top)))
                top.Update();
        base.Update(gameTime);
    }

    private void FollowWindowSize() =>
        Painter.Size = new(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);

    protected override void Draw(GameTime gameTime)
    {
        FollowWindowSize();
        if (_effects != null)
            _effects.Draw(Paint);
        else
            Paint();
        _polish!.Draw();        // over the effects, so it stays sharp
        base.Draw(gameTime);
    }

    /// <summary>Draw the top screen, and any screens it's over.</summary>
    internal void Paint()
    {
        if (Top is not { } top)
            return;
        GraphicsDevice.Clear(Color.Black);
        Painter.Begin();
        Paint(top);
        Painter.End();
    }

    private void Paint(Screen screen)
    {
        if (screen.Under is { } under)
        {
            Paint(under);
            Painter.Fill(Settings.FullTimeShade);       // dim it
        }
        else
            Painter.Fill(Settings.BackgroundColour);
        using (Painter.Use(ViewFor(screen)))
            screen.Draw(Painter);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _effects?.Dispose();
            _painter?.Dispose();
            _sprites?.Dispose();
        }
        base.Dispose(disposing);
    }
}
