"""Records results from the Python game for the C# tests.
What the planner chooses when it isn't short of time (it uses no random numbers), and the move
helpers and quick values behind it and the tree search.

Run from the project folder:
  python tests/recording/record_planner.py reference/python reference/export tests/FootballGame.Tests/Data/planner.json 6

The last number is how many positions of each scenario to plan (Python needs minutes for them).
Python adds up the evaluation in an order that changes from run to run, which can flip ties in
the last decimal place and lead to another choice. So this runs itself 8 times with different
orders, and keeps every answer Python gives.
"""
import json, os, subprocess, sys
sys.dont_write_bytecode = True
ref, export, out, count = sys.argv[1], sys.argv[2], sys.argv[3], int(sys.argv[4])

if len(sys.argv) < 6:
    runs = []
    jobs = [subprocess.Popen([sys.executable, __file__, *sys.argv[1:5], "record"], stdout=subprocess.PIPE, text=True,
                             env={**os.environ, "PYTHONHASHSEED": str(seed)}) for seed in range(1, 9)]
    for job in jobs:
        runs.append(json.loads(job.communicate()[0].splitlines()[-1]))
    unsure = 0
    for name in runs[0]:
        for same_row in zip(*(run[name] for run in runs)):
            for key in ("positioning", "turn"):
                if key in same_row[0]:
                    answers = []
                    for row in same_row:
                        if row[key] not in answers:
                            answers.append(row[key])
                    same_row[0][key] = answers
                    unsure += len(answers) > 1
    json.dump(runs[0], open(out, "w", newline="\n"), separators=(",", ":"))
    print({name: len(rows) for name, rows in runs[0].items()}, unsure, "answers that changed from run to run")
    sys.exit()

sys.path[:0] = [ref, os.path.join(ref, "tools")]
import export_parity as ep
import ai, planner
from actions import outcomes
from board import Board
from game import END_TURN, STEP, Game, Move
from player import Player
config = ep.config


def game_from(state):
    """The game in a full state from the export."""
    game = Game(Board(config.BOARD_COLS, config.BOARD_ROWS))
    for tile in game.board:
        tile.player = None
    for p in state["players"]:
        game.board.get((p["q"], p["r"])).player = Player(p["team"], list(p["actions"]), p["facing"], p["role"], p["number"])
    game.board.ball = tuple(state["ball"])
    game.score = dict(enumerate(state["score"]))
    game.active_team, game.turn_number = state["team"], state["turn"]
    game.actions_remaining, game.over, game.turn_limit = state["actions_remaining"], state["over"], state["turn_limit"]
    game.had_ball, game.stepped = {tuple(c) for c in state["had_ball"]}, {tuple(c) for c in state["stepped"]}
    game.last_actions = {(q, r): name for q, r, name in state["last_actions"]}
    assert ep.state(game, full=True) == state
    return game


def move_json(move):
    return None if move is None else "end" if move == END_TURN else [move.coord, move.action, move.target]


result = {}
for name, setup, _ in ep.SCENARIOS:
    saved = ep.snapshot_config()
    setup()
    ep.settings.assign_numbers()
    ai.clear_caches()
    rows = result[name] = []
    positions = [p for p in json.load(open(os.path.join(export, "parity", name + ".json")))["positions"] if not p["state"]["over"]]
    planned = {round(i * (len(positions) - 1) / max(1, count - 1)) for i in range(count)}
    for index, position in enumerate(positions):
        if index % 4 and index not in planned:
            continue
        game = game_from(position["state"])
        team, start = game.active_team, dict(game.score)
        moves = ai.search_moves(game)
        ranked, values = ai.rank_moves(game, moves, None)
        row = {"state": position["state"],
               "moves": [[move_json(m), ai.deterministic(m, game), values[m],
                          planner.quick_value(game, m, team, start)] for m in moves],
               "kinds": [[tile.coord, kind] for tile, kind in ai.move_kinds(game)],
               "positioning": move_json(ai.positioning_step(game))}
        if index in planned:
            chosen, info = planner.best_turn(game, seconds=1e9)
            row["turn"] = {"moves": [move_json(m) for m in chosen], "value": round(info["value"], 12),
                           "plans": info["plans"], "kind": info["kind"]}
        rows.append(row)
    ep.restore_config(saved)
print(json.dumps(result))
