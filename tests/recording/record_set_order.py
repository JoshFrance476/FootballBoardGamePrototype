"""Records results from the Python game for the C# tests.
The order Python loops over `tiles - taken` in, for sets of a tile's neighbours (see PythonSetOrder.cs).

Run from the project folder:
  python tests/recording/record_set_order.py reference/python tests/FootballGame.Tests/Data/set_order.json 1500
"""
import json, random, sys
sys.dont_write_bytecode = True
ref, out, count = sys.argv[1], sys.argv[2], int(sys.argv[3])
sys.path.insert(0, ref)
from hex_math import neighbours

rng = random.Random(1)
rows = []
for _ in range(count):
    ring = neighbours((rng.randint(-12, 25), rng.randint(-5, 20)))
    chosen = [c for c in ring if rng.random() < rng.choice([0.5, 0.8, 1])]
    tiles = {c for c in chosen}
    taken = set(rng.sample(chosen, min(len(chosen), rng.choice([0, 0, 1, 2, 3]))))
    rows.append([chosen, sorted(taken), list(tiles - taken)])
json.dump(rows, open(out, "w", newline="\n"), separators=(",", ":"))
print(count, "sets")
