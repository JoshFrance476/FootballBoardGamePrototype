using System.Text.Json;
using System.Text.Json.Nodes;
using FootballGame.Core;
using FootballGame.Screens;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Tests;

/// <summary>The match against more of the Python game's, recorded by tests/recording/record_match.py: pictures
/// with coloured hexes, at other window sizes, on a smaller pitch, with routes and tooltips, and looking back;
/// and long runs of random clicks and keys. Both teams are human, there's no turn limit, and the dice are a
/// fixed sequence.</summary>
[Collection("app")]
public sealed class MatchRecordingTests(RunningApp running)
{
    private static readonly JsonElement Recorded =
        JsonDocument.Parse(File.ReadAllText(ReferenceData.TestDataPath("match"))).RootElement;

    private static string Picture(string name) =>
        Path.Combine(Path.GetDirectoryName(ReferenceData.TestDataPath("match"))!, "match", name + ".png");

    public static TheoryData<string> PictureNames() =>
        [.. Recorded.GetProperty("pictures").EnumerateArray().Select(picture => picture.GetProperty("name").GetString()!)];

    /// <summary>The dice, as record_match.py rolls them.</summary>
    private static Func<double> Dice()
    {
        int i = 0;
        return () => i++ * 7919 % 1000 / 1000.0;
    }

    /// <summary>A new match, set up as the recording's.</summary>
    private void WithMatch(Point size, bool sprites, bool smallPitch, Action<App, GameScreen> use) => running.With(app =>
    {
        var screen = new GameScreen(app);
        screen.Game.Roll = Dice();
        app.Push(screen);
        use(app, screen);
    }, settings =>
    {
        settings.UseSprites = sprites;
        settings.TurnsPerTeam = 0;
        settings.Controllers = new() { Home = "human", Away = "human" };
    }, size, smallPitch ? () => Parity.Load("small_pitch").Settings : null);

    private static Point TilePoint(GameScreen screen, Hex coord)
    {
        var centre = screen.Match().Pitch.Layout.Centre(coord);
        return new((int)Math.Round(centre.X, MidpointRounding.ToEven), (int)Math.Round(centre.Y, MidpointRounding.ToEven));
    }

    private static void Click(App app, Point at, int button = 1)
    {
        app.Dispatch(new(InputKind.MouseDown, at, button));
        app.Dispatch(new(InputKind.MouseUp, at, button));
    }

    private static void Hover(App app, Point at) => app.Dispatch(new(InputKind.MouseMove, at));

    private static JsonArray Coord(Hex coord) => [coord.Q, coord.R];

    /// <summary>The mouse goes to the first of these with a route to show, or the first of them.</summary>
    private static Hex HoverFirstRoute(App app, GameScreen screen, IEnumerable<Hex> targets)
    {
        var game = screen.Game;
        var list = targets.ToList();
        var target = list[0];
        foreach (var coord in list)
        {
            game.HoverTile = coord;
            if (game.FindHoverRoute() != null)
            {
                target = coord;
                break;
            }
        }
        game.HoverTile = null;
        Hover(app, TilePoint(screen, target));
        return target;
    }

    private static JsonNode AimPass(App app, GameScreen screen)
    {
        var game = screen.Game;
        var carrier = game.Board.Tiles.First(tile => tile.Player is { IsKeeper: false } player && player.Team == game.ActiveTeam);
        game.Board.Ball = carrier.Coord;
        Click(app, TilePoint(screen, carrier.Coord));
        game.ChooseAction(carrier.Player!.Actions.First(name => name.Contains("pass")));
        return Coord(HoverFirstRoute(app, screen, game.Options.Keys.Order()));
    }

    private static JsonNode StepHover(App app, GameScreen screen)
    {
        var game = screen.Game;
        var tile = game.OwnTiles().First(tile => game.CanStep(tile) && game.StepTargets(tile).Count > 0);
        Click(app, TilePoint(screen, tile.Coord));
        return new JsonArray(Coord(tile.Coord), Coord(HoverFirstRoute(app, screen, game.SelectedStepTargets)));
    }

    private static JsonNode? LookBack(App app, GameScreen screen)
    {
        var game = screen.Game;
        game.Selected = null;
        game.ChosenAction = null;
        for (int i = 0; i < 2; i++)
        {
            var tile = game.OwnTiles().FirstOrDefault(tile => game.CanStep(tile) && game.StepTargets(tile).Count > 0);
            if (tile == null)
                break;
            game.Perform(new(tile.Coord, Move.Step, game.StepTargets(tile)[0]));
            game.EndTurn();
        }
        app.Dispatch(new(InputKind.KeyDown, Key: Key.Left));
        app.Dispatch(new(InputKind.KeyDown, Key: Key.Left));
        return null;
    }

    [Theory, MemberData(nameof(PictureNames))]
    public void LooksLikePythons(string name)
    {
        var picture = Recorded.GetProperty("pictures").EnumerateArray().First(found => found.GetProperty("name").GetString() == name);
        var size = picture.GetProperty("size");
        WithMatch(new(size[0].GetInt32(), size[1].GetInt32()), picture.GetProperty("sprites").GetBoolean(),
                  picture.GetProperty("small_pitch").GetBoolean(), (app, screen) =>
        {
            Func<App, GameScreen, JsonNode?> prepare = name.Contains("history") ? LookBack
                : name.Contains("step") ? StepHover : name.Contains("pass") || name.Contains("small") ? AimPass : (_, _) => null;
            var info = prepare(app, screen);
            Assert.Equal(picture.GetProperty("info").GetRawText(), info?.ToJsonString() ?? "null");
            // Looking back has a line of big bold text, where touching letters differ by a few pixels
            RunningApp.AssertLooksLike(app, Picture(name), allowed: name.Contains("history") ? 40 : 20);
        });
    }

    // --- Random clicks and keys ---

    private static JsonArray State(App app, GameScreen screen)
    {
        var game = screen.Game;
        JsonNode? Optional(Hex? coord) => coord is { } found ? Coord(found) : null;
        var players = game.Board.Tiles.Where(tile => tile.Player != null)
            .Select(tile => new[] { tile.Coord.Q, tile.Coord.R, (int)tile.Player!.Team, tile.Player.Number ?? -1, tile.Player.Facing })
            .OrderBy(row => row[0]).ThenBy(row => row[1]).ThenBy(row => row[2]).ThenBy(row => row[3]).ThenBy(row => row[4])
            .Select(row => (JsonNode)new JsonArray([.. row.Select(value => (JsonNode)value)]));
        return
        [
            app.ScreenCount, screen.History, screen.HistoryPlaying, Optional(game.Selected?.Coord), game.ChosenAction,
            game.HoverAction, Optional(game.HoverTile), game.Status, new JsonArray(game.Score.Home, game.Score.Away),
            game.TurnNumber, (int)game.ActiveTeam, game.ActionsRemaining, Coord(game.Board.Ball), game.Frames!.Count,
            game.Message, new JsonArray([.. players]),
        ];
    }

    private static readonly Dictionary<string, Key> Keys = new()
    {
        ["Left"] = Key.Left, ["Right"] = Key.Right, ["PageUp"] = Key.PageUp, ["PageDown"] = Key.PageDown,
        ["Home"] = Key.Home, ["End"] = Key.End, ["Space"] = Key.Space,
    };

    [Theory, InlineData(0), InlineData(1)]
    public void RandomInputDoesWhatItDoesInPython(int number)
    {
        var run = Recorded.GetProperty("runs")[number];
        var size = run.GetProperty("size");
        WithMatch(new(size[0].GetInt32(), size[1].GetInt32()), run.GetProperty("sprites").GetBoolean(), false, (app, screen) =>
        {
            int index = 0;
            foreach (var step in run.GetProperty("steps").EnumerateArray())
            {
                Point At() => new(step.GetProperty("pos")[0].GetInt32(), step.GetProperty("pos")[1].GetInt32());
                switch (step.GetProperty("kind").GetString())
                {
                    case "click":
                        Click(app, At(), step.GetProperty("button").GetInt32());
                        break;
                    case "move":
                        Hover(app, At());
                        break;
                    default:
                        app.Dispatch(new(InputKind.KeyDown, Key: Keys[step.GetProperty("key").GetString()!]));
                        break;
                }
                var expected = JsonNode.Parse(step.GetProperty("after").GetRawText());
                var actual = State(app, screen);
                Assert.True(JsonNode.DeepEquals(expected, actual),
                            $"After event {index} ({step.GetProperty("kind")}):\nPython: {expected!.ToJsonString()}\nC#:     {actual.ToJsonString()}");
                index++;
            }
        });
    }
}
