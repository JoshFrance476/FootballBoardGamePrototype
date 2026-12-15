namespace FootballGame.Core.Ai;

/// <summary>The unweighted amount of each part of the evaluation, for one team. Each is
/// positive when it's good for that team and negative when it's good for the opponent.
/// AI_WEIGHTS says how much each counts.</summary>
public struct EvaluationTerms
{
    /// <summary>Goals of difference scored since the search started.</summary>
    public double Goal;

    /// <summary>+1 if the team has the ball, -1 if the opponent does.</summary>
    public double Possession;

    /// <summary>When nobody has the ball: from -1 to +1, by how much nearer the team's closest
    /// player is than the opponent's.</summary>
    public double LooseBall;

    /// <summary>For whichever team has the ball: from 0 with the ball on their own goal, growing
    /// up the pitch until it's AI_PROGRESS_STOP tiles from the goal they attack. Closer than that
    /// it stops growing: in shooting range the ball is only worth the shot it sets up, so
    /// holding it near goal never beats shooting. A loose ball counts for nobody, so kicking it
    /// away upfield gains nothing. Curved by AI_PROGRESS_CURVE: above 1, holding the ball in
    /// midfield is worth little and the final third a lot.</summary>
    public double Progress;

    /// <summary>The chance a shot from where the ball is goes in, for whichever team has it.</summary>
    public double ShotChance;

    /// <summary>Minus the chance the opponents win the ball on their next turn by moving across the
    /// carrier, counting every tackle they can try. Only when the opponents move next.</summary>
    public double BallSafety;

    /// <summary>The best shot chance the carrier's team can set up on its next turn. Only when that
    /// team moves next.</summary>
    public double ShotThreat;

    /// <summary>How well the carrier can pass to each teammate, averaged over the teammates. So
    /// defenders also gain by standing next to passing lanes.</summary>
    public double Support;

    /// <summary>For a team defending against a ball carrier: the fraction of its players between the
    /// ball and their own goal.</summary>
    public double Cover;

    /// <summary>For a team defending against a ball carrier: 1 if one of its players is next to the
    /// carrier, 0.5 if two tiles away (close enough to step in and tackle).</summary>
    public double Pressing;

    /// <summary>The fraction of the carrier's teammates who are ahead of the ball and unmarked.</summary>
    public double Runs;

    /// <summary>Minus the chance of being tackled on the carrier's safest step, reduced by how good
    /// their best pass out is. So defenders gain by boxing the carrier in from more than one side.</summary>
    public double Trapped;

    /// <summary>Each term with its name in AI_WEIGHTS.</summary>
    public readonly IEnumerable<(string Name, double Amount)> Named() =>
    [
        ("goal", Goal), ("possession", Possession), ("loose_ball", LooseBall), ("progress", Progress),
        ("shot_chance", ShotChance), ("ball_safety", BallSafety), ("shot_threat", ShotThreat),
        ("support", Support), ("cover", Cover), ("pressing", Pressing), ("runs", Runs), ("trapped", Trapped),
    ];
}
