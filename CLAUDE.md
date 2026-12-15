# Football Board Game (C# / MonoGame)

A turn-based football board game on a hex grid. Josh is the designer. He
leads, and he decides anything about how the game plays or looks.

The game began as a Python/pygame prototype and was ported to C# and MonoGame
as an exact copy. **The port is finished** (December 2026): every rule, AI
evaluation, screen, setting and saved file matches the Python game, and tests
check that it still does.

What comes next, in order:

1. **Rework the Python quirks** (see the list below): behaviour that's only
   there because the Python game had it.
2. **Remove `reference/`** and the tests that compare with it (see The Python
   reference). From then on this is a standalone C# game.
3. **New features and effects** (CRT filter, palette swaps, lighting, a 2.5D
   camera, new mechanics), when Josh asks for them.

## How to work

- **Ask Josh before changing how the game plays or looks.** That includes
  fixing something that looks like a bug: point it out and ask, don't fix it
  silently. Each quirk on the list needs his OK before its rework.
- **Build and run the tests after each change** (see Tests). Don't leave a
  failing test behind: fix it, or ask.
- A parity or screenshot test that a change breaks on purpose is updated or
  retired with that change, with Josh's OK. Say which ones and why.
- Keep the code plain and well commented: comments say *why*. Josh reads the
  code.
- Prefer small, focused files to big ones: one screen per file, partial classes
  to split a big one.
- `FootballGame.Core` must not reference MonoGame. The rules, AI and data
  formats stay testable without a window.
- Don't write README files.
- Commit only when Josh asks.

## Running the game

From the project folder, this builds and starts it:

```
dotnet run --project src/FootballGame
```

The built program is `src/FootballGame/bin/Debug/net10.0/FootballGame.exe`.
It finds `settings.json`, `assets/` and `replays/` in its own folder, or in the
nearest folder above it that has `settings.json` (`GameFolder.cs`).

## Repository layout

```
CLAUDE.md
FootballGame.sln
settings.json        the game's settings: read at start, written by the in-game Save
assets/              the art and fonts, loaded at runtime (see Sprites)
replays/             saved matches (not in git)
reference/
  python/            the Python game the port was made from (read only)
  export/            what its export tools recorded:
    settings.json      config.py as JSON
    parity/            rules data for the parity tests
    screens/           screenshots of every Python screen at 1920 x 1009
src/
  FootballGame.Core/   no MonoGame
    Board/               hex maths, the board, tiles, players
    Rules/               actions, outcomes, routes, tackles, shots, building and shapes of actions
    Match/               the game and its moves
    Ai/                  evaluation, planner, tree search, the AI controller
    Configuration/       Settings, settings.json reading and writing, validation, defaults,
                         SettingsEditing (the menus' edits, Save, Reload, autosave)
    Replays/             replay files
    Ranked/              the rankings ladder
  FootballGame/        the MonoGame app
    App.cs               window, canvas, screen stack, input
    Ui/                  our own widget kit: Button, Stepper, Choice, Toggle, TextBox, Slider...
    Screens/             one file per screen
    Drawing/             Painter, the pitch, the match layout and UI
    Sprites/             runtime PNG + JSON loading, players' looks
    Text/                fonts (FreeType + HarfBuzz)
    Theme.cs             dark mode
tests/
  FootballGame.Tests/  xUnit
  recording/           Python scripts that recorded extra results into FootballGame.Tests/Data/
```

## The Python reference (temporary)

`reference/python/` is the game the port copied, and `reference/export/` is
what it recorded. Read them, don't change them. The Python game's own repo is
kept on GitHub as an archive.

**`reference/` is only here until the quirks are reworked.** Until then, the
Python game is the answer to "what should this do?", and the parity and
screenshot tests show exactly what each rework changes.

Once the quirks are done, delete `reference/` and the tests that compare with
it: the parity tests, the screenshot tests, and the data recorded from Python
(`tests/recording/` and what it wrote into `tests/FootballGame.Tests/Data/`).
After that the game doesn't have to match the Python one: its rules, AI and
screens can change wherever Josh wants. Keep the tests that don't depend on
Python, and write new ones for the game as it is.

The Python game is archived, so the export tools shouldn't be needed again.
For the record, they need Python 3 and pygame, and run from `reference/python/`:

```
python tools/export_parity.py ../export
python tools/check_parity_export.py ../export
python tools/export_screens.py ../export/screens
```

## Tests

**Run them in groups, by test class.** The whole suite at once uses over
2 GB of memory. For example:

```
dotnet test tests/FootballGame.Tests --filter "FullyQualifiedName~MenuScreenTests"
```

The heavy ones are `AiPlayTests` and `PlannerParityTests` (about a minute
together). At the end of the port, 256 tests passed with no warnings.

What they check (the parity and screenshot tests go when `reference/` does):

- **Parity tests** (`RulesParityTests`, `EvaluationTests`, `HexMathTests`,
  `RankingTests` and others): the C# game does what the Python game recorded in
  `reference/export/parity/` and `tests/FootballGame.Tests/Data/`: legal moves
  in Python's order, outcomes, every dice branch, previews, recorded games
  replayed move by move, the AI's evaluation term by term, the ladder. Floats
  are compared to 1e-9, everything else exactly, message text included. The
  AI breaks ties by move order, so iteration orders matter (`List<T>` or an
  ordered dictionary where order is seen).
- **Screenshot tests** (`MenuScreenTests`, `MatchScreenTests`, `UiTests`):
  screens are drawn in a hidden window and compared with Python's pictures,
  pixel by pixel (`RunningApp.AssertLooksLike`). Bold letters that touch differ
  by a few pixels, so some tests allow 40 different pixels instead of 20. Labels
  that say settings.json where Python said config.py are left out of the
  comparison.
- **Behaviour tests** for the planner and tree search, which search for a fixed
  time so can't match Python move for move: their moves are legal, more time
  doesn't play worse, they beat random play, and they find the obvious move in
  clear positions.
- **Unit tests** for the settings edits, saving and the UI kit.

Tests never write the real files: each test app gets a temporary
`settings.json` copy and replays folder (`RunningApp`).

## Settings

`settings.json` holds every setting, in capitals as config.py had them. Josh
edits it by hand too, so it stays readable: short lists on one line, the order
it was in.

- `Settings` has one property per setting (`BoardCols` is `BOARD_COLS`).
  Adding a property adds a setting; give it a default in `SettingsDefaults` if
  older files won't have it.
- Team-keyed settings use `"home"`/`"away"` keys. Number-keyed ones like
  `SHOT_CHANCE` have their numbers as string keys: `{"1": 1.0}`.
- A bad `settings.json` gives a clear message (`SettingsValidation`), never a
  crash.
- **Save** (main menu) writes only the menu-editable settings
  (`SettingsEditing.Editable`) that differ from the file, leaves the rest of the
  file as it is, checks it reads back, and keeps `settings.json.bak`. The
  Actions editor saves its settings straight away while they're valid.
  **Reload** reads the file back into the same `Settings` object.

## Saved files

- **Replays:** JSON, one file per match, in the Python game's format, so the two
  games read each other's. Older files may lack `kits` or shirt numbers; they
  still load. Ask Josh before changing the format.
- **Rankings** aren't saved: a new ladder starts each time.

## Drawing: rules to keep

- **The canvas is the window.** It's drawn at the window's real size (the
  monitor's in fullscreen) and never stretched afterwards. The window opens at
  1920 x 1080 if it fits, otherwise maximised. It can be resized; F11 toggles
  fullscreen.
- **Pixel-perfect art.** Sprites are drawn at a whole-number scale with point
  sampling, on whole pixels. Never scale art by a fraction.
- **Menu screens** are laid out in 800 x 600 layout units, drawn as big as fits
  and centred. Text is rendered at its real pixel size so it stays sharp, and
  mouse positions are mapped back into layout units.
- **The match** is laid out in real pixels (`MatchLayout`): the art at the
  biggest whole scale that fits with the UI at least `MATCH_UI_MIN_SCALE`, and
  the UI in the room left, up to `MATCH_UI_SCALE`. Both are for a 1080-pixel-tall
  screen and scale with height.
- **Other pitch screens** (Formation, Team, Team view, replays) draw the art at
  the biggest whole scale that fits their pitch area.
- **Coloured hexes** are drawn instead of the art when `USE_SPRITES` is off, or
  when the pitch isn't the one the art is drawn for (11 x 7, top row shifted).

### Sprites

- Assets are PNG files in `assets/`, each with a JSON file holding its
  `"pivot"`: the sprite's top-left is the anchor minus the pivot. They're loaded
  at runtime, not through the content pipeline, so Josh can drop in new art
  without rebuilding. SpriteBatch expects premultiplied alpha.
- **The pitch** is one cached picture: the field, the grid (when `SHOW_GRID` is
  on), then the overlay. The grid's and overlay's pivots go on the field's.
- **Tile positions** come from the grid's measurements (overridable from the
  grid's JSON). Clicks are found by cube rounding.
- **Highlights** are `ui/highlight.png`, tinted. "Filled" tints colour the
  inside too, found by a 4-way flood fill from the edges (a diagonal fill leaks
  through pixel-art outlines).
- **Players** are layered on one shared pivot: the team's shirt
  (`TEAM_SHIRTS`), then the player's look (base, head, features, hair). The
  stack is flipped when they face left. Looks are saved in `INITIAL_SETUP`;
  missing parts are filled in at random, and so are missing shirt numbers.
- **Draw order on the pitch:** the pitch picture, goal tints, shaded tiles, tile
  highlights (selected tile last), destination previews then the hovered
  route's washes and threats, players (top row first), the ball (a carried ball
  at the shirt's `carry` offset, or (14, 18), mirrored when facing left), ball
  previews, UI. Tile highlights go *under* the players.
- Shirt numbers and facing triangles are only drawn in coloured-hex mode.

## The AI

- **Evaluation** is deterministic and parity tested.
- **The planner and tree search** search for a fixed time on a background task,
  with a deadline and cancellation: pausing, leaving the match or rewinding stops
  it. Never block the game loop; the window stays at 60 fps while it thinks.
- C# searches much faster than Python did, but `AI_PLAN_SECONDS` and the other
  limits are unchanged. Josh will retune the difficulty.

## Rework the Python quirks

These are only there because the Python game had them. Ask Josh about each one
before changing it, and update or retire the tests it breaks on purpose. Add
any new ones found.

- **Ties between equally likely tackles** (`Core/Ai/PythonSetOrder.cs`): the AI's
  evaluation keeps whichever Python's internal set order gave first. Replace it
  with a simple rule, such as neighbour order, and delete the file. Changes the
  AI's value for some positions.
- **Halves round to the even number** (`Percent.Of`, `Ranking.Round`): 12.5%
  shows as 12%, and 2.5 ranking points count as 2. Rounding halves up is what
  players would expect.
- **The planner's last plan when time runs out** (`Planner.ReplyValue`): once
  `AI_PLAN_SECONDS` is up, the plan being checked is scored without the
  opponent's replies, so it can look better than it is and be chosen. It would
  be fairer to drop a plan that wasn't checked fully.
- **Timestamps counted twice after full time** (`GameScreen.Draw`): saving the
  replay copies the timestamps added during the match into it but keeps them in
  the screen's own list, so "+ timestamp (n)" counts each twice from then on.
- **Enter in a note box when the text hasn't changed** (`TextBox.Commit`,
  `NoteScreen`): nothing happens, and the box stays open. Players would expect
  it to close.
- **Save writes over hand edits** (`SettingsEditing.Save`): it writes every
  editable setting whose value differs from the file, so one Josh edited by hand
  while the game ran is overwritten. Hand edits to other settings are kept.

Already different from Python, on purpose:

- Labels that named config.py say settings.json.
- Reload keeps the edits and says why when `settings.json` can't be read, where
  Python's stopped the game.

## Fonts

Text is drawn by FontStashSharp, with letters from FreeType and spacing from
HarfBuzz (`Text/FontFile.cs`), the libraries pygame uses, so text matches the
Python game's to the pixel.

`FONT_NAME` is `"bahnschrift"`, a Windows font. Fine for development on Windows,
but it can't be shipped with the game: ask Josh which font to bundle before any
release build.
