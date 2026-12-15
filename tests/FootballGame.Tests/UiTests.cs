using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Screens;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Tests;

/// <summary>The widgets, fonts and input.</summary>
[Collection("app")]
public sealed class UiTests(RunningApp running)
{
    /// <summary>The font stays readable: it once crashed the game some time after it was opened, when the
    /// memory it was reading from was cleared up.</summary>
    [Fact]
    public void FontsLastAsLongAsTheGame() => running.With(app =>
    {
        app.Push(new MainMenu(app));
        for (int i = 0; i < 40; i++)
        {
            app.Painter.Size = new(800 + 20 * i, 600 + 15 * i);     // a new font size each time
            app.Paint();
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    });

    // --- The app ---

    [Fact]
    public void TheTopScreenGetsTheInput() => running.With(app =>
    {
        app.Push(new WidgetPage(app));
        var saved = new List<string>();
        void Note(string start) => app.Push(new NoteScreen(app, "Note", start, saved.Add, app.Top!));
        void Type(string text) => app.Dispatch(new(InputKind.Text, Text: text));
        void Press(Key key) => app.Dispatch(new(InputKind.KeyDown, Key: key));

        Note("");
        Type(" one ");
        Press(Key.Enter);
        Assert.Equal(["one"], saved);
        Assert.IsType<WidgetPage>(app.Top);

        Note("two");
        Press(Key.Backspace);
        Press(Key.Escape);                                              // cancels
        Assert.IsType<WidgetPage>(app.Top);
        Note("as it was");
        Press(Key.Enter);                                               // nothing new to save: just closes
        Assert.IsType<WidgetPage>(app.Top);
        Note("");
        Press(Key.Enter);
        Assert.IsType<WidgetPage>(app.Top);
        Note("three");
        app.Dispatch(new(InputKind.MouseDown, new(640, 360), 1));       // on the panel: stays open
        Assert.IsType<NoteScreen>(app.Top);
        app.Dispatch(new(InputKind.MouseDown, new(5, 5), 1));           // outside it: cancels
        Assert.IsType<WidgetPage>(app.Top);
        Assert.Equal(["one"], saved);
    });

    /// <summary>Setting a value marks the settings as changed, so a click at the limit mustn't.</summary>
    [Fact]
    public void SteppersOnlySetNewValues()
    {
        var set = new List<double>();
        var stepper = new Stepper(new(0, 0, 300, 30), "Goals", () => 9, set.Add, 1, 0, 9);
        stepper.Handle(new(InputKind.MouseDown, stepper.Plus.Center, 1));
        Assert.Empty(set);
        stepper.Handle(new(InputKind.MouseDown, stepper.Minus.Center, 1));
        Assert.Equal([8], set);
    }

    [Fact]
    public void ConfirmNeedsTwoClicksInTime() => running.With(_ =>
    {
        int done = 0;
        var confirm = new Confirm(new(0, 0, 10, 10), "Delete", "Sure?", () => done++);
        var click = new InputEvent(InputKind.MouseDown, new(5, 5), 1);
        confirm.Handle(click);
        Assert.Equal(0, done);
        confirm.Handle(click);
        Assert.Equal(1, done);
        confirm.Handle(click);
        Clock.Skipped += 3.1;                                           // too late
        confirm.Handle(click);
        Assert.Equal(1, done);
    });

    [Fact]
    public void ReadsSdlsEvents()
    {
        static void Send(int type, params (int At, int Value)[] numbers)
        {
            var raw = new byte[56];
            foreach (var (at, value) in numbers.Prepend((0, type)))
                BitConverter.GetBytes(value).CopyTo(raw, at);
            Sdl.Read(raw);
        }
        Send(0x401, (16, 1), (20, 300), (24, -4));
        Send(0x402, (16, 3), (20, 5), (24, 6));
        Send(0x403, (20, -2));
        Send(0x300, (12, 1), (20, 0x40000058));                 // Enter on the number pad
        Send(0x300, (12, 1 + (1 << 8)), (20, 13));              // a held key repeating: ignored
        Send(0x300, (12, 1), (20, 'q'));
        Send(0x303, (12, 0xA9C3));                              // "é" in UTF-8
        var found = new List<InputEvent>();
        while (Sdl.NextInput(out var input))
            found.Add(input);
        Assert.Equal([
            new(InputKind.MouseDown, new(300, -4), 1), new(InputKind.MouseUp, new(5, 6), 3), new(InputKind.Wheel, Wheel: -2),
            new(InputKind.KeyDown, Key: Key.Enter), new(InputKind.KeyDown, Key: Key.Other), new(InputKind.Text, Text: "é"),
        ], found);
    }
}
