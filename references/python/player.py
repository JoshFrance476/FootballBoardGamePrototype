from dataclasses import dataclass
from typing import Optional


@dataclass
class Player:
    team: int        # config.HOME or config.AWAY
    actions: list    # names of actions in config.ACTIONS, e.g. ["reposition", "pass"]
    facing: int = 0  # hex_math.RIGHT or hex_math.LEFT
    role: str = "outfield"   # "outfield" or "goalkeeper"
    number: Optional[int] = None   # shirt number, 1-99 (INITIAL_SETUP "number")
    look: Optional[dict] = None    # {"base", "head", "features", "hair": picture names} (INITIAL_SETUP "look")
    shirt: Optional[str] = None    # the shirt picture they wear (config.TEAM_SHIRTS when placed)

    @property
    def is_keeper(self):
        return self.role == "goalkeeper"
