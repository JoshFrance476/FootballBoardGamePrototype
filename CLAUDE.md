# Football Board Game: C# / MonoGame port

A turn-based football board game on a hex grid, being ported from a working
Python/pygame prototype to C# and MonoGame. Josh is the designer; he leads,
and he decides anything about how the game plays or looks.

**The goal of the first version is an exact copy of the Python game**: same
rules, AI, screens, settings and saved files, checked against it. New features
and effects (shaders, palette swaps, CRT filter) come after, when Josh asks.

## Decisions already made (by Josh)

- C# with MonoGame, the cross-platform DesktopGL template (`mgdesktopgl`).
- Menus and widgets: **our own small UI kit**, a port of the Python `ui.py`
  (Button, Stepper, Choice, Toggle, TextBox, the screen stack). No UI library.
- Settings: **one JSON file**, `settings.json`, holding what `config.py`
  holds. Read at start, written by the in-game Save, editable by hand.
- Exact copy first, then improvements.

## How to work

- **Port in the order below, one module at a time. Build and run the tests
  after each one.** Don't move on while a parity test fails: fix it or ask.
- **The Python game is the specification.** It's in `reference/python/`. Read
  it, don't change it. When the Python code and this file disagree, the
  Python code wins. Tell Josh about it.
- **Ask Josh before changing behaviour.** That includes something that looks
  like a bug in the Python game. Point it out and ask; don't fix it silently.
- Don't write README files.
- Keep the code plain and well commented, like the Python: comments say *why*.
  Josh reads the code.
- Prefer small, focused files to big ones. `menu.py` is 3,300 lines; split the
  screens into one file each.

## Repository layout

```
CLAUDE.md
FootballGame.sln
reference/
  python/          the Python game, frozen at the start of the port (read only)
  export/          output of its export tools (regenerate when the Python changes):
    settings.json    config.py as JSON: the starting settings.json for the C# game
    parity/          rules data for the parity tests (see below)
    screens/         screenshots of every Python screen at 1920 x 1009
src/
  FootballGame.Core/     rules, AI, settings, replays, rankings: no MonoGame references
  FootballGame/          the MonoGame app: window, screens, UI kit, drawing, sprites
tests/
  FootballGame.Tests/    xUnit: parity tests and unit tests
assets/            the art, loaded at runtime (see Sprites)
```

`FootballGame.Core` must not reference MonoGame. The rules, AI and data
formats stay testable without a window, and a future version could reuse them.

To regenerate the reference data, run these from `reference/python/` (Python 3
and pygame installed):

```
python tools/export_parity.py ../export
python tools/check_parity_export.py ../export
python tools/export_screens.py ../export/screens
```

## Python to C#: where things go

| Python | C# (namespace / type) | Notes |
|---|---|---|
| `hex_math.py` | `Core.HexMath` | `readonly record struct Hex(int Q, int R)` for coordinates |
| `config.py` | `Core.Settings` + `settings.json` | see Settings |
| `actions.py` | `Core.Actions` (`ActionDefinition`, `Outcome`, `Result`, `Rules`) | outcomes, routes, tackles, interceptions, shots, dice |
| `board.py`, `player.py` | `Core.Board`, `Core.Tile`, `Core.Player` | |
| `game.py` | `Core.Game`, `Core.Move` | `Game` takes a `Func<double> roll`, like Python's `roll` |
| `ai.py` (evaluation) | `Core.Ai.Evaluation` | deterministic: parity tested |
| `planner.py`, `ai.py` (MCTS, controller) | `Core.Ai.Planner`, `Core.Ai.Mcts` | time-limited search: behaviour tested |
| `replay.py` | `Core.Replays` | must read existing Python replay files |
| `ranking.py` | `Core.Ranking` | parity tested |
| `settings.py` | `Core.SettingsEditing` | edits, presets, numbers, looks, autosave |
| `ui.py` | `FootballGame.Ui` | the widget kit and layout units |
| `render.py` | `FootballGame.Drawing` | match layout, board drawing, match UI |
| `sprites.py` | `FootballGame.Sprites` | runtime PNG + JSON loading |
| `main.py` | `FootballGame.App` | window, canvas, screen stack, input mapping |
| `menu.py` | `FootballGame.Screens.*` | one file per screen |
| `theme.py` | `FootballGame.Theme` | dark mode |

## Port order

Each step ends with its tests passing.

1. **Solution and settings.** Create the projects. Load `settings.json` into
   typed settings (see Settings) and write it back unchanged (round-trip test).
2. **Hex maths.** All of `parity/hex_math.json` passes.
3. **Board, players, actions, game rules.** Every position in every
   `parity/<scenario>.json` passes: legal moves, outcomes, every dice branch,
   previews. Then every recorded game replays move by move to identical states.
4. **AI evaluation.** `evaluation` in every position matches, terms and total.
5. **Ranking.** `parity/ranking.json` passes.
6. **Planner and MCTS.** Port, then test behaviour (see The AI).
7. **Replays.** Load the Python replay files in Josh's `replays/` folder, and
   save files the Python game can load.
8. **App shell.** Window, canvas, screen stack, input mapping, layout views,
   the UI kit, fonts.
9. **Sprites and the match screen.** Compare with `export/screens/13`–`17`.
10. **Every other screen.** One at a time, each compared with its screenshot.
11. **Settings editing.** The menus' edits, Save, presets, autosave, numbers
    and looks.

## Progress

Last updated 2026-12-15. Update this when a step is finished.

**Steps 1 to 8 are done and committed to `main`.** At the end of step 8 all 202 tests
passed with no warnings.

| Step | Result |
|---|---|
| 1-5. Settings, hex maths, rules, AI evaluation, ranking | Match the recorded Python data |
| 6. Planner and tree search | Behaviour tested. Searches on a background task |
| 7. Replays | Python's replays load here, and the Python game opens ones saved here |
| 8. App shell | Text and shapes match pygame's, apart from a few pixels where bold letters touch |

**Step 9 (sprites and the match screen) is done and committed to `main`.** All 222 tests pass with no
warnings. Josh hasn't played a match in the real window yet.

| Step 9 piece | Result |
|---|---|
| `Painter.Picture`, `Painter.FitLabel`, `SmoothScale` | Shrunk labels match pygame's exactly. pygame uses its "SSE" smoothscale on a PC, which rounds differently from its C one |
| `PitchPainter`, `MatchPainter`, `MatchLayout` | Screens 13-17 match, and so do 10 more recorded pictures: coloured hexes, routes, tooltips, 800 x 600 to 2560 x 1440, the small pitch, looking back |
| `GameScreen`, `PauseScreen` | Two runs of 1,500 random clicks and keys leave the match exactly as in Python. The AI stops while paused, starts again after, and stops when the match is left |
| `Sprites/Looks.cs` | Random looks for players without one, at start |

- The main menu's Quick play starts a match straight away until step 10 ports the Quick play screen.
- The match's sizes are passed around as `Sizes`, where Python swaps config's values inside `match_view`.
  `DrawBox` takes the match's `Sizes` for its radius, padding and font.
- Tests use the real `assets/` and a temporary replays folder (`RunningApp`).
- Screens 13-17 were made with `DARK_MODE` on but the light colours, so their test sets
  `Settings.DarkMode` without going through `Theme`.
- `RankedGameScreen` waits for step 10: `GameScreen` has the virtual `FullTime`, `FullTimeChoice`,
  `LeaveLabel` and `RankedName` it needs.

**Step 10 (every other screen) is done and committed to `main`.** All 243 tests pass with no warnings.
Running the whole suite at once used over 2 GB of memory, so run it in groups (by test class).

| Step 10 piece | Result |
|---|---|
| Quick play, Campaign, Settings, Pitch and rules | Screens 02-05 match |
| Actions editor, New action | Screens 06-07 match |
| Formation, Campaign team | Screens 08-10 match |
| Rankings, team view, ranking settings, ranked match | Screens 11, 12 and 22 match |
| Replays, viewer, timestamps, replay settings | Screens 18-21 match |
| `SettingsEditing` pitch, formation, numbers, slots, presets and action edits | Ported from `settings.py`. The action edits have unit tests; the rest only through the screens so far |

- Labels that name config.py in Python say settings.json here (the main menu, the Pitch and rules hint,
  the Actions editor's "Changes save to ..."). The screen tests ignore those strips.
- Bold headings where letters touch differ by a few pixels, so some screen tests allow 40 pixels.

**Step 11 (settings editing) is done and committed to `main`.** All 256 tests pass with no warnings.
That finishes the port: the game is an exact copy of the Python one.

| Step 11 piece | Result |
|---|---|
| Save (`SettingsEditing.Save`) | Writes only the editable settings that differ from the file on disk, keeps the rest of the file as it is, checks it reads back, keeps `settings.json.bak` |
| Unsaved changes | `Settings.Saved` holds each editable setting as JSON when the file is read or saved. New numbers and looks count, as in Python |
| Reload (`App.RevertSettings`) | Reads the file into the same `Settings` object, puts the theme back, and fills in numbers and looks again |
| Actions autosave | Saves the actions (and a formation or presets a rename would break) while the settings are valid, without a `.bak` |

- Where Python's Reload stops the game if config.py has gone wrong, the C# main menu keeps the edits and
  says why ("Couldn't reload: ..."). Saving to a broken file says why too, as in Python.
- Like Python's, Save writes every editable setting whose value differs from the file, so a hand edit to
  one of those made while the game runs is written over. Hand edits to other settings are kept.
- Tests give each app its own copy of settings.json (`App`'s `settingsFile`), so they never write the real one.

How the tests work: Python results that the export doesn't have are recorded by the scripts
in `tests/recording/` into `tests/FootballGame.Tests/Data/`. Screens are drawn in a hidden
window and compared with Python's pictures pixel by pixel.

## Parity tests

`reference/export/parity/` holds what the Python game does, recorded as JSON.
The C# game must do exactly the same.

- `hex_math.json`: inputs and results for every function in `hex_math.py`,
  negative coordinates included.
- `ranking.json`: ladder ratings, rating changes and a sequence of results.
- `<scenario>.json`, one per set of settings: `default` (Josh's settings),
  `all_actions` (players carry random actions from every action in
  `ACTIONS`), `small_pitch` (a 9 x 5 pitch with the second row shifted):
  - `settings`: the full settings the scenario used, in `settings.json` format.
    Load these, not your own settings file.
  - `games`: seeded self-play matches. `start` is the kick-off state (full).
    Each step has the `move`, the `rolls` it used, the `result` and the
    `state` after it. Replay them with a roll function that hands out the
    recorded rolls; anything else asked for is a failure.
  - `positions`: positions from those games. `state` is full. `legal_moves`
    lists the moves in Python's order. `moves` has every legal move with its
    `outcome` (for actions) and `branches`. Each branch has a `probability`,
    the `rolls` that produce it, the `result` and the `state` after it.
    `previews` holds `preview_outcomes` for every player's every action,
    sorted by tile and action name.
    `evaluation` has the AI's value and terms for both teams.

Conventions:
- Teams are `0` (home) and `1` (away). Coordinates are `[q, r]`. Facings are
  `0`–`5` in `hex_math.DIRECTIONS` order: `0` is right, `3` is left.
- A player is identified by `[team, number]`. Numbers are unique within a team.
- A full `state` has the players' `role` and `actions` and the `turn_limit`.
  States after moves leave those out, because they never change.
- `WIN = 0.0` and `LOSE = 0.999999` are the scripted roll values (`roll() < chance`
  succeeds).
- Compare floats with a tolerance of 1e-9. Compare everything else exactly,
  including message strings.
- Build a test helper that makes a `Game` from a full state. It's the
  starting point for every position test.

`legal_moves` order matters for exact parity: the AI breaks ties by move
order. So keep Python's iteration orders: board tiles in `rectangle_coords`
order, players' actions in list order, and outcome targets in the order
`outcomes()` produces them. Use `List<T>` or an ordered dictionary where Python
relies on dict insertion order.

## Python-to-C# traps

These compile and run but give wrong answers:

- **Integer division and remainder with negative numbers.** Python's `//` and
  `%` round down; C#'s `/` and `%` round towards zero. Coordinates go negative
  (the goals are at `q = -2` on the default pitch). Translate `a // b` as
  `(int)Math.Floor((double)a / b)` or a `FloorDiv` helper, and `a % b` as
  `((a % b) + b) % b`. This applies to floats too: Python's `angle % 360` is
  never negative, but C#'s can be. Known places include:
  - `hex_math.row_start`: `-((r + 1) // 2)`
  - `hex_math.rotate_offset`: `steps % 6`
  - `hex_math.direction_toward`: `angle % 360` and `(direction - prefer) % 6`
  - `hex_math.hex_distance`
  - `settings.py`: the penalty spot, `(goal[0] + spot[0]) // 2`, with a
    negative goal coordinate

  Search the Python for every `//` and `%`.
- **Rounding.** Python's `round()` rounds halves to even, and so does C#'s
  default `Math.Round`. Always pass `MidpointRounding.ToEven` explicitly so it
  stays that way. Percentages in messages use `percent(chance)`, which is
  `round(chance * 100)` followed by `%`. The messages must match exactly.
- **Truthiness.** In Python, `if x:` is false for `None`, `0`, `0.0`, `""`, an
  empty list and an empty dict. Check what each one means.
- **Dictionary order.** Python dicts keep insertion order; C#'s `Dictionary`
  doesn't promise it. See Parity tests.
- **Tuples as keys and in sets.** Python's coordinate tuples become `Hex`.
  `frozenset`s of coordinates become `HashSet<Hex>`, or a sorted list where
  order is observed.
- **Mutable defaults and shared lists.** Python code sometimes shares one list
  between places, such as a player's slots and a preset (see
  `settings._name_lists`). Keep the same sharing, or the same copying, as the
  Python.
- **Randomness.** C#'s `Random` won't match Python's. Rules only ever use the
  injected roll function, so parity never needs Python's generator. The AI's
  own randomness (`AI_SEED`) only has to behave the same, not give the same
  numbers.
- **Offsets in actions.** `"self": [2, 0]` (one offset) and
  `"self": [[2, 0], [1, 1]]` (a list) are both valid. See `offset_list`.

## Settings

`settings.json` is made from `config.py` by `tools/export_parity.py`. Every
uppercase setting is included except the constants `HOME`, `AWAY`, `LEFT` and
`RIGHT`, which belong in code (`Team.Home = 0`, `Team.Away = 1`, `Facing.Right = 0`,
`Facing.Left = 3`).

- **Team-keyed settings** use `"home"`/`"away"` keys: `ACTIONS_PER_TURN`,
  `ATTACKING_GOAL`, `CONTROLLERS`, `INITIAL_SETUP`, `KEEPER_COLOURS`,
  `TEAM_COLOURS`, `TEAM_FACING`, `TEAM_NAMES` and `TEAM_SHIRTS`.
- **Number-keyed settings** like `SHOT_CHANCE` and `KEEPER_SAVE_CHANCE` (keyed
  by distance) have their numbers as string keys: `{"1": 1.0, "2": 0.6}`.
- **Validation:** `actions.validate_config()` and `apply_config_defaults()`
  are the rules for what's valid and what's missing. Port both. A bad
  `settings.json` must give a clear message, not a crash.
- **Saving:** the in-game Save writes `settings.json`, laid out like the
  exported one (short lists on one line), so Josh can still read and edit it.
  Keep `settings.py`'s behaviour:
  - only the menu-editable settings (`EDITABLE`) change
  - a `.bak` copy of the previous file is kept
  - "unsaved changes" is worked out the same way
  - the Actions editor autosaves its settings (`autosave_actions`), but only
    while the settings are valid

## Saved files

- **Replays:** JSON, one file per match, as written by `replay.save`. The
  record holds:
  - `version`, `saved`, `title`
  - `teams`, `home`, `away`, `controllers` and `ranked`
  - `pitch`: cols, rows, shifted rows, box radius, tiles, goals, turn limit
  - `kits`: each team's shirt, and each player's look by `[team, number]`
  - `settings`: the edited settings, as display text
  - `frames`: each frame's `move`, `by` (the team that moved), `message`
    and `state`
  - `timestamps`

  Older replays may lack `kits` or numbers. Read those too, like
  `replay.frame_game` does. Write files the Python game can still read.
- **Rankings** aren't saved: a new ladder starts each time.

## Drawing: rules to keep

Read `render.py`, `ui.py`, `sprites.py` and `main.py` for the details. The
principles:

- **The canvas is the window.** It's drawn at the window's real size (the
  monitor's in fullscreen) and never stretched afterwards. The window opens at
  1920 x 1080 if it fits, otherwise maximised. It can be resized; F11 toggles
  fullscreen.
- **Pixel-perfect art.** Sprites are drawn at a whole-number scale with point
  sampling (`SamplerState.PointClamp`), on whole pixels. Never scale art by a
  fraction.
- **Menu screens** are laid out in 800 x 600 "layout units", drawn as big as
  fits and centred. Positions are converted to pixels as they're drawn, and
  text is rendered at its real pixel size so it stays sharp. That's `ui.view`.
  In MonoGame:
  - use a transform matrix for positions
  - render fonts at the scaled size, not scaled bitmaps; use FontStashSharp
    for any-size text
  - map mouse positions back into layout units
- **The match** is laid out in real pixels. `render.match_scales` picks:
  - the art scale: the biggest whole number at which the pitch art fits, with
    the UI at least `MATCH_UI_MIN_SCALE`
  - the UI scale: the room left, up to `MATCH_UI_SCALE`

  Both settings are for a 1080-pixel-tall screen, and scale in proportion
  with height. The turn info and buttons keep their distance from the bottom.
- **Other pitch screens** (Formation, Team, Team view, replays) draw the art
  at the biggest whole scale that fits their pitch area.
- **Coloured hexes** are drawn instead of the art when `USE_SPRITES` is off,
  or when the pitch isn't the one the art is drawn for (11 x 7, top row
  shifted).

### Sprites

- Assets are PNG files in `assets/`, each with a JSON file holding its
  `"pivot"`. A sprite is drawn with its pivot on the anchor point, so its
  top-left is the anchor minus the pivot. They're loaded at runtime, not
  through the content pipeline, so Josh can drop in new art without
  rebuilding. Watch premultiplied alpha: SpriteBatch's default blending
  expects premultiplied colours.
- **The pitch** is built as one cached picture: the field, then the grid (when
  `SHOW_GRID` is on), then the overlay (the pitch markings, optional). The
  grid's and the overlay's pivots both go on the field's pivot.
- **Tile positions** come from the grid's measurements (`sprites.grid_metrics`,
  overridable from the grid's JSON). Clicks are found by cube rounding
  (`sprites.tile_at`).
- **Highlights** are `ui/highlight.png`, tinted. "Filled" tints colour the
  inside of the outline too, found by a 4-way flood fill from the edges
  (`sprites.filled_mask`). A diagonal fill leaks through pixel-art outlines.
- **Players** are layered on one shared pivot: the team's shirt
  (`TEAM_SHIRTS`), then the player's look (base, head, features, hair) in that
  order. The whole stack is flipped when they face left. Each player's look is
  saved with them in `INITIAL_SETUP`. Missing parts are filled in at random.
- **Draw order on the pitch:**
  1. the pitch picture
  2. goal tints
  3. shaded tiles
  4. tile highlights, with the selected tile last
  5. destination previews, then the hovered route's washes and threats
  6. players, top row first
  7. the ball (a carried ball sits at the shirt's `carry` offset, or
     (14, 18) by default, mirrored when facing left)
  8. ball previews
  9. UI

  Tile highlights go *under* the players.
- Shirt numbers and facing triangles are only drawn in coloured-hex mode.

## The AI

- **Evaluation** (`ai.evaluate` and its terms) is deterministic and parity tested.
- **The planner and MCTS** search for a fixed time, so their moves can't match
  Python's exactly. Test that:
  - every move they choose is legal
  - given more time, they don't play worse
  - they beat random play by a wide margin over many seeded matches
  - in a few clear positions, they find the obvious move: a shot from 1 tile,
    or a safe pass instead of a likely tackle
- **Run the search on a background task** with a deadline and cancellation:
  pausing, leaving the match or rewinding stops it. The window must stay at
  60 fps while it thinks. (In Python, threads fighting over the interpreter
  lock caused a visible freeze after End turn; C# has no such lock, but don't
  block the game loop.)
- C# will search much faster than Python. Keep `AI_PLAN_SECONDS` and the
  other limits as they are. Josh will retune the difficulty later.

## Not in the first version

The CRT filter, palette swaps, lighting, 2.5D camera and new mechanics are
all for after the exact copy. Josh will ask when he wants them.

## After the port: rework the Python quirks

Josh's decision: once the port is finished and the game no longer has to match
the reference exactly, the next step is to rework the quirks that are only
there because the Python game has them. Until then, keep them. Ask Josh about
each one that changes how the game plays. Parity tests that a rework breaks on
purpose need updating or retiring with it.

Add quirks here as the port finds them:

- **Ties between equally likely tackles** (`Core/Ai/PythonSetOrder.cs`): the AI's
  evaluation keeps whichever Python's internal set order gives first. Replace
  it with a simple rule, such as neighbour order, and delete the file. Changes
  the AI's value for some positions.
- **Halves round to the even number** (`Percent.Of`, `Ranking.Round`): 12.5%
  shows as 12%, and 2.5 ranking points count as 2. Rounding halves up is what
  players would expect.

- **The planner's last plan when time runs out** (`Planner.ReplyValue`): once
  `AI_PLAN_SECONDS` is up, the plan being checked is scored without the
  opponent's replies, so it can look better than it is and be chosen. It would
  be fairer to drop a plan that wasn't checked fully.
- **Timestamps counted twice after full time** (`GameScreen.Draw`): saving the replay copies the
  timestamps added during the match into it but keeps them in the screen's own list, so "+ timestamp (n)"
  counts each of them twice from then on.
- **Enter in a note box when the text hasn't changed** (`TextBox.Commit`, `NoteScreen`):
  nothing happens, and the box stays open. Players would expect it to close.

## Fonts

Text is drawn by FontStashSharp, but the letters come from FreeType and their
spacing from HarfBuzz (`Text/FontFile.cs`), the libraries pygame uses. That's
what makes text match the Python game's to the pixel, so whole screens can be
compared with Python's pictures (`RunningApp.AssertLooksLike` in the tests).

The Python game uses `FONT_NAME = "bahnschrift"`, a Windows font. Use it for
development on Windows. It can't be shipped with the game, so ask Josh which
font to bundle before any release build.
