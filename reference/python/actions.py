"""The action rules: working out what an action would do, and doing it.

An action (configured in config.ACTIONS) can combine any of these effects,
which happen in this order:
  - moving the player   ("self":   offset or list of offsets)
  - moving the ball     ("ball":   offset or list of offsets, or "with_player"
                                   to go wherever the player moves; only
                                   applies if the player has the ball)
  - turning round      ("turn": True)  flip the player to face the other way,
                        after any movement; or ("face_movement": True) face
                        the side they moved towards, like the free step.
                        Actions never change a player's facing otherwise.
  - shooting            ("shoot":  True)  shoot at the goal the team attacks
  - shoving             ("shove": True)  push an opponent next to the player
                        one tile straight back (the tile in line with the
                        push must be empty) and step into their tile. Only
                        if neither of them has the ball. Click the opponent.
                        The shover's step can cross the opposing ball
                        carrier (a tackle, as for any move), and the shoved
                        player being pushed across the shover's own carrier
                        gives them a tackle. The shoved player keeps their
                        facing.

Offsets are written for a player facing right, measured from where the
player stands before the action. For a player facing left they're mirrored
left-to-right, so up and down on screen stay the same.

A list of offsets gives the player a choice: every valid option is
highlighted and they click the one they want. An action can offer at most one
choice (a "self" list or a "ball" list), so a single click always settles it.

Routes: a player or ball moving from one tile to another goes along a
shortest route, tile by tile (see routes). A move can have several (two
forward and one up can go via the tile above or the tile ahead). Routes
can go through teammates but not opponents, for players and passes alike.
With no clear route, the move or pass can't be made.
When routes are equally safe, the one closest to the straight line is
taken, then the one going across before up or down, so aiming up and aiming
down mirror each other (see shortest_routes).
"lofted": True lets an action's ball go over players instead (no route
needed, can't be intercepted). With "ball": "with_player", "lofted" lets
the player (carrying the ball) go over them too. Shots aren't blocked.
A lofted ball kicked to a tile misses the target with LOFTED_MISS_CHANCE:
it lands on one of the target's neighbours on the pitch instead, each
equally likely, and whoever stands there has it (anyone: an opponent, a
teammate or the passer). Lofted carries don't miss.

Tackling: there's no tackle action. A player tackles by moving across the
opponent who has the ball: their route goes from a tile next to the carrier
to another tile next to them (a single step round them counts). It's only
a tackle if every route of the move crosses the carrier; if one goes round,
it isn't. The free step and any action that moves a player can do it. The
chance is TACKLE_CHANCE for the side of the carrier the tackler starts
crossing from (front or behind, by the way the carrier faces; the lower if
routes differ). Either way the tackler ends up
where they were going: with the ball if the tackle wins.

Going past: a carrier whose route goes past an opponent the same way (from
a tile next to them to another tile next to them) gives that opponent a
free tackle, with TACKLE_CHANCE for the side of the carrier the opponent is
on. The carrier takes their safest route. Each opponent passed gets one, in the order the route passes
them; if one wins, the ball goes to them and the carrier still finishes the
move, without it. A lofted carry (hurdle) escapes. Moving straight away from
an opponent is safe.

Passes take their route least likely to be intercepted (see interceptions).

Interceptions: a pass that isn't lofted can be intercepted by any opponent
next to a tile it crosses (not counting the start and destination tiles),
with INTERCEPT_CHANCE for each such tile, in order along the path. The first
success sends the ball to that opponent instead.
"""
import math
import random
from functools import lru_cache
from dataclasses import dataclass
from itertools import product
from typing import Optional

import config
from hex_math import (facing_after_move, flipped, hex_distance, hex_to_pixel, is_in_front, neighbours,
                      offset_for_facing, rectangle_coords, tiles_between)


# --- Requirements ---
# Each name usable in an action's "requires" list, and the check behind it.
# Add new conditions here.
# Settings added after config.py files already existed. If a config.py
# doesn't have one, it gets this value, which plays the way the game did
# before the setting existed. (The menu's Save to config.py writes them in.)
def config_defaults():
    return {
        "ACTIONS_PER_TURN": {team: 1 for team in config.INITIAL_SETUP},
        "START_POSSESSION_ACTIONS": 1,
        "TACKLE_POSSESSION_ACTIONS": 1,
        "RECEIVE_POSSESSION_ACTIONS": 1,
        "TURNS_PER_TEAM": 0,
        "AI_RESULT_WEIGHT": 2.0,
        "AI_CHASE_BOOST": {"behind": 0.0, "level": 0.0, "ahead": 0.0},   # 0 = ignore the score
        "RANKING_TEAMS": 100, "RANKING_TOP_RATING": 2000, "RANKING_POINTS_PER_PLACE": 10,
        "RANKING_WIN_SHARE": 0.5, "RANKING_MIN_WIN": 10, "RANKING_DRAW_SHARE": 0.1,
        "RANKING_LOSS_MAX": 50, "RANKING_LOSS_HALF_GAP": 300,

        "TEXT_COLOUR": (0, 0, 0), "FAINT_TEXT_COLOUR": (140, 140, 140), "ERROR_COLOUR": (190, 0, 0),
        "INPUT_COLOUR": (255, 255, 255), "STRIPE_COLOUR": (228, 228, 228),
        "HIGHLIGHT_ROW_COLOUR": (255, 236, 160),
        "DARK_MODE": False, "DARK_MODE_COLOURS": {}, "FULLSCREEN": False,
        "AI_PROGRESS_STOP": None, "REPLAY_FOLDER": "replays",
        "TOOLTIP_FONT_SIZE": 18, "TOOLTIP_BORDER_COLOUR": (140, 140, 140),
        "ROUTE_COLOUR": (255, 255, 255), "BALL_ROUTE_COLOUR": (255, 210, 60),
        "THREAT_COLOUR": (255, 120, 0), "ROUTE_WASH_ALPHA": 90,
        "INTERCEPT_CHANCE": 0.0,            # 0 = no interceptions
        "LOFTED_MISS_CHANCE": 0.25,         # lofted balls landing next to the target
        "MISS_COLOUR": (120, 200, 255),     # hovered lofted ball: where a miss could land
        "USE_SPRITES": False,
        "SPRITE_SCALE": "auto",
        "MATCH_UI_SCALE": 1.45,
        "SHOW_GRID": True,
        "TEAM_SHIRTS": {config.HOME: "test", config.AWAY: "test"},
        "MATCH_UI_MIN_SCALE": 0.8,
        "SPRITE_GOAL_ALPHA": 110,
        "OUT_OF_HALF_SHADE": (0, 0, 0, 110),
        "PLAYER_NUMBER_COLOUR": (255, 255, 255),
        "PLAYER_NUMBER_SCALE": 0.55,
        "TAG_COLOURS": dict(DEFAULT_TAG_COLOURS),
        "TAG_TEXT_COLOUR": (20, 20, 20),
        "ACTION_PRESETS": {},
        "BASE_ACTIONS": ["reposition", "pass", "shoot", "turn"],
        "KEEPER_BASE_ACTIONS": ["reposition", "pass", "throw", "turn"],
        "ACTION_SLOTS": 8,
        "SHIFTED_ROWS": "second",           # which rows sit half a tile across
        "PREVIEW_TARGET_COLOUR": (215, 215, 215),   # border on tiles a hovered action could reach
    }


# AI evaluation weights added after config.py files already had AI_WEIGHTS.
# A config without one gets this value (the AI reads it with ai.weight()).
AI_WEIGHT_DEFAULTS = {
    "trapped": 0.25,
}
REQUIRED_AI_WEIGHTS = {"goal", "possession", "loose_ball", "progress", "shot_chance",
                       "ball_safety", "shot_threat", "support", "cover", "pressing", "runs"}


# Pill colours for each tag (text is TAG_TEXT_COLOUR)
DEFAULT_TAG_COLOURS = {
    "move": (140, 200, 255), "dribble": (120, 220, 160), "pass": (255, 220, 120),
    "lob": (255, 180, 110), "shoot": (255, 135, 135), "shove": (200, 160, 255),
    "turn": (205, 205, 205),
}


def apply_config_defaults():
    """Give config any setting it's missing (see config_defaults)."""
    for name, value in config_defaults().items():
        if not hasattr(config, name):
            if name in ("BASE_ACTIONS", "KEEPER_BASE_ACTIONS"):
                value = [n for n in value if n in getattr(config, "ACTIONS", {})]   # ones it has
            setattr(config, name, value)


apply_config_defaults()


REQUIREMENTS = {
    "possession": lambda board, tile: board.has_possession(tile),
    "no_possession": lambda board, tile: not board.has_possession(tile),
    "goalkeeper": lambda board, tile: tile.player.is_keeper,
    "in_own_box": lambda board, tile: board.in_box(tile.coord, tile.player.team),
}

# "ball": WITH_PLAYER means the ball ends up wherever the player moves to,
# so a "self" list is one decision for both (a dribble in a chosen direction).
WITH_PLAYER = "with_player"

# Keys of config.TACKLE_CHANCE: is the tackler on the side the ball carrier
# is facing, or behind them?
TACKLE_ANGLES = ["front", "behind"]


@dataclass
class Outcome:
    """The result of one way of carrying out an action, if everything succeeds."""
    player_to: tuple                     # coordinate the player ends up on
    facing: int                          # direction the player faces afterwards
    ball_to: Optional[tuple]             # where the ball goes, or None if it doesn't move
    tackle_from: Optional[tuple] = None  # ball carrier's coordinate, if the move goes across them
    tackle_chance: float = 1.0
    shot_at: Optional[tuple] = None      # goal coordinate, if this shoots
    shot_chance: float = 1.0             # chance the shot is on target (beats everything but the keeper)
    save_chance: float = 0.0             # chance the defending keeper saves an on-target shot
    keeper_at: Optional[tuple] = None    # where that keeper stands (they catch a save)
    carry_tackles: tuple = ()            # ((opponent coord, chance), ...) the carrier goes past, in order
    intercepts: tuple = ()               # ((opponent coord, chance), ...) along the pass, in order
    route: tuple = ()                    # the player's route, start to end, if they move
    ball_route: tuple = ()               # the ball's route if it's passed along the ground
    shoved: Optional[tuple] = None       # the opponent shoved (a shove action), and...
    shove_to: Optional[tuple] = None     # ...where they're pushed to
    push_tackle: Optional[tuple] = None  # (carrier, chance): pushed across the shover's carrier
    miss_chance: float = 0.0             # chance a lofted ball misses the target...
    miss_tiles: tuple = ()               # ...and lands on one of these instead, equally likely

    @property
    def score_chance(self):
        """Chance the shot goes in: on target and not saved."""
        return self.shot_chance * (1 - self.save_chance)

    @property
    def loss_chance(self):
        """Chance an opponent the carrier goes past, or an interception, takes the ball."""
        keep = 1.0
        for _, chance in self.carry_tackles + self.intercepts:
            keep *= 1 - chance
        return 1 - keep


@dataclass
class Result:
    """What actually happened when an Outcome was attempted."""
    tile: object                     # the Tile the acting player is on afterwards
    message: str = ""                # what to tell the player, "" for nothing
    goal_for: Optional[int] = None   # the team that scored, if a goal went in
    tackle_won: bool = False         # the player won the ball by moving across the carrier
    lost_ball: bool = False          # an opponent they went past, or an interception, took it


def percent(chance):
    return f"{round(chance * 100)}%"


# --- Helpers ---

def offset_list(value):
    """An action's "self"/"ball" value as a list of offsets, whichever way it
    was written. Empty for "with_player", which isn't an offset."""
    if value == WITH_PLAYER:
        return []
    return value if isinstance(value, list) else [value]


def offset_coord(tile, offset):
    """The coordinate an action offset points at, for the way the player faces."""
    dq, dr = offset_for_facing(offset, tile.player.facing)
    return (tile.q + dq, tile.r + dr)


def player_actions(entry):
    """Every action of the player an INITIAL_SETUP entry describes: their base
    actions, then their slots (see board.entry_actions)."""
    from board import entry_actions
    return entry_actions(entry)


def meets_requirements(board, tile, action):
    requires = action.get("requires")
    return not requires or all(REQUIREMENTS[req](board, tile) for req in requires)



def _all_routes(start, end):
    if start == end:
        return [(start,)]
    distance = hex_distance(start, end)
    found = []
    for step in neighbours(start):
        if hex_distance(step, end) == distance - 1:
            found.extend((start,) + rest for rest in _all_routes(step, end))
    return found


def route_preference(route):
    """Sort key: which of several equally good routes to take. First the one
    whose tiles stay closest to the straight line from start to end, then the
    one going across (left/right) before up or down, so an action aimed up
    takes the mirror image of its route aimed down. A move straight up or
    down the screen has two mirror-image routes: it goes right first."""
    points = [hex_to_pixel(q, r, 1.0) for q, r in route]
    (sx, sy), (ex, ey) = points[0], points[-1]
    length = math.hypot(ex - sx, ey - sy) or 1.0
    off_line = sum(abs((ex - sx) * (py - sy) - (ey - sy) * (px - sx)) / length
                   for px, py in points[1:-1])
    vertical = tuple(round(abs(b[1] - a[1]), 6) for a, b in zip(points, points[1:]))
    rightward = tuple(round(a[0] - b[0], 6) for a, b in zip(points, points[1:]))
    return round(off_line, 6), vertical, rightward


@lru_cache(maxsize=None)
def shortest_routes(start, end):
    """Every shortest route from start to end on an endless grid: tuples of
    coordinates, start and end included, each a step from the last. In order
    of preference (route_preference), so the first is taken when nothing
    else separates them."""
    return tuple(sorted(_all_routes(start, end), key=route_preference))


def routes(board, start, end, through=None):
    """The shortest routes from start to end that stay on the pitch and only
    go through empty tiles, or tiles with players of team `through` on them
    (the start and end tiles themselves can have anyone on them). In order of
    preference. [] if there are none: the move can't be made."""
    tiles = board.tiles
    found = []
    for route in shortest_routes(start, end):
        if all(c in tiles for c in route) and all(
                tiles[c].player is None or (through is not None and tiles[c].player.team == through)
                for c in route[1:-1]):
            found.append(route)
    return found


def path_blocked(board, player, start, end):
    """True if there's no clear route from start to end for player (or a
    pass of theirs): every route has an opponent on it (see routes)."""
    return not routes(board, start, end, player.team)


def crossing_point(route, around):
    """Where a route goes across (or past) the tile `around`: the first tile
    of a step from a tile next to `around` to another tile next to it. None
    if the route doesn't."""
    near = neighbours(around)
    for a, b in zip(route, route[1:]):
        if a in near and b in near:
            return a
    return None


def tackle_side(carrier_coord, facing, other):
    """"front" if the tile `other` (next to carrier_coord) is on the side a
    carrier there facing `facing` faces, else "behind"."""
    direction = neighbours(carrier_coord).index(other)
    return "front" if is_in_front(facing, direction) else "behind"


def tackle_chance(carrier, tackler):
    """Chance a tackler next to the carrier (both Tiles) wins the ball by
    moving across them from there: TACKLE_CHANCE for the side they start on."""
    side = tackle_side(carrier.coord, carrier.player.facing, tackler.coord)
    return config.TACKLE_CHANCE[side]


def crossing(start, end, around, board=None):
    """Where a move from start to end goes across (or past) the tile
    `around`, or None. With a board, the move's clear routes are used and it
    only counts if every one of them does (the tile of the first route's
    crossing is returned); without one, any shortest route."""
    if start == end or around in (start, end):
        return None
    options = shortest_routes(start, end) if board is None else routes(board, start, end)
    points = [crossing_point(route, around) for route in options]
    if not points or any(p is None for p in points):
        return None
    return points[0]


def tackle_route(board, tile, player_to):
    """(route taken, (carrier coord, chance) or None) for the player on tile
    moving to player_to (without the ball). It's a tackle only if every clear
    route crosses the opponent who has the ball; then the route used is the
    one giving the lowest chance (TACKLE_CHANCE for the side the crossing
    starts from). Otherwise a route that goes
    round. (None, None) if there's no clear route."""
    options = routes(board, tile.coord, player_to, tile.player.team)
    if not options:
        return None, None
    carrier = board.get(board.ball)
    if (carrier is None or carrier.player is None or carrier is tile or player_to == tile.coord
            or carrier.player.team == tile.player.team):
        return options[0], None
    best = None
    for route in options:
        at = crossing_point(route, carrier.coord)
        if at is None:
            return route, None                  # it can go round: no tackle
        side = tackle_side(carrier.coord, carrier.player.facing, at)
        chance = config.TACKLE_CHANCE[side]
        if best is None or chance < best[1]:
            best = (route, chance)
    route, chance = best
    return route, ((carrier.coord, chance) if chance > 0 else None)


def moving_tackle(board, tile, player_to):
    """(carrier coord, chance) if the player on tile, moving to player_to,
    can't avoid going across the opponent who has the ball (see
    tackle_route); None if they can, or if the chance is 0."""
    return tackle_route(board, tile, player_to)[1]


def route_tackles(board, player, route):
    """((opponent coord, chance), ...) for the opponents a ball carrier going
    along route passes (steps from one tile next to them to another), in the
    order passed, best chance first when level. TACKLE_CHANCE for the side
    of the carrier (facing as before the move) the opponent is on. 0% ones left out."""
    order = {coord: i for i, coord in enumerate(route)}
    nearby = {n for coord in route for n in neighbours(coord)} - set(route)
    found = []
    for coord in nearby:
        other = board.get(coord)
        if other is None or other.player is None or other.player.team == player.team:
            continue
        at = crossing_point(route, coord)
        if at is None:
            continue
        chance = config.TACKLE_CHANCE[tackle_side(at, player.facing, coord)]
        if chance > 0:
            found.append((order[at], -chance, coord, chance))
    return tuple((coord, chance) for _, _, coord, chance in sorted(found))


def push_tackle(board, shoved_tile, shove_to):
    """(carrier coord, chance) if pushing the player on shoved_tile to
    shove_to carries them across the opposing ball carrier (the shover's
    teammate): they get a tackle, TACKLE_CHANCE for the side they start on.
    None if not, or the chance is 0."""
    carrier = board.get(board.ball)
    if (carrier is None or carrier.player is None or carrier is shoved_tile
            or carrier.player.team == shoved_tile.player.team):
        return None
    at = crossing_point((shoved_tile.coord, shove_to), carrier.coord)
    if at is None:
        return None
    side = tackle_side(carrier.coord, carrier.player.facing, at)
    chance = config.TACKLE_CHANCE[side]
    return (carrier.coord, chance) if chance > 0 else None


def shove_outcomes(board, tile, action, facing_at):
    """{opponent's coord: Outcome} for a shove action: every opponent next to
    the player with an empty tile straight behind them (in line with the
    push), when neither has the ball."""
    player = tile.player
    if board.has_possession(tile):
        return {}
    options = {}
    q, r = tile.coord
    for target in neighbours(tile.coord):
        shoved = board.get(target)
        if (shoved is None or shoved.player is None or shoved.player.team == player.team
                or board.ball == target):
            continue
        behind = (2 * target[0] - q, 2 * target[1] - r)
        if board.get(behind) is None or board.get(behind).player is not None:
            continue
        tackle = moving_tackle(board, tile, target)     # stepping across the opposing carrier
        options[target] = Outcome(
            target, facing_at(target), None,
            tackle[0] if tackle else None, tackle[1] if tackle else 1.0,
            route=(tile.coord, target), shoved=target, shove_to=behind,
            push_tackle=push_tackle(board, shoved, behind))
    return options


def keep_chance(rolls):
    keep = 1.0
    for _, chance in rolls:
        keep *= 1 - chance
    return keep


def carry_route(board, tile, player_to):
    """(route, tackles) for a ball carrier on tile moving to player_to: the
    clear route least likely to lose the ball (fewest tackles if level), and
    the tackles of the opponents it passes (see route_tackles). (None, ())
    if there's no clear route."""
    best = None
    for route in routes(board, tile.coord, player_to, tile.player.team):
        tackles = route_tackles(board, tile.player, route)
        key = (-keep_chance(tackles), len(tackles))
        if best is None or key < best[0]:
            best = (key, route, tackles)
    return (None, ()) if best is None else (best[1], best[2])


def carry_tackles(board, tile, player_to):
    """The tackles a ball carrier on tile faces moving to player_to along
    their safest route (see carry_route)."""
    return carry_route(board, tile, player_to)[1]


def route_interceptions(board, team, route):
    """((opponent coord, chance), ...) for a pass along route: one roll of
    INTERCEPT_CHANCE for each tile it crosses (start and end not counted)
    that each opponent stands next to, in order along the route."""
    chance = config.INTERCEPT_CHANCE
    if chance <= 0:
        return ()
    start, end = route[0], route[-1]
    rolls = []
    for coord in route[1:-1]:
        for n in sorted(neighbours(coord)):
            tile = board.get(n)
            if (tile is not None and tile.player is not None and tile.player.team != team
                    and n not in (start, end)):
                rolls.append((n, chance))
    return tuple(rolls)


def pass_route(board, team, start, end):
    """(route, interceptions) for a pass along the ground from start to end
    by team: the clear route (through empty tiles or teammates) least likely
    to be intercepted. (None, ()) if there's no clear route."""
    best = None
    for route in routes(board, start, end, team):
        rolls = route_interceptions(board, team, route)
        key = (-keep_chance(rolls), len(rolls))
        if best is None or key < best[0]:
            best = (key, route, rolls)
    return (None, ()) if best is None else (best[1], best[2])


def interceptions(board, team, start, end):
    """The interception rolls of a pass from start to end along its safest
    route (see pass_route)."""
    return pass_route(board, team, start, end)[1]


def keeper_save_chance(board, defending_team):
    """Chance the defending team's keeper saves an on-target shot, from
    KEEPER_SAVE_CHANCE by their distance from goal. 0 with no keeper, or a
    keeper outside their box (saves are a goalkeeping action)."""
    keeper = board.keeper_tile(defending_team)
    if keeper is None or not board.in_box(keeper.coord, defending_team):
        return 0.0
    return config.KEEPER_SAVE_CHANCE.get(hex_distance(keeper.coord, board.own_goal(defending_team)), 0.0)


def scoring_chance(board, team, coord):
    """Chance a shot from coord actually goes in: on target and not saved.
    0 if it's too far to shoot."""
    chance = shot_chance(board, team, coord) or 0.0
    defending = config.AWAY if team == config.HOME else config.HOME
    return chance * (1 - keeper_save_chance(board, defending))


def shot_chance(board, team, coord):
    """Chance a shot from coord is on target (before the keeper), or None if
    it's too far to shoot."""
    distance = hex_distance(coord, board.goal_attacked_by(team))
    return config.SHOT_CHANCE.get(distance)


def choice_of(action):
    """Which part of an action the player chooses by clicking:
    "self", "ball", or None for a fixed action."""
    if isinstance(action.get("self"), list):
        return "self"
    if isinstance(action.get("ball"), list):
        return "ball"
    return None


# --- Working out an action ---

def preview_outcomes(board, tile, action_name):
    """What the action would do from here if the player could use it now, for
    showing an action they can't use: its requirements are ignored, and an
    action that moves or shoots the ball (or needs it) is worked out as if the
    player had the ball at their feet. Same format as outcomes()."""
    action = config.ACTIONS[action_name]
    uses_ball = ("ball" in action or action.get("shoot")
                 or "possession" in action.get("requires", []))
    saved = board.ball
    if uses_ball:
        board.ball = tile.coord
    try:
        return outcomes(board, tile, action_name, check_requirements=False)
    finally:
        board.ball = saved


def outcomes(board, tile, action_name, check_requirements=True):
    """{clickable coordinate: Outcome} for the player on this tile.

    Empty if the action can't be used: a requirement fails, or no option is
    valid. An option is
    invalid if the player or ball would end up off the board, the player
    would land on someone, or a shot would be out of range or made without
    the ball at the player's feet.
    Doesn't check whether the team has an action left; that's the Game's job.
    """
    action = config.ACTIONS[action_name]
    player = tile.player
    if check_requirements and not meets_requirements(board, tile, action):
        return {}

    has_ball = board.has_possession(tile)
    ball_start = None               # where the ball is moved before any "ball" offset

    follows = action.get("ball") == WITH_PLAYER and has_ball   # ball goes where the player goes
    # A lofted ball carried by the player: player and ball go over opponents
    hurdles = follows and action.get("lofted", False)

    # Every place the player could end up
    player_tos = [tile.coord]
    if "self" in action:
        player_tos = [coord for coord in (offset_coord(tile, o) for o in offset_list(action["self"]))
                      if coord in board and board.get(coord).player is None
                      and (hurdles or not path_blocked(board, player, tile.coord, coord))]

    # Every place the ball could end up (None = it doesn't move)
    ball_tos = [ball_start]
    choice = choice_of(action)
    if "ball" in action and not follows:
        if has_ball:
            lofted = action.get("lofted", False)
            ball_tos = [coord for coord in (offset_coord(tile, o) for o in offset_list(action["ball"]))
                        if coord in board
                        and (lofted or not path_blocked(board, player, tile.coord, coord))]
        elif choice == "ball":
            choice = None           # without the ball there's nothing to choose

    # Actions keep the player's facing unless they say to turn round, or to
    # face the way they moved
    def facing_at(player_to):
        if action.get("turn"):
            return flipped(player.facing)
        if action.get("face_movement"):
            return facing_after_move(tile.coord, player_to, player.facing)
        return player.facing

    if action.get("shove"):
        return shove_outcomes(board, tile, action, facing_at)

    options = {}
    for player_to, ball_to in product(player_tos, ball_tos):
        facing = facing_at(player_to)
        if follows:
            ball_to = player_to     # its path is the player's, already checked for blockers
        shot_at, s_chance = None, 1.0
        if action.get("shoot"):
            ball_at = ball_to if ball_to is not None else board.ball
            if ball_at != player_to:    # the player has to have the ball at their feet
                continue
            s_chance = shot_chance(board, player.team, player_to)
            if s_chance is None:
                continue
            shot_at = board.goal_attacked_by(player.team)
        save, keeper_at = 0.0, None
        if shot_at is not None:
            defending = config.AWAY if player.team == config.HOME else config.HOME
            save = keeper_save_chance(board, defending)
            keeper_at = board.keeper_tile(defending).coord if save > 0 else None

        carried, intercepts = (), ()
        route, ball_route = (), ()
        tackle_from, t_chance = None, 1.0
        if player_to != tile.coord:
            if follows and hurdles:
                route = (tile.coord, player_to)         # over the top
            elif follows:
                # Carrying the ball past opponents, on the safest route
                route, carried = carry_route(board, tile, player_to)
            else:
                route, tackle = tackle_route(board, tile, player_to)
                if tackle is not None and not has_ball:     # moving across the carrier
                    tackle_from, t_chance = tackle
            if route is None:
                continue                                # no clear route
        miss_chance, miss_tiles = 0.0, ()
        if not follows and ball_to is not None and ball_to != tile.coord:
            if action.get("lofted", False):
                miss_tiles = lofted_miss_tiles(board, ball_to)
                miss_chance = config.LOFTED_MISS_CHANCE if miss_tiles else 0.0
                if not miss_chance:
                    miss_tiles = ()
            else:
                ball_route, intercepts = pass_route(board, player.team, tile.coord, ball_to)
                if ball_route is None:
                    continue

        outcome = Outcome(player_to, facing, ball_to, tackle_from, t_chance, shot_at, s_chance,
                          save, keeper_at, carried, intercepts, tuple(route), tuple(ball_route),
                          miss_chance=miss_chance, miss_tiles=miss_tiles)
        if not changes_something(tile, outcome):
            continue
        target = click_target(board, tile, outcome, choice)
        if target is not None:
            options[target] = outcome
    return options


# What an action does, for showing and filtering actions. Worked out from
# its keys (auto_tags); an action's own "tags" list replaces that.
TAGS = ["move", "dribble", "pass", "lob", "shoot", "shove", "turn"]


def auto_tags(action):
    """The tags an action's keys give it, in TAGS order: moves the player with
    the ball = dribble, without it = move (an action carrying the ball that
    doesn't need it, like reposition, does both), ball to a tile = pass (lob
    if lofted; a lofted carry adds lob too), and shoot, shove and turn."""
    tags = set()
    ball = action.get("ball")
    lofted = action.get("lofted", False)
    if "self" in action and (ball != WITH_PLAYER or "possession" not in action.get("requires", [])):
        tags.add("move")
    if ball == WITH_PLAYER:
        tags.add("dribble")
        if lofted:
            tags.add("lob")
    elif ball is not None:
        tags.add("lob" if lofted else "pass")
    for key in ("shoot", "shove", "turn"):
        if action.get(key):
            tags.add(key)
    return [tag for tag in TAGS if tag in tags]


def action_tags(action):
    """An action's tags (pass the action dict or its name), in TAGS order:
    its own "tags" list if it has one, otherwise auto_tags."""
    if isinstance(action, str):
        action = config.ACTIONS.get(action, {})
    if "tags" in action:
        return [tag for tag in TAGS if tag in action["tags"]]
    return auto_tags(action)


# --- Building a new action from the types it combines (the Actions editor's New) ---

BUILD_TYPES = ["move", "dribble", "pass", "lob", "shoot", "shove", "turn"]


def type_blocked(chosen, kind):
    """Why `kind` can't be added to the types already chosen, or None if it can.
    The rules follow what one action can do: one thing happens to the ball
    (carried, passed or lofted, or shot from the feet), and a shove does
    nothing else but turn."""
    chosen = set(chosen) - {kind}
    if not chosen:
        return None
    if kind == "shove" or "shove" in chosen:
        if chosen | {kind} <= {"shove", "turn"}:
            return None
        return "a shove can only be combined with turn"
    if kind == "pass" and chosen & {"lob", "dribble", "shoot"}:
        return "the ball can only do one thing: pass, lob, dribble or shoot"
    if kind == "lob" and chosen & {"pass", "shoot"}:
        return "the ball can only do one thing: pass, lob or shoot"
    if kind == "dribble" and "pass" in chosen:
        return "a dribble keeps the ball, so it can't pass as well"
    if kind == "shoot" and chosen & {"pass", "lob"}:
        return "the ball can't be passed and shot"
    if kind == "shoot" and "move" in chosen and "dribble" not in chosen:
        return "moving away from the ball then shooting can't work: add dribble"
    if kind == "move" and "shoot" in chosen and "dribble" not in chosen:
        return "moving away from the ball then shooting can't work: add dribble"
    if kind == "move" and chosen & {"dribble"} and chosen & {"lob", "shoot"}:
        return "this needs the ball, so it's a dribble: move would add nothing"
    if kind in ("lob", "shoot") and {"move", "dribble"} <= chosen:
        return "move + dribble works with or without the ball; untick move to need it"
    return None


def build_action(kinds):
    """A new action dict doing the chosen types, with simple starting
    destinations (one tile forward to move or dribble, two to pass, three to
    lob) to be redrawn on the grid. A dribble moves the player with the ball
    and needs it; move + dribble moves them either way, carrying the ball if
    they have it (like reposition). Lob with dribble is a lofted carry (over
    players)."""
    kinds = set(kinds)
    action = {}
    if kinds & {"pass", "lob", "shoot"} or ("dribble" in kinds and "move" not in kinds):
        action["requires"] = ["possession"]
    elif kinds == {"move"} or kinds == {"move", "turn"}:
        action["requires"] = ["no_possession"]      # a plain move leaves the ball behind
    if kinds & {"move", "dribble"}:
        # A pass or lob after moving is the action's one choice, so the move is a single offset
        action["self"] = (1, 0) if kinds & {"pass", "lob"} and "dribble" not in kinds else [(1, 0)]
    if "dribble" in kinds:
        action["ball"] = WITH_PLAYER
    elif "pass" in kinds:
        action["ball"] = [(2, 0)]
    elif "lob" in kinds:
        action["ball"] = [(3, 0)]
    if "lob" in kinds:
        action["lofted"] = True
    if "turn" in kinds:
        action["turn"] = True
    if "shoot" in kinds:
        action["shoot"] = True
    if "shove" in kinds:
        action["shove"] = True
        if "turn" not in kinds:
            action["face_movement"] = True
    return action


def lofted_miss_tiles(board, target):
    """Where a lofted ball aimed at target can land if it misses: the
    target's neighbours that are on the pitch, in direction order."""
    return tuple(coord for coord in neighbours(target) if coord in board)


def changes_something(tile, outcome):
    return (outcome.player_to != tile.coord
            or outcome.facing != tile.player.facing
            or outcome.ball_to is not None
            or outcome.shot_at is not None)


def click_target(board, tile, outcome, choice):
    """The tile the player clicks to pick this outcome, or None if it can't be clicked."""
    if outcome.shoved is not None:
        return outcome.shoved                       # the opponent being shoved
    if choice == "self":
        return outcome.player_to                    # where the player goes
    if choice == "ball":
        return outcome.ball_to                      # where the ball goes
    faced = neighbours(outcome.player_to)[outcome.facing]

    # Fixed action: one tile to click to confirm it
    if outcome.player_to != tile.coord:
        return outcome.player_to
    if outcome.shot_at is not None:
        return outcome.shot_at                      # the goal
    if outcome.ball_to is not None:
        return outcome.ball_to
    return faced if faced in board else tile.coord


# --- Carrying out an action ---

def apply_outcome(board, tile, outcome, roll=random.random):
    """Attempt an Outcome, rolling for any tackle or shot.

    roll() returns a number in [0, 1); something with a 0.6 chance works
    when roll() < 0.6. Pass your own roll to make results predictable.
    """
    messages = []

    # Shoving: the opponent is pushed back first, then the shover steps in
    if outcome.shoved is not None:
        board.move_player(board.get(outcome.shoved), board.get(outcome.shove_to))
        messages.append("Shoved")

    # Moving across the carrier: the player goes where they were going either way
    tackle_won = False
    if outcome.tackle_from is not None:
        tackle_won = roll() < outcome.tackle_chance
        messages.append(f"Tackle {'won' if tackle_won else 'failed'} "
                        f"({percent(outcome.tackle_chance)})")

    # Pushed across the shover's carrier: the shoved player gets a tackle
    lost = False
    if outcome.push_tackle is not None:
        chance = outcome.push_tackle[1]
        if roll() < chance:
            board.ball = outcome.shove_to
            lost = True
            messages.append(f"Pushed across your carrier and won the ball ({percent(chance)})")
        else:
            messages.append(f"Pushed across your carrier, tackle failed ({percent(chance)})")

    # Carrying the ball past opponents: each gets a tackle, in order
    for coord, chance in outcome.carry_tackles:
        if roll() < chance:
            board.ball = coord
            lost = True
            messages.append(f"Tackled going past ({percent(chance)})")
            break
    if outcome.carry_tackles and not lost:
        messages.append("Got past the tackle" + ("s" if len(outcome.carry_tackles) > 1 else ""))

    intercepted = False
    missed = None                   # where a lofted ball that missed the target landed
    if outcome.ball_to is not None and not lost:
        board.ball = outcome.ball_to
        for coord, chance in outcome.intercepts:
            if roll() < chance:
                board.ball = coord
                intercepted = True
                messages.append(f"Intercepted ({percent(chance)})")
                break
        if not intercepted and outcome.miss_tiles and roll() < outcome.miss_chance:
            count = len(outcome.miss_tiles)
            missed = outcome.miss_tiles[min(int(roll() * count), count - 1)]
            board.ball = missed
    destination = board.get(outcome.player_to)
    if destination is not tile:
        board.move_player(tile, destination)
    if tackle_won:
        board.ball = destination.coord
    destination.player.facing = outcome.facing
    if missed is not None:
        holder = board.get(missed).player
        if holder is None:
            where = "loose ball"
        elif holder.team != destination.player.team:
            where = "the opposition have it"
            lost = True
        elif holder is destination.player:
            where = "back to the passer"
        else:
            where = "a teammate has it"
        messages.append(f"Missed the target ({percent(outcome.miss_chance)} chance): "
                        f"landed next to it, {where}")

    if outcome.shot_at is not None and not intercepted and not lost:
        if roll() >= outcome.shot_chance:
            board.ball = outcome.shot_at        # missed: loose on the goal tile
            messages.append(f"Shot missed ({percent(outcome.shot_chance)} on target)")
        elif outcome.save_chance > 0 and roll() < outcome.save_chance:
            board.ball = outcome.keeper_at      # saved: the keeper catches it
            messages.append(f"Saved by the keeper ({percent(outcome.save_chance)} save chance)")
        else:
            board.ball = outcome.shot_at
            messages.append(f"Goal! ({percent(outcome.score_chance)} chance)")
            return Result(destination, " - ".join(messages), goal_for=destination.player.team,
                          tackle_won=tackle_won)

    return Result(destination, " - ".join(messages), tackle_won=tackle_won,
                  lost_ball=intercepted or lost)


WIN, LOSE = 0.0, 0.999999   # dice rolls that make a chance succeed / fail


def dice_branches(outcome):
    """[(probability, rolls)] for every way an outcome's dice can fall, in the
    order apply_outcome rolls them: a tackle by moving across the carrier
    (won or not, the move goes on), the tackles by opponents the carrier
    goes past (one winning ends the ball's part), interceptions (the first
    success ends them), a lofted ball missing the target (then which tile it
    lands on), shot on target, then the keeper's save. Pass the
    rolls (via a scripted roll function) to reproduce that branch exactly."""
    branches = [(1.0, [])]
    failed = []                 # branches where the ball was lost on the way
    if outcome.tackle_from is not None:
        p = outcome.tackle_chance
        branches = ([(q * p, rolls + [WIN]) for q, rolls in branches]
                    + [(q * (1 - p), rolls + [LOSE]) for q, rolls in branches])
    if outcome.push_tackle is not None:
        p = outcome.push_tackle[1]
        branches = ([(q * p, rolls + [WIN]) for q, rolls in branches]
                    + [(q * (1 - p), rolls + [LOSE]) for q, rolls in branches])
    for _, p in outcome.carry_tackles:
        failed += [(q * p, rolls + [WIN]) for q, rolls in branches]
        branches = [(q * (1 - p), rolls + [LOSE]) for q, rolls in branches]
    for _, p in outcome.intercepts:
        failed += [(q * p, rolls + [WIN]) for q, rolls in branches]   # no shot after that
        branches = [(q * (1 - p), rolls + [LOSE]) for q, rolls in branches]
    if outcome.miss_tiles and outcome.miss_chance > 0:
        p, count = outcome.miss_chance, len(outcome.miss_tiles)
        # On target, or a miss with a second roll picking the landing tile
        branches = ([(q * (1 - p), rolls + [LOSE]) for q, rolls in branches]
                    + [(q * p / count, rolls + [WIN, (i + 0.5) / count])
                       for q, rolls in branches for i in range(count)])
    if outcome.shot_at is not None:
        p, save = outcome.shot_chance, outcome.save_chance
        result = [(q * (1 - p), rolls + [LOSE]) for q, rolls in branches]              # miss
        if save > 0:
            result += [(q * p * save, rolls + [WIN, WIN]) for q, rolls in branches]      # saved
            result += [(q * p * (1 - save), rolls + [WIN, LOSE]) for q, rolls in branches]  # goal
        else:
            result += [(q * p, rolls + [WIN]) for q, rolls in branches]                  # goal
        branches = result
    return [(q, rolls) for q, rolls in branches + failed if q > 0]


# --- Config checking ---

ACTION_KEYS = {"requires", "self", "ball", "lofted", "turn", "face_movement", "shoot",
               "shove", "tags"}
EFFECT_KEYS = ("self", "ball", "turn", "shoot", "shove")


def validate_config():
    """Raise ValueError with a clear message if the action config or setup is wrong."""
    def is_offset(value):
        return (isinstance(value, tuple) and len(value) == 2
                and all(isinstance(n, int) for n in value))

    def is_offsets(value, allow_empty=False):
        if isinstance(value, list):
            return (allow_empty or len(value) > 0) and all(is_offset(o) for o in value)
        return is_offset(value)

    def is_chance(value):
        return isinstance(value, (int, float)) and 0 <= value <= 1

    for name, action in config.ACTIONS.items():
        where = f"config.ACTIONS[{name!r}]"
        if "rotate" in action:
            raise ValueError(f"{where} has 'rotate', but players now only face left or right: "
                             f"use \"turn\": True to flip them round.")
        if "cost" in action:
            raise ValueError(f"{where} has a 'cost', but action points are gone: each turn "
                             f"now has free steps plus one action (two with the ball). "
                             f"Remove 'cost'.")
        if "tackle" in action:
            raise ValueError(f"{where} has 'tackle', but there's no tackle action any more: "
                             f"players tackle by moving across the opponent with the ball. "
                             f"Remove the action (or its 'tackle' key), and take it out of "
                             f"any player's action list.")
        if "shield" in action:
            raise ValueError(f"{where} has 'shield', but shielding has been taken out of the "
                             f"game. Remove the action (or its 'shield' key), and take it out of "
                             f"any player's slots and presets.")
        unknown = set(action) - ACTION_KEYS
        if unknown:
            raise ValueError(f"{where} has unknown keys {sorted(unknown)}; "
                             f"allowed: {sorted(ACTION_KEYS)}")
        for req in action.get("requires", []):
            if req not in REQUIREMENTS:
                raise ValueError(f"{where} requires unknown {req!r}; "
                                 f"known: {sorted(REQUIREMENTS)}")
        if action.get("ball") == WITH_PLAYER:
            if "self" not in action:
                raise ValueError(f"{where} has \"ball\": \"with_player\" but no 'self' "
                                 f"for the player to move to")
        elif "ball" in action and not is_offsets(action["ball"], allow_empty=True):
            raise ValueError(f"{where}['ball'] must be an offset like (1, 0), a list of "
                             f"them like [(1, 0), (0, 1)], or \"with_player\"")
        if "self" in action and not is_offsets(action["self"]):
            raise ValueError(f"{where}['self'] must be an offset like (1, 0) "
                             f"or a list of them like [(1, 0), (0, 1)]")
        choices = [key for key in ("self", "ball") if isinstance(action.get(key), list)]
        if choices == ["self", "ball"] and action["self"] == action["ball"]:
            raise ValueError(f"{where} gives 'self' and 'ball' the same list, which would be "
                             f"two separate choices. For the ball to go wherever the player "
                             f"goes, use \"ball\": \"with_player\".")
        if len(choices) > 1:
            raise ValueError(f"{where} offers more than one choice ({', '.join(choices)}); "
                             f"only one of a 'self' list or a 'ball' list is allowed")
        if action.get("turn") and action.get("face_movement"):
            raise ValueError(f"{where} has both 'turn' and 'face_movement'; pick one")
        if action.get("shove"):
            mixed = [key for key in ("self", "ball", "shoot", "lofted") if key in action]
            if mixed:
                raise ValueError(f"{where} shoves, so it can't also have {mixed}: the shove "
                                 f"decides where the player goes (it can turn or face the way "
                                 f"it moved)")
        for key in ("shoot", "lofted", "turn", "face_movement", "shove"):
            if key in action and not isinstance(action[key], bool):
                raise ValueError(f"{where}[{key!r}] must be True or False")
        if "tags" in action:
            tags = action["tags"]
            if not isinstance(tags, (list, tuple)) or not all(isinstance(t, str) for t in tags):
                raise ValueError(f"{where}['tags'] must be a list of tag names, "
                                 f"from {TAGS}")
            unknown_tags = [t for t in tags if t not in TAGS]
            if unknown_tags:
                raise ValueError(f"{where}['tags'] has unknown tags {unknown_tags}; "
                                 f"known: {TAGS}")
            if len(set(tags)) != len(tags):
                raise ValueError(f"{where}['tags'] names a tag more than once")
        if action.get("ball") == []:
            print(f"Note: config.ACTIONS[{name!r}] has no 'ball' locations yet, so it can't be used.")
        elif not any(action.get(key) for key in EFFECT_KEYS):
            raise ValueError(f"{where} doesn't do anything: give it one of {list(EFFECT_KEYS)}")

    if set(config.TACKLE_CHANCE) != set(TACKLE_ANGLES):
        raise ValueError(f"config.TACKLE_CHANCE needs exactly the keys {TACKLE_ANGLES}")
    if config.AI_PROGRESS_STOP is not None and (
            not isinstance(config.AI_PROGRESS_STOP, int) or config.AI_PROGRESS_STOP < 1):
        raise ValueError("config.AI_PROGRESS_STOP must be None or a whole number, 1 or more")
    if not isinstance(config.FULLSCREEN, bool):
        raise ValueError("config.FULLSCREEN must be True or False")
    if not isinstance(config.SHOW_GRID, bool):
        raise ValueError("config.SHOW_GRID must be True or False")
    for name in ("MATCH_UI_SCALE", "MATCH_UI_MIN_SCALE"):
        value = getattr(config, name)
        if isinstance(value, bool) or not isinstance(value, (int, float)) or not 0.5 <= value <= 4:
            raise ValueError(f"config.{name} must be a number from 0.5 to 4")
    if config.SPRITE_SCALE != "auto" and (isinstance(config.SPRITE_SCALE, bool)
                                          or not isinstance(config.SPRITE_SCALE, int) or config.SPRITE_SCALE < 1):
        raise ValueError('config.SPRITE_SCALE must be "auto" or a whole number, 1 or more')
    if not isinstance(config.DARK_MODE, bool):
        raise ValueError("config.DARK_MODE must be True or False")
    if not isinstance(config.DARK_MODE_COLOURS, dict):
        raise ValueError("config.DARK_MODE_COLOURS must be a dict of colour name -> (r, g, b)")
    for name, colour in config.DARK_MODE_COLOURS.items():
        if not hasattr(config, name):
            raise ValueError(f"config.DARK_MODE_COLOURS: there's no colour called {name} in config")
        if (not isinstance(colour, tuple) or len(colour) not in (3, 4)
                or not all(isinstance(v, int) and 0 <= v <= 255 for v in colour)):
            raise ValueError(f"config.DARK_MODE_COLOURS[{name!r}] must be (r, g, b) "
                             f"or (r, g, b, alpha) with values 0-255")
    if hasattr(config, "TACKLE_MOVE_CHECK"):
        print("Note: config.TACKLE_MOVE_CHECK isn't used any more (moves and passes use "
              "their shortest routes). You can delete it.")
    if hasattr(config, "ZOC_TACKLE_CHANCE"):
        print("Note: config.ZOC_TACKLE_CHANCE isn't used any more (carriers can move straight "
              "away from opponents; going past one risks TACKLE_CHANCE). You can delete it.")
    for table in ("TACKLE_CHANCE", "SHOT_CHANCE"):
        for key, value in getattr(config, table).items():
            if not is_chance(value):
                raise ValueError(f"config.{table}[{key!r}] must be a chance from 0 to 1")
    if not is_chance(config.INTERCEPT_CHANCE):
        raise ValueError("config.INTERCEPT_CHANCE must be a chance from 0 to 1")
    if not is_chance(config.LOFTED_MISS_CHANCE):
        raise ValueError("config.LOFTED_MISS_CHANCE must be a chance from 0 to 1")
    if not isinstance(config.TAG_COLOURS, dict) or not all(
            isinstance(c, (tuple, list)) and len(c) == 3
            and all(isinstance(v, int) and 0 <= v <= 255 for v in c)
            for c in config.TAG_COLOURS.values()):
        raise ValueError("config.TAG_COLOURS must map tag names to colours like (255, 220, 120)")

    if set(config.ACTIONS_PER_TURN) != set(config.INITIAL_SETUP) or not all(
            isinstance(n, int) and not isinstance(n, bool) and n >= 0
            for n in config.ACTIONS_PER_TURN.values()):
        raise ValueError("config.ACTIONS_PER_TURN needs a whole number (0 or more) for each team, "
                         "e.g. {HOME: 1, AWAY: 1}")
    for name in ("START_POSSESSION_ACTIONS", "TACKLE_POSSESSION_ACTIONS",
                 "RECEIVE_POSSESSION_ACTIONS"):
        value = getattr(config, name)
        if not isinstance(value, int) or isinstance(value, bool) or value < 0:
            raise ValueError(f"config.{name} must be a whole number, 0 or more")
    if not isinstance(config.RANKING_TEAMS, int) or not 1 <= config.RANKING_TEAMS <= 100:
        raise ValueError("config.RANKING_TEAMS must be a whole number from 1 to 100")
    for name in ("RANKING_TOP_RATING", "RANKING_POINTS_PER_PLACE", "RANKING_MIN_WIN",
                 "RANKING_WIN_SHARE", "RANKING_DRAW_SHARE", "RANKING_LOSS_MAX", "RANKING_LOSS_HALF_GAP"):
        value = getattr(config, name)
        if not isinstance(value, (int, float)) or value < 0:
            raise ValueError(f"config.{name} must be a number, 0 or more")
    if config.RANKING_POINTS_PER_PLACE <= 0:
        raise ValueError("config.RANKING_POINTS_PER_PLACE must be more than 0")
    if not isinstance(config.TURNS_PER_TEAM, int) or config.TURNS_PER_TEAM < 0:
        raise ValueError("config.TURNS_PER_TEAM must be a whole number (0 = no limit)")
    if config.AI_ENGINE not in ("planner", "mcts"):
        raise ValueError("config.AI_ENGINE must be 'planner' or 'mcts'")
    for team, controller in config.CONTROLLERS.items():
        if controller not in ("human", "ai"):
            raise ValueError(f"config.CONTROLLERS[{team!r}] must be 'human' or 'ai'")
    if (not isinstance(config.TEAM_SHIRTS, dict) or set(config.TEAM_SHIRTS) != {config.HOME, config.AWAY}
            or not all(isinstance(v, str) and v for v in config.TEAM_SHIRTS.values())):
        raise ValueError("config.TEAM_SHIRTS must give each team a shirt's name, "
                         "e.g. {HOME: \"test\", AWAY: \"test\"}")
    if (not isinstance(config.AI_CHASE_BOOST, dict)
            or set(config.AI_CHASE_BOOST) - {"behind", "level", "ahead"}
            or not all(isinstance(v, (int, float)) and v > -1 for v in config.AI_CHASE_BOOST.values())):
        raise ValueError('config.AI_CHASE_BOOST must look like {"behind": 0.75, "level": 0.25, '
                         '"ahead": 0.0}, each above -1')
    missing = REQUIRED_AI_WEIGHTS - set(config.AI_WEIGHTS)
    unknown = set(config.AI_WEIGHTS) - REQUIRED_AI_WEIGHTS - set(AI_WEIGHT_DEFAULTS)
    if missing or unknown:
        raise ValueError(f"config.AI_WEIGHTS needs the keys {sorted(REQUIRED_AI_WEIGHTS)}, "
                         f"and can also have {sorted(AI_WEIGHT_DEFAULTS)}"
                         + (f" (missing {sorted(missing)})" if missing else "")
                         + (f" (unknown {sorted(unknown)})" if unknown else ""))

    for team, facing in config.TEAM_FACING.items():
        if facing not in (config.RIGHT, config.LEFT):
            raise ValueError(f"config.TEAM_FACING[{team!r}] must be RIGHT or LEFT")
    for entries in config.INITIAL_SETUP.values():
        for entry in entries:
            if "facing" in entry and entry["facing"] not in (config.RIGHT, config.LEFT):
                raise ValueError(f"A player at {entry['position']} has facing {entry['facing']!r}; "
                                 f"it must be RIGHT or LEFT")

    for team, entries in config.INITIAL_SETUP.items():
        if not entries:
            raise ValueError(f"{config.TEAM_NAMES[team]} has no players")
        roles = [entry.get("role", "outfield") for entry in entries]
        for role in roles:
            if role not in ("outfield", "goalkeeper"):
                raise ValueError(f"Unknown role {role!r}: use 'outfield' or 'goalkeeper'")
        if roles.count("goalkeeper") > 1:
            raise ValueError(f"{config.TEAM_NAMES[team]} has more than one goalkeeper")
        numbers = [entry["number"] for entry in entries if "number" in entry]
        for number in numbers:
            if not isinstance(number, int) or isinstance(number, bool) or not 1 <= number <= 99:
                raise ValueError(f"{config.TEAM_NAMES[team]} has a player with shirt number "
                                 f"{number!r}: numbers go from 1 to 99")
        for entry in entries:
            look = entry.get("look")
            if look is not None and (not isinstance(look, dict)
                                     or set(look) - {"base", "head", "features", "hair"}
                                     or not all(isinstance(v, str) for v in look.values())):
                raise ValueError(f"A player at {entry['position']} has look {look!r}: it must be like "
                                 '{"base": "...", "head": "...", "features": "...", "hair": "..."} '
                                 "(picture names)")
        repeated = sorted({n for n in numbers if numbers.count(n) > 1})
        if repeated:
            raise ValueError(f"{config.TEAM_NAMES[team]} has more than one player with number "
                             f"{repeated[0]}: each needs their own")
    for key, value in config.KEEPER_SAVE_CHANCE.items():
        if not isinstance(key, int) or not is_chance(value):
            raise ValueError(f"config.KEEPER_SAVE_CHANCE[{key!r}] must map a distance to a chance from 0 to 1")

    if config.SHIFTED_ROWS not in ("top", "second"):
        raise ValueError('config.SHIFTED_ROWS must be "top" or "second"')
    board_coords = set(rectangle_coords(config.BOARD_COLS, config.BOARD_ROWS,
                                        config.SHIFTED_ROWS == "top"))
    taken = {}
    for team, entries in config.INITIAL_SETUP.items():
        for entry in entries:
            position = entry["position"]
            if position not in board_coords:
                raise ValueError(f"Starting position {position} is off the "
                                 f"{config.BOARD_COLS} x {config.BOARD_ROWS} board")
            if position in taken:
                raise ValueError(f"Two players start on {position} "
                                 f"({config.TEAM_NAMES[taken[position]]} and "
                                 f"{config.TEAM_NAMES[team]}): every player needs their own tile")
            taken[position] = team
    if config.INITIAL_BALL not in board_coords:
        raise ValueError(f"INITIAL_BALL {config.INITIAL_BALL} is off the board")

    slots = config.ACTION_SLOTS
    if not isinstance(slots, int) or isinstance(slots, bool) or not 0 <= slots <= 20:
        raise ValueError("config.ACTION_SLOTS must be a whole number from 0 to 20")
    for list_name in ("BASE_ACTIONS", "KEEPER_BASE_ACTIONS"):
        names = getattr(config, list_name)
        if not isinstance(names, list):
            raise ValueError(f"config.{list_name} must be a list of action names")
        for name in names:
            if name not in config.ACTIONS:
                raise ValueError(f"config.{list_name} has {name!r}, which isn't in config.ACTIONS")
    presets = config.ACTION_PRESETS
    if not isinstance(presets, dict):
        raise ValueError("config.ACTION_PRESETS must map preset names to lists of action names")
    for preset, names in presets.items():
        where = f"The {preset!r} preset in config.ACTION_PRESETS"
        if not isinstance(preset, str) or not preset.strip():
            raise ValueError("config.ACTION_PRESETS has a preset without a name")
        if not isinstance(names, list):
            raise ValueError(f"{where} must be a list of action names")
        for name in names:
            if name not in config.ACTIONS:
                raise ValueError(f"{where} has {name!r}, which isn't in config.ACTIONS")
        if len(set(names)) != len(names):
            raise ValueError(f"{where} has the same action twice")
        if len(names) > slots:
            print(f"Note: the {preset!r} preset has {len(names)} actions, more than ACTION_SLOTS "
                  f"({slots}); players given it get the first {slots}")
    old_style = False
    for team, entries in config.INITIAL_SETUP.items():
        for entry in entries:
            where = f"The {config.TEAM_NAMES[team]} player starting at {entry['position']}"
            if "slots" not in entry and "actions" in entry:
                old_style = True
                names = list(entry["actions"])
            else:
                names = entry.get("slots", [])
                if not isinstance(names, list):
                    raise ValueError(f"{where}: 'slots' must be a list of action names")
                if len(names) > slots:
                    raise ValueError(f"{where} has {len(names)} actions in their slots, more than "
                                     f"ACTION_SLOTS ({slots})")
                if len(set(names)) != len(names):
                    raise ValueError(f"{where} has the same action in two slots")
            for name in names:
                if name not in config.ACTIONS:
                    raise ValueError(f"{where} has {name!r}, which isn't in config.ACTIONS")
    if old_style:
        print("Note: some players in INITIAL_SETUP have an old-style 'actions' list; they keep "
              "those actions. Give them 'slots' (Formation > Actions...) to use base actions + slots.")
    for old in ("MAX_PLAYER_ACTIONS", "OUTFIELD_ACTIONS", "KEEPER_ACTIONS", "DEFAULT_ACTIONS"):
        if hasattr(config, old) and not old_style:
            print(f"Note: config.{old} isn't used any more (players have BASE_ACTIONS or "
                  f"KEEPER_BASE_ACTIONS plus their own 'slots'). You can delete it.")
