"""v0.3.10: the Snuffer's two card pictures (our men's Rocket bug), from its own model, darts and colours (tools/blender/bugs/snuffer.py, dart.py), rendered by render_cards.py:

    bug.snuffer    the field book's card: hunting, dug in, its four stalks up. That is how it is known
    make.snuffer   the bug player's tile at the Great Comb: the same body walking, its stalks lying forward in their forks, from a little higher

The pose is the aim clip's own turns put on the model's joints, so the card shows what the game draws."""
import json, math, os, struct

import bpy
from mathutils import Matrix, Quaternion, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))


def _first_frame(clip):
    """Joint names, the root's place and every joint's turn in a clip's first frame (game axes; Anim/AnimClip.cs)."""
    d = open(os.path.join(ROOT, "assets", "anim", clip + ".wlanim"), "rb").read(); n = struct.unpack_from("<I", d, 8)[0]; at = 24; names = []
    for _ in range(n): k = d[at]; names.append(d[at + 1:at + 1 + k].decode()); at += 5 + k
    v = struct.unpack_from(f"<{3 + 4 * n}f", d, at); return names, v[:3], [v[3 + 4 * i:7 + 4 * i] for i in range(n)]


def _joints():
    """The bug's joints as the file has them: name -> (parent, place from its parent), game axes."""
    d = open(os.path.join(ROOT, "assets", "models", "bug_snuffer.glb"), "rb").read(); js = json.loads(d[20:20 + struct.unpack_from("<I", d, 12)[0]]); up = {c: i for i, x in enumerate(js["nodes"]) for c in x.get("children", [])}
    return {js["nodes"][j]["name"]: (js["nodes"][up[j]]["name"] if up.get(j) in js["skins"][0]["joints"] else None, js["nodes"][j]["translation"]) for j in js["skins"][0]["joints"]}


TURN = Matrix(((1, 0, 0), (0, 0, -1), (0, 1, 0)))   # game (x, y, z) -> Blender (x, -z, y)


def _snuffer(k, clip=None, yaw=-10.0):
    """The bug (posed in a clip's first frame, or at rest) with its four darts in their cups."""
    h = k.load("bug_snuffer", yaw=yaw); arm = next(o for o in bpy.data.objects if o.type == "ARMATURE"); rest = _joints(); world = {}
    if clip: names, root, turns = _first_frame(clip)
    else: names = list(rest); root = rest[names[0]][1]; turns = [(0, 0, 0, 1)] * len(names)
    for n, q in zip(names, turns):
        up, t = rest[n]; m = Matrix.Translation(TURN @ Vector(t if up else root)) @ (TURN @ Quaternion((q[3], q[0], q[1], q[2])).to_matrix() @ TURN.transposed()).to_4x4(); world[n] = world[up] @ m if up else m
    still = {}
    for n in names: up, t = rest[n]; still[n] = (still[up] if up else Vector((0, 0, 0))) + TURN @ Vector(t)
    for n in names:                                                    # parents first: each joint's turn and place, kept against the bone's own rest
        b = arm.pose.bones[n]; b.matrix = world[n] @ Matrix.Translation(-still[n]) @ b.bone.matrix_local; bpy.context.view_layer.update()
    for o in [o for o in bpy.data.objects if o.type == "MESH"]:           # made plain meshes, so the picture's framing sees the pose
        ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = bpy.data.meshes.new_from_object(ev); mw = o.matrix_world.copy(); o.modifiers.clear(); o.parent = None; o.data = me; o.matrix_world = mw
    facts = json.load(open(os.path.join(ROOT, "assets", "models", "bug_snuffer.body.json"), encoding="utf-8"))
    for i in range(1, 5):
        before = set(bpy.data.objects); d = k.load("held_dart"); j = facts["sockets"][f"dart_{i}"]; d.parent = None; d.matrix_world = h.matrix_world @ world[j] @ Matrix.Translation(TURN @ Vector(facts[f"dart_{i}"]))
    bpy.data.objects.remove(arm); _normals(); k.look_shell("bug_snuffer")


def _normals():
    for m in bpy.data.materials:
        if not m.name.startswith("card:") or not m.use_nodes: continue
        _, model, set_name = m.name.split(":"); path = os.path.join(ROOT, "assets", "textures", "models", model, set_name, "nor_gl.png"); nt = m.node_tree; b = nt.nodes["Principled BSDF"]
        if not os.path.exists(path) or b.inputs["Normal"].is_linked: continue
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(path, check_existing=True); t.image.colorspace_settings.name = "Non-Color"; n = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(t.outputs[0], n.inputs["Color"]); nt.links.new(n.outputs[0], b.inputs["Normal"])


def cards(k):
    if not os.path.exists(os.path.join(ROOT, "assets", "models", "bug_snuffer.glb")): return {}
    def bug():
        """The Rocket bug dug in, its four stalks standing."""
        _snuffer(k, "bug_snuffer_aim", yaw=-4)
    def make():
        """The same bug walking, its stalks lying in their forks."""
        _snuffer(k, "bug_snuffer_walk", yaw=14)
    return {"bug.snuffer": bug, "make.snuffer": make}
