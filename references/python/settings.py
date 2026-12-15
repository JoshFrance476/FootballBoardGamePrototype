"""Changing config while the program runs, for the menu's editors.

The editors change the values in the config module directly, so the rest of
the game sees them straight away. Nothing is written to disk until
save_to_config() is called; revert() reloads config.py and drops every edit.
"""
import ast
import copy
import importlib
import json
import math
import os
import random
import re
from collections import deque

import actions as actions_module
import ai
import config
import sprites
import theme
from board import shift_top
from hex_math import (RIGHT, hex_distance, hex_to_pixel, neighbours, rectangle_coords, row_is_short,
                      row_start)

CONFIG_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "config.py")

# Every setting the menu can change, in the order they're written back.
EDITABLE = [
    "TURNS_PER_TEAM", "CONTROLLERS", "TEAM_SHIRTS", "ACTIONS_PER_TURN", "AI_ENGINE", "AI_PLAN_SECONDS", "AI_THINK_SECONDS",
    "AI_MOVE_DELAY", "BOARD_COLS", "BOARD_ROWS", "KEEPER_BOX_RADIUS", "TACKLE_CHANCE",
    "START_POSSESSION_ACTIONS", "TACKLE_POSSESSION_ACTIONS", "RECEIVE_POSSESSION_ACTIONS",
    "INTERCEPT_CHANCE", "LOFTED_MISS_CHANCE", "ACTION_SLOTS", "ACTION_PRESETS",
    "SHIFTED_ROWS",
    "KEEPER_SAVE_CHANCE", "SHOT_CHANCE", "ACTIONS", "BASE_ACTIONS", "KEEPER_BASE_ACTIONS",
    "INITIAL_SETUP", "INITIAL_BALL",
    "DARK_MODE", "FULLSCREEN", "SHOW_GRID",
    "RANKING_TEAMS", "RANKING_TOP_RATING", "RANKING_POINTS_PER_PLACE", "RANKING_WIN_SHARE",
    "RANKING_MIN_WIN", "RANKING_DRAW_SHARE", "RANKING_LOSS_MAX", "RANKING_LOSS_HALF_GAP",
]

# Keys of an action, in the order they're written out
ACTION_KEY_ORDER = ["requires", "self", "ball", "lofted", "turn", "face_movement",
                    "shoot", "shove", "tags"]

_saved = {}   # EDITABLE values as they are in config.py


def _remember_saved(names=None):
    """Note the current values as saved: all of EDITABLE, or just names."""
    if names is None:
        _saved.clear()
        names = EDITABLE
    _saved.update({name: copy.deepcopy(getattr(config, name)) for name in names})


_remember_saved()


# --- Shirt numbers ---

NUMBERS = range(1, 100)


def valid_number(value):
    return isinstance(value, int) and not isinstance(value, bool) and value in NUMBERS


def free_number(team, rng=random):
    """A random shirt number nobody in team has yet (None if all 99 are taken)."""
    used = {e.get("number") for e in config.INITIAL_SETUP[team]}
    free = [n for n in NUMBERS if n not in used]
    return rng.choice(free) if free else None


def assign_numbers():
    """Give every player without a valid shirt number (or with a teammate's)
    a random free one. These count as unsaved changes until Save to config.py."""
    for team, entries in config.INITIAL_SETUP.items():
        seen = set()
        for entry in entries:
            number = entry.get("number")
            if valid_number(number) and number not in seen:
                seen.add(number)
            else:
                entry.pop("number", None)
        for entry in entries:
            if "number" not in entry:
                number = free_number(team)
                if number is not None:
                    entry["number"] = number


def assign_looks():
    """Give every player a random base, head, features and hair (one of each part
    that has pictures) if they haven't one, or theirs isn't there any more.
    These count as unsaved changes until Save to config.py."""
    for entries in config.INITIAL_SETUP.values():
        for entry in entries:
            fill_look(entry)


def fill_look(entry):
    """Pick anything missing from one player's look."""
    look = dict(entry.get("look") or {})
    for part, folder in sprites.LOOK_PARTS:
        choices = sprites.names(folder)
        if choices and look.get(part) not in choices:
            look[part] = random.choice(choices)
    if look:
        entry["look"] = look


def set_number(team, entry, number):
    """Give entry this shirt number; a teammate who had it gets entry's old one."""
    if not valid_number(number):
        raise ValueError("Shirt numbers go from 1 to 99")
    for other in config.INITIAL_SETUP[team]:
        if other is not entry and other.get("number") == number:
            if "number" in entry:
                other["number"] = entry["number"]
            else:
                other.pop("number")
    entry["number"] = number
    changed()


assign_numbers()
assign_looks()


def has_unsaved_changes():
    return any(getattr(config, name) != _saved[name] for name in EDITABLE)


def set_action_slots(count):
    """Change how many slots every player has; anyone with more is trimmed."""
    config.ACTION_SLOTS = count
    for _, entry in all_entries():
        if len(entry.get("slots", [])) > count:
            set_slots(entry, entry["slots"])     # trims to fit
    changed()


def changed():
    """Call after any edit, so caches built from the old values are dropped."""
    ai.clear_caches()


def revert():
    """Throw away every edit: reload config.py."""
    importlib.reload(config)
    actions_module.apply_config_defaults()
    theme.apply(fresh=True)
    _remember_saved()
    assign_numbers()
    assign_looks()
    changed()


# --- Pitch geometry ---

def to_offset(coord):
    """Axial (q, r) -> (column, row), column counted from each row's left end."""
    q, r = coord
    return q - row_start(r, shift_top()), r


def from_offset(col, row):
    return col + row_start(row, shift_top()), row


def row_length(row, cols=None):
    """Tiles in a row: the shifted rows have one fewer, so the pitch is symmetric."""
    cols = config.BOARD_COLS if cols is None else cols
    return cols - row_is_short(row, shift_top())


def pitch_coords(cols=None, rows=None):
    cols = config.BOARD_COLS if cols is None else cols
    rows = config.BOARD_ROWS if rows is None else rows
    return rectangle_coords(cols, rows, shift_top())


def goals(cols=None, rows=None):
    """{"left": coord, "right": coord}, as board.Board works them out."""
    rows = config.BOARD_ROWS if rows is None else rows
    middle_row = sorted(c for c in pitch_coords(cols, rows) if c[1] == rows // 2)
    return {"left": middle_row[0], "right": middle_row[-1]}


def own_goal(team, cols=None, rows=None):
    attacked = config.ATTACKING_GOAL[team]
    return goals(cols, rows)["left" if attacked == "right" else "right"]


def centre_spot(cols=None, rows=None):
    """The middle tile of the middle row (the left of the two middle tiles
    when that row has an even number)."""
    cols = config.BOARD_COLS if cols is None else cols
    rows = config.BOARD_ROWS if rows is None else rows
    row = rows // 2
    return from_offset((row_length(row, cols) - 1) // 2, row)


def mirror(coord, cols=None):
    """The tile in the same place on the other half (left <-> right)."""
    col, row = to_offset(coord)
    return from_offset(row_length(row, cols) - 1 - col, row)


def nearest_free(coord, taken, cols=None, rows=None, allowed=None):
    """coord if it's on the board and free, else the closest tile that is
    (and passes allowed(tile), if given)."""
    board = set(pitch_coords(cols, rows))
    if coord not in board:
        coord = min(board, key=lambda c: (hex_distance(c, coord), c))
    seen, queue = {coord}, deque([coord])
    while queue:
        current = queue.popleft()
        if current not in taken and (allowed is None or allowed(current)):
            return current
        for n in sorted(neighbours(current)):
            if n in board and n not in seen:
                seen.add(n)
                queue.append(n)
    return None   # the board is full


def all_entries():
    """[(team, entry)] for every player in config.INITIAL_SETUP."""
    return [(team, entry) for team, entries in config.INITIAL_SETUP.items() for entry in entries]


# --- Pitch and formation edits ---

def stretch(index, old_count, new_count):
    """Scale an index about the middle, rounding halves towards the middle
    so mirror-image positions stay mirror images."""
    old_mid, new_mid = (old_count - 1) / 2, (new_count - 1) / 2
    x = new_mid + (index - old_mid) * (new_count - 1) / max(old_count - 1, 1)
    if x - math.floor(x) == 0.5:
        x = math.floor(x) if x > new_mid else math.ceil(x)
    return min(max(round(x), 0), new_count - 1)


def set_shifted_rows(value):
    """Switch which rows are shifted ("top" or "second"), moving each player to
    the matching place in their row (keepers to their goal, the ball to the
    centre spot), so the formation keeps its shape and stays symmetric."""
    if value == config.SHIFTED_ROWS:
        return
    old = [(team, entry, to_offset(entry["position"]), row_length(entry["position"][1]))
           for team, entry in all_entries()]
    config.SHIFTED_ROWS = value
    taken = set()
    for team, entry, _, _ in old:
        if entry.get("role") == "goalkeeper":
            entry["position"] = nearest_free(own_goal(team), taken)
            taken.add(entry["position"])
    for team, entry, (col, row), old_length in old:
        if entry.get("role") != "goalkeeper":
            new_col = stretch(col, old_length, row_length(row))
            entry["position"] = nearest_free(from_offset(new_col, row), taken)
            taken.add(entry["position"])
    config.INITIAL_BALL = centre_spot()
    changed()


def resize_pitch(cols, rows):
    """Change the pitch size, stretching the starting positions to fit.
    Keepers go to their goal tile and the ball to the centre spot."""
    old_cols, old_rows = config.BOARD_COLS, config.BOARD_ROWS

    def scale(coord):
        col, row = to_offset(coord)
        new_row = stretch(row, old_rows, rows)
        new_col = stretch(col, row_length(row, old_cols), row_length(new_row, cols))
        return from_offset(new_col, new_row)

    taken = set()
    keepers = [(t, e) for t, e in all_entries() if e.get("role") == "goalkeeper"]
    for team, entry in keepers:
        entry["position"] = nearest_free(own_goal(team, cols, rows), taken, cols, rows)
        taken.add(entry["position"])
    for team, entry in all_entries():
        if entry.get("role") != "goalkeeper":
            entry["position"] = nearest_free(scale(entry["position"]), taken, cols, rows)
            taken.add(entry["position"])
    config.BOARD_COLS, config.BOARD_ROWS = cols, rows
    config.INITIAL_BALL = centre_spot(cols, rows)
    changed()


def mirror_home_to_away():
    """Make Away's formation a mirror image of Home's (same actions and roles;
    each Away player gets a random look of their own)."""
    away = []
    for entry in config.INITIAL_SETUP[config.HOME]:
        new = dict(entry)
        for key in ("slots", "actions"):
            if isinstance(entry.get(key), list):
                new[key] = list(entry[key])     # its own copy
        new["position"] = mirror(entry["position"])
        if "facing" in entry:
            new["facing"] = config.LEFT if entry["facing"] == config.RIGHT else config.RIGHT
        new.pop("look", None)               # not Home's twins: a look of their own
        fill_look(new)
        away.append(new)
    config.INITIAL_SETUP[config.AWAY] = away
    changed()


def player_at(coord):
    """(team, entry) of the player starting on coord, or None."""
    for team, entry in all_entries():
        if entry["position"] == coord:
            return team, entry
    return None


def in_own_half(team, coord):
    """True if coord is in team's own half: wholly short of the halfway line
    (a tile the line runs through counts as on it, so not allowed)."""
    xs = [hex_to_pixel(q, r, 1)[0] for q, r in pitch_coords()]
    middle = (min(xs) + max(xs)) / 2
    x = hex_to_pixel(*coord, 1)[0]
    if config.TEAM_FACING[team] == RIGHT:         # attacking right: their half is the left
        return x < middle - 1e-6
    return x > middle + 1e-6


def add_player(team, own_half=False):
    """Add an outfield player on the free tile nearest the middle of team's
    half (with own_half, never on or past the halfway line)."""
    goal = own_goal(team)
    spot = centre_spot()
    middle = ((goal[0] + spot[0]) // 2, spot[1])
    taken = {entry["position"] for _, entry in all_entries()}
    allowed = (lambda c: in_own_half(team, c)) if own_half else None
    coord = nearest_free(middle, taken, allowed=allowed)
    if coord is None:
        return None
    entry = {"slots": [], "position": coord}
    number = free_number(team)
    if number is not None:
        entry["number"] = number
    fill_look(entry)
    config.INITIAL_SETUP[team].append(entry)
    changed()
    return entry


def remove_player(entry):
    for entries in config.INITIAL_SETUP.values():
        if any(e is entry for e in entries):
            entries[:] = [e for e in entries if e is not entry]
    changed()


def set_keeper(team, entry, keeper):
    """Make entry team's goalkeeper (any other keeper on the team becomes
    outfield) or an outfield player. Their base actions change with it
    (KEEPER_BASE_ACTIONS / BASE_ACTIONS); their slots stay."""
    if keeper:
        for other in config.INITIAL_SETUP[team]:
            if other.get("role") == "goalkeeper":
                other.pop("role")
        entry["role"] = "goalkeeper"
    else:
        entry.pop("role", None)
    changed()


# --- One player's action slots ---

def slots(entry):
    """The player's slots list (made, empty, if they have none yet: an old-style
    entry with an "actions" list switches to base actions + slots)."""
    if "slots" not in entry:
        entry.pop("actions", None)
        entry["slots"] = []
    return entry["slots"]


def set_slots(entry, names):
    """Fill the player's slots with names, in order: no repeats, nothing
    that's already one of their base actions, at most ACTION_SLOTS."""
    from board import base_actions
    base = base_actions(entry)
    packed = []
    for name in names:
        if name in config.ACTIONS and name not in base and name not in packed:
            packed.append(name)
    slots(entry)[:] = packed[:config.ACTION_SLOTS]
    changed()


def copy_slots_to_teammates(team, entry):
    """Give the player's slots to their teammates of the same kind: outfield
    players to the other outfield players, a keeper to any other keeper."""
    keeper = entry.get("role") == "goalkeeper"
    for other in config.INITIAL_SETUP[team]:
        if other is not entry and (other.get("role") == "goalkeeper") == keeper:
            set_slots(other, list(slots(entry)))
    changed()


def matching_player(team, entry):
    """The player on the other team who matches entry: the one on the mirror
    image of their starting tile, or else the one in the same place in the
    team's list. None if there isn't one."""
    other = config.AWAY if team == config.HOME else config.HOME
    target = mirror(entry["position"])
    for candidate in config.INITIAL_SETUP[other]:
        if tuple(candidate["position"]) == tuple(target):
            return other, candidate
    index = next(i for i, e in enumerate(config.INITIAL_SETUP[team]) if e is entry)
    entries = config.INITIAL_SETUP[other]
    return (other, entries[index]) if index < len(entries) else None


def mirror_slots(team, entry):
    """Copy the player's slots to the matching player on the other team.
    Returns that (team, entry), or None if there's no match."""
    match = matching_player(team, entry)
    if match is not None:
        set_slots(match[1], list(slots(entry)))
    return match


# --- Action edits ---

ACTION_LISTS = ["BASE_ACTIONS", "KEEPER_BASE_ACTIONS"]


def _name_lists():
    """Every list of action names: the base lists plus every player's slots
    (or old-style "actions" list)."""
    lists = [getattr(config, name) for name in ACTION_LISTS]
    lists += [names for names in config.ACTION_PRESETS.values() if isinstance(names, list)]
    for _, entry in all_entries():
        for key in ("slots", "actions"):
            names = entry.get(key)
            if isinstance(names, list) and not any(names is existing for existing in lists):
                lists.append(names)
    return lists


# --- Action presets: named lists of slot actions to give players ---

def preset_name_error(name, ignore=None):
    """Why name can't be used for a preset (ignore: a preset being renamed), or None."""
    if not name:
        return "A preset needs a name"
    if name != ignore and name in config.ACTION_PRESETS:
        return f"There's already a preset called {name!r}"
    return None


def save_preset(name, entry):
    """Save entry's slot actions as a new preset. Returns an error message or None."""
    name = name.strip()
    error = preset_name_error(name)
    if error:
        return error
    config.ACTION_PRESETS[name] = list(slots(entry))
    changed()
    return None


def overwrite_preset(name, entry):
    config.ACTION_PRESETS[name] = list(slots(entry))
    changed()


def rename_preset(old, new):
    """Rename a preset, keeping its place in the list. Returns an error message or None."""
    new = new.strip()
    error = preset_name_error(new, ignore=old)
    if error:
        return error
    config.ACTION_PRESETS = {(new if name == old else name): names
                             for name, names in config.ACTION_PRESETS.items()}
    changed()
    return None


def delete_preset(name):
    config.ACTION_PRESETS.pop(name, None)
    changed()


def apply_preset(entry, name):
    """Fill entry's slots from a preset (a copy). Returns the preset's actions
    that didn't go in: the player's base actions, or ones past ACTION_SLOTS."""
    wanted = list(config.ACTION_PRESETS[name])
    set_slots(entry, wanted)
    return [n for n in wanted if n not in slots(entry)]


def unused_action_name(base="new action"):
    """base, or base 2, base 3... whichever isn't an action yet."""
    name, n = base, 1
    while name in config.ACTIONS:
        n += 1
        name = f"{base} {n}"
    return name


def action_name_error(name):
    """Why name can't be a new action's name, or None."""
    if not name.strip():
        return "A name can't be empty"
    if name.strip() in config.ACTIONS:
        return f"There's already an action called {name.strip()!r}"
    return None


def new_action(name=None, action=None):
    """Add an action (empty unless given) and return its name: an unused
    "new action N" unless a name is given."""
    name = name.strip() if name else unused_action_name()
    config.ACTIONS[name] = dict(action or {})
    changed()
    return name


def duplicate_action(name):
    """Copy an action, destinations and all, as "<name> copy" (or copy 2...),
    placed right after it. Returns the new name."""
    new = unused_action_name(f"{name} copy")
    copied = copy.deepcopy(config.ACTIONS[name])
    items = []
    for key, value in config.ACTIONS.items():
        items.append((key, value))
        if key == name:
            items.append((new, copied))
    config.ACTIONS = dict(items)
    changed()
    return new


def rename_action(old, new):
    """Rename an action everywhere it's used. Returns an error message or None."""
    new = new.strip()
    if not new:
        return "A name can't be empty"
    if new != old and new in config.ACTIONS:
        return f"There's already an action called {new!r}"
    config.ACTIONS = {(new if name == old else name): action
                      for name, action in config.ACTIONS.items()}
    for names in _name_lists():
        names[:] = [new if name == old else name for name in names]
    changed()
    return None


def delete_action(name):
    config.ACTIONS.pop(name, None)
    for names in _name_lists():
        names[:] = [n for n in names if n != name]
    changed()


def offsets_of(action, key):
    """An action's "self" or "ball" offsets as a list ([] for none or "with_player")."""
    value = action.get(key)
    if value is None or value == "with_player":
        return []
    return list(value) if isinstance(value, list) else [value]


def set_offsets(action, key, offsets):
    """Store offsets the way config.py writes them: a single offset on its
    own, several as a list. No "self" offsets removes the key; no "ball"
    offsets leaves an empty list (the action can't be used until it has some)."""
    if len(offsets) == 1:
        action[key] = offsets[0]
    elif offsets or key == "ball":
        action[key] = list(offsets)
    else:
        action.pop(key, None)
    changed()


# --- Writing config.py ---

TEAM_NAMES_IN_SOURCE = {config.HOME: "HOME", config.AWAY: "AWAY"}


def lit(value):
    """Python source for a plain value, in config.py's style."""
    if isinstance(value, bool) or value is None:
        return repr(value)
    if isinstance(value, str):
        return json.dumps(value)
    if isinstance(value, float):
        return repr(round(value, 4))
    if isinstance(value, int):
        return repr(value)
    if isinstance(value, tuple):
        return "(" + ", ".join(lit(v) for v in value) + ("," if len(value) == 1 else "") + ")"
    if isinstance(value, list):
        return "[" + ", ".join(lit(v) for v in value) + "]"
    if isinstance(value, dict):
        return "{" + ", ".join(f"{lit(k)}: {lit(v)}" for k, v in value.items()) + "}"
    raise TypeError(f"Can't write {value!r} to config.py")


def team_key(team):
    return TEAM_NAMES_IN_SOURCE.get(team, lit(team))


def facing_name(facing):
    return "RIGHT" if facing == config.RIGHT else "LEFT"


def wrap_list(prefix, items, width=95):
    """`prefix[...]` with the items wrapped onto continuation lines."""
    lines, line = [], prefix + "["
    indent = " " * len(line)
    for i, item in enumerate(items):
        text = lit(item) + (", " if i < len(items) - 1 else "")
        if len(line + text.rstrip()) > width and line.strip() not in ("", prefix.strip() + "["):
            lines.append(line.rstrip())
            line = indent
        line += text
    lines.append(line + "]")
    return "\n".join(lines)


def comments_by_key(old_lines):
    """({key source text: trailing comment}, {key source text: [comment lines
    above it]}) for the top-level entries (4-space indent) of a multi-line
    dict, so rewriting it keeps their comments."""
    trailing, above, pending = {}, {}, []
    for line in old_lines:
        if line.startswith("    #"):
            pending.append(line)
            continue
        match = re.match(r'^    (\S[^:#]*?)\s*:', line)
        if match and not line.startswith("     "):
            key = match.group(1)
            comment = re.search(r'(#[^"]*)$', line)
            if comment:
                trailing[key] = comment.group(1)
            if pending:
                above[key] = pending
        if not line.startswith("     "):
            pending = []
    return trailing, above


def with_comment(line, comment, column=32):
    if not comment:
        return line
    return line + " " * max(2, column - len(line)) + comment


def format_chance_table(name, table, old_lines):
    comments, _ = comments_by_key(old_lines)
    lines = [f"{name} = {{"]
    for key, value in table.items():
        lines.append(with_comment(f"    {lit(key)}: {lit(value)},", comments.get(lit(key)), 14))
    return "\n".join(lines + ["}"])


def format_actions(old_lines):
    comments, above = comments_by_key(old_lines)
    lines = ["ACTIONS = {"]
    for name, action in config.ACTIONS.items():
        lines += above.get(lit(name), [])
        lines.append(with_comment(f"    {lit(name)}: {{", comments.get(lit(name))))
        keys = [k for k in ACTION_KEY_ORDER if k in action] + \
               [k for k in action if k not in ACTION_KEY_ORDER]
        for key in keys:
            lines.append(f"        {lit(key)}: {lit(action[key])},")
        lines.append("    },")
    return "\n".join(lines + ["}"])


def actions_source(names):
    """An old-style "actions" list, written out in full (the shared lists it
    may have named aren't saved any more)."""
    return lit(list(names))


def format_setup(old_lines):
    # Keep each player's comment if they still start where they did
    comments = {}
    for line in old_lines:
        match = re.search(r'"position":\s*(\(\s*-?\d+\s*,\s*-?\d+\s*\)).*?(#.*)$', line)
        if match:
            comments[ast.literal_eval(match.group(1))] = match.group(2)
    team_comments, _ = comments_by_key(old_lines)
    lines = ["INITIAL_SETUP = {"]
    for team, entries in config.INITIAL_SETUP.items():
        lines.append(with_comment(f"    {team_key(team)}: [", team_comments.get(team_key(team)), 62))
        for entry in entries:
            if "slots" in entry or "actions" not in entry:
                first = f'"slots": {lit(list(entry.get("slots", [])))}'
            else:
                first = f'"actions": {actions_source(entry["actions"])}'
            parts = [first, f'"position": {lit(tuple(entry["position"]))}']
            if "number" in entry:
                parts.insert(0, f'"number": {lit(entry["number"])}')
            if "role" in entry:
                parts.append(f'"role": {lit(entry["role"])}')
            if "facing" in entry:
                parts.append(f'"facing": {facing_name(entry["facing"])}')
            extra = [f"{lit(k)}: {lit(v)}" for k, v in entry.items()
                     if k not in ("number", "slots", "actions", "position", "role", "facing")]
            line = "        {" + ", ".join(parts + extra) + "},"
            lines.append(with_comment(line, comments.get(tuple(entry["position"])), 62))
        lines.append("    ],")
    return "\n".join(lines + ["}"])


def format_setting(name, old_lines):
    value = getattr(config, name)
    if name == "ACTIONS":
        return format_actions(old_lines)
    if name == "INITIAL_SETUP":
        return format_setup(old_lines)
    if name in ("TACKLE_CHANCE", "SHOT_CHANCE", "KEEPER_SAVE_CHANCE"):
        return format_chance_table(name, value, old_lines)
    if name == "ACTION_PRESETS":
        if not value:
            return f"{name} = {{}}"
        rows = [wrap_list(f"    {lit(preset)}: ", list(names)) + "," for preset, names in value.items()]
        return "\n".join([f"{name} = {{"] + rows + ["}"])
    if name in ("CONTROLLERS", "TEAM_SHIRTS", "ACTIONS_PER_TURN"):
        return f"{name} = {{" + ", ".join(f"{team_key(t)}: {lit(c)}"
                                          for t, c in value.items()) + "}"
    if name in ACTION_LISTS:
        return wrap_list(f"{name} = ", list(value))
    return f"{name} = {lit(value)}"


def save_to_config(path=None, only=None, backup=True):
    """Write every edited setting (or just those in only) back into
    config.py, replacing just those assignments so the rest of the file
    (comments included) stays as it is. The previous file is kept as
    config.py.bak unless backup is False. Returns the names written."""
    path = path or CONFIG_PATH
    with open(path, encoding="utf-8") as f:
        source = f.read()
    on_disk = {}
    exec(compile(source, path, "exec"), on_disk)
    names = [n for n in (only if only is not None else EDITABLE) if on_disk.get(n) != getattr(config, n)]
    if not names:
        _remember_saved(only)
        return []

    lines = source.split("\n")
    spans = {}
    for node in ast.parse(source).body:
        if isinstance(node, ast.Assign) and len(node.targets) == 1 \
                and isinstance(node.targets[0], ast.Name) and node.targets[0].id in names:
            spans[node.targets[0].id] = (node.lineno - 1, node.end_lineno)
    # Replace from the bottom up so earlier line numbers stay right
    for name in sorted(spans, key=lambda n: spans[n][0], reverse=True):
        start, end = spans[name]
        old = lines[start:end]
        # Keep a trailing comment on a one-line assignment (e.g. BOARD_COLS = 13  # ...)
        comment = ""
        if end - start == 1 and "#" in old[0]:
            comment = old[0][old[0].index("#"):]
        new = format_setting(name, old)
        if comment and "\n" not in new:
            new = with_comment(new, comment, 22)
        lines[start:end] = new.split("\n")
    missing = [n for n in names if n not in spans]
    if missing:
        while lines and not lines[-1].strip():
            lines.pop()
        lines += ["", "# Added by the in-game menu"] + [format_setting(n, []) for n in missing] + [""]

    new_source = "\n".join(lines)
    check = {}
    exec(compile(new_source, path, "exec"), check)   # never write a file that doesn't load
    for name in names:
        if check[name] != getattr(config, name):
            raise RuntimeError(f"Writing {name} to config.py didn't round-trip")
    if backup:
        with open(path + ".bak", "w", encoding="utf-8") as f:
            f.write(source)
    with open(path, "w", encoding="utf-8") as f:
        f.write(new_source)
    _remember_saved(only)
    return names


# --- Saving the Actions editor's changes straight away ---

# What the Actions editor changes. It saves these to config.py as soon as
# they change (other settings wait for Save to config.py).
ACTION_SETTINGS = ["ACTIONS", "BASE_ACTIONS", "KEEPER_BASE_ACTIONS"]


def unsaved_actions():
    """The ACTION_SETTINGS that differ from config.py."""
    return [name for name in ACTION_SETTINGS if getattr(config, name) != _saved[name]]


def _action_names_in(name, value):
    """Every action name a formation (INITIAL_SETUP) or ACTION_PRESETS uses."""
    if name == "ACTION_PRESETS":
        return {a for names in value.values() if isinstance(names, list) for a in names}
    return {a for entries in value.values() for entry in entries
            for key in ("slots", "actions") for a in entry.get(key) or []}


def broken_by_actions():
    """INITIAL_SETUP and ACTION_PRESETS, if renaming or deleting an action
    changed them and config.py's copy now names an action that's gone: they
    have to be saved with the actions, or config.py wouldn't load."""
    return [name for name in ("INITIAL_SETUP", "ACTION_PRESETS")
            if getattr(config, name) != _saved[name]
            and _action_names_in(name, _saved[name]) - set(config.ACTIONS)]


def autosave_actions(path=None):
    """Save any changed ACTION_SETTINGS (plus whatever broken_by_actions
    needs) to config.py, without a .bak. Returns the names written.

    Waits while the settings don't pass actions.validate_config (e.g. a new
    action that doesn't do anything yet): written then, config.py would stop
    the game starting. The Actions editor shows what's wrong meanwhile."""
    names = unsaved_actions()
    if not names:
        return []
    try:
        actions_module.validate_config()
    except ValueError:
        return []
    return save_to_config(path, only=names + broken_by_actions(), backup=False)
