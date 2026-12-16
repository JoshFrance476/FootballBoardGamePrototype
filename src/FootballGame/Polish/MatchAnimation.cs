using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;

namespace FootballGame;

/// <summary>Moves the ball smoothly when it's passed, lobbed or shot, and players when they move, instead of them
/// jumping to where they end up.
///
/// It's only for show. The game has already made the move, and carries on: nothing waits. A screen asks where to draw
/// things each frame, and this notices when the frame on show has moved on by a move. A match being played and a
/// replay both have frames, so it's the same for both.</summary>
public sealed class MatchAnimation(Settings settings)
{
    /// <param name="From">The tile the player left.</param>
    /// <param name="Started">When.</param>
    /// <param name="BallWaits">If they get the ball by going there: where it is until they arrive. Null = they had it
    /// already, or don't get it.</param>
    private readonly record struct Slide(Hex From, double Started, PitchPainter.BallAt? BallWaits);

    private enum Kind { Pass, Lob, Save, Miss, Goal }

    /// <summary>A ball on its way.</summary>
    /// <param name="Beyond">How far past the tile it goes, in tiles to the right: shots at goal carry on over the line.</param>
    private readonly record struct Flight(Hex From, Hex To, Kind Kind, double Beyond = 0);

    // Going outwards from the middle of the goal's tile, in tiles: the goal line, the back of the net, where a miss is
    // out of sight behind the edge of the pitch, and where it would stop, further on so it's still moving when it goes
    private const double GoalLine = 0.23, InTheNet = 0.38, OutOfSight = 0.72, PastGoal = 1.2;

    // A real goal is 2.44 metres high, and things fall at 9.8 metres a second each second
    private const double RealGoalHeight = 2.44, RealGravity = 9.8;

    // How far above the bar a miss goes, in the art's pixels
    private const double OverTheBar = 10;

    private Replay? _record;
    private int _frame;
    private Flight? _flight;                // the ball's, if it's on its way
    private double _flightStarted;
    private List<(Hex From, Hex To)> _keeperReturn = [];        // who goes where once the ball's missed
    private readonly Dictionary<Hex, Slide> _slides = [];       // by the tile they're going to

    /// <summary>Where things are now.</summary>
    /// <param name="record">The match.</param>
    /// <param name="frame">Its frame on show.</param>
    public PitchPainter.InMotion Show(Replay record, int frame)
    {
        if (record != _record || frame != _frame)
            MoveOn(record, frame);
        var ball = MovingBall();        // first, as a goal going in holds on to the players too
        var players = Players();
        if (ball == null && _slides.TryGetValue(record.Frames[frame].State.Ball, out var slide))
            ball = slide.BallWaits;
        // On the board's ball tile, it goes along with a player who's on their way there
        return new(ball ?? PitchPainter.BallAt.Board, players, ShowingGoal ? frame - 1 : frame);
    }

    /// <summary>A goal is going in, or the ball's still in the net. The match is already back at kick-off.</summary>
    public bool ShowingGoal => _flight?.Kind == Kind.Goal;

    /// <summary>Show everyone back at kick-off now.</summary>
    public void SkipGoal()
    {
        if (!ShowingGoal)
            return;
        _flight = null;
        _slides.Clear();        // they were going to tiles they aren't on any more
    }

    /// <summary>Where each player on their way is. Anyone who's arrived is forgotten.</summary>
    private Dictionary<Hex, PitchPainter.OnTheWay> Players()
    {
        var players = new Dictionary<Hex, PitchPainter.OnTheWay>();
        // They don't slide. They're where they were until the ball's back, then they're there
        if (_flight?.Kind == Kind.Miss)
            foreach (var (from, to) in _keeperReturn)
                players[to] = new(from, to, 0);
        foreach (var (to, slide) in _slides.ToList())
        {
            double share = (Clock.Now - slide.Started) * settings.PlayerMoveSpeed / Tiles(slide.From, to);
            if (share < 1 && settings.PlayerMoveAnimation)
                players[to] = new(slide.From, to, share);       // the same speed all the way
            else
                _slides.Remove(to);
        }
        return players;
    }

    /// <summary>Where a ball on its way is, or null if there isn't one.</summary>
    private PitchPainter.BallAt? MovingBall()
    {
        if (_flight is not { } flight)
            return null;
        var (from, to) = (flight.From, flight.To);
        var (on, speed) = flight.Kind switch
        {
            Kind.Pass => (settings.BallPassAnimation, settings.BallPassSpeed),
            Kind.Lob => (settings.BallLobAnimation, settings.BallLobSpeed),
            _ => (settings.BallShotAnimation, settings.BallShotSpeed),
        };
        double tiles = Tiles(from, to);
        double passed = Clock.Now - _flightStarted, needed = (tiles + Math.Abs(flight.Beyond)) / speed;
        double gravity = RealGravity * settings.GoalHeight / RealGoalHeight;        // in the art's pixels
        double end = flight.Kind switch
        {
            // In the back of the net it drops to the ground, and then the delay starts
            Kind.Goal => needed + Math.Sqrt(2 * settings.BallShotHeight / gravity) + settings.BallShotDelay,
            Kind.Miss => needed * TimeAt(ShareAt(OutOfSight, from, to)) + settings.BallShotMissDelay,
            _ => needed,
        };
        if (!on || passed >= end)
        {
            if (flight.Kind == Kind.Goal)
                SkipGoal();
            _flight = null;
            return null;
        }
        if (flight.Kind == Kind.Miss && passed >= end - settings.BallShotMissDelay)
            return PitchPainter.BallAt.Nowhere;     // it's gone off the pitch
        double time = needed > 0 ? Math.Min(1, passed / needed) : 1;      // 0 at the start, 1 at the end
        // A ball in the air keeps its speed. Others are like a ball rolling to a stop: they start at twice their
        // average speed, and slow down evenly
        double share = flight.Kind == Kind.Lob ? time : 1 - (1 - time) * (1 - time);
        double height = flight.Kind switch
        {
            Kind.Pass => 0,
            Kind.Lob => settings.BallLobHeight * tiles * 4 * share * (1 - share),       // highest half way
            // It's climbing in a straight line, so this is what makes it clear the bar
            Kind.Miss => (settings.GoalHeight + OverTheBar) * share / ShareAt(GoalLine, from, to),
            Kind.Goal when passed > needed => Math.Max(0, settings.BallShotHeight - gravity * Math.Pow(passed - needed, 2) / 2),
            _ => settings.BallShotHeight * share,
        };
        return PitchPainter.BallAt.Between(from, to, share, share * Turns(from, to, tiles), height, flight.Beyond);
    }

    /// <summary>How much of its way a miss has gone when it's this far past the middle of the goal's tile, in tiles.</summary>
    private static double ShareAt(double past, Hex from, Hex to)
    {
        double across = Math.Abs(HexMath.ToPixel(to, 1).X - HexMath.ToPixel(from, 1).X) / Math.Sqrt(3) + PastGoal;
        return 1 - (PastGoal - past) / across;
    }

    /// <summary>When a ball that slows down to a stop has gone a share of its way. Both are from 0 to 1.</summary>
    private static double TimeAt(double share) => 1 - Math.Sqrt(1 - share);

    /// <summary>Another frame is on show. Only going forward by one is animated: jumping about and going back
    /// aren't.</summary>
    private void MoveOn(Replay record, int frame)
    {
        bool next = record == _record && frame == _frame + 1;
        (_record, _frame) = (record, frame);
        SkipGoal();         // the match has moved on from it
        var shot = next ? record.ShotInto(frame, settings) : null;
        if (shot is { } taken)
        {
            double outwards = taken.AtLeft ? -1 : 1;
            _flight = taken.End switch
            {
                ShotEnd.Goal => new(taken.From, taken.To, Kind.Goal, InTheNet * outwards),
                ShotEnd.Missed => new(taken.From, taken.To, Kind.Miss, PastGoal * outwards),
                _ => new(taken.From, taken.To, Kind.Save),
            };
            _flightStarted = Clock.Now;
            if (taken.End == ShotEnd.Goal)
                return;         // anyone still on their way carries on until it's shown
        }
        // After a goal everyone's back at kick-off
        if (!next || record.Frames[frame].State.Score != record.Frames[frame - 1].State.Score)
        {
            _flight = null;
            _slides.Clear();
            return;
        }

        var (before, after) = (record.Frames[frame - 1].State.Ball, record.Frames[frame].State.Ball);
        var pass = record.PassInto(frame, settings);
        if (pass is var (kicked, landed))
            (_flight, _flightStarted) = (new(kicked, landed, record.IsLofted(frame, settings) ? Kind.Lob : Kind.Pass), Clock.Now);
        else if (before != after && shot == null)
            _flight = null;
        // Otherwise any ball on its way carries on, and so does anyone who didn't move this time

        if (shot is { End: ShotEnd.Missed })
            _keeperReturn = record.KeeperReturnInto(frame, settings);
        var moved = record.PlayersMovedInto(frame);
        if (shot != null)
            moved.RemoveAll(_keeperReturn.Contains);
        foreach (var (from, _) in moved)
            _slides.Remove(from);       // they've set off again before getting there
        foreach (var (from, to) in moved)
        {
            PitchPainter.BallAt? waits = null;
            if (to == after && pass != null)
                waits = PitchPainter.BallAt.Between(to, to, 1, 0);      // a pass to where they're going
            else if (to == after && from != before)
                // They pick up a loose ball, or take it off the player who had it
                waits = before == to ? PitchPainter.BallAt.Between(to, to, 1, 0) : PitchPainter.BallAt.On(before);
            _slides[to] = new(from, Clock.Now, waits);
        }
    }

    /// <summary>How far apart two tiles are in a straight line, in tiles.</summary>
    private static double Tiles(Hex from, Hex to)
    {
        var (a, b) = (HexMath.ToPixel(from, 1), HexMath.ToPixel(to, 1));
        return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)) / Math.Sqrt(3);
    }

    /// <summary>How many times the ball turns round on its way: clockwise going right, the other way going left. It's
    /// always a whole number, so it arrives the right way up and doesn't jump when it stops.</summary>
    private double Turns(Hex from, Hex to, double tiles)
    {
        if (settings.BallPassSpin <= 0)
            return 0;
        double turns = Math.Max(1, Math.Round(tiles * settings.BallPassSpin, MidpointRounding.AwayFromZero));
        return HexMath.ToPixel(to, 1).X < HexMath.ToPixel(from, 1).X ? -turns : turns;
    }
}
