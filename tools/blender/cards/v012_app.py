"""v0.1.2 (app; B13 gap 63): the field book's bug cards, rendered by tools/blender/render_cards.py (it loads this file and calls cards(k), k being render_cards).

    bug.<name>   every bug kind of data/battle/bodies.json, from the game's own model (assets/models/bug_<name>.glb, its near level) in its own
                 textures (assets/textures/models/bug_<name>/body: Diffuse, arm and the normal map), standing in its rest pose, front three-quarter.

The field book shows a bug's card only once our side has seen one in the war (src/Dirtside/Play/FieldBook.cs); make_icons.py puts them on the sheet as card.bug.<name>.
"""
import os

import bpy

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
LOOKED = {"verger"}  # v0.3.3 (v033-hill): bugs whose card takes the game's shell colour (render_cards.look_shell): the Verger's blue-black ore is not in its painted texture
BUGS = ["hurrier", "shoveller", "bier", "beadle", "censer", "porter", "taper", "mason", "biter", "guard", "chrism", "lych", "verger", "mourner"]  # v0.3.1: the Medbug (the bugs' Chrism); v0.3.3 (v033-pit): the Lych; v0.3.3 (v033-hill): the Hill bug; v0.3.3 (v033-bomber): the Bomber bug (the bugs' Mourner)


def _normals():
    """Adds each own.* material's normal map (nor_gl.png beside its Diffuse), which render_cards.own leaves out, so the shell reads as the game shades it."""
    for m in bpy.data.materials:
        if not m.name.startswith("card:") or not m.use_nodes: continue
        _, model, set_name = m.name.split(":"); path = os.path.join(ROOT, "assets", "textures", "models", model, set_name, "nor_gl.png")
        if not os.path.exists(path): continue
        nt = m.node_tree; b = nt.nodes["Principled BSDF"]
        if b.inputs["Normal"].is_linked: continue
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(path, check_existing=True); t.image.colorspace_settings.name = "Non-Color"
        n = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(t.outputs[0], n.inputs["Color"]); nt.links.new(n.outputs[0], b.inputs["Normal"])


def cards(k):
    def one(name):
        def picture():
            k.load("bug_" + name, yaw=-10); _normals()
            if name in LOOKED: k.look_shell("bug_" + name)  # v0.3.3 (v033-hill): coloured as the game colours it
        picture.__doc__ = f"The {name} bug from its own model and textures, rest pose."
        return picture
    return {"bug." + n: one(n) for n in BUGS if os.path.exists(os.path.join(ROOT, "assets", "models", f"bug_{n}.glb"))}
