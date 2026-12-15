"""Records the Python game's widgets for the C# tests: pictures of a page with every kind of widget on it
at several window sizes, text measurements, and what a long run of random input does to them.

Run from the project folder:
  python tests/recording/record_ui.py reference/python tests/FootballGame.Tests/Data
"""
import json, os, random, sys
sys.dont_write_bytecode = True
os.environ["SDL_VIDEODRIVER"] = "dummy"
ref, out = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
sys.path.insert(0, ref)
os.chdir(ref)
import pygame
import config, main, menu, theme, ui

pygame.init()
K = pygame


class WidgetPage(menu.Screen):
    title = "Widgets & things"

    def __init__(self, app):
        super().__init__(app)
        self.values = {"int": 3, "chance": 0.45, "choice": "ai", "grid": True, "on": False, "text": "Hello", "clicks": 0}
        v = self.values

        def setter(name):
            return lambda value: v.__setitem__(name, value)

        def click():
            v["clicks"] += 1
        self.list = menu.ScrollList((560, 300, 200, 150), 34, lambda: 11)
        self.short = menu.ScrollList((560, 470, 200, 60), 20, lambda: 3)
        self.box = ui.TextBox((40, 300, 300, 36), lambda: v["text"], setter("text"))
        self.widgets = [
            ui.Button((40, 80, 150, 34), "Plain", click),
            ui.Button((200, 80, 150, 34), "Disabled", click, enabled=lambda: False),
            ui.Button((360, 80, 150, 34), lambda: f"Clicks {v['clicks']}", click, active=lambda: v["clicks"] % 2 == 1),
            ui.Button((520, 80, 120, 34), "A label much too long to fit", click),
            ui.Button((650, 80, 120, 26), "Small", click, size=13),
            ui.Stepper((40, 130, 520, 36), "Whole number", lambda: v["int"], setter("int"), 1, 0, 9),
            ui.Stepper((40, 172, 520, 36), "Chance", lambda: v["chance"], setter("chance"), 0.05, 0.0, 1.0, menu.percent),
            ui.Stepper((570, 172, 220, 30), "Off", lambda: 2, setter("int"), enabled=lambda: False),
            ui.Choice((40, 214, 520, 36), "Played by", [("human", "Human"), ("ai", "Computer")],
                      lambda: v["choice"], setter("choice")),
            ui.Choice((40, 256, 520, 36), "", [(True, "Show"), (False, "Hide")], lambda: v["grid"], setter("grid"), 60),
            ui.Toggle((570, 214, 120, 36), "Toggle", lambda: v["on"], setter("on")),
            self.box, self.list, self.short,
        ]
        self.list.draw = self.draw_list
        self.short.draw = lambda screen: self.short.draw_bar(screen)

    def draw_list(self, screen):
        ui.set_clip(screen, self.list.rect)
        for index in range(11):
            top = self.list.row_top(index)
            ui.gfx.rect(screen, config.STRIPE_COLOUR, (560, top, 180, 30), border_radius=6)
            ui.text(screen, menu.fit(f"Row {index} is quite long to fit", 160, 15, index % 2 == 0), (568, top + 5),
                    size=15, bold=index % 2 == 0)
        screen.set_clip(None)
        self.list.draw_bar(screen)

    def draw(self, screen):
        super().draw(screen)
        tags = list(config.TAG_COLOURS)
        ui.draw_tag_pills(screen, tags, (40, 360))
        ui.draw_tag_pills(screen, tags[:3], (540, 390), size=14, anchor="midright", faded=True)
        ui.draw_tag_pill(screen, (40, 380, 70, 22), "pass", 14, outline=True)
        ui.draw_tag_pill(screen, (120, 380, 70, 22), "")
        ui.wrapped(screen, "Some longer text that has to wrap.\nAnd a second paragraph, which doesn't all fit in the "
                           "space that there is for it here: \"AVATAR To.\"", pygame.Rect(40, 410, 300, 80), 16,
                   config.ERROR_COLOUR)
        ui.gfx.circle(screen, config.BALL_COLOUR, (400, 450), 8)
        ui.gfx.circle(screen, config.BLACK, (400, 450), 8, 1)
        ui.gfx.circle(screen, config.RED, (440, 450), 12, 3)
        ui.gfx.polygon(screen, config.BLUE, [(380, 490), (400.5, 480.2), (421, 490), (421, 513), (400.5, 523), (380, 513)])
        ui.gfx.polygon(screen, config.YELLOW, [(440, 490), (460, 480), (481, 490), (481, 513), (460, 523), (440, 513)], 3)
        ui.gfx.line(screen, config.RED, (40, 560), (200, 530), 2)
        ui.gfx.lines(screen, config.BLUE, True, [(220, 560), (300, 530), (340, 570)], 1)
        ui.text(screen, "Bold, centred", (460, 560), 26, config.BLUE, "center", bold=True)


def page(size):
    pygame.display.set_mode(size)
    app = main.App(pygame.display.get_surface())
    app.push(WidgetPage(app))
    return app


def picture(app, name):
    app.update()
    app.paint(app.stack[-1])
    pygame.image.save(app.screen, os.path.join(out, "ui", name + ".png"))


os.makedirs(os.path.join(out, "ui"), exist_ok=True)
config.DARK_MODE = False
theme.apply(fresh=True)
for size in ((1920, 1009), (1280, 720), (800, 600)):
    picture(page(size), f"widgets_{size[0]}")
app = page((1920, 1009))
app.push(menu.NoteScreen(app, "Add a timestamp", "A note", lambda text: None, app.stack[-1]))
picture(app, "note")
theme.set_dark(True)
picture(app, "note_dark")
app = page((1500, 900))
picture(app, "widgets_dark")
app.stack = [menu.MainMenu(app)]
picture(app, "main_menu_dark")
theme.set_dark(False)

# Random input, aimed mostly at the widgets
rng = random.Random(3)
app = page((1280, 720))
top = app.stack[0]
keys = {"Enter": K.K_RETURN, "Escape": K.K_ESCAPE, "Backspace": K.K_BACKSPACE, "Up": K.K_UP, "Down": K.K_DOWN,
        "PageUp": K.K_PAGEUP, "PageDown": K.K_PAGEDOWN, "Space": K.K_SPACE}
targets = [(90 + 160 * i, 97) for i in range(5)] + [(396, 148), (542, 148), (396, 190), (542, 190), (420, 232), (520, 232),
           (470, 274), (540, 274), (630, 232), (100, 318), (100, 318), (754, 320), (754, 380), (754, 440), (600, 350),
           (750, 500), (5, 5)]
top.back = lambda: None
record = []
for _ in range(3000):
    kind = rng.choice(["down", "down", "up", "move", "wheel", "key", "key", "text"])
    x, y = rng.choice(targets)
    x, y = x + rng.randint(-20, 20), y + rng.randint(-20, 20)
    pos = (round(x * 1.2 + 160), round(y * 1.2))
    step = {"kind": kind}
    if kind in ("down", "up"):
        step.update(pos=pos, button=rng.choice([1, 1, 1, 1, 3]))
        event = K.event.Event(K.MOUSEBUTTONDOWN if kind == "down" else K.MOUSEBUTTONUP, pos=pos, button=step["button"])
    elif kind == "move":
        step.update(pos=pos)
        event = K.event.Event(K.MOUSEMOTION, pos=pos, rel=(0, 0), buttons=(0, 0, 0))
    elif kind == "wheel":
        step.update(wheel=rng.choice([-2, -1, 1, 3]))
        event = K.event.Event(K.MOUSEWHEEL, x=0, y=step["wheel"])
    elif kind == "key":
        step.update(key=rng.choice(list(keys)))
        event = K.event.Event(K.KEYDOWN, key=keys[step["key"]], mod=0, unicode="")
    else:
        step.update(text=rng.choice(["a", "B", " ", "\u00e9", "7"]))
        event = K.event.Event(K.TEXTINPUT, text=step["text"])
    app.dispatch(event)
    thumb = top.list.thumb()
    step["after"] = [*top.values.values(), top.box.editing, top.box.draft, top.list.scroll, top.list.dragging, thumb.top,
                     top.short.scroll, top.list.row_at((600, 333)), top.list.row_top(2)]
    record.append(step)

# Text sizes, in layout units
texts = ["Football Board Game", "AVATAR To. Ty 12.5%", "Save to settings.json", "office fi ffl", "j", "A", " ", "",
         "\u2026\u00e9\u00fc caf\u00e9 'x' \"q\"", "#10 - 3 [x]|", "Home: human, Away: AI (ranked vs Team 37)"]
sizes = []
for scale in (1, 1.2, 1.6816666, 2.3):
    with ui.view(scale):
        for size in (10, 12, 14, 15, 16, 18, 20, 26, 32, 40):
            for bold in (False, True):
                f = ui.font(size, bold)
                sizes.append([scale, size, bold, f.get_height(), f.get_linesize(), [f.size(t) for t in texts]])
json.dump({"input": record, "texts": texts, "sizes": sizes}, open(os.path.join(out, "ui.json"), "w", newline="\n"),
          separators=(",", ":"))
print(len(record), "events,", len(sizes) * len(texts), "text sizes")
