"""Small widget kit for the menus: buttons, steppers, option pickers,
toggles and a text box. Each widget has a rect, handle(event) (True if it
used the event) and draw(screen).

Values are read and written through get/set functions, so a widget always
shows the current setting even if something else changed it.

Layout units: the menus are laid out for config.SCREEN_SIZE (800 x 600)
and drawn at the window's real size. Positions, sizes and font sizes given
to this module (and to gfx, blit and font) are in those layout units; inside
view(scale, offset) they're turned into pixels as they're drawn, so the
text and shapes are sharp at any size. main.App sets the view for each
screen (the match is laid out in pixels: scale 1). Mouse positions reach
the screens in layout units too.
"""
import contextlib

import pygame

import config

TITLE_SIZE = 40
ROW_HEIGHT = 34
# Turns a position in the window into one on the screen being shown (set
# by main.App, which scales the game to fit the window)
MOUSE_MAP = None


def mouse_pos():
    """The mouse position on the screen being shown (not the window)."""
    pos = pygame.mouse.get_pos()
    return MOUSE_MAP(pos) if MOUSE_MAP is not None else pos

# --- Layout units to pixels ---

_view = (1, 0, 0)       # scale, left, top


@contextlib.contextmanager
def view(scale=1, offset=(0, 0)):
    """Inside this block layout units are drawn scale times bigger, from offset (pixels)."""
    global _view
    old, _view = _view, (scale, offset[0], offset[1])
    try:
        yield
    finally:
        _view = old


def view_scale():
    return _view[0]


def px(point):
    """A layout point in pixels."""
    k, left, top = _view
    return round(left + point[0] * k), round(top + point[1] * k)


def from_px(point):
    """A pixel point in layout units."""
    k, left, top = _view
    if k == 1:
        return point[0] - left, point[1] - top
    return (point[0] - left) / k, (point[1] - top) / k


def px_len(length):
    """A layout length in pixels (at least 1 if length isn't 0)."""
    if not length:
        return 0
    return max(1, round(length * _view[0]))


def px_rect(rect):
    """A layout rect in pixels: its edges are rounded, so rects that touch still touch."""
    if isinstance(rect, pygame.Rect):
        x, y, w, h = rect.x, rect.y, rect.width, rect.height
    else:
        x, y, w, h = rect
    left, top = px((x, y))
    right, bottom = px((x + w, y + h))
    return pygame.Rect(left, top, right - left, bottom - top)


def layout_rect(rect):
    """A pixel rect in layout units."""
    k = _view[0]
    x, y = from_px(rect.topleft)
    return pygame.Rect(round(x), round(y), round(rect.width / k), round(rect.height / k))


class _Gfx:
    """pygame.draw's shapes with layout-unit points, sizes and widths."""

    @staticmethod
    def rect(surface, colour, rect, width=0, border_radius=0):
        return pygame.draw.rect(surface, colour, px_rect(rect), px_len(width),
                                border_radius=px_len(border_radius) if border_radius else 0)

    @staticmethod
    def circle(surface, colour, centre, radius, width=0):
        return pygame.draw.circle(surface, colour, px(centre), max(1, px_len(radius)), px_len(width))

    @staticmethod
    def polygon(surface, colour, points, width=0):
        return pygame.draw.polygon(surface, colour, [px(p) for p in points], px_len(width))

    @staticmethod
    def line(surface, colour, start, end, width=1):
        return pygame.draw.line(surface, colour, px(start), px(end), px_len(width))

    @staticmethod
    def lines(surface, colour, closed, points, width=1):
        return pygame.draw.lines(surface, colour, closed, [px(p) for p in points], px_len(width))


gfx = _Gfx()


def blit(screen, surface, pos, anchor="topleft"):
    """Draw a surface (in pixels, e.g. rendered text) with its anchor at a
    layout point. Returns where it went, in layout units."""
    rect = surface.get_rect(**{anchor: px(pos)})
    screen.blit(surface, rect)
    return layout_rect(rect)


def set_clip(screen, rect):
    """Clip drawing to a layout rect (None for no clip)."""
    screen.set_clip(px_rect(rect) if rect is not None else None)


# ui.TEXT_COLOUR etc. read the current config colour (so dark mode applies)
_COLOUR_NAMES = {"TEXT_COLOUR": "TEXT_COLOUR", "FAINT_TEXT_COLOUR": "FAINT_TEXT_COLOUR",
                 "ERROR_COLOUR": "ERROR_COLOUR", "PANEL_COLOUR": "FULL_TIME_PANEL_COLOUR"}


def __getattr__(name):
    if name in _COLOUR_NAMES:
        return getattr(config, _COLOUR_NAMES[name])
    raise AttributeError(f"module 'ui' has no attribute {name!r}")

_fonts = {}


class LayoutFont:
    """A font made at the view's real size: render() gives pixels (draw it
    with blit), the measurements are in layout units."""

    def __init__(self, size, bold, scale):
        self.scale = scale
        self.pixels = pygame.font.SysFont(config.FONT_NAME, max(1, round(size * scale)), bold=bold)

    def render(self, *args):
        return self.pixels.render(*args)

    def size(self, string):
        w, h = self.pixels.size(string)
        return round(w / self.scale), round(h / self.scale)

    def get_height(self):
        return round(self.pixels.get_height() / self.scale)

    def get_linesize(self):
        return round(self.pixels.get_linesize() / self.scale)

    def __getattr__(self, name):
        return getattr(self.pixels, name)


def font(size=None, bold=False):
    """Cached font (see LayoutFont): default size is config.BUTTON_FONT_SIZE."""
    size = size or config.BUTTON_FONT_SIZE
    key = (size, bold, _view[0])
    if key not in _fonts:
        _fonts[key] = LayoutFont(size, bold, _view[0])
    return _fonts[key]


def text(screen, string, pos, size=None, colour=None, anchor="topleft", bold=False):
    """Draw a line of text (default colour config.TEXT_COLOUR); returns its rect."""
    surface = font(size, bold).render(string, True, colour or config.TEXT_COLOUR)
    return blit(screen, surface, pos, anchor)


def wrapped(screen, string, rect, size=None, colour=None):
    """Draw text word-wrapped inside rect (lines that don't fit are dropped)."""
    f = font(size)
    colour = colour or config.TEXT_COLOUR
    y = rect.top
    for paragraph in string.split("\n"):
        line = ""
        for word in paragraph.split():
            trial = f"{line} {word}".strip()
            if f.size(trial)[0] > rect.width and line:
                if y + f.get_linesize() > rect.bottom:
                    return
                blit(screen, f.render(line, True, colour), (rect.left, y))
                y += f.get_linesize()
                line = word
            else:
                line = trial
        if line:
            if y + f.get_linesize() > rect.bottom:
                return
            blit(screen, f.render(line, True, colour), (rect.left, y))
            y += f.get_linesize()


def draw_box(screen, rect, label, fill, text_colour, size=None):
    gfx.rect(screen, fill, rect, border_radius=config.BUTTON_RADIUS)
    rect = pygame.Rect(rect)
    f = font(size)
    # Shrink the label if it's too wide
    while f.size(label)[0] > rect.width - 2 * config.BUTTON_PADDING and f.get_height() > 10:
        size = (size or config.BUTTON_FONT_SIZE) - 1
        f = font(size)
    surface = f.render(label, True, text_colour)
    screen.blit(surface, surface.get_rect(center=px_rect(rect).center))


def tag_pill_width(tag, size=12):
    return font(size).size(tag)[0] + 12


def tag_pills_width(tags, size=12, gap=4):
    return sum(tag_pill_width(t, size) for t in tags) + gap * max(0, len(tags) - 1)


def draw_tag_pill(screen, rect, tag, size=12, faded=False, outline=False):
    """One tag as a coloured pill (config.TAG_COLOURS). faded: greyed out."""
    fill = config.TAG_COLOURS.get(tag, config.MID_GREY)
    if faded:
        fill = tuple((c + g) // 2 for c, g in zip(fill, config.BUTTON_DISABLED_COLOUR))
    rect = pygame.Rect(rect)
    pixels = px_rect(rect)
    pygame.draw.rect(screen, fill, pixels, border_radius=pixels.height // 2)
    if outline:
        pygame.draw.rect(screen, config.TEXT_COLOUR, pixels, px_len(2), border_radius=pixels.height // 2)
    if tag:
        surface = font(size).render(tag, True, config.TAG_TEXT_COLOUR)
        screen.blit(surface, surface.get_rect(center=pixels.center))


def draw_tag_pills(screen, tags, pos, size=12, gap=4, anchor="midleft", faded=False):
    """A row of tag pills. pos is the row's left middle point (anchor
    "midleft") or right middle point ("midright"). Returns the row's rect."""
    height = font(size).get_height() + 2
    width = tag_pills_width(tags, size, gap)
    x, y = pos
    if anchor == "midright":
        x -= width
    row = pygame.Rect(x, y - height // 2, width, height)
    for tag in tags:
        rect = pygame.Rect(x, row.top, tag_pill_width(tag, size), height)
        draw_tag_pill(screen, rect, tag, size, faded)
        x = rect.right + gap
    return row


def colours(enabled=True, active=False):
    if not enabled:
        return config.BUTTON_DISABLED_COLOUR, config.BUTTON_DISABLED_TEXT_COLOUR
    if active:
        return config.BUTTON_ACTIVE_COLOUR, config.BUTTON_ACTIVE_TEXT_COLOUR
    return config.BUTTON_COLOUR, config.BUTTON_TEXT_COLOUR


def clicked(event, rect):
    return (event.type == pygame.MOUSEBUTTONDOWN and event.button == 1
            and rect.collidepoint(event.pos))


class Button:
    def __init__(self, rect, label, on_click, enabled=None, active=None, size=None):
        self.rect = pygame.Rect(rect)
        self.label = label            # a string, or a function returning one
        self.on_click = on_click
        self.enabled = enabled or (lambda: True)
        self.active = active or (lambda: False)
        self.size = size

    def handle(self, event):
        if clicked(event, self.rect) and self.enabled():
            self.on_click()
            return True
        return False

    def draw(self, screen):
        label = self.label() if callable(self.label) else self.label
        draw_box(screen, self.rect, label, *colours(self.enabled(), self.active()), self.size)


class Stepper:
    """label ......  [-]  value  [+]"""

    def __init__(self, rect, label, get, set, step=1, low=None, high=None, show=str,
                 enabled=None):
        self.rect = pygame.Rect(rect)
        self.label, self.get, self.set = label, get, set
        self.step, self.low, self.high, self.show = step, low, high, show
        self.enabled = enabled or (lambda: True)
        h = self.rect.height
        self.plus = pygame.Rect(self.rect.right - h, self.rect.top, h, h)
        self.value_rect = pygame.Rect(self.plus.left - 90, self.rect.top, 90, h)
        self.minus = pygame.Rect(self.value_rect.left - h, self.rect.top, h, h)

    def _change(self, direction):
        value = self.get() + direction * self.step
        if isinstance(self.step, float):
            value = round(value, 4)
        if self.low is not None:
            value = max(self.low, value)
        if self.high is not None:
            value = min(self.high, value)
        if value != self.get():
            self.set(value)

    def handle(self, event):
        if not self.enabled():
            return False
        if clicked(event, self.minus):
            self._change(-1)
            return True
        if clicked(event, self.plus):
            self._change(1)
            return True
        return False

    def draw(self, screen):
        enabled = self.enabled()
        colour = config.TEXT_COLOUR if enabled else config.FAINT_TEXT_COLOUR
        text(screen, self.label, (self.rect.left, self.rect.centery), colour=colour,
             anchor="midleft")
        value = self.get()
        draw_box(screen, self.minus, "-", *colours(enabled and (self.low is None or value > self.low)))
        draw_box(screen, self.plus, "+", *colours(enabled and (self.high is None or value < self.high)))
        text(screen, self.show(value), self.value_rect.center, colour=colour, anchor="center")


class Choice:
    """label ......  [option][option][option], the current one highlighted."""

    def __init__(self, rect, label, options, get, set, option_width=90, enabled=None):
        self.rect = pygame.Rect(rect)
        self.label, self.options, self.get, self.set = label, options, get, set
        self.enabled = enabled or (lambda: True)
        gap = 4
        x = self.rect.right - len(options) * option_width - (len(options) - 1) * gap
        self.buttons = []
        for value, name in options:
            self.buttons.append((value, name, pygame.Rect(x, self.rect.top, option_width,
                                                          self.rect.height)))
            x += option_width + gap

    def handle(self, event):
        if not self.enabled():
            return False
        for value, _, rect in self.buttons:
            if clicked(event, rect):
                if value != self.get():
                    self.set(value)
                return True
        return False

    def draw(self, screen):
        enabled = self.enabled()
        if self.label:
            text(screen, self.label, (self.rect.left, self.rect.centery),
                 colour=config.TEXT_COLOUR if enabled else config.FAINT_TEXT_COLOUR, anchor="midleft")
        current = self.get()
        for value, name, rect in self.buttons:
            draw_box(screen, rect, name, *colours(enabled, value == current))


class Toggle(Button):
    """A button that's highlighted while its setting is on; click to flip it."""

    def __init__(self, rect, label, get, set, enabled=None, size=None):
        super().__init__(rect, label, lambda: set(not get()), enabled, get, size)


class TextBox:
    """Click to edit; Enter (or clicking elsewhere) commits, Esc cancels."""

    def __init__(self, rect, get, on_submit):
        self.rect = pygame.Rect(rect)
        self.get, self.on_submit = get, on_submit
        self.editing = False
        self.draft = ""

    def handle(self, event):
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
            if self.rect.collidepoint(event.pos):
                if not self.editing:
                    self.editing, self.draft = True, self.get()
                return True
            if self.editing:
                self.commit()
            return False
        if not self.editing:
            return False
        if event.type == pygame.TEXTINPUT:
            self.draft += event.text
            return True
        if event.type == pygame.KEYDOWN:
            if event.key in (pygame.K_RETURN, pygame.K_KP_ENTER):
                self.commit()
            elif event.key == pygame.K_ESCAPE:
                self.editing = False
            elif event.key == pygame.K_BACKSPACE:
                self.draft = self.draft[:-1]
            return True
        return False

    def commit(self):
        self.editing = False
        if self.draft != self.get():
            self.on_submit(self.draft)

    def draw(self, screen):
        gfx.rect(screen, config.INPUT_COLOUR, self.rect, border_radius=4)
        gfx.rect(screen, config.BUTTON_ACTIVE_COLOUR if self.editing else config.MID_GREY,
                 self.rect, 2, border_radius=4)
        shown = self.draft + "|" if self.editing else self.get()
        text(screen, shown, (self.rect.left + 8, self.rect.centery), anchor="midleft")
