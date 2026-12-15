using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Screens;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Tests;

/// <summary>A page with every kind of widget on it. The same as WidgetPage in record_ui.py.</summary>
internal sealed class WidgetPage : Screen
{
    public double Int = 3, Chance = 0.45;
    public string Choice = "ai", Words = "Hello";
    public bool Grid = true, On;
    public int Clicks;
    public readonly ScrollList List = new(new(560, 300, 200, 150), 34, () => 11);
    public readonly ScrollList Short = new(new(560, 470, 200, 60), 20, () => 3);
    public readonly TextBox Box;

    public WidgetPage(App app) : base(app)
    {
        void Click() => Clicks++;
        Box = new(new(40, 300, 300, 36), () => Words, value => Words = value);
        Widgets.AddRange([
            new Button(new(40, 80, 150, 34), "Plain", Click),
            new Button(new(200, 80, 150, 34), "Disabled", Click, enabled: () => false),
            new Button(new(360, 80, 150, 34), () => $"Clicks {Clicks}", Click, active: () => Clicks % 2 == 1),
            new Button(new(520, 80, 120, 34), "A label much too long to fit", Click),
            new Button(new(650, 80, 120, 26), "Small", Click, size: 13),
            new Stepper(new(40, 130, 520, 36), "Whole number", () => Int, value => Int = value, 1, 0, 9),
            new Stepper(new(40, 172, 520, 36), "Chance", () => Chance, value => Chance = value, 0.05, 0, 1, Percent.Of),
            new Stepper(new(570, 172, 220, 30), "Off", () => 2, value => Int = value, enabled: () => false),
            new Choice<string>(new(40, 214, 520, 36), "Played by", [("human", "Human"), ("ai", "Computer")],
                               () => Choice, value => Choice = value),
            new Choice<bool>(new(40, 256, 520, 36), "", [(true, "Show"), (false, "Hide")], () => Grid, value => Grid = value, 60),
            new Toggle(new(570, 214, 120, 36), "Toggle", () => On, value => On = value),
            Box, new ListWidget(List), new ListWidget(Short),
        ]);
    }

    private sealed class ListWidget(ScrollList list) : IWidget
    {
        public bool Handle(InputEvent input) => list.Handle(input);
        public void Draw(Painter painter) => list.DrawBar(painter);
    }

    protected override string Title => "Widgets & things";

    protected override void Back()
    {
    }

    public override void Draw(Painter painter)
    {
        base.Draw(painter);
        painter.Clip(List.Rect);
        for (int index = 0; index < 11; index++)
        {
            int top = List.RowTop(index);
            bool bold = index % 2 == 0;
            painter.Rect(Settings.StripeColour, new(560, top, 180, 30), radius: 6);
            painter.Text(painter.Fit($"Row {index} is quite long to fit", 160, 15, bold), (568, top + 5), 15, bold: bold);
        }
        painter.Clip(null);

        string[] tags = [.. Settings.TagColours.Keys];
        painter.DrawPills(tags, new(40, 360));
        painter.DrawPills(tags[..3], new(540, 390), 14, fromRight: true, faded: true);
        painter.DrawPill(new(40, 380, 70, 22), "pass", 14, outline: true);
        painter.DrawPill(new(120, 380, 70, 22), "");
        painter.Wrapped("Some longer text that has to wrap.\nAnd a second paragraph, which doesn't all fit in the " +
                        "space that there is for it here: \"AVATAR To.\"", new(40, 410, 300, 80), 16, Settings.ErrorColour);
        painter.Circle(Settings.BallColour, (400, 450), 8);
        painter.Circle(Settings.Black, (400, 450), 8, 1);
        painter.Circle(Settings.Red, (440, 450), 12, 3);
        painter.Polygon(Settings.Blue, [(380, 490), (400.5, 480.2), (421, 490), (421, 513), (400.5, 523), (380, 513)]);
        painter.Polygon(Settings.Yellow, [(440, 490), (460, 480), (481, 490), (481, 513), (460, 523), (440, 513)], 3);
        painter.Line(Settings.Red, (40, 560), (200, 530), 2);
        painter.Lines(Settings.Blue, true, [(220, 560), (300, 530), (340, 570)], 1);
        painter.Text("Bold, centred", (460, 560), 26, Settings.Blue, Anchor.Centre, bold: true);
    }
}
