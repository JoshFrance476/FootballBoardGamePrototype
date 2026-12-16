namespace FootballGame.Core;

/// <summary>Where an action can take a player standing on a tile, ignoring everyone else, for showing it on the
/// pitch (menu.action_shape). Tiles off the pitch are left out.</summary>
/// <param name="From">Where the player stands.</param>
/// <param name="Players">The tiles they can end on.</param>
/// <param name="Balls">The tiles the ball can go to.</param>
/// <param name="EndFacing">The way they face afterwards, if the action turns them.</param>
/// <param name="Turn">The action turns them.</param>
public sealed record ActionShape(Hex From, List<Hex> Players, List<Hex> Balls, int? EndFacing, bool Turn)
{
    public static ActionShape Of(Settings settings, string name, Hex coord, int facing, Team team, Board board)
    {
        var action = settings.Actions.GetValueOrDefault(name) ?? new ActionDefinition();

        List<Hex> Tiles(Offsets? offsets)
        {
            var found = new List<Hex>();
            foreach (var offset in offsets?.List ?? [])
            {
                var target = coord + HexMath.OffsetForFacing(offset, facing);
                if (board.Contains(target) && !found.Contains(target))
                    found.Add(target);
            }
            return found;
        }

        var players = Tiles(action.Self);
        var balls = action.Ball is { WithPlayer: true } ? [.. players] : Tiles(action.Ball);
        if (action.Shove == true)
            players = [.. HexMath.Neighbours(coord).Where(board.Contains)];
        if (action.Shoot == true)
            balls.Add(board.GoalAttackedBy(team));
        bool turn = action.Turn == true;
        return new(coord, players, balls, turn ? HexMath.Flipped(facing) : null, turn);
    }

    /// <summary>One line on what the highlighted shape of an action means (menu.describe_shape).</summary>
    public static string Describe(Settings settings, string name)
    {
        var action = settings.Actions.GetValueOrDefault(name) ?? new ActionDefinition();
        var parts = new List<string>();
        if (action.Shove == true)
            parts.Add("shoves a neighbouring opponent back and takes their tile (outlined)");
        else if (action.Tackle == true)
            parts.Add("tackles the opponent with the ball by moving across them (outlined = where the player can end up)");
        else if (action.Self != null)
            parts.Add("outlined = where the player can end up");
        if (action.Shoot == true)
            parts.Add("shoots at the circled goal");
        else if (action.Ball is { WithPlayer: true })
            parts.Add("the ball goes with them");
        else if (action.Ball != null)
            parts.Add(action.Lofted == true ? "circled = where the ball can be lofted to" : "circled = where the ball can be passed to");
        if (action.Turn == true)
            parts.Add("turns them round");
        var requires = action.Requires ?? [];
        if (requires.Contains("possession"))
            parts.Add("needs the ball");
        else if (requires.Contains("no_possession"))
            parts.Add("only without the ball");
        if (requires.Contains("goalkeeper"))
            parts.Add("keepers only");
        return parts.Count > 0 ? string.Join("; ", parts) : "does nothing visible";
    }
}
