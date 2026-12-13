"""The screens: main menu, the settings editors, the match itself and the
pause menu. main.App keeps a stack of them; the top one gets the input.

The editors change the config module directly (see settings.py), so a match
started afterwards uses the new values. Save to config.py makes them
permanent; Reload from config.py throws them away. The Actions editor's
changes are saved to config.py straight away.
"""
import contextlib
import io
import math
import random
import time

import pygame

import actions as actions_module
import config
import ranking as ranking_module
import replay as replay_module
import settings
import theme
import ui
from ai import AIController
from board import Board, shift_top
from game import Game
from hex_math import (RIGHT, LEFT, SQRT3, flipped, hex_corners, hex_to_pixel, neighbours,
                      offset_for_facing, pixel_to_hex, point_in_hex)
import render as render_module
import sprites
from render import (FULL_TIME_CHOICES, action_at_pixel, end_turn_button, full_time_button_at_pixel,
                    pitch_area, tile_at_pixel, tile_centre, hex_size)

WIDTH, HEIGHT = config.SCREEN_SIZE
BACK_RECT = (20, HEIGHT - 56, 120, 40)


def check_config():
    """(error message or None, [notes]) from actions.validate_config."""
    out = io.StringIO()
    try:
        with contextlib.redirect_stdout(out):
            actions_module.validate_config()
        error = None
    except ValueError as exc:
        error = str(exc)
    notes = [line[len("Note: "):] for line in out.getvalue().splitlines() if line.startswith("Note: ")]
    return error, notes


def percent(value):
    return f"{round(value * 100)}%"


class Confirm:
    """A button that needs a second click within a few seconds."""

    def __init__(self, rect, label, confirm_label, on_confirm, enabled=None):
        self.armed_until = 0.0
        self.button = ui.Button(rect, lambda: confirm_label if self.armed() else label,
                                self.click, enabled, self.armed)
        self.on_confirm = on_confirm

    def armed(self):
        return time.perf_counter() < self.armed_until

    def click(self):
        if self.armed():
            self.armed_until = 0.0
            self.on_confirm()
        else:
            self.armed_until = time.perf_counter() + 3.0

    def handle(self, event):
        return self.button.handle(event)

    def draw(self, screen):
        self.button.draw(screen)


def shade_screen(screen):
    """Dim everything drawn on screen so far (under a box drawn over it)."""
    shade = pygame.Surface(screen.get_size(), pygame.SRCALPHA)
    shade.fill(config.FULL_TIME_SHADE)
    screen.blit(shade, (0, 0))


class Screen:
    """A page of the game. Laid out for config.SCREEN_SIZE (800 x 600) and
    enlarged to fill the canvas by main.App, unless native (drawn on the
    canvas at full size: the match). A screen drawn over another one has
    `under` (that screen) and draw_panel(screen) (just itself)."""
    title = ""
    native = False

    def __init__(self, app):
        self.app = app
        self.widgets = []

    def handle(self, event):
        for widget in self.widgets:
            if widget.handle(event):
                return True
        if event.type == pygame.KEYDOWN and event.key == pygame.K_ESCAPE:
            self.back()
            return True
        return False

    def back(self):
        self.app.pop()

    def update(self):
        pass

    def draw(self, screen):
        screen.fill(config.BACKGROUND_COLOUR)
        if self.title:
            ui.text(screen, self.title, (WIDTH // 2, 16), ui.TITLE_SIZE, anchor="midtop")
        for widget in self.widgets:
            widget.draw(screen)


# --- Main menu ---

class MainMenu(Screen):
    title = "Football Board Game"

    def __init__(self, app):
        super().__init__(app)
        self.message = ""
        self.error, self.notes = None, []
        w, h, gap = 280, 34, 5
        x, y = (WIDTH - w) // 2, 84

        def row(i):
            return (x, y + i * (h + gap), w, h)

        self.widgets = [
            ui.Button(row(0), "Quick play", lambda: app.push(QuickPlayScreen(app))),
            ui.Button(row(1), "Campaign", lambda: app.push(CampaignScreen(app))),
            ui.Button(row(2), "Replays", lambda: app.push(ReplayListScreen(app))),
            ui.Button(row(3), "Settings", lambda: app.push(MatchScreen(app))),
            ui.Button(row(4), "Pitch and rules", lambda: app.push(RulesScreen(app))),
            ui.Button(row(5), "Actions", lambda: app.push(ActionsScreen(app))),
            ui.Button(row(6), "Save to config.py", self.save,
                      enabled=lambda: self.error is None and settings.has_unsaved_changes()),
            Confirm(row(7), "Reload from config.py", "Click again to reload", self.revert,
                    enabled=settings.has_unsaved_changes),
            ui.Button(row(8), "Quit", app.quit),
            dark_mode_button((WIDTH - 170, 20, 150, 34)),
            fullscreen_button(app, (WIDTH - 170, 60, 150, 34)),
        ]

    def back(self):
        pass   # Esc on the main menu does nothing

    def save(self):
        try:
            names = settings.save_to_config()
        except Exception as exc:   # never lose the edits because a save went wrong
            self.message = f"Couldn't save: {exc}"
            return
        self.message = (f"Saved {len(names)} setting{'s' if len(names) != 1 else ''} to config.py "
                        f"(the old file is config.py.bak)")

    def revert(self):
        settings.revert()
        self.message = "Reloaded config.py (unsaved changes thrown away)"

    def update(self):
        self.error, self.notes = check_config()

    def draw(self, screen):
        super().draw(screen)
        area = pygame.Rect(40, 450, WIDTH - 80, HEIGHT - 460)
        if self.error:
            ui.wrapped(screen, "Can't play yet: " + self.error, area, colour=ui.ERROR_COLOUR)
            return
        lines = []
        if settings.has_unsaved_changes():
            lines.append("You have unsaved changes: they apply to matches until you quit.")
        if self.message:
            lines.append(self.message)
        lines += self.notes
        ui.wrapped(screen, "\n".join(lines), area, colour=ui.FAINT_TEXT_COLOUR)


# --- Quick play ---

class ShirtLabel:
    """A row's label, on the left of its rect."""

    def __init__(self, rect, label):
        self.rect = pygame.Rect(rect)
        self.label = label

    def handle(self, event):
        return False

    def draw(self, screen):
        ui.text(screen, self.label, (self.rect.left, self.rect.centery), anchor="midleft")


class ShirtPreview:
    """A team's shirt on show: its picture (facing the team's way, at a whole
    scale so the pixels stay sharp) and its name. Not clickable."""

    def __init__(self, rect, team):
        self.rect = pygame.Rect(rect)
        self.team = team

    def handle(self, event):
        return False

    def draw(self, screen):
        ui.gfx.rect(screen, config.INPUT_COLOUR, self.rect, border_radius=4)
        shirts = sprites.shirt_names()
        if not shirts:
            ui.text(screen, "No shirts in assets/players/shirts", self.rect.center, size=14,
                    colour=ui.FAINT_TEXT_COLOUR, anchor="center")
            return
        name = render_module.shirt_name(self.team)
        box = ui.px_rect(self.rect.inflate(-6, -6))
        picture = sprites.player(name, None, factor=1)
        scale = max(1, box.height // picture.image.get_height())
        picture = sprites.player(name, config.TEAM_FACING[self.team], factor=scale)
        width, height = picture.image.get_size()
        left = box.left + 4
        top = box.centery - height // 2
        picture.draw(screen, (left + picture.pivot[0], top + picture.pivot[1]))
        text_left = ui.from_px((left + width + 8, 0))[0]
        ui.text(screen, fit(name, self.rect.right - 8 - text_left, 18), (text_left, self.rect.centery),
                size=18, anchor="midleft")


class QuickPlayScreen(Screen):
    """A one-off match with the current settings: Play, who plays each team,
    each team's shirt, and the formation (each player's starting tile and
    actions)."""
    title = "Quick play"

    def __init__(self, app):
        super().__init__(app)
        self.error, self.notes = None, []
        w, h, gap = 280, 40, 8
        x, y = (WIDTH - w) // 2, 100

        def row(i):
            return (x, y + i * (h + gap), w, h)

        def controller(team, i):
            return ui.Choice(((WIDTH - 520) // 2, y + i * (h + gap), 520, 36),
                             f"{config.TEAM_NAMES[team]} played by",
                             [("human", "Human"), ("ai", "Computer")],
                             lambda: config.CONTROLLERS[team],
                             lambda v: self.set_controller(team, v))

        def shirt(team, top):
            left = (WIDTH - 520) // 2
            more = lambda: len(sprites.shirt_names()) > 1
            return [
                ShirtLabel((left, top, 180, 46), f"{config.TEAM_NAMES[team]} shirt"),
                ui.Button((left + 190, top + 3, 40, 40), "<", lambda: self.next_shirt(team, -1), enabled=more),
                ShirtPreview((left + 236, top, 238, 46), team),
                ui.Button((left + 480, top + 3, 40, 40), ">", lambda: self.next_shirt(team, 1), enabled=more),
            ]

        self.widgets = [
            ui.Button(row(0), "Play", self.play, enabled=lambda: self.error is None),
            ui.Button(row(1), "Formation", lambda: app.push(FormationScreen(app))),
            controller(config.HOME, 3),
            controller(config.AWAY, 4),
            *shirt(config.HOME, 344),
            *shirt(config.AWAY, 396),
            ui.Button((x, 460, w, h), "Back", self.back),
        ]

    def set_controller(self, team, value):
        config.CONTROLLERS[team] = value
        settings.changed()

    def next_shirt(self, team, step):
        """The next (step 1) or previous (-1) shirt in assets/players/shirts for a team."""
        shirts = sprites.shirt_names()
        if not shirts:
            return
        current = render_module.shirt_name(team)
        index = shirts.index(current) if current in shirts else 0
        config.TEAM_SHIRTS[team] = shirts[(index + step) % len(shirts)]
        settings.changed()

    def play(self):
        self.app.push(GameScreen(self.app))

    def update(self):
        self.error, self.notes = check_config()

    def draw(self, screen):
        super().draw(screen)
        if self.error:
            ui.wrapped(screen, "Can't play yet: " + self.error,
                       pygame.Rect(40, 510, WIDTH - 80, HEIGHT - 515), colour=ui.ERROR_COLOUR)


# --- Campaign ---

class CampaignScreen(Screen):
    """The campaign: climb the rankings with your team (config's Home team).
    Challenge opens the rankings table, Team edits your players (the
    Formation screen with just the Home side), Exit goes back."""
    title = "Campaign"

    def __init__(self, app):
        super().__init__(app)
        w, h, gap = 280, 40, 8
        x, y = (WIDTH - w) // 2, 120

        def row(i):
            return (x, y + i * (h + gap), w, h)

        self.widgets = [
            ui.Button(row(0), "Challenge", lambda: app.push(RankingsScreen(app))),
            ui.Button(row(1), "Team", lambda: app.push(FormationScreen(app, teams=(config.HOME,)))),
            ui.Button(row(3), "Exit", self.back),
        ]

    def draw(self, screen):
        super().draw(screen)
        board = ladder(self.app)
        if board.at_top():
            line = f"You're #1 with {board.rating} points!"
        else:
            line = f"You're #{board.place()} of {board.size + 1} with {board.rating} points."
        ui.text(screen, line, (WIDTH // 2, 76), size=16, colour=ui.FAINT_TEXT_COLOUR, anchor="midtop")


# --- Settings ---

class MatchScreen(Screen):
    title = "Settings"

    def __init__(self, app):
        super().__init__(app)
        x, w, h = 140, 520, 36
        rows = iter(range(84, 600, 42))

        def controller(team):
            return ui.Choice((x, next(rows), w, h), f"{config.TEAM_NAMES[team]} played by",
                             [("human", "Human"), ("ai", "Computer")],
                             lambda: config.CONTROLLERS[team],
                             lambda v: config.CONTROLLERS.__setitem__(team, v))

        def setter(name):
            def set_value(value):
                setattr(config, name, value)
                settings.changed()
            return set_value

        def seconds(v):
            return f"{v:g} s"

        def actions_per_turn(team):
            def set_value(v):
                config.ACTIONS_PER_TURN[team] = v
                settings.changed()
            return ui.Stepper((x, next(rows), w, h), f"{config.TEAM_NAMES[team]} actions per turn",
                              lambda: config.ACTIONS_PER_TURN[team], set_value, 1, 0, 9)

        self.widgets = [
            controller(config.HOME),
            controller(config.AWAY),
            actions_per_turn(config.HOME),
            actions_per_turn(config.AWAY),
            ui.Stepper((x, next(rows), w, h), "Action slots per player", lambda: config.ACTION_SLOTS,
                       settings.set_action_slots, 1, 0, 12),
            ui.Stepper((x, next(rows), w, h), "Turns per team", lambda: config.TURNS_PER_TEAM,
                       setter("TURNS_PER_TEAM"), 1, 0, 99,
                       lambda v: "No limit" if v == 0 else str(v)),
            ui.Choice((x, next(rows), w, h), "Computer player",
                      [("planner", "Planner"), ("mcts", "MCTS")],
                      lambda: config.AI_ENGINE, setter("AI_ENGINE")),
            ui.Stepper((x, next(rows), w, h), "Planner thinking time per turn",
                       lambda: config.AI_PLAN_SECONDS, setter("AI_PLAN_SECONDS"), 0.5, 0.5, 30.0,
                       seconds, enabled=lambda: config.AI_ENGINE == "planner"),
            ui.Stepper((x, next(rows), w, h), "MCTS thinking time per move",
                       lambda: config.AI_THINK_SECONDS, setter("AI_THINK_SECONDS"), 0.2, 0.2, 10.0,
                       seconds, enabled=lambda: config.AI_ENGINE == "mcts"),
            ui.Stepper((x, next(rows), w, h), "Pause to show each computer move",
                       lambda: config.AI_MOVE_DELAY, setter("AI_MOVE_DELAY"), 0.1, 0.0, 3.0, seconds),
            ui.Choice((x, next(rows), w, h), "Pitch grid", [(True, "Show"), (False, "Hide")],
                      lambda: config.SHOW_GRID, setter("SHOW_GRID")),
            ui.Button(BACK_RECT, "Back", self.back),
        ]


# --- Pitch and rules ---

class RulesScreen(Screen):
    title = "Pitch and rules"
    MAX_SHOT_DISTANCE = 5

    def __init__(self, app):
        super().__init__(app)
        self.build()

    def build(self):
        h = 32
        left_x, left_w = 30, 350
        right_x, right_w = 430, 340

        def chance_stepper(rect, label, table, key):
            def set_value(v):
                table[key] = v
                settings.changed()
            return ui.Stepper(rect, label, lambda: table[key], set_value, 0.05, 0.0, 1.0, percent)

        def intercept_setter(v):
            config.INTERCEPT_CHANCE = v
            settings.changed()

        def miss_setter(v):
            config.LOFTED_MISS_CHANCE = v
            settings.changed()

        widgets = [
            ui.Stepper((left_x, 92, left_w, h), "Pitch width (tiles)", lambda: config.BOARD_COLS,
                       lambda v: settings.resize_pitch(v, config.BOARD_ROWS), 2, 7, 25,
                       enabled=pitch_unlocked),
            ui.Stepper((left_x, 126, left_w, h), "Pitch height (tiles)", lambda: config.BOARD_ROWS,
                       lambda v: settings.resize_pitch(config.BOARD_COLS, v), 2, 5, 17,
                       enabled=pitch_unlocked),
            ui.Stepper((left_x, 160, left_w, h), "Keeper's box radius", lambda: config.KEEPER_BOX_RADIUS,
                       self.set_box_radius, 1, 0, 4),
            chance_stepper((left_x, 200, left_w, h), "Tackle from the front", config.TACKLE_CHANCE, "front"),
            chance_stepper((left_x, 234, left_w, h), "Tackle from behind", config.TACKLE_CHANCE, "behind"),

            ui.Stepper((left_x, 290, left_w, h), "Interception, per tile passed",
                       lambda: config.INTERCEPT_CHANCE, intercept_setter, 0.05, 0.0, 1.0, percent),
            ui.Stepper((left_x, 324, left_w, h), "Lofted ball misses target",
                       lambda: config.LOFTED_MISS_CHANCE, miss_setter, 0.05, 0.0, 1.0, percent),
            ui.Stepper((right_x, 128, right_w, h), "Starting a turn with the ball",
                       lambda: config.START_POSSESSION_ACTIONS,
                       self.count_setter("START_POSSESSION_ACTIONS"), 1, 0, 5),
            ui.Stepper((right_x, 164, right_w, h), "Winning the ball with a tackle",
                       lambda: config.TACKLE_POSSESSION_ACTIONS,
                       self.count_setter("TACKLE_POSSESSION_ACTIONS"), 1, 0, 5),
            ui.Stepper((right_x, 200, right_w, h), "Receiving a pass or loose ball",
                       lambda: config.RECEIVE_POSSESSION_ACTIONS,
                       self.count_setter("RECEIVE_POSSESSION_ACTIONS"), 1, 0, 5),
        ]
        y = 400
        for distance in sorted(config.KEEPER_SAVE_CHANCE):
            label = "On the goal tile" if distance == 0 else f"{distance} tile{'s' if distance > 1 else ''} out"
            widgets.append(chance_stepper((left_x, y, left_w, h), label, config.KEEPER_SAVE_CHANCE, distance))
            y += 34

        y = 278
        for distance in sorted(config.SHOT_CHANCE):
            label = f"From {distance} tile{'s' if distance > 1 else ''}"
            widgets.append(chance_stepper((right_x, y, right_w, h), label, config.SHOT_CHANCE, distance))
            y += 36
        widgets += [
            ui.Button((right_x, y + 6, 165, h), "Add distance", self.add_distance,
                      enabled=lambda: len(config.SHOT_CHANCE) < self.MAX_SHOT_DISTANCE),
            ui.Button((right_x + 175, y + 6, 165, h), "Remove furthest", self.remove_distance,
                      enabled=lambda: len(config.SHOT_CHANCE) > 1),
            ui.Choice((right_x, 508, right_w, h), "Shifted rows",
                      [("top", "Top row"), ("second", "Second row")],
                      lambda: config.SHIFTED_ROWS, settings.set_shifted_rows, option_width=100,
                      enabled=pitch_unlocked),
            ui.Button((WIDTH - 140, HEIGHT - 50, 120, 40), "Back", self.back),
        ]
        self.widgets = widgets


    @staticmethod
    def count_setter(name):
        def set_value(count):
            setattr(config, name, count)
            settings.changed()
        return set_value

    def set_box_radius(self, radius):
        """Change the box, keeping one keeper-save chance per distance inside it."""
        table = config.KEEPER_SAVE_CHANCE
        for distance in list(table):
            if distance > radius:
                del table[distance]
        for distance in range(radius + 1):
            if distance not in table:
                previous = table.get(distance - 1, 0.2)
                table[distance] = round(round(previous / 2 / 0.05) * 0.05, 2)
        config.KEEPER_SAVE_CHANCE = dict(sorted(table.items()))
        config.KEEPER_BOX_RADIUS = radius
        settings.changed()
        self.build()

    def add_distance(self):
        table = config.SHOT_CHANCE
        furthest = max(table)
        table[furthest + 1] = round(round(table[furthest] / 2 / 0.05) * 0.05, 2)
        settings.changed()
        self.build()

    def remove_distance(self):
        del config.SHOT_CHANCE[max(config.SHOT_CHANCE)]
        settings.changed()
        self.build()

    def draw(self, screen):
        super().draw(screen)
        ui.text(screen, "Keeper save chance (shots on target)", (30, 376), bold=True)
        ui.text(screen, "Extra actions for a first possession", (430, 100), bold=True)
        ui.text(screen, "Shot on target, by distance from goal", (430, 250), bold=True)
        if pitch_unlocked():
            hint = ("Changing the pitch size stretches the starting positions to fit: "
                    "check them on the Formation page.")
        else:
            hint = "Pitch size and shifted rows are set by the pitch art (USE_SPRITES in config.py)."
        ui.text(screen, hint, (WIDTH // 2, 62), size=15, colour=ui.FAINT_TEXT_COLOUR, anchor="midtop")


def pitch_unlocked():
    """The pitch size and shifted rows can be changed: not while the pitch is
    drawn with art made for one size (config.USE_SPRITES)."""
    return not getattr(config, "USE_SPRITES", False)


# --- Formation ---

class FormationScreen(Screen):
    """Drag players (and the ball) to set where they start. Click a player to
    open their panel on the right: their settings, base actions and slots.
    Hovering an action shows on the pitch where it can take the player and
    the ball from where they stand. Click a slot to pick an action for it.
    The panel is on the left, with the pitch shrunk to fit beside it. A
    player (or the ball) only moves if it's actually dragged. Pressing on a
    player only selects them when the mouse is let go, so the pitch doesn't
    move under a drag that starts with the panel closed."""

    PANEL_W = 280
    PITCH_WITH_PANEL = pygame.Rect(296, 28, 496, 512)
    PITCH_ALONE = pygame.Rect(10, 28, 780, 512)
    DRAG_DISTANCE = 6           # pixels the mouse must move before it's a drag
    ROW_H = 24                  # base action rows
    SLOT_TOP, SLOT_BOTTOM = 230, 414
    PRESET_TOP, PRESET_BOTTOM, PRESET_ROW = 118, 476, 52
    PRESET_BUTTONS = [("rename", "Rename", 54), ("overwrite", "Overwrite", 66), ("delete", "Delete", 50)]
    LIST_TOP, LIST_BOTTOM, LIST_ROW = 174, 444, 28
    FILTER_SIZE = 12

    def __init__(self, app, teams=None):
        super().__init__(app)
        # Which teams are shown and edited: both, or just Home for the campaign's Team
        # screen (then the other team, the ball and kick-off spot are left alone,
        # and players have to start in their own half)
        self.teams = tuple(teams) if teams else (config.HOME, config.AWAY)
        self.selected = None        # (team, entry)
        self.dragging = None        # "player" or "ball"
        self.drag_from = None
        self.drag_who = None        # (team, entry) of the player being dragged
        self.mouse = (0, 0)
        self.press_at = (0, 0)      # where the mouse went down on the pitch
        self.placing_ball = False
        self.picking = None         # slot index being chosen for, or None
        self.presets_open = False   # the panel shows the presets list
        self.armed = (None, None, 0.0)  # (preset, "delete"/"overwrite", until) awaiting a second click
        self.slot_drag = None       # {"index", "start"} while pressing on a filled slot
        self.filter = []            # tags the picker's actions must all have
        self.note = ""
        self.list = ScrollList((0, self.LIST_TOP, self.PANEL_W, self.LIST_BOTTOM - self.LIST_TOP),
                               self.LIST_ROW, lambda: len(self.shown()))
        self.preset_list = ScrollList((0, self.PRESET_TOP, self.PANEL_W, self.PRESET_BOTTOM - self.PRESET_TOP),
                                      self.PRESET_ROW, lambda: len(config.ACTION_PRESETS))
        self.build()

    @property
    def panel(self):
        return pygame.Rect(8, 28, self.PANEL_W, 512)

    # Widgets: the team-wide bar along the bottom, then the panel's

    def build(self):
        w, h, y = 150, 40, HEIGHT - 52

        def col(i):
            return 12 + i * (w + 8)

        if self.both_teams():
            widgets = [
                ui.Button((col(0), y, w, h), "Add Home player", lambda: self.add(config.HOME)),
                ui.Button((col(1), y, w, h), "Add Away player", lambda: self.add(config.AWAY)),
                ui.Button((col(2), y, w, h), "Mirror Home to Away", self.mirror_formation),
                ui.Toggle((col(3), y, w, h), "Place ball", lambda: self.placing_ball,
                          lambda v: setattr(self, "placing_ball", v)),
                ui.Button((col(4), y, WIDTH - 12 - col(4), h), "Back", self.leave),
            ]
        else:
            team = self.teams[0]
            widgets = [
                ui.Button((col(0), y, w, h), "Add player", lambda: self.add(team)),
                ui.Button((col(4), y, WIDTH - 12 - col(4), h), "Back", self.leave),
            ]
        if self.selected is not None:
            if self.picking is not None:
                widgets += self.picker_widgets()
            elif self.presets_open:
                widgets += self.presets_widgets()
            else:
                widgets += self.panel_widgets()
        self.widgets = widgets
        # The panel's lists follow the panel to its side
        for scroll in (self.list, self.preset_list):
            scroll.rect.left = self.panel.left
            scroll.bar.right = self.panel.right

    def panel_widgets(self):
        x, w = self.panel.left, self.panel.width
        other = config.TEAM_NAMES[config.AWAY if self.team == config.HOME else config.HOME]
        copy_label = "Copy to keepers" if self.keeper() else "Copy to teammates"
        widgets = [
            ui.Button((self.panel.right - 28, self.panel.top, 28, 24), "x", self.close, size=14),
            ui.TextBox((self.panel.right - 92, self.panel.top, 56, 24),
                       lambda: str(self.entry.get("number", "")), self.set_number),
            ui.Toggle((x, 56, 92, 26), "Goalkeeper", lambda: self.keeper(), self.set_keeper, size=14),
            ui.Button((x, 418, (w - 6) // 2, 24), "Presets", self.open_presets, size=14),
            ui.Button((x + (w + 6) // 2, 418, (w - 6) // 2, 24), "Save as preset", self.ask_preset_name,
                      size=14),
        ]
        if self.both_teams():
            widgets += [
                ui.Choice((x + 98, 56, w - 98, 26), "",
                          [(None, "Team way"), (RIGHT, "Right"), (LEFT, "Left")],
                          lambda: self.entry.get("facing"), self.set_facing, option_width=58),
                ui.Button((x, 450, (w - 6) // 2, 26), copy_label, self.copy, size=14),
                ui.Button((x + (w + 6) // 2, 450, (w - 6) // 2, 26), f"Mirror to {other}",
                          self.mirror, size=14),
                Confirm((x, 512, w, 26), "Remove player", "Click again to remove", self.remove),
            ]
        else:
            # The campaign's Team screen: players face the team's way, and the
            # squad can grow but not shrink
            widgets.append(ui.Button((x, 450, w, 26), copy_label, self.copy, size=14))
        return widgets

    def presets_widgets(self):
        return [ui.Button((self.panel.left, 86, 70, 24), "< Back", self.close_presets, size=14)]

    def picker_widgets(self):
        x, w = self.panel.left, self.panel.width
        filled = self.picking < len(self.slots())
        return [
            ui.Button((x, 86, 70, 24), "< Back", self.close_picker, size=14),
            ui.Button((x + w - 90, 86, 90, 24), "Clear filter", self.clear_filter, size=13,
                      enabled=lambda: bool(self.filter)),
            ui.Button((x, 450, (w - 6) // 2, 26), "Random", self.random_action, size=14,
                      enabled=lambda: bool(self.random_choices())),
            ui.Button((x + (w + 6) // 2, 450, (w - 6) // 2, 26), "Empty this slot", self.empty_slot,
                      size=14, enabled=lambda: filled),
        ]

    # Who's selected

    def both_teams(self):
        return len(self.teams) > 1

    def own_half_only(self):
        """Players can't be put on or past the halfway line (the Team screen)."""
        return not self.both_teams()

    def allowed_tile(self, team, coord):
        return not self.own_half_only() or settings.in_own_half(team, coord)

    def past_halfway(self):
        """Shown players who start on or past the halfway line (from before the rule)."""
        if not self.own_half_only():
            return []
        return [(t, e) for t, e in settings.all_entries()
                if t in self.teams and not settings.in_own_half(t, tuple(e["position"]))]

    def own_player_at(self, coord):
        """(team, entry) of a shown team's player starting on coord, or None."""
        found = settings.player_at(coord)
        return found if found is not None and found[0] in self.teams else None

    @property
    def team(self):
        return self.selected[0]

    @property
    def entry(self):
        return self.selected[1]

    def keeper(self):
        return self.entry.get("role") == "goalkeeper"

    def slots(self):
        return settings.slots(self.entry)

    def base(self):
        from board import base_actions
        return base_actions(self.entry)

    def facing(self):
        return self.entry.get("facing", config.TEAM_FACING[self.team])

    def select(self, found):
        changed = found is None or self.selected is None or found[1] is not self.selected[1]
        self.selected = found
        if changed:
            self.picking, self.presets_open, self.note = None, False, ""
        self.build()

    def close(self):
        self.select(None)

    def leave(self):
        self.app.pop()

    def back(self):
        """Esc: out of the picker or presets, then close the panel, then leave."""
        if self.picking is not None:
            self.close_picker()
        elif self.presets_open:
            self.close_presets()
        elif self.selected is not None:
            self.close()
        else:
            self.leave()

    # Team-wide edits

    def add(self, team):
        entry = settings.add_player(team, own_half=self.own_half_only())
        if entry is not None:
            self.select((team, entry))

    def mirror_formation(self):
        settings.mirror_home_to_away()
        if self.selected is not None and not any(e is self.entry for _, e in settings.all_entries()):
            self.close()

    # The selected player's edits

    def set_keeper(self, keeper):
        settings.set_keeper(self.team, self.entry, keeper)
        self.build()

    def set_number(self, text):
        """From the number box: 1-99; a teammate with that number swaps with them."""
        try:
            number = int(text.strip().lstrip("#"))
            if not 1 <= number <= 99:
                raise ValueError
        except ValueError:
            self.note = "Shirt numbers go from 1 to 99"
            return
        swapped = next((e for e in config.INITIAL_SETUP[self.team]
                        if e is not self.entry and e.get("number") == number), None)
        old = self.entry.get("number")
        settings.set_number(self.team, self.entry, number)
        self.note = (f"Now #{number}; their teammate took #{old}" if swapped is not None and old
                     else f"Now #{number}")

    def set_facing(self, facing):
        if facing is None:
            self.entry.pop("facing", None)
        else:
            self.entry["facing"] = facing
        settings.changed()

    def remove(self):
        settings.remove_player(self.entry)
        self.close()

    def copy(self):
        settings.copy_slots_to_teammates(self.team, self.entry)
        self.note = "Copied to " + ("the other keepers" if self.keeper() else "the outfield teammates")

    def mirror(self):
        match = settings.mirror_slots(self.team, self.entry)
        if match is None:
            self.note = "No matching player on the other team"
        else:
            team, entry = match
            self.note = f"Copied to the {config.TEAM_NAMES[team]} player at {tuple(entry['position'])}"

    # Presets

    def open_presets(self):
        self.presets_open = True
        self.preset_list.scroll_to(0)
        self.build()

    def close_presets(self):
        self.presets_open = False
        self.build()

    def ask_preset_name(self):
        def save(name):
            error = settings.save_preset(name, self.entry)
            self.note = error or f"Saved their actions as the {name.strip()!r} preset"
        self.app.push(NoteScreen(self.app, "Name for a preset of this player's actions", "", save, self))

    def give_preset(self, name):
        left_out = settings.apply_preset(self.entry, name)
        self.note = f"Gave them the {name!r} preset"
        if left_out:
            self.note += f" (left out: {', '.join(left_out)})"
        self.close_presets()

    def rename_preset(self, name):
        def rename(new):
            error = settings.rename_preset(name, new)
            self.note = error or f"Renamed {name!r} to {new.strip()!r}"
        self.app.push(NoteScreen(self.app, f"New name for the {name!r} preset", name, rename, self))

    def preset_button_rects(self, top):
        """{button: rect} for the small buttons on a preset row starting at top."""
        rects, right = {}, self.preset_list.bar.left - 6
        for key, _, width in reversed(self.PRESET_BUTTONS):
            rects[key] = pygame.Rect(right - width, top + 5, width, 19)
            right -= width + 4
        return rects

    def preset_row_at(self, pos):
        """(preset name, button key or None) under pos, or (None, None)."""
        index = self.preset_list.row_at(pos)
        if index is None:
            return None, None
        name = list(config.ACTION_PRESETS)[index]
        top = self.preset_list.row_top(index)
        for key, rect in self.preset_button_rects(top).items():
            if rect.collidepoint(pos):
                return name, key
        return name, None

    def preset_armed(self, name, key):
        preset, armed_key, until = self.armed
        return preset == name and armed_key == key and time.perf_counter() < until

    def handle_presets(self, event):
        if event.type == pygame.MOUSEWHEEL:
            return self.preset_list.rect.collidepoint(ui.mouse_pos()) and self.preset_list.handle(event)
        if self.preset_list.handle(event):
            return True
        if event.type != pygame.MOUSEBUTTONDOWN or event.button != 1:
            return False
        name, key = self.preset_row_at(event.pos)
        if name is None:
            return False
        if key is None:
            self.give_preset(name)
        elif key == "rename":
            self.rename_preset(name)
        elif not self.preset_armed(name, key):
            self.armed = (name, key, time.perf_counter() + 3.0)     # click again to confirm
        elif key == "delete":
            settings.delete_preset(name)
            self.armed = (None, None, 0.0)
            self.note = f"Deleted the {name!r} preset"
            self.preset_list.scroll_to(self.preset_list.scroll)
        else:
            settings.overwrite_preset(name, self.entry)
            self.armed = (None, None, 0.0)
            self.note = f"The {name!r} preset now has this player's actions"
        return True

    # Slots and the picker

    def open_picker(self, index):
        self.picking = min(index, len(self.slots()))
        self.list.scroll_to(0)
        self.build()

    def close_picker(self):
        self.picking = None
        self.build()

    def random_choices(self):
        """What Random picks from: the listed actions (so the tag filter
        narrows it) that aren't in the player's slots already, leaving out
        goalkeeper-only actions for outfield players."""
        slots = self.slots()
        return [name for name in self.shown() if name not in slots
                and (self.keeper() or "goalkeeper" not in config.ACTIONS[name].get("requires", []))]

    def random_action(self):
        """Put a random action (from random_choices) in the slot being picked for."""
        choices = self.random_choices()
        if not choices:
            self.note = "No other actions to pick from" + (" with those tags" if self.filter else "")
            return
        name = random.choice(choices)
        self.choose(name)
        self.note = f"Random pick: {name}" + (f" (from {', '.join(self.filter)})" if self.filter else "")

    def choose(self, name):
        names = list(self.slots())
        index = self.picking
        if name in names:                       # in another slot: move it here
            old = names.index(name)
            names.pop(old)
            index = min(index, len(names))
            names.insert(index, name)
        elif index < len(names):
            names[index] = name                 # replace
        else:
            names.append(name)
        settings.set_slots(self.entry, names)
        self.note = ""
        self.close_picker()

    def empty_slot(self):
        names = list(self.slots())
        if self.picking < len(names):
            self.note = f"Took {names.pop(self.picking)} out"
            settings.set_slots(self.entry, names)
        self.close_picker()

    def choices(self):
        return [name for name in config.ACTIONS if name not in self.base()]

    def shown(self):
        return [name for name in self.choices()
                if all(tag in actions_module.action_tags(name) for tag in self.filter)]

    def toggle_filter(self, tag):
        if tag in self.filter:
            self.filter.remove(tag)
        else:
            self.filter.append(tag)
        self.list.scroll_to(0)

    def clear_filter(self):
        self.filter = []
        self.list.scroll_to(0)

    # Panel layout

    def base_rect(self, i):
        return pygame.Rect(self.panel.left, 110 + i * self.ROW_H, self.panel.width, self.ROW_H - 3)

    def slot_height(self):
        count = max(1, config.ACTION_SLOTS)
        return max(16, min(26, (self.SLOT_BOTTOM - self.SLOT_TOP) // count))

    def slot_rect(self, i):
        h = self.slot_height()
        return pygame.Rect(self.panel.left, self.SLOT_TOP + i * h, self.panel.width, h - 3)

    def slot_at(self, pos):
        for i in range(config.ACTION_SLOTS):
            if self.slot_rect(i).inflate(0, 3).collidepoint(pos):
                return i
        return None

    def filter_rects(self):
        """[(tag, rect)] for the picker's tag filter: two rows of four."""
        w, gap = (self.panel.width - 3 * 6) // 4, 6
        return [(tag, pygame.Rect(self.panel.left + (i % 4) * (w + gap), 118 + (i // 4) * 26, w, 22))
                for i, tag in enumerate(actions_module.TAGS)]

    def row_rects(self):
        """{name: rect} for the picker's listed actions in view."""
        rects = {}
        width = self.list.bar.left - 4 - self.panel.left
        for i, name in enumerate(self.shown()):
            top = self.list.row_top(i)
            if top + self.LIST_ROW > self.LIST_TOP and top < self.LIST_BOTTOM:
                rects[name] = pygame.Rect(self.panel.left, top, width, self.LIST_ROW - 3)
        return rects

    def row_at(self, pos):
        index = self.list.row_at(pos)
        if index is None:
            return None
        name = self.shown()[index]
        rect = self.row_rects().get(name)
        return name if rect is not None and rect.collidepoint(pos) else None

    def hovered_action(self):
        """The action under the mouse in the panel (to show on the pitch), or None."""
        if self.selected is None:
            return None
        if self.picking is not None:
            return self.row_at(self.mouse)
        for i, name in enumerate(self.base()):
            if self.base_rect(i).collidepoint(self.mouse):
                return name
        index = self.slot_at(self.mouse)
        if index is not None and index < len(self.slots()):
            return self.slots()[index]
        return None

    # Input

    def board(self):
        """The pitch at kick-off, with just the shown teams (and the ball if both are)."""
        board = Board(config.BOARD_COLS, config.BOARD_ROWS)
        if not self.both_teams():
            for tile in board:
                if tile.player is not None and tile.player.team not in self.teams:
                    tile.player = None
        return board

    def pitch_rect(self):
        return self.PITCH_WITH_PANEL if self.selected is not None else self.PITCH_ALONE

    def drag_moved(self):
        """True once the mouse has moved far enough from where the drag began."""
        return self.dragging is not None and \
            math.dist(self.press_at, self.mouse) > self.DRAG_DISTANCE

    def handle(self, event):
        with pitch_area(self.pitch_rect()), render_module.sprite_drawing():
            return self.handle_event(event)

    def handle_event(self, event):
        if event.type == pygame.MOUSEMOTION:
            self.mouse = event.pos
        if super().handle(event):
            return True
        if self.selected is not None and self.handle_panel(event):
            return True
        board = self.board()
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
            self.mouse = event.pos
            if self.selected is not None and self.panel.collidepoint(event.pos):
                return True
            tile = tile_at_pixel(event.pos, board)
            if tile is None:
                return False
            if self.placing_ball:
                config.INITIAL_BALL = tile.coord
                self.placing_ball = False
                settings.changed()
                return True
            self.press_at = event.pos
            found = self.own_player_at(tile.coord)
            if found is not None:
                if self.selected is not None:
                    self.select(found)          # the panel's open: the pitch stays put
                # (otherwise they're selected when the mouse is let go: see below)
                self.dragging, self.drag_from, self.drag_who = "player", tile.coord, found
            elif tile.coord == config.INITIAL_BALL and self.both_teams():
                self.dragging, self.drag_from = "ball", tile.coord
            else:
                self.close()
            return True
        elif event.type == pygame.MOUSEBUTTONUP and event.button == 1 and self.dragging:
            tile = tile_at_pixel(event.pos, board)
            if self.selected is not None and self.panel.collidepoint(event.pos):
                tile = None                 # dropped on the panel: stays where it was
            if math.dist(self.press_at, event.pos) <= self.DRAG_DISTANCE:
                tile = None                 # a click, not a drag (the pitch may have shifted)
            if self.dragging == "player":
                self.select(self.drag_who)  # a click or a drop: their panel opens (now the pitch can move)
            if tile is not None and tile.coord != self.drag_from:
                hidden_there = settings.player_at(tile.coord) is not None and \
                    self.own_player_at(tile.coord) is None
                if self.dragging == "ball":
                    config.INITIAL_BALL = tile.coord
                    settings.changed()
                elif hidden_there:          # a player of a team not shown here starts there
                    self.note = "That tile is taken: an opponent starts there"
                elif not self.allowed_tile(self.drag_who[0], tile.coord):
                    self.note = "Players have to start in your own half, short of the halfway line"
                else:
                    other = settings.player_at(tile.coord)
                    if other is not None:   # swap places
                        other[1]["position"] = self.drag_from
                    self.drag_who[1]["position"] = tile.coord
                    settings.changed()
            self.dragging, self.drag_who = None, None
            return True
        return False

    def handle_panel(self, event):
        if self.picking is not None:
            return self.handle_picker(event)
        if self.presets_open:
            return self.handle_presets(event)
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 3:
            index = self.slot_at(event.pos)
            if index is not None and index < len(self.slots()):
                names = list(self.slots())
                self.note = f"Took {names.pop(index)} out"
                settings.set_slots(self.entry, names)
                return True
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
            index = self.slot_at(event.pos)
            if index is not None:
                if index < len(self.slots()):
                    self.slot_drag = {"index": index, "start": event.pos}
                else:
                    self.open_picker(index)
                return True
        if event.type == pygame.MOUSEBUTTONUP and event.button == 1 and self.slot_drag is not None:
            drag, self.slot_drag = self.slot_drag, None
            if math.dist(drag["start"], event.pos) <= 6:
                self.open_picker(drag["index"])         # a click: choose for this slot
                return True
            names = list(self.slots())
            name = names.pop(drag["index"])
            target = self.slot_at(event.pos)
            if target is None:
                self.note = f"Took {name} out"          # dragged off the slots
            else:
                names.insert(min(target, len(names)), name)
            settings.set_slots(self.entry, names)
            return True
        return False

    def handle_picker(self, event):
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
            for tag, rect in self.filter_rects():
                if rect.collidepoint(event.pos):
                    self.toggle_filter(tag)
                    return True
        if event.type == pygame.MOUSEWHEEL:
            return self.list.rect.collidepoint(ui.mouse_pos()) and self.list.handle(event)
        if self.list.handle(event):
            return True
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
            name = self.row_at(event.pos)
            if name is not None:
                self.choose(name)
                return True
        return False

    # Drawing

    def draw(self, screen):
        with pitch_area(self.pitch_rect()), render_module.sprite_drawing():
            self.draw_screen(screen)

    def draw_screen(self, screen):
        screen.fill(config.BACKGROUND_COLOUR)
        renderer = self.app.renderer
        board = self.board()
        moved = self.drag_moved()
        hidden = self.drag_from if self.dragging == "player" and moved else None
        borders = {}
        if self.selected is not None:
            borders[tuple(self.entry["position"])] = (config.SELECTED_COLOUR, config.SELECTED_BORDER_WIDTH)
        ball = None
        if not (self.dragging == "ball" and moved) and self.both_teams():
            ball = tuple(config.INITIAL_BALL)
        shaded = self.out_of_half(board) if self.own_half_only() else ()
        renderer.draw_board(board, borders, hidden=hidden, ball=ball,
                            shaded=shaded, shade=config.OUT_OF_HALF_SHADE)
        hovered = self.hovered_action() if self.dragging is None else None
        off_pitch = False
        if hovered is not None:
            shape = action_shape(hovered, tuple(self.entry["position"]), self.facing(), self.team, board)
            renderer.draw_action_shape(shape, self.team)
            action = config.ACTIONS.get(hovered, {})
            off_pitch = (("self" in action or isinstance(action.get("ball"), (list, tuple)))
                         and not shape["players"] and not shape["balls"])
        # What's being dragged follows the mouse
        if self.dragging == "player" and moved:
            team, entry = self.drag_who
            renderer.draw_player_at(self.mouse, team, entry.get("role") == "goalkeeper",
                                    entry.get("facing", config.TEAM_FACING[team]), entry.get("look"))
        elif self.dragging == "ball" and moved:
            renderer.draw_ball_at(self.mouse)

        counts = "    ".join(f"{config.TEAM_NAMES[t]}: {len(e)}" for t, e in config.INITIAL_SETUP.items()
                               if t in self.teams)
        ui.text(screen, "Formation" if self.both_teams() else "Team", (10, 4), bold=True)
        ui.text(screen, counts, (WIDTH - 10, 4), anchor="topright", size=15)
        if self.placing_ball:
            hint = "Click a tile to put the ball there"
        elif hovered is not None:
            hint = f"{hovered}: " + ("every destination is off the pitch from here" if off_pitch
                                     else describe_shape(hovered))
        elif self.note:
            hint = self.note
        elif self.selected is not None and self.presets_open:
            hint = "Click a preset to give it to this player"
        elif self.selected is not None:
            hint = "Hover over an action to see where it goes; click a slot to choose its action"
        elif self.both_teams():
            hint = "Drag players or the ball; click a player to see and edit their actions"
        elif self.past_halfway():
            count = len(self.past_halfway())
            hint = (f"{count} player{'s start' if count > 1 else ' starts'} on or past the halfway "
                    "line: drag them back into your half")
        else:
            hint = "Drag your players to where they start in your half; click one to edit their actions"
        ui.text(screen, fit(hint, WIDTH - 260, 14), (WIDTH // 2 - 20, 6), size=14,
                colour=ui.FAINT_TEXT_COLOUR, anchor="midtop")
        if self.selected is not None:
            self.draw_panel(screen)
        for widget in self.widgets:
            widget.draw(screen)

    def out_of_half(self, board):
        """The tiles players can't start on (on or past the halfway line): shaded."""
        team = self.teams[0]
        return [tile.coord for tile in board if not settings.in_own_half(team, tile.coord)]

    def draw_panel(self, screen):
        x = self.panel.left
        back = self.panel.inflate(12, 8)
        ui.gfx.rect(screen, config.BACKGROUND_COLOUR, back, border_radius=8)
        ui.gfx.rect(screen, config.MID_GREY, back, 1, border_radius=8)
        who = "keeper" if self.keeper() else "player"
        ui.text(screen, f"{config.TEAM_NAMES[self.team]} {who}", (x, self.panel.top + 2), size=16, bold=True)
        if self.picking is None and not self.presets_open:      # beside the number box
            ui.text(screen, "No.", (self.panel.right - 98, self.panel.top + 12), size=14, anchor="midright")
        if self.picking is not None:
            self.draw_picker(screen)
            return
        if self.presets_open:
            self.draw_presets(screen)
            return
        ui.text(screen, "Base actions", (x, 92), size=14, bold=True)
        for i, name in enumerate(self.base()):
            draw_action_row(screen, self.base_rect(i), name, config.BUTTON_DISABLED_COLOUR,
                            config.TEXT_COLOUR)
        slots = self.slots()
        ui.text(screen, f"Slots ({len(slots)} of {config.ACTION_SLOTS})", (x, 212), size=14, bold=True)
        ui.text(screen, "click to choose, drag to reorder", (self.panel.right, 214), size=12,
                colour=ui.FAINT_TEXT_COLOUR, anchor="topright")
        dragging = self.slot_drag["index"] if self.slot_drag and \
            math.dist(self.slot_drag["start"], self.mouse) > 6 else None
        for i in range(config.ACTION_SLOTS):
            rect = self.slot_rect(i)
            if i < len(slots) and i != dragging:
                draw_action_row(screen, rect, slots[i], config.BUTTON_COLOUR, config.BUTTON_TEXT_COLOUR)
            else:
                ui.gfx.rect(screen, config.STRIPE_COLOUR, rect, border_radius=6)
                ui.gfx.rect(screen, config.MID_GREY, rect, 1, border_radius=6)
                if i == len(slots) or (dragging is not None and i == dragging):
                    ui.text(screen, "+ choose an action" if i == len(slots) else "",
                            (rect.left + 10, rect.centery), size=13, colour=ui.FAINT_TEXT_COLOUR,
                            anchor="midleft")
            if dragging is not None and self.slot_at(self.mouse) == i:
                ui.gfx.rect(screen, config.SELECTED_COLOUR, rect, 3, border_radius=6)
        if dragging is not None:
            rect = pygame.Rect(0, 0, self.panel.width - 40, 24)
            rect.center = self.mouse
            draw_action_row(screen, rect, slots[dragging], *ui.colours(active=True))

    def draw_presets(self, screen):
        x = self.panel.left
        ui.text(screen, "Presets", (x + 78, 98), size=15, bold=True, anchor="midleft")
        presets = config.ACTION_PRESETS
        if not presets:
            ui.wrapped(screen, "No presets yet. Fill a player's slots, then use Save as preset.",
                       pygame.Rect(x, self.PRESET_TOP + 4, self.panel.width, 60), size=14,
                       colour=ui.FAINT_TEXT_COLOUR)
        clip = screen.get_clip()
        ui.set_clip(screen, self.preset_list.rect)
        width = self.preset_list.bar.left - 4 - x
        for index, (name, names) in enumerate(presets.items()):
            top = self.preset_list.row_top(index)
            if top + self.PRESET_ROW < self.PRESET_TOP or top > self.PRESET_BOTTOM:
                continue
            row = pygame.Rect(x, top, width, self.PRESET_ROW - 4)
            hovered = row.collidepoint(self.mouse) and self.preset_row_at(self.mouse)[1] is None
            ui.gfx.rect(screen, config.STRIPE_COLOUR, row, border_radius=6)
            if hovered:
                ui.gfx.rect(screen, config.SELECTED_COLOUR, row, 2, border_radius=6)
            buttons = self.preset_button_rects(top)
            room = min(r.left for r in buttons.values()) - x - 14
            ui.text(screen, fit(name, room, 15, True), (x + 8, top + 6), size=15, bold=True)
            listed = ", ".join(names) if names else "(no actions)"
            ui.text(screen, fit(listed, width - 16, 12), (x + 8, top + 28), size=12,
                    colour=ui.FAINT_TEXT_COLOUR)
            for key, label, _ in self.PRESET_BUTTONS:
                armed = self.preset_armed(name, key)
                ui.draw_box(screen, buttons[key], "Sure?" if armed else label,
                            *ui.colours(active=armed), size=11)
        screen.set_clip(clip)
        self.preset_list.draw_bar(screen)
        ui.wrapped(screen, "Click a preset to give it to this player (it replaces their slots).",
                   pygame.Rect(x, 482, self.panel.width, 40), size=12, colour=ui.FAINT_TEXT_COLOUR)

    def draw_picker(self, screen):
        x = self.panel.left
        filled = self.picking < len(self.slots())
        what = f"replacing {self.slots()[self.picking]}" if filled else "empty"
        ui.text(screen, f"Slot {self.picking + 1} ({what})", (x + 78, 98), size=13,
                colour=ui.FAINT_TEXT_COLOUR, anchor="midleft")
        for tag, rect in self.filter_rects():
            on = tag in self.filter
            ui.draw_tag_pill(screen, rect, tag, self.FILTER_SIZE, faded=bool(self.filter) and not on,
                             outline=on)
        clip = screen.get_clip()
        ui.set_clip(screen, self.list.rect)
        slots = self.slots()
        for name, rect in self.row_rects().items():
            elsewhere = name in slots and slots.index(name) != self.picking
            if name in slots and slots.index(name) == self.picking:
                colours = ui.colours(active=True)
            else:
                colours = ui.colours(enabled=not elsewhere)
            draw_action_row(screen, rect, name, *colours, faded=elsewhere)
            if rect.collidepoint(self.mouse):
                ui.gfx.rect(screen, config.SELECTED_COLOUR, rect, 2, border_radius=6)
        screen.set_clip(clip)
        self.list.draw_bar(screen)
        if not self.shown():
            ui.text(screen, "No actions have " + ("that tag" if len(self.filter) == 1 else
                                                  "all of those tags"),
                    (x + 6, self.LIST_TOP + 8), size=14, colour=ui.FAINT_TEXT_COLOUR)
        ui.text(screen, "Greyed out: in another slot (picking it moves it here)",
                (x, 482), size=12, colour=ui.FAINT_TEXT_COLOUR)
        ui.text(screen, "Random picks from the list above (tick tags to narrow it)",
                (x, 498), size=12, colour=ui.FAINT_TEXT_COLOUR)


def action_shape(name, coord, facing, team, board):
    """Where an action can take a player standing on coord, facing `facing`,
    ignoring everyone else: {"from", "players": tiles they can end on,
    "balls": tiles the ball can go to, "end_facing": the way they face after
    (if the action turns them, else None), "turn"}. Tiles off the
    pitch are left out."""
    action = config.ACTIONS.get(name, {})

    def tiles(key):
        found = []
        for offset in settings.offsets_of(action, key):
            dq, dr = offset_for_facing(tuple(offset), facing)
            target = (coord[0] + dq, coord[1] + dr)
            if target in board and target not in found:
                found.append(target)
        return found

    players = tiles("self")
    balls = list(players) if action.get("ball") == "with_player" else tiles("ball")
    if action.get("shove"):
        players = [n for n in neighbours(coord) if n in board]
    if action.get("shoot"):
        balls.append(board.goal_attacked_by(team))
    turn = bool(action.get("turn"))
    return {"from": coord, "players": players, "balls": balls,
            "end_facing": flipped(facing) if turn else None, "turn": turn}


def describe_shape(name):
    """One line on what the highlighted shape of an action means."""
    action = config.ACTIONS.get(name, {})
    parts = []
    if action.get("shove"):
        parts.append("shoves a neighbouring opponent back and takes their tile (outlined)")
    elif "self" in action:
        parts.append("outlined = where the player can end up")
    if action.get("shoot"):
        parts.append("shoots at the circled goal")
    elif action.get("ball") == "with_player":
        parts.append("the ball goes with them")
    elif "ball" in action:
        parts.append(("circled = where the ball can be lofted to" if action.get("lofted")
                      else "circled = where the ball can be passed to"))
    if action.get("turn"):
        parts.append("turns them round")
    requires = action.get("requires", [])
    if "possession" in requires:
        parts.append("needs the ball")
    elif "no_possession" in requires:
        parts.append("only without the ball")
    if "goalkeeper" in requires:
        parts.append("keepers only")
    return "; ".join(parts) or "does nothing visible"


def draw_action_row(screen, rect, name, fill, text_colour, faded=False):
    """An action as a box: its name on the left and its tags on the right."""
    ui.gfx.rect(screen, fill, rect, border_radius=config.BUTTON_RADIUS)
    tags = actions_module.action_tags(name)
    size = 12 if rect.height >= 24 else 10
    pills = ui.tag_pills_width(tags, size)
    name_size = 15 if rect.height >= 22 else 13
    label = fit(name, rect.width - pills - 30, name_size)
    ui.text(screen, label, (rect.left + 10, rect.centery), size=name_size, colour=text_colour,
            anchor="midleft")
    if tags:
        ui.draw_tag_pills(screen, tags, (rect.right - 6, rect.centery), size, anchor="midright",
                          faded=faded)


# --- Actions ---

class ActionsScreen(Screen):
    """List of actions on the left (click tags above it to show only actions
    with all of them), the selected one's settings in the middle, and a grid
    on the right to click where the player and ball go. The grid is the
    pitch itself (same size and shape), with the player in the middle;
    right-click a tile to see the action from there instead."""

    LIST_RECT = pygame.Rect(10, 164, 170, HEIGHT - 174)
    FILTER_TOP, FILTER_W, FILTER_H = 92, 54, 20
    ITEM_HEIGHT, ITEM_GAP = 28, 4
    PITCH_AREA = pygame.Rect(480, 176, 310, 270)    # the pitch is fitted in here
    GRID_GAP = 2
    MAX_GRID_SIZE = 24

    REQUIRE_LABELS = {"possession": "Has the ball", "no_possession": "Without ball",
                      "goalkeeper": "Goalkeeper", "in_own_box": "In own box"}
    EFFECT_LABELS = [("shoot", "Shoot"), ("lofted", "Lofted"), ("shove", "Shove"),
                     ("turn", "Turn"), ("face_movement", "Face move")]
    GIVEN_TO = [("BASE_ACTIONS", "Outfield"), ("KEEPER_BASE_ACTIONS", "Keepers")]

    def __init__(self, app):
        super().__init__(app)
        self.selected = next(iter(config.ACTIONS), None)
        self.layer = "self"     # which offsets a grid click edits: "self" or "ball"
        self.scroll = 0
        self.message = ""
        self.filter = []            # tags a listed action must all have
        self.origin = None          # the tile the player stands on (None: the middle)
        self._pitch = None          # (key, tiles board, hex size, pixel origin)
        self.build()

    # Helpers

    @property
    def action(self):
        return config.ACTIONS.get(self.selected)

    def has_action(self):
        return self.action is not None

    def ball_mode(self):
        if not self.has_action() or "ball" not in self.action:
            return "none"
        return "with_player" if self.action["ball"] == "with_player" else "tile"

    def build(self):
        x, w = 195, 270
        has = self.has_action
        widgets = [
            ui.Button((10, 50, 82, 34), "+ New", self.new_action, size=16),
            ui.Button((98, 50, 82, 34), "Duplicate", self.duplicate, size=16, enabled=has),
            ui.Button(self.filter_rect(len(actions_module.TAGS)), "Clear", self.clear_filter, size=12,
                      enabled=lambda: bool(self.filter)),
            ui.TextBox((x, 50, w, 32), lambda: self.selected or "", self.rename),
        ]
        for i, (key, label) in enumerate(self.REQUIRE_LABELS.items()):
            rect = (x + (i % 2) * 137, 116 + (i // 2) * 34, 133, 30)
            widgets.append(ui.Toggle(rect, label, self.requirement_getter(key),
                                     self.requirement_setter(key), enabled=has))
        for i, (key, label) in enumerate(self.EFFECT_LABELS):
            rect = (x + (i % 3) * 91, 210 + (i // 3) * 34, 87, 30)
            widgets.append(ui.Toggle(rect, label, self.flag_getter(key), self.flag_setter(key),
                                     enabled=has))
        widgets.append(ui.Choice((x, 304, w, 30), "",
                                 [("none", "None"), ("tile", "To a tile"), ("with_player", "With player")],
                                 self.ball_mode, self.set_ball_mode, option_width=87, enabled=has))
        for i, (list_name, label) in enumerate(self.GIVEN_TO):
            rect = (x + i * 91, 368, 87, 30)
            widgets.append(ui.Toggle(rect, label, self.given_getter(list_name),
                                     self.given_setter(list_name), enabled=has))
        widgets.append(Confirm((x, 412, w, 30), "Delete action", "Click again to delete",
                               self.delete, enabled=has))
        for i, tag in enumerate(actions_module.TAGS):
            rect = (480 + (i % 4) * 79, 112 + (i // 4) * 30, 73, 26)
            widgets.append(ui.Toggle(rect, tag, self.tag_getter(tag), self.tag_setter(tag),
                                     enabled=has, size=14))
        widgets.append(ui.Button((720, 86, 70, 22), "Auto", self.auto_tags, size=13,
                                 enabled=lambda: has() and "tags" in self.action))
        widgets.append(ui.Choice((480, 50, 310, 30), "Click sets",
                                 [("self", "Player"), ("ball", "Ball")],
                                 lambda: self.layer, lambda v: setattr(self, "layer", v),
                                 option_width=100,
                                 enabled=lambda: has() and self.ball_mode() == "tile"))
        self.widgets = widgets

    def requirement_getter(self, key):
        return lambda: self.has_action() and key in self.action.get("requires", [])

    def requirement_setter(self, key):
        opposite = {"possession": "no_possession", "no_possession": "possession"}.get(key)

        def set_value(on):
            requires = [r for r in self.action.get("requires", []) if r not in (key, opposite)]
            if on:
                requires.append(key)
                requires.sort(key=list(self.REQUIRE_LABELS).index)
            if requires:
                self.action["requires"] = requires
            else:
                self.action.pop("requires", None)
            settings.changed()
        return set_value

    def flag_getter(self, key):
        return lambda: self.has_action() and bool(self.action.get(key))

    def flag_setter(self, key):
        exclusive = {"turn": "face_movement", "face_movement": "turn"}.get(key)

        def set_value(on):
            if on:
                self.action[key] = True
                if exclusive:
                    self.action.pop(exclusive, None)
            else:
                self.action.pop(key, None)
            settings.changed()
        return set_value

    def tag_getter(self, tag):
        return lambda: self.has_action() and tag in actions_module.action_tags(self.action)

    def tag_setter(self, tag):
        def set_value(on):
            tags = [t for t in actions_module.action_tags(self.action) if t != tag]
            if on:
                tags.append(tag)
            tags = [t for t in actions_module.TAGS if t in tags]
            if tags == actions_module.auto_tags(self.action):
                self.action.pop("tags", None)       # back to what it works out itself
            else:
                self.action["tags"] = tags
            settings.changed()
        return set_value

    def auto_tags(self):
        self.action.pop("tags", None)
        settings.changed()

    def given_getter(self, list_name):
        return lambda: self.has_action() and self.selected in getattr(config, list_name)

    def given_setter(self, list_name):
        def set_value(on):
            names = getattr(config, list_name)
            if on and self.selected not in names:
                names.append(self.selected)
            elif not on:
                names[:] = [n for n in names if n != self.selected]
            settings.changed()
        return set_value

    def set_ball_mode(self, mode):
        if mode == "none":
            self.action.pop("ball", None)
        elif mode == "with_player":
            self.action["ball"] = "with_player"
        elif self.ball_mode() != "tile":
            self.action["ball"] = []
        if mode != "tile":
            self.layer = "self"
        settings.changed()

    # Edits

    def new_action(self):
        """Ask for a name and what the action does, then add it."""
        self.app.push(NewActionScreen(self.app, self))

    def added(self, name, kinds):
        """NewActionScreen made an action: show it, ready to draw its destinations."""
        self.select_new(name)
        action = self.action
        self.layer = "ball" if isinstance(action.get("ball"), list) and \
            not isinstance(action.get("self"), list) else "self"
        if "self" in action or isinstance(action.get("ball"), list):
            self.message = (f"Added {name!r}: click the pitch to set where it goes "
                            f"(it starts with one simple destination).")
        else:
            self.message = f"Added {name!r}."

    def duplicate(self):
        name = settings.duplicate_action(self.selected)
        self.select_new(name)
        self.message = f"Copied to {name!r}: rename it and change what's different."

    def select_new(self, name):
        """Select an action just added and scroll the list to it."""
        self.selected = name
        if any(tag not in actions_module.action_tags(name) for tag in self.filter):
            self.filter = []        # make sure it's listed
        index = self.shown().index(name)
        row = self.ITEM_HEIGHT + self.ITEM_GAP
        self.scroll = max(0, min(self.max_scroll(), index * row - self.LIST_RECT.height // 2))

    def rename(self, new_name):
        error = settings.rename_action(self.selected, new_name)
        if error:
            self.message = error
        else:
            self.selected = new_name.strip()
            self.message = ""

    def delete(self):
        names = list(config.ACTIONS)
        index = names.index(self.selected)
        settings.delete_action(self.selected)
        names = list(config.ACTIONS)
        self.selected = names[min(index, len(names) - 1)] if names else None
        self.message = ""

    # Grid geometry: the pitch, scaled to fit PITCH_AREA

    def pitch(self):
        """(empty board, hex size, pixel origin) for the current pitch size."""
        key = (config.BOARD_COLS, config.BOARD_ROWS, shift_top())
        if self._pitch is None or self._pitch[0] != key:
            board = Board(config.BOARD_COLS, config.BOARD_ROWS)
            for tile in board:
                tile.player = None
            board.ball = None
            # Lay out at size 1 (no gap) to measure, then scale to fill the area
            points = [hex_to_pixel(q, r, 1) for q, r in board.tiles]
            xs, ys = [p[0] for p in points], [p[1] for p in points]
            spacing = min(self.PITCH_AREA.width / (max(xs) - min(xs) + SQRT3),
                          self.PITCH_AREA.height / (max(ys) - min(ys) + 2))
            size = min(self.MAX_GRID_SIZE, spacing - self.GRID_GAP / SQRT3)
            spacing = size + self.GRID_GAP / SQRT3
            middle = ((max(xs) + min(xs)) / 2 * spacing, (max(ys) + min(ys)) / 2 * spacing)
            origin = (self.PITCH_AREA.centerx - middle[0], self.PITCH_AREA.centery - middle[1])
            self._pitch = (key, board, size, origin)
        return self._pitch[1:]

    def player_tile(self):
        board, _, _ = self.pitch()
        if self.origin in board.tiles:
            return self.origin
        rows = sorted({r for _, r in board.tiles})
        middle_row = sorted(c for c in board.tiles if c[1] == rows[len(rows) // 2])
        return middle_row[len(middle_row) // 2]

    def grid_centre(self, offset):
        """Pixel centre of the tile `offset` away from the player."""
        board, size, origin = self.pitch()
        q, r = self.player_tile()
        return hex_to_pixel(q + offset[0], r + offset[1], size, self.GRID_GAP, origin)

    def tile_at(self, pos):
        board, size, origin = self.pitch()
        for coord in board.tiles:
            if point_in_hex(pos, hex_to_pixel(*coord, size, self.GRID_GAP, origin), size):
                return coord
        return None

    def grid_offset_at(self, pos):
        coord = self.tile_at(pos)
        if coord is None:
            return None
        q, r = self.player_tile()
        return (coord[0] - q, coord[1] - r)

    # Tag filter

    def shown(self):
        """The actions listed: those with every tag in the filter."""
        return [name for name in config.ACTIONS
                if all(tag in actions_module.action_tags(name) for tag in self.filter)]

    def filter_rect(self, i):
        """Tag pills in rows of three above the list (the ninth place is Clear)."""
        return pygame.Rect(10 + (i % 3) * (self.FILTER_W + 4), self.FILTER_TOP + (i // 3) * (self.FILTER_H + 3),
                           self.FILTER_W, self.FILTER_H)

    def toggle_filter(self, tag):
        if tag in self.filter:
            self.filter.remove(tag)
        else:
            self.filter.append(tag)
        self.scroll = 0

    def clear_filter(self):
        self.filter = []
        self.scroll = 0

    def max_scroll(self):
        total = len(self.shown()) * (self.ITEM_HEIGHT + self.ITEM_GAP)
        return max(0, total - self.LIST_RECT.height)

    # Input

    def item_rects(self):
        """[(name, rect)] for the visible action list entries."""
        rects = []
        y = self.LIST_RECT.top - self.scroll
        for name in self.shown():
            rect = pygame.Rect(self.LIST_RECT.left, y, self.LIST_RECT.width, self.ITEM_HEIGHT)
            if rect.bottom > self.LIST_RECT.top and rect.top < self.LIST_RECT.bottom:
                rects.append((name, rect))
            y += self.ITEM_HEIGHT + self.ITEM_GAP
        return rects

    def handle(self, event):
        editing = any(isinstance(w, ui.TextBox) and w.editing for w in self.widgets)
        if editing and event.type == pygame.KEYDOWN and event.key == pygame.K_ESCAPE:
            return any(w.handle(event) for w in self.widgets if isinstance(w, ui.TextBox))
        if super().handle(event):
            return True
        if event.type == pygame.MOUSEWHEEL and self.LIST_RECT.collidepoint(ui.mouse_pos()):
            self.scroll = max(0, min(self.scroll - event.y * 30, self.max_scroll()))
            return True
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 3:
            coord = self.tile_at(event.pos)
            if coord is not None:
                self.origin = coord         # see the action from this tile
                return True
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
            for i, tag in enumerate(actions_module.TAGS):
                if self.filter_rect(i).collidepoint(event.pos):
                    self.toggle_filter(tag)
                    return True
            for name, rect in self.item_rects():
                if rect.collidepoint(event.pos) and self.LIST_RECT.collidepoint(event.pos):
                    self.selected = name
                    self.message = ""
                    if self.ball_mode() != "tile":
                        self.layer = "self"
                    return True
            offset = self.grid_offset_at(event.pos)
            if offset is not None and offset != (0, 0) and self.has_action():
                key = self.layer
                offsets = settings.offsets_of(self.action, key)
                if offset in offsets:
                    offsets.remove(offset)
                else:
                    offsets.append(offset)
                settings.set_offsets(self.action, key, offsets)
                return True
        return False

    # Drawing

    def draw(self, screen):
        screen.fill(config.BACKGROUND_COLOUR)
        ui.text(screen, "Actions", (10, 12), 30, bold=True)
        ui.text(screen, "Changes save to config.py automatically", (130, 24), size=13,
                colour=ui.FAINT_TEXT_COLOUR)

        # The tag filter and the list
        for i, tag in enumerate(actions_module.TAGS):
            on = tag in self.filter
            ui.draw_tag_pill(screen, self.filter_rect(i), tag, 12, faded=bool(self.filter) and not on,
                             outline=on)
        self.scroll = min(self.scroll, self.max_scroll())   # the list may have got shorter
        clip = screen.get_clip()
        ui.set_clip(screen, self.LIST_RECT)
        for name, rect in self.item_rects():
            ui.draw_box(screen, rect, name, *ui.colours(True, name == self.selected))
        screen.set_clip(clip)
        if not self.shown():
            ui.wrapped(screen, "No actions have " + ("that tag" if len(self.filter) == 1
                                                     else "all of those tags"),
                       self.LIST_RECT.inflate(-8, 0).move(0, 6), size=14, colour=ui.FAINT_TEXT_COLOUR)

        x = 195
        ui.text(screen, "Needs", (x, 96), bold=True)
        ui.text(screen, "Also does", (x, 190), bold=True)
        ui.text(screen, "Ball goes", (x, 284), bold=True)
        ui.text(screen, "Base action for", (x, 348), bold=True)
        ui.text(screen, "Tags", (480, 88), bold=True)
        if self.has_action():
            by_hand = "tags" in self.action
            ui.text(screen, "set by hand" if by_hand else "worked out from what it does",
                    (530, 97), size=13, colour=ui.FAINT_TEXT_COLOUR, anchor="midleft")
        for widget in self.widgets:
            widget.draw(screen)
        self.draw_grid(screen)
        self.draw_messages(screen, pygame.Rect(x, 490, 270, HEIGHT - 496))

    def draw_grid(self, screen):
        action = self.action or {}
        selves = settings.offsets_of(action, "self")
        balls = settings.offsets_of(action, "ball")
        with_player = action.get("ball") == "with_player"
        board, size, origin = self.pitch()
        here = self.player_tile()
        renderer = self.app.renderer
        for coord in board.tiles:
            centre = hex_to_pixel(*coord, size, self.GRID_GAP, origin)
            offset = (coord[0] - here[0], coord[1] - here[1])
            fill = config.TEAM_COLOURS[config.HOME] if coord == here else \
                renderer.tile_fill_colour(board.get(coord), board)
            ui.gfx.polygon(screen, fill, hex_corners(centre, size))
            if offset in selves:
                ui.gfx.polygon(screen, config.YELLOW, hex_corners(centre, size - 2),
                                    max(2, round(size / 5)))
            if offset in balls or (with_player and offset in selves):
                ui.gfx.circle(screen, config.BALL_COLOUR, centre, max(3, round(size / 3.2)))
        # The player, facing right
        cx, cy = hex_to_pixel(*here, size, self.GRID_GAP, origin)
        k = size / 12
        ui.gfx.polygon(screen, config.WHITE, [(cx + 8 * k, cy), (cx + 3 * k, cy - 4 * k),
                                                   (cx + 3 * k, cy + 4 * k)])

        off_pitch = sum(1 for o in set(map(tuple, selves)) | set(map(tuple, balls))
                        if (here[0] + o[0], here[1] + o[1]) not in board.tiles)
        y = max(hex_to_pixel(*c, size, self.GRID_GAP, origin)[1] for c in board.tiles) + size + 8
        legend = ("Yellow outline: where the player can end up. White dot: where the ball "
                  "can go. Offsets are for a player facing right; they're mirrored for "
                  "players facing left. Click a tile to add or remove it; right-click to "
                  "move the player there.")
        if off_pitch:
            legend = (f"{off_pitch} destination{'s are' if off_pitch > 1 else ' is'} off the pitch "
                      "from here: right-click a tile to move the player. ") + legend
        ui.wrapped(screen, legend, pygame.Rect(480, y, 310, HEIGHT - y - 6), size=14,
                   colour=ui.FAINT_TEXT_COLOUR)

    def update(self):
        """Save changes to the actions straight away (not while a name is being typed)."""
        if any(isinstance(w, ui.TextBox) and w.editing for w in self.widgets):
            return
        try:
            written = settings.autosave_actions()
        except Exception as exc:     # keep the edits in memory if saving goes wrong
            self.message = f"Couldn't save the actions to config.py: {exc}"
            return
        extra = [n for n in written if n not in settings.ACTION_SETTINGS]
        if extra:
            what = {"INITIAL_SETUP": "the formation", "ACTION_PRESETS": "the presets"}
            self.message = ("Also saved " + " and ".join(what[n] for n in extra) +
                            ", which used the old action names.")

    def draw_messages(self, screen, area):
        error, notes = check_config()
        lines, colour = [], ui.FAINT_TEXT_COLOUR
        if error:
            lines.append(error)
            colour = ui.ERROR_COLOUR
        elif self.message:
            lines.append(self.message)
        lines += [n for n in notes if self.selected and repr(self.selected) in n]
        ui.wrapped(screen, "\n".join(lines), area, size=15, colour=colour)


class NewActionScreen(Screen):
    """Over the Actions editor: name a new action and tick what it does. Types
    that can't go with the ones ticked are greyed out (see
    actions.type_blocked); the settings come from actions.build_action."""

    def __init__(self, app, editor):
        super().__init__(app)
        self.editor = editor
        self.kinds = []
        self.name = settings.unused_action_name()
        self.error = None
        self.panel = pygame.Rect(0, 0, 600, 300)
        self.panel.center = (WIDTH // 2, HEIGHT // 2)
        left, top = self.panel.left + 24, self.panel.top
        self.box = ui.TextBox((left + 70, top + 52, self.panel.width - 118, 34), lambda: self.name,
                              self.set_name)
        self.box.editing, self.box.draft = True, self.name
        width = (self.panel.width - 48 - 6 * 6) // 7
        self.toggles = []
        for i, kind in enumerate(actions_module.BUILD_TYPES):
            rect = (left + i * (width + 6), top + 124, width, 32)
            self.toggles.append(ui.Toggle(rect, kind, self.kind_getter(kind), self.kind_setter(kind),
                                          enabled=self.kind_enabled(kind), size=15))
        self.widgets = [self.box] + self.toggles + [
            ui.Button((left, self.panel.bottom - 54, 130, 36), "Cancel", self.back),
            ui.Button((self.panel.right - 24 - 160, self.panel.bottom - 54, 160, 36), "Create",
                      self.create, enabled=self.can_create),
        ]

    def set_name(self, text):
        self.name = text

    def kind_getter(self, kind):
        return lambda: kind in self.kinds

    def kind_setter(self, kind):
        def set_value(on):
            if on and kind not in self.kinds:
                self.kinds.append(kind)
            elif not on:
                self.kinds = [k for k in self.kinds if k != kind]
        return set_value

    def kind_enabled(self, kind):
        return lambda: kind in self.kinds or actions_module.type_blocked(self.kinds, kind) is None

    def current_name(self):
        return self.box.draft if self.box.editing else self.name

    def can_create(self):
        return bool(self.kinds) and settings.action_name_error(self.current_name()) is None

    def create(self):
        if self.box.editing:
            self.box.commit()
        error = settings.action_name_error(self.name) or (None if self.kinds else "Tick what it does")
        if error:
            self.error = error
            return
        action = actions_module.build_action(self.kinds)
        name = settings.new_action(self.name, action)
        self.app.pop()
        self.editor.added(name, list(self.kinds))

    def handle(self, event):
        if event.type == pygame.KEYDOWN and event.key == pygame.K_ESCAPE and not self.box.editing:
            self.back()
            return True
        if event.type == pygame.KEYDOWN and event.key in (pygame.K_RETURN, pygame.K_KP_ENTER):
            if self.box.editing:
                self.box.commit()
            if self.can_create():
                self.create()
            return True
        super().handle(event)
        return True                                 # nothing reaches the editor underneath

    def summary(self):
        """What the action will do, in a line."""
        if not self.kinds:
            return "Tick one or more things it does. You can change everything afterwards."
        action = actions_module.build_action(self.kinds)
        parts = []
        if "possession" in action.get("requires", []):
            parts.append("needs the ball")
        elif "no_possession" in action.get("requires", []):
            parts.append("only without the ball")
        if action.get("shove"):
            parts.append("shoves a neighbouring opponent back")
        elif "self" in action and action.get("ball") == "with_player":
            parts.append("moves the player with the ball" if "possession" in action.get("requires", [])
                         else "moves the player, with the ball if they have it")
        elif "self" in action:
            parts.append("moves the player")
        if isinstance(action.get("ball"), list):
            parts.append("lofts the ball" if action.get("lofted") else "passes the ball")
        elif action.get("lofted"):
            parts.append("over other players")
        if action.get("shoot"):
            parts.append("then shoots" if "self" in action else "shoots")
        if action.get("turn"):
            parts.append("turns them round")
        tags = ", ".join(actions_module.auto_tags(action))
        return "It " + ", ".join(parts) + f".  Tags: {tags}"

    @property
    def under(self):
        return self.editor

    def draw(self, screen):
        self.editor.draw(screen)
        shade_screen(screen)
        self.draw_panel(screen)

    def draw_panel(self, screen):
        ui.gfx.rect(screen, config.FULL_TIME_PANEL_COLOUR, self.panel,
                         border_radius=config.BUTTON_RADIUS * 2)
        left, top = self.panel.left + 24, self.panel.top
        ui.text(screen, "New action", (left, top + 16), bold=True)
        ui.text(screen, "Name", (left, top + 69), size=16, anchor="midleft")
        ui.text(screen, "What it does", (left, top + 102), size=16, bold=True)
        hovered = next((t for t in self.toggles if t.rect.collidepoint(ui.mouse_pos())), None)
        line, colour = self.summary(), ui.FAINT_TEXT_COLOUR
        if hovered is not None and not hovered.enabled():
            line, colour = "Can't add " + hovered.label + ": " + \
                actions_module.type_blocked(self.kinds, hovered.label), ui.ERROR_COLOUR
        elif self.error:
            line, colour = self.error, ui.ERROR_COLOUR
        elif settings.action_name_error(self.current_name()):
            line, colour = settings.action_name_error(self.current_name()), ui.ERROR_COLOUR
        ui.wrapped(screen, line, pygame.Rect(left, top + 168, self.panel.width - 48, 60), size=15,
                   colour=colour)
        for widget in self.widgets:
            widget.draw(screen)


# --- The match ---

class GameScreen(Screen):
    """The match, drawn on the canvas at full size (render.match_view): the
    sizes and positions here are for 800 x 600, made bigger with render.u."""
    native = True
    leave_label = "Quick play menu"     # the pause menu's button for leaving the match
    ranked_name = None              # the ranked opponent, for the replay

    @staticmethod
    def u(pixels):
        """A size laid out for 800 x 600, at the match's size (see render.match_scales)."""
        return round(pixels * render_module.match_scales()[1])

    def mark_rect(self):
        """The discreet developer button for adding a timestamp mid-match."""
        u = self.u
        return pygame.Rect(u(8), u(24), u(92), u(18))

    def __init__(self, app):
        super().__init__(app)
        self.restart()

    def restart(self):
        self.game = replay_module.RecordingGame(Board(config.BOARD_COLS, config.BOARD_ROWS))
        self.ai = AIController()
        self.new_recording()

    def new_recording(self):
        self.timestamps = []            # [(frame index, note)] added during the match
        self.replay_path = None         # set once saved at full time
        self.replay_record = None
        self.match_record = replay_module.match_record(self.game)   # for rewinding
        self.history = None             # the frame being looked back at, or None for live
        self.history_playing = False
        self.history_next = 0.0

    # --- Rewinding the match ---
    # A bar of small buttons at the top left goes back through the match so
    # far, move by move or turn by turn. While looking back, the match (and
    # the AI) waits; Live goes back to it. Keys: Left / Right a move,
    # PageUp / PageDown a turn, Home the kick-off, End live, Space play.

    HISTORY_BUTTONS = [("start", "|<", 30), ("turn back", "<<", 30), ("back", "<", 30),
                       ("forward", ">", 30), ("turn forward", ">>", 30), ("play", "Play", 46),
                       ("live", "Live", 46)]
    HISTORY_PLAY_SPEED = 2.0            # moves a second when playing forward

    def history_rects(self):
        u = self.u
        rects, x = {}, 8
        for name, _, width in self.HISTORY_BUTTONS:
            rects[name] = pygame.Rect(u(x), u(46), u(width), u(22))
            x += width + 4
        return rects

    def live_index(self):
        return len(self.game.frames) - 1

    def viewing(self):
        """The frame on show: the one looked back at, or the latest."""
        return self.live_index() if self.history is None else self.history

    def rewind_to(self, index):
        index = max(0, index)
        if index >= self.live_index():
            self.go_live()
        else:
            self.history = index
            self.game.hover_action = self.game.hover_tile = None

    def go_live(self):
        self.history = None
        self.history_playing = False

    def turn_back(self):
        starts = [s for s in replay_module.turn_starts(self.match_record) if s < self.viewing()]
        self.rewind_to(starts[-1] if starts else 0)

    def turn_forward(self):
        later = [s for s in replay_module.turn_starts(self.match_record) if s > self.viewing()]
        self.rewind_to(later[0] if later else self.live_index())

    def toggle_history_play(self):
        if self.history is not None:
            self.history_playing = not self.history_playing
            self.history_next = time.perf_counter() + 1 / self.HISTORY_PLAY_SPEED

    def history_enabled(self, name):
        if name in ("start", "turn back", "back"):
            return self.viewing() > 0
        return self.history is not None

    def history_command(self, name):
        if not self.history_enabled(name):
            return
        {"start": lambda: self.rewind_to(0),
         "turn back": self.turn_back,
         "back": lambda: self.rewind_to(self.viewing() - 1),
         "forward": lambda: self.rewind_to(self.viewing() + 1),
         "turn forward": self.turn_forward,
         "play": self.toggle_history_play,
         "live": self.go_live}[name]()

    def handle_history(self, event):
        """Rewind controls; True if the event was one of them."""
        if event.type == pygame.KEYDOWN:
            keys = {pygame.K_LEFT: "back", pygame.K_RIGHT: "forward",
                    pygame.K_PAGEUP: "turn back", pygame.K_PAGEDOWN: "turn forward",
                    pygame.K_HOME: "start", pygame.K_END: "live", pygame.K_SPACE: "play"}
            if event.key in keys:
                self.history_command(keys[event.key])
                return True
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
            for name, rect in self.history_rects().items():
                if rect.collidepoint(event.pos):
                    self.history_command(name)
                    return True
        return False

    def draw_history_bar(self, screen):
        rects = self.history_rects()
        for name, label, _ in self.HISTORY_BUTTONS:
            if name == "play":
                label = "Pause" if self.history_playing else "Play"
            active = (name == "play" and self.history_playing)
            ui.draw_box(screen, rects[name], label,
                        *ui.colours(self.history_enabled(name), active), size=self.u(13))

    def draw_history(self, screen):
        """The match as it was at the frame looked back at."""
        screen.fill(config.BACKGROUND_COLOUR)
        draw_frame(self.app.renderer, self.match_record, self.history)
        u = self.u
        x, y = config.UI_POSITION
        where = replay_module.position_text(self.match_record, self.history)
        ui.text(screen, f"Looking back: {where}", (x, y), size=u(22), bold=True)
        ui.text(screen, fit(replay_module.describe_move(self.match_record, self.history),
                            config.SCREEN_SIZE[0] - 2 * x, u(16)),
                (x, y + u(30)), size=u(16))
        ui.text(screen, "The match is paused. Live (or End) goes back to it.  "
                        "Left/Right: a move   PageUp/PageDown: a turn   Home: kick-off   Space: play",
                (x, y + u(58)), size=u(13), colour=ui.FAINT_TEXT_COLOUR)

    def controllers(self):
        return dict(self.ai.controllers or config.CONTROLLERS)

    def add_timestamp(self, note):
        """Note the moment on show (the current one, or the one looked back at);
        written into the replay (now, if it's saved already)."""
        index = self.viewing()
        if self.replay_record is None:
            self.timestamps.append((index, note))
        else:
            replay_module.add_timestamp(self.replay_record, index, note)
            replay_module.write(self.replay_path, self.replay_record)

    def save_replay(self):
        record = replay_module.new_record(self.game, self.controllers(), self.ranked_name)
        for index, note in self.timestamps:
            replay_module.add_timestamp(record, index, note)
        try:
            self.replay_path = replay_module.save(record)
            self.replay_record = record
        except OSError as error:
            print(f"Couldn't save the replay: {error}")
            self.replay_record = record     # keep timestamps in memory at least

    def full_time(self):
        """(choices, extra lines of text) for the full-time box."""
        return FULL_TIME_CHOICES, []

    def full_time_choice(self, choice):
        if choice == "play again":
            self.restart()
        elif choice == "quick play menu":
            self.app.pop()
        elif choice == "quit":
            self.app.quit()

    def ai_turn(self):
        return self.ai.controls(self.game.active_team) and not self.game.over

    def handle(self, event):
        with render_module.match_view():
            return self.handle_event(event)

    def handle_event(self, event):
        if event.type == pygame.KEYDOWN and event.key == pygame.K_ESCAPE:
            self.app.push(PauseScreen(self.app, self))
            return True
        if self.handle_history(event):
            return True
        if self.history is not None:            # looking back: only the timestamp works
            if (event.type == pygame.MOUSEBUTTONDOWN and event.button == 1
                    and self.mark_rect().collidepoint(event.pos)):
                self.app.push(NoteScreen(self.app, "Timestamp at turn "
                                         f"{replay_module.frame_turn(self.match_record, self.history)}",
                                         "", self.add_timestamp, self))
            return True
        if event.type == pygame.MOUSEMOTION:
            # Hovering over an action button previews where it goes; over a
            # tile, the tooltip shows that tile's chances
            self.game.hover_action = None if self.ai_turn() else action_at_pixel(event.pos, self.game)
            tile = tile_at_pixel(event.pos, self.game.board)
            self.game.hover_tile = None if tile is None else tile.coord
            self.mouse = event.pos
            return False
        if event.type != pygame.MOUSEBUTTONDOWN or event.button != 1:
            return False
        game = self.game
        if self.mark_rect().collidepoint(event.pos):
            self.app.push(NoteScreen(self.app, "Timestamp at turn "
                                     f"{game.turn_number}", "", self.add_timestamp, self))
            return True
        if game.over:
            choices, lines = self.full_time()
            self.full_time_choice(full_time_button_at_pixel(event.pos, choices, len(lines)))
            return True
        if self.ai_turn():
            return False                 # clicks are ignored while the AI plays
        if end_turn_button().collidepoint(event.pos):
            game.end_turn()
            return True
        action = action_at_pixel(event.pos, game)
        if action is not None:
            game.choose_action(action)
        else:
            game.click(tile_at_pixel(event.pos, game.board))
        return True

    def update(self):
        if self.history is not None:        # looking back: the match waits
            if self.history_playing and time.perf_counter() >= self.history_next:
                self.rewind_to(self.history + 1)
                self.history_next = time.perf_counter() + 1 / self.HISTORY_PLAY_SPEED
            return
        if self.ai_turn():
            self.game.hover_action = None   # the computer's choice is on show
        self.ai.update(self.game)
        if self.game.over and self.replay_record is None:
            self.save_replay()

    def draw(self, screen):
        with render_module.match_view(self.app.renderer, screen):
            self.draw_match(screen)

    def draw_match(self, screen):
        if self.history is not None:
            self.draw_history(screen)
        else:
            route = self.game.hover_route() if not self.game.over and not self.ai_turn() else None
            self.app.renderer.draw(self.game, self.ai_turn(), self.ai.highlight,
                                   self.full_time() if self.game.over else None, route)
        if not self.game.over or self.history is not None:
            u = self.u
            ui.text(screen, "Esc: menu", (u(10), u(6)), size=u(15), colour=ui.FAINT_TEXT_COLOUR)
        self.draw_history_bar(screen)
        if not self.game.over and not self.ai_turn() and self.history is None:
            self.app.renderer.draw_tooltip(self.game.hover_chances(),
                                           getattr(self, "mouse", None) or ui.mouse_pos())
        marks = len(self.timestamps) + (len(self.replay_record["timestamps"])
                                        if self.replay_record else 0)
        label = "+ timestamp" + (f" ({marks})" if marks else "")
        ui.text(screen, label, self.mark_rect().topleft, size=self.u(14),
                colour=ui.FAINT_TEXT_COLOUR)


class RankedGameScreen(GameScreen):
    """A ranked match: you (Home) against computer team `number` (Away), with
    the current match settings. At full time the result goes into
    app.ranking. Leaving or restarting before then changes nothing."""

    leave_label = "Rankings"

    def __init__(self, app, number):
        self.number = number
        self.ranked_name = ranking_module.Ranking.team_name(number)
        self.outcome = None             # lines for the full-time box, once recorded
        super().__init__(app)

    def restart(self):
        self.game = replay_module.RecordingGame(Board(config.BOARD_COLS, config.BOARD_ROWS))
        self.ai = AIController(controllers={config.HOME: "human", config.AWAY: "ai"})
        self.outcome = None
        self.new_recording()

    def update(self):
        super().update()
        if self.game.over and self.outcome is None:
            ladder = self.app.ranking
            result = ranking_module.result_for(self.game.score, config.HOME)
            old_rating = ladder.rating
            points, before, after = ladder.record(self.number, result)
            verb = {"win": "beat", "draw": "drew with", "loss": "lost to"}[result]
            self.outcome = [f"You {verb} {ladder.team_name(self.number)}: {points:+} points",
                            f"Rating {old_rating} -> {ladder.rating}, #{before} -> #{after}"]
            if after == 1:
                self.outcome.append("You're #1!")

    def full_time(self):
        return ["rankings", "quit"], self.outcome or []

    def full_time_choice(self, choice):
        if choice == "rankings":
            self.app.pop()
        elif choice == "quit":
            self.app.quit()


def draw_frame(renderer, record, index):
    """Draw the pitch, ball and score of a recorded position, with the
    move that led to it marked: where the player started (cyan) and ended
    up (yellow)."""
    frame = record["frames"][index]
    move = frame["move"] or {}
    start = tuple(move["from"]) if move.get("from") else None
    end = tuple(move["to"]) if move.get("to") else None
    with replay_module.pitch_settings(record):
        game = replay_module.frame_game(record, index)
        borders = {}
        if end is not None:
            borders[end] = (config.SELECTED_COLOUR, config.SELECTED_BORDER_WIDTH)
        if start is not None and start != end:
            borders[start] = (config.STEP_TARGET_COLOUR, config.STEP_TARGET_WIDTH)
        renderer.draw_board(game.board, borders)
        renderer.draw_score(game)


# --- Replays ---

class NoteScreen(Screen):
    """A small box over the screen below for typing a line of text: Enter
    saves (on_submit(text)), Esc cancels. Used for timestamps and titles."""

    def __init__(self, app, heading, initial, on_submit, below):
        super().__init__(app)
        self.heading, self.below, self.on_submit = heading, below, on_submit
        self.panel = pygame.Rect(0, 0, 560, 150)
        self.panel.center = (WIDTH // 2, HEIGHT // 2)
        self.box = ui.TextBox((self.panel.left + 20, self.panel.top + 56, self.panel.width - 40, 36),
                              lambda: initial, self.submit)
        self.box.editing, self.box.draft = True, initial

    def submit(self, text):
        self.app.pop()
        if text.strip():
            self.on_submit(text.strip())

    def handle(self, event):
        if event.type == pygame.KEYDOWN and event.key == pygame.K_ESCAPE:
            self.app.pop()
            return True
        if event.type == pygame.MOUSEBUTTONDOWN and not self.panel.collidepoint(event.pos):
            self.app.pop()                  # clicking outside cancels
            return True
        if self.box.handle(event):
            return True
        if not self.box.editing:            # clicked on the panel, not the box: keep typing
            self.box.editing = True
        return True

    @property
    def under(self):
        return self.below

    def draw(self, screen):
        self.below.draw(screen)
        shade_screen(screen)
        self.draw_panel(screen)

    def draw_panel(self, screen):
        ui.gfx.rect(screen, config.FULL_TIME_PANEL_COLOUR, self.panel,
                         border_radius=config.BUTTON_RADIUS * 2)
        ui.text(screen, self.heading, (self.panel.left + 20, self.panel.top + 18), bold=True)
        self.box.draw(screen)
        ui.text(screen, "Enter to save, Esc to cancel", (self.panel.left + 20, self.panel.bottom - 34),
                size=15, colour=ui.FAINT_TEXT_COLOUR)


class ScrollList:
    """Scrolling for a list of fixed-height rows in rect: wheel, keys, and a
    bar on the right you can drag."""

    def __init__(self, rect, row_height, count):
        self.rect = pygame.Rect(rect)
        self.row_height = row_height
        self.count = count                  # a function giving the number of rows
        self.bar = pygame.Rect(self.rect.right - 12, self.rect.top, 12, self.rect.height)
        self.scroll = 0
        self.dragging = False

    def max_scroll(self):
        return max(0, self.count() * self.row_height - self.rect.height)

    def scroll_to(self, pixels):
        self.scroll = max(0, min(self.max_scroll(), int(pixels)))

    def thumb(self):
        total = self.count() * self.row_height
        if total <= self.rect.height:
            return None
        height = max(30, self.bar.height * self.rect.height // total)
        top = self.bar.top + (self.bar.height - height) * self.scroll // self.max_scroll()
        return pygame.Rect(self.bar.left, top, self.bar.width, height)

    def row_top(self, index):
        return self.rect.top + index * self.row_height - self.scroll

    def row_at(self, pos):
        if not self.rect.collidepoint(pos) or pos[0] >= self.bar.left:
            return None
        index = (pos[1] - self.rect.top + self.scroll) // self.row_height
        return index if 0 <= index < self.count() else None

    def handle(self, event):
        if event.type == pygame.MOUSEWHEEL:
            self.scroll_to(self.scroll - event.y * self.row_height)
            return True
        if event.type == pygame.KEYDOWN:
            page = self.rect.height - self.row_height
            moves = {pygame.K_UP: -self.row_height, pygame.K_DOWN: self.row_height,
                     pygame.K_PAGEUP: -page, pygame.K_PAGEDOWN: page}
            if event.key in moves:
                self.scroll_to(self.scroll + moves[event.key])
                return True
            return False
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 1 and self.bar.collidepoint(event.pos):
            self.dragging = True
            self.drag(event.pos[1])
            return True
        if event.type == pygame.MOUSEBUTTONUP and event.button == 1 and self.dragging:
            self.dragging = False
            return True
        if event.type == pygame.MOUSEMOTION and self.dragging:
            self.drag(event.pos[1])
            return True
        return False

    def drag(self, y):
        thumb = self.thumb()
        if thumb is not None:
            share = (y - self.bar.top - thumb.height / 2) / max(1, self.bar.height - thumb.height)
            self.scroll_to(share * self.max_scroll())

    def draw_bar(self, screen):
        ui.gfx.rect(screen, config.STRIPE_COLOUR, self.bar, border_radius=6)
        thumb = self.thumb()
        if thumb is not None:
            ui.gfx.rect(screen, config.MID_GREY, thumb, border_radius=6)


def fit(text, width, size=15, bold=False):
    """text cut short with '...' to fit in width (layout units)."""
    f = ui.font(size, bold)
    if f.size(text)[0] <= width:
        return text
    while text and f.size(text + "...")[0] > width:
        text = text[:-1]
    return text + "..."


class ReplayListScreen(Screen):
    """Every saved match, newest first, with its timestamps at a glance."""

    title = "Replays"
    ROW_H = 72
    BUTTONS = {"watch": pygame.Rect(560, 0, 70, 26), "rename": pygame.Rect(636, 0, 70, 26),
               "delete": pygame.Rect(712, 0, 56, 26)}

    def __init__(self, app):
        super().__init__(app)
        self.only_marked = False
        self.replays = []
        self.armed = (None, 0.0)            # (path, until) for a delete waiting for its second click
        self.list = ScrollList((20, 70, WIDTH - 40, HEIGHT - 70 - 70), self.ROW_H, lambda: len(self.shown()))
        self.widgets = [
            ui.Button(BACK_RECT, "Back", self.back),
            ui.Button((160, HEIGHT - 56, 260, 40),
                      lambda: "Only with timestamps: " + ("On" if self.only_marked else "Off"),
                      self.toggle_filter, active=lambda: self.only_marked),
        ]
        self.reload()

    def reload(self):
        self.replays = replay_module.list_replays()
        self.list.scroll_to(self.list.scroll)

    def shown(self):
        return [(p, r) for p, r in self.replays if r.get("timestamps") or not self.only_marked]

    def toggle_filter(self):
        self.only_marked = not self.only_marked
        self.list.scroll_to(0)

    def button_at(self, pos):
        index = self.list.row_at(pos)
        if index is None:
            return None, None
        y = self.list.row_top(index) + 6
        for name, rect in self.BUTTONS.items():
            if rect.move(0, y).collidepoint(pos):
                return index, name
        return index, None

    def handle(self, event):
        if super().handle(event) or self.list.handle(event):
            return True
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
            index, name = self.button_at(event.pos)
            if index is None:
                return False
            path, record = self.shown()[index]
            if name == "watch":
                self.app.push(ReplayScreen(self.app, path, record))
            elif name == "rename":
                def rename(title):
                    record["title"] = title
                    replay_module.write(path, record)
                self.app.push(NoteScreen(self.app, "Title for this replay", record.get("title", ""),
                                         rename, self))
            elif name == "delete":
                if self.armed[0] == path and time.perf_counter() < self.armed[1]:
                    replay_module.delete(path)
                    self.armed = (None, 0.0)
                    self.reload()
                else:
                    self.armed = (path, time.perf_counter() + 3.0)
            return True
        return False

    def draw(self, screen):
        super().draw(screen)
        rows = self.shown()
        if not rows:
            message = ("No replays with timestamps yet." if self.only_marked and self.replays
                       else "No replays yet: matches are saved here at full time.")
            ui.text(screen, message, (WIDTH // 2, 200), anchor="midtop", colour=ui.FAINT_TEXT_COLOUR)
        ui.set_clip(screen, self.list.rect)
        text_width = self.BUTTONS["watch"].left - 40
        for index, (path, record) in enumerate(rows):
            top = self.list.row_top(index)
            if top + self.ROW_H < self.list.rect.top or top > self.list.rect.bottom:
                continue
            band = pygame.Rect(self.list.rect.left, top, self.list.bar.left - self.list.rect.left - 4,
                               self.ROW_H - 4)
            ui.gfx.rect(screen, config.STRIPE_COLOUR, band, border_radius=6)
            x = band.left + 10
            ui.text(screen, fit(replay_module.headline(record), text_width, 16, True), (x, top + 6),
                    size=16, bold=True)
            turns = record["frames"][-1]["state"]["turn"]
            when = record.get("saved", "").replace("T", " ")[:16]
            detail = f"{replay_module.who_played(record)}  -  {turns} turns"
            if record.get("title"):
                detail += f"  -  {when}"
            ui.text(screen, fit(detail, text_width, 14), (x, top + 28),
                    size=14, colour=ui.FAINT_TEXT_COLOUR)
            marks = record.get("timestamps") or []
            notes = "   ".join(f"T{m['turn']}: {m['note']}" for m in marks) or "No timestamps"
            ui.text(screen, fit(notes, band.width - 20, 14), (x, top + 48), size=14,
                    colour=config.TEXT_COLOUR if marks else ui.FAINT_TEXT_COLOUR)
            armed = self.armed[0] == path and time.perf_counter() < self.armed[1]
            for name, rect in self.BUTTONS.items():
                label = {"watch": "Watch", "rename": "Rename", "delete": "Sure?" if armed else "Delete"}[name]
                ui.draw_box(screen, rect.move(0, top + 6), label, *ui.colours(active=armed and name == "delete"),
                            size=14)
        screen.set_clip(None)
        self.list.draw_bar(screen)


class Slider:
    """A horizontal slider for a value between low and high (on a log scale
    if log): click or drag."""

    def __init__(self, rect, label, get, set, low, high, log=False, show=str):
        self.rect = pygame.Rect(rect)
        self.label, self.get, self.set = label, get, set
        self.low, self.high, self.log, self.show = low, high, log, show
        self.dragging = False

    def _share(self, value):
        if self.log:
            return math.log(value / self.low) / math.log(self.high / self.low)
        return (value - self.low) / (self.high - self.low)

    def _value(self, share):
        share = max(0.0, min(1.0, share))
        if self.log:
            return self.low * (self.high / self.low) ** share
        return self.low + (self.high - self.low) * share

    def track(self):
        return pygame.Rect(self.rect.left + 70, self.rect.centery - 3, self.rect.width - 140, 6)

    def handle(self, event):
        track = self.track()
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 1 and \
                self.rect.collidepoint(event.pos):
            self.dragging = True
        elif event.type == pygame.MOUSEBUTTONUP and event.button == 1 and self.dragging:
            self.dragging = False
            return True
        elif not (event.type == pygame.MOUSEMOTION and self.dragging):
            return False
        self.set(self._value((event.pos[0] - track.left) / max(1, track.width)))
        return True

    def draw(self, screen):
        track = self.track()
        ui.text(screen, self.label, (self.rect.left, self.rect.centery), size=15, anchor="midleft")
        ui.gfx.rect(screen, config.STRIPE_COLOUR, track, border_radius=3)
        x = track.left + track.width * self._share(self.get())
        ui.gfx.circle(screen, config.BUTTON_COLOUR, (int(x), track.centery), 9)
        ui.text(screen, self.show(self.get()), (self.rect.right, self.rect.centery), size=15,
                anchor="midright")


class ReplayScreen(Screen):
    """Rewatch a saved match: step through it a move or a turn at a time,
    play it at any speed, jump to a timestamp, and add or edit timestamps.
    Keys: Space play/pause, Left/Right a move, Up/Down a turn, Home/End."""

    SEEK = pygame.Rect(20, 486, WIDTH - 40, 14)

    def __init__(self, app, path, record):
        super().__init__(app)
        self.path, self.record = path, record
        self.frames = record["frames"]
        self.index = 0
        self.playing = False
        self.speed = 1.0                    # moves per second
        self.next_at = 0.0
        self.seeking = False
        y1, y2, h = 530, 566, 28
        bw = 54

        def at(i):
            return (20 + i * (bw + 6), y1, bw, h)

        self.widgets = [
            ui.Button(at(0), "|<", lambda: self.go(0)),
            ui.Button(at(1), "<< turn", self.turn_back),
            ui.Button(at(2), "< move", lambda: self.go(self.index - 1)),
            ui.Button((20 + 3 * (bw + 6), y1, 76, h), lambda: "Pause" if self.playing else "Play",
                      self.toggle_play, active=lambda: self.playing),
            ui.Button((20 + 3 * (bw + 6) + 82, y1, bw, h), "move >", lambda: self.go(self.index + 1)),
            ui.Button((20 + 4 * (bw + 6) + 82, y1, bw, h), "turn >>", self.turn_forward),
            ui.Button((20 + 5 * (bw + 6) + 82, y1, bw, h), ">|", lambda: self.go(len(self.frames) - 1)),
            Slider((470, y1, 310, h), "Speed", lambda: self.speed, self.set_speed, 0.25, 16, log=True,
                   show=lambda v: f"{v:.2g} moves/s"),
            ui.Button((20, y2, 100, h), "Back", self.back),
            ui.Button((130, y2, 110, h), "Settings", lambda: app.push(ReplaySettingsScreen(app, record))),
            ui.Button((250, y2, 170, h), lambda: f"Timestamps ({len(record['timestamps'])})",
                      lambda: app.push(TimestampsScreen(app, self)),
                      enabled=lambda: bool(record["timestamps"])),
            ui.Button((430, y2, 190, h), "+ Timestamp here", self.mark),
        ]

    # Moving around

    def go(self, index):
        self.index = max(0, min(len(self.frames) - 1, index))
        if self.index == len(self.frames) - 1:
            self.playing = False

    def turn_starts(self):
        return replay_module.turn_starts(self.record)

    def turn_back(self):
        starts = [s for s in self.turn_starts() if s < self.index]
        self.go(starts[-1] if starts else 0)

    def turn_forward(self):
        later = [s for s in self.turn_starts() if s > self.index]
        self.go(later[0] if later else len(self.frames) - 1)

    def toggle_play(self):
        if self.index >= len(self.frames) - 1:
            self.index = 0                  # play again from the start
        self.playing = not self.playing
        self.next_at = time.perf_counter() + 1 / self.speed

    def set_speed(self, value):
        self.speed = value
        self.next_at = min(self.next_at, time.perf_counter() + 1 / value)

    def seek_to(self, x):
        share = (x - self.SEEK.left) / max(1, self.SEEK.width)
        self.go(round(share * (len(self.frames) - 1)))

    # Timestamps

    def save(self):
        try:
            replay_module.write(self.path, self.record)
        except OSError as error:
            print(f"Couldn't save the replay: {error}")

    def mark(self):
        def add(note):
            replay_module.add_timestamp(self.record, self.index, note)
            self.save()
        self.playing = False
        self.app.push(NoteScreen(self.app, f"Timestamp at turn {replay_module.frame_turn(self.record, self.index)}",
                                 "", add, self))

    # Input and drawing

    def handle(self, event):
        if event.type == pygame.KEYDOWN:
            keys = {pygame.K_SPACE: self.toggle_play,
                    pygame.K_RIGHT: lambda: self.go(self.index + 1),
                    pygame.K_LEFT: lambda: self.go(self.index - 1),
                    pygame.K_UP: self.turn_forward, pygame.K_DOWN: self.turn_back,
                    pygame.K_HOME: lambda: self.go(0),
                    pygame.K_END: lambda: self.go(len(self.frames) - 1)}
            if event.key in keys:
                keys[event.key]()
                return True
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 1 and \
                self.SEEK.inflate(0, 10).collidepoint(event.pos):
            self.seeking = True
            self.seek_to(event.pos[0])
            return True
        if event.type == pygame.MOUSEMOTION and self.seeking:
            self.seek_to(event.pos[0])
            return True
        if event.type == pygame.MOUSEBUTTONUP and self.seeking:
            self.seeking = False
            return True
        return super().handle(event)

    def update(self):
        if self.playing and time.perf_counter() >= self.next_at:
            self.go(self.index + 1)
            self.next_at = time.perf_counter() + 1 / self.speed

    def pitch_rect(self):
        """The pitch goes between the score and the seek bar."""
        top = config.SCORE_Y + 22
        return pygame.Rect(10, top, WIDTH - 20, self.SEEK.top - 8 - top)

    def draw(self, screen):
        with pitch_area(self.pitch_rect()), render_module.sprite_drawing():
            self.draw_page(screen)

    def draw_page(self, screen):
        screen.fill(config.BACKGROUND_COLOUR)
        draw_frame(self.app.renderer, self.record, self.index)
        ui.text(screen, fit("Replay - " + replay_module.who_played(self.record), 300, 14), (10, 6),
                size=14, colour=ui.FAINT_TEXT_COLOUR)

        # Seek bar with the timestamps marked on it
        ui.gfx.rect(screen, config.STRIPE_COLOUR, self.SEEK, border_radius=7)
        last = max(1, len(self.frames) - 1)
        filled = self.SEEK.copy()
        filled.width = max(14, int(self.SEEK.width * self.index / last))
        ui.gfx.rect(screen, config.BUTTON_COLOUR, filled, border_radius=7)
        for mark in self.record["timestamps"]:
            x = self.SEEK.left + self.SEEK.width * mark["frame"] / last
            ui.gfx.rect(screen, config.SELECTED_COLOUR, (int(x) - 2, self.SEEK.top - 4, 4,
                                                                self.SEEK.height + 8))

        # Where we are and what happened
        where = replay_module.position_text(self.record, self.index)
        notes = [m["note"] for m in self.record["timestamps"] if m["frame"] == self.index]
        line = f"{where}  -  {replay_module.describe_move(self.record, self.index)}"
        if notes:
            line += "   [" + " | ".join(notes) + "]"
        ui.text(screen, fit(line, WIDTH - 40, 15), (20, 506), size=15)
        for widget in self.widgets:
            widget.draw(screen)


class TimestampsScreen(Screen):
    """A replay's timestamps: jump to one, edit its note or delete it."""

    title = "Timestamps"
    ROW_H = 40
    BUTTONS = {"jump": pygame.Rect(540, 0, 70, 28), "edit": pygame.Rect(616, 0, 70, 28),
               "delete": pygame.Rect(692, 0, 70, 28)}

    def __init__(self, app, viewer):
        super().__init__(app)
        self.viewer = viewer
        self.marks = viewer.record["timestamps"]
        self.list = ScrollList((20, 70, WIDTH - 40, HEIGHT - 140), self.ROW_H, lambda: len(self.marks))
        self.widgets = [ui.Button(BACK_RECT, "Back", self.back)]

    def handle(self, event):
        if super().handle(event) or self.list.handle(event):
            return True
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
            index = self.list.row_at(event.pos)
            if index is None:
                return False
            y = self.list.row_top(index) + 6
            mark = self.marks[index]
            if self.BUTTONS["jump"].move(0, y).collidepoint(event.pos):
                self.viewer.playing = False
                self.viewer.go(mark["frame"])
                self.app.pop()
            elif self.BUTTONS["edit"].move(0, y).collidepoint(event.pos):
                def edit(note):
                    mark["note"] = note
                    self.viewer.save()
                self.app.push(NoteScreen(self.app, f"Timestamp at turn {mark['turn']}", mark["note"],
                                         edit, self))
            elif self.BUTTONS["delete"].move(0, y).collidepoint(event.pos):
                self.marks.remove(mark)
                self.viewer.save()
                if not self.marks:
                    self.app.pop()
            return True
        return False

    def draw(self, screen):
        super().draw(screen)
        ui.set_clip(screen, self.list.rect)
        for index, mark in enumerate(self.marks):
            top = self.list.row_top(index)
            band = pygame.Rect(self.list.rect.left, top, self.list.bar.left - self.list.rect.left - 4,
                               self.ROW_H - 4)
            ui.gfx.rect(screen, config.STRIPE_COLOUR, band, border_radius=6)
            ui.text(screen, fit(f"Turn {mark['turn']}:  {mark['note']}", self.BUTTONS["jump"].left - 50),
                    (band.left + 10, band.centery), size=15, anchor="midleft")
            for name, rect in self.BUTTONS.items():
                ui.draw_box(screen, rect.move(0, top + 6), name.capitalize(), *ui.colours(), size=14)
        screen.set_clip(None)
        self.list.draw_bar(screen)


class ReplaySettingsScreen(Screen):
    """Who played a replay, and the settings it was played with."""

    title = "Replay settings"
    LINE_H = 18

    def __init__(self, app, record):
        super().__init__(app)
        lines = [replay_module.who_played(record),
                 f"Saved {record.get('saved', '').replace('T', ' ')}", ""]
        for name, text in record.get("settings", {}).items():
            first, *rest = text.splitlines() or [""]
            lines.append(f"{name} = {first}")
            lines.extend("    " + line for line in rest)
        self.lines = lines
        self.list = ScrollList((20, 70, WIDTH - 40, HEIGHT - 140), self.LINE_H, lambda: len(self.lines))
        self.widgets = [ui.Button(BACK_RECT, "Back", self.back)]

    def handle(self, event):
        return super().handle(event) or self.list.handle(event)

    def draw(self, screen):
        super().draw(screen)
        ui.set_clip(screen, self.list.rect)
        for index, line in enumerate(self.lines):
            top = self.list.row_top(index)
            if self.list.rect.top - self.LINE_H <= top <= self.list.rect.bottom:
                ui.text(screen, fit(line, self.list.bar.left - self.list.rect.left - 10, 14),
                        (self.list.rect.left + 4, top), size=14)
        screen.set_clip(None)
        self.list.draw_bar(screen)


# --- Rankings ---

def ladder(app):
    """app.ranking, made on first use and started again if its settings changed."""
    if getattr(app, "ranking", None) is None or app.ranking.out_of_date():
        app.ranking = ranking_module.Ranking()
    return app.ranking


def can_play_ranked():
    """(True, "") or (False, why not) for starting a ranked match."""
    error, _ = check_config()
    if error:
        return False, "Can't play yet: " + error
    if config.TURNS_PER_TEAM == 0:
        return False, ("Ranked matches need a full time: set Turns per team in "
                       "Settings (it's No limit).")
    return True, ""


class RankingsScreen(Screen):
    """The ladder, #1 at the top. Scroll with the mouse wheel, the arrow and
    page keys, or the bar on the right."""

    title = "Rankings"
    TOP, ROW_H = 92, 34
    COLUMNS = {"place": 40, "name": 110, "rating": 330}
    VIEW_RECT = pygame.Rect(470, 0, 110, 28)       # x and size; y set per row
    CHALLENGE_RECT = pygame.Rect(592, 0, 140, 28)

    def __init__(self, app):
        super().__init__(app)
        ladder(app)
        self.table = pygame.Rect(30, self.TOP, WIDTH - 60, HEIGHT - 110 - self.TOP)
        self.bar = pygame.Rect(self.table.right - 12, self.table.top, 12, self.table.height)
        self.dragging_bar = False
        self.playable, self.why_not = True, ""
        self.widgets = [
            ui.Button(BACK_RECT, "Back", self.back),
            ui.Button((160, HEIGHT - 56, 200, 40), "Ranking settings",
                      lambda: app.push(RankingSettingsScreen(app))),
            Confirm((380, HEIGHT - 56, 200, 40), "Start again", "Click again to start again",
                    lambda: app.ranking.reset()),
        ]
        self.show_you()

    # Scrolling

    def rows(self):
        return ladder(self.app).rows()

    def max_scroll(self):
        return max(0, len(self.rows()) * self.ROW_H - self.table.height)

    def scroll_to(self, pixels):
        self.scroll = max(0, min(self.max_scroll(), int(pixels)))

    def show_you(self):
        """Scroll so your row is in the middle of the table."""
        you = ladder(self.app).place() - 1
        self.scroll = 0
        self.scroll_to(you * self.ROW_H - self.table.height // 2 + self.ROW_H // 2)

    def thumb(self):
        total = len(self.rows()) * self.ROW_H
        if total <= self.table.height:
            return None
        height = max(30, self.bar.height * self.table.height // total)
        top = self.bar.top + (self.bar.height - height) * self.scroll // self.max_scroll()
        return pygame.Rect(self.bar.left, top, self.bar.width, height)

    def drag_bar(self, y):
        thumb = self.thumb()
        if thumb is not None:
            share = (y - self.bar.top - thumb.height / 2) / max(1, self.bar.height - thumb.height)
            self.scroll_to(share * self.max_scroll())

    # Input

    def row_at(self, pos):
        """(row, which button: "view", "challenge" or None) under pos, or (None, None)."""
        if not self.table.collidepoint(pos) or pos[0] >= self.bar.left:
            return None, None
        index = (pos[1] - self.table.top + self.scroll) // self.ROW_H
        rows = self.rows()
        if not 0 <= index < len(rows):
            return None, None
        row = rows[index]
        y = self.table.top + index * self.ROW_H - self.scroll + (self.ROW_H - self.VIEW_RECT.height) // 2
        for name, rect in (("view", self.VIEW_RECT), ("challenge", self.CHALLENGE_RECT)):
            if rect.move(0, y).collidepoint(pos):
                return row, name
        return row, None

    def can_challenge(self, number):
        return number is not None and self.playable and ladder(self.app).can_challenge(number)

    def handle(self, event):
        if super().handle(event):
            return True
        if event.type == pygame.MOUSEWHEEL:
            self.scroll_to(self.scroll - event.y * self.ROW_H * 2)
            return True
        if event.type == pygame.KEYDOWN:
            page = self.table.height - self.ROW_H
            moves = {pygame.K_UP: -self.ROW_H, pygame.K_DOWN: self.ROW_H,
                     pygame.K_PAGEUP: -page, pygame.K_PAGEDOWN: page}
            if event.key in moves:
                self.scroll_to(self.scroll + moves[event.key])
            elif event.key == pygame.K_HOME:
                self.scroll_to(0)
            elif event.key == pygame.K_END:
                self.scroll_to(self.max_scroll())
            else:
                return False
            return True
        if event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
            if self.bar.collidepoint(event.pos):
                self.dragging_bar = True
                self.drag_bar(event.pos[1])
                return True
            row, button = self.row_at(event.pos)
            if row is None:
                return False
            number = row[1]
            if button == "view":
                self.app.push(TeamViewScreen(self.app, number))
            elif button == "challenge" and self.can_challenge(number):
                self.app.push(RankedGameScreen(self.app, number))
            return True
        if event.type == pygame.MOUSEBUTTONUP and event.button == 1 and self.dragging_bar:
            self.dragging_bar = False
            return True
        if event.type == pygame.MOUSEMOTION and self.dragging_bar:
            self.drag_bar(event.pos[1])
            return True
        return False

    def update(self):
        self.playable, self.why_not = can_play_ranked()
        self.scroll_to(self.scroll)          # the table may have changed size

    # Drawing

    def draw(self, screen):
        super().draw(screen)
        board = ladder(self.app)
        header_y = self.TOP - 22
        for key, label in (("place", "#"), ("name", "Team"), ("rating", "Rating")):
            ui.text(screen, label, (self.COLUMNS[key], header_y), size=15, bold=True)
        ui.set_clip(screen, self.table)
        for index, (place, number, name, rating) in enumerate(self.rows()):
            top = self.table.top + index * self.ROW_H - self.scroll
            if top + self.ROW_H < self.table.top or top > self.table.bottom:
                continue
            band = pygame.Rect(self.table.left, top, self.bar.left - self.table.left - 4, self.ROW_H)
            if number is None:
                ui.gfx.rect(screen, config.HIGHLIGHT_ROW_COLOUR, band)
            elif index % 2:
                ui.gfx.rect(screen, config.STRIPE_COLOUR, band)
            middle = top + self.ROW_H // 2
            you = number is None
            ui.text(screen, f"#{place}", (self.COLUMNS["place"], middle), anchor="midleft", bold=you)
            ui.text(screen, name, (self.COLUMNS["name"], middle), anchor="midleft", bold=you)
            ui.text(screen, str(rating), (self.COLUMNS["rating"], middle), anchor="midleft", bold=you)
            y = top + (self.ROW_H - self.VIEW_RECT.height) // 2
            ui.draw_box(screen, self.VIEW_RECT.move(0, y), "View team", *ui.colours(), size=15)
            if not you:
                ui.draw_box(screen, self.CHALLENGE_RECT.move(0, y), "Challenge",
                            *ui.colours(self.can_challenge(number)), size=15)
        screen.set_clip(None)
        ui.gfx.rect(screen, config.STRIPE_COLOUR, self.bar, border_radius=6)
        thumb = self.thumb()
        if thumb is not None:
            ui.gfx.rect(screen, config.MID_GREY, thumb, border_radius=6)

        if not self.playable:
            line, colour = self.why_not, ui.ERROR_COLOUR
        elif board.at_top():
            line, colour = (f"You're #1 with {board.rating} points! There's nobody left to "
                            f"challenge.", ui.TEXT_COLOUR)
        else:
            line, colour = (f"You're #{board.place()} of {board.size + 1} with {board.rating} "
                            f"points. Challenge any team above you.", ui.FAINT_TEXT_COLOUR)
        ui.wrapped(screen, line, pygame.Rect(30, self.table.bottom + 6, WIDTH - 60, 40),
                   size=15, colour=colour)


class TeamViewScreen(Screen):
    """A team's players and their actions, before you challenge them.
    number: the computer team's number, or None for your own team. Every
    computer team plays as the Away team in config; you're the Home team."""

    def __init__(self, app, number):
        super().__init__(app)
        self.number = number
        self.team = config.HOME if number is None else config.AWAY
        self.board = Board(config.BOARD_COLS, config.BOARD_ROWS)
        for tile in self.board:
            if tile.player is not None and tile.player.team != self.team:
                tile.player = None
        own = [tile for tile in self.board if tile.player is not None]
        self.selected = own[0] if own else None
        self.hovered = None
        self.playable, self.why_not = True, ""
        w, h = 150, 38
        y = HEIGHT - h - 8
        self.widgets = [ui.Button((20, y, 120, h), "Back", self.back)]
        if number is not None:
            self.widgets.append(ui.Button((WIDTH - w - 20, y, w, h), "Challenge", self.challenge,
                                          enabled=self.can_challenge))

    def can_challenge(self):
        return self.playable and ladder(self.app).can_challenge(self.number)

    def challenge(self):
        self.app.pop()                                  # back to the table after the match
        self.app.push(RankedGameScreen(self.app, self.number))

    def update(self):
        self.playable, self.why_not = can_play_ranked()

    def handle(self, event):
        with render_module.sprite_drawing():
            return self.handle_event(event)

    def handle_event(self, event):
        if super().handle(event):
            return True
        if event.type == pygame.MOUSEMOTION:
            tile = tile_at_pixel(event.pos, self.board)
            self.hovered = tile if tile is not None and tile.player is not None else None
        elif event.type == pygame.MOUSEBUTTONDOWN and event.button == 1:
            tile = tile_at_pixel(event.pos, self.board)
            if tile is not None and tile.player is not None:
                self.selected = tile
                return True
        return False

    def heading(self):
        board = ladder(self.app)
        if self.number is None:
            return f"Your team ({config.TEAM_NAMES[self.team]}) - #{board.place()}, {board.rating} points"
        place = next(row[0] for row in board.rows() if row[1] == self.number)
        return (f"#{place} {board.team_name(self.number)} - {board.team_rating(self.number)} points"
                f" (plays as {config.TEAM_NAMES[self.team]})")

    def player_text(self, tile):
        player = tile.player
        role = "Goalkeeper" if getattr(player, "role", None) == "goalkeeper" else "Outfield player"
        if player.number is not None:
            role = f"#{player.number} {role.lower()}"
        facing = "right" if player.facing == RIGHT else "left"
        names = ", ".join(f"{i}. {name}" for i, name in enumerate(player.actions, 1))
        return f"{role}, facing {facing}: {names}"

    def preview(self):
        """What each result would do to you, or why you can't challenge."""
        board = ladder(self.app)
        if self.number is None:
            return "Click a player to see their actions."
        if not self.playable:
            return self.why_not
        if not board.can_challenge(self.number):
            return ("You're #1: there's nobody left to challenge." if board.at_top()
                    else "This team is below you: you can only challenge teams above you.")
        parts = []
        for result, label in (("win", "Win"), ("draw", "Draw"), ("loss", "Lose")):
            points = board.change(self.number, result)
            place = board.place_after(self.number, result)
            where = f"stay #{place}" if place == board.place() else f"to #{place}"
            parts.append(f"{label} {points:+} points ({where})")
        return "  |  ".join(parts)

    def draw(self, screen):
        with render_module.sprite_drawing():
            self.draw_page(screen)

    def draw_page(self, screen):
        screen.fill(config.BACKGROUND_COLOUR)
        renderer = self.app.renderer
        borders = {}
        if self.hovered is not None:
            borders[self.hovered.coord] = (config.MOVE_TARGET_COLOUR, config.BORDER_WIDTH)
        if self.selected is not None:
            borders[self.selected.coord] = (config.SELECTED_COLOUR, config.SELECTED_BORDER_WIDTH)
        renderer.draw_board(self.board, borders, ball=None)
        ui.text(screen, self.heading(), (10, 4), bold=True)
        shown = self.hovered or self.selected
        if shown is not None:
            ui.wrapped(screen, self.player_text(shown),
                       pygame.Rect(20, config.UI_POSITION[1] + 4, WIDTH - 40, 48), size=15)
        ui.wrapped(screen, self.preview(), pygame.Rect(160, HEIGHT - 44, WIDTH - 360, 40), size=15,
                   colour=ui.ERROR_COLOUR if not self.playable and self.number is not None
                   else ui.TEXT_COLOUR)
        for widget in self.widgets:
            widget.draw(screen)


class FastStepper(ui.Stepper):
    """A stepper with extra big-step buttons:  label ...  [--] [-] value [+] [++]"""

    def __init__(self, rect, label, get, set, step, big_step, low=None, high=None, show=str):
        super().__init__(rect, label, get, set, step, low, high, show)
        self.big_step = big_step
        h, gap = self.rect.height, 4
        self.big_plus = pygame.Rect(self.rect.right - h, self.rect.top, h, h)
        self.plus = self.big_plus.move(-h - gap, 0)
        self.value_rect = pygame.Rect(self.plus.left - 90, self.rect.top, 90, h)
        self.minus = pygame.Rect(self.value_rect.left - h, self.rect.top, h, h)
        self.big_minus = self.minus.move(-h - gap, 0)

    def handle(self, event):
        for rect, direction in ((self.big_minus, -1), (self.big_plus, 1)):
            if ui.clicked(event, rect):
                step, self.step = self.step, self.big_step
                self._change(direction)
                self.step = step
                return True
        return super().handle(event)

    def draw(self, screen):
        super().draw(screen)
        value = self.get()
        big = self.show(self.big_step)
        ui.draw_box(screen, self.big_minus, "-" + big,
                    *ui.colours(self.low is None or value > self.low), size=14)
        ui.draw_box(screen, self.big_plus, "+" + big,
                    *ui.colours(self.high is None or value < self.high), size=14)


class RankingSettingsScreen(Screen):
    """How big the ladder is and how far results move you. Changing the
    number of teams, the top rating or the points per place starts the
    ladder again."""

    title = "Ranking settings"

    def __init__(self, app):
        super().__init__(app)
        x, w, h = 60, 680, 34
        rows = iter(range(80, 600, 44))

        def setter(name):
            def set_value(value):
                setattr(config, name, value)
                settings.changed()
            return set_value

        def points(v):
            return f"{v:g}"

        def stepper(label, name, step, big, low, high, show=points):
            return FastStepper((x, next(rows), w, h), label, lambda: getattr(config, name),
                               setter(name), step, big, low, high, show)

        self.widgets = [
            stepper("Computer teams (starts the ladder again)", "RANKING_TEAMS", 1, 10, 1, 100),
            stepper("Top team's rating (starts again)", "RANKING_TOP_RATING", 50, 500, 0, 10000),
            stepper("Points between places (starts again)", "RANKING_POINTS_PER_PLACE", 1, 10, 1, 500),
            stepper("Win: share of the rating gap gained", "RANKING_WIN_SHARE", 0.05, 0.25, 0.0, 2.0,
                    percent),
            stepper("Win: fewest points gained", "RANKING_MIN_WIN", 1, 10, 0, 1000),
            stepper("Draw: share of the rating gap gained", "RANKING_DRAW_SHARE", 0.05, 0.25, 0.0, 1.0,
                    percent),
            stepper("Loss: most points lost (to a team just above)", "RANKING_LOSS_MAX", 1, 10, 0, 1000),
            stepper("Loss: rating gap that halves the loss", "RANKING_LOSS_HALF_GAP", 10, 100, 0, 10000),
            ui.Button(BACK_RECT, "Back", self.back),
        ]

    def examples(self):
        """What results would do against teams some places above you, as text.
        Places are points / points between places (from the bottom you can't
        actually drop any lower)."""
        sample = ranking_module.Ranking()
        size, per_place = sample.size, sample.per_place
        lines = ["Against a team this far above you (starting from the bottom):"]
        for n in dict.fromkeys((size, max(1, size - 19), 1)):
            above = size + 1 - n
            parts = []
            for result, label in (("win", "win"), ("draw", "draw"), ("loss", "lose")):
                points = sample.change(n, result)
                places = round(points / per_place)
                parts.append(f"{label} {points:+} pts ({places:+} place{'' if abs(places) == 1 else 's'})")
            lines.append(f"{above} place{'' if above == 1 else 's'} above: " + ",  ".join(parts))
        return "\n".join(lines)

    def draw(self, screen):
        super().draw(screen)
        ui.wrapped(screen, self.examples(), pygame.Rect(60, 438, WIDTH - 120, 100), size=15,
                   colour=ui.FAINT_TEXT_COLOUR)


def dark_mode_button(rect):
    """Switches dark mode on and off (kept by Save to config.py)."""
    def flip():
        theme.toggle()
        settings.changed()
    return ui.Button(rect, lambda: "Dark mode: " + ("On" if config.DARK_MODE else "Off"), flip,
                     active=lambda: config.DARK_MODE)


def grid_button(rect):
    """Shows and hides the hex grid on the pitch art (kept by Save to config.py)."""
    def flip():
        config.SHOW_GRID = not config.SHOW_GRID
        settings.changed()
    return ui.Button(rect, lambda: "Pitch grid: " + ("On" if config.SHOW_GRID else "Off"), flip,
                     active=lambda: config.SHOW_GRID)


def fullscreen_button(app, rect):
    """Switches fullscreen on and off (also F11; kept by Save to config.py)."""
    def flip():
        app.toggle_fullscreen()
        settings.changed()
    return ui.Button(rect, lambda: "Fullscreen: " + ("On" if config.FULLSCREEN else "Off"), flip,
                     active=lambda: config.FULLSCREEN)


class PauseScreen(Screen):
    """Over the match: Resume / Restart match / leave (back to the menu it's from) / Quit. The match
    (and the computer players) stop while it's open."""

    def __init__(self, app, game_screen):
        super().__init__(app)
        self.game_screen = game_screen
        w, h, gap = 240, 42, 10
        x = (WIDTH - w) // 2
        top = HEIGHT // 2 - 2 * (h + gap) - 6

        def row(i):
            return (x, top + i * (h + gap), w, h)

        self.widgets = [
            ui.Button(row(0), "Resume", self.back),
            ui.Button(row(1), "Restart match", self.restart),
            ui.Button(row(2), game_screen.leave_label, self.main_menu),
            dark_mode_button(row(3)),
            grid_button(row(4)),
            fullscreen_button(app, row(5)),
            ui.Button(row(6), "Quit", app.quit),
        ]
        self.panel = pygame.Rect(0, 0, w + 60, 7 * (h + gap) + 80)
        self.panel.midtop = (WIDTH // 2, top - 60)

    def restart(self):
        self.game_screen.restart()
        self.app.pop()

    def main_menu(self):
        self.app.pop()   # this
        self.app.pop()   # the match

    @property
    def under(self):
        return self.game_screen

    def draw(self, screen):
        self.game_screen.draw(screen)
        shade_screen(screen)
        self.draw_panel(screen)

    def draw_panel(self, screen):
        ui.gfx.rect(screen, config.FULL_TIME_PANEL_COLOUR, self.panel,
                         border_radius=config.BUTTON_RADIUS * 2)
        ui.text(screen, "Paused", (WIDTH // 2, self.panel.top + 16), 32, anchor="midtop")
        for widget in self.widgets:
            widget.draw(screen)
