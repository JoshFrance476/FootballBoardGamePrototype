using FootballGame.Core;

namespace FootballGame.Screens;

/// <summary>A ranked match: you (Home) against a computer team (Away), with the current match settings. At full
/// time the result goes into the ladder. Leaving or restarting before then changes nothing.</summary>
/// <param name="app">The app.</param>
/// <param name="number">The computer team's number.</param>
public sealed class RankedGameScreen(App app, int number) : GameScreen(app)
{
    // Set before GameScreen's constructor starts the match
    private readonly int _number = number;
    private List<string>? _outcome;     // lines for the full-time box, once the result is recorded

    public override string LeaveLabel => "Rankings";

    protected override string? RankedName => Ranking.TeamName(_number);

    protected override PerTeam<string> PlayedBy => new() { Home = "human", Away = "ai" };

    public override void Restart()
    {
        base.Restart();
        _outcome = null;
    }

    public override void Update()
    {
        base.Update();
        if (!Game.Over || _outcome != null)
            return;
        var ladder = App.Ladder();
        var result = Ranking.ResultFor(Game.Score, Team.Home);
        double oldRating = ladder.Rating;
        var (points, before, after) = ladder.Record(_number, result);
        string verb = result switch { MatchResult.Win => "beat", MatchResult.Draw => "drew with", _ => "lost to" };
        _outcome =
        [
            $"You {verb} {Ranking.TeamName(_number)}: {RankingsScreen.Signed(points)} points",
            $"Rating {RankingsScreen.Number(oldRating)} -> {RankingsScreen.Number(ladder.Rating)}, #{before} -> #{after}",
        ];
        if (after == 1)
            _outcome.Add("You're #1!");
    }

    protected override (IReadOnlyList<string> Choices, IReadOnlyList<string> Lines) FullTime() =>
        (["rankings", "quit"], _outcome ?? []);

    protected override void FullTimeChoice(string? choice)
    {
        if (choice == "rankings")
            Leave();
        else if (choice == "quit")
        {
            StopAi();
            App.Quit();
        }
    }
}
