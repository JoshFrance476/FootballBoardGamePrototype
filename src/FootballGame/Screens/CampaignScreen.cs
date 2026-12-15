using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>The campaign: climb the rankings with your team (the Home team). Challenge opens the rankings table,
/// Team edits your players (the Formation screen with just the Home side), Exit goes back.</summary>
public sealed class CampaignScreen : Screen
{
    public CampaignScreen(App app) : base(app)
    {
        const int w = 280, h = 40, gap = 8, x = (Width - w) / 2, y = 120;
        Rectangle Row(int i) => new(x, y + i * (h + gap), w, h);
        Widgets.AddRange([
            new Button(Row(0), "Challenge", () => app.Push(new RankingsScreen(app))),
            new Button(Row(1), "Team", () => app.Push(new FormationScreen(app, [Team.Home]))),
            new Button(Row(3), "Exit", Back),
        ]);
    }

    protected override string Title => "Campaign";

    public override void Draw(Painter painter)
    {
        base.Draw(painter);
        var board = App.Ladder();
        string line = board.AtTop
            ? $"You're #1 with {RankingsScreen.Number(board.Rating)} points!"
            : $"You're #{board.Place} of {board.Size + 1} with {RankingsScreen.Number(board.Rating)} points.";
        painter.Text(line, (Width / 2, 76), 16, Settings.FaintTextColour, Anchor.MidTop);
    }
}
