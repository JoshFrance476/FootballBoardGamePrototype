using System.Buffers.Binary;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame;

/// <summary>The few things MonoGame doesn't do itself, asked of SDL, the library it runs on.
///
/// Mostly input. MonoGame only says which buttons are down at each frame, so a quick tap on a touchpad can
/// come and go unseen. SDL reports every press as it happens, in order, which is also what the Python
/// game used.</summary>
internal static unsafe partial class Sdl
{
    private const string Library = "SDL2";
    private static readonly Queue<InputEvent> Events = new();

    static Sdl() => NativeLibrary.SetDllImportResolver(typeof(Sdl).Assembly, Resolve);

    /// <summary>The library has a different file name on each system.</summary>
    private static nint Resolve(string name, Assembly assembly, DllImportSearchPath? path)
    {
        if (name != Library)
            return 0;
        string file = OperatingSystem.IsWindows() ? "SDL2.dll"
            : OperatingSystem.IsMacOS() ? "libSDL2-2.0.0.dylib" : "libSDL2-2.0.so.0";
        return NativeLibrary.Load(file, assembly, path);
    }

    [LibraryImport(Library)]
    private static partial void SDL_AddEventWatch(delegate* unmanaged[Cdecl]<void*, byte*, int> filter, void* data);

    [LibraryImport(Library)]
    private static partial void SDL_MaximizeWindow(nint window);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int SDL_ShowSimpleMessageBox(uint flags, string title, string message, nint window);

    // --- Input ---

    /// <summary>Start collecting input. Call once, when the window is open.</summary>
    public static void WatchInput() => SDL_AddEventWatch(&OnEvent, null);

    /// <summary>The next thing the player did, with its position in the window's pixels.</summary>
    public static bool NextInput(out InputEvent input) => Events.TryDequeue(out input);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnEvent(void* data, byte* raw)
    {
        Read(new ReadOnlySpan<byte>(raw, 56));      // the size of every SDL event
        return 1;
    }

    /// <summary>Take what's needed out of an SDL_Event. The offsets are from SDL_events.h.</summary>
    internal static void Read(ReadOnlySpan<byte> raw)
    {
        static int Number(ReadOnlySpan<byte> raw, int at) => BinaryPrimitives.ReadInt32LittleEndian(raw[at..]);
        switch (Number(raw, 0))
        {
            case 0x300 when raw[13] == 0:       // a key going down, not one repeating because it's held
                var key = (Key)Number(raw, 20);
                Events.Enqueue(new(InputKind.KeyDown, Key: key == KeypadEnter ? Key.Enter
                                                           : Enum.IsDefined(key) ? key : Key.Other));
                break;
            case 0x303:
                var text = raw.Slice(12, 32);
                Events.Enqueue(new(InputKind.Text, Text: Encoding.UTF8.GetString(text[..text.IndexOf((byte)0)])));
                break;
            case 0x400:
                Events.Enqueue(new(InputKind.MouseMove, new(Number(raw, 20), Number(raw, 24))));
                break;
            case 0x401 or 0x402:
                Events.Enqueue(new(Number(raw, 0) == 0x401 ? InputKind.MouseDown : InputKind.MouseUp,
                                   new(Number(raw, 20), Number(raw, 24)), raw[16]));
                break;
            case 0x403 when Number(raw, 20) != 0:
                Events.Enqueue(new(InputKind.Wheel, Wheel: Number(raw, 20)));
                break;
        }
    }

    private const Key KeypadEnter = (Key)0x40000058;

    // --- The window ---

    public static void Maximise(nint window) => SDL_MaximizeWindow(window);

    /// <summary>Show an error in a box. Works even when there's no window yet.</summary>
    public static void ShowError(string title, string message) => SDL_ShowSimpleMessageBox(0x10, title, message, 0);
}
