"""Export the Python game's behaviour as JSON, for checking the C# port.

Run from the game folder:   python tools/export_parity.py [out folder]

Writes (default out folder: ./export):
  settings.json              config.py as JSON: the C# game's starting settings file
  parity/hex_math.json       hex maths on many coordinates (negative ones included)
  parity/ranking.json        the ranking ladder's maths
  parity/<scenario>.json     for each scenario (a set of settings):
      "settings"             the full settings it was played with (same format as settings.json)
      "games"                seeded self-play matches: every move, the dice rolls it used,
                             what happened and the state after it
      "positions"            positions from those games: every legal move, its outcome,
                             every way its dice can fall (probability, rolls, result, state
                             after), and the AI's evaluation of the position for both teams

Never changes config.py: settings are only changed in memory.

Conventions (see CLAUDE.md in the C# project):
  - teams are 0 (home) and 1 (away) in states and moves, "home"/"away" as settings keys
  - coordinates are [q, r] (axial); facings are 0-5 (hex_math.DIRECTIONS order)
  - a player is known by [team, number]; numbers are unique within a team
  - rolls are the values the game's roll() returned, in order; WIN = 0.0, LOSE = 0.999999
  - probabilities and chances are floats: compare with a small tolerance (1e-9)
"""
import copy
import dataclasses
import json
import os
import random
import sys

os.environ.setdefault("SDL_VIDEODRIVER", "dummy")
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import config                                   # noqa: E402
import actions                                  # noqa: E402
actions.validate_config()
import ai                                       # noqa: E402
import hex_math                                 # noqa: E402
import ranking                                  # noqa: E402
import settings                                 # noqa: E402
from actions import (WIN, LOSE, carry_tackles, dice_branches, moving_tackle,  # noqa: E402
                     outcomes, preview_outcomes)
from board import Board                         # noqa: E402
from game import END_TURN, STEP, Game           # noqa: E402

FORMAT_VERSION = 1

# Settings keyed by team (HOME/AWAY): written with "home"/"away" keys
TEAM_KEYED = {"ACTIONS_PER_TURN", "ATTACKING_GOAL", "CONTROLLERS", "INITIAL_SETUP", "KEEPER_COLOURS",
              "TEAM_COLOURS", "TEAM_FACING", "TEAM_NAMES", "TEAM_SHIRTS"}
# Constants that belong in code, not in the settings file
NOT_SETTINGS = {"HOME", "AWAY", "LEFT", "RIGHT"}


# --- Settings ---

def plain(value):
    """value as JSON-ready data: tuples to lists, number keys to strings."""
    if isinstance(value, dict):
        return {str(k): plain(v) for k, v in value.items()}
    if isinstance(value, (set, frozenset)):
        return sorted(plain(v) for v in value)
    if isinstance(value, (list, tuple)):
        return [plain(v) for v in value]
    return value


def setting_names():
    return sorted(n for n in dir(config) if n.isupper() and n not in NOT_SETTINGS)


def settings_json():
    """Every setting in config, as the C# game's settings.json holds them."""
    out = {}
    for name in setting_names():
        value = getattr(config, name)
        if name in TEAM_KEYED:
            out[name] = {"home": plain(value[config.HOME]), "away": plain(value[config.AWAY])}
        else:
            out[name] = plain(value)
    return out


def snapshot_config():
    return {name: copy.deepcopy(getattr(config, name)) for name in dir(config) if name.isupper()}


def restore_config(saved):
    for name, value in saved.items():
        setattr(config, name, copy.deepcopy(value))
    ai.clear_caches()


# --- States, moves and results ---

def coord(c):
    return None if c is None else [c[0], c[1]]


def coords(cs):
    return sorted(coord(c) for c in cs)


def players(game, full=False):
    rows = []
    for tile in game.board.tiles.values():
        p = tile.player
        if p is None:
            continue
        row = {"team": p.team, "number": p.number, "q": tile.q, "r": tile.r, "facing": p.facing}
        if full:
            row["role"] = p.role
            row["actions"] = list(p.actions)
        rows.append(row)
    rows.sort(key=lambda row: (row["team"], row["number"]))
    return rows


def state(game, full=False):
    """Everything about the position. full adds each player's role and actions
    (they never change during a match, so later states leave them out)."""
    s = {
        "players": players(game, full),
        "ball": coord(game.board.ball),
        "score": [game.score[config.HOME], game.score[config.AWAY]],
        "team": game.active_team,
        "turn": game.turn_number,
        "actions_remaining": game.actions_remaining,
        "over": game.over,
        "had_ball": coords(game.had_ball),
        "stepped": coords(game.stepped),
        "last_actions": sorted([c[0], c[1], name] for c, name in game.last_actions.items()),
    }
    if full:
        s["turn_limit"] = game.turn_limit
    return s


def move_json(move):
    if move == END_TURN:
        return {"action": "end turn"}
    return {"from": coord(move.coord), "action": move.action, "target": coord(move.target)}


def result_json(game, result):
    """What perform() returned, and the game's message afterwards."""
    if result is None:
        out = {"kind": "end turn"}
    elif hasattr(result, "goal_for"):
        out = {"kind": "action", "tile": coord(result.tile.coord), "result_message": result.message,
               "goal_for": result.goal_for, "tackle_won": result.tackle_won, "lost_ball": result.lost_ball}
    else:
        out = {"kind": "step", "tile": coord(result.coord)}
    out["message"] = game.message
    return out


def outcome_json(outcome):
    out = plain(dataclasses.asdict(outcome))
    out["score_chance"] = outcome.score_chance
    out["loss_chance"] = outcome.loss_chance
    return out


class ScriptedRolls:
    """A roll() that hands out given values, then fails loudly if asked for more."""

    def __init__(self, values):
        self.values = list(values)
        self.used = 0

    def __call__(self):
        if self.used >= len(self.values):
            raise RuntimeError("more rolls asked for than scripted")
        self.used += 1
        return self.values[self.used - 1]


class RecordingRolls:
    """A seeded roll() that remembers what it handed out."""

    def __init__(self, rng):
        self.rng = rng
        self.log = []

    def __call__(self):
        value = self.rng.random()
        self.log.append(value)
        return value


def step_branches(game, move):
    """[(probability, rolls)] for every way a free step's dice can fall (see Game._step)."""
    tile = game.board.get(move.coord)
    if game.board.ball == tile.coord:
        risks = carry_tackles(game.board, tile, move.target)
        branches, keep = [], 1.0
        for i, (_, chance) in enumerate(risks):
            branches.append((keep * chance, [LOSE] * i + [WIN]))      # tackled by opponent i
            keep *= 1 - chance
        branches.append((keep, [LOSE] * len(risks)))                  # got past them all
        return [(p, rolls) for p, rolls in branches if p > 0]
    tackle = moving_tackle(game.board, tile, move.target)
    if tackle is None:
        return [(1.0, [])]
    return [(p, rolls) for p, rolls in [(tackle[1], [WIN]), (1 - tackle[1], [LOSE])] if p > 0]


def move_branches(game, move):
    """Every legal move's outcome (for actions) and dice branches, each with the
    result and the state afterwards."""
    if move == END_TURN:
        options = [(1.0, [])]
        outcome = None
    elif move.action == STEP:
        options = step_branches(game, move)
        outcome = None
    else:
        outcome = outcomes(game.board, game.board.get(move.coord), move.action)[move.target]
        options = dice_branches(outcome)
    out = {"move": move_json(move), "branches": []}
    if outcome is not None:
        out["outcome"] = outcome_json(outcome)
    for probability, rolls in options:
        trial = game.clone(roll=ScriptedRolls(rolls))
        result = trial.perform(move)
        if trial.roll.used != len(rolls):
            raise RuntimeError(f"{move}: used {trial.roll.used} of {len(rolls)} rolls")
        out["branches"].append({"probability": probability, "rolls": rolls,
                                "result": result_json(trial, result), "state": state(trial)})
    total = sum(b["probability"] for b in out["branches"])
    if abs(total - 1) > 1e-9:
        raise RuntimeError(f"{move}: branch probabilities add up to {total}")
    return out


def evaluation_json(game):
    start = dict(game.score)
    out = {}
    for team in (config.HOME, config.AWAY):
        ai.clear_caches()
        out[str(team)] = {"value": ai.evaluate(game, team, start),
                          "terms": ai.evaluation_terms(game, team, start)}
    return out


def previews_json(game):
    """preview_outcomes (what the screen shows for any player's action, even
    one they can't use right now) for every player and action."""
    out = []
    for tile in game.board.tiles.values():
        if tile.player is None:
            continue
        for name in tile.player.actions:
            found = preview_outcomes(game.board, tile, name)
            out.append({"at": coord(tile.coord), "action": name,
                        "targets": sorted([coord(t), outcome_json(o)] for t, o in found.items())})
    out.sort(key=lambda row: (row["at"], row["action"]))
    return out


def position_json(game):
    moves = game.legal_moves()
    return {"state": state(game, full=True),
            "legal_moves": [move_json(m) for m in moves],
            "moves": [move_branches(game, m) for m in moves],
            "previews": previews_json(game),
            "evaluation": evaluation_json(game)}


# --- Self-play ---

def expected_value(game, move, team):
    """The AI's evaluation for team after a move, averaged over its dice."""
    if move.action == STEP:
        options = step_branches(game, move)
    else:
        options = dice_branches(outcomes(game.board, game.board.get(move.coord), move.action)[move.target])
    start = dict(game.score)
    total = 0.0
    for probability, rolls in options:
        trial = game.clone(roll=ScriptedRolls(rolls))
        trial.perform(move)
        total += probability * ai.evaluate(trial, team, start)
    return total


def pick_move(game, rng):
    """Half the time the best of a handful of moves by the AI's evaluation
    (so matches reach the goals and shots get taken), otherwise a random one;
    ending the turn now and then, or when there's nothing else to do."""
    moves = game.legal_moves()
    others = [m for m in moves if m != END_TURN]
    if not others or rng.random() < 0.1:
        return END_TURN
    if rng.random() < 0.5:
        ai.clear_caches()
        sample = rng.sample(others, min(12, len(others)))
        return max(sample, key=lambda m: expected_value(game, m, game.active_team))
    return rng.choice(others)


def can_shoot(game):
    return any(m.action not in (STEP, END_TURN.action)
               and outcomes(game.board, game.board.get(m.coord), m.action)[m.target].shot_at is not None
               for m in game.legal_moves() if m != END_TURN)


def play_game(seed, max_moves, sample_every, positions):
    """A seeded random match. Adds sampled positions (with everything about
    them) to positions; returns the game's record."""
    rng = random.Random(seed)
    rolls = RecordingRolls(random.Random(seed * 7919 + 1))
    game = Game(Board(config.BOARD_COLS, config.BOARD_ROWS), roll=rolls)
    record = {"seed": seed, "start": state(game, full=True), "steps": []}
    shots_sampled = 0
    for index in range(max_moves):
        if game.over:
            break
        if index % sample_every == sample_every // 2:
            positions.append(position_json(game))
        elif shots_sampled < 4 and can_shoot(game):     # make sure shooting positions are covered
            positions.append(position_json(game))
            shots_sampled += 1
        move = pick_move(game, rng)
        before = len(rolls.log)
        result = game.perform(move)
        record["steps"].append({"move": move_json(move), "rolls": rolls.log[before:],
                                "result": result_json(game, result), "state": state(game)})
    return record


# --- Scenarios ---

def random_loadouts(rng):
    """Every outfield player gets ACTION_SLOTS random actions from all of config.ACTIONS."""
    names = sorted(config.ACTIONS)
    for team, entries in config.INITIAL_SETUP.items():
        for entry in entries:
            entry["slots"] = rng.sample(names, min(config.ACTION_SLOTS, len(names)))


def scenario_default():
    pass


def scenario_all_actions():
    random_loadouts(random.Random(2026))
    config.ACTIONS_PER_TURN = {config.HOME: 2, config.AWAY: 2}


def scenario_small_pitch():
    settings.resize_pitch(9, 5)
    settings.set_shifted_rows("second")
    config.TURNS_PER_TEAM = 10
    config.LOFTED_MISS_CHANCE = 0.4


SCENARIOS = [
    ("default", scenario_default, [1, 2, 3, 4, 5]),
    ("all_actions", scenario_all_actions, [11, 12, 13, 14, 15, 16]),
    ("small_pitch", scenario_small_pitch, [21, 22, 23, 24]),
]
MAX_MOVES = 200
SAMPLE_EVERY = 12


def export_scenario(name, setup, seeds):
    saved = snapshot_config()
    try:
        setup()
        settings.assign_numbers()
        ai.clear_caches()
        positions, games = [], []
        for seed in seeds:
            games.append(play_game(seed, MAX_MOVES, SAMPLE_EVERY, positions))
        return {"format": FORMAT_VERSION, "scenario": name, "settings": settings_json(),
                "games": games, "positions": positions}
    finally:
        restore_config(saved)


# --- Hex maths and ranking ---

def hex_math_json():
    rng = random.Random(5)
    span = range(-4, 13)
    some = [(q, r) for q in span for r in range(-2, 10)]
    pairs = [(rng.choice(some), rng.choice(some)) for _ in range(400)]
    offsets = [(q, r) for q in range(-3, 4) for r in range(-3, 4) if abs(q + r) <= 3]
    out = {
        "directions": plain(hex_math.DIRECTIONS),
        "rectangle_coords": [{"cols": c, "rows": r, "shift_top": s,
                              "coords": plain(hex_math.rectangle_coords(c, r, s))}
                             for c in (5, 9, 11, 13) for r in (3, 5, 7) for s in (False, True)],
        "row_start": [[r, s, hex_math.row_start(r, s)] for r in range(-2, 10) for s in (False, True)],
        "row_is_short": [[r, s, hex_math.row_is_short(r, s)] for r in range(-2, 10) for s in (False, True)],
        "hex_distance": [[plain(a), plain(b), hex_math.hex_distance(a, b)] for a, b in pairs],
        "neighbours": [[plain(c), plain(hex_math.neighbours(c))] for c in some[::7]],
        "tiles_between": [[plain(a), plain(b), plain(hex_math.tiles_between(a, b))] for a, b in pairs[:200]],
        "direction_toward": [[plain(a), plain(b), p, hex_math.direction_toward(a, b, p)]
                             for a, b in pairs[:150] if a != b for p in (None, 0, 3)],
        "rotate_offset": [[plain(o), s, plain(hex_math.rotate_offset(o, s))] for o in offsets for s in range(6)],
        "mirror_offset": [[plain(o), plain(hex_math.mirror_offset(o))] for o in offsets],
        "offset_for_facing": [[plain(o), f, plain(hex_math.offset_for_facing(o, f))]
                              for o in offsets for f in range(6)],
        "flipped": [[f, hex_math.flipped(f)] for f in range(6)],
        "is_in_front": [[f, d, hex_math.is_in_front(f, d)] for f in range(6) for d in range(6)],
        "facing_after_move": [[plain(a), plain(b), f, hex_math.facing_after_move(a, b, f)]
                              for a, b in pairs[:150] for f in (0, 3)],
        "hex_round": [[q, r, plain(hex_math.hex_round(q, r))]
                      for q, r in ((rng.uniform(-4, 12), rng.uniform(-2, 9)) for _ in range(300))],
    }
    return out


def ranking_json():
    ladder = ranking.Ranking()
    out = {"team_rating": [[n, ladder.team_rating(n)] for n in range(1, config.RANKING_TEAMS + 1)],
           "start_rating": ladder.rating, "start_place": ladder.place(),
           "changes": [], "sequence": []}
    for rating in (ladder.rating, 1500, 1990, 2000):
        ladder.rating = rating
        for number in (1, 2, 10, 50, config.RANKING_TEAMS):
            for result in (ranking.WIN, ranking.DRAW, ranking.LOSS):
                out["changes"].append({"rating": rating, "team": number, "result": result,
                                       "can_challenge": ladder.can_challenge(number),
                                       "change": ladder.change(number, result),
                                       "place_after": ladder.place_after(number, result)})
    ladder.reset()
    rng = random.Random(8)
    for _ in range(40):
        choices = [n for n in range(1, config.RANKING_TEAMS + 1) if ladder.can_challenge(n)]
        if not choices:
            break
        number, result = rng.choice(choices), rng.choice([ranking.WIN, ranking.DRAW, ranking.LOSS])
        ladder.record(number, result)
        out["sequence"].append({"team": number, "result": result, "rating": ladder.rating,
                                "place": ladder.place(), "at_top": ladder.at_top()})
    out["result_for"] = [[[h, a], you, ranking.result_for({config.HOME: h, config.AWAY: a}, you)]
                         for h in range(3) for a in range(3) for you in (config.HOME, config.AWAY)]
    return out


# --- Writing ---

def readable(value, indent=0):
    """JSON laid out for reading and hand-editing: lists of plain values
    (coordinates, colours) stay on one line."""
    pad, inner = "  " * indent, "  " * (indent + 1)
    if isinstance(value, dict):
        if not value:
            return "{}"
        items = [f"{inner}{json.dumps(k)}: {readable(v, indent + 1)}" for k, v in value.items()]
        return "{\n" + ",\n".join(items) + "\n" + pad + "}"
    if isinstance(value, list):
        if all(not isinstance(v, (dict, list)) for v in value) or \
                all(isinstance(v, list) and all(not isinstance(x, (dict, list)) for x in v) for v in value):
            return json.dumps(value, separators=(", ", ": "))
        return "[\n" + ",\n".join(inner + readable(v, indent + 1) for v in value) + "\n" + pad + "]"
    return json.dumps(value)


def write(path, data, compact=True):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        if compact:
            json.dump(data, f, separators=(",", ":"))
        else:
            f.write(readable(data) + "\n")
    return os.path.getsize(path)


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "export"
    sizes = {}
    sizes["settings.json"] = write(os.path.join(out, "settings.json"), settings_json(), compact=False)
    sizes["parity/hex_math.json"] = write(os.path.join(out, "parity", "hex_math.json"), hex_math_json())
    sizes["parity/ranking.json"] = write(os.path.join(out, "parity", "ranking.json"), ranking_json())
    for name, setup, seeds in SCENARIOS:
        data = export_scenario(name, setup, seeds)
        sizes[f"parity/{name}.json"] = write(os.path.join(out, "parity", f"{name}.json"), data)
        moves = sum(len(p["moves"]) for p in data["positions"])
        branches = sum(len(m["branches"]) for p in data["positions"] for m in p["moves"])
        steps = sum(len(g["steps"]) for g in data["games"])
        print(f"{name}: {len(data['games'])} games ({steps} moves), {len(data['positions'])} positions, "
              f"{moves} legal moves, {branches} dice branches")
    for path, size in sizes.items():
        print(f"  {path}: {size / 1024:.0f} KB")


if __name__ == "__main__":
    main()
