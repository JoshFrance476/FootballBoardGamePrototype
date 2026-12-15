"""Records how the Python game shrinks pictures and button labels, for the C# tests: pygame's smoothscale on
random pictures, and render.Renderer.fit_label on labels too big for their space.

Run from the project folder:
  python tests/recording/record_labels.py reference/python tests/FootballGame.Tests/Data
"""
import json, os, random, sys
sys.dont_write_bytecode = True
os.environ["SDL_VIDEODRIVER"] = "dummy"
ref, out = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
sys.path.insert(0, ref)
os.chdir(ref)
import pygame
import config, render, theme

pygame.init()
pygame.display.set_mode((800, 600))
folder = os.path.join(out, "labels")
os.makedirs(folder, exist_ok=True)
config.DARK_MODE = False
theme.apply(fresh=True)

# smoothscale on random see-through pictures, shrunk to several sizes. None of their pixels is fully clear:
# MonoGame clears the colour of those when it loads a picture, and pygame's average counts it
rng = random.Random(5)
scaled = []
for i, (width, height) in enumerate([(37, 23), (120, 40), (9, 31), (64, 64)]):
    picture = pygame.Surface((width, height), pygame.SRCALPHA)
    for y in range(height):
        for x in range(width):
            picture.set_at((x, y), (rng.randrange(256), rng.randrange(256), rng.randrange(256), rng.randrange(1, 256)))
    pygame.image.save(picture, os.path.join(folder, f"random_{i}.png"))
    for new in [(width - 1, height - 1), (width // 2, height // 3), (max(1, width // 7), height), (width, max(1, height // 5))]:
        name = f"random_{i}_{new[0]}x{new[1]}"
        pygame.image.save(pygame.transform.smoothscale(picture, new), os.path.join(folder, name + ".png"))
        scaled.append({"from": f"random_{i}", "size": list(new), "picture": name})

# fit_label: labels in spaces of every shape, some too small for them
renderer = render.Renderer(None)
labels = []
cases = [("Long pass", 15, 60, 30), ("Long pass", 15, 40, 30), ("Shoot", 15, 30, 12), ("Tackle", 24, 70, 40),
         ("Header to the far post", 15, 80, 40), ("Header to the far post", 31, 100, 50), ("A B C D", 18, 20, 60),
         ("End turn", 31, 120, 40), ("Quick play menu", 31, 140, 30), ("Dribble", 12, 33, 9), ("Lob", 40, 25, 25)]
for i, (label, size, width, height) in enumerate(cases):
    config.BUTTON_FONT_SIZE = size
    for colour in (config.BUTTON_TEXT_COLOUR, config.BUTTON_ACTIVE_TEXT_COLOUR):
        picture = renderer.fit_label(label, colour, pygame.Rect(0, 0, width, height))
        name = f"label_{i}_{len(labels) % 2}"
        pygame.image.save(picture, os.path.join(folder, name + ".png"))
        labels.append({"label": label, "size": size, "area": [width, height], "colour": list(colour[:3]),
                       "picture": name, "picture_size": list(picture.get_size())})

json.dump({"smoothscale": scaled, "labels": labels}, open(os.path.join(out, "labels.json"), "w", newline="\n"), indent=1)
print(len(scaled), "shrunk pictures,", len(labels), "labels")
