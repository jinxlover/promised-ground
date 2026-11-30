"""The look test's tracked fighting vehicle (task 6): an invented design, built here from primitives.

Run: blender -b --factory-startup --python tools/blender/build_tank.py [-- --preview [--gpu]]
Writes assets/models/tank.glb and E:\\WinterLine-data\\blender\\tank.blend (previews in ...\\previews\\tank_*.png).

A low infantry fighting vehicle: long shallow glacis, flat deck, sloped sponsons over the tracks, side skirts that
leave the lower road wheels showing, a small faceted turret with an autocannon, smoke launchers, cupola, stowage
basket, rear doors, engine grilles, tools, tow cable, jerry cans, spare track links, small invented faction marks
(a cream wedge and bars, no real insignia). Six dual road wheels a side, front sprocket, rear idler, three return
rollers, individually modelled track links with grousers and guide horns.

Model space: Blender Z up, front = +X, origin on the ground under the hull centre (the exporter turns Z up into the
game's Y up; +X stays +X). Track centres 2.6 m apart (matching Terrain's rut lines), 0.48 m wide.
Nodes: LOD0 -> Hull, TrackL (left = +Y in Blender = -Z in game), TrackR, Turret (pivot on the turret ring) -> Gun
(pivot on the trunnions). Turret and Gun carry only a translation, so later tasks can traverse / elevate them.
Vertex colour: r snow allowance, g dirt, b baked cavity (common.py conventions).
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(__file__))
import common  # noqa: E402
from common import MeshBuilder, box  # noqa: E402

GAUGE = 2.6           # track centre to centre
TRACK_W = 0.48
LINK_PITCH = 0.155
LINK_T = 0.035        # shoe thickness
WHEEL_R = 0.36
WHEEL_X = [-1.95 + 0.78 * i for i in range(6)]
WHEEL_Z = WHEEL_R + LINK_T
SPROCKET = (2.72, 0.74, 0.31)   # x, z, radius (front, raised)
IDLER = (-2.78, 0.6, 0.3)
ROLLERS = [(-1.2, 0.93, 0.09), (0.0, 0.95, 0.09), (1.2, 0.94, 0.09)]
DECK_Z = 1.80
TURRET_PIVOT = Vector((0.45, 0.0, DECK_Z))
GUN_PIVOT_LOCAL = Vector((0.98, 0.0, 0.34))

# Faction A (the attackers in the look test): dark green paint with olive drab canvas; linear tints (the paint
# texture is a bright neutral, so these factors are close to the final colour divided by ~0.6).
PAINT = (0.105, 0.14, 0.06, 1.0)   # task 5: a clearer green that still reads at the wide view
DARK_METAL = (0.30, 0.30, 0.30, 1.0)
RUBBER = (0.07, 0.07, 0.07, 1.0)
CANVAS = (0.20, 0.19, 0.12, 1.0)
MARK = (0.80, 0.72, 0.52, 1.0)   # cream faction marks
RECOG = (0.42, 0.11, 0.035, 1.0)  # dull red-orange recognition diamond on the turret roof (seen from above)
GLASS = (0.04, 0.05, 0.06, 1.0)


def mats():
    return {
        "paint": common.material("paint", PAINT, roughness=1.0, metallic=1.0),
        "steel": common.material("metal", DARK_METAL, roughness=1.0, metallic=1.0),
        "rubber": common.material("leather.rubber", RUBBER, roughness=1.0),
        "canvas": common.material("cloth.canvas", CANVAS, roughness=1.0),
        "mark": common.material("paint.mark", MARK, roughness=1.0, metallic=0.0),
        "glass": common.material("paint.glass", GLASS, roughness=0.15, metallic=0.0),
        "recog": common.material("paint.recog", RECOG, roughness=1.0, metallic=0.0),
    }


def colour_hull(co, n):
    """Snow settles on tops (full allowance up high), dirt rises from the ground, thick on the lower hull."""
    # A vehicle that has been driving: little snow stays on it (patches on flat tops, almost none on the warm
    # engine deck at the rear).
    snow = 0.1 if co.z > 1.1 else 0.05
    if co.x < -1.5 and co.z > 1.7:
        snow = 0.0
    dirt = max(0.0, min(1.0, (1.25 - co.z) / 0.9)) * 0.85
    if n.z > 0.7 and co.z > 1.1:
        dirt *= 0.3
    return (snow, dirt, 1.0, 1.0)


def colour_low(co, n):
    """Running gear: caked with mud and packed snow (snow packs on the up-facing parts of wheels and links)."""
    dirt = max(0.25, min(1.0, (1.4 - co.z) / 1.0))
    snow = 0.55 if n.z > 0.3 else 0.3
    return (snow, dirt, 1.0, 1.0)


# ---------------------------------------------------------------------------------------------- geometry helpers

def loft(builder, sections, mat, matrix=Matrix.Identity(4), colour_fn=colour_hull, bevel=0.018, uv_scale=1.0,
         cap_start=True, cap_end=True):
    """Bridges cross-sections (each a list of 3D points with the same count, going round) into a closed solid with
    chamfered edges and flat faces (welded plate look)."""
    bm = bmesh.new()
    rings = [[bm.verts.new(p) for p in sec] for sec in sections]
    n = len(sections[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            try:
                bm.faces.new((a[i], a[j], b[j], b[i]))
            except ValueError:
                pass
    if cap_start:
        bm.faces.new(list(reversed(rings[0])))
    if cap_end:
        bm.faces.new(rings[-1])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges)
    if bevel > 0:
        sharp = [e for e in bm.edges if e.is_manifold and e.calc_face_angle(0) > math.radians(20)]
        bmesh.ops.bevel(bm, geom=sharp, offset=bevel, segments=1, affect="EDGES", profile=0.5, clamp_overlap=True)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    common.bmesh_into(builder, bm, mat, matrix, uv_scale=uv_scale, colour_fn=colour_fn)
    bm.free()


def cyl(builder, a, b, r, mat, sides=12, colour_fn=colour_hull, caps=True, r2=None, smooth=True):
    """A cylinder from a to b (Vectors) of radius r (r2 at b), smooth sides, flat caps."""
    a, b = Vector(a), Vector(b)
    axis = (b - a)
    length = axis.length
    d = axis.normalized()
    up = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
    u = d.cross(up).normalized()
    v = d.cross(u)
    r2 = r if r2 is None else r2
    ring_a, ring_b = [], []
    circ = 2 * math.pi * r
    for s in range(sides + 1):
        t = 2 * math.pi * s / sides
        nrm = u * math.cos(t) + v * math.sin(t)
        slope = (r - r2) / max(length, 1e-6)
        nn = (nrm + d * slope).normalized()
        pa = a + nrm * r
        pb = b + nrm * r2
        uv_u = circ * s / sides
        if smooth:
            ring_a.append(builder.vertex(pa, nn, (uv_u, 0), colour_fn(pa, nn)))
            ring_b.append(builder.vertex(pb, nn, (uv_u, length), colour_fn(pb, nn)))
        else:
            ring_a.append((pa, pb, nn, uv_u))
    if smooth:
        for s in range(sides):
            builder.face([ring_a[s], ring_a[s + 1], ring_b[s + 1], ring_b[s]], mat)
    else:
        for s in range(sides):
            pa0, pb0, _, u0 = ring_a[s]
            pa1, pb1, _, u1 = ring_a[s + 1]
            fn = ((pa1 - pa0).cross(pb0 - pa0)).normalized()
            if fn.dot(pa0 - a) < 0:
                fn = -fn
            ids = [builder.vertex(p, fn, (uu, vv), colour_fn(p, fn))
                   for p, uu, vv in ((pa0, u0, 0), (pa1, u1, 0), (pb1, u1, length), (pb0, u0, length))]
            builder.face(ids, mat)
    if caps:
        for centre, rad, nrm, rev in ((a, r, -d, True), (b, r2, d, False)):
            ids = []
            for s in range(sides):
                t = 2 * math.pi * s / sides
                p = centre + (u * math.cos(t) + v * math.sin(t)) * rad
                ids.append(builder.vertex(p, nrm, common.box_uv(p, nrm), colour_fn(p, nrm)))
            builder.face(list(reversed(ids)) if rev else ids, mat)


def lathe(builder, profile, mat, matrix, sides=24, colour_fn=colour_low):
    """Revolves a profile of polylines [(radius, axial), ...] round the local Y axis; each polyline is smooth
    inside, corners between polylines are hard. `matrix` places the local frame."""
    nm = matrix.to_3x3().inverted().transposed()
    for line in profile:
        rings = []
        for k, (r, y) in enumerate(line):
            a = line[max(k - 1, 0)]
            b = line[min(k + 1, len(line) - 1)]
            dr, dy = b[0] - a[0], b[1] - a[1]
            # Normal in the (r, y) plane, perpendicular to the profile, pointing away from the axis side.
            nr, ny = dy, -dr
            ln = math.hypot(nr, ny) or 1.0
            nr, ny = nr / ln, ny / ln
            ring = []
            for s in range(sides + 1):
                t = 2 * math.pi * s / sides
                c, si = math.cos(t), math.sin(t)
                p = matrix @ Vector((r * c, y, r * si))
                n = (nm @ Vector((nr * c, ny, nr * si))).normalized()
                ring.append(builder.vertex(p, n, (2 * math.pi * max(r, 0.02) * s / sides, y + r), colour_fn(p, n)))
            rings.append(ring)
        for ra, rb in zip(rings, rings[1:]):
            for s in range(sides):
                quad = [ra[s], ra[s + 1], rb[s + 1], rb[s]]
                p = [Vector(builder.verts[i]) for i in quad]
                geo = (p[2] - p[0]).cross(p[3] - p[1])
                nsum = sum((Vector(builder.normals[i]) for i in quad), Vector())
                builder.face(quad if geo.dot(nsum) >= 0 else list(reversed(quad)), mat)


def mirror_profile(lines):
    """The same profile on the other side of the y = 0 plane (reversed, so normals keep pointing out)."""
    return [[(r, -y) for r, y in reversed(line)] for line in lines]


def place(x, y, z, yaw=0.0, pitch=0.0, roll=0.0):
    return (Matrix.Translation((x, y, z)) @ Matrix.Rotation(yaw, 4, "Z") @ Matrix.Rotation(pitch, 4, "Y")
            @ Matrix.Rotation(roll, 4, "X"))


# ---------------------------------------------------------------------------------------------- hull

def hull_sections():
    """Cross-sections along x: (x, bottom z, fender z, sponson-side top z, deck z, lower half width, fender half
    width, deck half width). Front: lower nose plate then a long shallow upper glacis to the deck."""
    rows = [
        (-3.18, 0.70, 1.12, 1.34, 1.66, 0.98, 1.50, 1.36),
        (-3.08, 0.52, 1.12, 1.40, 1.76, 1.00, 1.56, 1.40),
        (-2.95, 0.48, 1.13, 1.42, DECK_Z, 1.02, 1.58, 1.42),
        (1.05, 0.48, 1.15, 1.42, DECK_Z, 1.02, 1.58, 1.42),
        (2.35, 0.50, 1.16, 1.42, 1.50, 1.02, 1.58, 1.42),
        (3.05, 0.62, 1.16, 1.24, 1.26, 1.02, 1.58, 1.46),
        (3.32, 0.98, 1.10, 1.12, 1.14, 0.98, 1.50, 1.44),
    ]
    out = []
    for x, zb, zf, zs, zt, wl, wf, wd in rows:
        zs = min(zs, zt - 0.02)
        sec = [(-wl, zb), (wl, zb), (wl, zf), (wf, zf), (wf, zs), (wd, zt), (-wd, zt), (-wf, zs), (-wf, zf), (-wl, zf)]
        out.append([Vector((x, y, z)) for y, z in sec])
    return out


def build_hull(m, extra=None):
    b = MeshBuilder()
    loft(b, hull_sections(), m["paint"])
    if extra is not None:
        b.append(extra)
    rng = random.Random(7)

    # Side skirts: four panels a side hanging from the fender, covering the upper wheels and the top track run.
    for side in (1, -1):
        y = side * 1.605
        for i, (x0, x1) in enumerate(((-2.95, -1.55), (-1.5, -0.1), (-0.05, 1.35), (1.4, 2.6))):
            drop = 0.66 + 0.03 * rng.random()
            tilt = rng.uniform(-0.02, 0.02)
            mat = place((x0 + x1) / 2, y, 1.15 - drop / 2, roll=side * (0.05 + tilt))
            box(b, (0, 0, 0), (x1 - x0, 0.022, drop), m["paint"], matrix=mat, bevel=0.006)
            # Bolt strip along the top edge.
            box(b, (0, side * 0.012, drop / 2 - 0.04), (x1 - x0 - 0.06, 0.012, 0.03), m["paint"], matrix=mat)
        # Front mud guard angled down over the sprocket.
        box(b, (0, 0, 0), (0.55, 0.02, 0.32), m["paint"], matrix=place(2.95, y - side * 0.01, 1.02, pitch=0.6), bevel=0.005)

    # Rear plate: two troop doors with hinges and handles, a step, lights.
    for side in (1, -1):
        door = place(-3.13, side * 0.42, 1.12, pitch=-0.07)
        box(b, (0, 0, 0), (0.035, 0.68, 0.86), m["paint"], matrix=door, bevel=0.008)
        for hz in (-0.3, 0.3):
            cyl(b, door @ Vector((-0.03, side * 0.36, hz - 0.07)), door @ Vector((-0.03, side * 0.36, hz + 0.07)), 0.025,
                m["paint"], sides=8)
        box(b, (-0.04, -side * 0.24, 0.05), (0.04, 0.03, 0.14), m["steel"], matrix=door)
        cyl(b, (-3.17, side * 1.22, 1.32), (-3.22, side * 1.22, 1.32), 0.055, m["glass"], sides=10)
        box(b, (-3.17, side * 1.22, 1.32), (0.04, 0.16, 0.14), m["paint"], bevel=0.005)
    box(b, (-3.24, 0, 0.62), (0.18, 1.7, 0.04), m["steel"], bevel=0.006)  # step
    for side in (1, -1):  # rear tow hooks
        box(b, (-3.24, side * 0.75, 0.78), (0.16, 0.08, 0.16), m["steel"], bevel=0.02)

    # Front: tow hooks, headlights with guards, spare track links on the glacis, a splash board.
    for side in (1, -1):
        box(b, (3.33, side * 0.7, 0.9), (0.16, 0.08, 0.16), m["steel"], bevel=0.02)
        hl = Vector((2.92, side * 1.22, 1.32))
        cyl(b, hl, hl + Vector((0.14, 0, -0.02)), 0.07, m["paint"], sides=14)
        cyl(b, hl + Vector((0.14, 0, -0.02)), hl + Vector((0.15, 0, -0.022)), 0.058, m["glass"], sides=14)
        for dy in (-0.09, 0.09):
            box(b, hl + Vector((0.12, dy, 0.05)), (0.26, 0.012, 0.012), m["steel"])
        box(b, hl + Vector((0.24, 0, 0.05)), (0.012, 0.2, 0.012), m["steel"])
    glacis = lambda x: 1.80 + (x - 1.05) * (1.50 - 1.80) / (2.35 - 1.05)  # noqa: E731
    slope = math.atan2(1.80 - 1.50, 2.35 - 1.05)
    for i in range(3):
        x = 1.72 + 0.17 * i
        box(b, (0, 0, 0), (0.15, TRACK_W, 0.035), m["steel"], matrix=place(x, -0.8, glacis(x) + 0.02, pitch=slope), bevel=0.006)
        box(b, (0, 0, 0.026), (0.03, TRACK_W * 0.9, 0.02), m["steel"], matrix=place(x, -0.8, glacis(x) + 0.02, pitch=slope))
    box(b, (0, 0, 0), (0.05, 2.2, 0.16), m["paint"], matrix=place(2.6, 0, glacis(2.6) + 0.03, pitch=slope - 0.9), bevel=0.01)

    # Driver's hatch and periscopes (front left), a second hatch, engine deck grilles and access panels.
    hatch = Vector((1.25, 0.62, DECK_Z))
    cyl(b, hatch, hatch + Vector((0, 0, 0.06)), 0.33, m["paint"], sides=20)
    cyl(b, hatch + Vector((0, 0, 0.06)), hatch + Vector((0, 0, 0.1)), 0.29, m["paint"], sides=20)
    box(b, hatch + Vector((-0.05, 0.0, 0.12)), (0.06, 0.2, 0.04), m["steel"])
    for k, a in enumerate((-0.5, 0.0, 0.5)):
        p = hatch + Vector((0.3 * math.cos(a), 0.3 * math.sin(a), 0.08))
        box(b, (0, 0, 0), (0.06, 0.13, 0.08), m["paint"], matrix=place(p.x, p.y, p.z, yaw=a))
        box(b, (0.031, 0, 0.0), (0.004, 0.1, 0.05), m["glass"], matrix=place(p.x, p.y, p.z, yaw=a))
    cyl(b, (-0.85, -0.7, DECK_Z), (-0.85, -0.7, DECK_Z + 0.05), 0.3, m["paint"], sides=18)
    box(b, (-0.85, -0.7, DECK_Z + 0.07), (0.08, 0.3, 0.03), m["steel"])
    # Engine grilles: slats across a recessed frame at the rear deck.
    box(b, (-2.15, 0.0, DECK_Z + 0.015), (1.1, 1.9, 0.03), m["paint"], bevel=0.008)
    for i in range(14):
        x = -2.62 + i * 0.072
        box(b, (x, 0.47, DECK_Z + 0.04), (0.035, 0.82, 0.02), m["steel"])
        box(b, (x, -0.47, DECK_Z + 0.04), (0.035, 0.82, 0.02), m["steel"])
    for x0 in (-1.45, -0.2):
        box(b, (x0, 0.55, DECK_Z + 0.012), (0.7, 0.5, 0.024), m["paint"], bevel=0.006)
        for dx in (-0.3, 0.3):
            for dy in (-0.2, 0.2):
                cyl(b, (x0 + dx, 0.55 + dy, DECK_Z + 0.024), (x0 + dx, 0.55 + dy, DECK_Z + 0.036), 0.015, m["steel"], sides=6)
    # Exhaust on the right sponson with a heat shield.
    box(b, (-1.6, -1.5, 1.52), (0.5, 0.12, 0.16), m["steel"], bevel=0.02)
    for i in range(6):
        box(b, (-1.8 + i * 0.08, -1.57, 1.52), (0.04, 0.01, 0.15), m["paint"])

    # Stowage: jerry cans at the rear corners, a toolbox on the left fender, shovel and crowbar on the right.
    for side in (1, -1):
        for k in range(2):
            c = Vector((-2.92 + k * 0.0, side * (1.18 - 0.0), DECK_Z - 0.18 + 0.0))
            can = place(-2.85 + k * 0.36, side * 1.4, 1.34, yaw=math.pi / 2)
            box(b, (0, 0, 0.18), (0.34, 0.16, 0.46), m["paint"], matrix=can, bevel=0.025)
            box(b, (0, 0, 0.18), (0.36, 0.06, 0.42), m["paint"], matrix=can, bevel=0.01)
            box(b, (0.1, 0, 0.43), (0.08, 0.04, 0.05), m["paint"], matrix=can)
        box(b, (-2.75, side * 1.4, 1.27), (0.85, 0.24, 0.02), m["steel"])
    box(b, (0.4, 1.45, 1.53), (1.1, 0.24, 0.24), m["paint"], bevel=0.02)
    for dx in (-0.35, 0.35):
        box(b, (0.4 + dx, 1.58, 1.58), (0.06, 0.02, 0.05), m["steel"])
    cyl(b, (-0.2, -1.45, 1.56), (0.9, -1.45, 1.56), 0.022, m["paint"], sides=8)
    box(b, (1.05, -1.45, 1.56), (0.3, 0.2, 0.025), m["steel"], bevel=0.004)
    cyl(b, (-0.9, -1.38, 1.6), (0.6, -1.38, 1.6), 0.016, m["steel"], sides=6)
    # Tow cable looped along the left sponson side.
    pts = [Vector((x, 1.585, 1.36 + 0.04 * math.sin(x * 2.4))) for x in [-2.5 + 0.12 * i for i in range(36)]]
    common.tube(b, pts, [0.018] * len(pts), m["steel"], 6, uv_scale=4.0, colour_fn=lambda co, d, t: colour_hull(co, d))
    for x in (-2.55, 1.75):
        box(b, (x, 1.585, 1.36), (0.08, 0.05, 0.07), m["steel"])
        box(b, (x + (0.1 if x < 0 else -0.1), 1.585, 1.36), (0.14, 0.04, 0.04), m["steel"])
    # Tarp roll on the right rear deck.
    cyl(b, (-1.9, -1.15, DECK_Z + 0.15), (-0.7, -1.15, DECK_Z + 0.15), 0.15, m["canvas"], sides=14)
    for x in (-1.6, -1.0):
        cyl(b, (x, -1.15, DECK_Z + 0.15), (x + 0.04, -1.15, DECK_Z + 0.15), 0.157, m["rubber"], sides=14)
    # Faction marks: a cream wedge and two bars on the left front of the hull, a small plate number box.
    mark_m = place(3.08, 0.9, 1.255, pitch=-(math.pi / 2 - math.atan2(0.27, 0.7)))
    wedge(b, m["mark"], place(1.6, 1.0, glacis(1.6) + 0.004, pitch=slope), 0.22)
    for k in range(2):
        box(b, (0, 0, 0), (0.05, 0.2, 0.002), m["mark"], matrix=place(1.6 + 0.2 + 0.07 * k, -1.0, glacis(1.6 + 0.2 + 0.07 * k) + 0.004, pitch=slope))
    del mark_m
    obj = b.build("Hull")
    return obj


def wedge(b, mat, matrix, size):
    """A hollow forward-pointing wedge (chevron) mark, thin, lying in the local XY plane."""
    w = size
    outer = [Vector((w * 0.6, 0, 0)), Vector((-w * 0.4, w * 0.5, 0)), Vector((-w * 0.4, -w * 0.5, 0))]
    inner = [Vector((w * 0.3, 0, 0)), Vector((-w * 0.25, w * 0.29, 0)), Vector((-w * 0.25, -w * 0.29, 0))]
    n = (matrix.to_3x3() @ Vector((0, 0, 1))).normalized()
    ids_o = [b.vertex(matrix @ p, n, (p.x, p.y), (0.6, 0.1, 1, 1)) for p in outer]
    ids_i = [b.vertex(matrix @ p, n, (p.x, p.y), (0.6, 0.1, 1, 1)) for p in inner]
    for i in range(3):
        j = (i + 1) % 3
        b.face([ids_o[i], ids_o[j], ids_i[j], ids_i[i]], mat)


# ---------------------------------------------------------------------------------------------- running gear

def wheel_profile(r):
    """Dual road wheel (two discs with a gap for the guide horns): rubber tyres, dished steel discs, a hub.
    Lines are written for the +y disc so each normal (direction turned by -90 degrees in (r, y)) points out of the
    solid; the -y disc is the mirror image."""
    hw = 0.1   # one disc's width
    gap = 0.07
    tyre = r - 0.055
    y0 = gap / 2
    y1 = gap / 2 + hw
    plus = [
        [(tyre, y0), (r - 0.012, y0), (r, y0 + 0.015), (r, y1 - 0.015), (r - 0.012, y1), (tyre, y1)],
        [(tyre, y1), (tyre - 0.02, y1 + 0.01), (0.16, y1 + 0.035), (0.11, y1 + 0.035)],
        [(0.11, y1 + 0.035), (0.10, y1 + 0.075), (0.0, y1 + 0.08)],
        [(0.08, y0), (tyre, y0)],
    ]
    return plus + mirror_profile(plus)


def part(builder, name, origin):
    """Builds a part object whose origin (pivot) is at `origin` (model space): the geometry is moved so the node
    carries only that translation. The origin is kept for colouring (world height) and the vehicle sidecar."""
    obj = builder.build(name)
    obj.data.transform(Matrix.Translation(-Vector(origin)))
    obj.location = Vector(origin)
    obj["origin"] = list(origin)
    return obj


def build_track(m, side, arms):
    """One side's running gear as separately turning parts: road wheels Wheel_<S>1..6 (rear to front), sprocket
    Wheel_<S>7, idler Wheel_<S>8, return rollers Wheel_<S>9..11, each with its pivot on its axle; and the track
    links Link_<S><k> (pivot at the link's centre on the loop) under an empty Track<S>. Suspension arms go into
    `arms` (the hull). Returns (track empty, wheels, links, wheel radii by name)."""
    s = "L" if side > 0 else "R"
    yc = side * GAUGE / 2
    wheels, radii = [], {}

    def frame(x, z):
        return Matrix.Translation((x, yc, z))

    for i, x in enumerate(WHEEL_X):
        b = MeshBuilder()
        lathe(b, wheel_profile(WHEEL_R), m["paint"], frame(x, WHEEL_Z), sides=22)
        band = [[(WHEEL_R - 0.05, 0.035), (WHEEL_R + 0.002, 0.047), (WHEEL_R + 0.002, 0.123), (WHEEL_R - 0.05, 0.135)]]
        lathe(b, band + mirror_profile(band), m["rubber"], frame(x, WHEEL_Z), sides=22)
        for k in range(6):  # hub bolts
            a = 2 * math.pi * k / 6
            p = frame(x, WHEEL_Z) @ Vector((0.075 * math.cos(a), side * 0.22, 0.075 * math.sin(a)))
            cyl(b, p, p + Vector((0, side * 0.02, 0)), 0.012, m["steel"], sides=6, colour_fn=colour_low)
        name = f"Wheel_{s}{i + 1}"
        wheels.append(part(b, name, (x, yc, WHEEL_Z)))
        radii[name] = WHEEL_R + LINK_T
        # Suspension arm to the hull (does not turn).
        box(arms, (0.16, -side * 0.2, 0.08), (0.42, 0.08, 0.1), m["paint"], matrix=frame(x, WHEEL_Z),
            colour=colour_low(Vector((0, 0, 0.5)), Vector((0, 0, 1))))

    # Sprocket (front): toothed rings either side of the guide gap, with a hub.
    sx, sz, sr = SPROCKET
    b = MeshBuilder()
    sprocket = [[(0.1, 0.04), (sr - 0.07, 0.04)], [(sr - 0.07, 0.04), (sr - 0.07, 0.16)],
                [(sr - 0.07, 0.16), (0.12, 0.18), (0.0, 0.2)]]
    lathe(b, sprocket + mirror_profile(sprocket), m["paint"], frame(sx, sz), sides=20)
    for sgn in (-1, 1):
        for k in range(12):
            a = 2 * math.pi * (k + 0.5) / 12
            c = frame(sx, sz) @ Vector(((sr - 0.03) * math.cos(a), sgn * 0.1, (sr - 0.03) * math.sin(a)))
            box(b, (0, 0, 0), (0.07, 0.11, 0.06), m["steel"], matrix=Matrix.Translation(c) @ Matrix.Rotation(-a, 4, "Y"), bevel=0.01)
    cyl(b, frame(sx, sz) @ Vector((0, -side * 0.25, 0)), frame(sx, sz) @ Vector((0, side * 0.25, 0)), 0.09, m["paint"], sides=12,
        colour_fn=colour_low)
    wheels.append(part(b, f"Wheel_{s}7", (sx, yc, sz)))
    radii[f"Wheel_{s}7"] = sr + LINK_T / 2
    # Idler (rear): a plain dual wheel.
    ix, iz, ir = IDLER
    b = MeshBuilder()
    lathe(b, wheel_profile(ir), m["paint"], frame(ix, iz), sides=20)
    wheels.append(part(b, f"Wheel_{s}8", (ix, yc, iz)))
    radii[f"Wheel_{s}8"] = ir + LINK_T / 2
    # Return rollers.
    for k, (rx, rz, rr) in enumerate(ROLLERS):
        b = MeshBuilder()
        lathe(b, [[(0.0, -0.13), (rr - 0.01, -0.13), (rr, -0.12), (rr, 0.12), (rr - 0.01, 0.13), (0.0, 0.13)]], m["rubber"],
              frame(rx, rz), sides=12)
        cyl(b, frame(rx, rz) @ Vector((0, -side * 0.24, 0)), frame(rx, rz) @ Vector((0, 0, 0)), 0.04, m["paint"], sides=8,
            colour_fn=colour_low)
        name = f"Wheel_{s}{9 + k}"
        wheels.append(part(b, name, (rx, yc, rz)))
        radii[name] = rr + LINK_T / 2

    # Track path: a closed loop (x, z) round the wheels; links every LINK_PITCH along it, each its own part.
    path = track_path()
    total = sum((path[(i + 1) % len(path)] - path[i]).length for i in range(len(path)))
    count = int(total / LINK_PITCH)
    step = total / count
    links = []
    for k in range(count):
        p, t = sample_loop(path, k * step + step / 2)
        n = Vector((t.y, -t.x))  # outward normal of the loop (counter-clockwise in (x, z))
        # Links lie with their outer face along n; build the link in a local frame (u along, v across, w out).
        u = Vector((t.x, 0, t.y))
        w = Vector((n.x, 0, n.y))
        v = Vector((0, -1, 0))  # keeps (u, v, w) right-handed so the boxes keep their winding
        mat = Matrix((
            (u.x, v.x, w.x, p.x),
            (u.y, v.y, w.y, yc),
            (u.z, v.z, w.z, p.y),
            (0, 0, 0, 1)))
        b = MeshBuilder()
        link(b, m, mat)
        links.append(part(b, f"Link_{s}{k}", (p.x, yc, p.y)))
    empty = bpy.data.objects.new(f"Track{s}", None)
    bpy.context.scene.collection.objects.link(empty)
    track = {"side": s, "z": -yc, "pitch": step, "links": count, "length": total,
             "loop": [[round(q.x, 5), round(q.y, 5)] for q in path]}
    return empty, wheels, links, radii, track


def link(b, m, mat):
    lc = colour_low
    c = lambda: lc(mat @ Vector((0, 0, 0)), (mat.to_3x3() @ Vector((0, 0, 1))))  # noqa: E731
    col = c()
    # Shoe plate.
    box(b, (0, 0, -LINK_T / 2), (LINK_PITCH * 0.86, TRACK_W, LINK_T), m["steel"], matrix=mat, colour=col, bevel=0.006, uv_scale=2.0)
    # Grouser bar across the outer face.
    box(b, (0.02, 0, 0.012), (0.03, TRACK_W * 0.92, 0.024), m["steel"], matrix=mat, colour=col, uv_scale=2.0)
    # Rubber pad inside the outer face halves (gives the dark/light pattern seen from above).
    box(b, (-0.035, TRACK_W * 0.25, 0.006), (0.05, TRACK_W * 0.38, 0.012), m["rubber"], matrix=mat, colour=col)
    box(b, (-0.035, -TRACK_W * 0.25, 0.006), (0.05, TRACK_W * 0.38, 0.012), m["rubber"], matrix=mat, colour=col)
    # Guide horn on the inner face, end connectors.
    box(b, (0, 0, -LINK_T - 0.04), (0.07, 0.05, 0.08), m["steel"], matrix=mat, colour=col, bevel=0.008)
    for sgn in (-1, 1):
        box(b, (LINK_PITCH * 0.46, sgn * (TRACK_W / 2 - 0.03), -LINK_T / 2), (0.05, 0.05, LINK_T * 1.3), m["steel"], matrix=mat, colour=col)


def track_path():
    """The track's centre loop (shoe mid-plane) in (x, z), clockwise when seen from +Y (top run going forward)."""
    half = LINK_T / 2
    pts = []

    def arc(cx, cz, r, a0, a1, n):
        for i in range(n + 1):
            a = a0 + (a1 - a0) * i / n
            pts.append(Vector((cx + r * math.cos(a), cz + r * math.sin(a))))

    # Bottom run under the road wheels (rear to front), up round the sprocket, back along the top over the
    # rollers (sagging between them), down round the idler.
    first, last = WHEEL_X[0], WHEEL_X[-1]
    pts.append(Vector((first - 0.25, half)))
    for x in WHEEL_X:
        pts.append(Vector((x, half)))
    sx, sz, sr = SPROCKET
    rr = sr + half
    # Tangent from the last wheel's bottom to the sprocket: approximate with an arc from below.
    arc(sx, sz, rr, -math.pi / 2 - 0.55, math.pi / 2, 28)
    top = [Vector((sx - 0.05, sz + rr))]
    xs = [r[0] for r in ROLLERS][::-1]
    prev_x, prev_z = sx, sz + rr
    for rx, rz, rad in reversed(ROLLERS):
        zt = rz + rad + half
        mid = ((prev_x + rx) / 2, min(prev_z, zt) - 0.03)
        top.append(Vector(mid))
        top.append(Vector((rx, zt)))
        prev_x, prev_z = rx, zt
    ix, iz, ir = IDLER
    irr = ir + half
    top.append(Vector(((prev_x + ix) / 2, min(prev_z, iz + irr) - 0.03)))
    pts.extend(top)
    arc(ix, iz, irr, math.pi / 2, math.pi * 1.5 - 0.35, 24)
    del xs
    return pts


def sample_loop(path, s):
    n = len(path)
    for i in range(n):
        a = path[i]
        b = path[(i + 1) % n]
        seg = (b - a).length
        if s <= seg or i == n - 1:
            t = (b - a).normalized()
            return a + (b - a) * min(s / max(seg, 1e-9), 1.0), t
        s -= seg
    return path[0], (path[1] - path[0]).normalized()


# ---------------------------------------------------------------------------------------------- turret and gun

def turret_sections():
    """Turret cross-sections along local x: (x, base half width, shoulder half width, top half width, z bottom,
    z shoulder, z top)."""
    rows = [
        (-1.12, 0.62, 0.66, 0.56, 0.06, 0.22, 0.56),
        (-0.95, 0.80, 0.86, 0.66, 0.0, 0.22, 0.6),
        (0.45, 0.92, 0.96, 0.66, 0.0, 0.24, 0.62),
        (0.88, 0.70, 0.74, 0.46, 0.02, 0.22, 0.56),
        (1.02, 0.40, 0.42, 0.30, 0.06, 0.22, 0.46),
    ]
    out = []
    for x, wb, ws, wt, zb, zs, zt in rows:
        sec = [(-wb, zb), (wb, zb), (ws, zs), (wt, zt), (-wt, zt), (-ws, zs)]
        out.append([Vector((x, y, z)) for y, z in sec])
    return out


def build_turret(m):
    b = MeshBuilder()
    # Built in turret-local space (pivot at the origin); colours use world height.
    off = Matrix.Translation(TURRET_PIVOT)

    def colour_t(co, n):
        return colour_hull(co + TURRET_PIVOT, n)

    loft(b, turret_sections(), m["paint"], colour_fn=colour_t)
    # Ring collar.
    lathe(b, [[(0.86, -0.04), (0.9, -0.02), (0.9, 0.04), (0.86, 0.06)]], m["paint"], Matrix.Rotation(math.pi / 2, 4, "X"),
          sides=32, colour_fn=colour_t)
    # Commander's cupola (left rear) with periscopes and an open-able hatch, gunner's hatch right.
    cup = Vector((-0.35, 0.42, 0.6))
    cyl(b, cup, cup + Vector((0, 0, 0.14)), 0.33, m["paint"], sides=22, colour_fn=colour_t)
    cyl(b, cup + Vector((0, 0, 0.14)), cup + Vector((0, 0, 0.19)), 0.29, m["paint"], sides=22, colour_fn=colour_t, r2=0.26)
    box(b, cup + Vector((0.0, 0.0, 0.21)), (0.05, 0.22, 0.03), m["steel"])
    for k in range(6):
        a = 2 * math.pi * k / 6 + 0.3
        p = cup + Vector((0.31 * math.cos(a), 0.31 * math.sin(a), 0.08))
        box(b, (0, 0, 0), (0.05, 0.12, 0.07), m["paint"], matrix=place(p.x, p.y, p.z, yaw=a), colour=colour_t(p, Vector((0, 0, 1))))
        box(b, (0.026, 0, 0), (0.004, 0.09, 0.045), m["glass"], matrix=place(p.x, p.y, p.z, yaw=a))
    gh = Vector((-0.2, -0.42, 0.62))
    cyl(b, gh, gh + Vector((0, 0, 0.06)), 0.27, m["paint"], sides=18, colour_fn=colour_t)
    box(b, gh + Vector((0, 0, 0.08)), (0.05, 0.2, 0.03), m["steel"])
    # Gunner's sight box on the roof, front right, with a glass window and armoured doors.
    box(b, (0.55, -0.42, 0.72), (0.32, 0.26, 0.22), m["paint"], bevel=0.02, colour=(1, 0.1, 1, 1))
    box(b, (0.715, -0.42, 0.72), (0.01, 0.2, 0.13), m["glass"])
    for dy in (-0.115, 0.115):
        box(b, (0.69, -0.42 + dy, 0.72), (0.06, 0.012, 0.16), m["paint"])
    # Smoke launchers: three tubes each side on the front cheeks, angled out and up.
    for side in (1, -1):
        base = Vector((0.55, side * 0.86, 0.3))
        box(b, base, (0.32, 0.12, 0.2), m["paint"], bevel=0.015)
        for k in range(3):
            p = base + Vector((-0.1 + 0.1 * k, side * 0.02, 0.06))
            d = Vector((0.55, side * 0.6, 0.6)).normalized()
            cyl(b, p, p + d * 0.24, 0.04, m["paint"], sides=10, colour_fn=colour_t)
            cyl(b, p + d * 0.24, p + d * 0.245, 0.032, m["steel"], sides=10, colour_fn=colour_t)
    # Rear stowage basket: a tube frame with a canvas bundle and a rope.
    frame = []
    for side in (1, -1):
        frame.append([Vector((-0.95, side * 0.72, 0.25)), Vector((-1.38, side * 0.7, 0.25)), Vector((-1.4, side * 0.55, 0.25)),
                      Vector((-1.4, 0, 0.25))])
        common.tube(b, [Vector((-0.95, side * 0.72, 0.5)), Vector((-1.38, side * 0.7, 0.5)), Vector((-1.4, side * 0.55, 0.5)),
                        Vector((-1.4, 0, 0.5))], [0.016] * 4, m["paint"], 6)
        for x in (-1.1, -1.38):
            cyl(b, (x, side * 0.7, 0.24), (x, side * 0.7, 0.5), 0.014, m["paint"], sides=6, colour_fn=colour_t)
    for pts in frame:
        common.tube(b, pts, [0.016] * 4, m["paint"], 6)
    box(b, (-1.17, 0, 0.27), (0.42, 1.36, 0.03), m["steel"])
    bundle = MeshBuilder()
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=3, use_grid_fill=True)
    rng = random.Random(3)
    for v in bm.verts:
        v.co = Vector((v.co.x * 0.4, v.co.y * 1.25, v.co.z * 0.22))
        v.co += Vector((rng.uniform(-1, 1) * 0.015, rng.uniform(-1, 1) * 0.02, rng.uniform(-1, 1) * 0.015))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.03, segments=1, affect="EDGES", clamp_overlap=True)
    common.bmesh_into(bundle, bm, m["canvas"], Matrix.Translation((-1.17, 0, 0.4)), colour_fn=colour_t, smooth=False)
    bm.free()
    b.append(bundle)
    # Antennas with bases.
    for y in (0.62, -0.62):
        cyl(b, (-0.85, y, 0.6), (-0.85, y, 0.68), 0.04, m["paint"], sides=10, colour_fn=colour_t)
        cyl(b, (-0.85, y, 0.68), (-0.87, y, 2.4 if y > 0 else 1.6), 0.007, m["steel"], sides=5, colour_fn=colour_t, caps=False)
    # Marks: a cream wedge on each turret side and the turret number bars.
    for side in (1, -1):
        y = side * 0.955
        ang = math.atan2(0.04, 0.02)
        mat = Matrix.Translation((0.1, side * 0.962, 0.12)) @ Matrix.Rotation(-side * math.pi / 2, 4, "X")
        wedge(b, m["mark"], mat, 0.2)
        for k in range(3):
            box(b, (0, 0, 0), (0.035, 0.004, 0.13), m["mark"], matrix=Matrix.Translation((-0.25 + 0.07 * k, side * 0.96, 0.12)))
        del ang
    # Recognition diamond on the roof between the hatches (reads from above, where the player's camera is).
    box(b, (0, 0, 0), (0.4, 0.4, 0.006), m["recog"], matrix=place(-0.12, 0.0, 0.616, yaw=math.pi / 4))
    obj = b.build("Turret")
    del off
    return obj


def build_gun(m):
    """Autocannon (about 30 mm) with a mantlet, a coaxial machine gun and a muzzle brake; local origin = trunnions."""
    b = MeshBuilder()

    def colour_g(co, n):
        return colour_hull(co + TURRET_PIVOT + GUN_PIVOT_LOCAL, n)

    mant = [[Vector((x, y, z)) for y, z in ((-0.3, -0.16), (0.3, -0.16), (0.32, 0.12), (-0.32, 0.12))] for x in (-0.05, 0.16)]
    mant.append([Vector((0.26, y * 0.7, z * 0.7)) for y, z in ((-0.3, -0.16), (0.3, -0.16), (0.32, 0.12), (-0.32, 0.12))])
    loft(b, mant, m["paint"], colour_fn=colour_g, bevel=0.015)
    cyl(b, (0.24, 0.0, 0.0), (0.85, 0.0, 0.0), 0.075, m["paint"], sides=16, colour_fn=colour_g)  # barrel jacket
    cyl(b, (0.85, 0.0, 0.0), (0.92, 0.0, 0.0), 0.075, m["paint"], sides=16, colour_fn=colour_g, r2=0.045)
    cyl(b, (0.92, 0.0, 0.0), (2.55, 0.0, 0.0), 0.042, m["paint"], sides=14, colour_fn=colour_g, r2=0.036)
    cyl(b, (2.55, 0.0, 0.0), (2.75, 0.0, 0.0), 0.055, m["steel"], sides=14, colour_fn=colour_g)
    for k in range(4):  # muzzle brake ports
        x = 2.59 + 0.045 * k
        box(b, (x, 0.0, 0.0), (0.02, 0.12, 0.03), m["glass"])
    cyl(b, (0.2, -0.22, -0.05), (0.62, -0.22, -0.05), 0.022, m["steel"], sides=8, colour_fn=colour_g)  # coax
    box(b, (0.22, -0.22, -0.05), (0.1, 0.07, 0.07), m["paint"], bevel=0.01)
    return b.build("Gun")


# ---------------------------------------------------------------------------------------------- collision and sidecar

def game(v):
    """Blender model space (Z up) to game space (Y up): x stays, game y = blender z, game z = -blender y."""
    return [round(v[0], 4), round(v[2], 4), round(-v[1], 4)]


def gbox(node, centre, size, pitch=0.0, origin=(0, 0, 0)):
    """A collision box for the sidecar, written in the node's own frame (game axes): `centre` and full `size` in
    Blender model space, `pitch` about Blender Y (nose down positive, as place()); `origin` is the node's pivot."""
    c = Vector(centre) - Vector(origin)
    q = Matrix.Rotation(pitch, 4, "Y").to_quaternion()
    # Rotation about Blender Y = rotation about game -Z: quaternion (x, y, z) -> (x, z, -y).
    return {"node": node, "centre": game(c), "half": [round(size[0] / 2, 4), round(size[2] / 2, 4), round(size[1] / 2, 4)],
            "rotation": [round(q.x, 6), round(q.z, 6), round(-q.y, 6), round(q.w, 6)]}


def collision():
    """Simple shapes ragdolls and dropped rifles hit (task 5): lower hull, upper hull and sponsons, the glacis, the
    running gear each side (skirts down to near the ground), the turret with its basket, the gun barrel."""
    boxes = [
        gbox("Hull", (-1.06, 0, 0.84), (4.24, 2.04, 0.72)),           # lower hull, rear and middle
        gbox("Hull", (-0.65, 0, 1.48), (5.1, 3.0, 0.64)),             # upper hull over the sponsons, flat deck at 1.80
        gbox("Hull", (2.2, 0, 0.82), (2.3, 2.04, 0.6)),               # nose under the glacis
    ]
    slope = math.atan2(1.80 - 1.14, 3.32 - 1.05)
    mid = Vector(((1.05 + 3.32) / 2, 0, (1.80 + 1.14) / 2))
    down = Vector((math.sin(slope), 0, -math.cos(slope))) * 0.28  # the box's top face lies on the glacis
    boxes.append(gbox("Hull", mid + down, (2.36, 2.9, 0.56), pitch=slope))
    for side in (1, -1):
        yc = side * GAUGE / 2
        boxes.append(gbox("Hull", (0.0, yc + side * 0.05, 0.6), (6.3, 0.62, 1.04)))  # tracks and skirts, z 0.08..1.12
    boxes.append(gbox("Turret", TURRET_PIVOT + Vector((-0.05, 0, 0.31)), (2.14, 1.84, 0.62), origin=TURRET_PIVOT))
    boxes.append(gbox("Turret", TURRET_PIVOT + Vector((-1.17, 0, 0.38)), (0.46, 1.44, 0.28), origin=TURRET_PIVOT))
    gun = TURRET_PIVOT + GUN_PIVOT_LOCAL
    boxes.append(gbox("Gun", gun + Vector((1.45, 0, 0)), (2.6, 0.14, 0.14), origin=gun))
    return boxes


def contacts():
    """Points that rest on the ground: the bottom run of each track under the road wheels (game space)."""
    pts = []
    for z in (-GAUGE / 2, GAUGE / 2):
        for dz in (-0.2, 0.2):
            for i in range(9):
                pts.append([round(-2.2 + 0.55 * i, 3), 0.0, round(z + dz, 3)])
    return pts


# ---------------------------------------------------------------------------------------------- build

def build():
    common.reset_scene()
    m = mats()
    arms = MeshBuilder()
    sides = [build_track(m, side, arms) for side in (1, -1)]
    hull = build_hull(m, arms)
    turret = build_turret(m)
    gun = build_gun(m)
    hull["origin"] = [0.0, 0.0, 0.0]
    turret["origin"] = list(TURRET_PIVOT)
    gun["origin"] = list(TURRET_PIVOT + GUN_PIVOT_LOCAL)
    wheels = [w for sd in sides for w in sd[1]]
    links = [k for sd in sides for k in sd[2]]
    meshes = [hull, turret, gun] + wheels + links
    # Snow / dirt allowance from where each vertex ends up (boxes are built with a default colour that would let snow
    # settle everywhere), then the baked cavity, then worn paint on the hull, turret and gun edges.
    low = set(wheels + links)
    for obj in meshes:
        fn = colour_low if obj in low else colour_hull
        origin = Vector(obj["origin"])
        col = obj.data.color_attributes["Col"]
        for v in obj.data.vertices:
            r, g, _, _ = fn(v.co + origin, v.normal)
            col.data[v.index].color = (r, g, 1.0, 1.0)
        if obj not in set(links):
            common.bake_cavity(obj, rays=10, distance=0.5)
        else:
            for v in obj.data.vertices:  # links are tiny: a fixed half-open cavity
                c = col.data[v.index].color
                col.data[v.index].color = (c[0], c[1], 0.7, 1.0)
        if obj in (hull, turret, gun):
            common.edge_wear(obj, origin, seed=len(obj.name))
    lod0 = bpy.data.objects.new("LOD0", None)
    bpy.context.scene.collection.objects.link(lod0)
    hull.parent = lod0
    turret.parent = hull
    gun.parent = turret
    turret.location = TURRET_PIVOT
    gun.location = GUN_PIVOT_LOCAL
    empties = []
    for empty, ws, ls, _, _ in sides:
        empty.parent = lod0
        empties.append(empty)
        for w in ws:
            w.parent = lod0
        for k in ls:
            k.parent = empty
    path = os.path.join(common.MODELS, "tank.glb")
    common.export_parts_glb(lod0, meshes + empties, path, max_tris=80000)
    radii = {}
    for sd in sides:
        radii.update(sd[3])
    common.write_json("tank.vehicle.json", {
        "kind": "tracked",
        "sink": 0.05,
        "contacts": contacts(),
        "wheels": {k: round(v, 4) for k, v in radii.items()},
        "wheel_side": {k: ("L" if k[6] == "L" else "R") for k in radii},
        "tracks": [sd[4] for sd in sides],
        "turret": "Turret", "gun": "Gun",
        "muzzle": game(Vector((2.78, 0, 0))),
        "exhaust": [game(Vector((-1.6, -1.62, 1.52)))],
        "exhaust_dir": game(Vector((0, -1, 0.3))),
        "collision": collision(),
    })
    common.save_work("tank")
    return meshes


if __name__ == "__main__":
    args = common.script_args()
    parts = build()
    if "--preview" in args:
        import preview
        dev = "GPU" if "--gpu" in args else "CPU"
        preview.render(parts, os.path.join(common.PREVIEWS, "tank_three_quarter.png"), size=1000, width=1500, samples=48,
                       pitch=32, yaw=-38, distance=13, device=dev, lens=50)
        preview.render(parts, os.path.join(common.PREVIEWS, "tank_game.png"), size=900, width=1400, samples=48, pitch=40,
                       yaw=180 - 15, distance=55, device=dev, lens=85)
        preview.render(parts, os.path.join(common.PREVIEWS, "tank_close.png"), size=1000, width=1500, samples=64, pitch=14,
                       yaw=150, distance=6.0, device=dev, lens=50, focus=(1.4, 1.4, 0.6))
        preview.render(parts, os.path.join(common.PREVIEWS, "tank_front.png"), size=1000, width=1500, samples=48, pitch=22,
                       yaw=120, distance=11, device=dev, lens=50)
        preview.render(parts, os.path.join(common.PREVIEWS, "tank_rear.png"), size=900, width=1400, samples=48, pitch=28,
                       yaw=125, distance=12, device=dev, lens=50)
