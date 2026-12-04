"""Dead trees of the battlefield: bare, broken, snapped and leaning. Bark only, no leaves, no snow.

Run: blender -b --factory-startup --python tools/blender/build_dead_trees.py [-- --preview]
Writes assets/models/dead_tree_{a,b,c,d}.glb (LOD0 about 3,000 triangles, LOD1 under 400: woods of thousands are seen at once).
"""
import math, os, random, sys
from mathutils import Vector
sys.path.insert(0, os.path.dirname(__file__))
import branching, common  # noqa: E402

PREVIEW = "--preview" in common.script_args()
# name: seed, height, trunk radius, height it snapped at (None: whole), chance a limb is broken off short, children
KINDS = {
    "dead_tree_a": (3, 9.5, 0.24, None, 0.35, [13, 4, 2, 0]),
    "dead_tree_b": (7, 10.0, 0.30, 5.6, 0.55, [15, 4, 2, 0]),
    "dead_tree_c": (12, 9.0, 0.33, 2.7, 0.85, [12, 2, 0, 0]),
    "dead_tree_d": (21, 7.5, 0.16, None, 0.45, [10, 4, 2, 0]),
}


def cut(branch, keep):
    """Breaks a branch off after this share of its length; what grew beyond is gone."""
    n = max(2, int(round(len(branch.points) * keep))); end = branch.points[n - 1]; gone = branch.points[n:]
    branch.children = [c for c in branch.children if not gone or min((c.points[0] - p).length for p in branch.points[:n]) <= min((c.points[0] - p).length for p in gone)]
    branch.points, branch.radii = branch.points[:n], branch.radii[:n]; return end


def splinters(builder, rng, at, radius, bark):
    """Torn wood standing up round a break."""
    for k in range(9):
        a = k / 9 * math.tau + rng.uniform(-0.2, 0.2); r = radius * rng.uniform(0.45, 0.95); h = radius * rng.uniform(1.0, 4.2); p = at + Vector((math.cos(a) * r, math.sin(a) * r, -0.15))
        q = p + Vector((math.cos(a) * radius * 0.25, math.sin(a) * radius * 0.25, h + 0.15)); common.tube(builder, [p, (p + q) / 2, q], [radius * 0.30, radius * 0.2, 0.004], bark, 4, uv_scale=3.3, colour_fn=lambda co, d, t: (0, 0, 1, 1))


def build(name, seed, height, radius, snapped, broken, children):
    common.reset_scene(); rng = random.Random(seed * 911)
    style = branching.Style(levels=4, children=children, seg_len=[0.7, 0.6, 0.5, 0.45, 0.3], wander=[0.07, 0.17, 0.25, 0.3, 0.3], upward=[0.02, 0.05, 0.02, 0, 0], child_start=[0.28, 0.2, 0.2, 0.1], length_ratio=[0.46, 0.5, 0.5, 0.4],
                            angle=[(0.7, 1.25), (0.5, 1.1), (0.5, 1.0), (0.5, 0.9)], min_radius=[0.05, 0.026, 0.016, 0.011, 0.008])
    style.length_scale = [height, height * 0.4, height * 0.18, 0.6]
    lean = Vector((rng.uniform(-0.12, 0.12), rng.uniform(-0.12, 0.12), 1)).normalized(); root = branching.grow(rng, style, Vector((0, 0, -0.5)), lean, height + 0.5, radius, 0)
    for i, p in enumerate(root.points): root.radii[i] *= 1 + 0.7 * math.exp(-max(p.z, 0) / 0.35)
    top = cut(root, (snapped + 0.5) / (height + 0.5)) if snapped else None
    for b in list(root.walk()):
        if b.level >= 1 and rng.random() < broken: cut(b, rng.uniform(0.15, 0.6))
    bark = common.material("bark", (0.80, 0.76, 0.72, 1.0)); centre = Vector((0, 0, height * 0.55)); lods = []
    for level, sides in ((3, [9, 5, 3, 3, 3]), (2, [4, 3, 3, 3, 3])):
        if sides[0] == 4:                       # far level: the same limbs with a third of the bends
            for q in root.walk():
                if len(q.points) > 3: q.points, q.radii = q.points[:-1:3] + [q.points[-1]], q.radii[:-1:3] + [q.radii[-1]]
        b = common.MeshBuilder(); branching.mesh_skeleton(b, root, bark, level, sides, centre, height * 0.5)
        if top is not None: splinters(b, random.Random(seed), top, root.radii[-1], bark)
        lods.append(b)
    print(name, "triangles", [b.triangle_count() for b in lods]); objs = [lods[0].build("LOD0"), lods[1].build("LOD1")]
    common.export_glb(objs, os.path.join(common.MODELS, name + ".glb"), 9000, 3000)
    if PREVIEW:
        import preview
        objs[1].hide_render = True; preview.render([objs[0]], os.path.join(common.PREVIEWS, name + ".png"), pitch=25, yaw=-20, distance=height * 2.4, samples=12)


for n, k in KINDS.items(): build(n, *k)
