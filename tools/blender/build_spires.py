"""The bugs' world grows spires (Build 5, item 32, plan AC section 4): tall organic spires, ribbed and twisted, swelling from root flanges, with
fins and tendrils, and broken spire stumps where humans burnt them down. They stand where the land has woods (GroundDressing) instead of dead trees.
Reason in docs/design/GAME_BIBLE.md (register): the planet must read as alive and alien where bugs live, and the woods need a shape that is not an Earth tree.

Run: blender -b --factory-startup --python tools/blender/build_spires.py -- [--look planet.json] [--out folder] [--preview]
Writes spire_a, spire_b, spire_c and spire_stump .glb (LOD0 at most 4,500 triangles: 1.5 times a dead tree's 3,000; LOD1 under 600: groves of thousands).
Colours: planet.json "look" spire and spireRib (the material factors of leather.spire and leather.spirerib), so the art branch's palette shows.
Until the owner approves the new look the models live on the art branch; the game keeps today's dead trees (GroundDressing.TreeNames).
"""
import json, math, os, random, sys
from mathutils import Vector
sys.path.insert(0, os.path.dirname(__file__))
import common  # noqa: E402

ARGS = common.script_args()
def arg(name, default):
    return ARGS[ARGS.index(name) + 1] if name in ARGS else default
PREVIEW = "--preview" in ARGS
LOOK = json.load(open(arg("--look", os.path.join(common.PROJECT, "data", "battle", "planet.json")), encoding="utf-8"))["look"]
OUT = os.path.abspath(arg("--out", common.MODELS))
RENDERS = arg("--renders", os.path.join(common.PREVIEWS, "spires"))

# name: seed, height, base radius, twist (turns), lean, fins, broken (share of the height left, None: whole)
KINDS = {
    "spire_a": (11, 16.0, 1.45, 0.9, 0.06, 3, None),
    "spire_b": (23, 22.0, 1.85, 1.4, 0.10, 4, None),
    "spire_c": (37, 10.5, 1.05, 0.6, 0.16, 2, None),
    "spire_stump": (51, 14.0, 1.55, 0.8, 0.05, 2, 0.28),
}


def lin_colour(key, k=1.0):
    c = LOOK[key]; m = max(c) or 1.0; s = max(1.0, m)  # factors stay within 0..1: the look's linear colour, brightened to the texture's scale
    return tuple(min(1.0, v / s * k) for v in c) + (1.0,)


def spine(rng, height, lean, steps):
    """The spire's middle line: up, leaning a little, wandering slowly."""
    way = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0)).normalized() * lean; pts = []; p = Vector((0, 0, -0.6))
    for i in range(steps + 1):
        t = i / steps; pts.append(p.copy())
        p += Vector((way.x + 0.05 * math.sin(t * 7 + rng.random()), way.y + 0.05 * math.cos(t * 5 + rng.random()), 1)).normalized() * (height + 0.6) / steps
    return pts


def build(name, seed, height, radius, twist, lean, fins, broken):
    common.reset_scene(); rng = random.Random(seed * 977)
    body = common.material("leather.spire", lin_colour("spire", 2.2), roughness=0.85)
    rib = common.material("leather.spirerib", lin_colour("spireRib", 2.2), roughness=0.7)
    lods = []
    for level, (steps, sides, ribs) in enumerate(((26, 14, 7), (9, 6, 0))):
        b = common.MeshBuilder(); pts = spine(random.Random(seed), height, lean, steps); keep = len(pts) if broken is None else max(3, int(len(pts) * broken))
        pts = pts[:keep]; n = len(pts)
        # Swelling from root flanges, bulging in two places, thinning to a hooked point (or torn off short).
        radii = []
        for i, p in enumerate(pts):
            t = i / (len(spine(random.Random(seed), height, lean, steps)) - 1); r = radius * (1 - t) ** 0.85 * (1 + 0.55 * math.exp(-t * 14)) * (1 + 0.28 * math.sin(t * 9.0 + seed)) * (1 + 0.12 * math.sin(t * 23.0 + seed * 2)) + 0.02
            radii.append(r)
        if broken is not None: radii[-1] = radii[-2] * 0.92
        def shade(co, d, t):
            low = max(0.0, 1.0 - co.z / 1.2); groove = 0.75 + 0.25 * math.cos(math.atan2(d.y, d.x) * max(ribs, 1) + co.z * twist * 0.4)
            return (0.0, low * 0.8, groove * (0.65 + 0.35 * min(1.0, co.z / 2.0)), 1.0)
        common.tube(b, pts, radii, body, sides, uv_scale=0.8, colour_fn=shade, cap_end=broken is None, twist=twist * math.tau / max(n, 1) / 4)
        # Ribs: raised cords spiralling up the body.
        for k in range(ribs):
            a0 = k / ribs * math.tau; cord = []; cr = []
            for i, p in enumerate(pts):
                t = i / max(n - 1, 1); a = a0 + twist * math.tau * t * (n / max(len(pts), 1)); d = Vector((math.cos(a), math.sin(a), 0))
                cord.append(p + d * radii[i] * 0.96); cr.append(max(0.015, radii[i] * 0.16))
            common.tube(b, cord[::2] + [cord[-1]], cr[::2] + [cr[-1]], rib, 4, uv_scale=1.5, colour_fn=lambda co, d, t: (0.0, 0.2, 0.8, 1.0), cap_end=False)
        # Fins and tendrils: thin curved blades leaving the body and curling up.
        if level == 0:
            for f in range(fins):
                at = pts[int((0.25 + 0.5 * (f + 0.5) / fins) * (n - 1))]; i = pts.index(at); a = rng.uniform(0, math.tau); d = Vector((math.cos(a), math.sin(a), 0.35)).normalized()
                length = height * rng.uniform(0.12, 0.22); tip = at + d * radii[i] + d * length + Vector((0, 0, length * 0.8))
                mid = (at + tip) / 2 + Vector((0, 0, length * 0.2)) + d * length * 0.15
                common.tube(b, [at + d * radii[i] * 0.5, mid, tip], [radii[i] * 0.32, radii[i] * 0.16, 0.01], rib, 5, uv_scale=1.5, colour_fn=lambda co, d, t: (0.0, 0.0, 0.85, 1.0))
            # Root flanges spreading over the ground.
            for f in range(5):
                a = f / 5 * math.tau + rng.uniform(-0.3, 0.3); d = Vector((math.cos(a), math.sin(a), 0))
                common.tube(b, [Vector((0, 0, 0.9)) + d * radius * 0.4, Vector((0, 0, 0.2)) + d * radius * 1.4, Vector((0, 0, -0.15)) + d * radius * 2.3],
                            [radius * 0.42, radius * 0.26, 0.03], body, 6, uv_scale=0.8, colour_fn=lambda co, d, t: (0.0, 0.8, 0.6, 1.0))
            if broken is not None:
                # Torn top: charred, ragged shards standing round the break.
                top = pts[-1]; r = radii[-1]
                for k in range(8):
                    a = k / 8 * math.tau + rng.uniform(-0.2, 0.2); p = top + Vector((math.cos(a), math.sin(a), 0)) * r * rng.uniform(0.5, 0.9); q = p + Vector((math.cos(a) * r * 0.2, math.sin(a) * r * 0.2, r * rng.uniform(0.6, 2.2)))
                    common.tube(b, [p - Vector((0, 0, 0.1)), (p + q) / 2, q], [r * 0.32, r * 0.18, 0.01], rib, 4, uv_scale=1.5, colour_fn=lambda co, d, t: (0.0, 0.1, 0.45, 1.0))
        lods.append(b)
    print(name, "triangles", [b.triangle_count() for b in lods]); objs = [lods[0].build("LOD0"), lods[1].build("LOD1")]
    common.export_glb(objs, os.path.join(OUT, name + ".glb"), 4500, 600)
    if PREVIEW:
        import preview
        objs[1].hide_render = True; os.makedirs(RENDERS, exist_ok=True)
        preview.render([objs[0]], os.path.join(RENDERS, name + ".png"), pitch=12, yaw=-25, distance=height * 2.2 + 4, samples=12, size=640)


for n, k in KINDS.items(): build(n, *k)
