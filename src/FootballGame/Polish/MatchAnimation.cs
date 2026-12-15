using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;

namespace FootballGame;

/// <summary>Moves the ball smoothly when it's passed, and players when they move, instead of them jumping to where
/// they end up.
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

    private Replay? _record;
    private int _frame;
    private (Hex From, Hex To)? _pass;      // the one on show, if any
    private double _passStarted;
    private readonly Dictionary<Hex, Slide> _slides = [];       // by the tile they're going to

    /// <summary>Where things are now.</summary>
    /// <param name="record">The match.</param>
    /// <param name="frame">Its frame on show.</param>
    public PitchPainter.InMotion Show(Replay record, int frame)
    {
        if (record != _record || frame != _frame)
            MoveOn(record, frame);
        var players = Players();
        var ball = PassedBall();
        if (ball == null && _slides.TryGetValue(record.Frames[frame].State.Ball, out var slide))
            ball = slide.BallWaits;
        // On the board's ball tile, it goes along with a player who's on their way there
        return new(ball ?? PitchPainter.BallAt.Board, players);
    }

    /// <summary>Where each player on their way is. Anyone who's arrived is forgotten.</summary>
    private Dictionary<Hex, PitchPainter.OnTheWay> Players()
    {
        var players = new Dictionary<Hex, PitchPainter.OnTheWay>();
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

    /// <summary>Where a passed ball is, or null if there isn't one on its way.</summary>
    private PitchPainter.BallAt? PassedBall()
    {
        if (_pass is not var (from, to))
            return null;
        double tiles = Tiles(from, to);
        double time = (Clock.Now - _passStarted) * settings.BallPassSpeed / tiles;      // 0 at the start, 1 at the end
        if (time >= 1 || !settings.BallPassAnimation)
        {
            _pass = null;
            return null;
        }
        // Like a ball rolling to a stop: it starts at twice its average speed, and slows down evenly
        double share = 1 - (1 - time) * (1 - time);
        return PitchPainter.BallAt.Between(from, to, share, share * Turns(from, to, tiles));
    }

    /// <summary>Another frame is on show. Only going forward by one is animated: jumping about and going back
    /// aren't.</summary>
    private void MoveOn(Replay record, int frame)
    {
        bool next = record == _record && frame == _frame + 1;
        (_record, _frame) = (record, frame);
        // After a goal everyone's back at kick-off
        if (!next || record.Frames[frame].State.Score != record.Frames[frame - 1].State.Score)
        {
            _pass = null;
            _slides.Clear();
            return;
        }

        var (before, after) = (record.Frames[frame - 1].State.Ball, record.Frames[frame].State.Ball);
        var pass = record.PassInto(frame, settings);
        if (pass != null)
            (_pass, _passStarted) = (pass, Clock.Now);
        else if (before != after)
            _pass = null;
        // Otherwise any ball on its way carries on, and so does anyone who didn't move this time

        var moved = record.PlayersMovedInto(frame);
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
