using System.Text.Json;
using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Screens;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Tests;

/// <summary>The widgets, text and screens against the Python game's.</summary>
[Collection("app")]
public sealed class UiTests(RunningApp running)
{
    private static readonly JsonElement Recorded =
        JsonDocument.Parse(File.ReadAllText(ReferenceData.TestDataPath("ui"))).RootElement;

    private static string Picture(string name) =>
        Path.Combine(Path.GetDirectoryName(ReferenceData.TestDataPath("ui"))!, "ui", name + ".png");

    [Theory, InlineData("widgets_1920", 1920, 1009), InlineData("widgets_1280", 1280, 720), InlineData("widgets_800", 800, 600)]
    public void WidgetsLookLikePythons(string name, int width, int height) => running.With(app =>
    {
        app.Push(new WidgetPage(app));
        RunningApp.AssertLooksLike(app, Picture(name), allowed: 20);
    }, size: new(width, height));

    [Fact]
    public void DarkModeLooksLikePythons() => running.With(app =>
    {
        app.Push(new WidgetPage(app));
        RunningApp.AssertLooksLike(app, Picture("widgets_dark"), allowed: 20);
    }, settings => settings.DarkMode = true, new(1500, 900));

    [Fact]
    public void ScreensOverOthersLookLikePythons() => running.With(app =>
    {
        app.Push(new WidgetPage(app));
        app.Push(new NoteScreen(app, "Add a timestamp", "A note", _ => { }, app.Top!));
        RunningApp.AssertLooksLike(app, Picture("note"), allowed: 20);
        app.Theme.Dark = true;
        RunningApp.AssertLooksLike(app, Picture("note_dark"), allowed: 20);
        app.Theme.Dark = false;
        RunningApp.AssertLooksLike(app, Picture("note"), allowed: 20);
    }, size: new(1920, 1009));

    /// <summary>All but the buttons with new names, or that lead somewhere that isn't ported yet.</summary>
    [Fact]
    public void MainMenuLooksLikePythons() => running.With(app =>
    {
        app.Push(new MainMenu(app));
        app.Top!.Update();
        RunningApp.AssertLooksLike(app, Picture("main_menu_dark"), allowed: 20, new Rectangle(540, 120, 420, 468));
    }, settings => settings.DarkMode = true, new(1500, 900));

    [Fact]
    public void TextTakesTheSameSpaceAsInPython() => running.With(app =>
    {
        string[] texts = [.. Recorded.GetProperty("texts").EnumerateArray().Select(text => text.GetString()!)];
        var wrong = new List<string>();
        foreach (var row in Recorded.GetProperty("sizes").EnumerateArray())
        {
            int size = row[1].GetInt32();
            bool bold = row[2].GetBoolean();
            using var _ = app.Painter.Use(new View(row[0].GetDouble(), 0, 0));
            Assert.Equal((row[3].GetInt32(), row[4].GetInt32()), (app.Painter.FontHeight(size), app.Painter.LineSize(size)));
            for (int i = 0; i < texts.Length; i++)
            {
                var expected = new Point(row[5][i][0].GetInt32(), row[5][i][1].GetInt32());
                var actual = app.Painter.TextSize(texts[i], size, bold);
                if (actual != expected)
                    wrong.Add($"{row[0]} x {size} {(bold ? "bold " : "")}\"{texts[i]}\": {actual}, not {expected}");
            }
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} wrong:\n{string.Join("\n", wrong)}");
    });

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

    /// <summary>The same 3,000 random clicks, drags, keys and letters do the same things.</summary>
    [Fact]
    public void WidgetsReactLikePythons() => running.With(app =>
    {
        var page = new WidgetPage(app);
        app.Push(page);
        int step = 0;
        foreach (var input in Recorded.GetProperty("input").EnumerateArray())
        {
            Point At() => new(input.GetProperty("pos")[0].GetInt32(), input.GetProperty("pos")[1].GetInt32());
            app.Dispatch(input.GetProperty("kind").GetString() switch
            {
                "down" => new(InputKind.MouseDown, At(), input.GetProperty("button").GetInt32()),
                "up" => new(InputKind.MouseUp, At(), input.GetProperty("button").GetInt32()),
                "move" => new(InputKind.MouseMove, At()),
                "wheel" => new(InputKind.Wheel, Wheel: input.GetProperty("wheel").GetInt32()),
                "key" => new(InputKind.KeyDown, Key: Enum.Parse<Key>(input.GetProperty("key").GetString()!)),
                _ => new(InputKind.Text, Text: input.GetProperty("text").GetString()!),
            });
            var after = input.GetProperty("after");
            string where = $"step {step++}: {input}";
            Assert.True(after[0].GetDouble() == page.Int && after[1].GetDouble() == page.Chance, where);
            Assert.True(after[2].GetString() == page.Choice && after[3].GetBoolean() == page.Grid
                        && after[4].GetBoolean() == page.On && after[5].GetString() == page.Words
                        && after[6].GetInt32() == page.Clicks, where);
            Assert.True(after[7].GetBoolean() == page.Box.Editing && after[8].GetString() == page.Box.Draft, where);
            Assert.True(after[9].GetInt32() == page.List.Scroll && after[11].GetInt32() == page.List.Thumb()!.Value.Top
                        && after[12].GetInt32() == page.Short.Scroll, where);
            Assert.True(after[13].GetInt32() == page.List.RowAt(new(600, 333)) && after[14].GetInt32() == page.List.RowTop(2), where);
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
