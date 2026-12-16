namespace FootballGame.Core;

/// <summary>Describing a replay, and rebuilding its positions.</summary>
public sealed partial class Replay
{
    // --- The whole match ---

    public string TeamName(Team team) => Teams[team] ?? $"{(int)team}";

    public Score FinalScore => Frames[^1].State.Score;

    /// <summary>When it was saved, like "2026-12-13 21:57".</summary>
    public string When
    {
        get
        {
            string text = (Saved ?? "").Replace('T', ' ');
            return text.Length > 16 ? text[..16] : text;
        }
    }

    /// <summary>For example "Home: human, Away: AI (ranked vs Team 37)".</summary>
    public string WhoPlayed
    {
        get
        {
            string Who(Team team) => $"{TeamName(team)}: {(Controllers?[team] ?? "?") switch { "ai" => "AI", var kind => kind }}";
            string text = $"{Who(Home)}, {Who(Away)}";
            return string.IsNullOrEmpty(Ranked) ? text : $"{text} (ranked vs {Ranked})";
        }
    }

    /// <summary>The title (or the date) and the result.</summary>
    public string Headline
    {
        get
        {
            string title = string.IsNullOrEmpty(Title) ? When : Title;
            return $"{title}   {TeamName(Home)} {FinalScore[Home]} - {FinalScore[Away]} {TeamName(Away)}";
        }
    }

    // --- A moment in it ---

    /// <summary>The turn shown at a frame (1 is the first turn).</summary>
    public int TurnAt(int index) => Frames[index].State.Turn;

    /// <summary>The frames where each turn starts (after the previous End turn).</summary>
    public List<int> TurnStarts()
    {
        List<int> starts = [0];
        for (int i = 1; i < Frames.Count; i++)
            if (Frames[i].Move is { IsEndTurn: true })
                starts.Add(i);
        return starts;
    }

    /// <summary>What the move into this frame was, for the status line.</summary>
    public string DescribeMove(int index)
    {
        var frame = Frames[index];
        if (frame.Move is not { } move)
            return string.IsNullOrEmpty(frame.Message) ? "Kick-off" : frame.Message;
        string who = frame.By is { } team ? TeamName(team) : "None";
        if (MoverNumber(index) is { } number)
            who += $" #{number}";
        string text = $"{who}: {move.Action}";
        return string.IsNullOrEmpty(frame.Message) ? text : $"{text} - {frame.Message}";
    }

    /// <summary>The shirt number of the player who made the move into this frame, if known.</summary>
    public int? MoverNumber(int index)
    {
        if (index == 0 || Frames[index].Move?.From is not { } from)
            return null;
        foreach (var player in Frames[index - 1].State.Players)
            if (player.At == from)
                return player.Number;
        return null;
    }

    /// <summary>For example "Turn 4, move 2 of 6" or "Turn 4, start".</summary>
    public string PositionText(int index)
    {
        var starts = TurnStarts();
        int start = starts.Last(at => at <= index);
        int end = starts.Where(at => at > index).DefaultIfEmpty(Frames.Count).First();
        return index == start ? $"Turn {TurnAt(index)}, start" : $"Turn {TurnAt(index)}, move {index - start} of {end - start - 1}";
    }

    /// <summary>Where the ball was kicked from and where it ended up, if the move into this frame was a pass: any
    /// action that sends the ball somewhere without the player. It may have been intercepted, or missed its target.
    /// Null for anything else, including carrying the ball, shots, and actions that aren't in the settings any
    /// more.</summary>
    public (Hex From, Hex To)? PassInto(int index, Settings settings)
    {
        if (index == 0 || Frames[index].Move is not { From: { } from } move
            || settings.Actions.GetValueOrDefault(move.Action) is not { Ball: { WithPlayer: false } } action
            || action.Shoot == true)
            return null;
        var to = Frames[index].State.Ball;
        return Frames[index - 1].State.Ball == from && to != from ? (from, to) : null;
    }

    /// <summary>Whether the move into this frame was an action that lofts the ball.</summary>
    public bool IsLofted(int index, Settings settings) =>
        Frames[index].Move is { } move && settings.Actions.GetValueOrDefault(move.Action)?.Lofted == true;

    /// <summary>The shot, if the move into this frame was one. Null for anything else, and if the ball was lost before
    /// the player could shoot.</summary>
    public Shot? ShotInto(int index, Settings settings)
    {
        if (index == 0 || Frames[index] is not { Move: { } move, By: { } team } frame
            || settings.Actions.GetValueOrDefault(move.Action)?.Shoot != true)
            return null;
        var before = Frames[index - 1].State;
        bool atLeft = settings.AttackingGoal[team] == "left";
        var goal = atLeft ? Pitch.Goals.Left : Pitch.Goals.Right;
        if (frame.State.Score != before.Score)
            return new(before.Ball, goal, ShotEnd.Goal, atLeft);       // the ball's back at kick-off by now
        // The goalkeeper can be on the goal's tile, so where the ball ended up isn't enough to tell these apart
        if (frame.Message?.Contains(ActionDice.ShotSaved) == true)
            return new(before.Ball, frame.State.Ball, ShotEnd.Saved, atLeft);
        if (frame.Message?.Contains(ActionDice.ShotMissed) == true)
            return new(before.Ball, goal, ShotEnd.Missed, atLeft);
        return null;
    }

    /// <summary>The goalkeeper going back to the goal tile to get the ball, if the move into this frame was a missed
    /// shot, and whoever they swapped places with. Empty if they were already there.</summary>
    public List<(Hex From, Hex To)> KeeperReturnInto(int index, Settings settings)
    {
        if (ShotInto(index, settings) is not { End: ShotEnd.Missed, To: var goal })
            return [];
        var team = Frames[index].By!.Value.Other();
        bool IsKeeper(ReplayPlayer player) => player.Team == team && player.Role == PlayerSetup.Goalkeeper;
        var (before, after) = (Frames[index - 1].State.Players, Frames[index].State.Players);
        if (!after.Any(player => IsKeeper(player) && player.At == goal))
            return [];
        var left = before.First(IsKeeper).At;
        if (left == goal)
            return [];
        return before.Any(player => player.At == goal) ? [(left, goal), (goal, left)] : [(left, goal)];
    }

    /// <summary>The players who changed tile in the move into this frame: whoever made it, and anyone they shoved. Not
    /// when a goal puts everyone back for kick-off.</summary>
    public List<(Hex From, Hex To)> PlayersMovedInto(int index)
    {
        var moved = new List<(Hex, Hex)>();
        if (index == 0 || Frames[index].State.Score != Frames[index - 1].State.Score)
            return moved;
        foreach (var team in new[] { Team.Home, Team.Away })
        {
            HashSet<Hex> Tiles(int frame) => [.. Frames[frame].State.Players.Where(player => player.Team == team).Select(player => player.At)];
            var (before, after) = (Tiles(index - 1), Tiles(index));
            // A move only ever moves one player of each team, so there's no need for shirt numbers, which old
            // replays don't have
            if (before.Except(after).ToList() is [var from] && after.Except(before).ToList() is [var to])
                moved.Add((from, to));
        }
        return moved;
    }

    // --- Rebuilding positions ---

    /// <summary>A game showing the position at a frame, for drawing. It has its own settings: these ones,
    /// but with the replay's pitch size, row shift, box size and team names, so a replay from a
    /// different pitch still draws right.</summary>
    public Game GameAt(int index, Settings settings)
    {
        var shown = settings.Copy();
        shown.BoardCols = Pitch.Cols;
        shown.BoardRows = Pitch.Rows;
        shown.ShiftedRows = Pitch.ShiftedRows;
        shown.KeeperBoxRadius = Pitch.BoxRadius;
        shown.TeamNames = new()
        {
            Home = Teams.Home ?? settings.TeamNames.Home,
            Away = Teams.Away ?? settings.TeamNames.Away,
        };

        var frame = Frames[index];
        var board = new Board(shown, Pitch.Tiles, Pitch.Goals) { Ball = frame.State.Ball };
        foreach (var player in frame.State.Players)
            board[player.At].Player = new Player
            {
                Team = player.Team,
                Actions = [],
                Facing = player.Facing,
                Role = player.Role,
                Number = player.Number,
                Look = Kits?.Looks.LastOrDefault(look => look.Team == player.Team && look.Number == player.Number).Look,
                // Before goalkeepers had their own, they wore the same as their team
                Shirt = (player.Role == PlayerSetup.Goalkeeper ? Kits?.KeeperShirts?[player.Team] : null)
                        ?? Kits?.Shirts?[player.Team],
            };

        // Who had the ball when this turn started isn't stored, but the turn's first frame shows it
        int first = index;
        while (first > 0 && Frames[first - 1].State.Turn == frame.State.Turn)
            first--;
        var start = Frames[first].State;
        bool startedWithBall = start.Players.Any(player => player.At == start.Ball && player.Team == start.Team);
        return Game.AtReplayFrame(board, frame, Pitch.TurnLimit, startedWithBall);
    }
}
