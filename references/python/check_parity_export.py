"""Check an export is reproducible: replay every recorded game from its moves
and dice rolls alone, and every position's dice branches, and compare states.

Run from the game folder:   python tools/check_parity_export.py [export folder]
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import export_parity as ep                      # noqa: E402
from board import Board                         # noqa: E402
from game import END_TURN, Game, Move           # noqa: E402

config = ep.config


def as_move(m):
    if m["action"] == "end turn":
        return END_TURN
    return Move(tuple(m["from"]), m["action"], tuple(m["target"]))


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else "export"
    problems = 0
    for name, setup, _ in ep.SCENARIOS:
        data = json.load(open(os.path.join(folder, "parity", f"{name}.json")))
        saved = ep.snapshot_config()
        try:
            setup()
            ep.settings.assign_numbers()
            if ep.settings_json() != data["settings"]:
                print(f"{name}: settings differ from the export"); problems += 1
            checked = 0
            for record in data["games"]:
                rolls = ep.ScriptedRolls([r for s in record["steps"] for r in s["rolls"]])
                game = Game(Board(config.BOARD_COLS, config.BOARD_ROWS), roll=rolls)
                if ep.state(game, full=True) != record["start"]:
                    print(f"{name} seed {record['seed']}: start differs"); problems += 1
                for i, step in enumerate(record["steps"]):
                    before = rolls.used
                    result = game.perform(as_move(step["move"]))
                    if rolls.used - before != len(step["rolls"]) or ep.state(game) != step["state"] \
                            or ep.result_json(game, result) != step["result"]:
                        print(f"{name} seed {record['seed']} move {i}: differs"); problems += 1
                        break
                    checked += 1
            print(f"{name}: {checked} recorded moves reproduce exactly from moves + rolls")
        finally:
            ep.restore_config(saved)
    print("all good" if not problems else f"{problems} problems")
    sys.exit(1 if problems else 0)


if __name__ == "__main__":
    main()
