using System.Diagnostics;

namespace FootballGame.Core.Ai;

/// <summary>Plays the turns of computer-controlled teams in the live game.
///
/// Searching happens on a background task (on a copy of the game), so the window keeps
/// redrawing. Once a move is chosen it's shown for AI_MOVE_DELAY seconds (player selected, action
/// highlighted, chosen tile marked) before being played.</summary>
public sealed class AiController
{
    private readonly Settings _settings;
    private readonly PerTeam<string>? _controllers;
    private readonly Random _random;

    private Task<SearchResult>? _search;
    private CancellationTokenSource _cancel = new();
    private Move? _pending;             // the chosen move, on show until it's played
    private long _shownAt;

    private readonly TurnPlayer _turnPlayer = new();    // for the planner. Only used by the search task
    private SearchNode? _plan;          // for mcts: the tree to carry on from after the pending move...
    private int _planTurn;              // ...and the turn it belongs to

    /// <param name="settings">The game's settings.</param>
    /// <param name="controllers">"human" or "ai" for each team. Null = the CONTROLLERS setting.</param>
    public AiController(Settings settings, PerTeam<string>? controllers = null)
    {
        _settings = settings;
        _controllers = controllers;
        _random = settings.AiSeed is { } seed ? new Random(seed) : new Random();
    }

    public PerTeam<string> Controllers => _controllers ?? _settings.Controllers;

    public bool Controls(Team team) => Controllers[team] == "ai";

    /// <summary>The tile the AI is about to click, for the board to mark.</summary>
    public Hex? Highlight => _pending?.Target;

    public bool IsThinking => _search is { IsCompleted: false };

    /// <summary>Call once per frame. Advances the AI if it's a computer team's turn.</summary>
    public void Update(Game game)
    {
        if (game.Over || !Controls(game.ActiveTeam))
            return;

        // A chosen move has been on show long enough: play it
        if (_pending is { } move)
        {
            if (Stopwatch.GetElapsedTime(_shownAt).TotalSeconds < _settings.AiMoveDelay)
                return;
            _planTurn = game.TurnNumber;
            game.Perform(move);
            game.Selected = null;
            game.ChosenAction = null;
            _pending = null;
            return;
        }

        if (_search == null)
        {
            StartSearch(game);
            return;
        }
        if (!_search.IsCompleted)
            return;

        // Search finished: show the chosen move before playing it
        var search = _search;
        _search = null;
        if (search.IsCanceled)
            return;                                     // stopped earlier: start again next frame
        var result = search.GetAwaiter().GetResult();   // an error in the search shows up here
        if (_settings.AiDebug)
            Console.WriteLine($"{_settings.TeamNames[game.ActiveTeam]}: {result.Summary()}");
        _pending = result.Move;
        _plan = result.PlanAfter(game);
        _shownAt = Stopwatch.GetTimestamp();
        if (result.Move.From is { } from)
        {
            game.Selected = game.Board[from];
            // For a step, selecting the player shows their step tiles; the chosen one is marked by
            // Highlight
            game.ChosenAction = result.Move.Action == Move.Step ? null : result.Move.Action;
        }
    }

    /// <summary>Stop thinking: the game is paused, being looked back through, or left. The next
    /// Update starts again. A move already on show stays on show.</summary>
    public void Stop()
    {
        if (IsThinking)
            _cancel.Cancel();
    }

    private void StartSearch(Game game)
    {
        if (_cancel.IsCancellationRequested)
            _cancel = new();
        var copy = game.Clone();
        var random = new Random(_random.Next());
        var plan = _planTurn == game.TurnNumber ? _plan : null;
        _plan = null;
        var cancel = _cancel.Token;
        _search = Task.Run(() => Think(copy, random, plan, cancel), cancel);
    }

    /// <summary>Runs on a background task.</summary>
    private SearchResult Think(Game copy, Random random, SearchNode? plan, CancellationToken cancel)
    {
        if (_settings.AiEngine != "planner")
            return Mcts.Choose(copy, new(_settings.AiThinkSeconds, cancel), random, plan);
        var move = _turnPlayer.NextMove(copy, cancel: cancel);
        if (_settings.AiDebug && _turnPlayer.LastPlan is { } info)
            Console.WriteLine($"planner: {info}");
        return new(move, 0, SearchNode.NewRoot());
    }
}
