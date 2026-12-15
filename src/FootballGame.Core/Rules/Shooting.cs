namespace FootballGame.Core;

/// <summary>The chances of shots going in.</summary>
public static class Shooting
{
    /// <summary>Chance a shot from coord is on target (before the keeper), or null if it's
    /// too far to shoot.</summary>
    public static double? ShotChance(Board board, Team team, Hex coord)
    {
        int distance = HexMath.Distance(coord, board.GoalAttackedBy(team));
        return board.Settings.ShotChance.TryGetValue(distance, out double chance) ? chance : null;
    }

    /// <summary>Chance the defending team's keeper saves an on-target shot, by their distance
    /// from goal. 0 with no keeper, or a keeper outside their box (saves are a
    /// goalkeeping action).</summary>
    public static double KeeperSaveChance(Board board, Team defending)
    {
        var keeper = board.KeeperTile(defending);
        if (keeper == null || !board.InBox(keeper.Coord, defending))
            return 0;
        int distance = HexMath.Distance(keeper.Coord, board.OwnGoal(defending));
        return board.Settings.KeeperSaveChance.TryGetValue(distance, out double chance) ? chance : 0;
    }

    /// <summary>Chance a shot from coord actually goes in: on target and not saved. 0 if
    /// it's too far to shoot.</summary>
    public static double ScoringChance(Board board, Team team, Hex coord) =>
        (ShotChance(board, team, coord) ?? 0) * (1 - KeeperSaveChance(board, team.Other()));
}
