"""Records the Python game's match screen for the C# tests, beyond the screenshots in reference/export/screens:
pictures with coloured hexes, at other window sizes, on a smaller pitch, with routes and tooltips, and looking
back through the match; and what long runs of random clicks and keys do to it.

Both teams are human, there's no turn limit, and the dice are a fixed sequence (roll_values below), so the C#
tests can do exactly the same.

Run from the project folder:
  python tests/recording/record_match.py reference/python tests/FootballGame.Tests/Data
"""
import copy, json, os, random, sys, tempfile
sys.dont_write_bytecode = True
os.environ["SDL_VIDEODRIVER"] = "dummy"
ref, out = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
sys.path.insert(0, ref)
os.chdir(ref)
import pygame
import config, main, menu, render, settings, theme
from game import STEP, Move

pygame.init()
K = pygame
folder = os.path.join(out, "match")
os.makedirs(folder, exist_ok=True)
config.REPLAY_FOLDER = tempfile.mkdtemp(prefix="replays-")
config.DARK_MODE = False
theme.apply(fresh=True)
config.CONTROLLERS = {config.HOME: "human", config.AWAY: "human"}
config.TURNS_PER_TEAM = 0
original = {name: copy.deepcopy(getattr(config, name)) for name in dir(config) if name.isupper()}


def roll_values():
    """The dice: the same numbers every time, in the C# tests too."""
    i = 0
    while True:
        yield (i * 7919 % 1000) / 1000
        i += 1


def new_match(size):
    pygame.display.set_mode(size)
    app = main.App(pygame.display.get_surface())
    screen = menu.GameScreen(app)
    dice = roll_values()
    screen.game.roll = lambda: next(dice)
    app.push(screen)
    return app, screen


def centre(coord):
    with render.match_view():
        return tuple(map(round, render.tile_centre(*coord)))


def send(app, kind, **values):
    app.dispatch(pygame.event.Event(kind, **values))


def click(app, pos, button=1):
    send(app, K.MOUSEBUTTONDOWN, pos=pos, button=button)
    send(app, K.MOUSEBUTTONUP, pos=pos, button=button)


def hover(app, pos):
    send(app, K.MOUSEMOTION, pos=pos, rel=(0, 0), buttons=(0, 0, 0))


def aim_pass(app, screen):
    """The first outfield player of the team to play gets the ball and is clicked on, their first passing
    action is chosen, and the mouse goes to the first of its targets with a route to show (or the first
    target). Returns that target."""
    game = screen.game
    carrier = next(t for t in game.board if t.player and t.player.team == game.active_team
                   and t.player.role != "goalkeeper")
    game.board.ball = carrier.coord
    click(app, centre(carrier.coord))
    game.choose_action(next(n for n in carrier.player.actions if "pass" in n))
    return hover_first_route(app, screen, sorted(game.targets))


def hover_first_route(app, screen, targets):
    game = screen.game
    target = targets[0]
    for coord in targets:
        game.hover_tile = coord
        if game.hover_route():
            target = coord
            break
    game.hover_tile = None
    hover(app, centre(target))
    return list(target)


def step_hover(app, screen):
    """The team's first player who can step is clicked on, and the mouse goes over their first step with a
    route to show (or their first step). Returns [player, step]."""
    game = screen.game
    tile = next(t for t in game.own_tiles() if game.can_step(t) and game.step_targets(t))
    click(app, centre(tile.coord))
    return [list(tile.coord), hover_first_route(app, screen, game.selected_step_targets)]


def play_steps(screen, count):
    game = screen.game
    game.selected = None
    game.action = None
    for _ in range(count):
        tile = next((t for t in game.own_tiles() if game.can_step(t) and game.step_targets(t)), None)
        if tile is None:
            break
        game.perform(Move(tile.coord, STEP, game.step_targets(tile)[0]))
        game.end_turn()


def picture(app, name):
    app.paint(app.stack[-1])
    pygame.image.save(app.screen, os.path.join(folder, name + ".png"))


def reset_config():
    for name, value in original.items():
        setattr(config, name, copy.deepcopy(value))


pictures = []


def shot(name, size, prepare, sprites=True, pitch=None):
    """A picture of a new match, after prepare(app, screen), which returns anything the test needs to know."""
    reset_config()
    config.USE_SPRITES = sprites
    if pitch:
        pitch()
    app, screen = new_match(size)
    info = prepare(app, screen)
    picture(app, name)
    pictures.append({"name": name, "size": list(size), "sprites": sprites, "small_pitch": pitch is not None,
                     "info": info})


def small_pitch():
    # As the parity tests' small_pitch scenario (tools/export_parity.py)
    settings.resize_pitch(9, 5)
    settings.set_shifted_rows("second")
    config.TURNS_PER_TEAM = 10
    config.LOFTED_MISS_CHANCE = 0.4
    config.TURNS_PER_TEAM = 0


def history(app, screen):
    play_steps(screen, 2)
    send(app, K.KEYDOWN, key=K.K_LEFT, mod=0, unicode="")
    send(app, K.KEYDOWN, key=K.K_LEFT, mod=0, unicode="")


shot("hexes_kickoff_1920", (1920, 1009), lambda app, screen: None, sprites=False)
shot("hexes_pass_1920", (1920, 1009), aim_pass, sprites=False)
shot("hexes_step_1280", (1280, 720), step_hover, sprites=False)
shot("hexes_small_pitch", (1600, 900), aim_pass, pitch=small_pitch)
shot("art_pass_1280", (1280, 720), aim_pass)
shot("art_pass_800", (800, 600), aim_pass)
shot("art_pass_2560", (2560, 1440), aim_pass)
shot("art_step_1920", (1920, 1009), step_hover)
shot("art_history_1920", (1920, 1009), history)
shot("hexes_history_1280", (1280, 720), history, sprites=False)


# --- Random clicks and keys ---

KEYS = {"Left": K.K_LEFT, "Right": K.K_RIGHT, "PageUp": K.K_PAGEUP, "PageDown": K.K_PAGEDOWN, "Home": K.K_HOME,
        "End": K.K_END, "Space": K.K_SPACE}


def state(app, screen):
    game = screen.game
    players = sorted([t.q, t.r, t.player.team, t.player.number, t.player.facing] for t in game.board if t.player)
    return [len(app.stack), screen.history, screen.history_playing,
            list(game.selected.coord) if game.selected else None, game.action, game.hover_action,
            list(game.hover_tile) if game.hover_tile else None, game.status,
            [game.score[config.HOME], game.score[config.AWAY]], game.turn_number, game.active_team,
            game.actions_remaining, list(game.board.ball), len(game.frames), game.message, players]


def random_run(seed, size, sprites, count):
    reset_config()
    config.USE_SPRITES = sprites
    app, screen = new_match(size)
    rng = random.Random(seed)
    steps = []
    for _ in range(count):
        game = screen.game
        # Somewhere useful to click most of the time: one of the team's players, an action button, a target
        with render.match_view():
            spots = {
                "own": [render.tile_centre(*t.coord) for t in game.own_tiles()],
                "target": [render.tile_centre(*coord) for coord in game.targets + game.selected_step_targets],
                "button": [rect.center for _, rect in render.action_buttons(game)],
                "end turn": [render.end_turn_button().center],
                "tile": [render.tile_centre(*t.coord) for t in game.board],
                "history": [rect.center for rect in screen.history_rects().values()],
                "mark": [screen.mark_rect().center],
                "anywhere": [(rng.randrange(size[0]), rng.randrange(size[1]))],
            }
        weights = {"own": 6, "target": 8, "button": 6, "end turn": 1, "tile": 3, "history": 1, "mark": 1, "anywhere": 2}
        where = rng.choice([name for name, weight in weights.items() for _ in range(weight) if spots[name]])
        x, y = rng.choice(spots[where])
        jitter = rng.choice([3, 3, 25])
        pos = (max(0, min(size[0] - 1, round(x) + rng.randint(-jitter, jitter))),
               max(0, min(size[1] - 1, round(y) + rng.randint(-jitter, jitter))))
        kind = rng.choice(["click"] * 7 + ["move"] * 4 + ["key"])
        step = {"kind": kind}
        if kind == "click":
            step.update(pos=list(pos), button=rng.choice([1, 1, 1, 1, 3]))
            click(app, pos, step["button"])
        elif kind == "move":
            step.update(pos=list(pos))
            hover(app, pos)
        else:
            step.update(key=rng.choice(list(KEYS) + ["End"] * 3))
            send(app, K.KEYDOWN, key=KEYS[step["key"]], mod=0, unicode="")
        step["after"] = state(app, screen)
        steps.append(step)
    return {"seed": seed, "size": list(size), "sprites": sprites, "steps": steps}


runs = [random_run(1, (1920, 1009), True, 1500), random_run(2, (1280, 720), False, 1500)]
json.dump({"pictures": pictures, "runs": runs}, open(os.path.join(out, "match.json"), "w", newline="\n"),
          separators=(",", ":"))
print(len(pictures), "pictures,", sum(len(run["steps"]) for run in runs), "events")
