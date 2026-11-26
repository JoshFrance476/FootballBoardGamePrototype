"""Everything to do with the screen: layout in pixels and drawing."""
import contextlib
import math

import pygame

import config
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
        if area is not None:
            area_left, area_top, area_width, area_height = area
            area_bottom = area_top + area_height
        else:
            area_top = max(config.SCORE_Y + 22, REWIND_BAR_BOTTOM + 4)
            area_bottom = config.UI_POSITION[1] - 2
            area_width = config.SCREEN_SIZE[0] - 20
            area_left = 10
        scale = min(1.0, area_width / (right - left), (area_bottom - area_top) / (bottom - top))
        size, gap = size * scale, gap * scale
        origin = (area_left + area_width / 2 - (left + right) / 2 * scale,
                  (area_top + area_bottom) / 2 - (top + bottom) / 2 * scale)
        _layout_cache[key] = (size, gap, origin)
    return _layout_cache[key]


def hex_size():
    return layout()[0]


def scaled(pixels):
    """A marker size from config, shrunk along with the hexes."""
    return max(1, round(pixels * hex_size() / config.HEX_SIZE))


def tile_centre(q, r):
    """Pixel centre of a board tile."""
    size, gap, origin = layout()
    return hex_to_pixel(q, r, size, gap, origin)


def coord_at_pixel(pos):
    """The axial coordinate under a screen position (may be off the board)."""
    size, gap, origin = layout()
    return pixel_to_hex(*pos, size, gap, origin)


def tile_at_pixel(pos, board):
    """The Tile under a screen position, or None if off the board or in a gap."""
    coord = coord_at_pixel(pos)
    tile = board.get(coord)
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
FULL_TIME_LINE_HEIGHT = 24      # each extra line of text (e.g. the ranking change) adds this


def full_time_panel(extra_lines=0):
    """pygame.Rect of the full-time box, centred on the screen, taller for
    extra lines of text under the result."""
    width, height = config.FULL_TIME_PANEL_SIZE
    rect = pygame.Rect(0, 0, width, height + extra_lines * FULL_TIME_LINE_HEIGHT)
    rect.center = (config.SCREEN_SIZE[0] // 2, config.SCREEN_SIZE[1] // 2)
    return rect


def full_time_buttons(choices=FULL_TIME_CHOICES, extra_lines=0):
    """{choice: Rect} side by side along the bottom of the full-time box."""
    panel = full_time_panel(extra_lines)
    width, height = config.BUTTON_SIZE
    gap = config.BUTTON_GAP * 2
    total = len(choices) * width + (len(choices) - 1) * gap
    y = panel.bottom - height - 20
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
    pygame.draw.polygon(screen, colour, hex_corners(centre, size))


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
    def __init__(self, screen, font, button_font):
        self.screen = screen
        self.font = font
        self.button_font = button_font

    def draw(self, game, ai_turn=False, highlight=None, full_time=None):
        """Draw everything. ai_turn: a computer team is playing, so the End turn
        button shows that instead. highlight: a tile to mark as the AI's choice.
        full_time: (choices, extra lines of text) for the full-time box, if not
        the usual Play again / Main menu / Quit."""
        self.screen.fill(config.BACKGROUND_COLOUR)
        targets = set(game.targets)
        previews = set(game.preview_options) - targets     # destinations shown but not clickable
        steps = set(game.selected_step_targets)
        for tile in game.board:
            border = self.tile_border(tile, game.selected, targets, highlight, steps, previews)
            self.draw_tile(tile, border, game.board)
        self.draw_ball(game.board.ball)
        self.draw_player_previews(game)
        self.draw_ball_previews(game)
        self.draw_score(game)
        self.draw_ui(game)
        self.draw_action_buttons(game)
        self.draw_end_turn_button(game, ai_turn)
        if game.over:
            self.draw_full_time(game, *(full_time or (FULL_TIME_CHOICES, [])))

    # --- Board ---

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
        self.screen.blit(text, text.get_rect(center=(centre[0], centre[1] - size * 0.5)))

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
        pygame.draw.polygon(self.screen, colour,
                            [tip, (bx + px * w, by + py * w), (bx - px * w, by - py * w)])

    def draw_ball(self, coord):
        pygame.draw.circle(self.screen, config.BALL_COLOUR, tile_centre(*coord),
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
            inner = hex_size() - scaled(config.PREVIEW_PLAYER_INSET)
            pygame.draw.polygon(self.screen, colour, hex_corners(centre, inner),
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
            pygame.draw.polygon(self.screen, colour, hex_corners(tile_centre(*coord), inner),
                                config.PREVIEW_PLAYER_WIDTH)
            if shape["end_facing"] is not None:
                self.draw_facing(tile_centre(*coord), shape["end_facing"], colour)
        for coord in shape["balls"]:
            pygame.draw.circle(self.screen, config.BALL_COLOUR, tile_centre(*coord),
                               scaled(config.BALL_RADIUS) + 2, config.PREVIEW_BALL_WIDTH + 1)
        centre = tile_centre(*shape["from"])
        if shape["turn"] and not shape["players"]:
            self.draw_facing(centre, shape["end_facing"], config.YELLOW)

    def draw_ball_previews(self, game):
        """Outline where the chosen (or hovered) action would send the ball."""
        for coord in {o.ball_to for o in game.preview_options.values() if o.ball_to is not None}:
            pygame.draw.circle(self.screen, config.BALL_COLOUR, tile_centre(*coord),
                               scaled(config.BALL_RADIUS), config.PREVIEW_BALL_WIDTH)

    # --- UI ---

    def draw_score(self, game):
        label = (f"{config.TEAM_NAMES[config.HOME]}  {game.score[config.HOME]}"
                 f"  -  {game.score[config.AWAY]}  {config.TEAM_NAMES[config.AWAY]}")
        text = self.button_font.render(label, True, config.TEXT_COLOUR)
        rect = self.screen.blit(text, text.get_rect(midtop=(config.SCREEN_SIZE[0] // 2, config.SCORE_Y)))
        if game.turn_limit is not None:
            clock = "Full time" if game.over else f"Turn {game.turn_number} of {game.turn_limit}"
            text = self.button_font.render(clock, True, config.TEXT_COLOUR)
            self.screen.blit(text, text.get_rect(topright=(config.SCREEN_SIZE[0] - 10, config.SCORE_Y)))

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
            pygame.draw.polygon(self.screen, config.THREAT_COLOUR,
                                hex_corners(tile_centre(*coord), hex_size() - scaled(3)),
                                max(2, scaled(4)))

    def _highlight_tile(self, coord, colour):
        """A see-through wash of colour over a tile, with an outline."""
        centre = tile_centre(*coord)
        size = hex_size()
        corners = hex_corners((size, size), size)
        wash = pygame.Surface((int(size * 2) + 2, int(size * 2) + 2), pygame.SRCALPHA)
        pygame.draw.polygon(wash, (*colour[:3], config.ROUTE_WASH_ALPHA), corners)
        self.screen.blit(wash, (centre[0] - size, centre[1] - size))
        pygame.draw.polygon(self.screen, colour, hex_corners(centre, size - scaled(3)),
                            max(2, scaled(3)))

    def draw_tooltip(self, lines, pos):
        """A small box of text lines just below-right of pos (the mouse),
        kept on the screen."""
        if not lines:
            return
        font = self.tooltip_font()
        rendered = [font.render(line, True, config.TEXT_COLOUR) for line in lines]
        pad, gap = 8, 2
        width = max(surface.get_width() for surface in rendered) + 2 * pad
        height = sum(surface.get_height() for surface in rendered) + gap * (len(rendered) - 1) + 2 * pad
        box = pygame.Rect(pos[0] + 16, pos[1] + 18, width, height)
        if box.right > config.SCREEN_SIZE[0] - 4:
            box.right = pos[0] - 8
        if box.bottom > config.SCREEN_SIZE[1] - 4:
            box.bottom = pos[1] - 8
        box.clamp_ip(self.screen.get_rect())
        pygame.draw.rect(self.screen, config.FULL_TIME_PANEL_COLOUR, box, border_radius=6)
        pygame.draw.rect(self.screen, config.TOOLTIP_BORDER_COLOUR, box, 1, border_radius=6)
        y = box.top + pad
        for surface in rendered:
            self.screen.blit(surface, (box.left + pad, y))
            y += surface.get_height() + gap

    def tooltip_font(self):
        if getattr(self, "_tooltip_font", None) is None:
            self._tooltip_font = pygame.font.SysFont(config.FONT_NAME, config.TOOLTIP_FONT_SIZE)
        return self._tooltip_font

    def draw_full_time(self, game, choices=FULL_TIME_CHOICES, lines=()):
        """Dim the screen and show the result, any extra lines, and the choice buttons."""
        shade = pygame.Surface(config.SCREEN_SIZE, pygame.SRCALPHA)
        shade.fill(config.FULL_TIME_SHADE)
        self.screen.blit(shade, (0, 0))
        panel = full_time_panel(len(lines))
        pygame.draw.rect(self.screen, config.FULL_TIME_PANEL_COLOUR, panel,
                         border_radius=config.BUTTON_RADIUS * 2)
        title = self.font.render("Full time", True, config.TEXT_COLOUR)
        self.screen.blit(title, title.get_rect(midtop=(panel.centerx, panel.top + 20)))
        result = self.button_font.render(game.result_text(), True, config.TEXT_COLOUR)
        self.screen.blit(result, result.get_rect(midtop=(panel.centerx, panel.top + 60)))
        for i, line in enumerate(lines):
            text = self.button_font.render(line, True, config.TEXT_COLOUR)
            y = panel.top + 60 + (i + 1) * FULL_TIME_LINE_HEIGHT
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
            self.screen.blit(status, status.get_rect(midleft=(rect.right + 20, rect.centery)))

    def draw_button(self, rect, label, fill, text_colour):
        pygame.draw.rect(self.screen, fill, rect, border_radius=config.BUTTON_RADIUS)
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
            pygame.draw.rect(self.screen, fill, rect, border_radius=config.BUTTON_RADIUS)
            tags_bottom = self.draw_button_tags(rect, action_tags(name),
                                                faded=fill == config.BUTTON_DISABLED_COLOUR)
            area = pygame.Rect(rect.left, tags_bottom, rect.width, rect.bottom - tags_bottom)
            area = area.inflate(-2 * config.BUTTON_PADDING, -2)
            label = self.fit_label(name.capitalize(), text_colour, area)
            self.screen.blit(label, label.get_rect(center=area.center))

    def draw_button_tags(self, rect, tags, faded=False):
        """An action's tags across the top of its button, as pills (smaller
        text if needed), or plain colour bars if even the smallest won't fit.
        Returns the y just below them."""
        top = rect.top + 4
        if not tags:
            return top
        room = rect.width - 8
        for size in (12, 11, 10, 9, 8):
            pad, gap = (10, 3) if size >= 11 else (6, 2)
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
        width = (room - 2 * (len(tags) - 1)) / len(tags)
        for i, tag in enumerate(tags):
            bar = pygame.Rect(round(rect.left + 4 + i * (width + 2)), top, max(2, round(width)), 6)
            ui.draw_tag_pill(self.screen, bar, "", 8, faded)
        return top + 6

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
