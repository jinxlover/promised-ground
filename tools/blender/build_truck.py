"""The 1944 supply truck (1944 plan, task 6, builder part): a 2.5-ton 6x6 cargo truck with a front winch, built here
from primitives, with intact, damaged and burnt-out states, a declared cargo and separable pieces.

Run: blender -b --factory-startup --python tools/blender/build_truck.py [-- --preview]
Writes assets/models/truck.glb, assets/models/truck.vehicle.json, assets/models/debris_truck_*.glb, flat placeholder
own sets under assets/textures/models/<model>/ (the texturer replaces them), E:\\WinterLine-data\\blender\\truck.blend
and truck_debris.blend; --preview also renders review stills to E:\\WinterLine-data\\review\\1944-truck\\.

Based on a real counterpart for logical sense (user rule 2026-11-30): the GMC CCKW-353 with winch, 1944 open cab
(public figures only: 6.86 x 2.24 m, 2.36 m to the cab top, 2.77 m over the tilt, 4.17 m from the front axle to the
rear bogie centre, 7.50-20 tyres, singles in front and duals on both rear axles, 12 ft cargo body with fixed sides,
drop tailgate and folding troop seats, canvas cab roof with half doors, 40 gal fuel tank, front winch). Nothing
copied: no one's models, drawings, textures or game assets. Our own (small details changed): brush guard and grille
bar pattern, hood louvres, fender crown and lip, cab roof bows, bed post spacing, chains, lights, the spare wheel
carrier, cargo shapes. No markings in the geometry (the texturer paints the white star; no codes or names).

Model space as build_tank.py: Blender Z up, front +X, left +Y, origin on the ground under the middle of the truck.
Nodes under LOD0 (all direct children): Cab (chassis, engine, cab body, fenders, winch, axles and the hubs that stay
when a wheel is lost), Hood, Door_L, Door_R (pivots on their front hinges), Bed, Tailgate (pivot on its bottom
hinge), Bows, Canvas, FuelTank, SteeringWheel, SpareWheel, Wheel_L1..3 / Wheel_R1..3 (1 = front single, 2 and 3 =
rear dual pairs; pivots on the axles), Cargo_Jerrycans / Cargo_AmmoCans / Cargo_AmmoCrates / Cargo_MortarRounds /
Cargo_Rations, state parts <Part>_Damaged / <Part>_Burnt, and empties Seat_Driver, Seat_Passenger, Exit_Driver,
Exit_Passenger, Exit_Rear.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector, noise

sys.path.insert(0, os.path.dirname(__file__))
import common  # noqa: E402
from common import MeshBuilder, box  # noqa: E402
import build_tank as bt  # noqa: E402  (loft, cyl, lathe, place, mirror_profile, game, gbox)

MODEL = "truck"
REVIEW = r"E:\WinterLine-data\review\1944-truck"

# ---------------------------------------------------------------------------------------------- dimensions (metres)
R_TYRE = 0.455            # 7.50-20 tyre
R_FLAT = 0.37             # a flat tyre's height under the axle (damaged state)
R_RIM = 0.29              # the rim flange: what a burnt-out wheel rests on
AXLES = {1: 2.22, 2: -1.39, 3: -2.51}   # front, bogie front, bogie rear; 4.17 m front axle to bogie centre
FRONT_Y = 0.795           # front tyre centre
DUAL_Y = 0.855            # rear dual pair centre (tyres at +-0.12 from it)
DUAL_SPLIT = 0.12
FRAME_Y = 0.43
FLOOR_Z = 1.22
BED_X0, BED_X1 = -3.43, 0.13
BED_HW = 1.12
SIDE_TOP = 1.75
RACK_TOP = 2.06
TILT_HW = 1.155
TILT_LOW = 1.66
TILT_TOP = 2.77
BOW_X = [0.10, -0.78, -1.66, -2.54, -3.38]
POSTS = [0.08, -0.52, -1.12, -1.72, -2.32, -2.92, -3.40]
CAB_BACK = 0.20
CAB_HW = 0.93
CAB_FLOOR = 1.04
BELT_Z = 1.60
WS_BASE = Vector((1.30, 0.0, 1.60))
WS_TILT = -0.12           # windshield leans back
WS_H = 0.57
HOOD_X0, HOOD_X1 = 1.37, 2.59
HOOD_PIVOT = Vector((1.98, 0.0, 1.30))
DOOR_X0, DOOR_X1 = 0.44, 1.10
DOOR_Y = 0.935
STEER_C = Vector((0.70, 0.45, 1.70))
STEER_BASE = Vector((1.02, 0.45, 1.04))
FUEL_C = Vector((0.75, -0.70, 0.55))
SPARE_C = Vector((-0.45, 0.62, 0.58))
TAILGATE_PIVOT = Vector((-3.45, 0.0, 1.20))
HIT = Vector((-0.55, -BED_HW, 1.50))      # where the rocket strikes (right side, front of the bed: the scene's side)
HIT_ZONE = (-1.32, 0.2)                    # board segments are short here so the damaged copy can break them

# ---------------------------------------------------------------------------------------------- materials


def mats(state="intact"):
    """Own sets for the parts the texturer paints; library sets for the hidden underside (frame, axles, springs,
    engine), which tile. The burnt state has its own sets."""
    if state == "burnt":
        body = common.material("own.burnt_body")
        bed = common.material("own.burnt_bed")
        dark = common.material("metal.burnt", (0.05, 0.045, 0.04, 1.0), metallic=0.6)
        return {"body": body, "bed": bed, "canvas": bed, "wheel": body, "cargo": bed, "glass": body,
                "chassis": dark, "metal": dark, "under": dark, "state": "burnt"}
    canvas = common.own_material("canvas", double_sided=True)
    return {
        "body": common.material("own.body"),
        "bed": common.material("own.bed"),
        "canvas": canvas,
        "wheel": common.material("own.wheel"),
        "cargo": common.material("own.cargo"),
        "glass": common.material("own.body"),
        "chassis": common.material("paint.chassis", (0.075, 0.085, 0.045, 1.0), metallic=0.4),
        "metal": common.material("metal.truck", (0.28, 0.27, 0.25, 1.0), metallic=1.0),
        "under": common.material("planks.bed_under", (0.42, 0.36, 0.30, 1.0)),
        "state": state,
    }


# Placeholder albedo per own set (sRGB), so the export passes check_assets until the texturer delivers.
PLACEHOLDER = {"body": (88, 92, 58), "bed": (120, 98, 70), "canvas": (110, 105, 78), "wheel": (34, 34, 33),
               "cargo": (82, 88, 56), "burnt_body": (52, 46, 42), "burnt_bed": (38, 34, 31)}
PREVIEW_COLOUR = {"own.body": (0.20, 0.22, 0.12), "own.bed": (0.36, 0.26, 0.15), "own.canvas": (0.30, 0.29, 0.18),
                  "own.wheel": (0.035, 0.035, 0.035), "own.cargo": (0.24, 0.26, 0.14),
                  "own.burnt_body": (0.07, 0.06, 0.055), "own.burnt_bed": (0.035, 0.03, 0.028),
                  "own.piece": (0.20, 0.22, 0.12), "own.canvas_piece": (0.30, 0.29, 0.18),
                  "paint.chassis": (0.07, 0.08, 0.045), "metal.truck": (0.22, 0.22, 0.21),
                  "planks.bed_under": (0.30, 0.24, 0.17), "metal.burnt": (0.05, 0.045, 0.04)}

# ---------------------------------------------------------------------------------------------- geometry helpers


def tube(b, pts, r, mat, sides=6, cap=False):
    common.tube(b, [Vector(p) for p in pts], [r] * len(pts), mat, sides, cap_end=cap)


def cyl(b, a, c, r, mat, sides=12, caps=True, r2=None):
    sides = max(4, int(round(sides * 0.6)))   # triangle budget: all states share 40k
    bt.cyl(b, Vector(a), Vector(c), r, mat, sides=sides, caps=caps, r2=r2)


def prism(b, pts_xz, y0, y1, mat, bevel=0.004):
    """A flat plate: the polygon pts_xz (x, z) extruded across y0..y1."""
    secs = [[Vector((x, y, z)) for x, z in pts_xz] for y in (y0, y1)]
    bt.loft(b, secs, mat, bevel=bevel)


def box6(b, centre, size, top, bottom, sides):
    """An axis-aligned box whose top, bottom and side faces take different materials (flat normals, metre UVs)."""
    c, h = Vector(centre), Vector(size) / 2
    faces = {
        (0, 0, 1): [(-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1)],
        (0, 0, -1): [(-1, -1, -1), (-1, 1, -1), (1, 1, -1), (1, -1, -1)],
        (1, 0, 0): [(1, -1, -1), (1, 1, -1), (1, 1, 1), (1, -1, 1)],
        (-1, 0, 0): [(-1, -1, -1), (-1, -1, 1), (-1, 1, 1), (-1, 1, -1)],
        (0, 1, 0): [(-1, 1, -1), (-1, 1, 1), (1, 1, 1), (1, 1, -1)],
        (0, -1, 0): [(-1, -1, -1), (1, -1, -1), (1, -1, 1), (-1, -1, 1)],
    }
    for n, quad in faces.items():
        nv = Vector(n)
        mat = top if n[2] > 0 else bottom if n[2] < 0 else sides
        ids = []
        for q in quad:
            p = c + Vector((q[0] * h.x, q[1] * h.y, q[2] * h.z))
            ids.append(b.vertex(p, nv, common.box_uv(p, nv)))
        b.face(ids, mat)


def sheet(b, grid, t, mat, outward):
    """A thin smooth plate from a grid of surface points (rows x cols): the surface, its back offset by t, and flat
    edge strips. `outward(p)` says which side is the outside (normals are flipped to agree with it)."""
    rows, cols = len(grid), len(grid[0])
    P = [[Vector(p) for p in r] for r in grid]

    def raw(i, j):
        a = P[min(i + 1, rows - 1)][j] - P[max(i - 1, 0)][j]
        c = P[i][min(j + 1, cols - 1)] - P[i][max(j - 1, 0)]
        n = a.cross(c)
        return n.normalized() if n.length > 1e-12 else Vector((0, 0, 1))
    N = [[raw(i, j) for j in range(cols)] for i in range(rows)]
    flip = sum(N[i][j].dot(Vector(outward(P[i][j]))) for i in range(rows) for j in range(cols)) < 0
    if flip:
        N = [[-n for n in r] for r in N]
    top = [[b.vertex(P[i][j], N[i][j], common.box_uv(P[i][j], N[i][j])) for j in range(cols)] for i in range(rows)]
    Q = [[P[i][j] - N[i][j] * t for j in range(cols)] for i in range(rows)]
    bot = [[b.vertex(Q[i][j], -N[i][j], common.box_uv(Q[i][j], -N[i][j])) for j in range(cols)] for i in range(rows)]
    for i in range(rows - 1):
        for j in range(cols - 1):
            q = [top[i][j], top[i + 1][j], top[i + 1][j + 1], top[i][j + 1]]
            qb = [bot[i][j], bot[i][j + 1], bot[i + 1][j + 1], bot[i + 1][j]]
            if flip:
                q.reverse()
                qb.reverse()
            b.face(q, mat)
            b.face(qb, mat)
    centre = sum((p for r in P for p in r), Vector()) / (rows * cols)
    edges = []
    for j in range(cols - 1):
        edges.append(((0, j), (0, j + 1)))
        edges.append(((rows - 1, j), (rows - 1, j + 1)))
    for i in range(rows - 1):
        edges.append(((i, 0), (i + 1, 0)))
        edges.append(((i, cols - 1), (i + 1, cols - 1)))
    for (i0, j0), (i1, j1) in edges:
        a, c, qa, qc = P[i0][j0], P[i1][j1], Q[i0][j0], Q[i1][j1]
        mid = (a + c) / 2
        # The outward direction lies in the surface, away from the grid's middle.
        n = ((c - a).cross(N[i0][j0] + N[i1][j1])).normalized()
        if n.dot(mid - centre) < 0:
            n = -n
        ids = [b.vertex(p, n, common.box_uv(p, n)) for p in (a, c, qc, qa)]
        g = (Vector(b.verts[ids[1]]) - Vector(b.verts[ids[0]])).cross(Vector(b.verts[ids[3]]) - Vector(b.verts[ids[0]]))
        b.face(ids if g.dot(n) >= 0 else list(reversed(ids)), mat)


def ring_tube(b, centre, normal, radius, r, mat, segs=16, sides=5):
    """A closed ring (torus-like tube) of `radius` in the plane perpendicular to `normal`."""
    n = Vector(normal).normalized()
    u = n.orthogonal().normalized()
    v = n.cross(u)
    pts = [Vector(centre) + (u * math.cos(2 * math.pi * k / segs) + v * math.sin(2 * math.pi * k / segs)) * radius
           for k in range(segs + 1)]
    common.tube(b, pts, [r] * len(pts), mat, sides, cap_end=False)


def obj_from(b, name, origin):
    """A part object from geometry already built in the part's own frame (pivot at the local origin)."""
    obj = b.build(name)
    obj.location = Vector(origin)
    obj["origin"] = list(origin)
    return obj


def part(b, name, origin):
    return bt.part(b, name, origin)


def instance(src, name, origin):
    """Another node using the same mesh (instanced wheels share texels)."""
    obj = bpy.data.objects.new(name, src.data)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = Vector(origin)
    obj["origin"] = list(origin)
    return obj


def reset_normals(obj, angle=40.0):
    """After an edit: drop custom normals and smooth by angle (flat-built faces stay flat: they share no vertices)."""
    mesh = obj.data
    if mesh.has_custom_normals:
        with bpy.context.temp_override(object=obj, active_object=obj, selected_objects=[obj],
                                       selected_editable_objects=[obj]):
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
    for p in mesh.polygons:
        p.use_smooth = True
    mesh.set_sharp_from_angle(angle=math.radians(angle))


def islands(bm):
    """Faces grouped into touching pieces (faces whose vertices share a position belong together)."""
    parent = {}

    def find(k):
        while parent.setdefault(k, k) != k:
            parent[k] = parent[parent[k]]
            k = parent[k]
        return k
    keys = []
    for f in bm.faces:
        ks = [(round(v.co.x, 4), round(v.co.y, 4), round(v.co.z, 4)) for v in f.verts]
        keys.append(ks)
        r0 = find(ks[0])
        for k in ks[1:]:
            r = find(k)
            if r != r0:
                parent[r] = r0
    groups = {}
    for f, ks in zip(bm.faces, keys):
        groups.setdefault(find(ks[0]), []).append(f)
    return list(groups.values())


def edit_copy(src, name, delete_piece=None, piece=None, delete_face=None, vert=None, mesh_name=None):
    """A state copy of a part that keeps its UVs and colours: pieces (touching groups of faces) can be deleted or moved
    rigidly, faces deleted, vertices moved. All functions take model-space positions."""
    obj = src.copy()
    obj.data = src.data.copy()
    obj.name = name
    obj.data.name = mesh_name or name
    bpy.context.scene.collection.objects.link(obj)
    origin = Vector(src["origin"])
    obj["origin"] = list(origin)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    kill = set()
    if delete_piece or piece:
        for faces in islands(bm):
            verts = {v for f in faces for v in f.verts}
            cos = [v.co + origin for v in verts]
            c = sum(cos, Vector()) / len(cos)
            lo = Vector((min(p.x for p in cos), min(p.y for p in cos), min(p.z for p in cos)))
            hi = Vector((max(p.x for p in cos), max(p.y for p in cos), max(p.z for p in cos)))
            if delete_piece and delete_piece(c, lo, hi):
                kill.update(faces)
                continue
            if piece:
                m = piece(c, lo, hi)
                if m is not None:
                    for v in verts:
                        v.co = m @ (v.co + origin) - origin
    if delete_face:
        for f in bm.faces:
            if f not in kill and delete_face(f.calc_center_median() + origin, f.normal):
                kill.add(f)
    if kill:
        bmesh.ops.delete(bm, geom=list(kill), context="FACES_ONLY")
        loose = [v for v in bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(bm, geom=loose, context="VERTS")
    if vert:
        for v in bm.verts:
            v.co = Vector(vert(v.co + origin)) - origin
    bm.to_mesh(obj.data)
    bm.free()
    reset_normals(obj)
    return obj


def warp(obj, amp, freq=3.0, seed=0.0, keep=None):
    """Buckles a burnt part: every vertex moved by smooth noise (model space), except where keep(p) says not to."""
    origin = Vector(obj["origin"])
    off = Vector((seed * 7.1, seed * 3.3, seed * 5.7))
    for v in obj.data.vertices:
        p = v.co + origin
        if keep and keep(p):
            continue
        v.co += noise.noise_vector(p * freq + off) * amp
    reset_normals(obj)


# ---------------------------------------------------------------------------------------------- vertex colour masks

def clamp(x, a=0.0, b=1.0):
    return max(a, min(b, x))


def colour_body(co, n):
    """Snow on up-facing tops (none on the warm hood), road dirt rising from the ground."""
    snow = 0.3 if (n.z > 0.6 and co.z > 1.5) else (0.12 if n.z > 0.3 else 0.04)
    if HOOD_X0 - 0.05 < co.x < 2.65 and co.z > 1.4 and abs(co.y) < 0.5:
        snow = 0.02
    dirt = clamp((1.25 - co.z) / 0.9) * 0.8
    if n.z > 0.7 and co.z > 1.0:
        dirt *= 0.4
    return (snow, dirt)


def colour_canvas(co, n):
    snow = 0.5 if n.z > 0.5 else 0.06
    dirt = 0.08 + 0.3 * clamp((1.95 - co.z) / 0.3)
    return (snow, dirt)


def colour_wheel(co, n, origin):
    """Dark rubber with a muddy band where it meets the ground, light snow on the up-facing tread; the hub keeps
    cleaner paint (as the carrier's tyres)."""
    d = co - Vector(origin)
    r = math.hypot(d.x, d.z)
    if r < 0.27:
        return (0.12 if n.z > 0.3 else 0.04, 0.25)
    return (0.35 if n.z > 0.45 else 0.06, 0.12 + 0.35 * clamp((0.25 - co.z) / 0.25))


def colour_cargo(co, n):
    return (0.15 if n.z > 0.6 else 0.03, 0.12 + 0.2 * clamp((1.35 - co.z) / 0.15))


def colour_burnt(co, n):
    return (0.0, 0.3 + 0.4 * clamp((0.9 - co.z) / 0.9))


def paint_masks(obj, fn, wheel_origin=None, wear=False, cavity=True):
    origin = Vector(obj["origin"])
    col = obj.data.color_attributes["Col"]
    for v in obj.data.vertices:
        p = v.co + origin
        r, g = fn(p, v.normal, wheel_origin) if wheel_origin is not None else fn(p, v.normal)
        col.data[v.index].color = (r, g, 1.0, 1.0)
    if cavity:
        common.bake_cavity(obj, rays=10, distance=0.5)
    if wear:
        common.edge_wear(obj, origin, seed=len(obj.name))


# ---------------------------------------------------------------------------------------------- wheels

def tyre_profile():
    """7.50-20 tyre written from the -y wall round the tread to the +y wall (lathe turns normals out)."""
    return [[(0.262, -0.085), (0.34, -0.104), (0.41, -0.097), (0.44, -0.078), (R_TYRE, -0.05),
             (R_TYRE, 0.05), (0.44, 0.078), (0.41, 0.097), (0.34, 0.104), (0.262, 0.085)]]


def rim_profile(nuts=True):
    """A disc wheel for the +y side: outer flange into the barrel, the dished disc and the hub boss (outer face),
    the barrel's inside and inner flange, the back of the disc."""
    outer = [(0.282, 0.09), (0.265, 0.097), (0.247, 0.085), (0.238, 0.04), (0.19, 0.046), (0.12, 0.058),
             (0.085, 0.07), (0.0, 0.078)]
    inner = [(0.238, 0.04), (0.243, -0.08), (0.264, -0.096), (0.282, -0.09)]
    back = [(0.0, 0.03), (0.12, 0.034), (0.238, 0.028)]
    return [outer, inner, back]


def add_lugs(b, mat, y_centre, sides_y=1):
    """Chunky cross-country lugs: two staggered rows of angled bars round the tread."""
    count = 12
    for k in range(count):
        a = 2 * math.pi * k / count
        c = Vector(((R_TYRE + 0.004) * math.cos(a), y_centre + (0.012 if k % 2 else -0.012), (R_TYRE + 0.004) * math.sin(a)))
        m = (Matrix.Translation(c) @ Matrix.Rotation(-a + math.pi / 2, 4, "Y")
             @ Matrix.Rotation(0.3 if k % 2 else -0.3, 4, "Z"))
        box(b, (0, 0, 0), (0.09, 0.115, 0.016), mat, matrix=m)


def add_nuts(b, mat, y, side, count=6, radius=0.14):
    for k in range(count):
        a = 2 * math.pi * k / count + 0.3
        p = Vector((radius * math.cos(a), y, radius * math.sin(a)))
        bt.cyl(b, p, p + Vector((0, side * 0.025, 0)), 0.016, mat, sides=6, caps=True)


def wheel_builder(m, kind, side, state="intact"):
    """A wheel in its own frame (axle along y, centre at the origin). kind 'single' (front, spare) or 'dual' (a rear
    pair turning together). side +1: hub faces +y (left of the truck); -1: right. state 'burnt': rims only, with the
    tyres' bead wires and a melted lump where it rests."""
    b = MeshBuilder()
    offs = [0.0] if kind == "single" else [DUAL_SPLIT, -DUAL_SPLIT]   # outer tyre first
    for idx, yo in enumerate(offs):
        outer = idx == 0
        frame = Matrix.Translation((0, side * yo, 0))
        if state != "burnt":
            tyre = tyre_profile()
            bt.lathe(b, tyre, m["wheel"], frame, sides=16)
            if outer:
                add_lugs(b, m["wheel"], side * yo)
        rim = rim_profile()
        if not outer:
            rim = [rim[1], rim[2]]          # the inner wheel of a pair: its face is hidden against the outer one
        if side < 0:
            rim = bt.mirror_profile(rim)
        bt.lathe(b, rim, m["wheel"], frame, sides=12)
        if outer:
            add_nuts(b, m["wheel"], side * (yo + 0.058), side)
        if state == "burnt":
            for yy in ((0.088,) if outer else (-0.088,)):
                ring_tube(b, (0, side * yo + yy, 0), (0, 1, 0), 0.268, 0.007, m["metal"], segs=12, sides=3)
            # Melted rubber pooled under the rim, and charred shreds still caught on the flange.
            box(b, (0, side * yo, -R_RIM + 0.012), (0.42, 0.24, 0.026), m["wheel"], bevel=0.008)
            for k, a in enumerate((0.6, 2.3, 4.1)):
                c = Vector((0.3 * math.cos(a), side * yo + (0.06 if k % 2 else -0.05), 0.3 * math.sin(a)))
                box(b, (0, 0, 0), (0.07, 0.05, 0.03), m["wheel"],
                    matrix=Matrix.Translation(c) @ Matrix.Rotation(-a + math.pi / 2, 4, "Y"))
    return b


def flatten_tyre(src, name, mesh_name):
    """A flat tyre (damaged): the tread under the axle squashed to R_FLAT and bulged out at the walls. Keeps UVs."""
    pair = "dual" in src.data.name
    origin = Vector(src["origin"])

    def vert(p):
        d = p - origin
        r = math.hypot(d.x, d.z)
        if r < 0.27 or d.z > -0.15:
            return p
        f = clamp((-d.z - 0.15) / (R_TYRE - 0.15)) ** 1.5      # 0 at the axle's height, 1 at the ground
        nz = d.z + (R_TYRE - R_FLAT) * f
        centre_y = (DUAL_SPLIT if d.y > 0 else -DUAL_SPLIT) if pair else 0.0
        wy = (d.y - centre_y) * (1 + 0.45 * f)
        return origin + Vector((d.x * (1 + 0.18 * f), centre_y + wy, nz))
    return edit_copy(src, name, vert=vert, mesh_name=mesh_name)


# ---------------------------------------------------------------------------------------------- cab and chassis

def build_cab(m, state="intact"):
    """Chassis, running gear (less the wheels), engine, winch, brush guard, grille, fenders, the open cab with its
    canvas roof and seats. Burnt: the canvas, cushions and glass are gone (seat springs, bare bent roof bows, a few
    shards), the paint is the burnt set."""
    burnt = state == "burnt"
    b = MeshBuilder()
    ch, mt, body = m["chassis"], m["metal"], m["body"]
    # Frame: two rails and crossmembers, rear crossmember with a pintle hook.
    for s in (1, -1):
        box(b, (0.0, s * FRAME_Y, 0.76), (6.62, 0.08, 0.24), ch)
    for x in (3.25, 2.05, 0.95, -0.45, -1.95, -3.27):
        box(b, (x, 0, 0.78), (0.09, 2 * FRAME_Y - 0.08, 0.14), ch)
    box(b, (-3.36, 0, 0.74), (0.1, 0.12, 0.1), mt)
    tube(b, [(-3.40, 0, 0.74), (-3.47, 0, 0.74), (-3.5, 0, 0.69), (-3.46, 0, 0.66)], 0.018, mt, sides=6)
    # Axles: front (driven, with steering knuckles), two rear on a bogie; drums and hub flanges with studs at every
    # wheel (they stay when a wheel is lost: some studs sheared).
    rng = random.Random(5)
    for i, x in AXLES.items():
        half = 0.62 if i == 1 else 0.6
        cyl(b, (x, -half, 0.455), (x, half, 0.455), 0.06, ch, sides=8, caps=False)
        cyl(b, (x - 0.13, 0.08, 0.455), (x + 0.13, 0.08, 0.455), 0.17, ch, sides=12)
        for s in (1, -1):
            if i == 1:
                cyl(b, (x, s * 0.66, 0.36), (x, s * 0.66, 0.56), 0.07, ch, sides=8)
                y0, y1 = 0.60, 0.74
                fl = (0.74, 0.80)
            else:
                y0, y1 = 0.60, 0.77
                fl = (0.77, DUAL_Y - 0.03)
            cyl(b, (x, s * y0, 0.455), (x, s * y1, 0.455), 0.19, mt, sides=14)
            cyl(b, (x, s * fl[0], 0.455), (x, s * fl[1], 0.455), 0.17, mt, sides=14)
            cyl(b, (x, s * fl[1], 0.455), (x, s * (fl[1] + 0.045), 0.455), 0.055, mt, sides=8)
            for k in range(6):
                a = 2 * math.pi * k / 6 + 0.3
                ln = 0.06 if rng.random() > 0.35 else 0.018
                p = Vector((x + 0.14 * math.cos(a), s * fl[1], 0.455 + 0.14 * math.sin(a)))
                cyl(b, p, p + Vector((0, s * ln, 0)), 0.011, mt, sides=5, caps=False)
    # Springs: front leaf packs, rear bogie springs on a trunnion, torque rods.
    for s in (1, -1):
        box(b, (AXLES[1], s * FRAME_Y, 0.58), (1.15, 0.07, 0.07), ch)
        mid = (AXLES[2] + AXLES[3]) / 2
        box(b, (mid, s * 0.53, 0.58), (1.36, 0.08, 0.09), ch)
        cyl(b, (mid, s * 0.45, 0.66), (mid, s * 0.62, 0.66), 0.08, ch, sides=10)
        for x in (AXLES[2], AXLES[3]):
            cyl(b, (x, s * 0.3, 0.42), (mid, s * 0.3, 0.6), 0.025, ch, sides=6, caps=False)
    # Transmission, transfer case, drive shafts.
    box(b, (1.30, 0, 0.80), (0.38, 0.34, 0.32), ch)
    box(b, (0.45, -0.05, 0.62), (0.40, 0.36, 0.28), ch)
    for a, c in (((1.1, 0, 0.75), (0.62, 0, 0.66)), ((0.62, 0.05, 0.6), (AXLES[1] - 0.14, 0.08, 0.46)),
                 ((0.26, 0, 0.6), (AXLES[2] + 0.14, 0.08, 0.46)), ((AXLES[2] - 0.14, 0.08, 0.46), (AXLES[3] + 0.14, 0.08, 0.46))):
        cyl(b, a, c, 0.035, ch, sides=6, caps=False)
    # Engine (seen when the hood is gone), radiator core, fan.
    box(b, (1.95, 0, 1.02), (0.85, 0.42, 0.5), ch)
    box(b, (1.95, 0, 1.33), (0.80, 0.34, 0.12), ch)
    box(b, (1.95, 0, 1.43), (0.72, 0.2, 0.08), mt, bevel=0.015)
    box(b, (1.95, 0, 0.73), (0.62, 0.36, 0.1), ch)
    cyl(b, (1.58, 0.24, 1.28), (1.58, 0.24, 1.50), 0.12, ch, sides=14)
    tube(b, [(1.6, -0.24, 1.15), (2.3, -0.24, 1.15), (2.38, -0.3, 1.0), (2.38, -0.32, 0.7)], 0.04, mt, sides=6)
    cyl(b, (2.20, 0.3, 1.0), (2.45, 0.3, 1.0), 0.07, ch, sides=10)
    box(b, (2.52, 0, 1.22), (0.08, 0.78, 0.64), mt)
    cyl(b, (2.41, 0, 1.18), (2.44, 0, 1.18), 0.22, mt, sides=12)
    # Bumper, winch, tow shackles, the winch drive shaft.
    box(b, (3.365, 0, 0.67), (0.13, 2.0, 0.2), body, bevel=0.012)
    for s in (1, -1):
        tube(b, [(3.43, s * 0.58, 0.72), (3.50, s * 0.58, 0.72), (3.53, s * 0.58, 0.67), (3.50, s * 0.58, 0.62),
                 (3.43, s * 0.58, 0.62)], 0.018, mt, sides=6)
        box(b, (3.08, s * 0.37, 0.72), (0.34, 0.03, 0.30), body)
        cyl(b, (3.08, s * 0.33, 0.70), (3.08, s * 0.35, 0.70), 0.16, body, sides=14)
    cyl(b, (3.08, -0.33, 0.70), (3.08, 0.33, 0.70), 0.10, mt, sides=12)
    box(b, (3.08, -0.47, 0.72), (0.22, 0.14, 0.22), body, bevel=0.01)
    tube(b, [(3.08, 0.05, 0.80), (3.25, 0.05, 0.80), (3.32, 0.05, 0.78), (3.36, 0.05, 0.80)], 0.012, mt, sides=5)
    cyl(b, (2.98, 0, 0.62), (2.48, 0, 0.75), 0.025, ch, sides=6, caps=False)
    # Brush guard: a frame of round bars over the grille with wings round the headlights.
    for s in (1, -1):
        tube(b, [(3.30, s * 0.36, 0.77), (3.0, s * 0.36, 0.92), (2.93, s * 0.36, 1.2), (2.92, s * 0.36, 1.52)], 0.02, body, 5)
        tube(b, [(2.92, s * 0.36, 1.42), (2.88, s * 0.6, 1.41), (2.78, s * 0.8, 1.3), (2.72, s * 0.84, 1.05)], 0.018, body, 5)
        tube(b, [(2.96, s * 0.36, 1.04), (2.86, s * 0.62, 1.05), (2.80, s * 0.70, 1.02)], 0.018, body, 5)
    tube(b, [(2.92, 0.37, 1.52), (2.92, -0.37, 1.52)], 0.02, body, 7)
    tube(b, [(2.95, 0.37, 1.15), (2.95, -0.37, 1.15)], 0.018, body, 7)
    for y in (-0.12, 0.12):
        tube(b, [(2.95, y, 1.15), (2.92, y, 1.52)], 0.014, body, 6)
    # Grille: frame and vertical bars in front of the radiator.
    box(b, (2.61, 0, 1.555), (0.05, 0.86, 0.04), body)
    box(b, (2.61, 0, 0.90), (0.05, 0.86, 0.04), body)
    for s in (1, -1):
        box(b, (2.61, s * 0.415, 1.23), (0.05, 0.03, 0.69), body)
    for k in range(9):
        y = -0.36 + 0.09 * k
        box(b, (2.615, y, 1.23), (0.03, 0.018, 0.62), body)
    # Headlights on brackets, blackout markers on the fenders.
    for s in (1, -1):
        cyl(b, (2.64, s * 0.64, 1.20), (2.77, s * 0.64, 1.20), 0.10, body, sides=14)
        cyl(b, (2.77, s * 0.64, 1.20), (2.785, s * 0.64, 1.20), 0.085, m["glass"], sides=14)
        box(b, (2.66, s * 0.64, 1.08), (0.05, 0.04, 0.12), body)
        box(b, (2.60, s * 0.88, 1.10), (0.07, 0.07, 0.05), body, bevel=0.008)
    # Front fenders (crowned, with a turned-down lip), splash aprons, running boards.
    path = [(2.93, 0.84), (2.90, 0.92), (2.82, 0.99), (2.70, 1.04), (2.55, 1.065), (2.25, 1.07), (1.95, 1.065),
            (1.78, 1.04), (1.62, 0.97), (1.48, 0.88), (1.38, 0.81), (1.30, 0.785)]
    cross = [(0.47, 0.0), (0.75, 0.0), (0.93, -0.01), (0.99, -0.035), (1.0, -0.09)]
    for s in (1, -1):
        grid = [[(x, s * y, z + dz) for y, dz in cross] for x, z in path]
        sheet(b, grid, 0.012, body, lambda p: (0, 0, 1))
        box(b, (1.99, s * 0.462, 0.975), (1.18, 0.012, 0.19), body)
        box(b, (0.74, s * 0.76, 0.755), (1.06, 0.52, 0.03), body)
        for x in (0.35, 1.1):
            box(b, (x, s * 0.6, 0.82), (0.05, 0.25, 0.1), ch)
    # Battery and tool box under the left step; muffler and tail pipe under the right side.
    box(b, (0.55, 0.72, 0.60), (0.45, 0.30, 0.26), body, bevel=0.01)
    cyl(b, (-0.15, -0.62, 0.62), (0.30, -0.62, 0.62), 0.09, ch, sides=10)
    cyl(b, (-0.15, -0.62, 0.62), (-0.35, -0.76, 0.50), 0.03, ch, sides=6)
    # Spare wheel carrier: two arms off the left rail and the hub stud the spare is clamped on.
    for x in (-0.75, -0.15):
        box(b, (x, 0.50, 0.86), (0.06, 0.08, 0.05), ch)
    box(b, (-0.45, 0.50, 0.86), (0.66, 0.05, 0.05), ch)
    box(b, (-0.45, 0.50, 0.72), (0.06, 0.05, 0.28), ch)
    cyl(b, (-0.45, 0.47, SPARE_C.z), (-0.45, SPARE_C.y + 0.06, SPARE_C.z), 0.03, mt, sides=8)
    # Cab: cowl, floor, rear quarters, back wall, sills, dashboard, door hinges.
    box(b, (1.25, 0, 1.31), (0.22, 2 * CAB_HW, 0.58), body, bevel=0.03)
    box(b, (0.67, 0, CAB_FLOOR - 0.015), (0.94, 1.86, 0.03), body)
    for s in (1, -1):
        box(b, (0.32, s * 0.915, 1.32), (0.24, 0.03, 0.56), body)
        box(b, (0.77, s * 0.915, 1.03), (0.66, 0.03, 0.04), body)
        for z in (1.18, 1.48):
            cyl(b, (1.125, s * 0.945, z - 0.04), (1.125, s * 0.945, z + 0.04), 0.015, mt, sides=6)
    box(b, (CAB_BACK - 0.01, 0, 1.33), (0.03, 1.86, 0.62), body)
    box(b, (1.12, 0, 1.47), (0.04, 1.76, 0.2), body)
    for k in range(3):
        cyl(b, (1.10, 0.62 - 0.12 * k, 1.49), (1.095, 0.62 - 0.12 * k, 1.49), 0.04, m["glass"], sides=10)
    # Seats: the box, cushions and backrests (burnt: the frames and springs).
    box(b, (0.55, 0, 1.17), (0.6, 1.80, 0.26), body)
    for s in (1, -1):
        seat_y = s * 0.47
        if not burnt:
            box(b, (0.56, seat_y, 1.36), (0.58, 0.78, 0.12), m["canvas"], bevel=0.03)
            box(b, (0.30, seat_y, 1.63), (0.10, 0.78, 0.40), m["canvas"], bevel=0.03,
                matrix=bt.place(0, 0, 0, pitch=0.0) @ Matrix.Identity(4))
        else:
            for k in range(3):
                x = 0.38 + 0.16 * k
                pts = [(x, seat_y - 0.36 + 0.09 * j, 1.33 + (0.015 if j % 2 else -0.015)) for j in range(9)]
                tube(b, pts, 0.005, mt, sides=3)
            for k in range(2):
                z = 1.52 + 0.16 * k
                pts = [(0.31 + (0.012 if j % 2 else -0.012), seat_y - 0.36 + 0.09 * j, z) for j in range(9)]
                tube(b, pts, 0.005, mt, sides=3)
            tube(b, [(0.27, seat_y - 0.38, 1.31), (0.84, seat_y - 0.38, 1.31), (0.84, seat_y + 0.38, 1.31),
                     (0.27, seat_y + 0.38, 1.31), (0.27, seat_y - 0.38, 1.31)], 0.01, mt, sides=4)
            tube(b, [(0.30, seat_y - 0.38, 1.42), (0.30, seat_y - 0.38, 1.80), (0.30, seat_y + 0.38, 1.80),
                     (0.30, seat_y + 0.38, 1.42)], 0.01, mt, sides=4)
    # Steering column, gear and brake levers.
    d = (STEER_C - STEER_BASE).normalized()
    cyl(b, STEER_BASE, STEER_C - d * 0.06, 0.025, ch, sides=8)
    for (bx, by, tx, ty, tz) in ((0.95, 0.12, 0.84, 0.10, 1.56), (0.93, 0.02, 0.86, 0.0, 1.45), (0.95, 0.24, 0.88, 0.26, 1.50)):
        cyl(b, (bx, by, CAB_FLOOR), (tx, ty, tz), 0.011, mt, sides=5, caps=False)
        cyl(b, (tx, ty, tz), (tx, ty, tz + 0.035), 0.022, ch, sides=6)
    # Windshield: frame, centre post, two panes (burnt: shards along the frame), wipers; mirror on the left.
    W = Matrix.Translation(WS_BASE) @ Matrix.Rotation(WS_TILT, 4, "Y")
    box(b, (0, 0, 0.02), (0.045, 1.84, 0.04), body, matrix=W)
    box(b, (0, 0, WS_H - 0.02), (0.045, 1.84, 0.04), body, matrix=W)
    box(b, (0, 0, WS_H / 2), (0.04, 0.05, WS_H), body, matrix=W)
    for s in (1, -1):
        box(b, (0, s * 0.90, WS_H / 2), (0.045, 0.04, WS_H), body, matrix=W)
        box(b, (0.03, s * 0.45, WS_H - 0.06), (0.012, 0.36, 0.012), mt, matrix=W)
        if not burnt:
            box(b, (0, s * 0.45, WS_H / 2), (0.008, 0.82, WS_H - 0.08), m["glass"], matrix=W)
        else:
            for k in range(3):
                y0 = s * (0.08 + 0.27 * k)
                tri = [W @ Vector((0, y0, 0.04)), W @ Vector((0, y0 + s * 0.12, 0.04)),
                       W @ Vector((0, y0 + s * 0.05, 0.04 + 0.08 + 0.04 * k))]
                n = Vector((1, 0, 0))
                ids = [b.vertex(p, n, common.box_uv(p, n)) for p in tri]
                b.face(ids if s > 0 else list(reversed(ids)), m["glass"])
    tube(b, [(1.27, 0.92, 1.95), (1.24, 1.06, 2.0)], 0.01, mt, sides=5)
    box(b, (1.24, 1.08, 2.02), (0.02, 0.12, 0.16), body, bevel=0.005)
    # Roof bows and side rails (canvas roof and rear curtain unless burnt; burnt bows sag).
    sag = 0.12 if burnt else 0.0
    top_front = W @ Vector((0, 0, WS_H))
    for s in (1, -1):
        tube(b, [(top_front.x, s * 0.93, top_front.z), ((top_front.x + CAB_BACK) / 2, s * 0.935, 2.27 - sag * 0.6),
                 (CAB_BACK, s * 0.93, 2.28 - sag * 0.3)], 0.014, mt, sides=5)
    tube(b, [(CAB_BACK, 0.93, 1.64), (CAB_BACK, 0.93, 2.26), (CAB_BACK, 0.85, 2.33 - sag * 0.3),
             (CAB_BACK, 0.0, 2.34 - sag), (CAB_BACK, -0.85, 2.33 - sag * 0.3), (CAB_BACK, -0.93, 2.26),
             (CAB_BACK, -0.93, 1.64)], 0.016, mt, sides=6)
    tube(b, [(0.72, 0.935, 2.20 - sag * 0.5), (0.72, 0.9, 2.28 - sag), (0.72, 0.0, 2.30 - sag * 1.6),
             (0.72, -0.9, 2.28 - sag), (0.72, -0.935, 2.20 - sag * 0.5)], 0.014, mt, sides=5)
    if not burnt:
        xs = [top_front.x + 0.02, 1.0, 0.72, 0.45, CAB_BACK - 0.01]
        ys = [0.98, 0.95, 0.6, 0.0, -0.6, -0.95, -0.98]
        roof = []
        for x in xs:
            t = (top_front.x - x) / (top_front.x - CAB_BACK)
            zc = top_front.z + 0.03 + (2.355 - top_front.z - 0.03) * t
            bay = abs(math.sin(math.pi * ((x - 0.72) / (top_front.x - 0.72) if x > 0.72 else (0.72 - x) / (0.72 - CAB_BACK))))
            row = []
            for y in ys:
                z = zc - 0.02 * bay * (1 - (y / 0.95) ** 2)
                if abs(y) > 0.96:
                    z -= 0.08
                row.append(Vector((x, y, z)))
            roof.append(row)
        canvas_grid(b, roof, m["canvas"], lambda p: (0, 0, 1))
        curtain = [[Vector((CAB_BACK - 0.02 - 0.015 * math.sin(math.pi * (z - 1.62) / 0.73) * (1 - (y / 0.93) ** 2), y, z))
                    for y in (0.95, 0.6, 0.0, -0.6, -0.95)] for z in (1.62, 1.86, 2.1, 2.35)]
        canvas_grid(b, curtain, m["canvas"], lambda p: (-1, 0, 0))
    return b


def canvas_grid(b, grid, mat, outward, keep=None):
    """A single-surface canvas (the material is double sided) with smooth normals; keep(i, j, centre) can drop faces."""
    rows, cols = len(grid), len(grid[0])
    P = [[Vector(p) for p in r] for r in grid]

    def nrm(i, j):
        a = P[min(i + 1, rows - 1)][j] - P[max(i - 1, 0)][j]
        c = P[i][min(j + 1, cols - 1)] - P[i][max(j - 1, 0)]
        n = a.cross(c)
        return n.normalized() if n.length > 1e-12 else Vector((0, 0, 1))
    N = [[nrm(i, j) for j in range(cols)] for i in range(rows)]
    flip = sum(N[i][j].dot(Vector(outward(P[i][j]))) for i in range(rows) for j in range(cols)) < 0
    if flip:
        N = [[-n for n in r] for r in N]
    ids = {}

    def vid(i, j):
        if (i, j) not in ids:
            ids[(i, j)] = b.vertex(P[i][j], N[i][j], common.box_uv(P[i][j], N[i][j]))
        return ids[(i, j)]
    for i in range(rows - 1):
        for j in range(cols - 1):
            c = (P[i][j] + P[i + 1][j + 1]) / 2
            if keep and not keep(i, j, c):
                continue
            q = [vid(i, j), vid(i + 1, j), vid(i + 1, j + 1), vid(i, j + 1)]
            b.face(list(reversed(q)) if flip else q, mat)


# ---------------------------------------------------------------------------------------------- hood, doors, tank, steering

def build_hood(m):
    """The hood: a thin crowned shell with louvres on each side, a centre hinge and side latches."""
    b = MeshBuilder()
    body = m["body"]
    cross = [(0.44, 0.98), (0.44, 1.30), (0.44, 1.50), (0.425, 1.56), (0.39, 1.595), (0.30, 1.60), (0.10, 1.605),
             (-0.10, 1.605), (-0.30, 1.60), (-0.39, 1.595), (-0.425, 1.56), (-0.44, 1.50), (-0.44, 1.30), (-0.44, 0.98)]
    xs = [HOOD_X0, 1.60, 1.85, 2.10, 2.35, HOOD_X1]
    grid = [[(x, y, z - (0.02 * (x - HOOD_X0) / (HOOD_X1 - HOOD_X0) if z > 1.4 else 0.0)) for y, z in cross] for x in xs]
    sheet(b, grid, 0.012, body, lambda p: (0, p.y, p.z - 1.1))
    for s in (1, -1):
        for k in range(3):
            z = 1.18 + 0.08 * k
            box(b, (1.66, s * 0.447, z), (0.34, 0.012, 0.022), body)
        box(b, (1.98, s * 0.447, 1.05), (0.06, 0.015, 0.05), m["metal"])
    cyl(b, (HOOD_X0, 0, 1.611), (HOOD_X1, 0, 1.591), 0.011, m["metal"], sides=6)
    return b


def build_door(m, s):
    """A steel half door (outer skin with thickness), handle and hinge straps; pivot on the front hinge line."""
    b = MeshBuilder()
    xs = [1.10, 0.99, 0.88, 0.77, 0.66, 0.55, 0.44]

    def top(x):
        return 1.58 - (0.10 * ((0.58 - x) / 0.14) ** 2 if x < 0.58 else 0.0)
    grid = [[(x, s * DOOR_Y, 1.06 + t * (top(x) - 1.06)) for t in (0.0, 0.25, 0.5, 0.75, 1.0)] for x in xs]
    sheet(b, grid, 0.035, m["body"], lambda p: (0, s, 0))
    tube(b, [(0.52, s * (DOOR_Y + 0.003), 1.47), (0.52, s * (DOOR_Y + 0.03), 1.47), (0.64, s * (DOOR_Y + 0.03), 1.47),
             (0.64, s * (DOOR_Y + 0.003), 1.47)], 0.009, m["metal"], sides=5)
    for z in (1.18, 1.48):
        box(b, (1.05, s * (DOOR_Y + 0.006), z), (0.12, 0.01, 0.035), m["metal"])
    return b


def build_fuel_tank(m):
    b = MeshBuilder()
    prof = [[(0.0, -0.40), (0.12, -0.40), (0.18, -0.39), (0.20, -0.36), (0.20, 0.36), (0.18, 0.39), (0.12, 0.40),
             (0.0, 0.40)]]
    frame = Matrix.Translation(FUEL_C) @ Matrix.Rotation(-math.pi / 2, 4, "Z")
    bt.lathe(b, prof, m["body"], frame, sides=10, colour_fn=bt.colour_hull)
    for yy in (-0.2, 0.2):
        ring_tube(b, frame @ Vector((0, yy, 0)), (1, 0, 0), 0.204, 0.008, m["metal"], segs=14, sides=4)
    cyl(b, (0.95, -0.82, 0.70), (0.95, -0.86, 0.79), 0.035, m["body"], sides=8)
    cyl(b, (0.95, -0.86, 0.79), (0.95, -0.865, 0.81), 0.045, m["metal"], sides=8)
    for x in (0.55, 0.95):
        box(b, (x, -0.52, 0.66), (0.05, 0.16, 0.05), m["chassis"])
    return b


def build_steering(m):
    b = MeshBuilder()
    d = (STEER_C - STEER_BASE).normalized()
    ring_tube(b, STEER_C, d, 0.22, 0.014, m["body"], segs=18, sides=6)
    u = d.orthogonal().normalized()
    v = d.cross(u)
    for k in range(3):
        a = 2 * math.pi * k / 3 + math.pi / 2
        p = STEER_C + (u * math.cos(a) + v * math.sin(a)) * 0.21
        cyl(b, STEER_C - d * 0.02, p, 0.008, m["metal"], sides=4, caps=False)
    cyl(b, STEER_C - d * 0.06, STEER_C + d * 0.015, 0.04, m["body"], sides=10)
    return b


# ---------------------------------------------------------------------------------------------- bed, tailgate, bows, canvas

def segments(x0, x1, fine, coarse):
    """Board segment ends from x0 to x1 (x0 < x1): short in the hit zone (on the hit side), long elsewhere."""
    cuts = {round(x0, 4), round(x1, 4)}
    for p in POSTS:
        if x0 < p < x1:
            cuts.add(round(p, 4))
    if fine:
        x = HIT_ZONE[0]
        while x < HIT_ZONE[1]:
            if x0 < x < x1:
                cuts.add(round(x, 4))
            x += 0.16
    xs = sorted(cuts)
    out = []
    for a, c in zip(xs, xs[1:]):
        if c - a > coarse * 1.5:
            k = int(round((c - a) / coarse))
            out += [(a + (c - a) * i / k, a + (c - a) * (i + 1) / k) for i in range(k)]
        else:
            out.append((a, c))
    return out


def build_bed(m, state="intact"):
    """The cargo body: floor on sills and crossbearers, fixed wooden sides of three boards with steel rails and posts,
    folded troop seats forming the upper racks, the front panel, rear corner posts, tailgate hinges, lights. The
    hit side's boards are short pieces in the hit zone so the damaged copy can break them. Burnt: charred planks
    burnt through (floor gaps), side boards mostly gone, racks gone, steel left."""
    burnt = state == "burnt"
    b = MeshBuilder()
    rng = random.Random(17)
    wood, steel, ch = m["bed"], m["bed"], m["chassis"]
    gap = 0.002
    # Floor (intact: one slab; burnt: planks with gaps).
    if not burnt:
        box6(b, ((BED_X0 + BED_X1) / 2, 0, FLOOR_Z - 0.03), (BED_X1 - BED_X0, 2 * BED_HW, 0.06), wood, m["under"], wood)
    else:
        n = 10
        w = 2 * (BED_HW - 0.02) / n
        for i in range(n):
            y = -BED_HW + 0.02 + w * (i + 0.5)
            x = BED_X0
            while x < BED_X1 - 0.05:
                ln = rng.uniform(0.25, 0.9)
                x1 = min(BED_X1, x + ln)
                if rng.random() > 0.3:
                    box(b, ((x + x1) / 2, y, FLOOR_Z - 0.045), (x1 - x - gap, w * rng.uniform(0.7, 0.95), 0.03), wood)
                x = x1 + rng.uniform(0.04, 0.3)
    for s in (1, -1):
        box(b, ((BED_X0 + BED_X1) / 2, s * FRAME_Y, 0.965), (BED_X1 - BED_X0, 0.08, 0.15), ch)
    for x in POSTS:
        box(b, (max(min(x, BED_X1 - 0.05), BED_X0 + 0.05), 0, 1.10), (0.08, 2 * BED_HW, 0.12), ch)
    # Sides.
    for s in (1, -1):
        hit_side = s < 0
        y_out = s * (BED_HW - 0.015)
        boards = [(1.22, 1.39), (1.40, 1.57), (1.58, 1.75)]
        for bi, (z0, z1) in enumerate(boards):
            for a, c in segments(BED_X0 + 0.03, BED_X1 - 0.03, hit_side and not burnt, 0.6 if not burnt else 0.3):
                if burnt:
                    keep = [0.85, 0.5, 0.2][bi]
                    if rng.random() > keep:
                        continue
                    shrink = rng.uniform(0.0, 0.08)
                    a, c = a + shrink, c - rng.uniform(0.0, 0.08)
                    z1b = z1 - rng.uniform(0.0, 0.06)
                    box(b, ((a + c) / 2, y_out - s * 0.02, (z0 + z1b) / 2), (c - a - gap, 0.03, z1b - z0), wood)
                else:
                    box(b, ((a + c) / 2, y_out - s * 0.02, (z0 + z1) / 2), (c - a - gap, 0.04, z1 - z0), wood)
        # Steel: bottom rail, top cap rail, posts (continuing up as the rack stakes and bow pockets).
        for a, c in segments(BED_X0, BED_X1, False, 0.6):
            box(b, ((a + c) / 2, s * BED_HW, 1.17), (c - a - gap, 0.03, 0.10), steel)
            box(b, ((a + c) / 2, s * (BED_HW - 0.035), SIDE_TOP + 0.025), (c - a - gap, 0.075, 0.05), steel)
        for x in POSTS:
            box(b, (x, s * (BED_HW + 0.003), 1.6), (0.05, 0.035, 0.96), steel)
        # Folded troop seats: two slats above the side, inside the stakes.
        if not burnt:
            for z0, z1 in ((1.86, 1.94), (1.98, 2.06)):
                for a, c in segments(BED_X0 + 0.03, BED_X1 - 0.03, False, 0.6):
                    box(b, ((a + c) / 2, s * (BED_HW - 0.03), (z0 + z1) / 2), (c - a - gap, 0.025, z1 - z0), wood)
    # Front panel (boards up to the rack height) and corner posts; rear corner posts and sill; tailgate hinges.
    bands = [(1.22, 1.39), (1.40, 1.57), (1.58, 1.75), (1.76, 1.91), (1.92, 2.06)]
    for k, (z0, z1) in enumerate(bands):
        if burnt and rng.random() > [0.9, 0.6, 0.4, 0.1, 0.0][k]:
            continue
        hw = BED_HW - 0.03 - (rng.uniform(0, 0.4) if burnt else 0.0)
        box(b, (0.11, (rng.uniform(-0.2, 0.2) if burnt else 0.0), (z0 + z1) / 2), (0.04, 2 * hw, z1 - z0 - gap), wood)
    for s in (1, -1):
        box(b, (0.11, s * BED_HW, 1.64), (0.05, 0.05, 0.84), steel)
        box(b, (-3.41, s * (BED_HW - 0.01), 1.6), (0.05, 0.05, 0.96), steel)
        box(b, (-3.40, s * (BED_HW + 0.02), 1.95), (0.03, 0.03, 0.04), steel)
        for y in (0.35, 0.85):
            cyl(b, (-3.45, s * (y - 0.04), 1.20), (-3.45, s * (y + 0.04), 1.20), 0.02, steel, sides=8)
        box(b, (-3.44, s * 0.80, 1.05), (0.04, 0.12, 0.09), steel, bevel=0.008)
        box(b, (-3.40, s * 0.80, 1.11), (0.06, 0.03, 0.04), steel)
    box(b, (-3.42, 0, 1.17), (0.04, 2 * BED_HW, 0.10), steel)
    return b


def build_tailgate(m, state="intact"):
    """Drop tailgate: steel frame, three boards, stiffeners, latches and the two chains; pivot on the bottom hinge."""
    burnt = state == "burnt"
    b = MeshBuilder()
    rng = random.Random(23)
    wood, steel = m["bed"], m["bed"]
    x = -3.445
    for k, (z0, z1) in enumerate(((1.24, 1.41), (1.42, 1.58), (1.59, 1.75))):
        if burnt:
            y = -1.03
            while y < 1.03:
                y1 = min(1.03, y + rng.uniform(0.2, 0.6))
                if rng.random() < [0.8, 0.45, 0.2][k]:
                    box(b, (x, (y + y1) / 2, (z0 + z1) / 2 - 0.01), (0.03, y1 - y, z1 - z0 - 0.03), wood)
                y = y1 + rng.uniform(0.05, 0.25)
        else:
            box(b, (x, 0, (z0 + z1) / 2), (0.04, 2.06, z1 - z0 - 0.003), wood)
    box(b, (x, 0, 1.775), (0.06, 2.16, 0.05), steel)
    box(b, (x, 0, 1.215), (0.06, 2.16, 0.05), steel)
    for s in (1, -1):
        box(b, (x, s * 1.06, 1.5), (0.06, 0.04, 0.56), steel)
        box(b, (x - 0.035, s * 0.35, 1.5), (0.02, 0.05, 0.55), steel)
        box(b, (x - 0.03, s * 1.0, 1.74), (0.03, 0.06, 0.05), steel)
        # The chain hangs slack from the gate's top corner to the post: links turned alternately.
        a = Vector((x, s * 1.07, 1.76))
        c = Vector((-3.40, s * (BED_HW + 0.02), 1.93))
        for k in range(8):
            t = (k + 0.5) / 8
            p = a.lerp(c, t) - Vector((0, 0, 0.09 * math.sin(math.pi * t)))
            box(b, p, (0.035, 0.008, 0.02) if k % 2 else (0.035, 0.02, 0.008), steel)
    return b


def tilt_section(x, sag=0.0):
    """The tilt's cross-section at x as (y, z) points, left bottom to right bottom."""
    H = TILT_HW
    side = [TILT_LOW, 1.78, 1.90, 2.02, 2.15, 2.28, 2.40]
    shoulder = [(H - 0.035, 2.54), (H - 0.12, 2.65), (H - 0.27, 2.725), (0.45, 2.758)]
    pts = [(H, z) for z in side] + shoulder + [(0.0, TILT_TOP)]
    pts += [(-y, z) for y, z in reversed(shoulder)] + [(-H, z) for z in reversed(side)]
    out = []
    for y, z in pts:
        up = clamp((z - 2.3) / 0.47)
        out.append((y - (0.012 * sag * (1 - up)) * (1 if y > 0 else -1), z - 0.035 * sag * up * (1 - (y / H) ** 2) * 1.6))
    return out


def tilt_stations():
    xs = {0.15, -3.46}
    for a, c in zip(BOW_X, BOW_X[1:]):
        xs.update({a, (a + c) / 2})
    x = HIT_ZONE[0]
    while x < 0.1:
        if min(abs(x - e) for e in xs) > 0.04:
            xs.add(round(x, 3))
        x += 0.16
    return sorted(xs, reverse=True)


def bay_sag(x):
    for a, c in zip(BOW_X, BOW_X[1:]):
        if c <= x <= a:
            return math.sin(math.pi * (a - x) / (a - c))
    return 0.0


def build_canvas(m, state="intact"):
    """The tilt over the bows (one surface, double sided material): sides down over the racks, sagging between bows,
    a closed front end, the rear flaps rolled up under the rear bow, tie-down straps. Burnt: charred scraps only,
    caught over the bows and on the tie-downs."""
    b = MeshBuilder()
    rng = random.Random(31)
    xs = tilt_stations()
    grid = [[Vector((x, y, z)) for y, z in tilt_section(x, bay_sag(x))] for x in xs]
    if state == "burnt":
        def keep(i, j, c):
            near_bow = min(abs(c.x - xb) for xb in BOW_X) < 0.14
            if c.z > 2.45 and near_bow:
                return rng.random() < 0.75
            if c.z < 1.85:
                return rng.random() < 0.3
            return rng.random() < 0.06
        kept = {}

        def keep_once(i, j, c):
            if (i, j) not in kept:
                kept[(i, j)] = keep(i, j, c)
            return kept[(i, j)]
        # The burnt set is single sided: the scraps get a back face of their own.
        canvas_grid(b, grid, m["canvas"], lambda p: (0, p.y, p.z - 1.9), keep=keep_once)
        canvas_grid(b, grid, m["canvas"], lambda p: (0, -p.y, 1.9 - p.z), keep=keep_once)
        return b
    canvas_grid(b, grid, m["canvas"], lambda p: (0, p.y, p.z - 1.9))
    front = [(y, z) for y, z in tilt_section(0.15) if z >= 2.14]
    rows = [[Vector((0.15, y, RACK_TOP + (z - RACK_TOP) * t)) for y, z in front] for t in (0.0, 0.5, 1.0)]
    canvas_grid(b, rows, m["canvas"], lambda p: (1, 0, 0))
    cyl(b, (-3.44, -0.95, 2.60), (-3.44, 0.95, 2.60), 0.075, m["canvas"], sides=10)
    for y in (-0.5, 0.5):
        ring_tube(b, (-3.44, y, 2.60), (0, 1, 0), 0.085, 0.006, m["canvas"], segs=10, sides=3)
    for s in (1, -1):
        for xb in BOW_X:
            box(b, (xb, s * (TILT_HW + 0.006), TILT_LOW - 0.04), (0.03, 0.006, 0.1), m["canvas"])
    return b


def build_bows(m, state="intact"):
    """Five bows in the stake pockets following the tilt's section, and the ridge pole."""
    b = MeshBuilder()
    for xb in BOW_X:
        sec = tilt_section(xb)
        sec = [sec[0]] + sec[1:-1][::2] + [sec[-1]]
        pts = [(xb, y * (TILT_HW - 0.025) / TILT_HW, z - 0.025 if z > 2.4 else z) for y, z in sec]
        pts = [(xb, pts[0][1], 1.62)] + pts + [(xb, pts[-1][1], 1.62)]
        tube(b, pts, 0.017, m["body"], sides=4)
    tube(b, [(BOW_X[0], 0, TILT_TOP - 0.035), (BOW_X[-1], 0, TILT_TOP - 0.035)], 0.015, m["body"], sides=4)
    return b


# ---------------------------------------------------------------------------------------------- cargo

def jerrycan(b, mat, c, yaw=0.0, burnt=False):
    """A 5-gallon can (about 0.47 x 0.345 x 0.165 m) standing at c: pressed X ribs on its faces, three handles and
    a spout cap (our own shapes)."""
    M = Matrix.Translation(c) @ Matrix.Rotation(yaw, 4, "Z")
    if burnt:
        box(b, (0, 0, 0.23), (0.19, 0.36, 0.45), mat, matrix=M, bevel=0.03)
        return
    box(b, (0, 0, 0.235), (0.165, 0.345, 0.47), mat, matrix=M, bevel=0.015)
    # (the pressed X on its faces is the texturer's: normal map)
    for y in (-0.1, 0.0, 0.1):
        box(b, (0, y, 0.50), (0.03, 0.018, 0.05), mat, matrix=M)
    box(b, (0, 0, 0.525), (0.03, 0.26, 0.016), mat, matrix=M)
    tube(b, [M @ Vector((0, 0.13, 0.47)), M @ Vector((0, 0.15, 0.53))], 0.025, mat, sides=8, cap=True)


def ammo_can(b, mat, c, yaw=0.0):
    M = Matrix.Translation(c) @ Matrix.Rotation(yaw, 4, "Z")
    box(b, (0, 0, 0.085), (0.28, 0.10, 0.17), mat, matrix=M)
    box(b, (0, 0, 0.18), (0.29, 0.11, 0.02), mat, matrix=M)
    box(b, (0, 0, 0.197), (0.09, 0.02, 0.014), mat, matrix=M)


def ammo_crate(b, mat, c, yaw=0.0):
    M = Matrix.Translation(c) @ Matrix.Rotation(yaw, 4, "Z")
    box(b, (0, 0, 0.12), (0.30, 0.60, 0.24), mat, matrix=M)
    for s in (1, -1):
        box(b, (0, s * 0.31, 0.12), (0.32, 0.025, 0.26), mat, matrix=M)
        tube(b, [M @ Vector((-0.06, s * 0.33, 0.18)), M @ Vector((0, s * 0.35, 0.15)), M @ Vector((0.06, s * 0.33, 0.18))],
             0.008, mat, sides=4)


def mortar_bundle(b, mat, c, yaw=0.0, burnt=False):
    """Three fibre containers in a clover-leaf bundle with end plates, lying along y."""
    M = Matrix.Translation(c) @ Matrix.Rotation(yaw, 4, "Z")
    r = 0.055
    for (dx, dz) in ((-0.057, r), (0.057, r), (0.0, r + 0.098)):
        ln = 0.27 if not burnt else 0.2
        cyl(b, M @ Vector((dx, -ln, dz)), M @ Vector((dx, ln, dz)), r * (0.8 if burnt else 1.0), mat, sides=8)
    if not burnt:
        for y in (-0.285, 0.285):
            box(b, (0, y, 0.115), (0.24, 0.012, 0.22), mat, matrix=M)


def ration_case(b, mat, c, yaw=0.0, burnt=False):
    M = Matrix.Translation(c) @ Matrix.Rotation(yaw, 4, "Z")
    if burnt:
        box(b, (0, 0, 0.04), (0.32, 0.48, 0.08), mat, matrix=M, bevel=0.02)
        return
    box(b, (0, 0, 0.14), (0.30, 0.46, 0.28), mat, matrix=M)
    for y in (-0.12, 0.12):
        box(b, (0, y, 0.14), (0.305, 0.02, 0.285), mat, matrix=M)


CARGO = {
    # name: (declared contents for the scenario, item places (x, y), kind)
    "Cargo_Jerrycans": ("jerrycan_5gal_petrol", [(x, y) for x in (0.0, -0.19) for y in (0.84, 0.42, 0.0, -0.42, -0.84)]),
    "Cargo_AmmoCans": ("ammo_can_30cal", [(x, y) for x in (-0.92, -1.22) for y in (-0.95, -0.82, -0.69, -0.56)]),
    "Cargo_AmmoCrates": ("ammo_crate_30cal", [(x, 0.55, z) for x in (-0.45, -0.80, -1.15) for z in (0, 1)]),
    "Cargo_MortarRounds": ("mortar_81mm_he_bundle_of_3", [(-1.50, -0.55), (-1.50, 0.15), (-1.78, -0.55), (-1.78, 0.15)]),
    "Cargo_Rations": ("ration_case", [(-2.15, -0.5), (-2.15, 0.1), (-2.48, -0.5), (-2.48, 0.1)]),
}


def build_cargo(name, m, state="intact"):
    """One cargo group, item by item; returns the builder and each item's vertex range (for state copies)."""
    b = MeshBuilder()
    burnt = state == "burnt"
    mat = m["cargo"]
    ranges = []
    rng = random.Random(len(name))
    for item in CARGO[name][1]:
        start = len(b.verts)
        if name == "Cargo_Jerrycans":
            jerrycan(b, mat, Vector((item[0], item[1], FLOOR_Z)), burnt=burnt)
        elif name == "Cargo_AmmoCans":
            if burnt:
                box(b, (item[0], item[1], FLOOR_Z + 0.08), (0.27, 0.10, 0.16), mat)
                box(b, (0, 0, 0), (0.29, 0.11, 0.02), mat, matrix=bt.place(item[0] + 0.05, item[1] + 0.03, FLOOR_Z + 0.2, pitch=0.6))
            else:
                ammo_can(b, mat, Vector((item[0], item[1], FLOOR_Z)), yaw=math.pi / 2 * 0 + 0.0)
        elif name == "Cargo_AmmoCrates":
            z = FLOOR_Z + 0.24 * item[2]
            if burnt:
                if item[2] == 0:
                    box(b, (item[0], item[1], FLOOR_Z + 0.05), (0.30, 0.56, 0.10), mat, bevel=0.02)
            else:
                ammo_crate(b, mat, Vector((item[0], item[1], z)))
        elif name == "Cargo_MortarRounds":
            mortar_bundle(b, mat, Vector((item[0], item[1], FLOOR_Z)), burnt=burnt)
        elif name == "Cargo_Rations":
            ration_case(b, mat, Vector((item[0], item[1], FLOOR_Z)), yaw=rng.uniform(-0.05, 0.05), burnt=burnt)
        ranges.append((start, len(b.verts)))
    return b, ranges


def cargo_origin(b):
    xs = [v[0] for v in b.verts]
    ys = [v[1] for v in b.verts]
    return Vector(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, FLOOR_Z))


# ---------------------------------------------------------------------------------------------- damaged copies

def hole_radius(theta, base, seed):
    return base * (1 + 0.22 * math.sin(3 * theta + seed) + 0.12 * math.sin(5 * theta + 2 * seed))


def damage_bed(bed):
    """Right side boards, rails, racks and one post broken by the hit: pieces inside an irregular hole are gone, the
    pieces round it splinter inward (each turned about its far end), the top rail bows in."""
    def polar(c):
        d = Vector((c.x - HIT.x, c.z - HIT.z))
        return d.length, math.atan2(d.y, d.x)

    def gone(c, lo, hi):
        if c.y > -0.95 or hi.y - lo.y > 0.5:
            return False
        r, th = polar(c)
        return r < hole_radius(th, 0.30, 1.0)

    def bend(c, lo, hi):
        if c.y > -0.95 or hi.y - lo.y > 0.5:
            return None
        r, th = polar(c)
        rim = hole_radius(th, 0.30, 1.0)
        if r > rim + 0.3:
            return None
        k = 1 - (r - rim) / 0.3
        jitter = math.sin(c.x * 41 + c.z * 17)
        ang = (0.35 + 0.55 * k) * (0.8 + 0.2 * jitter)
        if hi.z - lo.z > hi.x - lo.x:      # an upright post: leans in about its foot
            pivot = Vector((c.x, c.y, lo.z if c.z > HIT.z else hi.z))
            sgn = -1 if c.z > HIT.z else 1
            return Matrix.Translation(pivot) @ Matrix.Rotation(sgn * ang * 0.7, 4, "X") @ Matrix.Translation(-pivot)
        far_x = hi.x if c.x > HIT.x else lo.x
        pivot = Vector((far_x, c.y, c.z))
        sgn = -1 if c.x > HIT.x else 1
        droop = Matrix.Rotation(0.15 * k * jitter, 4, "Y")
        return Matrix.Translation(pivot) @ Matrix.Rotation(sgn * ang, 4, "Z") @ droop @ Matrix.Translation(-pivot)
    return edit_copy(bed, "Bed_Damaged", delete_piece=gone, piece=bend)


def damage_canvas(canvas):
    """A ragged hole in the right side over the hit, its edges blown in and hanging, with a few fragment slits."""
    hc = Vector((HIT.x, -TILT_HW, 1.98))
    rng = random.Random(3)

    def polar(p):
        d = Vector((p.x - hc.x, p.z - hc.z))
        return d.length, math.atan2(d.y, d.x)

    def delete_face(c, n):
        if c.y > -0.9:
            return False
        r, th = polar(c)
        if r < hole_radius(th, 0.34, 2.0):
            return True
        return r < 0.75 and rng.random() < 0.08

    def vert(p):
        if p.y > -0.9:
            return p
        r, th = polar(p)
        rim = hole_radius(th, 0.34, 2.0)
        if r > rim + 0.3:
            return p
        k = clamp(1 - (r - rim) / 0.3)
        n = noise.noise(p * 9.0)
        return p + Vector((0, 0.16 * k * (0.7 + 0.3 * n), -0.07 * k * (1 if p.z > hc.z else 0.3)))
    return edit_copy(canvas, "Canvas_Damaged", delete_face=delete_face, vert=vert)


def damage_bows(bows):
    hc = Vector((BOW_X[1], -TILT_HW, 1.95))

    def vert(p):
        if p.y > -0.8:
            return p
        d = (p - hc).length
        k = clamp(1 - d / 0.6) ** 1.5
        return p + Vector((0.03 * k, 0.12 * k, -0.02 * k))
    return edit_copy(bows, "Bows_Damaged", vert=vert)


def damage_door(door):
    """Fragment holes and a dent in the right door (the side facing the hit)."""
    holes = [Vector((0.55, -DOOR_Y, 1.25)), Vector((0.66, -DOOR_Y, 1.40)), Vector((0.88, -DOOR_Y, 1.18))]

    def delete_face(c, n):
        return any((Vector((c.x, -DOOR_Y, c.z)) - h).length < 0.06 for h in holes)
    dc = Vector((0.6, -DOOR_Y, 1.3))

    def vert(p):
        d = (Vector((p.x, -DOOR_Y, p.z)) - dc).length
        k = clamp(1 - d / 0.3) ** 2
        return p + Vector((0, 0.045 * k, 0))
    return edit_copy(door, "Door_R_Damaged", delete_face=delete_face, vert=vert)


def damage_tank(tank):
    """A fragment hole with its edges punched in, and a dent, on the outer face."""
    hole = Vector((0.62, FUEL_C.y - 0.2, FUEL_C.z + 0.04))

    def delete_face(c, n):
        return (c - hole).length < 0.05

    def vert(p):
        d = (p - hole).length
        k = clamp(1 - d / 0.16) ** 2
        return p + Vector((0, 0.04 * k, 0))
    return edit_copy(tank, "FuelTank_Damaged", delete_face=delete_face, vert=vert)


def damage_jerrycans(cans, ranges):
    """The two right-hand cans: one shoved and leaning on the front panel, one knocked over toward the rear and
    dented (puncture and leak are the texturer's)."""
    obj = edit_copy(cans, "Cargo_Jerrycans_Damaged")
    origin = Vector(obj["origin"])
    places = CARGO["Cargo_Jerrycans"][1]
    for k, (a, c) in enumerate(ranges):
        x, y = places[k]
        if y > -0.8:
            continue
        foot = Vector((x, y, FLOOR_Z))
        if x > -0.1:
            m = (Matrix.Translation(foot + Vector((0.0, 0.06, 0))) @ Matrix.Rotation(0.35, 4, "Z")
                 @ Matrix.Rotation(0.12, 4, "X") @ Matrix.Translation(-foot))
        else:
            # Tipped over its bottom rear edge: its back face now lies on the floor.
            pivot = foot + Vector((-0.0825, 0, 0))
            m = (Matrix.Translation(pivot) @ Matrix.Rotation(0.25, 4, "Z") @ Matrix.Rotation(-math.pi / 2, 4, "Y")
                 @ Matrix.Translation(-pivot))
        for i in range(a, c):
            v = obj.data.vertices[i]
            p = v.co + origin
            dent = Vector((0, 0.03 * clamp(1 - (p - Vector((x, y - 0.17, FLOOR_Z + 0.25))).length / 0.15), 0))
            v.co = m @ (p + dent) - origin
    reset_normals(obj)
    return obj


# ---------------------------------------------------------------------------------------------- collision, sidecar

def collision(objs):
    g = bt.gbox
    boxes = [
        g("Cab", (0.0, 0, 0.74), (6.62, 0.96, 0.32)),                      # frame and axles' middle
        g("Cab", (0.67, 0, 1.32), (1.0, 1.86, 0.6)),                        # cab tub to the belt line
        g("Cab", (1.27, 0, 1.88), (0.07, 1.86, 0.58)),                      # windshield
        g("Cab", (0.72, 0, 2.29), (1.1, 1.9, 0.1)),                         # canvas roof
        g("Cab", (3.18, 0, 0.68), (0.52, 2.0, 0.32)),                       # bumper and winch
        g("Cab", (2.76, 0, 1.2), (0.36, 0.9, 0.72)),                        # grille and brush guard
        g("Cab", (1.95, 0, 1.08), (1.15, 0.86, 0.68)),                      # engine (stays when the hood is gone)
    ]
    for s in (1, -1):
        boxes.append(g("Cab", (2.1, s * 0.74, 0.98), (1.6, 0.56, 0.2)))     # front fender
        boxes.append(g("Cab", (0.74, s * 0.76, 0.74), (1.06, 0.52, 0.06)))   # running board
        for x in AXLES.values():
            boxes.append(g("Cab", (x, s * 0.68, 0.455), (0.4, 0.2, 0.4)))   # drum and hub (stays without the wheel)
    boxes.append(g("Hood", HOOD_PIVOT + Vector((0, 0, -0.01)), (1.24, 0.9, 0.63), origin=HOOD_PIVOT))
    for name, s in (("Door_L", 1), ("Door_R", -1)):
        hinge = Vector(objs[name]["origin"])
        boxes.append(g(name, (0.77, s * (DOOR_Y - 0.017), 1.32), (0.66, 0.04, 0.52), origin=hinge))
    boxes += [
        g("Bed", ((BED_X0 + BED_X1) / 2, 0, 1.1), (BED_X1 - BED_X0, 2 * BED_HW, 0.24)),
        g("Bed", (0.11, 0, 1.64), (0.05, 2 * BED_HW, 0.84)),
    ]
    for s in (1, -1):
        boxes.append(g("Bed", ((BED_X0 + BED_X1) / 2, s * (BED_HW - 0.03), 1.64), (BED_X1 - BED_X0, 0.07, 0.84)))
        boxes.append(g("Canvas", ((BED_X0 + BED_X1) / 2, s * TILT_HW, 2.2), (BED_X1 - BED_X0, 0.03, 1.08)))
    boxes.append(g("Canvas", ((BED_X0 + BED_X1) / 2, 0, 2.70), (BED_X1 - BED_X0, 2 * TILT_HW, 0.14)))
    boxes.append(g("Tailgate", (-3.445, 0, 1.5), (0.07, 2.16, 0.56), origin=TAILGATE_PIVOT))
    boxes.append(g("FuelTank", FUEL_C, (0.8, 0.42, 0.42), origin=FUEL_C))
    # Wheels, spare, cargo, state parts: boxes round their own geometry.
    fixed = list(boxes)
    for name, obj in sorted(objs.items()):
        base = name.replace("_Damaged", "").replace("_Burnt", "")
        own_box = base.startswith(("Wheel_", "SpareWheel", "Cargo_"))
        if not own_box:
            if name == base or name == "Canvas_Burnt":     # intact (done above) / charred scraps: nothing to land on
                continue
            for bx in fixed:                               # a state of a boxed part: the intact part's boxes
                if bx["node"] == base and not (name == "Cab_Burnt" and abs(bx["centre"][1] - 2.29) < 0.01):
                    boxes.append(dict(bx, node=name))      # (the burnt cab has no roof)
            continue
        origin = Vector(obj["origin"])
        cos = [v.co + origin for v in obj.data.vertices]
        lo = Vector((min(p.x for p in cos), min(p.y for p in cos), min(p.z for p in cos)))
        hi = Vector((max(p.x for p in cos), max(p.y for p in cos), max(p.z for p in cos)))
        boxes.append(g(name, (lo + hi) / 2, hi - lo + Vector((0.002, 0.002, 0.002)), origin=origin))
    return boxes


def markers():
    return {"Seat_Driver": (0.56, 0.47, 1.42), "Seat_Passenger": (0.56, -0.47, 1.42),
            "Exit_Driver": (0.75, 1.55, 0.0), "Exit_Passenger": (0.75, -1.55, 0.0), "Exit_Rear": (-4.3, 0.0, 0.0)}


# ---------------------------------------------------------------------------------------------- build

def build_truck():
    common.reset_scene()
    m = mats()
    mb = mats("burnt")
    objs = {}

    def add(obj):
        objs[obj.name] = obj
        return obj

    # --- intact
    add(part(build_cab(m), "Cab", (0, 0, 0)))
    add(part(build_hood(m), "Hood", HOOD_PIVOT))
    for name, s in (("Door_L", 1), ("Door_R", -1)):
        add(part(build_door(m, s), name, (DOOR_X1 + 0.01, s * DOOR_Y, 1.32)))
    add(part(build_bed(m), "Bed", (0, 0, 0)))
    add(part(build_tailgate(m), "Tailgate", TAILGATE_PIVOT))
    add(part(build_bows(m), "Bows", (0, 0, 0)))
    add(part(build_canvas(m), "Canvas", (0, 0, 0)))
    add(part(build_fuel_tank(m), "FuelTank", FUEL_C))
    add(part(build_steering(m), "SteeringWheel", STEER_C))
    cargo_ranges = {}
    for name in CARGO:
        cb, ranges = build_cargo(name, m)
        cargo_ranges[name] = ranges
        add(part(cb, name, cargo_origin(cb)))
    wheels = {}
    for kind, side, tag in (("single", 1, "sL"), ("single", -1, "sR"), ("dual", 1, "dL"), ("dual", -1, "dR")):
        wheels[tag] = wheel_builder(m, kind, side)
    w_origin = {}
    for side, s in (("L", 1), ("R", -1)):
        w_origin[f"Wheel_{side}1"] = Vector((AXLES[1], s * FRONT_Y, R_TYRE))
        w_origin[f"Wheel_{side}2"] = Vector((AXLES[2], s * DUAL_Y, R_TYRE))
        w_origin[f"Wheel_{side}3"] = Vector((AXLES[3], s * DUAL_Y, R_TYRE))
    sL = add(obj_from(wheels["sL"], "Wheel_L1", w_origin["Wheel_L1"]))
    sR = add(obj_from(wheels["sR"], "Wheel_R1", w_origin["Wheel_R1"]))
    dL = add(obj_from(wheels["dL"], "Wheel_L2", w_origin["Wheel_L2"]))
    dR = add(obj_from(wheels["dR"], "Wheel_R2", w_origin["Wheel_R2"]))
    add(instance(dL, "Wheel_L3", w_origin["Wheel_L3"]))
    add(instance(dR, "Wheel_R3", w_origin["Wheel_R3"]))
    # The spare: the front-left wheel's mesh, upright on its carrier under the bed, hub facing out.
    add(instance(sL, "SpareWheel", SPARE_C))
    sL.data.name, sR.data.name, dL.data.name, dR.data.name = "wheel_single_l", "wheel_single_r", "wheel_dual_l", "wheel_dual_r"

    # Masks on the intact parts (before copies, so the copies inherit them).
    for name, obj in objs.items():
        if name.startswith(("Wheel_", "SpareWheel")):
            if obj.data.users > 1 and name in ("Wheel_L3", "Wheel_R3", "SpareWheel"):
                continue
            paint_masks(obj, colour_wheel, wheel_origin=obj["origin"])
        elif name == "Canvas":
            paint_masks(obj, colour_canvas)
        elif name.startswith("Cargo_"):
            paint_masks(obj, colour_cargo)
        else:
            paint_masks(obj, colour_body, wear=name in ("Cab", "Hood", "Door_L", "Door_R", "Bed", "Tailgate", "FuelTank"))
    intact = list(objs.values())
    unique = []
    for o in intact:
        if o.data not in [u.data for u in unique]:
            unique.append(o)
    common.unwrap_own(unique, margin_px=8, size=2048)

    # --- damaged (copies of the intact parts: same UV islands)
    add(damage_bed(objs["Bed"]))
    add(damage_canvas(objs["Canvas"]))
    add(damage_door(objs["Door_R"]))
    add(damage_tank(objs["FuelTank"]))
    add(flatten_tyre(objs["Wheel_R1"], "Wheel_R1_Damaged", "wheel_single_r_flat"))
    add(flatten_tyre(objs["Wheel_R2"], "Wheel_R2_Damaged", "wheel_dual_r_flat"))

    # --- burnt (own sets)
    burnt = []

    def add_burnt(obj, amp=0.0, freq=3.0, seed=0.0, keep=None):
        if amp:
            warp(obj, amp, freq, seed, keep)
        paint_masks(obj, colour_burnt)
        burnt.append(obj)
        return add(obj)
    add_burnt(part(build_cab(mb, "burnt"), "Cab_Burnt", (0, 0, 0)), 0.008, 2.5, 1.0,
              keep=lambda p: p.z < 0.95)          # chassis keeps its shape; sheet metal buckles
    add_burnt(part(build_hood(mb), "Hood_Burnt", HOOD_PIVOT), 0.014, 3.0, 2.0)
    for name, s in (("Door_L_Burnt", 1), ("Door_R_Burnt", -1)):
        add_burnt(part(build_door(mb, s), name, (DOOR_X1 + 0.01, s * DOOR_Y, 1.32)), 0.012, 3.0, 3.0 + s)
    add_burnt(part(build_bed(mb, "burnt"), "Bed_Burnt", (0, 0, 0)), 0.01, 2.0, 5.0)
    add_burnt(part(build_tailgate(mb, "burnt"), "Tailgate_Burnt", TAILGATE_PIVOT), 0.012, 2.0, 6.0)
    bows_b = part(build_bows(mb), "Bows_Burnt", (0, 0, 0))
    for v in bows_b.data.vertices:              # bows sag and splay, the ridge drops at the rear
        p = v.co
        up = clamp((p.z - 1.9) / 0.87)
        v.co += Vector((0.04 * math.sin(p.x * 3.1), -0.06 * up * (1 if p.y > 0 else -1) * math.sin(p.x * 2.3 + 1),
                        -0.26 * up * (1 - (p.y / TILT_HW) ** 2) - 0.12 * up * clamp((-p.x - 1.5) / 2.0)))
    reset_normals(bows_b)
    add_burnt(bows_b)
    can_b = part(build_canvas(mb, "burnt"), "Canvas_Burnt", (0, 0, 0))
    for v in can_b.data.vertices:              # scraps hang limp
        p = v.co
        v.co += Vector((0.02 * noise.noise(p * 5), 0.0, -0.06 - 0.08 * noise.noise(p * 3 + Vector((4, 4, 4))) ** 2))
    reset_normals(can_b)
    add_burnt(can_b)
    tank_b = part(build_fuel_tank(mb), "FuelTank_Burnt", FUEL_C)
    for v in tank_b.data.vertices:             # ballooned by the fire
        d = v.co.copy()
        d.x = 0
        v.co += d * 0.05 * clamp(1 - abs(v.co.x) / 0.4)
    reset_normals(tank_b)
    add_burnt(tank_b, 0.006, 4.0, 7.0)
    add_burnt(part(build_steering(mb), "SteeringWheel_Burnt", STEER_C), 0.006, 6.0, 8.0)
    for name in CARGO:
        cb, _ = build_cargo(name, mb, "burnt")
        add_burnt(part(cb, name + "_Burnt", cargo_origin(build_cargo(name, m)[0])), 0.012, 4.0, len(name))
    bw = {}
    for kind, side, tag in (("single", 1, "sL"), ("single", -1, "sR"), ("dual", 1, "dL"), ("dual", -1, "dR")):
        bw[tag] = wheel_builder(mb, kind, side, "burnt")
    bsL = obj_from(bw["sL"], "Wheel_L1_Burnt", w_origin["Wheel_L1"])
    bsR = obj_from(bw["sR"], "Wheel_R1_Burnt", w_origin["Wheel_R1"])
    bdL = obj_from(bw["dL"], "Wheel_L2_Burnt", w_origin["Wheel_L2"])
    bdR = obj_from(bw["dR"], "Wheel_R2_Burnt", w_origin["Wheel_R2"])
    for o in (bsL, bsR, bdL, bdR):
        paint_masks(o, colour_burnt)
        burnt.append(o)
        add(o)
    add(instance(bdL, "Wheel_L3_Burnt", w_origin["Wheel_L3"]))
    add(instance(bdR, "Wheel_R3_Burnt", w_origin["Wheel_R3"]))
    add(instance(bsL, "SpareWheel_Burnt", SPARE_C))
    common.unwrap_own(burnt, margin_px=8, size=2048)

    # --- hierarchy, markers, export
    lod0 = bpy.data.objects.new("LOD0", None)
    bpy.context.scene.collection.objects.link(lod0)
    for obj in objs.values():
        obj.parent = lod0
    empties = []
    for name, at in markers().items():
        e = bpy.data.objects.new(name, None)
        bpy.context.scene.collection.objects.link(e)
        e.parent = lod0
        e.location = Vector(at)
        empties.append(e)
    for set_name, rgb in PLACEHOLDER.items():
        common.write_flat_set(MODEL, set_name, size=2048, albedo=rgb, roughness=0.8, metal=0.0)
    counts = {n: common.triangle_count(o) for n, o in sorted(objs.items())}
    print("  triangles per part:", counts)
    path = os.path.join(common.MODELS, MODEL + ".glb")
    common.export_parts_glb(lod0, list(objs.values()) + empties, path, max_tris=40000)
    write_sidecar(objs, w_origin)
    common.save_work(MODEL)
    return objs, lod0, empties


def write_sidecar(objs, w_origin):
    contacts = []
    for name, o in sorted(w_origin.items()):
        for dx in (-0.12, 0.12):
            for dy in ((0.0,) if name.endswith("1") else (-DUAL_SPLIT, DUAL_SPLIT)):
                contacts.append(bt.game(Vector((o.x + dx, o.y + dy, 0.0))))
    radii = {n: R_TYRE for n in w_origin}
    damaged = sorted(n.replace("_Damaged", "") for n in objs if n.endswith("_Damaged"))
    burnt = sorted(n.replace("_Burnt", "") for n in objs if n.endswith("_Burnt"))
    cargo = []
    for name, (kind, items) in CARGO.items():
        cargo.append({"node": name, "contents": kind, "count": len(items),
                      "note": {"jerrycan_5gal_petrol": "5 US gal each, full",
                               "ammo_can_30cal": "caliber .30 belted, steel cans",
                               "ammo_crate_30cal": "caliber .30 rifle ammunition, wooden crates",
                               "mortar_81mm_he_bundle_of_3": "81 mm HE in fibre containers, 3 to a bundle",
                               "ration_case": "cardboard ration cases"}[kind]})
    pieces = []
    for node, model in (("Hood", "debris_truck_hood"), ("Tailgate", "debris_truck_tailgate"),
                        ("Door_L", "debris_truck_door_l"), ("Door_R", "debris_truck_door_r"),
                        ("Wheel_R1", "debris_truck_wheel"), ("Canvas", "debris_truck_canvas"),
                        ("Cargo_Jerrycans", "debris_truck_jerrycan")):
        pieces.append({"node": node, "model": model, "at": bt.game(DEBRIS_AT.get(model, Vector()))})
    common.write_json(MODEL + ".vehicle.json", {
        "kind": "wheeled",
        "hull": "Cab",
        "sink": 0.03,
        "contacts": contacts,
        "wheels": radii,
        "wheel_side": {k: k[6] for k in radii},
        "steer": {"Wheel_L1": 1.0, "Wheel_R1": 1.0},
        "wheelbase": AXLES[1] - (AXLES[2] + AXLES[3]) / 2,
        "tracks": [],
        "exhaust": [bt.game(Vector((-0.35, -0.76, 0.50)))],
        "exhaust_dir": bt.game(Vector((-0.4, -0.4, -0.3))),
        "steering_axis": bt.game((STEER_C - STEER_BASE).normalized()),
        "states": {
            "damaged": {"parts": damaged, "wheel_radius": {"Wheel_R1": R_FLAT, "Wheel_R2": R_FLAT},
                        "note": "show <part>_Damaged instead of <part>; other parts stay intact"},
            "burnt": {"parts": burnt, "wheel_radius": {n: R_RIM for n in w_origin} | {"SpareWheel": R_RIM},
                      "note": "rims rest on the ground: lower the chassis by tyre radius minus rim radius"},
        },
        "hit": {"centre": bt.game(HIT), "normal": bt.game(Vector((0, -1, 0))),
                "note": "the damaged state's hole is here (right side, front of the bed)"},
        "cargo": cargo,
        "pieces": pieces,
        "collision": collision(objs),
    })


# ---------------------------------------------------------------------------------------------- debris pieces

DEBRIS_AT = {}   # debris model -> where its origin sits in the truck's frame when it leaves (Blender axes)


def recentre(obj):
    """Moves the mesh so its origin is on the ground under its middle (the 'every model' rule); returns the offset
    (where that origin sat in the truck's frame)."""
    cos = [v.co for v in obj.data.vertices]
    lo = Vector((min(p.x for p in cos), min(p.y for p in cos), min(p.z for p in cos)))
    hi = Vector((max(p.x for p in cos), max(p.y for p in cos), max(p.z for p in cos)))
    off = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    obj.data.transform(Matrix.Translation(-off))
    return off


def build_debris():
    """Flying pieces as their own models (2k budget, own set `piece`, canvas `canvas_piece`), each with its break
    modelled: a buckled hood, a twisted tailgate with one chain torn, bent doors with torn hinge straps, a wheel with
    a chunk of tyre torn away, a canvas shred with burnt ragged edges, a dented jerrycan."""
    common.reset_scene()
    piece = common.material("own.piece")
    cpiece = common.own_material("canvas_piece", double_sided=True)
    dm = {"body": piece, "bed": piece, "canvas": cpiece, "wheel": piece, "cargo": piece, "glass": piece,
          "chassis": piece, "metal": piece, "under": piece, "state": "intact"}
    out = {}

    def finish(b, model, bend):
        obj = b.build(model)
        for v in obj.data.vertices:
            v.co = Vector(bend(v.co))
        reset_normals(obj)
        paint = obj.data.color_attributes["Col"]
        for v in obj.data.vertices:
            paint.data[v.index].color = (0.05, 0.3, 1.0, 1.0)
        common.bake_cavity(obj, rays=10, distance=0.3)
        off = recentre(obj)
        DEBRIS_AT[model] = off
        obj["origin"] = [0, 0, 0]
        out[model] = obj
        return obj

    def crumple(p, amp, freq, seed):
        return p + noise.noise_vector(p * freq + Vector((seed, seed * 2, seed * 3))) * amp

    # Hood: folded down along its middle and buckled.
    def hood_bend(p):
        t = (p.x - HOOD_X0) / (HOOD_X1 - HOOD_X0)
        p = Vector((p.x, p.y * (1 + 0.12 * math.sin(math.pi * t)), p.z - 0.16 * math.sin(math.pi * t) * clamp((p.z - 1.2) / 0.4)))
        return crumple(p, 0.025, 3.0, 1.0)
    finish(build_hood(dm), "debris_truck_hood", hood_bend)

    # Tailgate: twisted across its width, a hinge knuckle torn.
    tb = build_tailgate(dm)

    def gate_bend(p):
        q = p - TAILGATE_PIVOT
        ang = 0.22 * q.y / 1.08
        q = Matrix.Rotation(ang, 3, "Y") @ q
        return crumple(TAILGATE_PIVOT + q, 0.015, 3.0, 2.0)
    finish(tb, "debris_truck_tailgate", gate_bend)

    for model, s in (("debris_truck_door_l", 1), ("debris_truck_door_r", -1)):
        db = build_door(dm, s)
        box(db, (1.09, s * DOOR_Y, 1.32), (0.03, 0.02, 0.06), piece)   # a torn hinge stub

        def door_bend(p, s=s):
            k = (p.x - DOOR_X0) / (DOOR_X1 - DOOR_X0)
            return crumple(p + Vector((0, s * 0.09 * math.sin(math.pi * k), 0)), 0.012, 4.0, 3.0 + s)
        finish(db, model, door_bend)

    # Wheel: the front right wheel with a sector of its tyre torn off (jagged), the lugs there gone.
    wb = wheel_builder(dm, "single", -1)
    keepb = MeshBuilder()
    for f, slot in wb.faces:
        c = sum((Vector(wb.verts[i]) for i in f), Vector()) / len(f)
        r = math.hypot(c.x, c.z)
        a = math.atan2(c.z, c.x)
        torn = r > 0.30 and -0.5 + 0.12 * math.sin(c.y * 40) < a < 0.45 + 0.1 * math.sin(c.y * 31)
        if torn:
            continue
        ids = [keepb.vertex(wb.verts[i], wb.normals[i], wb.uvs[i], wb.colours[i]) for i in f]
        keepb.face(ids, wb.slots[slot])
    origin = Vector((AXLES[1], -FRONT_Y, R_TYRE))
    finish(keepb, "debris_truck_wheel", lambda p: crumple(p, 0.004, 8.0, 4.0) + origin)

    # Canvas shred: an irregular torn sheet, crumpled, from the right side over the hit.
    cb = MeshBuilder()
    rng = random.Random(9)
    grid = []
    for i in range(7):
        row = []
        for j in range(6):
            x = HIT.x - 0.45 + 0.15 * i + rng.uniform(-0.03, 0.03)
            z = 1.75 + 0.12 * j + rng.uniform(-0.03, 0.03)
            row.append(Vector((x, -TILT_HW, z)))
        grid.append(row)

    def shred_keep(i, j, c):
        edge = i in (0, 5) or j in (0, 4)
        return not (edge and rng.random() < 0.45)
    canvas_grid(cb, grid, cpiece, lambda p: (0, -1, 0), keep=shred_keep)
    finish(cb, "debris_truck_canvas",
           lambda p: crumple(p + Vector((0, 0.18 * math.sin((p.x - HIT.x) * 4) * math.sin((p.z - 1.75) * 3), 0)),
                             0.05, 3.0, 5.0))

    # Jerrycan: dented.
    jb = MeshBuilder()
    jerrycan(jb, piece, Vector((0.0, -0.84, FLOOR_Z)))
    dent = Vector((0.0, -0.84 - 0.17, FLOOR_Z + 0.28))
    finish(jb, "debris_truck_jerrycan",
           lambda p: p + Vector((0, 0.05, -0.01)) * clamp(1 - (p - dent).length / 0.16) ** 2)

    sizes = {"debris_truck_canvas": 512, "debris_truck_jerrycan": 512}
    for model, obj in out.items():
        obj.name = "LOD0"
        common.triangulate_ngons(obj)
        common.unwrap_own([obj], margin_px=6, size=sizes.get(model, 1024))
        for s in common._own_slots(obj):
            common.write_flat_set(model, s, size=sizes.get(model, 1024),
                                  albedo=PLACEHOLDER["canvas"] if s == "canvas_piece" else PLACEHOLDER["body"])
        common.export_glb([obj], os.path.join(common.MODELS, model + ".glb"), max_tris=2000)
        obj.name = model
    common.save_work(MODEL + "_debris")
    return out


# ---------------------------------------------------------------------------------------------- review stills

def preview_setup():
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    sh = scene.display.shading
    sh.light = "STUDIO"
    sh.color_type = "MATERIAL"
    sh.show_shadows = True
    sh.show_cavity = True
    sh.cavity_type = "BOTH"
    scene.display.render_aa = "8"
    scene.view_settings.view_transform = "Standard"
    for mat in bpy.data.materials:
        c = PREVIEW_COLOUR.get(mat.name, (0.5, 0.5, 0.5))
        mat.diffuse_color = (c[0], c[1], c[2], 1.0)
    if "preview_ground" not in bpy.data.objects:
        bpy.ops.mesh.primitive_plane_add(size=80)
        g = bpy.context.active_object
        g.name = "preview_ground"
        gm = bpy.data.materials.new("preview_snow")
        gm.diffuse_color = (0.78, 0.8, 0.84, 1)
        g.data.materials.append(gm)
        # A 1.8 m soldier stand-in for scale, at the right front door.
        bpy.ops.mesh.primitive_cylinder_add(radius=0.2, depth=1.5, location=(1.0, -1.75, 0.75))
        s1 = bpy.context.active_object
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.13, location=(1.0, -1.75, 1.67))
        s2 = bpy.context.active_object
        sm = bpy.data.materials.new("preview_soldier")
        sm.diffuse_color = (0.55, 0.42, 0.3, 1)
        for o in (s1, s2):
            o.data.materials.append(sm)
            o.name = "preview_soldier_" + o.name
    cam = bpy.data.objects.get("preview_cam")
    if cam is None:
        cam = bpy.data.objects.new("preview_cam", bpy.data.cameras.new("preview_cam"))
        scene.collection.objects.link(cam)
    scene.camera = cam
    return cam


def shoot(path, visible, centre, yaw, pitch, dist, lens=50, size=(1600, 1000), soldier=True):
    scene = bpy.context.scene
    cam = preview_setup()
    for o in scene.objects:
        if o.type == "MESH":
            keep = o in visible or o.name == "preview_ground" or (soldier and o.name.startswith("preview_soldier"))
            o.hide_render = not keep
    c = Vector(centre)
    y, p = math.radians(yaw), math.radians(pitch)
    cam.location = c + Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p))) * dist
    cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = lens
    cam.data.clip_end = 500
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = path
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.render.render(write_still=True)
    print("  still", path)


def state_set(objs, state):
    shown = []
    for name, o in objs.items():
        if o.type != "MESH":
            continue
        base = name.replace("_Damaged", "").replace("_Burnt", "")
        if state == "intact":
            ok = name == base
        else:
            suffix = "_Damaged" if state == "damaged" else "_Burnt"
            if name == base:
                ok = (name + suffix) not in objs
            else:
                ok = name.endswith(suffix)
        if ok:
            shown.append(o)
    return shown


def preview_truck(objs):
    views = [("front_left", (0.0, 0, 1.2), 140, 14, 11.5, 50), ("rear_right", (-0.3, 0, 1.2), -40, 16, 11.5, 50),
             ("hit_side_close", (-0.4, -0.9, 1.4), 0, 8, 5.2, 50), ("rear_inside", (-1.6, 0, 1.6), -90, 20, 7.0, 50),
             ("top", (0.0, 0, 1.2), 25, 62, 13.0, 50), ("game", (0.0, 0, 1.0), 30, 38, 38.0, 50),
             ("front_wheel_close", (2.2, -0.75, 0.55), 55, 8, 3.2, 50)]
    for state in ("intact", "damaged", "burnt"):
        shown = state_set(objs, state)
        for name, c, yaw, pitch, dist, lens in views:
            shoot(os.path.join(REVIEW, f"truck_{state}_{name}.png"), shown, c, yaw, pitch, dist, lens)
    # What is left when the pieces come off: engine under the hood, hinge stubs, hubs with sheared studs.
    gone = {"Hood", "Door_L", "Door_R", "Tailgate", "Wheel_L1", "Wheel_R1", "Wheel_R2", "Canvas", "Cargo_Jerrycans"}
    shown = [o for o in state_set(objs, "intact") if o.name not in gone]
    shoot(os.path.join(REVIEW, "truck_pieces_off_front_right.png"), shown, (0.8, 0, 1.0), 50, 18, 9.0)
    shoot(os.path.join(REVIEW, "truck_pieces_off_hub_close.png"), shown, (AXLES[1], -0.75, 0.5), 20, 10, 2.6)
    shoot(os.path.join(REVIEW, "truck_pieces_off_left.png"), shown, (0.0, 0, 1.0), 160, 12, 10.5)


def preview_debris(out):
    x = 0.0
    shown = []
    for model, obj in out.items():
        cos = [v.co for v in obj.data.vertices]
        w = max(p.x for p in cos) - min(p.x for p in cos)
        obj.location = Vector((x + w / 2, 0, 0))
        x += w + 0.5
        shown.append(obj)
    shoot(os.path.join(REVIEW, "pieces_lineup.png"), shown, (x / 2, 0, 0.3), 20, 30, x * 0.95, 50,
          size=(1800, 900), soldier=False)
    shoot(os.path.join(REVIEW, "pieces_lineup_low.png"), shown, (x / 2, 0, 0.3), -160, 12, x * 0.95, 50,
          size=(1800, 900), soldier=False)


if __name__ == "__main__":
    args = common.script_args()
    # Debris first: the truck's sidecar records where each piece starts (DEBRIS_AT).
    debris = build_debris()
    if "--preview" in args:
        preview_debris(debris)
    objs, lod0, empties = build_truck()
    if "--preview" in args:
        preview_truck(objs)
