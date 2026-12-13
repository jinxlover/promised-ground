"""v0.3.10 (aircraft art): card pictures rendered by tools/blender/render_cards.py (it loads this file and calls cards(k), k being render_cards): the Sparrow with bombs on its
rails and its flaps part down, the Billygoat with its fans a little ahead and its door guns out, the Lifter Mach 1 with its doors open and its guns swung out; from their own models, sidecars and maps
(tools/blender/build_air.py), as the game stands them."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


def cards(k):
    import build_air as b

    def recipe_sparrow():
        b.stand("sparrow", {"flap_l": 20, "flap_r": 20}, loads={"racks": "round_air_bomb"})

    def recipe_billygoat():
        b.stand("billygoat", {"arm_l": -14, "arm_r": -14, "fan_l": 13, "fan_r": 37, "gun": -8}, loads={"rocket_slots": "round_air_rocket_tip"})

    def recipe_lifter():
        b.stand("lifter", {"fan_lf": 11, "fan_rf": 40, "fan_lb": 25, "fan_rb": 5, "door_l": 2.18, "door_r": 2.18, "door_arm_l": 90, "door_gun_l": -12, "door_arm_r": -90, "door_gun_r": -12})

    return {"recipe.sparrow": recipe_sparrow, "recipe.billygoat": recipe_billygoat, "recipe.lifter": recipe_lifter}
