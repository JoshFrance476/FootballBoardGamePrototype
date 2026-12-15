"""Everything to do with the screen: layout in pixels and drawing."""
import contextlib
import math
import os

import pygame

import config
import sprites
import ui
from actions import action_tags
from board import shift_top
from hex_math import (DIRECTIONS, SQRT3, hex_corners, hex_to_pixel, pixel_to_hex,
                      point_in_hex, rectangle_coords)


# --- Layout ---

_layout_cache = {}
_pitch_area = None      # pygame.Rect the pitch is fitted into, if a screen set one (pitch_area)


@contextlib.contextmanager
def pitch_area(rect):
    """Inside this block the pitch is fitted into rect (e.g. a screen with a
    side panel) instead of the usual space between the score and the UI."""
    global _pitch_area
    old, _pitch_area = _pitch_area, pygame.Rect(rect) if rect is not None else None
    try:
        yield
    finally:
        _pitch_area = old


# --- The match's view ---
# The canvas is the window (or the monitor, fullscreen), so it's shown
# pixel for pixel. The menus and the other screens are laid out for
# config.SCREEN_SIZE (800 x 600) and enlarged to fit it by main.App. The
# match is drawn on the canvas at its real size: inside match_view(),
# config's layout settings (SCREEN_SIZE, UI_POSITION, BUTTON_SIZE, the font
# sizes...) are the canvas's, made from the ones in config.py times a UI
# scale, and the pitch art is drawn at a whole-number scale (crisp pixels).
# The art gets the biggest scale that fits with the UI at least
# config.MATCH_UI_MIN_SCALE; the UI gets the room left, up to
# config.MATCH_UI_SCALE (both for a 1080-high screen; in proportion for others).
# Outside match_view() everything is as config.py says.

_canvas_size = (1920, 1080)     # main.App sets it to the window's size


def set_canvas_size(size):
    global _canvas_size
    _canvas_size = tuple(size)


def canvas_size():
    return _canvas_size

# Sizes in config.py that the match multiplies by MATCH_UI_SCALE
MATCH_SCALED_SETTINGS = ["SCORE_Y", "BUTTON_SIZE", "BUTTON_GAP", "BUTTON_MARGIN", "BUTTON_FONT_SIZE",
                         "FONT_SIZE", "BUTTON_RADIUS", "BUTTON_PADDING", "TOOLTIP_FONT_SIZE",
                         "FULL_TIME_PANEL_SIZE", "HEX_SIZE", "HEX_GAP"]

_ui_scale = 1
_in_match = False


def ui_scale():
    """How much bigger than config.py's sizes things are drawn: 1, or
    config.MATCH_UI_SCALE inside match_view()."""
    return _ui_scale


def u(pixels):
    """A size or position laid out for the 800 x 600 screen, in the current view."""
    return round(pixels * _ui_scale)


# The height the match's UI takes above and below the pitch (800 x 600
# units): the score and rewind bar above, the turn info and buttons below
def ui_height():
    return REWIND_BAR_BOTTOM + 4 + (config.SCREEN_SIZE[1] - config.UI_POSITION[1]) + 2


def match_scales(size=None):
    """(art scale, UI scale) for the match on a canvas of size (w, h)."""
    if _in_match and size is None:          # config's settings are the canvas's: use the ones picked
        return sprites.scale(), _ui_scale
    width, height = size or _canvas_size
    most = config.MATCH_UI_SCALE * height / 1080
    least = config.MATCH_UI_MIN_SCALE * height / 1080
    if not sprites_ready():
        return sprites.scale(), most
    art_width, art_height = sprites.pitch_size(1)
    cap = config.SPRITE_SCALE if isinstance(config.SPRITE_SCALE, int) else None
    top = max(1, min(height // art_height, width // art_width))
    if cap is not None:
        top = min(top, cap)
    for art in range(top, 0, -1):
        room = min((height - art_height * art) / ui_height(), (width - art_width * art) / 20)
        ui_scale = min(most, room)
        if ui_scale >= least or art == 1:
            return art, max(0.5, ui_scale)
    return 1, max(0.5, most)


def match_settings(ui_scale=None):
    """{setting: value} for config's layout settings on the canvas."""
    s = ui_scale if ui_scale is not None else match_scales()[1]
    width, height = _canvas_size
    values = {"SCREEN_SIZE": _canvas_size}
    for name in MATCH_SCALED_SETTINGS:
        value = getattr(config, name)
        values[name] = tuple(round(v * s) for v in value) if isinstance(value, (tuple, list)) else round(value * s)
    # The turn info keeps its distance from the bottom (the buttons are below it)
    x, y = config.UI_POSITION
    values["UI_POSITION"] = (round(x * s), height - round((config.SCREEN_SIZE[1] - y) * s))
    return values


@contextlib.contextmanager
def match_view(renderer=None, surface=None):
    """Inside this block the match is laid out on the canvas, and drawn with
    sprites if it can be (see sprite_drawing). renderer (optional) draws on
    surface meanwhile."""
    global _ui_scale, _in_match
    if _in_match:                           # already in it
        yield
        return
    art, ui_scale = match_scales()
    values = match_settings(ui_scale)
    old = {name: getattr(config, name) for name in values}
    old_scale, _ui_scale, _in_match = _ui_scale, ui_scale, True
    sprites.set_view_scale(art)
    old_surface = renderer.screen if renderer is not None else None
    for name, value in values.items():
        setattr(config, name, value)
    if renderer is not None and surface is not None:
        renderer.screen = surface
    try:
        with ui.view(1, (0, 0)), sprite_drawing():      # the match is laid out in pixels
            yield
    finally:
        for name, value in old.items():
            setattr(config, name, value)
        _ui_scale, _in_match = old_scale, False
        sprites.set_view_scale(None)
        if renderer is not None and surface is not None:
            renderer.screen = old_surface


def in_match_view():
    return _in_match


# --- Drawing with sprites ---
# A screen that draws the pitch with the art in the assets folder wraps its
# drawing and input handling in sprite_drawing(). Inside it, tile positions,
# clicks and drawing all come from the art (see sprites.py), when
# config.USE_SPRITES is on, the art is there and the pitch matches it.
# Elsewhere (and otherwise) everything is drawn as coloured hexes.

_sprite_mode = False


def sprites_ready():
    """config.USE_SPRITES is on, the art is there and the pitch is the one it's drawn for."""
    if not getattr(config, "USE_SPRITES", False) or os.environ.get("FOOTBALL_SPRITES") == "off":
        return False
    if not sprites.available():
        return False
    return (config.BOARD_COLS, config.BOARD_ROWS, config.SHIFTED_ROWS) == sprites.art_pitch()


@contextlib.contextmanager
def sprite_drawing(on=True):
    """Inside this block the pitch is drawn (and clicked) with sprites, if
    sprites_ready(). On a menu screen the art is drawn at the biggest whole
    scale that fits the pitch's space (the match picks its own)."""
    global _sprite_mode
    old, _sprite_mode = _sprite_mode, bool(on) and sprites_ready()
    own_scale = _sprite_mode and not _in_match
    old_scale = sprites.set_view_scale(screen_art_scale) if own_scale else None
    try:
        yield
    finally:
        _sprite_mode = old
        if own_scale:
            sprites.set_view_scale(old_scale)


def screen_art_scale():
    """The biggest whole scale the pitch art fits the pitch's space at, in
    real pixels (config.SPRITE_SCALE, if a number, is the most)."""
    space = ui.px_rect(pitch_space())
    width, height = sprites.pitch_size(1)
    art = max(1, min(space.width // width, space.height // height))
    if isinstance(config.SPRITE_SCALE, int):
        art = min(art, config.SPRITE_SCALE)
    return art


def using_sprites():
    return _sprite_mode


def sprite_layout():
    """(field's top-left, grid's top-left) in real pixels: the field centred
    in the pitch's space (see pitch_space), on whole pixels."""
    space = ui.px_rect(pitch_space())
    key = ("sprites", tuple(space), sprites.scale())
    if key not in _layout_cache:
        fw, fh = sprites.pitch_size()
        field = (space.left + (space.width - fw) // 2, space.top + (space.height - fh) // 2)
        gx, gy = sprites.grid_origin_in_field()
        _layout_cache[key] = (field, (field[0] + gx, field[1] + gy))
    return _layout_cache[key]


def tile_pixel(q, r):
    """A tile's centre in real pixels (sprites only): where its art goes."""
    _, (gx, gy) = sprite_layout()
    x, y = sprites.tile_centre(q, r)
    return gx + x, gy + y


def pitch_space():
    """(left, top, width, height) the pitch is fitted into: the screen's
    pitch_area if it set one, otherwise between the score and the UI."""
    if _pitch_area is not None:
        return tuple(_pitch_area)
    top = max(config.SCORE_Y + u(22), u(REWIND_BAR_BOTTOM + 4))
    return u(10), top, config.SCREEN_SIZE[0] - u(20), config.UI_POSITION[1] - u(2) - top


def layout():
    """(hex size, gap, origin) that fit the pitch between the score and the UI.

    Hexes are config.HEX_SIZE when the pitch fits at that size, and shrink
    (gap and markers too) for bigger pitches. The pitch is centred.
    """
    area = tuple(_pitch_area) if _pitch_area is not None else None
    key = (config.BOARD_COLS, config.BOARD_ROWS, shift_top(), config.HEX_SIZE, config.HEX_GAP,
           config.SCREEN_SIZE, config.UI_POSITION, config.SCORE_Y, area)
    if key not in _layout_cache:
        coords = rectangle_coords(config.BOARD_COLS, config.BOARD_ROWS, shift_top())
        size, gap = config.HEX_SIZE, config.HEX_GAP
        points = [hex_to_pixel(q, r, size, gap) for q, r in coords]
        half_width, half_height = size * SQRT3 / 2, size
        left = min(x for x, _ in points) - half_width
        right = max(x for x, _ in points) + half_width
        top = min(y for _, y in points) - half_height
        bottom = max(y for _, y in points) + half_height
        area_left, area_top, area_width, area_height = pitch_space()
        area_bottom = area_top + area_height
        scale = min(1.0, area_width / (right - left), (area_bottom - area_top) / (bottom - top))
        size, gap = size * scale, gap * scale
        origin = (area_left + area_width / 2 - (left + right) / 2 * scale,
                  (area_top + area_bottom) / 2 - (top + bottom) / 2 * scale)
        _layout_cache[key] = (size, gap, origin)
    return _layout_cache[key]


SPRITE_HEX_SIZE = 31     # the art's hexes are 54 px across: a corner radius of about 31


def shirt_name(team, wearing=None):
    """The shirt to draw: wearing (a player's own, e.g. from a replay) or else
    the team's (config.TEAM_SHIRTS), or the first one in the assets if that
    one isn't there."""
    shirts = sprites.shirt_names()
    chosen = wearing or config.TEAM_SHIRTS.get(team)
    if chosen in shirts or not shirts:
        return chosen or "test"
    return shirts[0]


def player_sprite(team, facing, look=None, wearing=None):
    """A player's picture: shirt, then base, head, features and hair."""
    return sprites.player(shirt_name(team, wearing), facing, sprites.look_layers(look))


def hex_size():
    """A tile's corner radius (layout units)."""
    if _sprite_mode:
        return SPRITE_HEX_SIZE * sprites.scale() / ui.view_scale()
    return layout()[0]


def scaled(pixels):
    """A marker size from config, shrunk along with the hexes (or as big as the art's)."""
    if _sprite_mode:
        size = pixels * sprites.scale() / ui.view_scale()
        return max(1, round(size)) if ui.view_scale() == 1 else size
    return max(1, round(pixels * hex_size() / config.HEX_SIZE))


def tile_centre(q, r):
    """Centre of a board tile (layout units: pixels in the match)."""
    if _sprite_mode:
        return ui.from_px(tile_pixel(q, r))
    size, gap, origin = layout()
    return hex_to_pixel(q, r, size, gap, origin)


def coord_at_pixel(pos):
    """The axial coordinate under a screen position (may be off the board)."""
    if _sprite_mode:
        _, (gx, gy) = sprite_layout()
        x, y = ui.px(pos)
        return sprites.tile_at((x - gx, y - gy), None)
    size, gap, origin = layout()
    return pixel_to_hex(*pos, size, gap, origin)


def tile_at_pixel(pos, board):
    """The Tile under a screen position, or None if off the board or in a gap."""
    coord = coord_at_pixel(pos)
    tile = board.get(coord)
    if _sprite_mode:
        return tile                 # the art's hexes touch: every point is in one
    if tile is None or not point_in_hex(pos, tile_centre(*coord), hex_size()):
        return None
    return tile


def button_row_y():
    return config.SCREEN_SIZE[1] - config.BUTTON_MARGIN - config.BUTTON_SIZE[1]


# The rewind buttons sit under the score, down to here: the pitch starts below
REWIND_BAR_BOTTOM = 68


def base_row_y():
    """Top of the upper button row (the base actions)."""
    return button_row_y() - config.BUTTON_GAP - config.BUTTON_SIZE[1]


def button_row(names, y):
    """[(name, rect)] for one row of buttons from the left: full size if they
    fit, otherwise shrunk to share the screen width."""
    if not names:
        return []
    max_width, height = config.BUTTON_SIZE
    available = config.SCREEN_SIZE[0] - 2 * config.BUTTON_MARGIN
    width = min(max_width, (available - config.BUTTON_GAP * (len(names) - 1)) // len(names))
    return [(name, pygame.Rect(config.BUTTON_MARGIN + i * (width + config.BUTTON_GAP), y, width, height))
            for i, name in enumerate(names)]


def action_buttons(game):
    """[(action name, pygame.Rect)] for the selected player's action buttons:
    their base actions on the upper row, the actions in their slots on the
    bottom row.

    Both drawing and click handling use this, so they always agree on
    where the buttons are.
    """
    names = game.available_actions
    if not names:
        return []
    player = game.selected.player
    base_list = config.KEEPER_BASE_ACTIONS if player.is_keeper else config.BASE_ACTIONS
    base = [name for name in names if name in base_list]
    slots = [name for name in names if name not in base_list]
    return button_row(base, base_row_y()) + button_row(slots, button_row_y())


def end_turn_button():
    """pygame.Rect of the End turn button, at the right end of the status line,
    leaving the whole bottom row for action buttons."""
    width, height = config.BUTTON_SIZE
    x = config.SCREEN_SIZE[0] - config.BUTTON_MARGIN - width
    return pygame.Rect(x, config.UI_POSITION[1], width, height)


FULL_TIME_CHOICES = ["play again", "quick play menu", "quit"]
FULL_TIME_LINE_HEIGHT = 24      # each extra line of text (e.g. the ranking change) adds this (800 x 600)


def full_time_panel(extra_lines=0):
    """pygame.Rect of the full-time box, centred on the screen, taller for
    extra lines of text under the result."""
    width, height = config.FULL_TIME_PANEL_SIZE
    rect = pygame.Rect(0, 0, width, height + extra_lines * u(FULL_TIME_LINE_HEIGHT))
    rect.center = (config.SCREEN_SIZE[0] // 2, config.SCREEN_SIZE[1] // 2)
    return rect


def full_time_buttons(choices=FULL_TIME_CHOICES, extra_lines=0):
    """{choice: Rect} side by side along the bottom of the full-time box."""
    panel = full_time_panel(extra_lines)
    width, height = config.BUTTON_SIZE
    gap = config.BUTTON_GAP * 2
    total = len(choices) * width + (len(choices) - 1) * gap
    y = panel.bottom - height - u(20)
    return {name: pygame.Rect(panel.centerx - total // 2 + i * (width + gap), y, width, height)
            for i, name in enumerate(choices)}


def full_time_button_at_pixel(pos, choices=FULL_TIME_CHOICES, extra_lines=0):
    """The choice under pos ("play again", "main menu", "quit"...) or None."""
    for name, rect in full_time_buttons(choices, extra_lines).items():
        if rect.collidepoint(pos):
            return name
    return None


def action_at_pixel(pos, game):
    """Name of the action button under a screen position, or None."""
    for name, rect in action_buttons(game):
        if rect.collidepoint(pos):
            return name
    return None


# --- Shapes ---

def draw_hexagon(screen, colour, centre, size):
    ui.gfx.polygon(screen, colour, hex_corners(centre, size))


def draw_bordered_hexagon(screen, colour, border_colour, centre, size, border_width):
    """Draw a hex with a border that sits inside its outline.

    The whole hex is drawn in the border colour, then a smaller hex in the
    fill colour goes on top. Shrinking the corner radius by
    border_width * 2 / sqrt(3) pulls every edge in by exactly border_width,
    so the border is even all the way round and the corners stay sharp.
    """
    draw_hexagon(screen, border_colour, centre, size)
    inner_size = size - border_width * 2 / SQRT3
    if inner_size > 0:
        draw_hexagon(screen, colour, centre, inner_size)


# --- Game drawing ---

class Renderer:
    def __init__(self, screen, font=None, button_font=None):
        self.screen = screen

    # Fonts at the current view's sizes (see match_view)
    @property
    def font(self):
        return ui.font(config.FONT_SIZE)

    @property
    def button_font(self):
        return ui.font(config.BUTTON_FONT_SIZE)

    def draw(self, game, ai_turn=False, highlight=None, full_time=None, route=None):
        """Draw everything. ai_turn: a computer team is playing, so the End turn
        button shows that instead. highlight: a tile to mark as the AI's choice.
        full_time: (choices, extra lines of text) for the full-time box, if not
        the usual Play again / Main menu / Quit. route: the hovered move's
        route to show (Game.hover_route).

        With sprites the tile highlights (selection, targets, previews, the
        route) go on the pitch first and the players are drawn over them."""
        self.screen.fill(config.BACKGROUND_COLOUR)
        targets = set(game.targets)
        previews = set(game.preview_options) - targets     # destinations shown but not clickable
        steps = set(game.selected_step_targets)
        borders = {tile.coord: self.tile_border(tile, game.selected, targets, highlight, steps, previews)
                   for tile in game.board}
        self.draw_board(game.board, borders, players=False)
        self.draw_player_previews(game)
        if route:
            self.draw_route(route)
        self.draw_players(game.board)
        self.draw_ball_previews(game)
        self.draw_score(game)
        self.draw_ui(game)
        self.draw_action_buttons(game)
        self.draw_end_turn_button(game, ai_turn)
        if game.over:
            self.draw_full_time(game, *(full_time or (FULL_TIME_CHOICES, [])))

    # --- Board ---

    def draw_board(self, board, borders, hidden=None, ball="board", shaded=(), shade=None, players=True):
        """The pitch, its players and the ball. borders: {coord: (colour, width)
        or None} for the tiles to mark (selected, targets...). hidden: a tile
        whose player isn't drawn (being dragged). ball: where the ball is
        (board.ball by default; None for no ball). shaded: tiles washed over
        with shade, an (r, g, b, a) colour (under the players). players=False
        (sprites only): leave the players and ball for draw_players, so more
        tile highlights can go under them first."""
        if _sprite_mode:
            self.draw_sprite_pitch(board, borders, shaded, shade)
            if players:
                self.draw_players(board, hidden, ball)
            return
        if ball == "board":
            ball = board.ball
        for tile in board:
            if tile.coord == hidden:
                player, tile.player = tile.player, None
                self.draw_tile(tile, borders.get(tile.coord), board)
                tile.player = player
            else:
                self.draw_tile(tile, borders.get(tile.coord), board)
        if shaded:
            wash = pygame.Surface(self.screen.get_size(), pygame.SRCALPHA)
            for coord in shaded:
                ui.gfx.polygon(wash, shade, hex_corners(tile_centre(*coord), hex_size()))
            self.screen.blit(wash, (0, 0))
        if ball is not None:
            self.draw_ball(ball)

    def draw_sprite_pitch(self, board, borders, shaded=(), shade=None):
        """The art's pitch with its tile highlights: field and grid, the
        goals, shaded tiles and each marked tile (the selected one last)."""
        field, _ = sprite_layout()
        self.screen.blit(self.pitch_picture(), field)
        for side, coord in board.goals.items():
            sprites.tinted(sprites.HIGHLIGHT, config.GOAL_COLOURS[side], config.SPRITE_GOAL_ALPHA,
                           filled=True).draw(self.screen, tile_pixel(*coord))
        for coord in shaded:
            self.shade_tile(coord, shade)
        selected = []
        for coord, border in borders.items():
            if border is None:
                continue
            if border[0] == config.SELECTED_COLOUR:
                selected.append(coord)          # on top of the other highlights
            else:
                sprites.tinted(sprites.HIGHLIGHT, border[0]).draw(self.screen, tile_pixel(*coord))
        for coord in selected:
            sprites.get(sprites.HIGHLIGHT).draw(self.screen, tile_pixel(*coord))

    def draw_players(self, board, hidden=None, ball="board"):
        """With sprites: the players (top row first, so lower ones overlap the
        ones above), then the ball. (Without, draw_board has drawn them.)"""
        if not _sprite_mode:
            return
        if ball == "board":
            ball = board.ball
        for tile in sorted((t for t in board if t.player is not None and t.coord != hidden),
                           key=lambda t: (t.r, t.q)):
            player = tile.player
            player_sprite(player.team, player.facing, player.look, player.shirt).draw(
                self.screen, tile_pixel(*tile.coord))
        if ball is not None:
            self.draw_ball(ball, board)

    def shade_tile(self, coord, colour):
        """Wash an (r, g, b, a) colour over a tile."""
        if _sprite_mode:
            alpha = colour[3] if len(colour) > 3 else 255
            sprites.tinted(sprites.HIGHLIGHT, colour[:3], alpha, filled=True).draw(self.screen, tile_pixel(*coord))
            return
        wash = pygame.Surface(self.screen.get_size(), pygame.SRCALPHA)
        ui.gfx.polygon(wash, colour, hex_corners(tile_centre(*coord), hex_size()))
        self.screen.blit(wash, (0, 0))

    def draw_player_at(self, point, team, keeper=False, facing=None, look=None):
        """A player being dragged, centred on point (layout units)."""
        if _sprite_mode:
            player_sprite(team, facing, look).draw(self.screen, ui.px(point))
            return
        colour = config.KEEPER_COLOURS[team] if keeper else config.TEAM_COLOURS[team]
        ui.gfx.polygon(self.screen, colour, hex_corners(point, hex_size()))
        if facing is not None:
            self.draw_facing(point, facing)

    def draw_ball_at(self, point):
        """The ball being dragged, centred on point (layout units)."""
        if _sprite_mode:
            sprites.get(sprites.BALL).draw(self.screen, ui.px(point))
            return
        ui.gfx.circle(self.screen, config.BALL_COLOUR, point, 8)
        ui.gfx.circle(self.screen, config.BLACK, point, 8, 1)

    def pitch_picture(self):
        """The field with the grid (unless config.SHOW_GRID is off) and then
        the overlay (the pitch markings, if there is one) on it, made once for
        each scale. The grid's and the overlay's pivots both go on the field's
        pivot."""
        key = ("pitch picture", sprites.scale(), config.SHOW_GRID)
        if key not in _layout_cache:
            field = sprites.get(sprites.FIELD)
            picture = pygame.Surface(field.size, pygame.SRCALPHA)
            picture.blit(field.image, (0, 0))
            if config.SHOW_GRID:
                sprites.get(sprites.GRID).draw(picture, field.pivot)
            if sprites.exists(sprites.OVERLAY):
                sprites.get(sprites.OVERLAY).draw(picture, field.pivot)
            _layout_cache[key] = picture
        return _layout_cache[key]

    def tile_border(self, tile, selected, targets, highlight=None, steps=(), previews=()):
        """(colour, width) of the border this tile should have, or None."""
        if tile is selected or tile.coord == highlight:
            return config.SELECTED_COLOUR, config.SELECTED_BORDER_WIDTH
        if tile.coord in targets:
            return config.MOVE_TARGET_COLOUR, config.BORDER_WIDTH
        if tile.coord in previews:
            return config.PREVIEW_TARGET_COLOUR, config.BORDER_WIDTH
        if tile.coord in steps:
            return config.STEP_TARGET_COLOUR, config.STEP_TARGET_WIDTH
        return None

    def tile_fill_colour(self, tile, board):
        if tile.player is not None:
            colours = config.KEEPER_COLOURS if tile.player.is_keeper else config.TEAM_COLOURS
            return colours[tile.player.team]
        side = board.goal_side(tile.coord)
        if side is not None:
            return config.GOAL_COLOURS[side]
        if board.in_box(tile.coord, config.HOME) or board.in_box(tile.coord, config.AWAY):
            return config.BOX_COLOUR
        return config.PITCH_GREEN

    def draw_tile(self, tile, border, board):
        centre = tile_centre(tile.q, tile.r)
        colour = self.tile_fill_colour(tile, board)
        if border is None:
            draw_hexagon(self.screen, colour, centre, hex_size())
        else:
            border_colour, border_width = border
            draw_bordered_hexagon(self.screen, colour, border_colour,
                                  centre, hex_size(), scaled(border_width))
        if tile.player is not None:
            self.draw_facing(centre, tile.player.facing)
            if tile.player.number is not None:
                self.draw_number(centre, tile.player.number)

    def draw_number(self, centre, number):
        """The player's shirt number in the top half of their tile, above the ball."""
        size = hex_size()
        font = ui.font(max(9, round(size * config.PLAYER_NUMBER_SCALE)), True)
        text = font.render(str(number), True, config.PLAYER_NUMBER_COLOUR)
        ui.blit(self.screen, text, (centre[0], centre[1] - size * 0.5), "center")

    def draw_facing(self, centre, facing, colour=config.FACING_COLOUR):
        """Small triangle pointing from the tile centre the way the player faces."""
        # Unit vector on screen for this direction, from the hex layout itself
        dx, dy = hex_to_pixel(*DIRECTIONS[facing], size=1)
        length = math.hypot(dx, dy)
        ux, uy = dx / length, dy / length
        px, py = -uy, ux                       # perpendicular, for the back edge
        cx, cy = centre
        tip = (cx + ux * scaled(config.FACING_TIP), cy + uy * scaled(config.FACING_TIP))
        bx, by = cx + ux * scaled(config.FACING_BASE), cy + uy * scaled(config.FACING_BASE)
        w = scaled(config.FACING_HALF_WIDTH)
        ui.gfx.polygon(self.screen, colour,
                            [tip, (bx + px * w, by + py * w), (bx - px * w, by - py * w)])

    def draw_ball(self, coord, board=None):
        """The ball on its tile. With sprites, a player holding it (if board is
        given) has it low and in front of them."""
        if _sprite_mode:
            x, y = tile_pixel(*coord)
            holder = board.get(coord).player if board is not None and board.get(coord) else None
            if holder is not None:
                dx, dy = sprites.carry_offset(shirt_name(holder.team, holder.shirt), holder.facing)
                x, y = x + dx, y + dy
            sprites.get(sprites.BALL).draw(self.screen, (x, y))
            return
        ui.gfx.circle(self.screen, config.BALL_COLOUR, tile_centre(*coord),
                           scaled(config.BALL_RADIUS))

    def draw_player_previews(self, game):
        """Outline, in the team's colour, where the chosen action would move the
        player, with their facing marker if every option ends facing the same way."""
        if game.selected is None:
            return
        colour = config.TEAM_COLOURS[game.selected.player.team]
        facings = {}    # destination coord -> set of directions they could end up facing
        for outcome in game.preview_options.values():
            if outcome.player_to != game.selected.coord:
                facings.setdefault(outcome.player_to, set()).add(outcome.facing)
        for coord, directions in facings.items():
            centre = tile_centre(*coord)
            if _sprite_mode:
                sprites.tinted(sprites.HIGHLIGHT, colour).draw(self.screen, ui.px(centre))
            else:
                inner = hex_size() - scaled(config.PREVIEW_PLAYER_INSET)
                ui.gfx.polygon(self.screen, colour, hex_corners(centre, inner),
                                    config.PREVIEW_PLAYER_WIDTH)
            if len(directions) == 1:
                self.draw_facing(centre, next(iter(directions)), colour)

    def draw_action_shape(self, shape, team):
        """Where an action can take a player and the ball (see
        menu.action_shape): the player's destinations outlined in the team's
        colour, the ball's circled, and a turn as a yellow facing marker."""
        colour = config.TEAM_COLOURS[team]
        inner = hex_size() - scaled(config.PREVIEW_PLAYER_INSET)
        for coord in shape["players"]:
            ui.gfx.polygon(self.screen, colour, hex_corners(tile_centre(*coord), inner),
                                config.PREVIEW_PLAYER_WIDTH)
            if shape["end_facing"] is not None:
                self.draw_facing(tile_centre(*coord), shape["end_facing"], colour)
        for coord in shape["balls"]:
            ui.gfx.circle(self.screen, config.BALL_COLOUR, tile_centre(*coord),
                               scaled(config.BALL_RADIUS) + 2, config.PREVIEW_BALL_WIDTH + 1)
        centre = tile_centre(*shape["from"])
        if shape["turn"] and not shape["players"]:
            self.draw_facing(centre, shape["end_facing"], config.YELLOW)

    def draw_ball_previews(self, game):
        """Outline where the chosen (or hovered) action would send the ball."""
        for coord in {o.ball_to for o in game.preview_options.values() if o.ball_to is not None}:
            ui.gfx.circle(self.screen, config.BALL_COLOUR, tile_centre(*coord),
                               scaled(config.BALL_RADIUS), config.PREVIEW_BALL_WIDTH)

    # --- UI ---

    def draw_score(self, game):
        label = (f"{config.TEAM_NAMES[config.HOME]}  {game.score[config.HOME]}"
                 f"  -  {game.score[config.AWAY]}  {config.TEAM_NAMES[config.AWAY]}")
        text = self.button_font.render(label, True, config.TEXT_COLOUR)
        rect = ui.blit(self.screen, text, (config.SCREEN_SIZE[0] // 2, config.SCORE_Y), "midtop")
        if game.turn_limit is not None:
            clock = "Full time" if game.over else f"Turn {game.turn_number} of {game.turn_limit}"
            text = self.button_font.render(clock, True, config.TEXT_COLOUR)
            ui.blit(self.screen, text, (config.SCREEN_SIZE[0] - u(10), config.SCORE_Y), "topright")

    def draw_route(self, info):
        """Show where the hovered move goes (see Game.hover_route): the tiles
        the player's route crosses and the tiles a ground pass crosses are
        highlighted, and the opponents who'd tackle or could intercept are
        outlined. A lofted ball crosses no tiles; the tiles it could land on
        if it misses the target are highlighted instead."""
        if not info:
            return
        for coords, colour in ((info["route_tiles"], config.ROUTE_COLOUR),
                               (info["ball_tiles"], config.BALL_ROUTE_COLOUR),
                               (info.get("miss_tiles", ()), config.MISS_COLOUR)):
            for coord in coords:
                self._highlight_tile(coord, colour)
        for coord in info["threats"]:
            if _sprite_mode:
                sprites.tinted(sprites.HIGHLIGHT, config.THREAT_COLOUR).draw(self.screen, tile_pixel(*coord))
                continue
            ui.gfx.polygon(self.screen, config.THREAT_COLOUR,
                                hex_corners(tile_centre(*coord), hex_size() - scaled(3)),
                                max(2, scaled(4)))

    def _highlight_tile(self, coord, colour):
        """A see-through wash of colour over a tile, with an outline."""
        centre = tile_centre(*coord)
        if _sprite_mode:
            sprites.tinted(sprites.HIGHLIGHT, colour, config.ROUTE_WASH_ALPHA, filled=True).draw(self.screen, ui.px(centre))
            sprites.tinted(sprites.HIGHLIGHT, colour).draw(self.screen, ui.px(centre))
            return
        size = hex_size()
        corners = hex_corners((size, size), size)
        wash = pygame.Surface((int(size * 2) + 2, int(size * 2) + 2), pygame.SRCALPHA)
        pygame.draw.polygon(wash, (*colour[:3], config.ROUTE_WASH_ALPHA), corners)
        self.screen.blit(wash, (centre[0] - size, centre[1] - size))
        ui.gfx.polygon(self.screen, colour, hex_corners(centre, size - scaled(3)),
                            max(2, scaled(3)))

    def draw_tooltip(self, lines, pos):
        """A small box of text lines just below-right of pos (the mouse),
        kept on the screen."""
        if not lines:
            return
        font = self.tooltip_font()
        rendered = [font.render(line, True, config.TEXT_COLOUR) for line in lines]
        pad, gap = u(8), u(2)
        width = max(surface.get_width() for surface in rendered) + 2 * pad
        height = sum(surface.get_height() for surface in rendered) + gap * (len(rendered) - 1) + 2 * pad
        box = pygame.Rect(pos[0] + u(16), pos[1] + u(18), width, height)
        if box.right > config.SCREEN_SIZE[0] - u(4):
            box.right = pos[0] - u(8)
        if box.bottom > config.SCREEN_SIZE[1] - u(4):
            box.bottom = pos[1] - u(8)
        box.clamp_ip(pygame.Rect((0, 0), config.SCREEN_SIZE))
        ui.gfx.rect(self.screen, config.FULL_TIME_PANEL_COLOUR, box, border_radius=u(6))
        ui.gfx.rect(self.screen, config.TOOLTIP_BORDER_COLOUR, box, max(1, u(1)), border_radius=u(6))
        y = box.top + pad
        for surface in rendered:
            self.screen.blit(surface, (box.left + pad, y))
            y += surface.get_height() + gap

    def tooltip_font(self):
        return ui.font(config.TOOLTIP_FONT_SIZE)

    def draw_full_time(self, game, choices=FULL_TIME_CHOICES, lines=()):
        """Dim the screen and show the result, any extra lines, and the choice buttons."""
        shade = pygame.Surface(config.SCREEN_SIZE, pygame.SRCALPHA)
        shade.fill(config.FULL_TIME_SHADE)
        self.screen.blit(shade, (0, 0))
        panel = full_time_panel(len(lines))
        ui.gfx.rect(self.screen, config.FULL_TIME_PANEL_COLOUR, panel,
                         border_radius=config.BUTTON_RADIUS * 2)
        title = self.font.render("Full time", True, config.TEXT_COLOUR)
        self.screen.blit(title, title.get_rect(midtop=(panel.centerx, panel.top + u(20))))
        result = self.button_font.render(game.result_text(), True, config.TEXT_COLOUR)
        self.screen.blit(result, result.get_rect(midtop=(panel.centerx, panel.top + u(60))))
        for i, line in enumerate(lines):
            text = self.button_font.render(line, True, config.TEXT_COLOUR)
            y = panel.top + u(60) + (i + 1) * u(FULL_TIME_LINE_HEIGHT)
            self.screen.blit(text, text.get_rect(midtop=(panel.centerx, y)))
        for name, rect in full_time_buttons(choices, len(lines)).items():
            self.draw_button(rect, name.capitalize(), config.BUTTON_COLOUR, config.BUTTON_TEXT_COLOUR)

    def draw_ui(self, game):
        """Whose turn it is, what they have left underneath, then the status message."""
        if game.over:
            return
        text = self.font.render(config.TEAM_NAMES[game.active_team], True, config.TEXT_COLOUR)
        rect = self.screen.blit(text, config.UI_POSITION)
        budget = f"Actions left: {game.actions_left()}    Steps left: {game.steps_left()}"
        self.screen.blit(self.button_font.render(budget, True, config.TEXT_COLOUR),
                         (config.UI_POSITION[0], rect.bottom))
        if game.status:
            status = self.button_font.render(game.status, True, config.TEXT_COLOUR)
            self.screen.blit(status, status.get_rect(midleft=(rect.right + u(20), rect.centery)))

    def draw_button(self, rect, label, fill, text_colour):
        ui.gfx.rect(self.screen, fill, rect, border_radius=config.BUTTON_RADIUS)
        text = self.fit_label(label, text_colour, rect.inflate(-2 * config.BUTTON_PADDING,
                                                               -2 * config.BUTTON_PADDING))
        self.screen.blit(text, text.get_rect(center=rect.center))

    def fit_label(self, label, colour, area):
        """Render a label to fit inside area: on one line if it fits, otherwise
        split over two lines, and scaled down if it's still too big."""
        font = self.button_font
        lines = [label]
        words = label.split()
        if font.size(label)[0] > area.width and len(words) > 1:
            # Break at the space that makes the two lines most even
            splits = [(" ".join(words[:i]), " ".join(words[i:])) for i in range(1, len(words))]
            lines = list(min(splits, key=lambda pair: max(font.size(line)[0] for line in pair)))

        rendered = [font.render(line, True, colour) for line in lines]
        width = max(surface.get_width() for surface in rendered)
        height = sum(surface.get_height() for surface in rendered)
        text = pygame.Surface((width, height), pygame.SRCALPHA)
        y = 0
        for surface in rendered:
            text.blit(surface, ((width - surface.get_width()) // 2, y))
            y += surface.get_height()

        scale = min(1, area.width / width, area.height / height)
        if scale < 1:
            text = pygame.transform.smoothscale(text, (int(width * scale), int(height * scale)))
        return text

    def button_colours(self, game, action_name):
        """(fill, text) colours for an action button in its current state."""
        if action_name == game.action:
            return config.BUTTON_ACTIVE_COLOUR, config.BUTTON_ACTIVE_TEXT_COLOUR
        if game.can_use(action_name):
            return config.BUTTON_COLOUR, config.BUTTON_TEXT_COLOUR
        return config.BUTTON_DISABLED_COLOUR, config.BUTTON_DISABLED_TEXT_COLOUR

    def draw_action_buttons(self, game):
        for name, rect in action_buttons(game):
            fill, text_colour = self.button_colours(game, name)
            ui.gfx.rect(self.screen, fill, rect, border_radius=config.BUTTON_RADIUS)
            tags_bottom = self.draw_button_tags(rect, action_tags(name),
                                                faded=fill == config.BUTTON_DISABLED_COLOUR)
            area = pygame.Rect(rect.left, tags_bottom, rect.width, rect.bottom - tags_bottom)
            area = area.inflate(-2 * config.BUTTON_PADDING, -u(2))
            label = self.fit_label(name.capitalize(), text_colour, area)
            self.screen.blit(label, label.get_rect(center=area.center))

    def draw_button_tags(self, rect, tags, faded=False):
        """An action's tags across the top of its button, as pills (smaller
        text if needed), or plain colour bars if even the smallest won't fit.
        Returns the y just below them."""
        top = rect.top + u(4)
        if not tags:
            return top
        room = rect.width - u(8)
        for base in (12, 11, 10, 9, 8):
            size = u(base)
            pad, gap = (u(10), u(3)) if base >= 11 else (u(6), u(2))
            widths = [ui.font(size).size(tag)[0] + pad for tag in tags]
            total = sum(widths) + gap * (len(tags) - 1)
            if total <= room:
                height = ui.font(size).get_height() + 1
                x = rect.centerx - total // 2
                for tag, width in zip(tags, widths):
                    ui.draw_tag_pill(self.screen, pygame.Rect(x, top, width, height), tag, size, faded)
                    x += width + gap
                return top + height
        # Too narrow for any text: a colour bar per tag
        width = (room - u(2) * (len(tags) - 1)) / len(tags)
        for i, tag in enumerate(tags):
            bar = pygame.Rect(round(rect.left + u(4) + i * (width + u(2))), top, max(2, round(width)), u(6))
            ui.draw_tag_pill(self.screen, bar, "", u(8), faded)
        return top + u(6)

    def draw_end_turn_button(self, game, ai_turn=False):
        if game.over:
            colours = config.BUTTON_DISABLED_COLOUR, config.BUTTON_DISABLED_TEXT_COLOUR
            self.draw_button(end_turn_button(), "Full time", *colours)
            return
        if ai_turn:
            colours = config.BUTTON_DISABLED_COLOUR, config.BUTTON_DISABLED_TEXT_COLOUR
            self.draw_button(end_turn_button(), "AI's turn", *colours)
            return
        # Highlighted once the team has nothing left to do
        if game.actions_left() == 0 and game.steps_left() == 0:
            colours = config.BUTTON_ACTIVE_COLOUR, config.BUTTON_ACTIVE_TEXT_COLOUR
        else:
            colours = config.BUTTON_COLOUR, config.BUTTON_TEXT_COLOUR
        self.draw_button(end_turn_button(), "End turn", *colours)
