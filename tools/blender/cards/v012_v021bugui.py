"""v0.2.1 (track v021-bugui): the bug player's cards, rendered by tools/blender/render_cards.py (it loads every v012_*.py here and calls cards(k), k being render_cards).

    building.<kind>   the Great Comb (hive) and every bug building that may be grown (war.json side "bugs", canBuild: hive_pit, hive_garden, bug_burrow,
                      psy_tower), from the game's own grown model (assets/places/<kind>.place, its near level, fully grown, whole) in the places' own
                      layer textures, as tools/blender/bugworks/pictures.py shows them
    make.nest         a household: a cluster of the game's own bug bodies (assets/models/bug_<name>.glb, near level, own textures and normal maps), rest pose

All on the processor (render_cards' preview.render, clear background, even light). make_icons.py puts them on the sheet as card.building.<kind> and card.make.nest.
"""
import json
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__)); BLENDER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(BLENDER)); PLACES = os.path.join(ROOT, "assets", "places")
# the household's look: a Hurrier in front, the diggers and carriers round it, its Beadle behind (game metres: x front, z right)
HOUSEHOLD = [("beadle", (-2.6, 0, 0.0), 0), ("shoveller", (-0.6, 0, -2.3), 20), ("porter", (-1.9, 0, 1.7), -5), ("biter", (-0.2, 0, 1.9), -30), ("hurrier", (1.3, 0, -0.5), -10), ("hurrier", (0.9, 0, 1.0), 12)]  # the Bier (6 m) left out: it would hide the rest


def _pictures():
    """tools/blender/bugworks/pictures.py (its read_place, materials and to_mesh), loaded once."""
    folder = os.path.join(BLENDER, "bugworks")
    if folder not in sys.path: sys.path.insert(0, folder)
    import pictures  # noqa: E402
    return pictures


def _normals():
    """Each own.* bug material's normal map (nor_gl.png beside its Diffuse), as the field book's bug cards add it (v012_app.py)."""
    for m in bpy.data.materials:
        if not m.name.startswith("card:") or not m.use_nodes: continue
        _, model, set_name = m.name.split(":"); path = os.path.join(ROOT, "assets", "textures", "models", model, set_name, "nor_gl.png")
        if not os.path.exists(path): continue
        nt = m.node_tree; b = nt.nodes["Principled BSDF"]
        if b.inputs["Normal"].is_linked: continue
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(path, check_existing=True); t.image.colorspace_settings.name = "Non-Color"
        n = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(t.outputs[0], n.inputs["Color"]); nt.links.new(n.outputs[0], b.inputs["Normal"])


def cards(k):
    war = json.load(open(os.path.join(ROOT, "data", "battle", "war.json"), encoding="utf-8"))
    kinds = [b["name"] for b in war["buildings"] if b.get("side") == "bugs" and (b.get("canBuild") or b.get("does") == "headquarters")]

    def place(kind):
        def picture():
            pc = _pictures(); mats = pc.materials(); pc.to_mesh(pc.placed(PLACES, kind), kind, mats, level=0, built=1.0, health=1.0, seed=None)
        picture.__doc__ = f"The {kind} from its own grown model, fully grown and whole."
        return picture

    def make_nest():
        for name, at, yaw in HOUSEHOLD:
            if os.path.exists(os.path.join(ROOT, "assets", "models", f"bug_{name}.glb")): k.load("bug_" + name, at, yaw=yaw)
        _normals()

    def make_verger():
        """v0.3.3 (v033-hill): a Verger household: the Hill bug in front, a few of its household in rows in its lee."""
        k.load("bug_verger", (0, 0, 0), yaw=0)
        for name, at, yaw in VERGER_HOUSE:
            if os.path.exists(os.path.join(ROOT, "assets", "models", f"bug_{name}.glb")): k.load("bug_" + name, at, yaw=yaw)
        _normals(); k.look_shell("bug_verger")  # its blue-black ore, as the game colours it

    out = {"building." + n: place(n) for n in kinds if os.path.exists(os.path.join(PLACES, n + ".place"))}
    out["make.nest"] = make_nest
    if os.path.exists(os.path.join(ROOT, "assets", "models", "bug_verger.glb")): out["make.verger"] = make_verger
    return out


# v0.3.3 (v033-hill): the household close behind the Hill bug's right flank (game metres: x front, z right), where the card's three-quarter view sees them
VERGER_HOUSE = [("shoveller", (-5.0, 0, 9.8), 5), ("hurrier", (-2.5, 0, 11.2), -8), ("hurrier", (-7.8, 0, 12.0), 10), ("hurrier", (-9.5, 0, 9.4), 0), ("beadle", (-12.0, 0, 11.0), 0)]
