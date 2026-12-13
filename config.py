# --- Settings ---
# The game is drawn at the window's size (the monitor's, fullscreen), so
# nothing is stretched. The menus and other screens are laid out for
# SCREEN_SIZE and enlarged to fit. The match is drawn at full size: the
# sizes and positions below (UI_POSITION, BUTTON_SIZE, the fonts...) are for
# SCREEN_SIZE, and the match makes them bigger, keeping UI_POSITION the same
# distance from the bottom. The pitch art gets the biggest whole-number
# scale that fits (see SPRITE_SCALE) with the UI at least MATCH_UI_MIN_SCALE;
# the UI gets the room left, up to MATCH_UI_SCALE (both are for a
# 1080-pixel-high screen, in proportion on others).
SCREEN_SIZE = (800, 600)
MATCH_UI_SCALE = 1.45
MATCH_UI_MIN_SCALE = 0.8
HEX_SIZE = 30         # centre-to-corner radius of each drawn hex (smaller if the
                      # pitch wouldn't fit; it's always centred on the screen)
HEX_GAP = 4           # gap between neighbouring hex edges in pixels (0 = touching)
BOARD_COLS = 11       # keep both odd so there's a middle row for the goals and a centre spot
BOARD_ROWS = 7
BALL_RADIUS = 8
BORDER_WIDTH = 4      # default tile border thickness in pixels
SELECTED_BORDER_WIDTH = 5
FONT_NAME = "bahnschrift"
FONT_SIZE = 32
UI_POSITION = (10, 428)     # whose turn and what's left; status message follows it
SCORE_Y = 6                 # score, centred across the top of the screen

# Action buttons, in two rows along the bottom of the screen: the player's
# base actions above, the actions in their slots below. Each shows its tags
# across the top. The End turn button is at the right-hand end of the status
# line above them. Buttons shrink below BUTTON_SIZE's width if a row has too
# many to fit. Keep UI_POSITION above the two rows (a lower one overlaps them).
BUTTON_SIZE = (120, 44)
BUTTON_GAP = 8        # space between buttons
BUTTON_MARGIN = 12    # space between the buttons and the screen's edges
BUTTON_FONT_SIZE = 18 # also used for the score and status message
BUTTON_RADIUS = 6     # corner rounding
BUTTON_PADDING = 6    # minimum space between a button's label and its edge

# Sprites: draw the match with the art in the assets folder (see sprites.py).
# The art is drawn for one pitch, so while this is on the pitch size and
# shifted rows are fixed to it (Pitch and rules); if they don't match, the
# coloured hexes are used instead. SPRITE_SCALE: "auto" for the biggest
# whole-number scale that fits the window, or a number to go no bigger than.
USE_SPRITES = True
SPRITE_SCALE = "auto"
# Draw the hex grid's lines on the pitch art (Settings, or the pause menu)
SHOW_GRID = False
SPRITE_GOAL_ALPHA = 110   # how strongly the goal tiles are tinted (0-255)

# Previews shown while choosing where an action goes
PREVIEW_BALL_WIDTH = 2    # outline thickness of the ball's preview position
PREVIEW_PLAYER_INSET = 9  # how far inside the tile edge the player's preview outline sits
PREVIEW_PLAYER_WIDTH = 3  # thickness of the player's preview outline

# --- Colours ---
PITCH_GREEN = (0, 128, 0)
WHITE = (255, 255, 255)
BLACK = (0, 0, 0)
BLUE = (0, 0, 255)
RED = (255, 0, 0)
YELLOW = (255, 255, 0)
DARK_GREY = (60, 60, 60)
LIGHT_GREY = (200, 200, 200)
MID_GREY = (140, 140, 140)
LIGHT_BLUE = (130, 160, 255)
LIGHT_RED = (255, 140, 140)

BALL_COLOUR = WHITE
BACKGROUND_COLOUR = WHITE
SELECTED_COLOUR = YELLOW
MOVE_TARGET_COLOUR = BLACK
STEP_TARGET_COLOUR = (120, 230, 255)   # pale cyan: tiles the selected player can step to
FULL_TIME_SHADE = (0, 0, 0, 120)          # dims the board at full time (RGBA)
FULL_TIME_PANEL_COLOUR = (240, 240, 240)
FULL_TIME_PANEL_SIZE = (440, 170)
STEP_TARGET_WIDTH = 3

BUTTON_COLOUR = DARK_GREY
BUTTON_TEXT_COLOUR = WHITE
BUTTON_ACTIVE_COLOUR = YELLOW         # the action currently being targeted
BUTTON_ACTIVE_TEXT_COLOUR = BLACK
BUTTON_DISABLED_COLOUR = LIGHT_GREY   # can't be used right now
BUTTON_DISABLED_TEXT_COLOUR = MID_GREY

TOOLTIP_FONT_SIZE = 18                # the chances shown by the mouse
ROUTE_COLOUR = (255, 255, 255)        # hovered move: the tiles the player's route crosses
BALL_ROUTE_COLOUR = (255, 210, 60)    # hovered pass: the tiles a ground pass crosses
ROUTE_WASH_ALPHA = 90                 # how see-through those highlights are (0-255)
THREAT_COLOUR = (255, 120, 0)         # hovered move: opponents who'd tackle or could intercept
MISS_COLOUR = (120, 200, 255)         # hovered lofted ball: tiles it could land on if it misses
OUT_OF_HALF_SHADE = (0, 0, 0, 110)    # campaign Team screen: tiles past your half (with alpha)
PLAYER_NUMBER_COLOUR = (255, 255, 255) # shirt numbers, in the top half of each player's tile
PLAYER_NUMBER_SCALE = 0.55            # their text height compared with the tile's radius

# Action tag pills (on the Player actions screen, the Actions editor and in a match)
TAG_COLOURS = {
    "move": (140, 200, 255),
    "dribble": (120, 220, 160),
    "pass": (255, 220, 120),
    "lob": (255, 180, 110),
    "shoot": (255, 135, 135),
    "shove": (200, 160, 255),
    "turn": (205, 205, 205),
}
TAG_TEXT_COLOUR = (20, 20, 20)
TOOLTIP_BORDER_COLOUR = MID_GREY
TEXT_COLOUR = BLACK                   # writing on the background and panels
FAINT_TEXT_COLOUR = MID_GREY          # hints and greyed-out labels
ERROR_COLOUR = (190, 0, 0)
INPUT_COLOUR = WHITE                  # inside a text box
STRIPE_COLOUR = (228, 228, 228)       # every other row of the rankings table
HIGHLIGHT_ROW_COLOUR = (255, 236, 160)  # your row in the rankings table

# Dark mode: switch it on the main menu or the pause menu (Save to config.py
# keeps it). While it's on, each colour named here replaces the one above.
DARK_MODE = True

# Replays: every finished match is saved here (relative to the game's folder)
REPLAY_FOLDER = "replays"

# Fullscreen (F11, or the button on the main menu / pause menu; Save to
# config.py keeps it): the game is drawn at the monitor's size.
FULLSCREEN = False
DARK_MODE_COLOURS = {
    "BACKGROUND_COLOUR": (28, 30, 34),
    "TEXT_COLOUR": (232, 232, 235),
    "FAINT_TEXT_COLOUR": (145, 148, 155),
    "ERROR_COLOUR": (255, 120, 120),
    "FULL_TIME_PANEL_COLOUR": (48, 51, 58),
    "FULL_TIME_SHADE": (0, 0, 0, 150),
    "BUTTON_COLOUR": (78, 82, 94),
    "BUTTON_TEXT_COLOUR": (240, 240, 242),
    "BUTTON_DISABLED_COLOUR": (48, 50, 56),
    "BUTTON_DISABLED_TEXT_COLOUR": (105, 108, 115),
    "INPUT_COLOUR": (42, 44, 50),
    "STRIPE_COLOUR": (40, 43, 49),
    "HIGHLIGHT_ROW_COLOUR": (95, 82, 28),
    "PITCH_GREEN": (0, 96, 0),
    "BOX_COLOUR": (0, 78, 0),
    "MID_GREY": (110, 113, 120),
}

# --- Teams ---
HOME = 0
AWAY = 1
TEAM_NAMES = {HOME: "Home", AWAY: "Away"}
TEAM_COLOURS = {HOME: BLUE, AWAY: RED}
KEEPER_COLOURS = {HOME: (0, 0, 140), AWAY: (150, 0, 0)}   # darker shade for goalkeepers

# --- Goals ---
# Each goal is the tile in the middle of the left or right edge of the pitch.
ATTACKING_GOAL = {HOME: "right", AWAY: "left"}       # the goal each team shoots at
GOAL_COLOURS = {"left": LIGHT_BLUE, "right": LIGHT_RED}  # tinted for the defending team
BOX_COLOUR = (0, 108, 0)   # slightly darker grass for each goalkeeper's box

# --- Rules ---
# Each turn: every player may take one free step to an empty neighbouring
# tile (carrying the ball if they have it), and the team gets one action for
# any of its players, plus one more each time a player gets the ball for the
# first time that turn (holding it at the start of the turn counts; so do
# receiving a pass, a tackle, or picking up a loose ball). See game.py.

# Actions each team starts every turn with (before any possession bonuses)
ACTIONS_PER_TURN = {HOME: 1, AWAY: 1}

# Extra actions the team earns the first time each player has the ball in a
# turn (on top of the one action every turn starts with), by how they got it:
START_POSSESSION_ACTIONS = 1  # a player has the ball when the turn starts
TACKLE_POSSESSION_ACTIONS = 1  # a player wins the ball by moving across the carrier
RECEIVE_POSSESSION_ACTIONS = 1  # any other way: receiving a pass, picking up a loose ball

# Match length: turns for each team. Turns alternate (the team that concedes
# takes the next turn), so the match ends after twice this many turns.
# 0 = no limit.
TURNS_PER_TEAM = 15

# Ranking ladder (Rankings on the main menu). RANKING_TEAMS computer teams
# (1 to 100), all playing as the Away team; you play as Home and start one
# place below the bottom. You can challenge any team above you. Team #1 is
# rated RANKING_TOP_RATING, each place below RANKING_POINTS_PER_PLACE less.
# Changing those three starts the ladder again. With gap = their rating
# minus yours:
#   win   +max(RANKING_MIN_WIN, RANKING_WIN_SHARE * gap)
#   draw  +RANKING_DRAW_SHARE * gap
#   loss  -RANKING_LOSS_MAX * RANKING_LOSS_HALF_GAP / (RANKING_LOSS_HALF_GAP + gap)
# so big upsets jump you further, and losing to a close team costs more.
RANKING_TEAMS = 100
RANKING_TOP_RATING = 2000
RANKING_POINTS_PER_PLACE = 10
RANKING_WIN_SHARE = 0.5
RANKING_MIN_WIN = 10
RANKING_DRAW_SHARE = 0.1
RANKING_LOSS_MAX = 50
RANKING_LOSS_HALF_GAP = 300

# Facing: players only face right or left. The free step turns a player to
# face the side they stepped towards (straight up/down keeps their facing).
# Actions never change facing unless they have "turn": True.
RIGHT, LEFT = 0, 3   # same values as hex_math.RIGHT / hex_math.LEFT

# Routes: players and passes move along a shortest route, through empty tiles
# or teammates but not opponents (there can be several, e.g. two forward and
# one up goes via the tile above or the tile ahead). With no clear route the
# move or pass can't be made; lofted balls and lofted carries go over players
# instead. When routes are equally safe, the one nearest the straight line is
# taken, then across before up or down, so up and down mirror each other.
# Tackling: there's no tackle action. A player tackles by moving (free step
# or any action that moves them) along a route from a tile next to the
# opponent with the ball to another tile next to them - a single step round
# them counts. Only if every route crosses them: if one goes round, it's not
# a tackle. Won or not, they end up where they were going, with the ball if
# it won. Going past works the other way round: a carrier whose route goes
# from a tile next to an opponent to another tile next to that opponent
# gives them a tackle (the carrier takes their safest route); if it wins the
# ball goes to that opponent and the carrier still moves. Moving straight
# away from an opponent is safe. A lofted carry escapes. Passes take their
# route least likely to be intercepted.
# Chance, by which side of the carrier the tackler is on ("front" is the
# three neighbouring tiles on the side the carrier faces, "behind" the other
# three): for a tackle by moving across, where the tackler starts; for going
# past, where the opponent is.
TACKLE_CHANCE = {
    "front": 0.8,
    "behind": 0.4,
}


# Interceptions: a pass that isn't lofted gives every opponent next to a tile
# it crosses (not the passer's or the destination tile) this chance, once for
# each such tile, in order along the path. The first success sends the ball to
# that opponent instead. 0 turns it off.
INTERCEPT_CHANCE = 0.2

# Lofted balls (an action with "lofted": True that kicks the ball to a tile)
# miss the target with this chance and land on one of the target's
# neighbours on the pitch instead, each equally likely. Whoever stands there
# has the ball: an opponent, a teammate or the passer. Lofted carries
# ("ball": "with_player") don't miss. 0 turns it off.
LOFTED_MISS_CHANCE = 0.25

# Goalkeepers (a player with "role": "goalkeeper" in INITIAL_SETUP, at most
# one per team). The box is every tile within KEEPER_BOX_RADIUS of a team's
# own goal. Goalkeeping only works in the box: when a shot is on target, the
# defending keeper gets a save roll from KEEPER_SAVE_CHANCE by their distance
# from goal (none outside the box), and catches the ball if they save it.
KEEPER_BOX_RADIUS = 2
KEEPER_SAVE_CHANCE = {
    0: 0.2,   # on the goal tile
    1: 0.1,   # next to it
    2: 0.05,  # two tiles out
}

# Chance a shot is on target, by distance from the goal in tiles (the keeper
# may still save it). A player further away than any distance listed here
# can't shoot.
SHOT_CHANCE = {
    1: 1.0,
    2: 0.6,
    3: 0.3,
}

# Actions a player can take. Each one combines any of these effects (it
# needs at least one), applied in this order:

#   "self":     offset the player moves by. The tile must be empty.
#   "ball":     offset the ball moves to, from the player's tile. Only
#               applies when the player has the ball, so "self" and "ball"
#               set to the same offset dribbles the ball along.
#               Either can be a list of offsets, e.g. [(2, 0), (1, 1)], to
#               let the player choose: each valid option is highlighted and
#               they click the one they want. Options that are off the board
#               (or, for "self", occupied) are left out.
#               "ball": "with_player" sends the ball wherever the player
#               moves, so a "self" list becomes a single choice for both,
#               e.g. a dribble in a chosen direction (see "dribble" below).
#               Moves can't pass through an opponent: if the straight line
#               from the player's tile to the destination touches a tile
#               with an opponent on it (even just an edge or corner), that
#               option isn't allowed. Teammates don't block, and a ball can
#               still be passed onto an opponent's tile.
#   "lofted":   True to let this action's ball fly over opponents, so it
#               can't be blocked, but it can miss (LOFTED_MISS_CHANCE). With
#               "ball": "with_player", the player
#               goes over them too while carrying the ball (the destination
#               must still be empty). Without the ball, the move is blocked
#               as normal.
#   "turn":     True to flip the player round to face the other way at the
#               end of the action.
#   "face_movement": True to end facing the side the player moved towards,
#               like the free step (straight up/down keeps their facing).
#               Without "turn" or "face_movement", an action never changes
#               which way the player faces, even if it moves them.
#   An action can offer only one choice: a "self" list or a "ball" list, so
#   one click always settles it.
#   "shove":    True to push an opponent next to the player one tile straight
#               back (the tile in line must be empty) and step into their
#               place. Only when neither has the ball; click the opponent.
#               The step can cross the opposing carrier (a tackle), and
#               pushing someone across your own carrier gives them a tackle.
#               Can't be combined with "self", "ball", "shoot" or "lofted".
#   "shoot":    True to shoot at the goal, with a chance from SHOT_CHANCE.
#               The player must have the ball at their feet by this point.
#               A goal sends everyone back to kick-off and gives the next
#               turn to the team that conceded. A miss leaves the ball loose
#               on the goal tile. Opponents in the way don't block shots.
# Plus:
#   "requires": list of conditions that must hold first. Leave it out (or
#               use []) for actions allowed whether or not you have the ball.
#                 "possession"    - the player has the ball
#                 "no_possession" - the player doesn't have the ball
#                 "goalkeeper"    - the player is a goalkeeper
#                 "in_own_box"    - the player is in their own box
#               (more can be added in actions.REQUIREMENTS)
#   "tags":     list of tags shown with the action and used to filter the
#               action list: "move", "dribble", "pass", "lob", "shoot",
#               "shove", "turn". Usually left out: the tags are
#               worked out from what the action does (moves the player
#               with the ball = dribble, without it = move - one that works
#               either way, like reposition, is both - ball to a tile = pass,
#               or lob if lofted, and shoot / shove / turn). A list here
#               replaces that, e.g. "tags": ["pass", "move"].
#
# Offsets are axial (dq, dr) steps written for a player facing right. For a
# player facing left they're mirrored left-to-right, so "forward" means
# towards whichever way they face and up/down on screen stay the same:
#   (1, 0) forward         (-1, 0) back
#   (1, -1) forward-up     (0, 1) forward-down
#   (0, -1) back-up        (-1, 1) back-down
# Bigger numbers go further, e.g. (2, 0) is two steps forward. To let a
# player go diagonally as well as straight, give a list, e.g.
# "self": [(1, -1), (1, 0), (0, 1)] for forward-up, forward or forward-down.
ACTIONS = {
    "reposition": {             # move one tile any way, with the ball if you have it, facing that way
        "self": [(1, 0), (-1, 0), (1, -1), (0, 1), (0, -1), (-1, 1)],
        "ball": "with_player",
        "face_movement": True,
    },
    "sprint": {                 # two steps forward, only without the ball
        "requires": ["no_possession"],
        "self": [(2, -1), (2, -2), (2, 0), (1, 1), (0, 2)],
    },
    "pass": {
        "requires": ["possession"],
        "ball": [(2, 0), (2, -2), (2, -1), (0, 2), (1, 1)],
    },
    "lob": {                    # long ball over the top: can't be blocked
        "requires": ["possession"],
        "ball": [(3, -3), (0, 3), (2, 2), (4, -2), (4, 0)],
        "lofted": True,
    },
    "pass and move": {
        "requires": ["possession"],
        "self": (2, 0),
        "ball": [(1, 2), (3, -2), (2, -2), (0, 2)],
    },
    "dribble": {                # run with the ball, forward-up or forward-down
        "requires": ["possession"],
        "self": [(2, -1), (1, 1), (2, -2), (0, 2)],
        "ball": "with_player",
    },
    "backheel": {
        "requires": ["possession"],
        "ball": [(-1, -1), (-2, 1), (-2, 0), (-1, 0)],
        "lofted": True,
    },

    "shoot": {
        "requires": ["possession"],
        "shoot": True,
    },
    "turn": {                   # flip round to face the other way
        "turn": True,
    },
    # Goalkeeping actions: keeper only, in their own box. Fill in the "ball"
    # locations; with an empty list the action can't be used yet.
    "drop-kick": {
        "requires": ["possession", "goalkeeper", "in_own_box"],
        "ball": [(5, 0), (2, 3), (5, -3), (6, -2), (4, 2)],
        "lofted": True,
    },
    "throw": {
        "requires": ["possession", "goalkeeper", "in_own_box"],
        "ball": [(1, 1), (2, -1), (3, -1), (2, 1), (2, -3), (-1, 3), (3, -2), (1, 2)],
    },
    "shove": {                  # push a neighbouring opponent straight back a tile and take their place
        "shove": True,
        "face_movement": True,
    },
    "turn and run": {
        "requires": ["possession"],
        "self": (-2, 0),
        "ball": "with_player",
        "turn": True,
    },
    "cross": {
        "requires": ["possession"],
        "ball": [(-1, 3), (2, -3), (2, -4), (-2, 4)],
        "lofted": True,
    },
}

# Every player has their base actions, plus up to ACTION_SLOTS more of your
# choice in their "slots" (in INITIAL_SETUP; drag them in on Formation >
# select a player > Actions...). Buttons show base actions first, then slots.
BASE_ACTIONS = ["reposition", "pass", "shoot", "turn"]           # outfield players
KEEPER_BASE_ACTIONS = ["reposition", "pass", "throw", "turn"]    # goalkeepers
ACTION_SLOTS = 8

# Named lists of slot actions, to give players in one go from their panel on
# the Formation / Team screen (saved from a player there too). Giving a player
# a preset copies it: changing the preset later doesn't change them.
ACTION_PRESETS = {
    "original": ["sprint", "lob", "pass and move", "dribble", "backheel", "shove", "cross"],
}

# Which way each team's players face at kick-off
TEAM_FACING = {HOME: RIGHT, AWAY: LEFT}

# Facing marker: a small triangle inside the tile, pointing the way the
# player faces. Distances are pixels from the tile centre.
FACING_COLOUR = WHITE
FACING_TIP = 20        # how far out the point is
FACING_BASE = 12       # how far out the flat back edge is
FACING_HALF_WIDTH = 6  # half the width of the back edge

# Kick-off positions, by team. Every key here is a team.
# "slots" are the player's extra actions (names from ACTIONS, at most
# ACTION_SLOTS), on top of their base actions; [] = base actions only.
# Add "facing": RIGHT or LEFT to an entry to override TEAM_FACING, and
# "role": "goalkeeper" for a keeper. "number" is the shirt number (1-99, each
# only once per team); players without one get a random free number.

# 2-2-1 formation plus a goalkeeper on each goal tile, Away a mirror image of
# Home. On this 13 x 9 pitch the goals are (-2, 4) and (10, 4) and the centre
# spot is (4, 4).
INITIAL_SETUP = {
    HOME: [                                                   # attacking right
        {"number": 13, "slots": ["drop-kick"], "position": (-2, 3), "role": "goalkeeper", "look": {"base": "base1", "head": "head1", "features": "features1", "hair": "hair4"}},
        {"number": 27, "slots": ["sprint", "lob", "pass and move", "dribble", "backheel", "shove", "cross"], "position": (0, 2), "look": {"base": "base1", "head": "head3", "features": "features2", "hair": "hair1"}},
        {"number": 59, "slots": ["sprint", "lob", "pass and move", "dribble", "backheel", "shove", "cross"], "position": (-1, 4), "look": {"base": "base1", "head": "head2", "features": "features2", "hair": "hair4"}},
        {"number": 79, "slots": ["sprint", "lob", "pass and move", "dribble", "backheel", "shove", "cross"], "position": (2, 1), "look": {"base": "base1", "head": "head2", "features": "features1", "hair": "hair3"}},
        {"number": 10, "slots": ["sprint", "lob", "pass and move", "dribble", "backheel", "shove", "cross"], "position": (0, 5), "look": {"base": "base1", "head": "head2", "features": "features2", "hair": "hair1"}},
        {"number": 9, "slots": ["sprint", "lob", "pass and move", "dribble", "backheel", "shove", "cross"], "position": (2, 3), "look": {"base": "base1", "head": "head1", "features": "features1", "hair": "hair4"}},
    ],
    AWAY: [                                                   # attacking left
        {"number": 33, "slots": ["drop-kick"], "position": (8, 3), "role": "goalkeeper", "look": {"base": "base1", "head": "head1", "features": "features1", "hair": "hair2"}},
        {"number": 89, "slots": ["sprint", "lob", "pass and move", "dribble", "backheel", "shove", "cross"], "position": (7, 2), "look": {"base": "base1", "head": "head3", "features": "features1", "hair": "hair6"}},
        {"number": 38, "slots": ["sprint", "lob", "pass and move", "dribble", "backheel", "shove", "cross"], "position": (6, 4), "look": {"base": "base1", "head": "head3", "features": "features2", "hair": "hair4"}},
        {"number": 20, "slots": ["sprint", "lob", "pass and move", "dribble", "backheel", "shove", "cross"], "position": (6, 1), "look": {"base": "base1", "head": "head2", "features": "features2", "hair": "hair3"}},
        {"number": 39, "slots": ["sprint", "lob", "pass and move", "dribble", "backheel", "shove", "cross"], "position": (4, 5), "look": {"base": "base1", "head": "head1", "features": "features2", "hair": "hair7"}},
        {"number": 87, "slots": ["sprint", "lob", "pass and move", "dribble", "backheel", "shove", "cross"], "position": (4, 3), "look": {"base": "base1", "head": "head2", "features": "features2", "hair": "hair6"}},
    ],
}
INITIAL_BALL = (3, 3)  # centre spot

# --- Computer players ---
# Who plays each team: "human" or "ai". Set both to "ai" to watch.
CONTROLLERS = {HOME: "human", AWAY: "ai"}

# Each team's shirt: the name of a picture in assets/players/shirts (chosen
# on the Quick play screen). Keepers wear their team's shirt for now. A shirt
# that isn't there any more is swapped for the first one that is.
TEAM_SHIRTS = {HOME: "shirt4", AWAY: "shirt5"}

# Which computer player to use:
#   "planner" - plans whole turns and checks them against the opponent's best
#               reply (planner.py). Thinks once per turn, then plays the plan.
#   "mcts"    - Monte Carlo Tree Search, one move at a time (ai.py).
AI_ENGINE = "planner"
AI_PLAN_SECONDS = 5.0     # planner: thinking time at the start of a turn (and after dice)
AI_PLAN_WIDTH = 16        # planner: partial plans kept at each step of the turn search
AI_PLANS_CHECKED = 20     # planner: best plans checked against the opponent's replies
AI_REPLY_WIDTH = 8        # planner: partial plans kept when searching the opponent's replies
AI_REPLIES_CHECKED = 4    # planner: best replies tried against each plan (the worst one counts)

AI_THINK_SECONDS = 1.0    # mcts: search time before each action
AI_MOVE_DELAY = 1.0   # seconds the chosen action is shown before it's played
AI_LOOKAHEAD_TURNS = 4    # turn changes to simulate before judging: 2 = to the end
                          # of the opponent's next turn
AI_EXPLORATION = 0.25     # UCT exploration constant: higher spreads the search over more
                          # alternatives. Moves usually differ by ~0.05 in value, so 1.0
                          # spread it so evenly the choice was near-random; 0.25 tested best.
AI_ACTION_COST = 0.01     # small charge per action used, so an action has to help to be
                          # chosen; stops near-pointless moves winning on noise
AI_WIDENING = 2.0         # progressive widening: a position's moves are ranked by a
AI_WIDENING_POWER = 0.5   # quick check and the search considers the best
                          # AI_WIDENING * visits ** AI_WIDENING_POWER of them
AI_PRIOR_VISITS = 2       # new moves start with this many pretend visits at their quick-check
                          # value, so an unlucky first roll (e.g. a missed 80% shot) can't bury them
AI_FOCUS_RADIUS = 2       # free steps for players within this many tiles of the ball are
                          # searched; players further away step by a quick positioning check
AI_POSITION_MIN_GAIN = 0.005  # a far player only steps if it improves the evaluation this much
AI_PLAYOUT_CANDIDATES = 4  # random moves each simulated player weighs up per step
AI_PLAYOUT_RANDOM = 0.2   # chance a simulated move is purely random instead
AI_SEED = None            # set to a number to make the AI's choices repeatable
AI_DEBUG = False          # print the AI's top candidate moves to the console

# Shape of the "progress" term: the fraction of the way up the pitch, raised to
# this power. 1 = every tile worth the same; 2 = midfield worth a quarter of the
# weight and each tile in the final third worth more, so the AI risks the ball
# to attack instead of sitting on it.
AI_PROGRESS_CURVE = 2.0
# Tiles from the goal at which "progress" stops growing. Closer than this the
# ball is worth only the shot it sets up ("shot_chance", "shot_threat"), so the
# AI shoots instead of holding the ball in the box or by the corner flag.
# None = two tiles beyond the longest shot in SHOT_CHANCE (5 with shots up to 3).
AI_PROGRESS_STOP = None

# How the AI judges a position at the end of its lookahead. See ai.evaluate.
# Every term counts for the team it describes and against its opponent.
# At full time only the score matters: the AI values a final position by
# the goals scored or conceded during its lookahead ("goal" each) plus
# AI_RESULT_WEIGHT for each step up or down from loss to draw to win.
AI_RESULT_WEIGHT = 2.0

# Score awareness: while the AI has the ball, its attacking weights (progress,
# shot_chance, shot_threat, runs) count this much extra, by whether it's
# behind, level or ahead right now. Half of it at kick-off, rising to all of it
# at full time. 0.75 = 75% more. Negative (above -1) makes it play safer.
# Keep (progress + shot_chance) * (1 + behind) + possession below "goal",
# or holding the ball next to goal becomes worth more than shooting.
AI_CHASE_BOOST = {"behind": 0.75, "level": 0.25, "ahead": 0.0}

AI_WEIGHTS = {
    "goal": 2.0,           # per goal scored (or conceded) during the lookahead
    "possession": 0.05,    # having the ball
    "loose_ball": 0.15,    # nobody has it: your nearest player closer to it than theirs
    "progress": 0.9,       # holding the ball: 0 at your own goal up to this at theirs (curved)
    "shot_chance": 0.15,   # times the shot chance from where the ball is, for its holder
    "ball_safety": 0.15,   # minus the chance opponents win the ball next turn (every tackle they can try)
    "shot_threat": 0.45,   # the best shot chance your carrier can set up next turn
    "support": 0.1,        # how safely the carrier can pass to each teammate (interceptions, markers)
    "cover": 0.1,          # defending a carrier: fraction of players goal-side of the ball
    "pressing": 0.08,      # defending a carrier: a player next to them (1) or 2 tiles away (0.5)
    "runs": 0.08,          # with the ball: fraction of teammates ahead of it and unmarked
    "trapped": 0.15,       # with the ball: chance of being tackled on the carrier's safest step, less a safe pass out
}
# Keep possession + progress + shot_chance well below "goal": holding the ball
# next to goal has to be worth less than an 80% shot, or the AI stops shooting.
# "goal" is 2.0 because after a goal the other team kicks off and usually has
# the ball by the end of the lookahead; at 1.0 an unopposed 80% shot looked
# worse than just keeping the ball.
# With these values and AI_PROGRESS_CURVE 2: holding the ball in midfield is
# worth ~0.2, a tile gained ~0.1 up to AI_PROGRESS_STOP, and the AI shoots
# from 3 tiles if it can't get closer that turn. Lower progress or a curve of
# 1 make it sit on the ball: holding safely beats the risk of losing it going
# forward.

# Added by the in-game menu
SHIFTED_ROWS = "top"
