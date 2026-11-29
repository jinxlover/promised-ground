"""Obstacles, poles, debris and snow clumps for the look test.

Run: blender -b --factory-startup --python tools/blender/build_obstacles.py [-- --preview] [-- --only NAME]
Writes assets/models/{tank_trap, wire_coil, power_pole, debris_*, snow_clump_*}.glb (each <= 3000 triangles).
The power pole's insulator tops (where LookTestScene hangs the wires) are at x = +-0.32 / +-0.72 m, z = 7.58 m
(Blender), i.e. game (x, 7.58, 0); keep PowerPoleInsulators in LookTestScene.cs in step.
"""
import math
import os
import random
import sys

import bmesh
from mathutils import Matrix, Vector, noise

sys.path.insert(0, os.path.dirname(__file__))
import common  # noqa: E402

ARGS = common.script_args()
PREVIEW = "--preview" in ARGS
ONLY = ARGS[ARGS.index("--only") + 1] if "--only" in ARGS else None
SMALL = 3000
METAL_TILE = 0.5
PLANK_TILE = 2.0
PLANK_ROWS = 14


def angle_beam(builder, mat, length, leg=0.1, thick=0.009, matrix=Matrix.Identity(4), seed=0):
    """An L-section steel beam along local X, centred on the origin."""
    rng = random.Random(seed)
    for (cy, cz, sy, sz) in ((leg / 2, thick / 2, leg, thick), (thick / 2, leg / 2, thick, leg)):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if abs(e.verts[0].co.x - e.verts[1].co.x) > 0.5],
                                  cuts=5)
        for v in bm.verts:
            x = v.co.x * length
            # A slight bend along the beam, as if knocked by a vehicle.
            bend = 0.012 * math.sin(math.pi * (x / length + 0.5)) * rng.uniform(-1, 1)
            v.co = Vector((x, v.co.y * sy + cy - leg / 2 + bend, v.co.z * sz + cz - leg / 2))
        bmesh.ops.bevel(bm, geom=[e for e in bm.edges], offset=0.0015, segments=1, affect="EDGES")

        def col(co, n):
            return (1.0, max(0.0, 0.25 - co.z) * 2.0, 0.8, 1.0)
        common.bmesh_into(builder, bm, mat, matrix, uv_scale=1.0 / METAL_TILE,
                          colour_fn=lambda co, n: (0.55, max(0.0, 1.0 - co.z / 0.35) * 0.7, 0.8, 1.0))
        bm.free()


def tank_trap():
    """Czech hedgehog: three L-section beams crossed at the centre with a riveted gusset, ~1.4 m tall."""
    common.reset_scene()
    steel = common.material("metal")
    b = common.MeshBuilder()
    length = 2.1
    # Three mutually perpendicular beams crossing at their middles, turned so the hedgehog stands on three ends.
    stand = Vector((1, 1, 1)).normalized().rotation_difference(Vector((0, 0, 1))).to_matrix().to_4x4()
    axes = [Matrix.Identity(4), Matrix.Rotation(math.pi / 2, 4, "Z"), Matrix.Rotation(-math.pi / 2, 4, "Y")]
    for i, axis in enumerate(axes):
        # Each beam is offset by its leg so the three L-sections nest at the joint instead of passing through.
        m = stand @ axis @ Matrix.Rotation(i * math.pi / 2, 4, "X") @ Matrix.Translation((0, 0.012 * i, 0.012 * i))
        angle_beam(b, steel, length, leg=0.12, thick=0.012, matrix=m, seed=i)
    # Gusset plate and bolts at the joint.
    common.box(b, (0, 0, 0), (0.16, 0.16, 0.012), steel, bevel=0.002, uv_scale=1 / METAL_TILE,
               colour=(1, 0, 0.6, 1), matrix=Matrix.Rotation(0.4, 4, "Z") @ Matrix.Rotation(0.3, 4, "X"))
    for k in range(4):
        a = k * math.pi / 2 + 0.4
        common.box(b, (math.cos(a) * 0.05, math.sin(a) * 0.05, 0.01), (0.022, 0.022, 0.02), steel, bevel=0.004,
                   uv_scale=1 / METAL_TILE, colour=(1, 0, 0.6, 1),
                   matrix=Matrix.Rotation(0.4, 4, "Z") @ Matrix.Rotation(0.3, 4, "X"))
    # Lift so the lowest ends just touch the ground (and sink 3 cm into the snow).
    lowest = min(v[2] for v in b.verts)
    b.verts = [(x, y, z - lowest - 0.03) for x, y, z in b.verts]
    return finish("tank_trap", [b.build("LOD0")])


def wire_coil():
    """A 3 m concertina coil of barbed wire (about 0.8 m across) on two angle-iron pickets."""
    common.reset_scene()
    steel = common.material("metal", colour=(0.8, 0.78, 0.76, 1))
    rng = random.Random(5)
    b = common.MeshBuilder()
    length, radius, loops = 3.0, 0.42, 17
    pts = []
    steps = loops * 20
    for i in range(steps + 1):
        t = i / steps
        a = t * loops * math.tau
        # Loops overlap like a stretched concertina; the coil sags a little where it rests on the snow.
        x = t * length + 0.12 * math.sin(a)
        r = radius * (1.0 + 0.04 * math.sin(a * 3.0 + 1.3))
        pts.append(Vector((x, math.cos(a) * r, radius * 0.94 + math.sin(a) * r * 0.92 - 0.05 * math.sin(math.pi * t))))
    radii = [0.0045] * len(pts)

    def col(co, d, t):
        return (0.15, max(0.0, 0.15 - co.z) * 4.0, 0.9, 1.0)
    common.tube(b, pts, radii, steel, 3, uv_scale=1 / METAL_TILE, colour_fn=col, cap_end=False)
    # Barbs: small 4-point stars twisted round the wire every ~13 cm.
    for i in range(4, len(pts) - 4, 9):
        p = pts[i]
        d = (pts[i + 1] - pts[i - 1]).normalized()
        side = d.cross(Vector((0, 0, 1)))
        if side.length < 1e-3:
            side = Vector((0, 1, 0))
        side.normalize()
        up = side.cross(d).normalized()
        for spike in (side + up * 0.4, -side + up * 0.4):
            spike = Matrix.Rotation(rng.uniform(0, math.tau), 3, d) @ spike.normalized()
            common.tube(b, [p - spike * 0.012, p + spike * 0.012], [0.0012, 0.0006], steel, 3, uv_scale=0,
                        colour_fn=col, cap_end=False)
    for x in (0.25, 2.75):
        common.box(b, (x, 0.0, 0.55), (0.035, 0.035, 1.2), steel, bevel=0.003, uv_scale=1 / METAL_TILE,
                   colour=(0.8, 0.4, 0.8, 1), matrix=Matrix.Translation((0, 0, -0.2)))
    return finish("wire_coil", [b.build("LOD0")])


def power_pole():
    """A creosoted timber pole, 8 m above the snow, with a crossarm and four insulators."""
    common.reset_scene()
    wood = common.material("planks", colour=(0.62, 0.58, 0.55, 1))
    steel = common.material("metal")
    porcelain = common.material("snow", colour=(0.85, 0.85, 0.82, 1), roughness=0.35)
    rng = random.Random(9)
    b = common.MeshBuilder()
    pts = [Vector((rng.uniform(-0.02, 0.02), rng.uniform(-0.02, 0.02), z)) for z in (-0.6, 1.5, 3.5, 5.5, 8.0)]
    start = len(b.verts)
    common.tube(b, pts, [0.15, 0.14, 0.13, 0.12, 0.11], wood, 12, uv_scale=1.0,
                colour_fn=lambda co, d, t: (0.5, max(0.0, 1.0 - co.z / 0.8) * 0.8, 0.85, 1.0))
    row = 5
    for i in range(start, len(b.verts)):
        u, v = b.uvs[i]
        b.uvs[i] = (b.verts[i][2] / PLANK_TILE, (row + 0.1 + 0.8 * (u % 1.0)) / PLANK_ROWS)
    # Crossarm (along x, on the -y side of the pole) and its two braces.
    common.box(b, (0, -0.15, 7.4), (1.7, 0.09, 0.11), wood, bevel=0.006, uv_scale=1 / PLANK_TILE,
               colour=(0.9, 0.0, 0.8, 1))
    for s in (-1, 1):
        a = Vector((0.0, -0.13, 6.85))
        c = Vector((0.5 * s, -0.15, 7.35))
        common.tube(b, [a, c], [0.012, 0.012], steel, 5, uv_scale=1 / METAL_TILE,
                    colour_fn=lambda co, d, t: (0.6, 0.0, 0.8, 1.0))
    # Insulators: a steel pin and a ribbed porcelain bell.
    for x in (-0.72, -0.32, 0.32, 0.72):
        common.tube(b, [Vector((x, -0.15, 7.45)), Vector((x, -0.15, 7.5))], [0.008, 0.008], steel, 5, uv_scale=0)
        prof = [(7.5, 0.035), (7.52, 0.03), (7.53, 0.026), (7.55, 0.022), (7.57, 0.016), (7.585, 0.008)]
        common.tube(b, [Vector((x, -0.15, z)) for z, _ in prof], [r for _, r in prof], porcelain, 10, uv_scale=2.0,
                    colour_fn=lambda co, d, t: (0.8, 0.0, 0.9, 1.0))
    # A step bolt or two and a small sign plate.
    for z in (2.6, 3.1, 3.6):
        common.box(b, (0.0, 0.16, z), (0.02, 0.12, 0.02), steel, uv_scale=1 / METAL_TILE, colour=(0.6, 0, 0.8, 1))
    return finish("power_pole", [b.build("LOD0")])


def debris_planks():
    """Three broken boards lying in the snow."""
    common.reset_scene()
    wood = common.material("planks")
    rng = random.Random(31)
    b = common.MeshBuilder()
    for i in range(3):
        length = rng.uniform(0.7, 1.4)
        sub = common.MeshBuilder()
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if abs(e.verts[0].co.x - e.verts[1].co.x) > 0.5], cuts=3)
        row = rng.randrange(PLANK_ROWS)
        for v in bm.verts:
            x = v.co.x
            jag = 0.0
            if x > 0.49:
                jag = rng.uniform(-0.12, 0.0)  # splintered end
            v.co = Vector((x * length + jag, v.co.y * 0.14, v.co.z * 0.025 + 0.0125))
        bm.normal_update()
        for f in bm.faces:
            ids = []
            for v in f.verts:
                vv = (row + 0.1 + 0.8 * (v.co.y / 0.14 + 0.5)) / PLANK_ROWS
                ids.append(sub.vertex(v.co, f.normal, (v.co.x / PLANK_TILE, vv), (0.8, 0.25, 0.8, 1.0)))
            sub.face(ids, wood)
        bm.free()
        m = Matrix.Translation((rng.uniform(-0.4, 0.4), rng.uniform(-0.4, 0.4), 0.025 * i)) @ \
            Matrix.Rotation(rng.uniform(0, math.pi), 4, "Z") @ Matrix.Rotation(rng.uniform(-0.08, 0.08), 4, "X")
        b.append(sub, m)
    return finish("debris_planks", [b.build("LOD0")])


def debris_crate():
    """A wooden ammunition box with rope handles, lid ajar."""
    common.reset_scene()
    wood = common.material("planks", colour=(0.75, 0.8, 0.65, 1))
    burlap = common.material("burlap")
    b = common.MeshBuilder()
    common.box(b, (0, 0, 0.14), (0.7, 0.32, 0.28), wood, bevel=0.01, uv_scale=1 / PLANK_TILE, colour=(0.7, 0.3, 0.8, 1))
    common.box(b, (0, 0.01, 0.0), (0.72, 0.34, 0.03), wood, bevel=0.006, uv_scale=1 / PLANK_TILE,
               colour=(0.9, 0.0, 0.9, 1), matrix=Matrix.Translation((0.03, 0.04, 0.3)) @ Matrix.Rotation(0.12, 4, "Y"))
    for s in (-1, 1):
        common.box(b, (0.36 * s, 0, 0.14), (0.04, 0.34, 0.3), wood, bevel=0.006, uv_scale=1 / PLANK_TILE,
                   colour=(0.7, 0.2, 0.8, 1))
        pts = [Vector((0.39 * s, -0.08, 0.19)), Vector((0.43 * s, -0.04, 0.15)), Vector((0.43 * s, 0.04, 0.15)),
               Vector((0.39 * s, 0.08, 0.19))]
        common.tube(b, pts, [0.01] * 4, burlap, 6, uv_scale=1 / 0.4, colour_fn=lambda co, d, t: (0.5, 0.2, 0.7, 1))
    return finish("debris_crate", [b.build("LOD0")])


def debris_tire():
    """A worn truck tyre lying on its side, half in the snow."""
    common.reset_scene()
    rubber = common.material("metal", colour=(0.12, 0.12, 0.12, 1), roughness=1.0, metallic=0.0)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=False, segments=40, radius1=1, radius2=1, depth=1)
    bm.free()
    b = common.MeshBuilder()
    R, r = 0.3, 0.1
    seg_u, seg_v = 40, 10
    grid = []
    for i in range(seg_u + 1):
        a = i / seg_u * math.tau
        row = []
        for j in range(seg_v + 1):
            c = j / seg_v * math.tau
            tread = 0.008 if (i % 2 == 0 and abs(math.cos(c)) > 0.6) else 0.0
            rr = r + tread
            # Squarer section than a torus, like a tyre.
            sx = math.copysign(abs(math.cos(c)) ** 0.6, math.cos(c))
            sz = math.copysign(abs(math.sin(c)) ** 0.6, math.sin(c))
            p = Vector((math.cos(a) * (R + rr * sx), math.sin(a) * (R + rr * sx), rr * sz * 0.85 + 0.06))
            n = Vector((math.cos(a) * math.cos(c), math.sin(a) * math.cos(c), math.sin(c)))
            row.append(b.vertex(p, n, (i / seg_u * 6, j / seg_v), (0.45, max(0.0, 0.1 - p.z) * 6, 0.8, 1)))
        grid.append(row)
    for i in range(seg_u):
        for j in range(seg_v):
            b.face([grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]], rubber)
    return finish("debris_tire", [b.build("LOD0")])


def debris_log():
    """A broken limb with a splintered end and two side branches."""
    common.reset_scene()
    bark = common.material("bark")
    rng = random.Random(41)
    b = common.MeshBuilder()
    pts = [Vector((x, rng.uniform(-0.03, 0.03), 0.09 + 0.02 * math.sin(x * 2))) for x in (-1.0, -0.5, 0.0, 0.5, 1.0)]

    def col(co, d, t):
        return (0.9, max(0.0, 0.12 - co.z) * 5, 0.8, 1.0)
    common.tube(b, pts, [0.11, 0.1, 0.095, 0.085, 0.08], bark, 12, uv_scale=1 / 0.3, colour_fn=col, cap_end=True)
    for x, a in ((-0.2, 0.7), (0.5, -0.9)):
        p = Vector((x, 0, 0.12))
        d = Vector((math.cos(a) * 0.3, math.sin(a), 0.25)).normalized()
        common.tube(b, [p, p + d * 0.35, p + d * 0.65], [0.04, 0.03, 0.012], bark, 6, uv_scale=1 / 0.3, colour_fn=col)
    return finish("debris_log", [b.build("LOD0")])


def debris_scrap():
    """Twisted sheet-metal fragments (shell or vehicle scrap)."""
    common.reset_scene()
    steel = common.material("metal")
    rng = random.Random(51)
    b = common.MeshBuilder()
    for k in range(4):
        sub = common.MeshBuilder()
        w, h = rng.uniform(0.15, 0.35), rng.uniform(0.1, 0.25)
        n = 5
        grid = []
        for i in range(n + 1):
            row = []
            for j in range(n + 1):
                x, y = (i / n - 0.5) * w, (j / n - 0.5) * h
                z = 0.03 * math.sin(x * 14 + k) + 0.02 * math.cos(y * 18) + 0.015
                row.append(Vector((x + rng.uniform(-0.01, 0.01) * (i in (0, n)), y, z)))
            grid.append(row)
        for i in range(n):
            for j in range(n):
                q = [grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]]
                nrm = (q[1] - q[0]).cross(q[3] - q[0]).normalized()
                for face, nn in ((q, nrm), (list(reversed(q)), -nrm)):
                    ids = [sub.vertex(p + nn * 0.002, nn, (p.x / METAL_TILE, p.y / METAL_TILE), (0.8, 0.2, 0.8, 1)) for p in face]
                    sub.face(ids, steel)
        b.append(sub, Matrix.Translation((rng.uniform(-0.5, 0.5), rng.uniform(-0.5, 0.5), 0)) @
                 Matrix.Rotation(rng.uniform(0, math.tau), 4, "Z"))
    return finish("debris_scrap", [b.build("LOD0")])


def lump(builder, mat, centre, size, seed, flat=0.55, subdiv=3, colour_fn=None, sink=0.3):
    """A noisy, flattened icosphere (snow clump or frozen clod)."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
    off = Vector((seed * 3.1, seed * 1.7, seed * 2.3))
    for v in bm.verts:
        d = v.co.normalized()
        r = 1.0 + 0.28 * noise.noise(d * 1.6 + off) + 0.1 * noise.noise(d * 4.5 + off)
        v.co = Vector((d.x * size[0] * r, d.y * size[1] * r, d.z * size[2] * r))
        v.co.z = max(v.co.z, -size[2] * sink)
    bm.normal_update()
    common.bmesh_into(builder, bm, mat, Matrix.Translation(centre), uv_scale=1.0, colour_fn=colour_fn, smooth=True)
    bm.free()


def debris_clods():
    """Frozen earth clods thrown up by shellfire."""
    common.reset_scene()
    earth = common.material("earth")
    rng = random.Random(61)
    b = common.MeshBuilder()
    for k in range(7):
        s = rng.uniform(0.05, 0.16)
        lump(b, earth, (rng.uniform(-0.6, 0.6), rng.uniform(-0.6, 0.6), s * 0.3), (s, s * rng.uniform(0.7, 1.1), s * 0.7),
             k + 1, subdiv=2, colour_fn=lambda co, n: (0.8, 0.3, 0.6 + 0.4 * max(n.z, 0), 1.0))
    return finish("debris_clods", [b.build("LOD0")])


def snow_clump(name, seed, size):
    """A heap of thrown snow with frozen earth flecks and clods in it."""
    common.reset_scene()
    snow = common.material("snow")
    earth = common.material("earth")
    rng = random.Random(seed)
    b = common.MeshBuilder()

    def snow_col(co, n):
        # Dirt flecks: g picks up the earth texture in mesh.frag where the noise says.
        fleck = noise.noise(Vector(co) * 9.0 + Vector((seed, 0, 0)))
        return (1.0, 0.75 if fleck > 0.35 else (0.25 if fleck > 0.2 else 0.0), 0.75 + 0.25 * max(n.z, 0), 1.0)
    lump(b, snow, (0, 0, 0), (size, size * rng.uniform(0.7, 0.95), size * 0.42), seed, subdiv=4, colour_fn=snow_col,
         sink=0.15)
    for k in range(rng.randint(5, 9)):
        s = size * rng.uniform(0.05, 0.14)
        a = rng.uniform(0, math.tau)
        rr = rng.uniform(0.1, 0.85) * size
        z = size * 0.42 * math.sqrt(max(0.0, 1 - (rr / size) ** 2)) * 0.85
        lump(b, earth, (math.cos(a) * rr, math.sin(a) * rr, z), (s, s * 0.8, s * 0.6), seed * 10 + k, subdiv=1,
             colour_fn=lambda co, n: (0.6, 0.2, 0.7, 1.0))
    return finish(name, [b.build("LOD0")])


def finish(name, objs, budget=SMALL):
    path = os.path.join(common.MODELS, name + ".glb")
    common.export_glb(objs, path, budget)
    common.save_work(name)
    if PREVIEW:
        import preview
        lo = min(v[2] for o in objs for v in o.bound_box)
        hi = max(v[2] for o in objs for v in o.bound_box)
        ext = max(max(v[i] for o in objs for v in o.bound_box) - min(v[i] for o in objs for v in o.bound_box) for i in range(3))
        preview.render(objs, os.path.join(common.PREVIEWS, name + ".png"), pitch=38, yaw=-30, size=700,
                       samples=20, distance=max(ext, 0.4) * 2.2, focus=(0, 0, (lo + hi) / 2 if name != "power_pole" else 6.8))
    return path


BUILDERS = {
    "tank_trap": tank_trap,
    "wire_coil": wire_coil,
    "power_pole": power_pole,
    "debris_planks": debris_planks,
    "debris_crate": debris_crate,
    "debris_tire": debris_tire,
    "debris_log": debris_log,
    "debris_scrap": debris_scrap,
    "debris_clods": debris_clods,
    "snow_clump_a": lambda: snow_clump("snow_clump_a", 71, 0.55),
    "snow_clump_b": lambda: snow_clump("snow_clump_b", 72, 0.9),
    "snow_clump_c": lambda: snow_clump("snow_clump_c", 73, 0.35),
}

if __name__ == "__main__":
    for name, fn in BUILDERS.items():
        if ONLY in (None, name):
            fn()
