using Microsoft.Xna.Framework;

namespace FootballGame.Ui;

public enum InputKind { MouseDown, MouseUp, MouseMove, Wheel, KeyDown, Text }

/// <summary>The keys the game uses. The values are SDL's.</summary>
public enum Key
{
    Other = 0,
    Backspace = 8, Enter = 13, Escape = 27, Space = 32,
    F8 = 0x40000041, F9 = 0x40000042, F10 = 0x40000043, F11 = 0x40000044,
    Home = 0x4000004A, PageUp = 0x4000004B, End = 0x4000004D, PageDown = 0x4000004E,
    Right = 0x4000004F, Left = 0x40000050, Down = 0x40000051, Up = 0x40000052,
}

/// <summary>Something the player did.</summary>
/// <param name="Kind">What it was. The rest is only set for the kinds it makes sense for.</param>
/// <param name="Position">Where the mouse was. Screens get it in their own layout units.</param>
/// <param name="Button">1 left, 2 middle, 3 right.</param>
/// <param name="Wheel">Notches turned: positive is away from the player, which scrolls up.</param>
/// <param name="Key">The key pressed.</param>
/// <param name="Text">What was typed.</param>
public readonly record struct InputEvent(InputKind Kind, Point Position = default, int Button = 0, int Wheel = 0,
                                         Key Key = Key.Other, string Text = "")
{
    public bool IsLeftClick => Kind == InputKind.MouseDown && Button == 1;
    public bool IsLeftRelease => Kind == InputKind.MouseUp && Button == 1;

    /// <summary>The left button was pressed on this rect.</summary>
    public bool Clicked(Rectangle rect) => IsLeftClick && rect.Contains(Position);

    public bool Pressed(Key key) => Kind == InputKind.KeyDown && Key == key;

    public bool HasPosition => Kind is InputKind.MouseDown or InputKind.MouseUp or InputKind.MouseMove;
}
