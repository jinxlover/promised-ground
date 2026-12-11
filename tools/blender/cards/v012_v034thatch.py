"""v0.3.4 (v034-thatch): card pictures rendered by tools/blender/render_cards.py (it loads this file and calls cards(k), k being render_cards).

    recipe.thatch    the Thatch from its own model (tools/blender/build_thatch.py): hull, the slatted hood turned a little toward the camera, the three barrels
                     raised to 40 degrees, with its own textures, normal maps and the army's paint, as the game draws it

The lesson "round" is drawn in tools/icons/v012/v034thatch.py.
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
        if not model.startswith("thatch"):
            continue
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
    def recipe_thatch():
        """The Thatch: hull, hood turned 20 degrees, barrels raised 40, as the game poses its pieces (thatch.vehicle.json)."""
        v = k.vehicle("thatch")
        hull = k.load("thatch_hull")
        hood = k.load("thatch_hood", v["turret_at"], hull, yaw=20)
        k.load("thatch_barrels", v["gun_at"], hood, pitch=40)
        _normals()

    return {"recipe.thatch": recipe_thatch}
