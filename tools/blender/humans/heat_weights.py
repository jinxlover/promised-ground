"""B11 step 1: weights for the 39-joint human skeleton, painted by Blender on the CC0 base body every soldier is shaped on.

    blender -b --factory-startup --disable-autoexec --python tools/blender/humans/heat_weights.py -- OUT.npz [--dump]

--dump: writes only the base body (vertices in the game's axes, triangles), which tools/mixamo/skeleton.py reads.
Otherwise: builds the rig of tools/mixamo/skeleton.json as a Blender armature (heads at the joints, tails from the file),
parents the base body to it with automatic (heat) weights, and writes per base vertex the weight of every joint
(columns in skeleton.json order; Rifle is never painted). Vertices heat could not reach get their nearest painted
neighbour's weights. tools/mixamo/reskin.py moves these onto every human model. CPU only, a few seconds.
"""
import json, os, sys
import bpy, numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
BASE = r"E:\Dirtside-data\downloads\human-base\unpacked\human-base-meshes-bundle-v1.4.1\human_base_meshes_bundle.blend"


HEAD_SETS = {17, 2, 3, 4, 5, 6, 7, 8, 22}   # the base body's head and face (build_soldier.py)


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def g2b(p):
    """Game axes (front +X, up +Y, right +Z) to Blender's (front +X, left +Y, up +Z)."""
    return (p[0], -p[2], p[1])


def base_body():
    """The realistic male base body, placed as build_soldiers.base_head places it (1.05 scale, facing +X)."""
    with bpy.data.libraries.load(BASE, link=False) as (_, z):
        z.objects = ["GEO-body_male_realistic"]
    o = z.objects[0]; bpy.context.scene.collection.objects.link(o)
    for m in list(o.modifiers):
        o.modifiers.remove(m)
    o.vertex_groups.clear(); o.parent = None; o.matrix_world.identity()
    co = np.array([v.co[:] for v in o.data.vertices])
    b = np.stack([-co[:, 1], co[:, 0], co[:, 2]], 1) * 1.05
    o.data.vertices.foreach_set("co", b.astype(np.float32).reshape(-1)); o.data.update()
    return o, np.stack([b[:, 0], b[:, 2], -b[:, 1]], 1)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out = args[0]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    body, game = base_body()
    if "--dump" in args:
        tris = [(p.vertices[0], p.vertices[k], p.vertices[k + 1]) for p in body.data.polygons for k in range(1, len(p.vertices) - 1)]
        np.savez(out, v=game, tris=np.array(tris)); print("dumped", len(game), "vertices"); return
    d = json.load(open(os.path.join(ROOT, "tools", "mixamo", "skeleton.json")))
    names, parents = d["names"], d["parents"]
    arm_data = bpy.data.armatures.new("SoldierRig"); arm = bpy.data.objects.new("SoldierRig", arm_data)
    bpy.context.scene.collection.objects.link(arm); bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for n in names:
        eb = arm_data.edit_bones.new(n); m = np.array(d["bind"][n]).reshape(4, 4)
        eb.head = g2b(m[:3, 3]); eb.tail = g2b(d["tail"][n]); eb.use_deform = n != "Rifle"
    for n, p in zip(names, parents):
        if p >= 0:
            arm_data.edit_bones[n].parent = arm_data.edit_bones[names[p]]
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT"); body.select_set(True); arm.select_set(True); bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    W = np.zeros((len(game), len(names)))
    gi = {g.index: names.index(g.name) for g in body.vertex_groups if g.name in names}
    for v in body.data.vertices:
        for e in v.groups:
            if e.group in gi:
                W[v.index, gi[e.group]] = e.weight
    painted = W.sum(1) > 1e-6
    print("heat reached", int(painted.sum()), "of", len(W), "vertices; joints with weight:", int((W.max(0) > 0.01).sum()))
    if not painted.all():
        src = np.nonzero(painted)[0]
        for i in np.nonzero(~painted)[0]:
            W[i] = W[src[np.argmin(((game[src] - game[i]) ** 2).sum(1))]]
    W /= W.sum(1, keepdims=True)
    # The skull is one rigid piece on Head: heat spreads Neck up to the crown (a quarter at brow height). On the head's
    # face sets Head takes over between 1.53 and 1.585 m, and everything above 1.60 m is Head. (reskin.py keeps Head
    # off anything that did not hang on Head before, so collars and the first-person legs model stay off the head.)
    fs = body.data.attributes[".sculpt_face_set"]; head = np.zeros(len(game), bool)
    for p in body.data.polygons:
        if fs.data[p.index].value in HEAD_SETS:
            head[list(p.vertices)] = True
    y = game[:, 1]
    share = smoothstep(1.53, 1.585, y) * head
    share = np.maximum(share, smoothstep(1.585, 1.60, y))
    hot = np.zeros(len(names)); hot[names.index("Head")] = 1
    W = W * (1 - share[:, None]) + share[:, None] * hot
    np.savez(out, v=game, w=W, names=np.array(names))
    print("wrote", out)


main()
