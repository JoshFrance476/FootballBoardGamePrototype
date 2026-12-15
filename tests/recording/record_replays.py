"""Records results from the Python game for the C# tests.
The replay files Python saves for matches from the parity export, and what it says about those and
the replays in reference/python/replays: titles, players, and the text and position of each frame.

Run from the project folder:
  python tests/recording/record_replays.py reference/python reference/export tests/FootballGame.Tests/Data/replays.json
"""
import datetime, json, os, sys
sys.dont_write_bytecode = True
ref, export, out = sys.argv[1:4]
sys.path[:0] = [ref, os.path.join(ref, "tools")]
import export_parity as ep
import replay
from board import Board
from game import END_TURN, Move
config = ep.config


class FixedClock(datetime.datetime):
    @classmethod
    def now(cls, tz=None):
        return cls(2026, 1, 2, 3, 4, 5, 678)


replay.datetime.datetime = FixedClock


def described(record):
    every = range(len(record["frames"]))
    games = [replay.frame_game(record, i) for i in every]
    return {"headline": replay.headline(record), "who_played": replay.who_played(record),
            "final_score": replay.final_score(record), "turn_starts": replay.turn_starts(record),
            "moves": [replay.describe_move(record, i) for i in every],
            "movers": [replay.mover_number(record, i) for i in every],
            "positions": [replay.position_text(record, i) for i in every],
            "players": [[[t.q, t.r, t.player.team, t.player.facing, t.player.role, t.player.number, t.player.look, t.player.shirt]
                         for t in g.board.tiles.values() if t.player] for g in games[:1]],
            "result_text": games[-1].result_text() if callable(games[-1].result_text) else games[-1].result_text,
            "turns_left": [g.turns_left() if callable(g.turns_left) else g.turns_left for g in games]}


result = {"existing": {}, "saved": {}}
folder = os.path.join(ref, "replays")
for name in sorted(os.listdir(folder)):
    result["existing"][name] = described(replay.load(os.path.join(folder, name)))

for name, setup, _ in ep.SCENARIOS:
    saved = ep.snapshot_config()
    setup()
    ep.settings.assign_numbers()
    recorded = json.load(open(os.path.join(export, "parity", name + ".json")))["games"][0]
    rolls = ep.ScriptedRolls([r for step in recorded["steps"] for r in step["rolls"]])
    game = replay.RecordingGame(Board(config.BOARD_COLS, config.BOARD_ROWS), roll=rolls)
    for step in recorded["steps"]:
        m = step["move"]
        game.perform(END_TURN if m["action"] == "end turn" else Move(tuple(m["from"]), m["action"], tuple(m["target"])))
    ranked = "Team 37" if name == "default" else None
    record = replay.new_record(game, {0: "human", 1: "ai"}, ranked)
    for index, note in ((30, "second"), (4, "first"), (30, "third")):
        replay.add_timestamp(record, index, note)
    result["saved"][name] = {"text": json.dumps(record, separators=(",", ":")), "described": described(record)}
    ep.restore_config(saved)

# Settings text either side of the width where it wraps onto more lines
result["wrapping"] = []
for length in range(1, 45):
    config.ACTION_PRESETS = {"it's": ["a" * 20, "b" * 20], "long": ["c" * 25, "d" * length]}
    config.INITIAL_SETUP = {team: [{"slots": ["e" * length], "position": (1, 2)}] for team in (0, 1)}
    text = replay.settings_text()
    result["wrapping"].append([config.ACTION_PRESETS, text["ACTION_PRESETS"], text["INITIAL_SETUP"]])
json.dump(result, open(out, "w", newline="\n"), separators=(",", ":"))
print(len(result["existing"]), "replays,", list(result["saved"]), os.path.getsize(out) // 1024, "KB")
