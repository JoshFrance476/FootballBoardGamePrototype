namespace FootballGame.Core.Ai;

/// <summary>Everything that decides what can happen next, as text to compare. Two plans reaching
/// the same position (like the same moves in another order) have the same key.</summary>
internal static class PositionKey
{
    public static string Of(Game game)
    {
        var tiles = game.Board.Tiles;
        return string.Create(tiles.Count + 5, game, static (key, game) =>
        {
            key[0] = (char)game.TurnNumber;
            key[1] = (char)((int)game.ActiveTeam + (game.Over ? 2 : 0) + (game.StartedWithBall ? 4 : 0));
            key[2] = (char)game.ActionPoints;
            key[3] = (char)game.Score.Home;
            key[4] = (char)game.Score.Away;
            // A character for each tile: who's on it, and what they've done this turn
            var tiles = game.Board.Tiles;
            for (int i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                int about = tile.Player is { } player ? 1 + 2 * (int)player.Team + 4 * player.Facing : 0;
                if (game.Stepped.Contains(tile.Coord))
                    about += 32;
                if (game.HadBall.Contains(tile.Coord))
                    about += 64;
                if (game.Board.Ball == tile.Coord)
                    about += 128;
                key[i + 5] = (char)about;
            }
        });
    }
}
