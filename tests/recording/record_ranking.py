"""Records results from the Python game for the C# tests.
Ranking ladders with other settings, and the whole table, which the parity export leaves out.

Run from the project folder:
  python tests/recording/record_ranking.py reference/python tests/FootballGame.Tests/Data/ladders.json 60
"""
import json, random, sys
sys.dont_write_bytecode = True
ref, out, count = sys.argv[1], sys.argv[2], int(sys.argv[3])
sys.path.insert(0, ref)
import config
import ranking
from actions import validate_config

rng = random.Random(1)
RESULTS = [ranking.WIN, ranking.DRAW, ranking.LOSS]
ladders = []
for _ in range(count):
    choices = {"RANKING_TEAMS": [1, 2, 5, 12, 30], "RANKING_TOP_RATING": [0, 50, 100, 333, 1000.5],
               "RANKING_POINTS_PER_PLACE": [1, 7, 10, 12.5, 40], "RANKING_WIN_SHARE": [0, 0.25, 0.5, 1.5],
               "RANKING_MIN_WIN": [0, 1, 2.5, 10], "RANKING_DRAW_SHARE": [0, 0.1, 0.25, 0.5],
               "RANKING_LOSS_MAX": [0, 5, 25, 50], "RANKING_LOSS_HALF_GAP": [0, 3, 20, 300]}
    used = {name: rng.choice(values) for name, values in choices.items()}
    for name, value in used.items():
        setattr(config, name, value)
    validate_config()
    ladder = ranking.Ranking()
    steps = []
    for _ in range(12):
        # Any team, not just the ones you could challenge, so the gap can be negative or 0
        team, result = rng.randint(1, ladder.size), rng.choice(RESULTS)
        before = {"rating": ladder.rating, "place": ladder.place(), "at_top": ladder.at_top(), "rows": ladder.rows(),
                  "can": [ladder.can_challenge(n) for n in range(1, ladder.size + 1)],
                  "change": [ladder.change(team, r) for r in RESULTS],
                  "place_after": [ladder.place_after(team, r) for r in RESULTS]}
        steps.append({"before": before, "team": team, "result": result, "recorded": ladder.record(team, result)})
    ladders.append({"settings": used, "steps": steps, "results": ladder.results, "rating": ladder.rating})
json.dump(ladders, open(out, "w", newline="\n"), separators=(",", ":"))
print(count, "ladders")
