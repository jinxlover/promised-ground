"""v0.1.2 (vehiclelook): card pictures rendered by tools/blender/render_cards.py (it loads this file and calls cards(k), k being render_cards).

    recipe.gun_tank    the howitzer tank from its own model (tools/blender/build_howitzer_tank.py): hull, the open-backed turret turned a little
                       toward the camera, the pit's howitzer raised, with its own textures, normal maps and the army's paint, as the game draws it

The research icon (howitzer_tank) and the vehicle's label icon are drawn from the same model's lines in tools/icons/v012/vehiclelook.py.
"""
import os

import bpy

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))


def _normals():
    """Each card:<model>:<set> material gets its normal map (nor_gl.png beside its Diffuse), which render_cards.own leaves out."""
    for m in bpy.data.materials:
        if not m.name.startswith("card:") or not m.use_nodes:
            continue
        _, model, set_name = m.name.split(":")
        path = os.path.join(ROOT, "assets", "textures", "models", model, set_name, "nor_gl.png")
        nt = m.node_tree
        b = nt.nodes.get("Principled BSDF")
        if not os.path.exists(path) or b is None or b.inputs["Normal"].is_linked:
            continue
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(path, check_existing=True)
        t.image.colorspace_settings.name = "Non-Color"
        n = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(t.outputs[0], n.inputs["Color"])
        nt.links.new(n.outputs[0], b.inputs["Normal"])


def cards(k):
    def recipe_gun_tank():
        """The howitzer tank: hull, turret turned 15 degrees, gun raised 20, as the game poses its pieces (howitzer_tank.vehicle.json)."""
        v = k.vehicle("howitzer_tank")
        hull = k.load("howitzer_tank_hull")
        turret = k.load("howitzer_tank_turret", v["turret_at"], hull, yaw=15)
        k.load("howitzer_tank_gun", v["gun_at"], turret, pitch=20)
        _normals()

    return {"recipe.gun_tank": recipe_gun_tank}
