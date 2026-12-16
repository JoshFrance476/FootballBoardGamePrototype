using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>A one-off match with the current settings: Play, who plays each team, the shirts of each team's players
/// and goalkeeper, and the formation (each player's starting tile and actions).</summary>
public sealed class QuickPlayScreen : Screen
{
    // The shirts: a label for each team, then its players' and its goalkeeper's side by side
    private const int ShirtWidth = 282, ShirtsLeft = 56, OutfieldLeft = 156, KeeperLeft = OutfieldLeft + ShirtWidth + 24;

    private string? _error;

    public QuickPlayScreen(App app) : base(app)
    {
        const int w = 280, h = 40, gap = 8, x = (Width - w) / 2, y = 100;
        Rectangle Row(int i) => new(x, y + i * (h + gap), w, h);

        Choice<string> Controller(Team team, int i) => new(
            new((Width - 520) / 2, y + i * (h + gap), 520, 36), $"{Settings.TeamNames[team]} played by",
            [("human", "Human"), ("ai", "Computer")], () => Settings.Controllers[team], value =>
            {
                Settings.Controllers[team] = value;
                Settings.Changed();
            });

        bool More() => App.Sprites.ShirtNames.Count > 1;
        IWidget[] Shirt(Team team, bool keeper, int top)
        {
            int left = keeper ? KeeperLeft : OutfieldLeft;
            return
            [
                new Button(new(left, top + 3, 40, 40), "<", () => NextShirt(team, keeper, -1), enabled: More),
                new ShirtPreview(App, new(left + 46, top, ShirtWidth - 92, 46), team, keeper),
                new Button(new(left + ShirtWidth - 40, top + 3, 40, 40), ">", () => NextShirt(team, keeper, 1), enabled: More),
            ];
        }

        IWidget[] Shirts(Team team, int top) =>
        [
            new RowLabel(new(ShirtsLeft, top, OutfieldLeft - ShirtsLeft - 8, 46), Settings.TeamNames[team]),
            .. Shirt(team, keeper: false, top),
            .. Shirt(team, keeper: true, top),
        ];

        Widgets.AddRange([
            new Button(Row(0), "Play", () => App.Push(new GameScreen(App)), enabled: () => _error == null),
            new Button(Row(1), "Formation", () => App.Push(new FormationScreen(App))),
            Controller(Team.Home, 3),
            Controller(Team.Away, 4),
            .. Shirts(Team.Home, 366),
            .. Shirts(Team.Away, 418),
            new Button(new(x, 482, w, h), "Back", Back),
        ]);
    }

    protected override string Title => "Quick play";

    /// <summary>The next (step 1) or previous (-1) shirt in assets/players/shirts for a team's players or
    /// its goalkeeper.</summary>
    private void NextShirt(Team team, bool keeper, int step)
    {
        var shirts = App.Sprites.ShirtNames;
        if (shirts.Count == 0)
            return;
        string current = App.Sprites.ShirtOr(Settings.ShirtsFor(keeper)[team]);
        int index = Math.Max(0, shirts.ToList().IndexOf(current));
        Settings.ShirtsFor(keeper)[team] = shirts[HexMath.Mod(index + step, shirts.Count)];
        Settings.Changed();
    }

    public override void Update() => _error = CheckSettings().Error;

    public override void Draw(Painter painter)
    {
        base.Draw(painter);
        painter.Text("Players", (OutfieldLeft + ShirtWidth / 2, 350), 16, anchor: Anchor.Centre, bold: true);
        painter.Text("Goalkeeper", (KeeperLeft + ShirtWidth / 2, 350), 16, anchor: Anchor.Centre, bold: true);
        if (_error != null)
            painter.Wrapped("Can't play yet: " + _error, new(40, 530, Width - 80, Height - 535), colour: Settings.ErrorColour);
    }
}

/// <summary>A row's label, on the left of its rect. Not clickable.</summary>
internal sealed class RowLabel(Rectangle rect, string label) : IWidget
{
    public bool Handle(InputEvent input) => false;

    public void Draw(Painter painter) => painter.Text(painter.Fit(label, rect.Width), (rect.Left, rect.Center.Y), anchor: Anchor.MidLeft);
}

/// <summary>A team's shirt, or its goalkeeper's, on show: its picture, facing the team's way at a whole scale so the pixels stay
/// sharp, and its name. Not clickable.</summary>
internal sealed class ShirtPreview(App app, Rectangle rect, Team team, bool keeper) : IWidget
{
    public bool Handle(InputEvent input) => false;

    public void Draw(Painter painter)
    {
        var settings = app.Settings;
        painter.Rect(settings.InputColour, rect, radius: 4);
        var sprites = app.Sprites;
        if (sprites.ShirtNames.Count == 0)
        {
            painter.Text("No shirts in assets/players/shirts", rect.Center, 14, settings.FaintTextColour, Anchor.Centre);
            return;
        }
        string name = sprites.ShirtOr(settings.ShirtsFor(keeper)[team]);
        var inner = rect;
        inner.Inflate(-3, -3);
        var box = painter.View.ToPixels(inner);
        int scale = Math.Max(1, box.Height / sprites.Player(name, Facing.Right).Size.Y);
        var picture = sprites.Player(name, settings.TeamFacing[team]);
        int width = picture.Size.X * scale, height = picture.Size.Y * scale;
        int left = box.Left + 4;
        int top = box.Top + box.Height / 2 - HexMath.FloorDiv(height, 2);
        painter.Picture(picture.Texture, new(left, top), scale);
        double textLeft = painter.View.FromPixels((left + width + 8, 0)).X;
        painter.Text(painter.Fit(name, rect.Right - 8 - textLeft, 18), (textLeft, rect.Center.Y), 18, anchor: Anchor.MidLeft);
    }
}
