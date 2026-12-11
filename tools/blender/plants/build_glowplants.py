"""v0.1.2 (night W1, B4 section 3): the planet's glowing plants. Four species of our own, fungus-like, never Earth plants and never another game's:
  lantern  Lantern caps: a waist-high stalk (and a young one beside it) under a translucent cap with glowing gills beneath, so the light falls down onto the mat.
  bells    Bell clusters: a low clump of arching stems, each hanging a bell lit from inside.
  fronds   Veil fronds: tall curled fronds, like the planet's fungal fronds grown up, their curled tips glowing.
  rims     Pool rims: a flat rosette on wet ground and banks; its leaves' edges glow, so at night they trace the water.
Reason in docs/design/GAME_BIBLE.md (register, glow plants): at night the living planet makes its own light and asks nothing for it; our light falls on dead ground.
They are drawn by the graphics card per patch of ground (Ground/GroundPass.cs, shaders/ground_plants.vert): no material textures, the shader colours them from the look
(by day a dull lilac-grey fungus; at night the glow mask lights in look plantGlow, soft blue-lilac).

Vertex colour COLOR_0: r 0 (no snow), g how far up the plant (0 foot .. 1 top; the shader sways by it), b baked cavity (1 open .. 0 enclosed), a the GLOW MASK (0 none .. 1 full).
Three levels of detail: glowplant_<kind>.glb holds LOD0 (near) and LOD1 (middle distance); glowplant_<kind>_far.glb holds the far one as its LOD0 (check_assets allows only
LOD0 and LOD1 in one file). Metres, Z up in Blender, origin on the ground at the foot.

Run: blender -b --factory-startup --python tools/blender/plants/build_glowplants.py -- [--out folder] [--preview]
"""
import math, os, random, sys
from mathutils import Vector
sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))
import common  # noqa: E402

ARGS = common.script_args()
def arg(name, default):
    return ARGS[ARGS.index(name) + 1] if name in ARGS else default
PREVIEW = "--preview" in ARGS
OUT = os.path.abspath(arg("--out", common.MODELS))
RENDERS = arg("--renders", os.path.join(common.PREVIEWS, "glowplants"))
BUDGET = (600, 280, 48)  # LOD0, LOD1, far: thousands stand on screen at once


def col(up, glow, cavity=1.0):
    return (0.0, max(0.0, min(1.0, up)), max(0.0, min(1.0, cavity)), max(0.0, min(1.0, glow)))


def revolve(b, mat, centre, profile, sides, height_of, glow_of, cavity_of=lambda t: 1.0, flip=False, axis=None):
    """A surface of revolution round `axis` (default up) through `centre`: profile is [(radius, along), ...] from one end to the other. Normals from the profile's slope.
    height_of(z) gives colour g, glow_of(t) the mask (t: 0..1 along the profile), cavity_of(t) the cavity."""
    axis = (axis or Vector((0, 0, 1))).normalized(); ref = Vector((1, 0, 0)) if abs(axis.x) < 0.9 else Vector((0, 1, 0))
    e1 = axis.cross(ref).normalized(); e2 = axis.cross(e1).normalized(); rings = []; n = len(profile)
    for i, (r, h) in enumerate(profile):
        a, b_ = profile[max(i - 1, 0)], profile[min(i + 1, n - 1)]; dr, dh = b_[0] - a[0], b_[1] - a[1]; t = i / max(n - 1, 1); ring = []
        for s in range(sides + 1):
            ang = math.tau * s / sides; d = e1 * math.cos(ang) + e2 * math.sin(ang); co = centre + d * r + axis * h
            nrm = (d * dh - axis * dr).normalized() if (dr or dh) else axis
            if flip: nrm = -nrm
            ring.append(b.vertex(co, nrm, (s / sides, t), col(height_of(co.z), glow_of(t), cavity_of(t))))
        rings.append(ring)
    for i in range(n - 1):
        for s in range(sides):
            q = [rings[i][s], rings[i][s + 1], rings[i + 1][s + 1], rings[i + 1][s]]
            b.face(q[::-1] if flip else q, mat)
    return rings


def stalk(b, mat, pts, radii, sides, top, glow=0.0):
    common.tube(b, pts, radii, mat, sides, uv_scale=1.0, colour_fn=lambda co, d, t: col(co.z / top, glow, 0.55 + 0.45 * min(1.0, co.z / 0.25)), cap_end=False)


def curve(a, b, lift, steps, bend=Vector((0, 0, 0))):
    """Points from a to b bowing up by `lift` and sideways by `bend` in the middle."""
    return [a.lerp(b, i / steps) + Vector((0, 0, lift * math.sin(math.pi * i / steps))) + bend * math.sin(math.pi * i / steps) for i in range(steps + 1)]


# ---- Lantern caps

def lantern(level, rng):
    b = common.MeshBuilder(); mat = common.material("leather.glowplant", (0.42, 0.38, 0.48, 1), roughness=0.7)
    sides = (9, 6, 4)[level]; steps = (7, 4, 2)[level]
    for k, (height, cap, lean) in enumerate(((1.05, 0.34, 0.06), (0.58, 0.2, -0.09))):
        if level == 2 and k == 1: break
        a = rng.uniform(0, math.tau); way = Vector((math.cos(a), math.sin(a), 0)) * lean
        pts = [Vector((0.18 * k, 0.05 * k, 0)) + way * (i / steps) ** 2 * height + Vector((0, 0, height * i / steps)) for i in range(steps + 1)]
        stalk(b, mat, pts, [0.045 - 0.018 * (i / steps) for i in range(steps + 1)], max(3, sides - 3), 1.2)
        top = pts[-1]
        # The cap: a low translucent dome with a turned-down rim. Its top barely glows; the rim more.
        prof = [(0.0, cap * 0.38), (cap * 0.45, cap * 0.33), (cap * 0.8, cap * 0.2), (cap, 0.0), (cap * 0.94, -cap * 0.12)] if level < 2 else [(0.0, cap * 0.35), (cap, 0.0)]
        revolve(b, mat, top, prof, sides, lambda z: z / 1.2, lambda t: 0.12 + 0.5 * t * t)
        # The gills under it: a ribbed cone from the rim up to the stalk, glowing whole (the light falls down from them).
        if level < 2:
            gsides = sides * 2; prof = [(cap * 0.92, -cap * 0.1), (cap * 0.55, cap * 0.02), (0.05, cap * 0.1)]
            rings = revolve(b, mat, top, prof, gsides, lambda z: z / 1.2, lambda t: 1.0, lambda t: 0.6 + 0.4 * t, flip=True)
            if level == 0:  # ribs: every other spoke drops a little lower
                for s in range(0, gsides, 2):
                    for ring_i in range(1, len(prof)):
                        i = rings[ring_i][s]; v = Vector(b.verts[i]); b.verts[i] = tuple(v - Vector((0, 0, cap * 0.04)))
    return b


# ---- Bell clusters

def bells(level, rng):
    b = common.MeshBuilder(); mat = common.material("leather.glowplant", (0.42, 0.38, 0.48, 1), roughness=0.75)
    count = (5, 4, 2)[level]; sides = (6, 5, 3)[level]; steps = (5, 3, 2)[level]
    for k in range(count):
        a = k / count * math.tau + rng.uniform(-0.3, 0.3); reach = rng.uniform(0.2, 0.36); high = rng.uniform(0.28, 0.46)
        out = Vector((math.cos(a), math.sin(a), 0)); tip = out * reach + Vector((0, 0, high * 0.82))
        pts = [out * reach * (i / steps) ** 0.8 + Vector((0, 0, high * math.sin(min(1.0, i / steps * 1.25) * math.pi / 2) - high * 0.18 * max(0.0, i / steps - 0.8) * 5)) for i in range(steps + 1)]
        pts[-1] = tip
        stalk(b, mat, pts, [0.018 - 0.008 * (i / steps) for i in range(steps + 1)], 3, 0.5)
        # The bell hangs from the stem's end, open downward; lit from inside (mask full inside the mouth, faint on its shoulder).
        size = rng.uniform(0.055, 0.085)
        prof = [(0.008, 0.0), (size * 0.55, -size * 0.35), (size * 0.85, -size * 1.1), (size, -size * 1.5)] if level < 2 else [(0.01, 0.0), (size, -size * 1.4)]
        revolve(b, mat, tip, prof, sides, lambda z: z / 0.5, lambda t: 0.25 + 0.55 * t)
        if level < 2:  # its lit inside
            inner = [(size * 0.9, -size * 1.45), (size * 0.5, -size * 0.6), (0.004, -size * 0.1)]
            revolve(b, mat, tip, inner, sides, lambda z: z / 0.5, lambda t: 1.0, lambda t: 0.5, flip=True)
    # A low mat of young caps at the foot.
    if level == 0:
        for k in range(3):
            a = rng.uniform(0, math.tau); r = rng.uniform(0.03, 0.15); c = Vector((math.cos(a) * r, math.sin(a) * r, 0.0)); s = rng.uniform(0.025, 0.045)
            revolve(b, mat, c, [(0.0, s * 0.9), (s, s * 0.35), (s * 0.8, 0.0)], 6, lambda z: z / 0.5, lambda t: 0.35 * t, lambda t: 0.7)
    return b


# ---- Veil fronds

def fronds(level, rng):
    b = common.MeshBuilder(); mat = common.material("leather.glowplant", (0.42, 0.38, 0.48, 1), roughness=0.8)
    count = (7, 5, 3)[level]; stem, tip = ((6, 9), (3, 5), (1, 2))[level]; steps = stem + tip   # v0.3.7 (F36): most segments in the curl, so it curls round, not in square hooks
    ts = [0.72 * (i / stem) for i in range(stem)] + [0.72 + 0.28 * (i / tip) for i in range(tip + 1)]
    for k in range(count):
        a = k / count * math.tau + rng.uniform(-0.35, 0.35); out = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-out.y, out.x, 0))
        tall = rng.uniform(0.8, 1.35); lean = rng.uniform(0.2, 0.42); width = rng.uniform(0.07, 0.1); curl = rng.uniform(1.2, 1.9)
        pts = []; ups = []
        for i in range(steps + 1):
            t = ts[i]
            if t < 0.72: p = out * lean * tall * (t / 0.72) ** 1.6 + Vector((0, 0, tall * t / 0.72 * 0.9))
            else:  # the tip curls out, over and down, tighter as it goes: a loose fiddlehead
                u = (t - 0.72) / 0.28; ang = u * curl * math.pi; r = tall * 0.12 * (1 - 0.5 * u)
                p = out * (lean * tall + r * (1 - math.cos(ang))) + Vector((0, 0, tall * 0.9 + r * math.sin(ang)))
            pts.append(p); ups.append(t)
        rows = []
        for i, p in enumerate(pts):
            t = ups[i]; w = width * (1 - 0.75 * t) * (0.4 + 0.6 * min(1.0, t * 6)); glow = max(0.0, min(1.0, (t - 0.62) / 0.3)) ** 1.5
            tangent = (pts[min(i + 1, steps)] - pts[max(i - 1, 0)]).normalized(); nrm = side.cross(tangent).normalized()
            row = []
            for e in (-1, 0, 1) if level == 0 else (-1, 1):
                co = p + side * (w * e) + nrm * (0.015 * (1 - abs(e)) if level == 0 else 0)  # a raised midrib
                edge_glow = glow if e == 0 else min(1.0, glow * 1.1 + 0.15 * t)
                row.append(b.vertex(co, nrm, ((e + 1) / 2, t), col(co.z / 1.4, edge_glow, 0.65 + 0.35 * t)))
            rows.append(row)
        for i in range(steps):
            for j in range(len(rows[i]) - 1):
                b.face([rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j]], mat)
    return b


# ---- Pool rims

def rims(level, rng):
    b = common.MeshBuilder(); mat = common.material("leather.glowplant", (0.42, 0.38, 0.48, 1), roughness=0.55)
    count = (9, 7, 5)[level]; along = (5, 3, 2)[level]; across = (2, 1, 1)[level]
    for k in range(count):
        a = k / count * math.tau + rng.uniform(-0.15, 0.15); out = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-out.y, out.x, 0))
        length = rng.uniform(0.32, 0.52); width = rng.uniform(0.09, 0.14); rise = rng.uniform(0.03, 0.08)
        grid = []
        for i in range(along + 1):
            t = i / along; half = width * math.sin(math.pi * min(0.98, 0.15 + 0.85 * t)) * (1 - 0.3 * t)
            row = []
            for j in range(-across, across + 1):
                s = j / across; co = out * (0.03 + length * t) + side * (half * s) + Vector((0, 0, 0.01 + rise * math.sin(math.pi * t) + 0.025 * abs(s)))  # cupped, its edge curled up
                edge = max(abs(s), t ** 3); glow = max(0.0, min(1.0, (edge - 0.65) / 0.3))
                nrm = Vector((0, 0, 1)) - side * (0.25 * s)
                row.append(b.vertex(co, nrm, ((s + 1) / 2, t), col(0.1 + 0.3 * t, glow, 0.8)))
            grid.append(row)
        for i in range(along):
            for j in range(2 * across):
                b.face([grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]], mat)
    # A small heart in the middle.
    if level < 2: revolve(b, mat, Vector((0, 0, 0)), [(0.0, 0.06), (0.04, 0.04), (0.06, 0.0)], 6, lambda z: 0.3, lambda t: 0.5 * t, lambda t: 0.6)
    return b


KINDS = {"lantern": (lantern, 17), "bells": (bells, 29), "fronds": (fronds, 41), "rims": (rims, 53)}


def build(name, make, seed):
    common.reset_scene(); levels = [make(level, random.Random(seed)) for level in range(3)]
    print(f"glowplant_{name} triangles", [b.triangle_count() for b in levels])
    for level, b in enumerate(levels):
        if b.triangle_count() > BUDGET[level]: raise ValueError(f"glowplant_{name} level {level}: {b.triangle_count()} triangles, budget {BUDGET[level]}")
    near = [levels[0].build("LOD0"), levels[1].build("LOD1")]
    common.export_glb(near, os.path.join(OUT, f"glowplant_{name}.glb"), BUDGET[0], BUDGET[1])
    if PREVIEW:
        import preview
        near[1].hide_render = True; os.makedirs(RENDERS, exist_ok=True)
        preview.render([near[0]], os.path.join(RENDERS, f"glowplant_{name}.png"), pitch=14, yaw=-30, distance=3.2, samples=12, size=480)
    import bpy
    for o in near: bpy.data.objects.remove(o, do_unlink=True)
    far = levels[2].build("LOD0")
    common.export_glb([far], os.path.join(OUT, f"glowplant_{name}_far.glb"), BUDGET[2])


for n, (make, seed) in KINDS.items(): build(n, make, seed)
