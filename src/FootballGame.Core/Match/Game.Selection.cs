namespace FootballGame.Core;

/// <summary>What to draw for the tile under the mouse, when something could go wrong there.</summary>
public sealed record HoverRoute
{
    /// <summary>Tiles the player's route crosses (start and end not counted).</summary>
    public IReadOnlyList<Hex> RouteTiles { get; init; } = [];
    /// <summary>Tiles a pass along the ground crosses.</summary>
    public IReadOnlyList<Hex> BallTiles { get; init; } = [];
    /// <summary>Where a lofted ball could land if it misses.</summary>
    public IReadOnlyList<Hex> MissTiles { get; init; } = [];
    /// <summary>Opponents who'd tackle, could intercept or could get a missed lofted ball.</summary>
    public required IReadOnlyList<Hex> Threats { get; init; }
}

/// <summary>The human player's side of a match: the selected player, the chosen action, what
/// clicks do, and what the screen shows about them.</summary>
public sealed partial class Game
{
    /// <summary>The tile whose player is selected (either team), or null.</summary>
    public Tile? Selected { get; set; }

    /// <summary>The action waiting for a target to be clicked, or null.</summary>
    public string? ChosenAction { get; set; }

    /// <summary>The action whose button is under the mouse, or null.</summary>
    public string? HoverAction { get; set; }

    /// <summary>The tile under the mouse, or null.</summary>
    public Hex? HoverTile { get; set; }

    private static readonly OrderedDictionary<Hex, Outcome> NoOptions = [];

    private void ClearSelection()
    {
        Selected = null;
        ChosenAction = null;
    }

    /// <summary>The selected player's actions, in button order.</summary>
    public IReadOnlyList<string> AvailableActions => Selected?.Player?.Actions ?? [];

    /// <summary>True if the selected player is on the other team: their actions can be looked at
    /// (previewed) but not used.</summary>
    public bool ViewingOpponent => Selected?.Player is { } player && player.Team != ActiveTeam;

    /// <summary>The options for the selected player's action, by tile to click; empty if it can't
    /// be used now. For your own player that includes not having the points for it; for an opponent
    /// it's what the action could do on their turn from here.</summary>
    public OrderedDictionary<Hex, Outcome> OptionsFor(string action)
    {
        if (Selected == null || (!ViewingOpponent && !CanAfford(action)))
            return NoOptions;
        return ActionOutcomes.For(Board, Selected, action);
    }

    public bool CanUse(string action) => OptionsFor(action).Count > 0;

    /// <summary>The action to show destinations for: the chosen one, otherwise the one whose
    /// button is under the mouse.</summary>
    public string? PreviewAction =>
        ChosenAction ?? (HoverAction != null && AvailableActions.Contains(HoverAction) ? HoverAction : null);

    /// <summary>The options to draw for PreviewAction (they may not be clickable). For an action
    /// the player can't use right now (a pass without the ball), where it would go if they
    /// could.</summary>
    public OrderedDictionary<Hex, Outcome> PreviewOptions
    {
        get
        {
            if (PreviewAction is not { } action)
                return NoOptions;
            var options = OptionsFor(action);
            return options.Count > 0 ? options : ActionOutcomes.Preview(Board, Selected!, action);
        }
    }

    /// <summary>True if PreviewAction can be used right now (not just shown).</summary>
    public bool PreviewUsable => PreviewAction is { } action && CanUse(action);

    /// <summary>The options of the chosen action that can be clicked.</summary>
    public OrderedDictionary<Hex, Outcome> Options =>
        ChosenAction == null || ViewingOpponent ? NoOptions : OptionsFor(ChosenAction);

    /// <summary>Tiles the selected player could step to right now (only when no action is chosen,
    /// and only for your own players).</summary>
    public List<Hex> SelectedStepTargets =>
        Selected == null || ChosenAction != null || ViewingOpponent ? [] : StepTargets(Selected);

    // --- Text for the screen ---

    /// <summary>Text for the status line: what the chosen (or hovered) action can do, or the last
    /// result. The chances for a particular tile are in the tooltip (HoverChances).</summary>
    public string Status
    {
        get
        {
            const string hint = "hover over a highlighted tile to see its chances";
            if (PreviewAction is { } action)
            {
                var options = PreviewOptions;
                if (!PreviewUsable)
                    return options.Count == 0 ? $"Can't {action} from here"
                                              : $"Can't {action} now: showing where it would go";
                if (options.Values.Any(outcome => ChanceText.Lines(outcome).Count > 0))
                    return $"{Capitalised(action)}: {hint}";
            }
            else if (ViewingOpponent)
                return $"Viewing a {Settings.TeamNames[Selected!.Player!.Team]} player: " +
                       "hover over an action to see where it goes";
            else if (Selected != null && SelectedStepTargets.Any(target => StepChances(target).Count > 0))
            {
                string note = $"Steps with a tackle: {hint}";
                return Message != "" ? $"{Message} - {note}" : note;
            }
            return Message;
        }
    }

    /// <summary>Like Python's capitalize(): a capital first letter, and the rest small.</summary>
    private static string Capitalised(string text) =>
        text == "" ? "" : char.ToUpperInvariant(text[0]) + text[1..].ToLowerInvariant();

    /// <summary>Lines for the tooltip over the tile under the mouse: the chances of the chosen (or
    /// hovered) action aimed there, or of the selected player stepping there. Empty if there's
    /// nothing to show.</summary>
    public List<string> HoverChances()
    {
        if (HoverTile is not { } coord || Selected?.Player is not { } player)
            return [];
        if (PreviewAction is { } action)
        {
            if (!PreviewOptions.TryGetValue(coord, out var outcome))
                return [];
            var lines = ChanceText.Lines(outcome, board: Board, team: player.Team);
            if (lines.Count > 0 && !PreviewUsable)
                lines.Insert(0, $"If you could {action} now:");
            return lines;
        }
        return SelectedStepTargets.Contains(coord) ? StepChances(coord) : [];
    }

    /// <summary>The routes and threats to draw for the tile under the mouse. Null if it isn't a
    /// target of the chosen (or hovered) action or a step, or if nothing could go wrong on the
    /// way (then nothing is shown).</summary>
    public HoverRoute? FindHoverRoute()
    {
        if (HoverTile is not { } coord || Selected?.Player is not { } player)
            return null;
        if (PreviewAction != null)
        {
            if (!PreviewOptions.TryGetValue(coord, out var outcome))
                return null;
            List<Hex> threats = [.. outcome.CarryTackles.Concat(outcome.Intercepts).Select(risk => risk.At)];
            if (outcome.Tackle is { } tackle)
                threats.Add(tackle.At);
            if (outcome.PushTackle is { } push)
                threats.Add(push.At);
            threats.AddRange(outcome.MissTiles.Where(tile => Board.PlayerAt(tile) is { } other && other.Team != player.Team));
            if (threats.Count == 0 && outcome.MissTiles.Count == 0)
                return null;
            return new HoverRoute
            {
                RouteTiles = Between(outcome.Route),
                BallTiles = Between(outcome.BallRoute),
                MissTiles = outcome.MissTiles,
                Threats = [.. threats.Distinct()],
            };
        }
        if (!SelectedStepTargets.Contains(coord))
            return null;
        var opponents = StepRisks(coord).Select(risk => risk.At).ToList();
        return opponents.Count == 0 ? null : new HoverRoute { Threats = opponents };
    }

    /// <summary>A route without its start and end.</summary>
    private static Hex[] Between(IReadOnlyList<Hex> route) => [.. route.Skip(1).SkipLast(1)];

    /// <summary>The tackles in the selected player's free step: the ones they'd face with the
    /// ball, or the one they'd make without it.</summary>
    private Risk[] StepRisks(Hex target)
    {
        if (Board.Ball == Selected!.Coord)
            return Challenges.CarryTackles(Board, Selected, target);
        return Challenges.MovingTackle(Board, Selected, target) is { } tackle ? [tackle] : [];
    }

    /// <summary>Tooltip lines for the selected player's free step.</summary>
    private List<string> StepChances(Hex target)
    {
        var risks = StepRisks(target);
        if (risks.Length == 0)
            return [];
        return Board.Ball == Selected!.Coord
            ? [ChanceText.GoingPast(risks)]
            : [$"Tackle: {Percent.Of(risks[0].Chance)} to win the ball"];
    }

    // --- Clicks ---

    /// <summary>Handle a click on an action button.</summary>
    public void ChooseAction(string action)
    {
        if (Over || ViewingOpponent)
            return;                     // an opponent's actions can only be looked at
        if (action == ChosenAction)
            ChosenAction = null;        // clicking the chosen action again cancels it
        else if (CanUse(action))
            ChosenAction = action;
    }

    /// <summary>Handle a click on a tile. tile is null for clicks off the board.</summary>
    public void Click(Tile? tile)
    {
        if (tile == null || Over)
            return;

        if (Options.ContainsKey(tile.Coord))
        {
            // A highlighted tile: carry out the action. Checked first, because a target can
            // be another player's tile.
            var result = Perform(new Move(Selected!.Coord, ChosenAction!, tile.Coord))!;
            if (result.GoalFor == null)         // after a goal, the selection has been cleared
            {
                Selected = result.Tile;
                ChosenAction = null;
            }
        }
        else if (SelectedStepTargets.Contains(tile.Coord))
            // A tile the selected player can step to: take the free step
            Selected = Perform(new Move(Selected!.Coord, Move.Step, tile.Coord))!.Tile;
        else
        {
            // A player: select them (an opponent's actions can be looked at). An empty tile
            // that isn't a target: deselect.
            Selected = tile.Player != null ? tile : null;
            ChosenAction = null;
        }
    }
}
