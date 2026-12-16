namespace FootballGame.Core;

/// <summary>Works out what an action would do. See <see cref="ActionDefinition"/> for what
/// an action can be made of.
///
/// Outcomes are listed by the tile the player clicks to pick them, in the order the
/// action's offsets are written: the AI breaks ties by that order.</summary>
public static class ActionOutcomes
{
    /// <summary>What the player on this tile can do with an action, by clickable tile.
    ///
    /// Empty if the action can't be used: a requirement fails, or no option is valid. An
    /// option is invalid if the player or ball would end up off the board, the player would
    /// land on someone, or a shot would be out of range or made without the ball at the
    /// player's feet, or a tackle action wouldn't tackle the opponent with the ball. Doesn't
    /// check whether the team has the points for it; that's the Game's job.</summary>
    public static OrderedDictionary<Hex, Outcome> For(Board board, Tile tile, string actionName,
                                                      bool checkRequirements = true)
    {
        var action = board.Settings.Actions[actionName];
        var options = new OrderedDictionary<Hex, Outcome>();
        if (checkRequirements && !MeetsRequirements(board, tile, action))
            return options;
        if (action.Shove == true)
        {
            AddShoves(options, board, tile, action);
            return options;
        }

        bool hasBall = board.HasPossession(tile);
        bool carries = action.Ball is { WithPlayer: true } && hasBall;   // the ball goes where the player goes
        // Without the ball there's no ball tile to choose
        bool choosesBall = action.Ball is { IsChoice: true } && hasBall && action.Self is not { IsChoice: true };

        foreach (var playerTo in PlayerDestinations(board, tile, action, carries))
            foreach (var ballTo in BallDestinations(board, tile, action, carries, hasBall, playerTo))
            {
                var outcome = WorkOut(board, tile, action, playerTo, ballTo, carries, hasBall);
                if (outcome == null || !ChangesSomething(tile, outcome))
                    continue;
                options[ClickTarget(board, tile, action, outcome, choosesBall)] = outcome;
            }
        return options;
    }

    /// <summary>What the action would do from here if the player could use it now, for showing
    /// an action they can't use: its requirements are ignored, and an action that moves or
    /// shoots the ball (or needs it) is worked out as if the player had it at their feet.</summary>
    public static OrderedDictionary<Hex, Outcome> Preview(Board board, Tile tile, string actionName)
    {
        var action = board.Settings.Actions[actionName];
        bool usesBall = action.Ball != null || action.Shoot == true || action.Requires?.Contains("possession") == true;
        var ball = board.Ball;
        if (usesBall)
            board.Ball = tile.Coord;
        try
        {
            return For(board, tile, actionName, checkRequirements: false);
        }
        finally
        {
            board.Ball = ball;
        }
    }

    internal static bool MeetsRequirements(Board board, Tile tile, ActionDefinition action)
    {
        foreach (string requirement in action.Requires ?? [])
        {
            // Add new conditions here, and to ActionDefinition.Requirements
            bool holds = requirement switch
            {
                "possession" => board.HasPossession(tile),
                "no_possession" => !board.HasPossession(tile),
                "goalkeeper" => tile.Player!.IsKeeper,
                "in_own_box" => board.InBox(tile.Coord, tile.Player!.Team),
                _ => throw new InvalidOperationException($"Unknown requirement {requirement}"),
            };
            if (!holds)
                return false;
        }
        return true;
    }

    /// <summary>The tile an action's offset points at, for the way the player faces.</summary>
    private static Hex OffsetCoord(Tile tile, Hex offset) =>
        tile.Coord + HexMath.OffsetForFacing(offset, tile.Player!.Facing);

    /// <summary>Every place the player could end up.</summary>
    private static List<Hex> PlayerDestinations(Board board, Tile tile, ActionDefinition action, bool carries)
    {
        if (action.Self == null)
            return [tile.Coord];
        bool overPlayers = carries && action.Lofted == true;
        var found = new List<Hex>();
        foreach (var offset in action.Self.List)
        {
            var coord = OffsetCoord(tile, offset);
            if (board.Find(coord) is { Player: null }
                && (overPlayers || !Routes.Blocked(board, tile.Player!.Team, tile.Coord, coord)))
                found.Add(coord);
        }
        return found;
    }

    /// <summary>Every place the ball could end up (null = it doesn't move).</summary>
    private static List<Hex?> BallDestinations(Board board, Tile tile, ActionDefinition action, bool carries,
                                               bool hasBall, Hex playerTo)
    {
        if (carries)
            return [playerTo];      // its path is the player's, already checked
        if (action.Ball == null || !hasBall)
            return [null];
        var found = new List<Hex?>();
        foreach (var offset in action.Ball.List)
        {
            var coord = OffsetCoord(tile, offset);
            if (board.Contains(coord)
                && (action.Lofted == true || !Routes.Blocked(board, tile.Player!.Team, tile.Coord, coord)))
                found.Add(coord);
        }
        return found;
    }

    /// <summary>Actions keep the player's facing unless they say to turn round, or to face the
    /// way they moved.</summary>
    private static int FacingAt(Tile tile, ActionDefinition action, Hex playerTo)
    {
        int facing = tile.Player!.Facing;
        if (action.Turn == true)
            return HexMath.Flipped(facing);
        if (action.FaceMovement == true)
            return HexMath.FacingAfterMove(tile.Coord, playerTo, facing);
        return facing;
    }

    /// <summary>The outcome of one option, or null if it can't be done.</summary>
    private static Outcome? WorkOut(Board board, Tile tile, ActionDefinition action, Hex playerTo, Hex? ballTo,
                                    bool carries, bool hasBall)
    {
        var team = tile.Player!.Team;
        var outcome = new Outcome { PlayerTo = playerTo, Facing = FacingAt(tile, action, playerTo), BallTo = ballTo };

        if (action.Shoot == true)
        {
            if ((ballTo ?? board.Ball) != playerTo)     // the player has to have the ball at their feet
                return null;
            if (Shooting.ShotChance(board, team, playerTo) is not { } chance)
                return null;
            double save = Shooting.KeeperSaveChance(board, team.Other());
            outcome = outcome with
            {
                ShotAt = board.GoalAttackedBy(team),
                ShotChance = chance,
                SaveChance = save,
                KeeperAt = save > 0 ? board.KeeperTile(team.Other())!.Coord : null,
            };
        }

        if (playerTo != tile.Coord)
        {
            if (carries && action.Lofted == true)
                outcome = outcome with { Route = [tile.Coord, playerTo] };      // over the top
            else if (carries)
            {
                // Carrying the ball past opponents, on the safest route
                if (Challenges.CarryRoute(board, tile, playerTo) is not { } carry)
                    return null;
                outcome = outcome with { Route = carry.Route, CarryTackles = carry.Risks };
            }
            else
            {
                if (Challenges.TackleRoute(board, tile, playerTo, action.Tackle == true) is not { } move)
                    return null;
                outcome = outcome with { Route = move.Route, Tackle = hasBall ? null : move.Tackle };
            }
        }

        if (action.Tackle == true && outcome.Tackle == null)
            return null;        // a tackle action is only for tackling

        if (!carries && ballTo is { } target && target != tile.Coord)
        {
            if (action.Lofted == true)
            {
                // A lofted ball that misses lands on one of the target's neighbours on the pitch
                var around = HexMath.Neighbours(target).Where(board.Contains).ToList();
                double miss = around.Count > 0 ? board.Settings.LoftedMissChance : 0;
                if (miss > 0)
                    outcome = outcome with { MissChance = miss, MissTiles = around };
            }
            else
            {
                if (Challenges.PassRoute(board, team, tile.Coord, target) is not { } pass)
                    return null;
                outcome = outcome with { BallRoute = pass.Route, Intercepts = pass.Risks };
            }
        }
        return outcome;
    }

    /// <summary>A shove, for every opponent next to the player with an empty tile straight
    /// behind them (in line with the push), when neither has the ball.</summary>
    private static void AddShoves(OrderedDictionary<Hex, Outcome> options, Board board, Tile tile, ActionDefinition action)
    {
        if (board.HasPossession(tile))
            return;
        foreach (var direction in HexMath.Directions)
        {
            var target = tile.Coord + direction;
            var behind = target + direction;
            if (board.Find(target) is not { Player: { } opponent } shoved || opponent.Team == tile.Player!.Team
                || board.Ball == target || board.Find(behind) is not { Player: null })
                continue;
            options[target] = new Outcome
            {
                PlayerTo = target,
                Facing = FacingAt(tile, action, target),
                Route = [tile.Coord, target],
                Tackle = Challenges.MovingTackle(board, tile, target),      // stepping across the opposing carrier
                Shoved = target,
                ShoveTo = behind,
                PushTackle = Challenges.PushTackle(board, shoved, behind),
            };
        }
    }

    private static bool ChangesSomething(Tile tile, Outcome outcome) =>
        outcome.PlayerTo != tile.Coord || outcome.Facing != tile.Player!.Facing
        || outcome.BallTo != null || outcome.ShotAt != null;

    /// <summary>The tile the player clicks to pick this outcome.</summary>
    private static Hex ClickTarget(Board board, Tile tile, ActionDefinition action, Outcome outcome, bool choosesBall)
    {
        if (action.Self is { IsChoice: true })
            return outcome.PlayerTo;                // where the player goes
        if (choosesBall)
            return outcome.BallTo!.Value;           // where the ball goes

        // Fixed action: one tile to click to confirm it
        if (outcome.PlayerTo != tile.Coord)
            return outcome.PlayerTo;
        if (outcome.ShotAt is { } goal)
            return goal;
        if (outcome.BallTo is { } ball)
            return ball;
        var faced = HexMath.Neighbours(outcome.PlayerTo)[outcome.Facing];
        return board.Contains(faced) ? faced : tile.Coord;
    }
}
