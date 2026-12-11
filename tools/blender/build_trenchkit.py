"""Trench revetment kit: plank wall modules with stakes, sandbags and duckboards.

Run: blender -b --factory-startup --python tools/blender/build_trenchkit.py [-- --preview]

Module space (Blender, Z up): X runs along the trench wall from 0 to 1 m, Z up from the trench floor (0) to the
lip (1.7 m nominal; the game stretches it to the real lip), Y = 0 is the earth wall and -Y points into the
trench. In game space (glTF, Y up) that is x along, y up, +z into the trench. TrenchDressing.cs bends the modules
along the trench centreline and leans them with the wall.
Boards are UV-mapped onto single plank rows of weathered_brown_planks (14 boards per 2 m tile).
v0.3.7 (F20): each wall module also gets a LOD1: the same boards (same rows, heights, tilt, sag, cuts and ends, the same texture and
dirt) as plain boxes without bevels, two segments a board, and a six-sided stake. The game switches to it about 3-4 m from the camera
(MeshPass.LodPixels), so it is the trench seen at every normal zoom: kept a real wall of planks, about a sixth of LOD0's triangles.
"""
import math
import os
import random
import sys

import bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(__file__))
import common  # noqa: E402

ARGS = common.script_args()
PREVIEW = "--preview" in ARGS
DEPTH = 1.7
PLANK_ROWS = 14
PLANK_TILE = 2.0  # metres per texture repeat along the boards
BURLAP_TILE = 0.4


def board(builder, mat, x0, x1, z0, height, thickness, y_back, rng, row, tilt=0.0, sag=0.0, splinter_end=None, lod=0):
    """One plank: a bevelled box from x0 to x1 whose front face shows one plank row of the texture. lod 1 (v0.3.7, F20): the same
    board, two segments, no bevel; it draws the same numbers from rng, so both levels of a module match."""
    bm = bmesh.new()
    segs = max(2, int((x1 - x0) / 0.25)) if lod == 0 else 2
    # Build as a grid strip so the board can sag and twist a little.
    verts = []
    for i in range(segs + 1):
        t = i / segs
        x = x0 + (x1 - x0) * t
        dz = -sag * math.sin(math.pi * t) + tilt * (t - 0.5)
        ring = []
        for (y, z) in ((y_back, 0), (y_back - thickness, 0), (y_back - thickness, height), (y_back, height)):
            ring.append(bm.verts.new((x, y, z0 + z + dz)))
        verts.append(ring)
    for i in range(segs):
        for k in range(4):
            a, b = verts[i][k], verts[i][(k + 1) % 4]
            c, d = verts[i + 1][(k + 1) % 4], verts[i + 1][k]
            bm.faces.new((a, d, c, b))
    bm.faces.new(verts[0])
    bm.faces.new(list(reversed(verts[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if splinter_end is not None:
        # Ragged broken end: pull the end ring's corners to uneven lengths.
        end = verts[-1] if splinter_end == 1 else verts[0]
        for v in end:
            v.co.x += (rng.uniform(-0.06, 0.03)) * (1 if splinter_end == 1 else -1)
    if lod == 0:
        bmesh.ops.bevel(bm, geom=[e for e in bm.edges if e.calc_length() > 0.02], offset=0.0035, segments=1,
                        affect="EDGES", profile=0.5)
    bm.normal_update()
    u_off = rng.uniform(0, 1)
    v_lo = (row + 0.08) / PLANK_ROWS
    v_hi = (row + 0.92) / PLANK_ROWS
    for f in bm.faces:
        ids = []
        n = f.normal
        for v in f.verts:
            co = v.co
            u = co.x / PLANK_TILE + u_off
            if abs(n.y) > 0.5:  # front / back: the plank row spans the board height
                vv = v_lo + (v_hi - v_lo) * min(max((co.z - z0) / max(height, 1e-3), 0.0), 1.0)
            else:  # edges: a thin strip of the same row
                vv = v_lo + (v_hi - v_lo) * (0.5 + 0.4 * ((co.y - y_back) / max(thickness, 1e-3) + 0.5) % 1.0)
            dirt = max(0.0, 1.0 - co.z / 0.6) * 0.85
            ids.append(builder.vertex(co, n, (u, vv), (0.25 + 0.75 * max(n.z, 0.0), dirt, 0.85, 1.0)))
        builder.face(ids, mat)
    bm.free()


def stake(builder, mat, x, y, z0, z1, radius, rng, sides=10):
    pts = [Vector((x + rng.uniform(-0.01, 0.01), y, z0 + (z1 - z0) * t)) for t in (0, 0.33, 0.66, 1.0)]
    pts[-1].x += rng.uniform(-0.03, 0.03)
    start = len(builder.verts)
    radii = [radius * (1.0 - 0.1 * t) for t in (0, 0.33, 0.66, 1.0)]

    def col(co, d, t):
        return (0.6, max(0.0, 1.0 - co.z / 0.5) * 0.9, 0.85, 1.0)
    common.tube(builder, pts, radii, mat, sides, uv_scale=1.0, colour_fn=col, cap_end=True)
    # Wood grain along the stake: swap to u = height / tile, v inside one plank row.
    row = rng.randrange(PLANK_ROWS)
    for i in range(start, len(builder.verts)):
        u, v = builder.uvs[i]
        z = builder.verts[i][2]
        builder.uvs[i] = (z / PLANK_TILE, (row + 0.1 + 0.8 * (u % 1.0)) / PLANK_ROWS)


def revet_module(name, seed, broken=False, sagging=False):
    """LOD0 and (v0.3.7, F20) LOD1 of one wall module, each from the same seed, so their boards are the same boards."""
    common.reset_scene()
    wood = common.material("planks")
    return [revet_level(name, wood, seed, broken, sagging, lod) for lod in (0, 1)]


def revet_level(name, wood, seed, broken, sagging, lod):
    rng = random.Random(seed)
    b = common.MeshBuilder()
    z = 0.0
    k = 0
    while z < DEPTH - 0.02:
        h = min(rng.uniform(0.13, 0.16), DEPTH - z)
        thick = rng.uniform(0.022, 0.03)
        row = rng.randrange(PLANK_ROWS)
        tilt = rng.uniform(-0.012, 0.012)
        sag = rng.uniform(0.0, 0.025) if sagging and 0.3 < z < 1.3 else rng.uniform(0.0, 0.006)
        gap = rng.uniform(0.002, 0.008)
        if broken and k in (4, 7):
            cut = rng.uniform(0.3, 0.5)
            board(b, wood, 0.0, cut, z, h, thick, 0.0, rng, row, tilt, 0, splinter_end=1, lod=lod)
            if k == 4:
                board(b, wood, cut + rng.uniform(0.25, 0.4), 1.0, z, h, thick, 0.0, rng, row, tilt, 0, splinter_end=0, lod=lod)
        else:
            board(b, wood, -0.01, 1.01, z, h, thick, 0.0, rng, row, tilt, sag, lod=lod)
        z += h + gap
        k += 1
    # Stake at the module start, in front of the boards, sticking up past the lip.
    stake(b, wood, 0.0, -0.032 - 0.05, -0.05, DEPTH + rng.uniform(0.08, 0.22), 0.05, rng, sides=10 if lod == 0 else 6)
    obj = b.build(f"LOD{lod}")
    print(f"{name} LOD{lod}: {b.triangle_count()} tris")
    return obj


def sandbag(name, seed):
    """A filled burlap sack, about 0.6 x 0.32 x 0.15 m, lying flat, tied at one end."""
    common.reset_scene()
    rng = random.Random(seed)
    burlap = common.material("burlap")
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.subdivide_edges(bm, edges=list(bm.edges), cuts=6, use_grid_fill=True)
    L, W, H = rng.uniform(0.55, 0.62), rng.uniform(0.3, 0.34), rng.uniform(0.13, 0.16)
    for v in bm.verts:
        x, y, zz = v.co.x * 2, v.co.y * 2, v.co.z * 2  # -1..1
        # Rounded pillow: pull the square y-z section most of the way to a circle.
        sq = max(abs(y), abs(zz))
        ln = math.hypot(y, zz)
        if ln > 1e-6:
            f = 1.0 + (sq / ln - 1.0) * 0.75
            y, zz = y * f, zz * f
        pinch = 1.0 - 0.28 * max(0.0, x - 0.7) / 0.3
        bulge = 1.0 - 0.12 * x * x
        zz_out = zz * H / 2 * pinch * bulge
        if zz_out < -H * 0.3:
            zz_out = -H * 0.3 - (zz_out + H * 0.3) * 0.15  # flattened underside
        lump = 0.006 * math.sin(x * 7 + seed) * math.cos(y * 5 + seed * 2)
        v.co = Vector((x * L / 2, y * W / 2 * pinch * bulge, zz_out + H * 0.3 + lump))
    bm.normal_update()
    b = common.MeshBuilder()

    def col(co, n):
        dirt = max(0.0, 1.0 - co.z / 0.08) * 0.7
        return (0.15 + 0.4 * max(n.z, 0.0), dirt, 0.7 + 0.3 * max(n.z, 0.0), 1.0)
    common.bmesh_into(b, bm, burlap, uv_scale=1.0 / BURLAP_TILE, colour_fn=col, smooth=True)
    bm.free()
    # The tie: a short twisted neck at +x.
    neck = [Vector((L / 2 - 0.02, 0, H * 0.32)), Vector((L / 2 + 0.035, 0, H * 0.34)), Vector((L / 2 + 0.06, 0.005, H * 0.33))]
    common.tube(b, neck, [0.03, 0.018, 0.022], burlap, 8, uv_scale=1 / BURLAP_TILE,
                colour_fn=lambda co, d, t: (0.6, 0.3, 0.7, 1.0))
    obj = b.build("LOD0")
    print(f"{name}: {b.triangle_count()} tris")
    return obj


def duckboard(name, seed):
    """A 1 m duckboard section for the trench floor: three slats on two battens (module space x along)."""
    common.reset_scene()
    rng = random.Random(seed)
    wood = common.material("planks")
    b = common.MeshBuilder()
    for i, yy in enumerate((-0.2, 0.0, 0.2)):
        # Slats: box UVs put the plank rows along x on the top face (one row is about a slat wide).
        common.box(b, (0.5, yy, 0.065), (1.01, 0.14, 0.03), wood, bevel=0.004, uv_scale=1 / PLANK_TILE,
                   colour=(0.2, 0.65, 0.8, 1.0), matrix=Matrix.Translation((0, 0, rng.uniform(-0.004, 0.004))))
    for xx in (0.15, 0.85):
        common.box(b, (xx, 0.0, 0.025), (0.06, 0.6, 0.05), wood, bevel=0.004, uv_scale=1 / PLANK_TILE,
                   colour=(0.1, 0.85, 0.6, 1.0))
    obj = b.build("LOD0")
    print(f"{name}: {b.triangle_count()} tris")
    return obj


def export(name, obj, budget=3000):
    objs = obj if isinstance(obj, list) else [obj]  # v0.3.7 (F20): a wall module brings LOD0 and LOD1
    path = os.path.join(common.MODELS, name + ".glb")
    common.export_glb(objs, path, budget)
    common.save_work(name)
    if PREVIEW:
        import preview
        preview.render([objs[0]], os.path.join(common.PREVIEWS, name + ".png"), pitch=35, yaw=-35, size=700, samples=20)


if __name__ == "__main__":
    export("revet_a", revet_module("revet_a", 1))
    export("revet_b", revet_module("revet_b", 2, broken=True))
    export("revet_c", revet_module("revet_c", 3, sagging=True))
    if "--revet-only" not in ARGS:  # v0.3.7 (F20): with it, the wall modules alone; sandbags and duckboards stay as shipped
        for i, s in enumerate((11, 12, 13)):
            export(f"sandbag_{'abc'[i]}", sandbag(f"sandbag_{'abc'[i]}", s))
        export("duckboard", duckboard("duckboard", 21))
