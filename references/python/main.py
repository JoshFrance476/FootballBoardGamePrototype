import contextlib
import ctypes
import sys

import pygame

import config
import render
import theme
import ui
from actions import validate_config
from menu import MainMenu
from render import Renderer, match_view


MOUSE_EVENTS = (pygame.MOUSEBUTTONDOWN, pygame.MOUSEBUTTONUP, pygame.MOUSEMOTION)


def fit(size, area):
    """The biggest rect of size's shape that fits in area (w, h), centred in it."""
    scale = min(area[0] / size[0], area[1] / size[1])
    w, h = round(size[0] * scale), round(size[1] * scale)
    return pygame.Rect((area[0] - w) // 2, (area[1] - h) // 2, w, h)


class App:
    """Runs the window and a stack of screens (menu.py): the top screen gets
    the input and is drawn; Esc or Back pops it.

    Everything is drawn on self.screen, the canvas: always the window's
    size (the monitor's, fullscreen), so it's shown pixel for pixel and the
    pixel art stays crisp. The match (screens with native = True) is laid
    out in pixels and fits itself to the canvas (render.match_view). The
    other screens are laid out for config.SCREEN_SIZE (800 x 600) and drawn
    as big as fits, centred, at the real size (ui.view turns their layout
    units into pixels as they're drawn, so text and shapes stay sharp). A
    screen with an `under` (the pause menu, a note box...) is drawn over
    that screen, dimmed.

    Mouse positions are moved and scaled to match whichever is on show."""

    def __init__(self, window):
        self.window = window
        self.screen = None
        self.renderer = Renderer(None)
        self.stack = []
        self.running = True
        self.place()

    def push(self, screen):
        self.stack.append(screen)

    def pop(self):
        self.stack.pop()
        if not self.stack:
            self.running = False

    def quit(self):
        self.running = False

    # --- The window ---

    def set_fullscreen(self, on):
        """Fullscreen, or back to a window."""
        config.FULLSCREEN = bool(on)
        if on:
            self.window = pygame.display.set_mode((0, 0), pygame.FULLSCREEN)
        else:
            self.window = pygame.display.set_mode(window_size(), pygame.RESIZABLE)
        self.place()

    def toggle_fullscreen(self):
        self.set_fullscreen(not config.FULLSCREEN)

    def place(self):
        """Make the canvas the window's size."""
        size = self.window.get_size()
        if self.screen is None or self.screen.get_size() != size:
            self.screen = pygame.Surface(size)
            self.renderer.screen = self.screen
        render.set_canvas_size(size)
        ui.MOUSE_MAP = self.to_screen

    def canvas_size(self):
        return self.screen.get_size()

    # --- Where things are ---

    def menu_rect(self):
        """Where a menu screen goes on the canvas: enlarged to fit, centred."""
        return fit(config.SCREEN_SIZE, self.canvas_size())

    def menu_view(self):
        """ui.view for a menu screen: its 800 x 600 layout as big as fits, centred."""
        rect = self.menu_rect()
        return ui.view(rect.width / config.SCREEN_SIZE[0], rect.topleft)

    def view_for(self, screen):
        """The view a screen is drawn in, so its input and updates use the
        same sizes as its drawing (the pitch art's scale, tile positions...).
        The match sets up its own (render.match_view)."""
        if getattr(screen, "native", False):
            return contextlib.nullcontext()
        return self.menu_view()

    def dispatch(self, event):
        """Give a window event to the top screen, in its own layout."""
        if self.stack:
            screen = self.stack[-1]
            with self.view_for(screen):
                screen.handle(self.translate(event))

    def update(self):
        screen = self.stack[-1]
        with self.view_for(screen):
            screen.update()

    def to_screen(self, pos, screen=None):
        """A window position on the screen being shown (the top one): the
        canvas for the match, 800 x 600 for the others."""
        if screen is None:
            screen = self.stack[-1] if self.stack else None
        x, y = pos
        if screen is not None and not getattr(screen, "native", False):
            menu = self.menu_rect()
            x = (x - menu.left) * config.SCREEN_SIZE[0] / menu.width
            y = (y - menu.top) * config.SCREEN_SIZE[1] / menu.height
        return int(x // 1), int(y // 1)

    def translate(self, event):
        """The event with its mouse position moved from the window to the screen on show."""
        if event.type in MOUSE_EVENTS:
            pos = self.to_screen(event.pos)
            if pos != event.pos:
                return pygame.event.Event(event.type, {**event.dict, "pos": pos})
        return event

    # --- Drawing ---

    def paint(self, screen):
        """Draw a screen (and any screen it's over) on the canvas."""
        under = getattr(screen, "under", None)
        if under is not None:
            self.paint(under)
            shade = pygame.Surface(self.canvas_size(), pygame.SRCALPHA)
            shade.fill(config.FULL_TIME_SHADE)
            self.screen.blit(shade, (0, 0))
            draw = screen.draw_panel
        else:
            draw = screen.draw
        if getattr(screen, "native", False):
            with match_view(self.renderer, self.screen):
                draw(self.screen)
            return
        if under is None:
            self.screen.fill(config.BACKGROUND_COLOUR)
        self.renderer.screen = self.screen
        with self.menu_view():
            draw(self.screen)

    def show(self):
        """Copy the canvas onto the window, pixel for pixel."""
        window = pygame.display.get_surface()
        if window is not None and window is not self.window:
            self.window = window
        if self.window.get_size() != self.screen.get_size():    # resized since the last frame
            self.place()
            return
        self.window.blit(self.screen, (0, 0))
        pygame.display.flip()

    def run(self):
        clock = pygame.time.Clock()
        while self.running:
            for event in pygame.event.get():
                if event.type == pygame.QUIT:
                    self.running = False
                elif event.type in (pygame.VIDEORESIZE, pygame.WINDOWSIZECHANGED) and not config.FULLSCREEN:
                    self.window = pygame.display.get_surface()
                    self.place()
                elif event.type == pygame.KEYDOWN and event.key == pygame.K_F11:
                    self.toggle_fullscreen()
                else:
                    self.dispatch(event)
            if not self.running:
                break
            self.update()
            if self.running and self.stack:
                self.paint(self.stack[-1])
                self.show()
            clock.tick(60)


WINDOW_SIZE = (1920, 1080)      # the biggest a window starts at


def window_size():
    """The window's starting size: WINDOW_SIZE, or smaller if the monitor
    can't fit it with room for the taskbar and title bar."""
    try:
        desktop = pygame.display.get_desktop_sizes()[0]
    except (pygame.error, IndexError):
        return WINDOW_SIZE
    return (min(WINDOW_SIZE[0], int(desktop[0] * 0.95)), min(WINDOW_SIZE[1], int(desktop[1] * 0.88)))


def maximise():
    """Maximise the window on Windows (it's then resized: see App.run). Elsewhere
    the window stays the size it opened at."""
    if sys.platform != "win32":
        return
    try:
        hwnd = pygame.display.get_wm_info()["window"]
        ctypes.windll.user32.ShowWindow(hwnd, 3)        # SW_MAXIMIZE
    except Exception:
        pass


def use_real_pixels():
    """On Windows, stop the display scale setting (125%, 150%...) stretching
    the window, which blurs it: the game is drawn at the window's real size."""
    if sys.platform != "win32":
        return
    try:
        ctypes.windll.shcore.SetProcessDpiAwareness(2)      # per monitor (Windows 8.1+)
    except Exception:
        try:
            ctypes.windll.user32.SetProcessDPIAware()       # Vista+
        except Exception:
            pass


# How often Python switches between threads (seconds). The computer player
# thinks on a background thread; at Python's default (0.005) the window can
# wait that long every time it hands over to it, many times a frame, so the
# screen freezes for a second or so after End turn. Shorter keeps it smooth.
THREAD_SWITCH_INTERVAL = 0.0005


def main():
    validate_config()   # fail early with a clear message if config.py is wrong
    sys.setswitchinterval(THREAD_SWITCH_INTERVAL)
    theme.apply(fresh=True)   # dark mode, if config.DARK_MODE is on

    use_real_pixels()
    pygame.init()
    window = pygame.display.set_mode(window_size(), pygame.RESIZABLE)
    pygame.display.set_caption("Football Board Game Prototype")
    app = App(window)
    if config.FULLSCREEN:
        app.set_fullscreen(True)
    elif window.get_size() != WINDOW_SIZE:      # the monitor's too small for a full-size window
        maximise()
    app.push(MainMenu(app))
    app.run()
    pygame.quit()


if __name__ == "__main__":
    main()
