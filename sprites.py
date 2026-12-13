"""Sprites: the art in the assets folder, loaded and ready to draw.

Every sprite is a png with a json beside it holding its "pivot": the pixel
that lines up with something else. For the field it's where the grid's
top-left corner goes; for the highlight, players and the ball it's the
centre of the tile they're on. A sprite without a json gets its middle pixel.

Sprites are scaled up by SPRITE_SCALE with nearest-neighbour, so pixel art
stays crisp, and every version made from one (flipped, tinted, filled,
stacked into a player) is cached, so asking again is free.

    import sprites
    ball = sprites.get("ball/ball")
    ball.draw(screen, centre)            # its pivot lands on centre
    sprites.player("test", facing=LEFT).draw(screen, centre)

Where things go on the pitch art (see tile_centre): hexes are 54 px apart
across and 47 px apart down, and every other row is shifted 27 px. Tile
(q, r) has its centre at (54q + 27r + 54, 47r + 32) from the grid's top-left
corner, before scaling. A grid json can override these with "step",
"row_shift" and "first_centre".
"""
import json
import os

import pygame

import config

ASSET_FOLDER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "assets")
LEFT = 3                    # hex_math.LEFT: sprites face right, so these are flipped
DEFAULT_SCALE = 2

# Where the assets the game uses live in the assets folder
FIELD = "pitch/field"
GRID = "pitch/grid"
OVERLAY = "pitch/overlay"      # the pitch markings, over the grid (optional)
HIGHLIGHT = "ui/highlight"
BALL = "ball/ball"
SHIRTS = "players/shirts"
BASES = "players/base"
HEADS = "players/heads"
FEATURES = "players/features"
HAIR = "players/hair"
NEEDED = (FIELD, GRID, HIGHLIGHT, BALL)

# A player is drawn as their team's shirt with these parts on top, in this
# order. Each player has one of each (their "look": {part: picture name}),
# picked at random from the part's folder. Every picture of a player is drawn
# with its pivot on the same spot, so they line up. A folder with no pictures
# is left out (a blank picture in it gives players "none" of that part).
LOOK_PARTS = [("base", BASES), ("head", HEADS), ("features", FEATURES), ("hair", HAIR)]

_cache = {}


# The scale the match picked for its window (render.match_view sets it)
_view_scale = None


def scale():
    """How many screen pixels each art pixel is drawn as: the match's choice
    while it's drawn, otherwise config.SPRITE_SCALE (DEFAULT_SCALE if "auto")."""
    if _view_scale is not None:
        return _view_scale() if callable(_view_scale) else _view_scale
    value = getattr(config, "SPRITE_SCALE", DEFAULT_SCALE)
    return value if isinstance(value, int) else DEFAULT_SCALE


def set_view_scale(factor):
    """Draw at this scale (a number, or a function giving one) until set back
    to None (render.match_view, render.sprite_drawing). Returns the old one."""
    global _view_scale
    old, _view_scale = _view_scale, factor
    return old


class Sprite:
    """A scaled image and its pivot (in scaled pixels)."""

    def __init__(self, image, pivot):
        self.image = image
        self.pivot = (int(pivot[0]), int(pivot[1]))

    @property
    def size(self):
        return self.image.get_size()

    def top_left(self, at):
        """Where the image's corner goes so the pivot lands on `at`."""
        return round(at[0]) - self.pivot[0], round(at[1]) - self.pivot[1]

    def rect(self, at):
        return pygame.Rect(self.top_left(at), self.size)

    def draw(self, surface, at):
        surface.blit(self.image, self.top_left(at))


# --- Loading ---

def path_of(name):
    return os.path.join(ASSET_FOLDER, *name.split("/"))


def exists(name):
    return os.path.isfile(path_of(name) + ".png")


def available():
    """True if every asset the pitch needs is there (otherwise draw it the old way)."""
    return all(exists(name) for name in NEEDED)


def read_json(name):
    """The sprite's json (an empty dict if it has none)."""
    try:
        with open(path_of(name) + ".json", encoding="utf-8") as f:
            return json.load(f)
    except FileNotFoundError:
        return {}


def _surface(name):
    """The png at its own size, with transparency kept."""
    image = pygame.image.load(path_of(name) + ".png")
    try:
        return image.convert_alpha()
    except pygame.error:            # no display yet (e.g. the tests): fine as it is
        return image


def original(name):
    """The sprite at its drawn size (1x): (surface, pivot)."""
    key = ("original", name)
    if key not in _cache:
        image = _surface(name)
        w, h = image.get_size()
        pivot = tuple(read_json(name).get("pivot", (w // 2, h // 2)))
        _cache[key] = (image, pivot)
    return _cache[key]


def get(name, factor=None):
    """The sprite scaled by factor (default SPRITE_SCALE), nearest-neighbour.
    The pivot pixel's top-left corner is the point that lines up, so pivot p
    becomes p * factor."""
    factor = factor or scale()
    key = ("get", name, factor)
    if key not in _cache:
        image, (px, py) = original(name)
        w, h = image.get_size()
        big = pygame.transform.scale(image, (w * factor, h * factor)) if factor != 1 else image
        _cache[key] = Sprite(big, (px * factor, py * factor))
    return _cache[key]


def names(folder):
    """The sprites in a folder of the assets (e.g. "players/shirts"), sorted.
    Read once (clear_cache() to look again)."""
    key = ("names", folder)
    if key not in _cache:
        try:
            files = os.listdir(path_of(folder))
        except FileNotFoundError:
            files = []
        _cache[key] = sorted(f[:-4] for f in files if f.endswith(".png"))
    return list(_cache[key])


def clear_cache():
    """Forget every loaded sprite (after changing the art or SPRITE_SCALE)."""
    _cache.clear()


# --- Versions of a sprite ---

def flipped(name, factor=None):
    """Mirrored left to right, with the pivot mirrored too, so it still lines
    up with the same point (for players facing left)."""
    factor = factor or scale()
    key = ("flipped", name, factor)
    if key not in _cache:
        image, (px, py) = original(name)
        w = image.get_width()
        _cache[key] = _scaled(pygame.transform.flip(image, True, False), (w - 1 - px, py), factor)
    return _cache[key]


def tinted(name, colour, alpha=255, factor=None, filled=False):
    """The sprite's shape in one colour (alpha 0-255): for highlights in other
    colours. With filled, the inside of an outline is coloured too (see
    filled_mask), e.g. a whole hex from the highlight's outline."""
    factor = factor or scale()
    colour = tuple(colour)[:3]
    key = ("tinted", name, colour, alpha, factor, filled)
    if key not in _cache:
        image, pivot = original(name)
        mask = filled_mask(name) if filled else pygame.mask.from_surface(image)
        shape = mask.to_surface(setcolor=colour + (alpha,), unsetcolor=(0, 0, 0, 0))
        _cache[key] = _scaled(shape, pivot, factor)
    return _cache[key]


def filled_mask(name):
    """A mask of the sprite with any enclosed space filled in: for an outline
    like the highlight, the whole hexagon. Everything not reachable from the
    image's edge without crossing the sprite (moving across or up/down)
    counts as inside."""
    key = ("filled", name)
    if key not in _cache:
        image, _ = original(name)
        drawn = pygame.mask.from_surface(image)
        w, h = drawn.get_size()
        # Flood the empty space in from the edges, moving only across and up/down:
        # pixel-art diagonals are only corner-to-corner, so moving diagonally
        # too would leak through them
        outside = set()
        queue = [(x, y) for x in range(w) for y in (0, h - 1)] + \
                [(x, y) for y in range(h) for x in (0, w - 1)]
        while queue:
            x, y = queue.pop()
            if (x, y) in outside or drawn.get_at((x, y)):
                continue
            outside.add((x, y))
            for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if 0 <= nx < w and 0 <= ny < h and (nx, ny) not in outside:
                    queue.append((nx, ny))
        inside = pygame.mask.Mask((w, h), fill=True)
        for point in outside:
            inside.set_at(point, 0)
        _cache[key] = inside
    return _cache[key]


def _scaled(image, pivot, factor):
    w, h = image.get_size()
    big = pygame.transform.scale(image, (w * factor, h * factor)) if factor != 1 else image
    return Sprite(big, (pivot[0] * factor, pivot[1] * factor))


# --- Players ---

def shirt_names():
    return names(SHIRTS)


def random_look(rng=None):
    """A random {part: picture name}, one of each part that has pictures."""
    import random
    rng = rng or random
    return {part: rng.choice(names(folder)) for part, folder in LOOK_PARTS if names(folder)}


def look_layers(look):
    """The pictures to draw over a player's shirt for their look, in order
    (parts whose picture isn't there are left out)."""
    if not look:
        return ()
    return tuple(f"{folder}/{look[part]}" for part, folder in LOOK_PARTS
                 if look.get(part) in names(folder))


CARRY_OFFSET = (14, 18)     # a carried ball, from the tile centre: in front and low (1x pixels)


def carry_offset(shirt, facing=None, factor=None):
    """Where a player carries the ball, from their tile centre in scaled
    pixels: the shirt json's "carry" if it has one, mirrored for facing left."""
    factor = factor or scale()
    dx, dy = read_json(f"{SHIRTS}/{shirt}").get("carry", CARRY_OFFSET)
    if facing == LEFT:
        dx = -dx
    return dx * factor, dy * factor


# The pitch the art is drawn for; the game uses the sprites only when its
# pitch matches. A grid json can say otherwise with "cols", "rows" and
# "shifted_rows" ("top" or "second").
ART_PITCH = (11, 7, "top")


def art_pitch():
    info = read_json(GRID)
    cols, rows, shifted = ART_PITCH
    return info.get("cols", cols), info.get("rows", rows), info.get("shifted_rows", shifted)


def player(shirt, facing=None, layers=(), factor=None):
    """A player's sprite: their shirt with any other layers (head, face, hair:
    asset names, drawn in order) on top, all lined up by their pivots, then
    flipped if they face left. Sprites face right as drawn."""
    factor = factor or scale()
    key = ("player", shirt, tuple(layers), facing == LEFT, factor)
    if key not in _cache:
        parts = [f"{SHIRTS}/{shirt}"] + list(layers)
        images = [original(name) for name in parts]
        # One canvas big enough for every part, lined up on the shared pivot
        left = max(p[0] for _, p in images)
        top = max(p[1] for _, p in images)
        right = max(i.get_width() - p[0] for i, p in images)
        bottom = max(i.get_height() - p[1] for i, p in images)
        canvas = pygame.Surface((left + right, top + bottom), pygame.SRCALPHA)
        for image, (px, py) in images:
            canvas.blit(image, (left - px, top - py))
        pivot = (left, top)
        if facing == LEFT:
            canvas = pygame.transform.flip(canvas, True, False)
            pivot = (canvas.get_width() - 1 - left, top)
        _cache[key] = _scaled(canvas, pivot, factor)
    return _cache[key]


# --- Where things go on the pitch art ---

GRID_STEP = (54, 47)            # between neighbouring hex centres, across and down
GRID_ROW_SHIFT = 27             # each row is this far right of the one above it, in axial terms
GRID_FIRST_CENTRE = (54, 32)    # centre of tile (0, 0) from the grid's top-left


def grid_metrics():
    """(step, row shift, first centre) from the grid's json if it says, else
    the measured defaults."""
    info = read_json(GRID)
    step = tuple(info.get("step", GRID_STEP))
    shift = info.get("row_shift", GRID_ROW_SHIFT)
    first = tuple(info.get("first_centre", GRID_FIRST_CENTRE))
    return step, shift, first


def tile_centre(q, r, factor=None):
    """Centre of tile (q, r) in scaled pixels from the grid's top-left corner."""
    factor = factor or scale()
    (sx, sy), shift, (fx, fy) = grid_metrics()
    return ((fx + sx * q + shift * r) * factor, (fy + sy * r) * factor)


def tile_at(point, tiles, factor=None):
    """The tile (q, r) under point (scaled pixels from the grid's top-left
    corner), or None if it's not one of `tiles` (e.g. board.tiles; None
    gives the coordinate even off the board). Runs
    tile_centre's formula backwards to get fractional hex coordinates, then
    rounds them the hex way ("cube rounding": round all three of q, r and
    s = -q - r, then fix whichever moved most), which handles the zigzag
    where rows interlock. Same numbers as tile_centre, so clicks always
    match the drawing."""
    factor = factor or scale()
    (sx, sy), shift, (fx, fy) = grid_metrics()
    x, y = point[0] / factor, point[1] / factor
    r = (y - fy) / sy
    q = (x - fx - shift * r) / sx
    s = -q - r
    rq, rr, rs = round(q), round(r), round(s)
    dq, dr, ds = abs(rq - q), abs(rr - r), abs(rs - s)
    if dq > dr and dq > ds:
        rq = -rr - rs
    elif dr > ds:
        rr = -rq - rs
    return (rq, rr) if tiles is None or (rq, rr) in tiles else None


def grid_origin_in_field(factor=None):
    """Where the grid's top-left corner sits on the field image (its pivot), scaled."""
    return get(FIELD, factor).pivot


def pitch_size(factor=None):
    """The field image's size, scaled: how much room the pitch art takes."""
    return get(FIELD, factor).size
