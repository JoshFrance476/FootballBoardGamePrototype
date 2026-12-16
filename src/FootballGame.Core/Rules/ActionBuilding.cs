namespace FootballGame.Core;

/// <summary>An action's tags, and making new actions from the types they combine (the
/// Actions editor's New).</summary>
public static class ActionBuilding
{
    // --- Tags: what an action does, for showing and filtering ---

    /// <summary>An action's tags, in display order: its own list if it has one, otherwise
    /// worked out from its keys.</summary>
    public static List<string> TagsOf(ActionDefinition action) =>
        InOrder(action.Tags ?? (IEnumerable<string>)AutoTags(action));

    /// <summary>The tags an action's keys give it: moves the player with the ball = dribble,
    /// without it = move (an action carrying the ball that doesn't need it, like reposition,
    /// does both), ball to a tile = pass (lob if lofted; a lofted carry adds lob too), and
    /// shoot, tackle (instead of move), shove and turn.</summary>
    public static List<string> AutoTags(ActionDefinition action)
    {
        var tags = new HashSet<string>();
        bool carries = action.Ball is { WithPlayer: true };
        bool lofted = action.Lofted == true;
        if (action.Self != null && action.Tackle != true && !(carries && action.Requires?.Contains("possession") == true))
            tags.Add("move");
        if (carries)
        {
            tags.Add("dribble");
            if (lofted)
                tags.Add("lob");
        }
        else if (action.Ball != null)
            tags.Add(lofted ? "lob" : "pass");
        if (action.Shoot == true) tags.Add("shoot");
        if (action.Tackle == true) tags.Add("tackle");
        if (action.Shove == true) tags.Add("shove");
        if (action.Turn == true) tags.Add("turn");
        return InOrder(tags);
    }

    private static List<string> InOrder(IEnumerable<string> tags) =>
        [.. ActionDefinition.AllTags.Where(tags.Contains)];

    // --- Building a new action ---

    /// <summary>Why a type can't be added to the types already chosen, or null if it can. The
    /// types have the same names as the tags. The rules follow what one action can do: one
    /// thing happens to the ball (carried, passed or lofted, or shot from the feet), and a
    /// shove or a tackle does nothing else but turn.</summary>
    public static string? TypeBlocked(IEnumerable<string> alreadyChosen, string type)
    {
        var chosen = alreadyChosen.Where(other => other != type).ToHashSet();
        bool Any(params string[] types) => types.Any(chosen.Contains);

        if (chosen.Count == 0)
            return null;
        if (type == "shove" || Any("shove"))
            return chosen.Append(type).All(t => t is "shove" or "turn")
                ? null : "a shove can only be combined with turn";
        if (type == "tackle" || Any("tackle"))
            return chosen.Append(type).All(t => t is "tackle" or "turn")
                ? null : "a tackle already moves the player, and can only be combined with turn";
        if (type == "pass" && Any("lob", "dribble", "shoot"))
            return "the ball can only do one thing: pass, lob, dribble or shoot";
        if (type == "lob" && Any("pass", "shoot"))
            return "the ball can only do one thing: pass, lob or shoot";
        if (type == "dribble" && Any("pass"))
            return "a dribble keeps the ball, so it can't pass as well";
        if (type == "shoot" && Any("pass", "lob"))
            return "the ball can't be passed and shot";
        if (type == "shoot" && Any("move") && !Any("dribble"))
            return "moving away from the ball then shooting can't work: add dribble";
        if (type == "move" && Any("shoot") && !Any("dribble"))
            return "moving away from the ball then shooting can't work: add dribble";
        if (type == "move" && Any("dribble") && Any("lob", "shoot"))
            return "this needs the ball, so it's a dribble: move would add nothing";
        if (type is "lob" or "shoot" && Any("move") && Any("dribble"))
            return "move + dribble works with or without the ball; untick move to need it";
        return null;
    }

    /// <summary>A new action doing the chosen types, with simple starting destinations (one tile
    /// forward to move or dribble, two to pass, three to lob) to be redrawn on the grid. A
    /// dribble moves the player with the ball and needs it; move + dribble moves them either
    /// way, carrying the ball if they have it (like reposition). Lob with dribble is a lofted
    /// carry (over players). A tackle moves the player, only when they haven't got the ball.</summary>
    public static ActionDefinition Build(IEnumerable<string> types)
    {
        var chosen = types.ToHashSet();
        bool Any(params string[] wanted) => wanted.Any(chosen.Contains);

        var action = new ActionDefinition();
        if (Any("pass", "lob", "shoot") || (Any("dribble") && !Any("move")))
            action.Requires = ["possession"];
        else if (Any("tackle") || chosen.SetEquals(["move"]) || chosen.SetEquals(["move", "turn"]))
            action.Requires = ["no_possession"];        // a plain move leaves the ball behind

        // A pass or lob after moving is the action's one choice, so the move is a single offset
        var forward = new Hex(1, 0);
        if (Any("move", "dribble", "tackle"))
            action.Self = Any("pass", "lob") && !Any("dribble") ? Offsets.Single(forward) : Offsets.Choice([forward]);

        if (Any("dribble")) action.Ball = Offsets.CarriedBall;
        else if (Any("pass")) action.Ball = Offsets.Choice([new(2, 0)]);
        else if (Any("lob")) action.Ball = Offsets.Choice([new(3, 0)]);

        if (Any("lob")) action.Lofted = true;
        if (Any("turn")) action.Turn = true;
        if (Any("shoot")) action.Shoot = true;
        if (Any("shove")) action.Shove = true;
        if (Any("tackle")) action.Tackle = true;
        if (Any("shove", "tackle") && !Any("turn"))
            action.FaceMovement = true;
        return action;
    }
}
