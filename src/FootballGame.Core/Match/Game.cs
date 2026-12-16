namespace FootballGame.Core;

/// <summary>A match: turns, action points and the score.
///
/// The rules are here: whose turn it is, what's left this turn, the score, the board. What
/// the human player has selected is in Game.Selection.cs, so the AI can copy a game and play
/// moves on it without any clicking.
///
/// A turn:
///   - Every player on the team may take one free step to an empty neighbouring tile,
///     ending up facing the side (left or right) they stepped towards. A player with the
///     ball takes it with them; stepping onto a loose ball picks it up. FREE_REPOSITION can give
///     these to only the team with the ball, only the team without it, or nobody. That's decided
///     when the turn starts, so winning or losing the ball during it changes nothing.
///   - Actions cost action points (AP), which the whole team shares. Nothing else limits
///     them, so an action costing 0 can always be used. Each turn starts with
///     START_AP_IN_POSSESSION points if the team has the ball, or START_AP_OUT_OF_POSSESSION
///     if not. Points left at the end of the turn are lost.
///   - The first time each player gets the ball in a turn, the team gains points: TACKLE_AP
///     for winning it by moving across the carrier, or FIRST_POSSESSION_AP any other way
///     (receiving a pass, picking up a loose ball). Getting it back later in the same turn
///     gains nothing more, and neither does having it when the turn starts. Only the team
///     whose turn it is can gain points.
///   - Steps and actions can happen in any order.
///   - Steps can tackle, and be tackled, like any other move: see <see cref="Challenges"/>.
///
/// After a goal, everyone goes back to kick-off positions and the team that conceded takes
/// the next turn. Turns always alternate, so a match of TURNS_PER_TEAM turns each is over
/// after twice that many turns.</summary>
public sealed partial class Game
{
    /// <summary>Where dice rolls come from: a random number from 0 up to 1.</summary>
    internal Func<double> Roll { get; set; }

    public Board Board { get; private init; }
    public Settings Settings => Board.Settings;

    public Score Score { get; internal set; }

    /// <summary>What happened last, shown in the status line.</summary>
    public string Message { get; private set; } = "";

    /// <summary>Goes up by one every time the turn changes hands. The first turn is 1.</summary>
    public int TurnNumber { get; internal set; }

    /// <summary>Turns in the whole match, or null for no limit.</summary>
    public int? TurnLimit { get; internal set; }

    /// <summary>True once the last turn has been played.</summary>
    public bool Over { get; internal set; }

    public Team ActiveTeam { get; internal set; }

    /// <summary>The points the team has left for actions this turn, with any of its players.</summary>
    public int ActionPoints { get; internal set; }

    /// <summary>Did the team whose turn it is have the ball when the turn started? Decides its free steps.</summary>
    public bool StartedWithBall { get; private set; }

    // This turn's records, by the tile each player is on now
    /// <summary>Players who've had the ball this turn.</summary>
    public HashSet<Hex> HadBall { get; private set; } = [];
    /// <summary>Players who've taken their free step.</summary>
    public HashSet<Hex> Stepped { get; private set; } = [];
    /// <summary>The last action each player did.</summary>
    public Dictionary<Hex, string> LastActions { get; private set; } = [];

    /// <param name="board">Set up for kick-off.</param>
    /// <param name="roll">The random number source for tackles and shots: from 0 up to 1.</param>
    public Game(Board board, Func<double>? roll = null)
    {
        Board = board;
        Roll = roll ?? Random.Shared.NextDouble;
        TurnLimit = Settings.TurnsPerTeam > 0 ? 2 * Settings.TurnsPerTeam : null;
        StartTurn(Team.Home);
    }

    private Game(Game other, Func<double>? roll)
    {
        Board = other.Board.Clone();
        Roll = roll ?? other.Roll;
        Score = other.Score;
        TurnNumber = other.TurnNumber;
        TurnLimit = other.TurnLimit;
        Over = other.Over;
        ActiveTeam = other.ActiveTeam;
        ActionPoints = other.ActionPoints;
        StartedWithBall = other.StartedWithBall;
        HadBall = [.. other.HadBall];
        Stepped = [.. other.Stepped];
        LastActions = new(other.LastActions);
    }

    /// <summary>The position at a frame of a replay, to look at. It can't be played on.</summary>
    internal static Game AtReplayFrame(Board board, ReplayFrame frame, int? turnLimit, bool startedWithBall) =>
        new(board, frame, turnLimit, startedWithBall);

    private Game(Board board, ReplayFrame frame, int? turnLimit, bool startedWithBall)
    {
        Board = board;
        Roll = () => throw new InvalidOperationException("A replay can't be played on");
        Score = frame.State.Score;
        Message = frame.Message ?? "";
        TurnNumber = frame.State.Turn;
        TurnLimit = turnLimit;
        Over = frame.State.Over;
        ActiveTeam = frame.State.Team;
        ActionPoints = frame.State.Actions;
        StartedWithBall = startedWithBall;
    }

    /// <summary>An independent copy for the AI to experiment on. The selection and the message
    /// aren't copied. roll replaces the random number source if given.</summary>
    public Game Clone(Func<double>? roll = null) => new(this, roll);

    private void StartTurn(Team team)
    {
        ClearSelection();
        if (TurnLimit is { } limit && TurnNumber >= limit)
        {
            Over = true;        // full time: no more turns
            return;
        }
        ActiveTeam = team;
        TurnNumber++;
        HadBall.Clear();
        Stepped.Clear();
        LastActions.Clear();
        HoverAction = null;
        HoverTile = null;
        StartedWithBall = HasBall(team);
        ActionPoints = StartedWithBall ? Settings.StartApInPossession : Settings.StartApOutOfPossession;
        if (StartedWithBall)
            HadBall.Add(Board.Ball);        // they've had it now, so getting it back gains nothing
    }

    // --- Recording ---

    /// <summary>A frame for every move since recording started, or null if it hasn't. Copies made with
    /// Clone don't record, so the AI's planning isn't recorded.</summary>
    internal List<ReplayFrame>? Frames { get; private set; }

    /// <summary>Keep a frame for every move from here on, to rewind the match and save a replay. Call it
    /// at kick-off.</summary>
    public void StartRecording() => Frames = [new() { Message = "Kick-off", State = Replay.StateOf(this) }];

    private void Record(Move move, Team team) => Frames?.Add(new()
    {
        Move = new(move.Action, move.From, move.Target),
        By = team,
        Message = Message,
        State = Replay.StateOf(this),
    });

    // --- Trying moves and taking them back ---

    /// <summary>Everything Perform can change.</summary>
    public sealed class Snapshot
    {
        public required Hex Ball;
        public required int ActionPoints, TurnNumber;
        public required Team ActiveTeam;
        public required bool Over, StartedWithBall;
        public required Score Score;
        public required string Message;
        public required Hex[] HadBall, Stepped;
        public required KeyValuePair<Hex, string>[] LastActions;
        public required List<(Tile Tile, Player Player, int Facing)> Players;
        public required int? Frames;
    }

    /// <summary>Save everything Perform can change, so a trial move can be undone with Restore.
    /// Much faster than Clone for "try a move, look at the result, take it back".</summary>
    public Snapshot TakeSnapshot()
    {
        var players = new List<(Tile, Player, int)>();
        foreach (var tile in Board.Tiles)
            if (tile.Player is { } player)
                players.Add((tile, player, player.Facing));
        return new Snapshot
        {
            Ball = Board.Ball,
            ActionPoints = ActionPoints,
            StartedWithBall = StartedWithBall,
            TurnNumber = TurnNumber,
            ActiveTeam = ActiveTeam,
            Over = Over,
            Score = Score,
            Message = Message,
            HadBall = [.. HadBall],
            Stepped = [.. Stepped],
            LastActions = [.. LastActions],
            Players = players,
            Frames = Frames?.Count,
        };
    }

    /// <summary>Put the game back exactly as it was when the snapshot was taken. The snapshot
    /// can be used again.</summary>
    public void Restore(Snapshot snapshot)
    {
        foreach (var tile in Board.Tiles)
            tile.Player = null;
        foreach (var (tile, player, facing) in snapshot.Players)
        {
            tile.Player = player;
            player.Facing = facing;
        }
        Board.Ball = snapshot.Ball;
        ActionPoints = snapshot.ActionPoints;
        StartedWithBall = snapshot.StartedWithBall;
        TurnNumber = snapshot.TurnNumber;
        ActiveTeam = snapshot.ActiveTeam;
        Over = snapshot.Over;
        Score = snapshot.Score;
        Message = snapshot.Message;
        HadBall = [.. snapshot.HadBall];
        Stepped = [.. snapshot.Stepped];
        LastActions = new(snapshot.LastActions);
        if (snapshot.Frames is { } count)
            Frames?.RemoveRange(count, Frames.Count - count);       // moves taken back leave no frames
        ClearSelection();
    }

    // --- What's allowed ---

    public bool HasBall(Team team) => Board.PlayerAt(Board.Ball)?.Team == team;

    /// <summary>The points an action takes.</summary>
    public int CostOf(string action) => Settings.Actions.GetValueOrDefault(action)?.Cost ?? 0;

    /// <summary>True if the team has the points for an action.</summary>
    public bool CanAfford(string action) => CostOf(action) <= ActionPoints;

    /// <summary>True if the team has no free steps and no points for any of its players' actions.</summary>
    public bool NothingLeft => StepsLeft == 0 && !OwnTiles().Any(tile => tile.Player!.Actions.Any(CanAfford));

    /// <summary>True if the team whose turn it is gets free steps this turn.</summary>
    public bool StepsAreFree => Settings.RepositionsFree(StartedWithBall);

    /// <summary>True if this player of the team whose turn it is still has their free step.</summary>
    public bool CanStep(Tile tile) => StepsAreFree && !Stepped.Contains(tile.Coord);

    /// <summary>Empty neighbouring tiles this player could step to (none if they've stepped, or their
    /// team doesn't get free steps this turn).</summary>
    public List<Hex> StepTargets(Tile tile)
    {
        var found = new List<Hex>();
        if (CanStep(tile))
            foreach (var coord in HexMath.Neighbours(tile.Coord))
                if (Board.Find(coord) is { Player: null })
                    found.Add(coord);
        return found;
    }

    /// <summary>Tiles holding a player from the team whose turn it is.</summary>
    public IEnumerable<Tile> OwnTiles() => Board.Tiles.Where(tile => tile.Player?.Team == ActiveTeam);

    public int StepsLeft => OwnTiles().Count(CanStep);

    /// <summary>Turns still to be played after this one (null with no limit).</summary>
    public int? TurnsLeft => TurnLimit is { } limit ? Math.Max(0, limit - TurnNumber) : null;

    /// <summary>For example "Home win 2 - 1" or "Draw 1 - 1".</summary>
    public string ResultText
    {
        get
        {
            string score = $"{Score.Home} - {Score.Away}";
            if (Score.Home == Score.Away)
                return $"Draw {score}";
            return $"{Settings.TeamNames[Score.Home > Score.Away ? Team.Home : Team.Away]} win {score}";
        }
    }

    /// <summary>Every move the team whose turn it is could make right now. End turn is always
    /// one, until the match is over (then there are none). The AI breaks ties by this order.</summary>
    public List<Move> LegalMoves()
    {
        if (Over)
            return [];
        List<Move> moves = [Move.EndTurn];
        foreach (var tile in OwnTiles())
        {
            foreach (var target in StepTargets(tile))
                moves.Add(new Move(tile.Coord, Move.Step, target));
            foreach (string name in tile.Player!.Actions)
                if (CanAfford(name))
                    foreach (var target in ActionOutcomes.For(Board, tile, name).Keys)
                        moves.Add(new Move(tile.Coord, name, target));
        }
        return moves;
    }

    // --- Making moves ---

    /// <summary>Carry out a legal move. Returns what happened, or null for End turn. After a
    /// step, the result only has the tile the player ended on.</summary>
    public Result? Perform(Move move)
    {
        if (move.IsEndTurn)
        {
            EndTurn();
            return null;
        }
        var team = ActiveTeam;
        var from = Board[move.From!.Value];
        var result = move.Action == Move.Step ? Step(from, move.Target!.Value) : Act(from, move.Action, move.Target!.Value);
        if (result.GoalFor == null)     // after a goal, the next turn has already started
            CheckNewCarrier();
        Record(move, team);
        return result;
    }

    /// <summary>If the ball is now with a player of the team to move who hasn't had it yet this
    /// turn, gain the team points.</summary>
    private void CheckNewCarrier()
    {
        if (Board.PlayerAt(Board.Ball)?.Team == ActiveTeam && HadBall.Add(Board.Ball))
            ActionPoints += Settings.FirstPossessionAp;
    }

    private Result Step(Tile tile, Hex target)
    {
        var destination = Board[target];
        var player = tile.Player!;
        bool hasBall = Board.Ball == tile.Coord;        // afterwards: ends the step with the ball
        bool tackleWon = false;
        Message = "";
        if (hasBall)
        {
            // Going past opponents: each gets a tackle, in order
            var risks = Challenges.CarryTackles(Board, tile, target);
            foreach (var risk in risks)
                if (Roll() < risk.Chance)
                {
                    Board.Ball = risk.At;
                    hasBall = false;                    // the step still happens, without the ball
                    Message = $"Tackled going past ({Percent.Of(risk.Chance)})";
                    break;
                }
            if (hasBall && risks.Length > 0)
                Message = "Got past the tackle" + (risks.Length > 1 ? "s" : "");
        }
        else if (Challenges.MovingTackle(Board, tile, target) is { } tackle)
        {
            // Stepping across the opponent with the ball tackles them
            tackleWon = Roll() < tackle.Chance;
            Message = $"Tackle {(tackleWon ? "won" : "failed")} ({Percent.Of(tackle.Chance)})";
        }

        int facing = HexMath.FacingAfterMove(tile.Coord, target, player.Facing);
        Board.MovePlayer(tile, destination);
        if (hasBall || tackleWon)
            Board.Ball = target;
        player.Facing = facing;
        PlayerMoved(tile.Coord, target);
        Stepped.Add(target);
        if (tackleWon && HadBall.Add(target))
            ActionPoints += Settings.TackleAp;
        return new Result { Tile = destination };
    }

    private Result Act(Tile tile, string action, Hex target)
    {
        var outcome = ActionOutcomes.For(Board, tile, action)[target];
        ActionPoints -= CostOf(action);
        var result = ActionDice.Apply(Board, tile, outcome, Roll);
        var movedTo = result.Tile.Coord;
        PlayerMoved(tile.Coord, movedTo);
        LastActions[movedTo] = action;
        // A teammate of the shooter who was on the goal tile swapped places with the goalkeeper
        if (result.KeeperLeft is { } left && left != movedTo)
            PlayerMoved(Board.GoalAttackedBy(ActiveTeam), left);
        Message = result.Message;
        // The tackler's first possession this turn. If the same action passes the ball on,
        // the receiver still earns one as usual.
        if (result.TackleWon && HadBall.Add(movedTo))
            ActionPoints += Settings.TackleAp;
        if (result.GoalFor is { } team)
            GoalScored(team, outcome.ScoreChance);
        return result;
    }

    /// <summary>Keep this turn's records with a player who moved.</summary>
    private void PlayerMoved(Hex from, Hex to)
    {
        if (from == to)
            return;
        if (Stepped.Remove(from))
            Stepped.Add(to);
        if (HadBall.Remove(from))
            HadBall.Add(to);
        if (LastActions.Remove(from, out string? action))
            LastActions[to] = action;
    }

    /// <summary>Count the goal, reset to kick-off, and give the next turn to the team that conceded.</summary>
    private void GoalScored(Team team, double chance)
    {
        Score = Score.Plus(team);
        Board.Reset();
        StartTurn(team.Other());
        Message = $"Goal! {Settings.TeamNames[team]} scored ({Percent.Of(chance)} chance)";
    }

    /// <summary>Hand over to the other team.</summary>
    public void EndTurn()
    {
        var team = ActiveTeam;
        StartTurn(team.Other());
        Message = "";
        Record(Move.EndTurn, team);
    }
}
