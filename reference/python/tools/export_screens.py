"""Screenshots of every screen of the Python game, as a visual reference for
the C# port.

Run from the game folder:   python tools/export_screens.py [out folder] [width] [height]

Writes PNGs (default: ./export/screens at 1920 x 1009, a maximised window on a
1080p monitor). Uses the real assets folder and the settings in config.py,
which it never changes (a throwaway replay is saved in a temporary folder).
"""
import os
import sys
import tempfile
import traceback

os.environ.setdefault("SDL_VIDEODRIVER", "dummy")
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import pygame                                   # noqa: E402
import config                                   # noqa: E402
import actions                                  # noqa: E402
actions.validate_config()
import main                                     # noqa: E402
import menu                                     # noqa: E402
import render                                   # noqa: E402
import replay as replay_module                  # noqa: E402
from game import STEP, Move                     # noqa: E402


def main_():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join("export", "screens")
    size = (int(sys.argv[2]), int(sys.argv[3])) if len(sys.argv) > 3 else (1920, 1009)
    os.makedirs(out, exist_ok=True)
    config.REPLAY_FOLDER = tempfile.mkdtemp(prefix="replays-")
    pygame.init()
    window = pygame.display.set_mode(size)
    app = main.App(window)
    saved = []

    def shot(name, *stack, before=None):
        """Show the screen on top of the stack (over a main menu) and save it."""
        app.stack = [menu.MainMenu(app), *stack] if stack else [menu.MainMenu(app)]
        try:
            if before:
                before(app.stack[-1])
            app.update()
            app.paint(app.stack[-1])
            app.show()
            path = os.path.join(out, f"{len(saved) + 1:02d}_{name}.png")
            pygame.image.save(window, path)
            saved.append(path)
        except Exception:
            traceback.print_exc()
            print(f"could not draw {name}")

    def click_tile(screen, coord):
        with render.match_view():
            pos = tuple(map(round, render.tile_centre(*coord)))
        for kind in (pygame.MOUSEBUTTONDOWN, pygame.MOUSEBUTTONUP):
            screen.handle(pygame.event.Event(kind, button=1, pos=pos))
        return pos

    shot("main_menu")
    shot("quick_play", menu.QuickPlayScreen(app))
    shot("campaign", menu.CampaignScreen(app))
    shot("settings", menu.MatchScreen(app))
    shot("pitch_and_rules", menu.RulesScreen(app))
    actions_screen = menu.ActionsScreen(app)
    shot("actions_editor", actions_screen)
    shot("new_action", actions_screen, menu.NewActionScreen(app, actions_screen))
    shot("formation", menu.FormationScreen(app))

    def select_first(screen):
        team, entry = next((t, e) for t, entries in config.INITIAL_SETUP.items() for e in entries
                           if e.get("role") != "goalkeeper")
        screen.select((team, entry))
    shot("formation_player_selected", menu.FormationScreen(app), before=select_first)
    shot("campaign_team", menu.FormationScreen(app, teams=(config.HOME,)))
    shot("rankings", menu.RankingsScreen(app))
    shot("ranked_team_view", menu.TeamViewScreen(app, 1))

    # A match: kick-off, a selected player aiming a pass with a route shown, paused, a note
    controllers = dict(config.CONTROLLERS)
    config.CONTROLLERS = {config.HOME: "human", config.AWAY: "human"}
    try:
        game_screen = menu.GameScreen(app)
        shot("match_kickoff", game_screen)
        game = game_screen.game
        carrier = next(t for t in game.board if t.player and t.player.team == game.active_team
                       and t.player.role != "goalkeeper")
        game.board.ball = carrier.coord
        click_tile(game_screen, carrier.coord)
        passes = [n for n in carrier.player.actions if "pass" in n]
        if passes:
            game.choose_action(passes[0])
            target = sorted(game.targets)[0] if game.targets else None
            if target is not None:
                with render.match_view():
                    pos = tuple(map(round, render.tile_centre(*target)))
                game_screen.handle(pygame.event.Event(pygame.MOUSEMOTION, pos=pos, rel=(0, 0),
                                                      buttons=(0, 0, 0)))
        shot("match_pass_aimed", game_screen)
        shot("match_paused", game_screen, menu.PauseScreen(app, game_screen))
        shot("match_timestamp_note", game_screen,
             menu.NoteScreen(app, "Add a timestamp", "", lambda text: None, game_screen))

        # Play a few steps, save the replay, then the replay screens and full time
        game.selected = None
        game.action = None
        for _ in range(3):
            tile = next((t for t in game.own_tiles() if game.can_step(t) and game.step_targets(t)), None)
            if tile is None:
                break
            game.perform(Move(tile.coord, STEP, game.step_targets(tile)[0]))
            game.end_turn()
        game_screen.save_replay()
        game.over = True
        shot("match_full_time", game_screen)
    finally:
        config.CONTROLLERS = controllers

    shot("replays", menu.ReplayListScreen(app))
    files = sorted(os.listdir(config.REPLAY_FOLDER))
    if files:
        path = os.path.join(config.REPLAY_FOLDER, files[-1])
        viewer = menu.ReplayScreen(app, path, replay_module.load(path))
        viewer.go(min(2, len(viewer.record["frames"]) - 1))
        shot("replay_viewer", viewer)
        shot("replay_timestamps", menu.ReplayListScreen(app), viewer, menu.TimestampsScreen(app, viewer))
        shot("replay_settings", menu.ReplayListScreen(app), viewer, menu.ReplaySettingsScreen(app, viewer.record))
    shot("ranking_settings", menu.RankingsScreen(app), menu.RankingSettingsScreen(app))

    print(f"{len(saved)} screens saved to {out}")


if __name__ == "__main__":
    main_()
