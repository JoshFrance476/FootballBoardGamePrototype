"""Records which pixels pygame's shapes cover, for the C# tests.

Run from the project folder:  python tests/recording/record_shapes.py tests/FootballGame.Tests/Data/shapes.json
"""
import json, math, random, sys
import pygame

rng = random.Random(1)
SIZE = 90


def rows(draw):
    """The stretches each row covers: [[y, from, to], ...]"""
    surface = pygame.Surface((SIZE, SIZE), 0, 8)
    surface.set_palette([(i, i, i) for i in range(256)])
    surface.fill(0)
    draw(surface)
    found = []
    for y in range(SIZE):
        start = None
        for x in range(SIZE + 1):
            on = x < SIZE and surface.get_at_mapped((x, y))
            if on and start is None:
                start = x
            elif not on and start is not None:
                found.append([y, start, x - 1])
                start = None
    return found


out = []


def add(kind, args, draw):
    out.append({"kind": kind, "args": args, "rows": rows(draw)})


WHITE = (255, 255, 255)
for width in (0, 1, 2, 3, 4, 7, 12):
    for radius in (0, 1, 2, 3, 5, 8, 10, 13, 18, 20):
        for w, h in ((60, 34), (33, 61), (12, 70), (20, 20), (60, 37), (37, 60), (21, 21), (5, 4), (2, 9), (1, 8)):
            if width > min(w, h) // 2:
                continue            # pygame draws outside the rect, and the game never does this
            add("rect", [10, 9, w, h, width, radius],
                lambda s: pygame.draw.rect(s, WHITE, (10, 9, w, h), width, border_radius=radius))
for radius in range(1, 36):
    for width in (0, 1, 2, 3, 5, 9):
        add("circle", [44, 43, radius, width], lambda s: pygame.draw.circle(s, WHITE, (44, 43), radius, width))
for _ in range(150):
    points = [[rng.randrange(8, 80), rng.randrange(8, 80)] for _ in range(rng.choice((3, 4, 5, 6)))]
    width = rng.choice((0, 0, 1, 2, 3, 4, 5))
    add("polygon", [points, width], lambda s: pygame.draw.polygon(s, WHITE, points, width))
for size in range(6, 38):
    corners = [[round(44 + size * math.cos(math.radians(60 * i - 30))), round(44 + size * math.sin(math.radians(60 * i - 30)))]
               for i in range(6)]
    for width in (0, 1, 3, 4):
        add("polygon", [corners, width], lambda s: pygame.draw.polygon(s, WHITE, corners, width))
for _ in range(120):
    points = [[rng.randrange(8, 80), rng.randrange(8, 80)] for _ in range(rng.choice((2, 2, 3, 5)))]
    width, closed = rng.choice((1, 1, 2, 3, 4, 6)), rng.random() < 0.5
    add("lines", [points, closed, width], lambda s: pygame.draw.lines(s, WHITE, closed, points, width))
json.dump(out, open(sys.argv[1], "w", newline="\n"), separators=(",", ":"))
print(len(out), "shapes")
