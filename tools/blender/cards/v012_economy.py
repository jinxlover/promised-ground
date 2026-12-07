"""v0.1.2 (economy W1): the Clearing squad's card picture (make.clearing): its sergeant in front, two of his men behind, from the game's own soldier models.
render_cards.py loads this module (cards(k)); the homes' and piles' cards are build_homes.py's (they have built models)."""


def cards(k):
    def make_clearing():
        """The Clearing squad (B17 4): a sergeant, short guns and grenade baskets, eight men; three of them shown."""
        k.load("soldier_sergeant", (0.45, 0, 0.0), yaw=-6); k.load("soldier_rifle", (-0.45, 0, -0.75), yaw=8); k.load("soldier_rifle", (-0.55, 0, 0.8), yaw=-12)
    return {"make.clearing": make_clearing}
