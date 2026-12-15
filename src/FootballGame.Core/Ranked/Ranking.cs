namespace FootballGame.Core;

/// <summary>How a match went for you.</summary>
public enum MatchResult { Win, Draw, Loss }

/// <summary>A row of the rankings table. Number is the computer team's number, or null for you.</summary>
public readonly record struct RankingRow(int Place, int? Number, string Name, double Rating);

/// <summary>A result you've had in a ranked match, and the points it moved you.</summary>
public readonly record struct RankedResult(int Number, MatchResult Result, double Points);

/// <summary>The ranking ladder: RANKING_TEAMS computer teams with fixed ratings, and you, starting
/// one place below the bottom team. You can challenge any team rated above you; the result
/// moves your rating (and so your place) and nothing else. Not saved: a new ladder starts each
/// time the game opens.
///
/// Ratings: team #1 has RANKING_TOP_RATING, and each place below it is RANKING_POINTS_PER_PLACE
/// lower. You're ranked above any team with the same rating or lower. With gap = their rating
/// minus yours (they're always above you, so it's positive):
///
///     win   +max(RANKING_MIN_WIN, RANKING_WIN_SHARE * gap)
///     draw  +RANKING_DRAW_SHARE * gap
///     loss  -max(1, RANKING_LOSS_MAX * RANKING_LOSS_HALF_GAP / (RANKING_LOSS_HALF_GAP + gap))
///
/// So beating a team far above jumps you further than beating one just above, and losing to a
/// team just above costs more than losing to one far above (at a gap of RANKING_LOSS_HALF_GAP
/// the loss is half of RANKING_LOSS_MAX).</summary>
public sealed class Ranking
{
    private readonly Settings _settings;

    // The settings this ladder was built with: changing them needs a new ladder. The points for
    // a result are read from the settings each time instead.
    private int _size;
    private double _top;
    private double _perPlace;
    private readonly List<RankedResult> _results = [];

    public Ranking(Settings settings)
    {
        _settings = settings;
        Reset();
    }

    /// <summary>How many computer teams the ladder has.</summary>
    public int Size => _size;

    /// <summary>The rating between one place and the next.</summary>
    public double PerPlace => _perPlace;

    /// <summary>Your rating.</summary>
    public double Rating { get; private set; }

    /// <summary>Your ranked results so far, latest last.</summary>
    public IReadOnlyList<RankedResult> Results => _results;

    /// <summary>Back to the bottom of a ladder built from the current settings.</summary>
    public void Reset()
    {
        _size = _settings.RankingTeams;
        _top = _settings.RankingTopRating;
        _perPlace = _settings.RankingPointsPerPlace;
        Rating = Math.Max(0, TeamRating(_size) - _perPlace);
        _results.Clear();
    }

    /// <summary>True if the ladder settings changed since it was built (reset it).</summary>
    public bool OutOfDate => (_size, _top, _perPlace)
        != (_settings.RankingTeams, _settings.RankingTopRating, _settings.RankingPointsPerPlace);

    // --- The table ---

    /// <summary>Rating of a computer team (1 is the top team).</summary>
    public double TeamRating(int number) => Math.Max(0, _top - (number - 1) * _perPlace);

    public static string TeamName(int number) => $"Team {number}";

    /// <summary>Your place in the table (1 is top).</summary>
    public int Place => PlaceWith(Rating);

    /// <summary>The place you'd have with this rating.</summary>
    public int PlaceWith(double rating) => 1 + Enumerable.Range(1, _size).Count(number => TeamRating(number) > rating);

    /// <summary>The table, top to bottom.</summary>
    public List<RankingRow> Rows()
    {
        int you = Place;
        var rows = new List<RankingRow>();
        for (int number = 1; number <= _size; number++)
            rows.Add(new(number < you ? number : number + 1, number, TeamName(number), TeamRating(number)));
        rows.Insert(you - 1, new(you, null, "You", Rating));
        return rows;
    }

    public bool AtTop => Place == 1;

    /// <summary>Only teams above you; nobody once you're #1.</summary>
    public bool CanChallenge(int number) => TeamRating(number) > Rating;

    // --- Results ---

    /// <summary>Points you'd gain (+) or lose (-) for this result against a team.</summary>
    public double Change(int number, MatchResult result)
    {
        double gap = TeamRating(number) - Rating;
        double half = _settings.RankingLossHalfGap, most = _settings.RankingLossMax;
        return result switch
        {
            MatchResult.Win => Round(Math.Max(_settings.RankingMinWin, _settings.RankingWinShare * gap)),
            MatchResult.Draw => Round(_settings.RankingDrawShare * gap),
            _ => -Math.Max(1, Round(half + gap > 0 ? most * half / (half + gap) : most)),
        };
    }

    // Halves go to the even number, as in Python
    private static double Round(double points) => Math.Round(points, MidpointRounding.ToEven);

    /// <summary>Your place after this result against a team.</summary>
    public int PlaceAfter(int number, MatchResult result) => PlaceWith(Math.Max(0, Rating + Change(number, result)));

    /// <summary>Apply a result against a team.</summary>
    public (double Points, int OldPlace, int NewPlace) Record(int number, MatchResult result)
    {
        int before = Place;
        double points = Change(number, result);
        Rating = Math.Max(0, Rating + points);
        _results.Add(new(number, result, points));
        return (points, before, Place);
    }

    /// <summary>For tests.</summary>
    internal void SetRating(double rating) => Rating = rating;

    /// <summary>How the final score went for a team.</summary>
    public static MatchResult ResultFor(Score score, Team you)
    {
        int lead = score[you] - score[you.Other()];
        return lead > 0 ? MatchResult.Win : lead < 0 ? MatchResult.Loss : MatchResult.Draw;
    }
}
