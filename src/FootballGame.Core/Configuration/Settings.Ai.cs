namespace FootballGame.Core;

/// <summary>The computer player's settings.</summary>
public sealed partial class Settings
{
    /// <summary>"planner" plans whole turns and checks them against the opponent's best
    /// reply. "mcts" is Monte Carlo Tree Search, one move at a time.</summary>
    public string AiEngine { get; set; } = null!;

    /// <summary>Seconds the chosen action is shown before it's played.</summary>
    public double AiMoveDelay { get; set; }

    /// <summary>A number makes the AI's choices repeatable; null is random.</summary>
    public int? AiSeed { get; set; }

    /// <summary>Print the AI's top candidate moves to the console.</summary>
    public bool AiDebug { get; set; }

    // --- Planner ---

    /// <summary>Thinking time at the start of a turn (and after dice).</summary>
    public double AiPlanSeconds { get; set; }
    /// <summary>Partial plans kept at each step of the turn search.</summary>
    public int AiPlanWidth { get; set; }
    /// <summary>Best plans checked against the opponent's replies.</summary>
    public int AiPlansChecked { get; set; }
    /// <summary>Partial plans kept when searching the opponent's replies.</summary>
    public int AiReplyWidth { get; set; }
    /// <summary>Best replies tried against each plan (the worst one counts).</summary>
    public int AiRepliesChecked { get; set; }

    // --- MCTS ---

    /// <summary>Search time before each action.</summary>
    public double AiThinkSeconds { get; set; }
    /// <summary>Turn changes to simulate before judging: 2 = to the end of the opponent's next turn.</summary>
    public int AiLookaheadTurns { get; set; }
    /// <summary>UCT exploration: higher spreads the search over more alternatives. Moves usually
    /// differ by about 0.05 in value, so 1.0 made the choice near-random; 0.25 tested best.</summary>
    public double AiExploration { get; set; }
    /// <summary>Small charge per action used, so an action has to help to be chosen.</summary>
    public double AiActionCost { get; set; }
    // Progressive widening: a position's moves are ranked by a quick check, and the
    // search considers the best AiWidening * visits ^ AiWideningPower of them.
    public double AiWidening { get; set; }
    public double AiWideningPower { get; set; }
    /// <summary>New moves start with this many pretend visits at their quick-check value, so
    /// an unlucky first roll can't bury them.</summary>
    public double AiPriorVisits { get; set; }
    /// <summary>Free steps for players within this many tiles of the ball are searched; players
    /// further away step by a quick positioning check.</summary>
    public int AiFocusRadius { get; set; }
    /// <summary>A far player only steps if it improves the evaluation this much.</summary>
    public double AiPositionMinGain { get; set; }
    /// <summary>Random moves each simulated player weighs up per step.</summary>
    public int AiPlayoutCandidates { get; set; }
    /// <summary>Chance a simulated move is purely random instead.</summary>
    public double AiPlayoutRandom { get; set; }

    // --- How the AI judges a position ---

    /// <summary>What each term of the evaluation counts for. Keep possession + progress +
    /// shot_chance well below goal: holding the ball next to goal has to be worth less
    /// than a likely shot, or the AI stops shooting.</summary>
    public OrderedDictionary<string, double> AiWeights { get; set; } = null!;

    /// <summary>At full time only the score matters: goals during the lookahead, plus this for
    /// each step up or down from loss to draw to win.</summary>
    public double AiResultWeight { get; set; }

    /// <summary>While the AI has the ball, its attacking weights count this much extra, by
    /// whether it's "behind", "level" or "ahead". 0.75 = 75% more; negative plays safer.</summary>
    public OrderedDictionary<string, double> AiChaseBoost { get; set; } = null!;

    /// <summary>"progress" is the fraction of the way up the pitch, raised to this power: 1 =
    /// every tile worth the same, 2 = tiles near the goal worth more.</summary>
    public double AiProgressCurve { get; set; }

    /// <summary>Tiles from the goal at which "progress" stops growing, so the AI shoots instead
    /// of holding the ball in the box. Null = two tiles beyond the longest shot.</summary>
    public int? AiProgressStop { get; set; }
}
