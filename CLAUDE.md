# Football Board Game (C# / MonoGame)

A turn-based football board game on a hex grid. Josh is the designer. He
leads, and he decides anything about how the game plays or looks.

The game began as a Python/pygame prototype, was ported to C# and MonoGame, and
is now a standalone C# game: it doesn't have to match the Python one any more.
Comments that mention Python or pygame say where a detail came from. The Python
game is archived in its own GitHub repo, and the port's comparison with it
(`reference/` and the parity and screenshot tests) is in this repo's history, up
to commit d237678.

What comes next, when Josh asks for it:

- **New features and effects** (CRT filter, palette swaps, lighting, a 2.5D
  camera, new mechanics).
- **Other ways for the AI to choose its moves.** Josh wants to look into
  different algorithms.

## How to work

- **Ask Josh before changing how the game plays or looks.** That includes
  fixing something that looks like a bug: point it out and ask, don't fix it
  silently.
- **Josh makes every design and mechanics decision.** If he hasn't mentioned something a feature
  needs decided (a rule, a starting value, an edge case, what a screen shows), ask him before building it.
  Don't pick a default and tell him afterwards.
- **Build and run the tests after each change** (see Tests). Don't leave a
  failing test behind: fix it, or ask.
- When a change breaks a test on purpose, update or remove the test with Josh's
  OK. Say which ones and why.
- Keep the code plain and well commented: comments say *why*. Josh reads the
  code.
- Prefer small, focused files to big ones: one screen per file, partial classes
  to split a big one.
- `FootballGame.Core` must not reference MonoGame. The rules, AI and data
  formats stay testable without a window.
- Don't write README files.
- Commit only when Josh asks.
- `main` is the game as Josh is happy with it. Say which branch you're on before changing anything.
- **Each feature gets its own branch**, started from `main` and named after it (`lighting`), so it can be
  merged into `main` without the others. If it needs another unmerged feature, tell Josh first.
- **`experimental` is for trying features together**: feature branches are merged into it. Never merge it into
  `main`, or start a feature branch from it. It can be remade from `main` when it gets messy, if Josh asks.
- Quick try-outs can go straight on `experimental`. Keep each commit to one feature, so one worth keeping can be
  copied to its own branch (`git cherry-pick`).
- Merge, push or delete branches only when Josh asks. Run the tests before merging into `main`.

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
effects/             the screen effects' presets, and how they were left (current.json, not in git)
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
  FootballGame.Effects/  screen effects and their shaders. Knows nothing about the game
  FootballGame/        the MonoGame app
    App.cs               window, canvas, screen stack, input
    Ui/                  our own widget kit: Button, Stepper, Choice, Toggle, TextBox, Slider...
    Screens/             one file per screen
    Drawing/             Painter, the pitch, the match layout and UI
    Sprites/             runtime PNG + JSON loading, players' looks
    Text/                fonts (FreeType + HarfBuzz)
    Effects/             the effects' keys, panel, and what they're told about a frame
    Polish/              animations, and the panel to adjust them and the goals
    Theme.cs             dark mode
tests/
  FootballGame.Tests/  xUnit
    Data/                the tests' own settings.json, and two replays
```

## Tests

**Run them in groups, by test class**, for example:

```
dotnet test tests/FootballGame.Tests --filter "FullyQualifiedName~SettingsSavingTests"
```

`AiPlayTests` is the slow one: it plays matches.

What they check:

- **Settings:** reading, writing, validation, the menus' edits, Save and Reload.
- **Replays:** recording, saving, listing, and reading old files.
- **The AI** (`AiPlayTests`): its moves are legal, more time doesn't play worse, it
  beats random play, finds the obvious move in clear positions, and can be stopped.
- **The app**, in a hidden window (`RunningApp`): input, widgets, fonts, timestamps,
  and the AI stopping while the match is paused.
- **Animations** (`MatchAnimationTests`): passes, lobs, shots and players moving, which moves animate, and the Polish panel.
- **The tilted pitch** (`TiltTests`): its picture, what stands on it and clicks agree, and when it's flat.
- **The goals and corner posts** (`GoalTests`): where they stand, the goalkeeper between their halves, and which pitches have them.
- **Action points** (`ActionPointTests`): costs, starting points, gains, free repositions, and the AI keeping to them.
- **Tackle actions** (`TackleActionTests`): when they can be used, their chances, and the AI using them.
- **Missed shots** (`MissedShotTests`): the goalkeeper going back for the ball, and who they swap with.
- **Ranking:** rounding, and when the ladder needs a reset.

**The rules, the AI's evaluation and how the screens look have no tests of their
own.** Only the comparison with Python checked them. Write tests for the part
you're changing before you change it.

Tests never use or write the real settings and replays: they read
`Data/settings.json`, and each test app gets a temporary copy and replays folder.
A new setting has to be added to `Data/settings.json` too.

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
  (`SettingsEditing.Editable`) that were changed in the game, leaves the rest of the
  file as it is, checks it reads back, and keeps `settings.json.bak`. The
  Actions editor saves its settings straight away while they're valid.
  If a setting was changed both here and by hand, the game's value is saved. If the two
  sets of changes don't go together, nothing is written and it says why.
  **Reload** reads the file back into the same `Settings` object. If it can't be read,
  the edits are kept and it says why.

## Action points

Josh's decisions. Ask him before changing any of them.

- Each action has a `"cost"` in action points (AP), 0 to 20, set on the Actions screen. 0 if it's left out. The team
  shares its points, and **nothing else limits actions**: one that costs 0 can be used any number of times.
- A turn starts with `START_AP_IN_POSSESSION` or `START_AP_OUT_OF_POSSESSION`, the same for both teams. A loose ball
  is nobody's. Points left at the end of a turn are lost.
- Each player's first time getting the ball in their team's turn gains `TACKLE_AP` (won with a tackle) or
  `FIRST_POSSESSION_AP` (a pass or a loose ball). Winning it in the other team's turn gains nothing.
- Every player's first reposition each turn is free (`Move.Step`), for the teams `FREE_REPOSITION` gives it to: both, only
  the one with the ball, only the one without, or neither. That's decided when the turn starts, like the starting
  points, so winning or losing the ball during it changes nothing. The "reposition" action is for moving again, and has its own cost.
- A match shows each action's cost on its button, greyed out if the team can't afford it. It doesn't show
  how many free repositions are left.
- The AI searches stop an imagined turn after `MoveHelpers.MaxTurnMoves`, because free actions could go on for ever.
- Replays store the points left as `Actions`, where older ones have the actions left.
- The tests' settings give every action a cost of 1, with 2 AP in possession and 1 out of it, which plays as the game
  did before action points.

## Tackling

Josh's decisions too. The rules are described in `Challenges.cs`.

- **Moving across the opponent with the ball tackles them**, with the chances in `TACKLE_CHANCE`: a free reposition, any
  action that moves the player, or a shove. A carrier going past an opponent risks the same chances.
- **A tackle action** (`"tackle": true`) works the same, with the better chances in `TACKLE_ACTION_CHANCE`. It can only be
  used where it would tackle the carrier, and it has its own tag instead of "move".
- The tests' settings keep the older, higher `TACKLE_CHANCE`.

## Missed shots

Josh's decision: after a miss, the goalkeeper goes straight back to the goal tile from anywhere and has the ball. If someone
else is on that tile, the two swap places. With no goalkeeper, the ball is loose there.

## Saved files

- **Replays:** JSON, one file per match, in the format the Python game used.
  Older files may lack `kits`, shirt numbers or goalkeepers' shirts; they still load. Ask Josh before changing the format.
- **Rankings** aren't saved: a new ladder starts each time.

## Drawing: rules to keep

- **The canvas is the window.** It's drawn at the window's real size (the
  monitor's in fullscreen) and never stretched afterwards. The window opens at
  1920 x 1080 if it fits, otherwise maximised. It can be resized; F11 toggles
  fullscreen.
- **Pixel-perfect art.** Sprites are drawn at a whole-number scale with point
  sampling, on whole pixels. Never scale art by a fraction. Markers are the exception (see Sprites).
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
- **Markers** (`assets/markers/`) aren't pixel art. They're drawn big and shrunk smoothly to the
  size needed (`SpriteLibrary.Marker`), so Josh can design them in any style. The canvas for a tile
  is 432 x 496 (54 x 62 of the art's pixels, at 8x), with the middle of the tile in the middle.
  Draw them in white to be tinted. A json is only needed to change `"scale"` (8), `"pivot"` (the
  middle) or `"tint"` (true). If a marker's png is missing, the game draws what it did before.
  Every tile outline uses `markers/highlight.png`. Direction arrows and ball markers are still drawn
  by code, until Josh designs them.
- **Filled highlights**, and outlines if there's no marker, are `ui/highlight.png`, tinted. "Filled" tints colour the
  inside too, found by a 4-way flood fill from the edges (a diagonal fill leaks
  through pixel-art outlines).
- **Highlights stop just inside the white lines** round the pitch, outlines and filled ones, though the tiles at the edges
  stick out past them. A cut outline is left open. The tiles can still be clicked all the way out.
- **Players** are layered on one shared pivot: the team's shirt
  (`TEAM_SHIRTS`, or `KEEPER_SHIRTS` for its goalkeeper), then the player's look (base, head, features, hair). The
  stack is flipped when they face left. Looks are saved in `INITIAL_SETUP`;
  missing parts are filled in at random, and so are missing shirt numbers.
- **The goals** aren't pixel art either, and have no png: `GoalArt` draws them by code, with smooth lines. Josh's decisions:
  - Every pitch drawn with the art has them, tilted or not. Coloured hexes don't. They have no shadows.
  - They stand on the goal lines, found from `pitch/overlay.png`, and the net reaches the ground on the edge of the grass.
  - Their sizes are the `GOAL_` settings, in the art's pixels, with sliders on the Polish panel.
  - Only their places on the ground are tilted, so the posts are always upright.
  - Each goal is in two halves, so its goalkeeper is in front of the far one and behind the near one.
- **Corner posts** (`CornerArt`) work the same way: smooth lines, upright, on every pitch drawn with the art, no shadows.
  They're white with a still red pennant that always points right. Their sizes are the `CORNER_` settings. `Ground`
  works out where things stand on the tilted pitch, for these and the goals.
- **Draw order on the pitch:** the pitch picture, shaded tiles, tile
  highlights (selected tile last), destination previews then the hovered
  route's washes and threats, players, the ball, the goals' halves and corner posts (furthest up the screen first), ball
  previews, UI. Tile highlights go *under* the players.
- **The ball's place in that order** (Josh's decision) is its y compared with the middle of each player's tile: behind
  players further down, in front of the rest. In the air it's the y of the ground under it. A carried ball is in front of
  its player, at the shirt's `carry` offset, or (14, 18), mirrored when facing left. A scored ball is behind the net, and a
  missed one goes over the bar in front of it.
- Shirt numbers and facing triangles are only drawn in coloured-hex mode.

## Screen effects (an experiment)

F9 turns effects on and off, and F10 shows a panel of sliders and presets. They start
off, and while they're off the game draws straight to the window, exactly as it did before.

- **The game draws its frame as usual**, onto a picture instead of the window, and each effect
  changes the picture in turn (`EffectsLayer`). The panel is drawn afterwards, so it stays sharp.
- **Each effect covers the whole screen or just the pitch** (`PitchOnly`). Pitch-only ones are used
  first, part of the way through the frame: a screen calls `painter.PitchDone` once its pitch and
  players are drawn, before any text or menus go over them. A new screen with a pitch must call it
  too. The Actions editor's small grid doesn't count as a pitch.
- **Keep it easy to take out.** `FootballGame.Effects` must not reference the game. Effects'
  settings never go in `settings.json`. To remove them all, delete `src/FootballGame.Effects/`,
  `src/FootballGame/Effects/`, `effects/` and `.config/`, and their references in the solution and
  `FootballGame.csproj`, then the code that stops building (`_effects` in `App`), `ArtPixels`
  in `Screen` and `GameScreen`, `PitchDone`, `AfterPitch`,
  `GroundDone` and `AfterGround` in `Painter` and where they're used, `Bend` and `OnScreen` in `PitchLayout` and `App`, `Area` in `PitchLayout`, and
  `Bottom` in `Sprite`.
- **To add an effect:** make a `ScreenEffect` like `Crt`, and put it in `EffectsLayer.Effects`. The
  panel and presets find its settings by themselves.
- **Shaders** are `.fx` files in `Shaders/`, compiled by the build with `mgfxc`, the tool in
  `.config/dotnet-tools.json`.
- **Scanlines line up with the art:** "Auto" line size is the size the match's art is drawn at.
- **Shadows** are drawn on the ground before the players (`OnGround`): `PitchPainter.DrawPlayers`
  calls `painter.GroundDone` with the players and ball it's about to draw. Each one's shadow is a
  stack of flat discs, one for each row of its sprite, so new art needs nothing extra. Only the art
  has shadows, not coloured hexes. They fall on the ground, never on other players.
- **Tilt** makes the top of the pitch narrower than the bottom ("Narrower", 0 to 20%, starts flat), and "Squash" moves the
  rows towards the top, from evenly spaced to how a camera would see them. Josh's decisions: only matches and replays
  are tilted, and players stay the same size and pixel-perfect.
  - It's an effect on the ground, used before the shadows. The pitch and its highlights are drawn flat, then bent.
    Anything drawn after `GroundDone` has to go through `PitchLayout.OnScreen`, and clicks are bent back in `CoordAt`.
  - The space beside the tilted pitch is painted over with the plain background (`BesidePitch`), so the pitch's
    effects don't show there. Players who stick out over the edge keep them, and so do the corner flags, which can
    stick up past the top (`PitchLayout.Overhang`).
  - `Bend` has the sums, and `Tilt.fx` does the same ones. Change them together.
  - A screen's pitch is tilted if it gives its `PitchLayout` `App.Bend`. Coloured hexes are always flat.
- **For lights later,** `Scene.Objects` already says what's on the pitch and where.
- An effect that bends the whole picture must bend mouse positions too. Only Tilt bends anything yet.

## Animations (the Polish panel)

F8 shows a panel to adjust the animations, and the sizes of the goals and corner posts (see Sprites). They're part of the game, not effects, so what it changes are
settings in `settings.json` (`SettingsEditing.PolishSettings`). The main menu's Save and Reload cover them, like the
other settings the menus edit, but replays don't store them.

- **Animations are only for show.** The move is made at once and nothing waits: not the AI, clicks or the clock.
  They're worked out from the match's frames, so they work the same in a match, looking back and replays.
- `MatchAnimation` works out where everything is, and `PitchPainter` draws it there (`InMotion`).
- **The ball** goes straight from the middle of one tile to the middle of another when an action
  sends it somewhere without the player (`Replay.PassInto`), and slows down evenly to a stop. Going back
  a move doesn't animate. `BALL_PASS_SPEED` is its average speed in tiles a second. `BALL_PASS_SPIN` is turns for each
  tile, rounded to whole turns for the pass so it arrives the right way up.
- **Lobs** are any action marked `"lofted"` that kicks the ball. They go at a steady `BALL_LOB_SPEED`, in an arc that's
  `BALL_LOB_HEIGHT` of the art's pixels high for each tile.
- **Shots** (`Replay.ShotInto`) move like passes at `BALL_SHOT_SPEED`, rising to `BALL_SHOT_HEIGHT`. Josh's decisions:
  - A save ends above the goalkeeper's tile, then the ball's in their hands. A miss goes 10 over the bar and off
    the pitch, behind the space beside it (`DrawGoingOff`). Then after `BALL_SHOT_MISS_DELAY` seconds the goalkeeper's on the goal's tile with it. They don't slide there. Replays only store how a shot went in its message.
  - A goal goes into the back of the net and drops to the ground, as fast as it really would for the goal's size. The match is back at kick-off at once, but the position before it is shown
    (`InMotion.Frame`) until the ball's been on the ground for `BALL_SHOT_DELAY` seconds, or the next move is made. A click
    only skips to kick-off.
- **A ball in the air** is drawn up the screen from the ground under it (`Standing.Lift`), so its shadow falls further away.
- **Players** slide in a straight line at one speed (`PLAYER_MOVE_SPEED`, tiles a second), and so does anyone they
  shove (`Replay.PlayersMovedInto`). A ball they carry goes with them. One they pick up or win stays where it was
  until they get there. If they lose it on the way, it goes to the tackler at once. After a goal nobody slides.
- The ball is the one sprite that's drawn turned, so it's off the pixel grid while it moves.

## The AI

- **Evaluation** is deterministic. Moves that tie are separated by their order, so the order
  lists are gone through in matters (`List<T>` or an ordered dictionary where it's seen).
- **The planner and tree search** search for a fixed time on a background task,
  with a deadline and cancellation: pausing, leaving the match or rewinding stops
  it. Never block the game loop; the window stays at 60 fps while it thinks.
- C# searches much faster than Python did, but `AI_PLAN_SECONDS` and the other
  limits are unchanged. Josh will retune the difficulty.

- **The planner's last plan when time runs out** (`Planner.ReplyValue`) is a known quirk, left
  as it is. Once `AI_PLAN_SECONDS` is up, the plan being checked is scored without all the
  opponent's replies, so it can look better than it is and be chosen. Dropping that plan made
  the AI weaker: at 0.5 seconds a turn it won 43 matches and lost 70 against the old way. It
  wasn't measured at 5 seconds. Test any other fix by playing it against this one.

## Rounding

Percentages and ranking points round halves up (`Rounding.HalfUp`): 12.5% shows as 13%.
Positions and sizes on the screen round halves to even.

## Fonts

Text is drawn by FontStashSharp, with letters from FreeType and spacing from
HarfBuzz (`Text/FontFile.cs`).

`FONT_NAME` is `"bahnschrift"`, a Windows font. Fine for development on Windows,
but it can't be shipped with the game: ask Josh which font to bundle before any
release build.
