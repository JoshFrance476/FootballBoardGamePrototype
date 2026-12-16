using FootballGame.Core;
using FootballGame.Sprites;
using Microsoft.Xna.Framework;
using Game = FootballGame.Core.Game;

namespace FootballGame.Drawing;

/// <summary>A border to mark a tile with (selected, a target...): its colour and how thick it is in coloured-hex
/// mode. With the art it's the highlight sprite in that colour.</summary>
public readonly record struct TileBorder(Colour Colour, int Width);

/// <summary>Draws the pitch, its players and the ball, and the highlights over them: the board half of
/// render.Renderer.
///
/// It's drawn with the art if the layout uses it, otherwise as coloured hexes. With the art, tile
/// highlights go on the pitch first and the players over them, so the match draws the board without its
/// players, then the previews and route, then the players (see <see cref="MatchPainter"/>).
///
/// Positions are in layout units, like the rest of the drawing. The art is placed on whole pixels.</summary>
public sealed class PitchPainter(Painter painter, Settings settings, SpriteLibrary sprites, PitchLayout layout)
{
    /// <summary>Where the ball is drawn: on the board's ball tile, somewhere else, between two tiles, or not at
    /// all.</summary>
    public readonly record struct BallAt(Hex? Coord, bool FromBoard, BallOnItsWay? Moving = null)
    {
        public static readonly BallAt Board = new(null, true);
        public static readonly BallAt Nowhere = new(null, false);
        public static BallAt On(Hex coord) => new(coord, false);

        /// <summary>On its way from the middle of one tile to the middle of another.</summary>
        /// <param name="from">The tile it left.</param>
        /// <param name="to">The tile it's going to.</param>
        /// <param name="share">How much of the way it's gone, from 0 to 1.</param>
        /// <param name="turns">How many times it's turned round so far, clockwise.</param>
        /// <param name="height">How high it is, in the art's pixels.</param>
        /// <param name="beyond">How far past that tile it's really going, in tiles to the right: into a goal.</param>
        public static BallAt Between(Hex from, Hex to, double share, double turns, double height = 0, double beyond = 0) =>
            new(null, false, new(from, to, share, turns, height, beyond));

        public Hex? Find(Core.Board board) => FromBoard ? board.Ball : Coord;
    }

    // For shadows (Standing.FootRise): half the depth of the players' bases, and of the ball
    private const int PlayerFootRise = 10, BallFootRise = 3;

    /// <summary>A player sliding from one tile to another, a share of the way there from 0 to 1.</summary>
    public readonly record struct OnTheWay(Hex From, Hex To, double Share);

    /// <summary>What's drawn somewhere other than where the board has it, while it's moving.</summary>
    /// <param name="Ball">Where the ball is.</param>
    /// <param name="Players">Players on their way, by the tile the board has them on.</param>
    /// <param name="Frame">The match's frame to draw them on. While a goal goes in it's the one before, as everyone's
    /// back at kick-off in the next.</param>
    public readonly record struct InMotion(BallAt Ball, IReadOnlyDictionary<Hex, OnTheWay> Players, int Frame);

    /// <summary>A ball between two tiles: see BallAt.Between.</summary>
    public readonly record struct BallOnItsWay(Hex From, Hex To, double Share, double Turns, double Height = 0, double Beyond = 0);

    public PitchLayout Layout => layout;

    private double HexSize => layout.HexSize;

    /// <summary>A marker's size from the settings, as big as the tiles (render.scaled).</summary>
    private double Scaled(double size) => layout.Marker(size);

    private Spot Centre(Hex coord) => layout.Centre(coord);

    private static IEnumerable<Spot> Corners(Spot centre, double size) =>
        HexMath.Corners(new(centre.X, centre.Y), size).Select(corner => new Spot(corner.X, corner.Y));

    private Colour NoAlpha(Colour colour) => colour with { Alpha = null };

    // --- The board ---

    /// <summary>The pitch, its players and the ball.</summary>
    /// <param name="board">The board.</param>
    /// <param name="borders">Tiles to mark, in the order to draw them.</param>
    /// <param name="hidden">A tile whose player isn't drawn, because they're being dragged.</param>
    /// <param name="ball">Where the ball is. Default: the board's ball tile.</param>
    /// <param name="shaded">Tiles washed over with shade, under the players.</param>
    /// <param name="shade">The see-through colour for them.</param>
    /// <param name="players">False (with the art only): leave the players and the ball for DrawPlayers, so more
    /// highlights can go under them first.</param>
    /// <param name="sliding">Players on their way to the tiles they're on.</param>
    public void DrawBoard(Board board, IReadOnlyList<(Hex Coord, TileBorder Border)> borders, Hex? hidden = null,
                          BallAt? ball = null, IReadOnlyCollection<Hex>? shaded = null, Colour? shade = null,
                          bool players = true, IReadOnlyDictionary<Hex, OnTheWay>? sliding = null)
    {
        var ballAt = ball ?? BallAt.Board;
        if (layout.UsesArt)
        {
            DrawArtPitch(board, borders, shaded ?? [], shade);
            if (players)
                DrawPlayers(board, hidden, ballAt, sliding);
            return;
        }
        var byCoord = borders.GroupBy(border => border.Coord).ToDictionary(group => group.Key, group => group.Last().Border);
        foreach (var tile in board.Tiles)
            DrawTile(tile, byCoord.TryGetValue(tile.Coord, out var border) ? border : null, board,
                     tile.Coord == hidden || sliding?.ContainsKey(tile.Coord) == true ? null : tile.Player);
        if (shaded is { Count: > 0 } && shade is { } wash)
            foreach (var coord in shaded)
                painter.Polygon(wash, Corners(Centre(coord), HexSize));
        // Players are whole hexes here, so one on their way is a hex going over the others
        foreach (var way in sliding?.Values ?? [])
            if (board.Find(way.To) is { Player: { } player } tile)
            {
                var centre = Along(way.From, way.To, way.Share);
                painter.Polygon(FillOf(tile, player, board), Corners(centre, HexSize));
                DrawPlayerMarks(centre, player);
            }
        if (ballAt.Find(board) is { } at)
            painter.Circle(settings.BallColour, WhereIs(at, sliding), Scaled(settings.BallRadius));
        else if (ballAt.Moving is { } moving)
        {
            var ground = OnItsWay(moving);
            void DrawMoving() =>
                painter.Circle(settings.BallColour, ground with { Y = ground.Y - layout.Lift(moving.Height) }, Scaled(settings.BallRadius));
            if (moving.Beyond == 0 || moving.Height < settings.GoalHeight)
                DrawMoving();
            else
            {
                // A shot that goes off the pitch goes out of sight at the edge of the goal's tile
                int edge = painter.View.ToPixels(new Spot(Centre(moving.To).X + Math.Sign(moving.Beyond) * HexSize * Math.Sqrt(3) / 2, 0)).X;
                using (painter.ClipPixels(moving.Beyond < 0 ? new(edge, 0, painter.Size.X - edge, painter.Size.Y) : new(0, 0, edge, painter.Size.Y)))
                    DrawMoving();
            }
        }
    }

    /// <summary>The ground under a moving ball, in layout units.</summary>
    private Spot OnItsWay(BallOnItsWay ball)
    {
        var at = Along(ball.From, ball.To, ball.Share);
        double tile = Centre(ball.To + new Hex(1, 0)).X - Centre(ball.To).X;
        return at with { X = at.X + ball.Beyond * tile * ball.Share };
    }

    /// <summary>Part of the way from one tile to another, in layout units.</summary>
    private Spot Along(Hex start, Hex end, double share)
    {
        var (from, to) = (Centre(start), Centre(end));
        return new(from.X + (to.X - from.X) * share, from.Y + (to.Y - from.Y) * share);
    }

    /// <summary>Where a tile's player is: the middle of it, unless they're still on their way.</summary>
    private Spot WhereIs(Hex coord, IReadOnlyDictionary<Hex, OnTheWay>? sliding) =>
        sliding?.TryGetValue(coord, out var way) == true ? Along(way.From, way.To, way.Share) : Centre(coord);

    /// <summary>The same in pixels, on the bent pitch if it's bent: where to draw what stands on it.</summary>
    private Point PixelOf(Hex coord, IReadOnlyDictionary<Hex, OnTheWay>? sliding) => layout.OnScreen(
        sliding?.ContainsKey(coord) == true ? painter.View.ToPixels(WhereIs(coord, sliding)) : layout.CentrePixel(coord));

    /// <summary>The art's pitch and its tile highlights: the field and grid, shaded tiles, and each
    /// marked tile, with the selected one last.</summary>
    private void DrawArtPitch(Board board, IReadOnlyList<(Hex Coord, TileBorder Border)> borders,
                              IReadOnlyCollection<Hex> shaded, Colour? shade)
    {
        var pitch = sprites.Pitch(settings.ShowGrid);
        painter.Picture(pitch.Texture, layout.Field, layout.ArtScale);
        foreach (var coord in shaded)
            ShadeTile(coord, shade!.Value);
        var selected = new List<Hex>();
        foreach (var (coord, border) in borders)
        {
            if (NoAlpha(border.Colour) == NoAlpha(settings.SelectedColour))
                selected.Add(coord);        // on top of the other highlights
            else
                Highlight(coord, NoAlpha(border.Colour));
        }
        foreach (var coord in selected)
            Highlight(coord, NoAlpha(settings.SelectedColour));
    }

    /// <summary>The highlight's shape in a colour on a tile (art only): just its outline, or the whole hexagon.</summary>
    private void Highlight(Hex coord, Colour colour, bool filled = false) =>
        HighlightAt(layout.CentrePixel(coord), colour, filled);

    /// <summary>Outlines use the smooth highlight marker, or the pixel-art one if there isn't a marker. The whole
    /// hexagon is always the pixel-art one's, filled in: a marker needn't be a closed shape that can be filled.
    ///
    /// The tiles at the edges stick out past the white lines round the pitch, but highlights stop just inside them.</summary>
    private void HighlightAt(Point pixel, Colour colour, bool filled = false)
    {
        if (!filled && sprites.Marker("highlight", layout.ArtScale) is var (marker, tint))
            DrawInsideLines(marker, pixel, 1, tint ? colour : null);
        else
            DrawInsideLines(sprites.HighlightShape(filled), pixel, layout.ArtScale, colour);
    }

    private void DrawInsideLines(Sprite sprite, Point pixel, int scale, Colour? tint)
    {
        if (sprites.PitchLines is { } lines)
        {
            var (inside, art) = (lines.Inside, layout.ArtScale);
            var allowed = new Rectangle(layout.Field.X + inside.X * art, layout.Field.Y + inside.Y * art, inside.Width * art, inside.Height * art);
            // Clipping interrupts the drawing, so it's only for the ones that need it
            if (!allowed.Contains(sprite.Covers(pixel, scale)))
            {
                using (painter.ClipPixels(allowed))
                    sprite.Draw(painter, pixel, scale, tint);
                return;
            }
        }
        sprite.Draw(painter, pixel, scale, tint);
    }

    /// <summary>With the art: the players, ball, goals and corner posts, the furthest back first so nearer ones overlap them.
    /// (Coloured hexes have them drawn by DrawBoard.)</summary>
    public void DrawPlayers(Board board, Hex? hidden = null, BallAt? ball = null,
                            IReadOnlyDictionary<Hex, OnTheWay>? sliding = null)
    {
        if (!layout.UsesArt)
            return;
        // Each with how far down the screen it counts as being
        var standing = new List<(Standing Thing, int Depth)>();
        // By where they are now, not their tiles, so someone on their way goes behind and in front of the right players
        foreach (var (tile, pixel) in board.Tiles.Where(tile => tile.Player != null && tile.Coord != hidden)
                                                 .Select(tile => (tile, PixelOf(tile.Coord, sliding)))
                                                 .OrderBy(each => each.Item2.Y).ThenBy(each => each.Item2.X))
        {
            var player = tile.Player!;
            standing.Add((new(PlayerSprite(player.Team, player.Facing, player.Look, player.Shirt), pixel, PlayerFootRise), pixel.Y));
        }

        var ballAt = ball ?? BallAt.Board;
        var place = BallPlace.InOrder;
        (Standing Thing, int Depth)? ballThing = null;
        if (ballAt.Find(board) is { } at)
            // A carried ball is drawn lower down, but it counts as being where its player is
            ballThing = (new(sprites.Ball, BallPixel(at, board, sliding), BallFootRise), PixelOf(at, sliding).Y);
        else if (ballAt.Moving is { } moving)
        {
            // In the air, it counts as being where the ground under it is
            var ground = layout.OnScreen(painter.View.ToPixels(OnItsWay(moving)));
            ballThing = (new(sprites.Ball, ground, BallFootRise, moving.Turns, (int)Math.Round(moving.Height * layout.ArtScale)), ground.Y);
            place = PlaceOf(moving);
        }
        if (ballThing is { } found)
        {
            // Behind players whose middle is further down than it, and in front of the rest, so in front of whoever has it
            int index = place switch
            {
                BallPlace.InGoal => 0,
                BallPlace.OverGoal => standing.Count,
                _ => standing.Count(each => each.Depth <= found.Depth),
            };
            standing.Insert(index, found);
        }
        painter.GroundDone(layout, [.. standing.Select(each => each.Thing)]);

        // These go between the players: the far half of a goal behind its goalkeeper, and the near half in front
        var posts = new Queue<(DrawnPicture Picture, double Foot)>(Posts().OrderBy(post => post.Foot));
        layout.Overhang = Math.Max(0, -posts.Select(post => post.Picture.Corner.Y).DefaultIfEmpty().Min());
        // A high ball can go up past the top too. Then it's all the room there is, not just what the ball needs, as the
        // effects need new pictures each time this changes
        if (standing.Any(each => each.Thing.Lift > 0
                                 && each.Thing.Sprite.Covers(each.Thing.DrawnAt, layout.ArtScale).Top < layout.Area.Y - layout.Overhang))
            layout.Overhang = Math.Max(layout.Overhang, layout.Area.Y);
        foreach (var (thing, depth) in standing)
        {
            bool isBall = thing.Sprite == sprites.Ball;
            // All of the net is over a ball in a goal, and under one that's going over the bar
            if (!(isBall && place == BallPlace.InGoal))
                while (posts.TryPeek(out var post) && (depth > post.Foot || (isBall && place == BallPlace.OverGoal)))
                    DrawPost(posts.Dequeue());
            if (isBall && place == BallPlace.OverGoal)
                DrawGoingOff(thing, toLeft: ballAt.Moving!.Value.Beyond < 0);
            else
                DrawThing(thing);
        }
        foreach (var post in posts)
            DrawPost(post);

        void DrawThing(Standing thing)
        {
            if (thing.Turns == 0)
                thing.Sprite.Draw(painter, thing.DrawnAt, layout.ArtScale);
            else
                painter.Turned(thing.Sprite, thing.DrawnAt, layout.ArtScale, thing.Turns);
        }

        // As if the space beside the pitch is in front of it: only the part that's over the pitch is drawn. The edge can
        // be slanted and clipping can't, so it's done a row of the art's pixels at a time
        void DrawGoingOff(Standing thing, bool toLeft)
        {
            var covers = thing.Sprite.Covers(thing.DrawnAt, layout.ArtScale);
            covers.Inflate(layout.ArtScale * 3, layout.ArtScale * 3);       // it's wider part of the way through a turn
            if (toLeft ? covers.Left >= layout.EdgeAt(covers.Top, true) && covers.Left >= layout.EdgeAt(covers.Bottom, true)
                       : covers.Right <= layout.EdgeAt(covers.Top, false) && covers.Right <= layout.EdgeAt(covers.Bottom, false))
            {
                DrawThing(thing);
                return;
            }
            for (int y = covers.Top; y < covers.Bottom; y += layout.ArtScale)
            {
                int edge = Math.Clamp(layout.EdgeAt(y, toLeft), covers.Left, covers.Right);
                using (painter.ClipPixels(toLeft ? new(edge, y, covers.Right - edge, layout.ArtScale)
                                                 : new(covers.Left, y, edge - covers.Left, layout.ArtScale)))
                    DrawThing(thing);
            }
        }

        void DrawPost((DrawnPicture Picture, double Foot) post) =>
            painter.Picture(post.Picture.Texture, layout.Field + post.Picture.Corner);
    }

    /// <summary>Where a ball is drawn among everything else: by how far down the pitch it is, or, for a shot that's
    /// reached a goal, under the net or over the bar.</summary>
    private enum BallPlace { InOrder, InGoal, OverGoal }

    private BallPlace PlaceOf(BallOnItsWay ball)
    {
        if (ball.Beyond == 0 || sprites.PitchLines is not { } lines)
            return BallPlace.InOrder;
        // How far past the goal line it is, on the flat pitch as the lines are
        double x = (painter.View.ToPixels(OnItsWay(ball)).X - layout.Field.X) / (double)layout.ArtScale;
        double past = ball.Beyond < 0 ? lines.Left - x : x - lines.Right;
        if (ball.Height >= settings.GoalHeight)
            return past > -sprites.Ball.Size.X ? BallPlace.OverGoal : BallPlace.InOrder;       // before it touches the bar
        return past > 0 ? BallPlace.InGoal : BallPlace.InOrder;
    }

    /// <summary>Both goals, in halves, and the corner posts, with how far down the screen each one's post is. Players
    /// further down than that are in front of it.</summary>
    private IEnumerable<(DrawnPicture Picture, double Foot)> Posts()
    {
        if (sprites.PitchLines is not { } lines)
            yield break;
        var ground = new Ground(lines, sprites.PitchSize, layout.ArtScale, layout.Bend);
        var goal = new GoalSize(settings.GoalHeight, settings.GoalWidth, settings.GoalNetTop, settings.GoalThickness);
        var corner = new CornerSize(settings.CornerHeight, settings.CornerThickness, settings.CornerFlag);
        foreach (bool near in new[] { false, true })
            foreach (bool left in new[] { true, false })
            {
                var half = new GoalArt.Look(left, near, goal, ground);
                yield return (sprites.Goals.Get(half), layout.Field.Y + GoalArt.PointOf(half, 0, near ? 1 : 0, 0).Y);
                var post = new CornerArt.Look(left, near, corner, ground);
                yield return (sprites.CornerPosts.Get(post), layout.Field.Y + CornerArt.PointOf(post, 0).Y);
            }
    }

    /// <summary>Wash a see-through colour over a tile.</summary>
    public void ShadeTile(Hex coord, Colour colour)
    {
        if (layout.UsesArt)
            Highlight(coord, colour with { Alpha = colour.Alpha ?? 255 }, filled: true);
        else
            painter.Polygon(colour, Corners(Centre(coord), HexSize));
    }

    /// <summary>The shirt to draw (render.shirt_name): the player's own, from a replay, or else the team's,
    /// or the first there is if that one isn't in the art.</summary>
    public string ShirtName(Team team, string? wearing = null) =>
        sprites.ShirtOr(string.IsNullOrEmpty(wearing) ? settings.TeamShirts[team] : wearing);

    private Sprite PlayerSprite(Team team, int facing, PlayerLook? look, string? wearing = null) =>
        sprites.Player(ShirtName(team, wearing), facing, look);

    /// <summary>A player being dragged, centred on a point.</summary>
    public void DrawPlayerAt(Spot point, Team team, bool keeper = false, int? facing = null, PlayerLook? look = null)
    {
        if (layout.UsesArt)
        {
            PlayerSprite(team, facing ?? Facing.Right, look, settings.ShirtsFor(keeper)[team])
                .Draw(painter, painter.View.ToPixels(point), layout.ArtScale);
            return;
        }
        painter.Polygon(keeper ? settings.KeeperColours[team] : settings.TeamColours[team], Corners(point, HexSize));
        if (facing is { } way)
            DrawFacing(point, way);
    }

    /// <summary>Where an action can take a player and the ball: the player's destinations outlined in the team's
    /// colour, the ball's circled, and a turn as a yellow facing marker.</summary>
    public void DrawActionShape(ActionShape shape, Team team)
    {
        var colour = settings.TeamColours[team];
        double inner = HexSize - Scaled(settings.PreviewPlayerInset);
        foreach (var coord in shape.Players)
        {
            painter.Polygon(colour, Corners(Centre(coord), inner), settings.PreviewPlayerWidth);
            if (shape.EndFacing is { } facing)
                DrawFacing(Centre(coord), facing, colour);
        }
        foreach (var coord in shape.Balls)
            painter.Circle(settings.BallColour, Centre(coord), Scaled(settings.BallRadius) + 2, settings.PreviewBallWidth + 1);
        if (shape.Turn && shape.Players.Count == 0)
            DrawFacing(Centre(shape.From), shape.EndFacing!.Value, settings.Yellow);
    }

    /// <summary>The ball being dragged, centred on a point.</summary>
    public void DrawBallAt(Spot point)
    {
        if (layout.UsesArt)
        {
            sprites.Ball.Draw(painter, painter.View.ToPixels(point), layout.ArtScale);
            return;
        }
        painter.Circle(settings.BallColour, point, 8);
        painter.Circle(settings.Black, point, 8, 1);
    }

    /// <summary>The border a tile should have, if any.</summary>
    public TileBorder? BorderOf(Tile tile, Tile? selected, ICollection<Hex> targets, Hex? highlight = null,
                                ICollection<Hex>? steps = null, ICollection<Hex>? previews = null)
    {
        if (tile == selected || tile.Coord == highlight)
            return new(settings.SelectedColour, settings.SelectedBorderWidth);
        if (targets.Contains(tile.Coord))
            return new(settings.MoveTargetColour, settings.BorderWidth);
        if (previews?.Contains(tile.Coord) == true)
            return new(settings.PreviewTargetColour, settings.BorderWidth);
        if (steps?.Contains(tile.Coord) == true)
            return new(settings.StepTargetColour, settings.StepTargetWidth);
        return null;
    }

    private Colour FillOf(Tile tile, Player? player, Board board) => FillColour(settings, tile, player, board);

    /// <summary>A coloured hex's colour (render.tile_fill_colour): its player's team, a goal, the boxes, or
    /// grass.</summary>
    public static Colour FillColour(Settings settings, Tile tile, Player? player, Board board)
    {
        if (player != null)
            return (player.IsKeeper ? settings.KeeperColours : settings.TeamColours)[player.Team];
        if (board.GoalSide(tile.Coord) is { } side)
            return settings.GoalColours[side];
        if (board.InBox(tile.Coord, Team.Home) || board.InBox(tile.Coord, Team.Away))
            return settings.BoxColour;
        return settings.PitchGreen;
    }

    /// <summary>A coloured hex, with its player's facing and number.</summary>
    private void DrawTile(Tile tile, TileBorder? border, Board board, Player? player)
    {
        var centre = Centre(tile.Coord);
        var colour = FillOf(tile, player, board);
        if (border is not { } edge)
            painter.Polygon(colour, Corners(centre, HexSize));
        else
        {
            // The whole hex in the border's colour, then a smaller one inside in the fill's. Making the corners
            // width * 2 / sqrt(3) closer pulls every edge in by exactly the width, so the border is even.
            painter.Polygon(edge.Colour, Corners(centre, HexSize));
            double inner = HexSize - Scaled(edge.Width) * 2 / Math.Sqrt(3);
            if (inner > 0)
                painter.Polygon(colour, Corners(centre, inner));
        }
        if (player != null)
            DrawPlayerMarks(centre, player);
    }

    /// <summary>A coloured hex's player: the way they face and their number.</summary>
    private void DrawPlayerMarks(Spot centre, Player player)
    {
        DrawFacing(centre, player.Facing);
        if (player.Number is { } number)
            DrawNumber(centre, number);
    }

    /// <summary>The player's shirt number in the top half of their tile, above the ball.</summary>
    private void DrawNumber(Spot centre, int number)
    {
        int size = Math.Max(9, (int)Math.Round(HexSize * settings.PlayerNumberScale, MidpointRounding.ToEven));
        painter.Text(number.ToString(), (centre.X, centre.Y - HexSize * 0.5), size, settings.PlayerNumberColour,
                     Anchor.Centre, bold: true);
    }

    /// <summary>A small triangle pointing from the tile's centre the way the player faces.</summary>
    public void DrawFacing(Spot centre, int facing, Colour? colour = null)
    {
        // Which way that is on the screen, from the hex layout itself
        var way = HexMath.ToPixel(HexMath.Directions[facing], 1);
        double length = Math.Sqrt(way.X * way.X + way.Y * way.Y);
        double ux = way.X / length, uy = way.Y / length;
        double px = -uy, py = ux;       // across it, for the back edge
        double tip = Scaled(settings.FacingTip), back = Scaled(settings.FacingBase), half = Scaled(settings.FacingHalfWidth);
        double bx = centre.X + ux * back, by = centre.Y + uy * back;
        painter.Polygon(colour ?? settings.FacingColour,
                        [new(centre.X + ux * tip, centre.Y + uy * tip), new(bx + px * half, by + py * half),
                         new(bx - px * half, by - py * half)]);
    }

    /// <summary>The ball on its tile. With the art, a player holding it (if the board is given) has it low and
    /// in front of them.</summary>
    public void DrawBall(Hex coord, Board? board = null)
    {
        if (!layout.UsesArt)
        {
            painter.Circle(settings.BallColour, Centre(coord), Scaled(settings.BallRadius));
            return;
        }
        sprites.Ball.Draw(painter, BallPixel(coord, board), layout.ArtScale);
    }

    /// <summary>With the art: where the ball's pivot goes, in pixels.</summary>
    private Point BallPixel(Hex coord, Board? board, IReadOnlyDictionary<Hex, OnTheWay>? sliding = null)
    {
        var at = PixelOf(coord, sliding);
        if (board?.PlayerAt(coord) is not { } holder)
            return at;
        var offset = sprites.CarryOffset(ShirtName(holder.Team, holder.Shirt), holder.Facing);
        return at + new Point(offset.X * layout.ArtScale, offset.Y * layout.ArtScale);
    }

    // --- Previews ---

    /// <summary>Where the chosen action would move the player, outlined in their team's colour, with their
    /// facing if every option there ends facing the same way.</summary>
    public void DrawPlayerPreviews(Game game)
    {
        if (game.Selected?.Player is not { } player)
            return;
        var colour = settings.TeamColours[player.Team];
        var facings = new List<(Hex Coord, HashSet<int> Ways)>();      // in the order the options give them
        foreach (var outcome in game.PreviewOptions.Values)
        {
            if (outcome.PlayerTo == game.Selected.Coord)
                continue;
            var found = facings.FirstOrDefault(entry => entry.Coord == outcome.PlayerTo);
            if (found.Ways == null)
                facings.Add(found = (outcome.PlayerTo, []));
            found.Ways.Add(outcome.Facing);
        }
        foreach (var (coord, ways) in facings)
        {
            var centre = Centre(coord);
            if (layout.UsesArt)
                HighlightAt(painter.View.ToPixels(centre), colour);
            else
                painter.Polygon(colour, Corners(centre, HexSize - Scaled(settings.PreviewPlayerInset)),
                                settings.PreviewPlayerWidth);
            if (ways.Count == 1)
                DrawFacing(centre, ways.First(), colour);
        }
    }

    /// <summary>Where the chosen (or hovered) action would send the ball, circled.</summary>
    public void DrawBallPreviews(Game game)
    {
        foreach (var coord in game.PreviewOptions.Values.Select(outcome => outcome.BallTo).OfType<Hex>().Distinct())
        {
            // These go over the players, so after the pitch is bent
            var centre = layout.Bend == null ? Centre(coord) : painter.View.FromPixels(layout.OnScreen(layout.CentrePixel(coord)));
            painter.Circle(settings.BallColour, centre, Scaled(settings.BallRadius), settings.PreviewBallWidth);
        }
    }

    /// <summary>Where the hovered move goes (Game.FindHoverRoute): the tiles the player's route crosses and
    /// a ground pass crosses are washed over, and the opponents who'd tackle or could intercept are
    /// outlined. A lofted ball crosses no tiles: the ones it could land on if it misses are washed over
    /// instead.</summary>
    public void DrawRoute(HoverRoute? route)
    {
        if (route == null)
            return;
        foreach (var (coords, colour) in new[] { (route.RouteTiles, settings.RouteColour),
                                                 (route.BallTiles, settings.BallRouteColour),
                                                 (route.MissTiles, settings.MissColour) })
            foreach (var coord in coords)
                WashTile(coord, NoAlpha(colour));
        foreach (var coord in route.Threats)
        {
            if (layout.UsesArt)
                Highlight(coord, NoAlpha(settings.ThreatColour));
            else
                painter.Polygon(settings.ThreatColour, Corners(Centre(coord), HexSize - Scaled(3)), Math.Max(2, Scaled(4)));
        }
    }

    /// <summary>A see-through wash of a colour over a tile, with an outline (render._highlight_tile).</summary>
    private void WashTile(Hex coord, Colour colour)
    {
        var centre = Centre(coord);
        var wash = colour with { Alpha = (byte)settings.RouteWashAlpha };
        if (layout.UsesArt)
        {
            HighlightAt(painter.View.ToPixels(centre), wash, filled: true);
            HighlightAt(painter.View.ToPixels(centre), colour);
            return;
        }
        // Python draws the wash on a picture of its own, in pixels, and puts that at the centre less the size.
        // pygame cuts the picture's position and the corners down to whole pixels, rather than rounding them.
        double size = HexSize;
        var left = new Point((int)Math.Floor(centre.X - size), (int)Math.Floor(centre.Y - size));
        painter.PixelPolygon(wash, [.. HexMath.Corners(new(size, size), size)
                                          .Select(corner => left + new Point((int)Math.Floor(corner.X), (int)Math.Floor(corner.Y)))]);
        painter.Polygon(colour, Corners(centre, size - Scaled(3)), Math.Max(2, Scaled(3)));
    }
}
