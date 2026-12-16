namespace FootballGame.Core.Ai;

/// <summary>How good a position is for a team. The AI compares moves by what this says about
/// where they lead.</summary>
public static class Evaluation
{
    /// <summary>How good the position is for a team: higher is better, and what's good for the
    /// opponent is negative.
    ///
    /// Every term is symmetric, so one team's value is minus the other's, except for
    /// AI_CHASE_BOOST, which raises the attacking terms for the team alone when it's behind
    /// or level. startScore is the score when the AI started thinking: only goals since then
    /// count.</summary>
    public static double Evaluate(Game game, Team team, Score startScore)
    {
        if (game.Over)
            return FinalValue(game, team, startScore);
        double value = WeightedTerms(game, team, startScore);

        // If the opponents move next and can tackle the carrier, the position is worth a mix of
        // keeping the ball and losing it, by the tackle chance. (A fixed penalty undervalued
        // this badly with certain front tackles.) Every defender who can try counts; if it's
        // lost, the best tackler is assumed to have it.
        var carrier = game.Board[game.Board.Ball];
        if (carrier.Player != null && game.ActiveTeam != carrier.Player.Team)
        {
            var attempts = TackleThreats.Attempts(game.Board, carrier, game.Stepped, game.ActionPoints, game.StepsAreFree);
            if (attempts.Count > 0)
            {
                double chance = TackleThreats.CombinedChance(attempts);
                value = (1 - chance) * value + chance * ValueIfTackled(game, team, startScore, attempts[0]);
            }
        }
        return value;
    }

    /// <summary>The terms multiplied by AI_WEIGHTS and added up.</summary>
    private static double WeightedTerms(Game game, Team team, Score startScore)
    {
        var terms = Terms(game, team, startScore);
        double boost = ChaseBoost(game, team, startScore);
        double attack = 1 + (terms.Possession > 0 ? boost : 0);     // only while the team has the ball
        double scored = 1 + (terms.Goal > 0 ? boost : 0);           // whoever has it afterwards

        double Weight(string name) => game.Settings.AiWeights.TryGetValue(name, out double weight)
            ? weight : SettingsDefaults.AiWeights[name];
        return Weight("goal") * scored * terms.Goal
             + Weight("possession") * terms.Possession
             + Weight("loose_ball") * terms.LooseBall
             + Weight("progress") * attack * terms.Progress
             + Weight("shot_chance") * attack * terms.ShotChance
             + Weight("ball_safety") * terms.BallSafety
             + Weight("shot_threat") * attack * terms.ShotThreat
             + Weight("support") * terms.Support
             + Weight("cover") * terms.Cover
             + Weight("pressing") * terms.Pressing
             + Weight("runs") * attack * terms.Runs
             + Weight("trapped") * terms.Trapped;
    }

    /// <summary>How much extra weight the team's attacking terms (and goals it scores) get:
    /// AI_CHASE_BOOST for whether it was behind, level or ahead when the search started. With a
    /// turn limit, half of it at kick-off rising to all of it at full time, so a losing team gets
    /// more desperate as time runs out. Goals get the boost too, so a shot always gains on
    /// holding the ball.</summary>
    private static double ChaseBoost(Game game, Team team, Score startScore)
    {
        int lead = startScore[team] - startScore[team.Other()];
        double boost = game.Settings.AiChaseBoost.GetValueOrDefault(lead < 0 ? "behind" : lead > 0 ? "ahead" : "level");
        if (game.TurnLimit is { } limit)
            boost *= 0.5 + 0.5 * Math.Min(1.0, (double)game.TurnNumber / limit);
        return boost;
    }

    /// <summary>WeightedTerms with the tackler on their finishing tile holding the ball (the
    /// board is put back afterwards).</summary>
    private static double ValueIfTackled(Game game, Team team, Score startScore, TackleAttempt attempt)
    {
        var board = game.Board;
        var ball = board.Ball;
        Tile start = board[attempt.Start], finish = board[attempt.Finish];
        bool moved = start != finish;
        if (moved)
            Board.MovePlayer(start, finish);
        board.Ball = attempt.Finish;
        try
        {
            return WeightedTerms(game, team, startScore);
        }
        finally
        {
            board.Ball = ball;
            if (moved)
                Board.MovePlayer(finish, start);
        }
    }

    /// <summary>Value of a finished match: only the score matters. Each goal of difference since
    /// the search started counts the "goal" weight, plus AI_RESULT_WEIGHT for each step from loss
    /// to draw to win (so an equaliser or a winner is worth more than a fourth goal).</summary>
    private static double FinalValue(Game game, Team team, Score startScore)
    {
        int Lead(Score score) => score[team] - score[team.Other()];
        int goals = Lead(game.Score) - Lead(startScore);
        int results = Math.Sign(Lead(game.Score)) - Math.Sign(Lead(startScore));
        return game.Settings.AiWeights["goal"] * goals + game.Settings.AiResultWeight * results;
    }

    /// <summary>The unweighted amount of each term, for a team. Handy for seeing why the AI likes
    /// or dislikes a position.</summary>
    public static EvaluationTerms Terms(Game game, Team team, Score startScore)
    {
        var board = game.Board;
        var settings = board.Settings;
        var occupied = new List<Tile>();
        foreach (var tile in board.Tiles)
            if (tile.Player != null)
                occupied.Add(tile);

        var terms = new EvaluationTerms
        {
            Goal = game.Score[team] - startScore[team] - (game.Score[team.Other()] - startScore[team.Other()]),
        };
        var carrier = board[board.Ball];
        if (carrier.Player == null)
        {
            terms.LooseBall = LooseBallRace(board, team, occupied);
            return terms;       // the rest are about a ball carrier
        }

        var carrying = carrier.Player.Team;
        int side = carrying == team ? 1 : -1;
        terms.Possession = side;
        terms.Progress = Math.Pow(Progress(board, carrying), settings.AiProgressCurve) * side;
        terms.ShotChance = Shooting.ScoringChance(board, carrying, board.Ball) * side;
        if (game.ActiveTeam != carrying)        // the defenders move next: can they tackle?
            terms.BallSafety = -side * TackleThreats.CombinedChance(
                TackleThreats.Attempts(board, carrier, game.Stepped, game.ActionPoints, game.StepsAreFree));
        else                                    // the carrier's team moves next: can it shoot?
            terms.ShotThreat = ShotThreat(board, carrier, game.StepsAreFree) * side;

        var mates = occupied.Where(tile => tile.Player!.Team == carrying && tile != carrier).ToList();
        // The carrier's team passes this turn if it's theirs, or else in a turn they'll start with the ball
        bool steps = game.ActiveTeam == carrying ? game.StepsAreFree : settings.RepositionsFree(startsWithBall: true);
        var passes = PassingOptions(board, carrier, mates, steps);
        double bestPass = passes.Count > 0 ? passes.Values.Max() : 0;
        terms.Support = mates.Count > 0 ? passes.Values.Sum() / mates.Count * side : 0;
        terms.Trapped = -(1 - TackleThreats.EscapeChance(board, carrier)) * (1 - bestPass) * side;
        terms.Runs = Runs(board, carrying, mates) * side;

        // These two are for the team defending
        var defenders = occupied.Where(tile => tile.Player!.Team != carrying).ToList();
        terms.Cover = -side * Cover(board, carrying.Other(), defenders);
        terms.Pressing = -side * Pressing(board, defenders);
        return terms;
    }

    // --- The terms. EvaluationTerms says what each is for. ---

    private static double LooseBallRace(Board board, Team team, List<Tile> occupied)
    {
        int? mine = null, theirs = null;
        foreach (var tile in occupied)
        {
            int distance = HexMath.Distance(tile.Coord, board.Ball);
            if (tile.Player!.Team == team)
                mine = Math.Min(distance, mine ?? distance);
            else
                theirs = Math.Min(distance, theirs ?? distance);
        }
        return mine is { } m && theirs is { } t ? (double)(t - m) / Math.Max(t + m, 1) : 0;
    }

    /// <summary>How far up the pitch the ball is for a team: 0 on the goal it defends, up to 1 next
    /// to the goal it attacks. The goal tile itself counts the same as the tiles next to it: you
    /// can't shoot from it, so it's no better.</summary>
    private static double Progress(Board board, Team team)
    {
        int toAttack = Math.Max(1, HexMath.Distance(board.Ball, board.GoalAttackedBy(team)));
        int toDefend = HexMath.Distance(board.Ball, board.OwnGoal(team));
        double progress = (double)(toDefend + 1) / Math.Max(toDefend + toAttack, 1);
        return Math.Min(Math.Min(1, progress), ProgressLimit(board));
    }

    /// <summary>The most progress counts for: its value on the line between the goals,
    /// AI_PROGRESS_STOP tiles from the goal being attacked.</summary>
    private static double ProgressLimit(Board board)
    {
        int stop = board.Settings.AiProgressStop ?? board.Settings.ShotChance.Keys.DefaultIfEmpty(0).Max() + 2;
        int length = HexMath.Distance(board.Goals.Left, board.Goals.Right);
        return Math.Clamp((double)(length - stop + 1) / Math.Max(length, 1), 0, 1);
    }

    /// <summary>Best chance of scoring the carrier's team can set up on its next turn: a shot from
    /// where the carrier is, or from nearer the goal (free step if they get one, then an
    /// action that moves them with the ball), which needs them to step away without being tackled
    /// first. Ignores blockers.</summary>
    private static double ShotThreat(Board board, Tile carrier, bool steps)
    {
        var team = carrier.Player!.Team;
        int distance = HexMath.Distance(board.Ball, board.GoalAttackedBy(team));
        double notSaved = 1 - Shooting.KeeperSaveChance(board, team.Other());
        double ChanceFrom(int tiles) => board.Settings.ShotChance.GetValueOrDefault(tiles) * notSaved;

        double here = ChanceFrom(distance);
        double moved = ChanceFrom(Math.Max(1, distance - (steps ? 1 : 0) - ActionFacts.Of(board.Settings).CarryRange));
        if (moved > here)
            moved *= TackleThreats.EscapeChance(board, carrier);
        return Math.Max(here, moved);
    }

    /// <summary>How good a pass to each teammate is, 0 to 1, by where they stand: each one the
    /// carrier could kick the ball to next with one of their own actions, either where the
    /// teammate stands or after the teammate's free step (if they get one) to an empty tile next to them.
    ///
    /// It's the chance the ball gets through (for a lofted ball the chance it doesn't miss the
    /// target, otherwise the chance nobody intercepts it), halved if an opponent stands next to
    /// the receiver (they'd be trapped). Paths blocked by an opponent don't count.</summary>
    private static Dictionary<Hex, double> PassingOptions(Board board, Tile carrier, List<Tile> mates, bool steps)
    {
        var best = new Dictionary<Hex, double>();
        if (mates.Count == 0)
            return best;
        // Every tile a pass could go to, and who'd receive it there
        var receivers = new Dictionary<Hex, (Hex Mate, bool NeedsStep)>();
        foreach (var mate in mates)
        {
            receivers[mate.Coord] = (mate.Coord, false);
            if (!steps)
                continue;
            foreach (var coord in HexMath.Neighbours(mate.Coord))
                if (board.Find(coord) is { Player: null })
                    receivers.TryAdd(coord, (mate.Coord, true));
        }

        var player = carrier.Player!;
        var facts = ActionFacts.Of(board.Settings);
        foreach (string name in player.Actions)
        {
            if (facts.KickOf(name, player.Facing) is not { } kick
                || !ActionOutcomes.MeetsRequirements(board, carrier, kick.Action))
                continue;
            foreach (var offset in kick.Offsets)
            {
                var target = carrier.Coord + offset;
                if (!receivers.TryGetValue(target, out var receiver))
                    continue;
                double value;
                if (kick.Lofted)
                    value = 1 - board.Settings.LoftedMissChance;
                else if (Challenges.PassRoute(board, player.Team, carrier.Coord, target) is { } pass)
                    value = Challenges.KeepChance(pass.Risks);
                else
                    continue;       // no clear route
                if (IsMarked(board, target, player.Team))
                    value *= 0.5;
                if (receiver.NeedsStep)
                    value *= 0.9;
                if (value > best.GetValueOrDefault(receiver.Mate))
                    best[receiver.Mate] = value;
            }
        }
        return best;
    }

    /// <summary>True if an opponent of this team stands next to a tile.</summary>
    private static bool IsMarked(Board board, Hex coord, Team team)
    {
        foreach (var near in HexMath.Neighbours(coord))
            if (board.PlayerAt(near) is { } player && player.Team != team)
                return true;
        return false;
    }

    private static double Runs(Board board, Team team, List<Tile> mates)
    {
        if (mates.Count == 0)
            return 0;
        var goal = board.GoalAttackedBy(team);
        int ballGap = HexMath.Distance(board.Ball, goal);
        int ahead = mates.Count(tile => HexMath.Distance(tile.Coord, goal) < ballGap
                                        && !IsMarked(board, tile.Coord, team));
        return (double)ahead / mates.Count;
    }

    private static double Cover(Board board, Team team, List<Tile> defenders)
    {
        if (defenders.Count == 0)
            return 0;
        var goal = board.OwnGoal(team);
        int ballGap = HexMath.Distance(board.Ball, goal);
        return (double)defenders.Count(tile => HexMath.Distance(tile.Coord, goal) < ballGap) / defenders.Count;
    }

    private static double Pressing(Board board, List<Tile> defenders)
    {
        int nearest = 99;
        foreach (var tile in defenders)
            nearest = Math.Min(nearest, HexMath.Distance(tile.Coord, board.Ball));
        return nearest == 1 ? 1 : nearest == 2 ? 0.5 : 0;
    }
}
