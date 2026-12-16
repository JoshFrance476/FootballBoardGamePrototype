namespace FootballGame.Core;

/// <summary>One way some dice can fall: how likely it is, and the rolls that make it happen.</summary>
public readonly record struct DiceBranch(double Probability, double[] Rolls);

/// <summary>Carries out an action, rolling for anything that can go wrong.</summary>
public static class ActionDice
{
    // Dice rolls that make a chance succeed or fail, for playing out a chosen branch
    public const double Win = 0.0;
    public const double Lose = 0.999999;

    // How these messages start. Replays don't store how a shot went any other way
    internal const string ShotMissed = "Shot missed", ShotSaved = "Saved by the keeper";

    /// <summary>Attempt an Outcome.
    ///
    /// roll() returns a number from 0 up to 1; something with a 0.6 chance works when
    /// roll() &lt; 0.6. Pass your own roll to make results predictable. <see cref="Branches"/>
    /// has to list the rolls in the order they're made here.</summary>
    public static Result Apply(Board board, Tile tile, Outcome outcome, Func<double> roll)
    {
        var messages = new List<string>();

        // Shoving: the opponent is pushed back first, then the shover steps in
        if (outcome.Shoved is { } shoved)
        {
            Board.MovePlayer(board[shoved], board[outcome.ShoveTo!.Value]);
            messages.Add("Shoved");
        }

        // Moving across the carrier: the player goes where they were going either way
        bool tackleWon = false;
        if (outcome.Tackle is { } tackle)
        {
            tackleWon = roll() < tackle.Chance;
            messages.Add($"Tackle {(tackleWon ? "won" : "failed")} ({Percent.Of(tackle.Chance)})");
        }

        // Pushed across the shover's carrier: the shoved player gets a tackle
        bool lost = false;
        if (outcome.PushTackle is { } push)
        {
            if (roll() < push.Chance)
            {
                board.Ball = outcome.ShoveTo!.Value;
                lost = true;
                messages.Add($"Pushed across your carrier and won the ball ({Percent.Of(push.Chance)})");
            }
            else
                messages.Add($"Pushed across your carrier, tackle failed ({Percent.Of(push.Chance)})");
        }

        // Carrying the ball past opponents: each gets a tackle, in order
        foreach (var risk in outcome.CarryTackles)
            if (roll() < risk.Chance)
            {
                board.Ball = risk.At;
                lost = true;
                messages.Add($"Tackled going past ({Percent.Of(risk.Chance)})");
                break;
            }
        if (outcome.CarryTackles.Count > 0 && !lost)
            messages.Add("Got past the tackle" + (outcome.CarryTackles.Count > 1 ? "s" : ""));

        bool intercepted = false;
        Hex? missed = null;             // where a lofted ball that missed the target landed
        if (outcome.BallTo is { } ballTo && !lost)
        {
            board.Ball = ballTo;
            foreach (var risk in outcome.Intercepts)
                if (roll() < risk.Chance)
                {
                    board.Ball = risk.At;
                    intercepted = true;
                    messages.Add($"Intercepted ({Percent.Of(risk.Chance)})");
                    break;
                }
            int count = outcome.MissTiles.Count;
            if (!intercepted && count > 0 && roll() < outcome.MissChance)
            {
                missed = outcome.MissTiles[Math.Min((int)(roll() * count), count - 1)];
                board.Ball = missed.Value;
            }
        }

        var destination = board[outcome.PlayerTo];
        if (destination != tile)
            Board.MovePlayer(tile, destination);
        var player = destination.Player!;
        if (tackleWon)
            board.Ball = destination.Coord;
        player.Facing = outcome.Facing;

        if (missed is { } landed)
        {
            var holder = board[landed].Player;
            string where;
            if (holder == null)
                where = "loose ball";
            else if (holder.Team != player.Team)
            {
                where = "the opposition have it";
                lost = true;
            }
            else
                where = holder == player ? "back to the passer" : "a teammate has it";
            messages.Add($"Missed the target ({Percent.Of(outcome.MissChance)} chance): landed next to it, {where}");
        }

        Team? goalFor = null;
        Hex? swappedWithKeeper = null;
        if (outcome.ShotAt is { } goal && !intercepted && !lost)
        {
            if (roll() >= outcome.ShotChance)
            {
                // Missed: the goalkeeper goes back to the goal tile and has it. Anyone standing there swaps places
                // with them. Without a goalkeeper it's loose there
                board.Ball = goal;
                if (board.KeeperTile(player.Team.Other()) is { } keeper && keeper.Coord != goal)
                {
                    Board.SwapPlayers(keeper, board[goal]);
                    swappedWithKeeper = keeper.Coord;
                    if (destination.Coord == goal)
                        destination = keeper;               // it was the shooter
                }
                messages.Add($"{ShotMissed} ({Percent.Of(outcome.ShotChance)} on target)");
            }
            else if (outcome.SaveChance > 0 && roll() < outcome.SaveChance)
            {
                board.Ball = outcome.KeeperAt!.Value;       // saved: the keeper catches it
                messages.Add($"{ShotSaved} ({Percent.Of(outcome.SaveChance)} save chance)");
            }
            else
            {
                board.Ball = goal;
                goalFor = player.Team;
                messages.Add($"Goal! ({Percent.Of(outcome.ScoreChance)} chance)");
            }
        }

        return new Result
        {
            Tile = destination,
            Message = string.Join(" - ", messages),
            GoalFor = goalFor,
            KeeperLeft = swappedWithKeeper,
            TackleWon = tackleWon,
            LostBall = intercepted || lost,
        };
    }

    /// <summary>Every way an outcome's dice can fall, in the order Apply rolls them: a tackle by
    /// moving across the carrier (won or not, the move goes on), a pushed opponent's tackle,
    /// the tackles by opponents the carrier goes past (one winning ends the ball's part),
    /// interceptions (the first success ends them), a lofted ball missing the target (then
    /// which tile it lands on), shot on target, then the keeper's save. Use the rolls as the
    /// roll function to reproduce that branch exactly.</summary>
    public static List<DiceBranch> Branches(Outcome outcome)
    {
        List<DiceBranch> branches = [new(1, [])];
        var failed = new List<DiceBranch>();        // branches where the ball was lost on the way

        if (outcome.Tackle is { } tackle)
            branches = [.. Then(branches, tackle.Chance, Win), .. Then(branches, 1 - tackle.Chance, Lose)];
        if (outcome.PushTackle is { } push)
            branches = [.. Then(branches, push.Chance, Win), .. Then(branches, 1 - push.Chance, Lose)];
        foreach (var risk in outcome.CarryTackles.Concat(outcome.Intercepts))
        {
            failed.AddRange(Then(branches, risk.Chance, Win));          // no shot after that
            branches = Then(branches, 1 - risk.Chance, Lose);
        }
        if (outcome.MissTiles.Count > 0 && outcome.MissChance > 0)
        {
            // On target, or a miss with a second roll picking the landing tile
            int count = outcome.MissTiles.Count;
            var next = Then(branches, 1 - outcome.MissChance, Lose);
            foreach (var branch in branches)
                for (int i = 0; i < count; i++)
                    next.Add(new(branch.Probability * outcome.MissChance / count, [.. branch.Rolls, Win, (i + 0.5) / count]));
            branches = next;
        }
        if (outcome.ShotAt != null)
        {
            double onTarget = outcome.ShotChance, save = outcome.SaveChance;
            var next = Then(branches, 1 - onTarget, Lose);                          // miss
            if (save > 0)
            {
                next.AddRange(Then(Then(branches, onTarget, Win), save, Win));      // saved
                next.AddRange(Then(Then(branches, onTarget, Win), 1 - save, Lose)); // goal
            }
            else
                next.AddRange(Then(branches, onTarget, Win));                       // goal
            branches = next;
        }
        return [.. branches.Concat(failed).Where(branch => branch.Probability > 0)];
    }

    /// <summary>Each branch, followed by one more roll with this chance of happening.</summary>
    private static List<DiceBranch> Then(List<DiceBranch> branches, double chance, double roll)
    {
        var next = new List<DiceBranch>(branches.Count);
        foreach (var branch in branches)
            next.Add(new(branch.Probability * chance, [.. branch.Rolls, roll]));
        return next;
    }
}
