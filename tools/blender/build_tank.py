"""The look test's main battle tank, built here from primitives.

Run: blender -b --factory-startup --python tools/blender/build_tank.py [-- --preview [--gpu]]
Writes assets/models/tank.glb and E:\\WinterLine-data\\blender\\tank.blend (previews in ...\\previews\\tank_*.png).

Based on a real counterpart for logical sense (user rule 2026-11-30: real counterparts, minute details changed): a
Soviet-pattern 125 mm main battle tank of the T-72 family (public figures only: about 6.9 m hull, 9.5-9.7 m with the
gun forward, 2.2 m to the turret roof, 0.49 m ground clearance, 0.58 m tracks; six large road wheels and three return
rollers a side, idler at the front, drive sprocket at the rear; three crew: driver centre front, gunner left of the
gun, commander right under a cupola with a 12.7 mm machine gun; coaxial 7.62 mm machine gun right of the main gun;
low rounded cast turret in the middle of the hull; engine at the rear under a grilled deck, exhaust out of the left
side above the track; smoke grenade launchers on the turret front; fender stowage; rubber side skirts over the upper
running gear). Nothing copied: no one's models, drawings, textures or game assets; dimensions and layout only.
Our own (deliberately different): track centres 2.6 m apart (the game's rut lines) so it is a little narrower;
a faceted turret outline; a shallower glacis; four smoke tubes a side; fender boxes, turret-rear bin and canvas, deck
panels, lights and periscopes of our own shapes; no rear fuel drums, unditching log or searchlight; the snorkel on the
turret rear; our faction's cream wedge marks and red-orange recognition diamond (no real names or insignia).

Model space: Blender Z up, front = +X, left = +Y, origin on the ground under the hull centre (the exporter turns Z up
into the game's Y up; +X stays +X).
Nodes: LOD0 -> Hull -> Turret (pivot on the turret ring) -> Gun (pivot on the trunnions); LOD0 -> Wheel_L1..11 /
Wheel_R1..11 (road wheels 1..6 rear to front, sprocket 7 at the rear, idler 8 at the front, return rollers 9-11);
LOD0 -> TrackL / TrackR (empties) -> Link_L0..n / Link_R0..n. Turret and Gun carry only a translation.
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

GAUGE = 2.6           # track centre to centre (the terrain's rut lines; the real tank is about 2.8)
TRACK_W = 0.58
LINK_PITCH = 0.15
LINK_T = 0.035        # shoe thickness
WHEEL_R = 0.375       # 750 mm road wheels
WHEEL_HW = 0.15       # one disc's width
WHEEL_GAP = 0.09      # between the two discs (guide horns run in it)
WHEEL_X = [-2.06 + 0.824 * i for i in range(6)]
WHEEL_Z = WHEEL_R + LINK_T
SPROCKET = (-3.02, 0.66, 0.32)  # x, z, radius (rear, raised: the drive)
IDLER = (3.0, 0.58, 0.29)       # front
ROLLERS = [(-1.25, 0.97, 0.1), (0.0, 0.99, 0.1), (1.25, 0.98, 0.1)]
DECK_Z = 1.50
FENDER_Z = 1.10
TURRET_PIVOT = Vector((0.15, 0.0, DECK_Z))
GUN_PIVOT_LOCAL = Vector((0.95, 0.0, 0.36))
MUZZLE_X = 5.0       # gun frame
COAX = Vector((0.62, -0.34, -0.03))   # coaxial MG muzzle, gun frame (right of the main gun)

# Faction A (the attackers in the look test): dark green paint with olive drab canvas; linear tints (the paint
# texture is a bright neutral, so these factors are close to the final colour divided by ~0.6).
PAINT = (0.105, 0.14, 0.06, 1.0)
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
    # A vehicle that has been driving: little snow stays on it (patches on flat tops, none on the warm engine deck).
    snow = 0.1 if co.z > 1.05 else 0.05
    if co.x < -1.0 and co.z > 1.42 and co.z < 1.75:
        snow = 0.0
    dirt = max(0.0, min(1.0, (1.2 - co.z) / 0.9)) * 0.85
    if n.z > 0.7 and co.z > 1.05:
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

GLACIS_X0, GLACIS_X1, NOSE_Z = 1.55, 3.40, 0.98


def glacis(x):
    """Height of the upper glacis at x (deck edge at GLACIS_X0 down to the nose at GLACIS_X1)."""
    return DECK_Z + (x - GLACIS_X0) * (NOSE_Z - DECK_Z) / (GLACIS_X1 - GLACIS_X0)


GLACIS_SLOPE = math.atan2(DECK_Z - NOSE_Z, GLACIS_X1 - GLACIS_X0)


def hull_sections():
    """Cross-sections along x: (x, bottom z, fender z, upper side top z, deck z, lower half width, upper half
    width, deck half width). The upper hull reaches out over the inner half of each track; the fender shelves
    (separate plates, build_hull) carry on over the outer half. The upper glacis runs long and shallow from the deck
    to a short lower nose plate."""
    rows = [
        (-3.36, 0.66, 1.08, 1.30, 1.40, 0.96, 1.34, 1.24),
        (-3.28, 0.50, 1.08, 1.36, DECK_Z, 0.98, 1.36, 1.28),
        (GLACIS_X0, 0.49, FENDER_Z, 1.40, DECK_Z, 0.98, 1.36, 1.28),
        (2.45, 0.49, 1.07, 1.20, glacis(2.45), 0.98, 1.36, 1.28),
        (2.95, 0.52, 1.02, 1.06, glacis(2.95), 0.98, 1.36, 1.28),
        (3.25, 0.68, 0.97, 0.99, glacis(3.25), 0.96, 1.34, 1.26),
        (GLACIS_X1, 0.88, 0.95, 0.96, NOSE_Z - 0.0, 0.94, 1.32, 1.24),
    ]
    out = []
    for x, zb, zf, zs, zt, wl, wf, wd in rows:
        zs = min(zs, zt - 0.015)
        zf = min(zf, zs - 0.01)
        sec = [(-wl, zb), (wl, zb), (wl, zf), (wf, zf), (wf, zs), (wd, zt), (-wd, zt), (-wf, zs), (-wf, zf), (-wl, zf)]
        out.append([Vector((x, y, z)) for y, z in sec])
    return out


def build_hull(m, extra=None):
    b = MeshBuilder()
    loft(b, hull_sections(), m["paint"])
    if extra is not None:
        b.append(extra)
    rng = random.Random(7)

    # Fender shelves over the outer half of each track: flat to the glacis, then dropping to the front mud guards.
    for side in (1, -1):
        box(b, (-0.9, side * 1.535, FENDER_Z - 0.012), (4.92, 0.4, 0.024), m["paint"], bevel=0.004)
        drop = math.atan2(FENDER_Z - 0.95, 3.45 - GLACIS_X0)
        ln = math.hypot(FENDER_Z - 0.95, 3.45 - GLACIS_X0)
        box(b, (0, 0, 0), (ln, 0.4, 0.024), m["paint"], matrix=place((GLACIS_X0 + 3.45) / 2, side * 1.535, (FENDER_Z + 0.95) / 2 - 0.012,
            pitch=drop), bevel=0.004)
        box(b, (-0.9, side * 1.73, FENDER_Z - 0.03), (4.92, 0.012, 0.05), m["paint"])  # turned-down edge
    # Rubber side skirts: five panels a side hanging from the fender over the upper road wheels and the top run.
    for side in (1, -1):
        y = side * 1.715
        for x0, x1 in ((-3.25, -2.0), (-1.95, -0.7), (-0.65, 0.65), (0.7, 2.0), (2.05, 2.95)):
            drop = 0.5 + 0.03 * rng.random()
            tilt = rng.uniform(-0.02, 0.02)
            mat = place((x0 + x1) / 2, y, FENDER_Z - 0.03 - drop / 2, roll=side * (0.03 + tilt))
            box(b, (0, 0, 0), (x1 - x0, 0.02, drop), m["rubber"], matrix=mat, bevel=0.005)
            box(b, (0, side * 0.012, drop / 2 - 0.035), (x1 - x0 - 0.05, 0.012, 0.035), m["paint"], matrix=mat)  # clamp strip
        # Front mud guard angled down over the idler.
        box(b, (0, 0, 0), (0.3, 0.4, 0.02), m["paint"], matrix=place(3.5, side * 1.535, 0.9, pitch=0.35), bevel=0.005)

    # Rear plate: louvred engine air outlet, tail lights, tow hooks, a stowage box of our own across it.
    box(b, (-3.37, 0, 1.18), (0.03, 1.5, 0.22), m["steel"])
    for i in range(7):
        box(b, (-3.39, 0, 1.09 + i * 0.03), (0.02, 1.46, 0.012), m["paint"])
    for side in (1, -1):
        box(b, (-3.38, side * 1.08, 1.25), (0.04, 0.16, 0.1), m["paint"], bevel=0.005)
        box(b, (-3.405, side * 1.08, 1.25), (0.01, 0.12, 0.06), m["glass"])
        box(b, (-3.42, side * 0.7, 0.72), (0.16, 0.08, 0.16), m["steel"], bevel=0.02)
    box(b, (-3.47, -0.6, 1.36), (0.18, 0.9, 0.3), m["paint"], bevel=0.02)  # rear box (our own; no fuel drums)
    for dy in (-0.25, 0.25):
        box(b, (-3.565, -0.6 + dy, 1.4), (0.012, 0.06, 0.05), m["steel"])
    # Spare track links on the rear plate.
    for i in range(3):
        box(b, (-3.4, 0.75 + 0.17 * i, 0.9), (0.035, 0.15, 0.45), m["steel"], bevel=0.006)

    # Front: tow hooks, headlights with guards at the top corners of the glacis, splash board, spare links,
    # and the folded dozer blade under the nose.
    for side in (1, -1):
        box(b, (3.36, side * 0.62, 0.74), (0.16, 0.08, 0.14), m["steel"], bevel=0.02)
        hl = Vector((2.95, side * 1.1, glacis(2.95) + 0.08))
        cyl(b, hl, hl + Vector((0.12, 0, 0)), 0.065, m["paint"], sides=14)
        cyl(b, hl + Vector((0.12, 0, 0)), hl + Vector((0.13, 0, 0)), 0.052, m["glass"], sides=14)
        box(b, hl + Vector((0.1, 0, 0.09)), (0.22, 0.16, 0.012), m["steel"])
    box(b, (0, 0, 0), (0.05, 2.4, 0.13), m["paint"], matrix=place(2.25, 0, glacis(2.25) + 0.05, pitch=GLACIS_SLOPE - 1.0),
        bevel=0.01)
    for i in range(3):
        x = 2.55 + 0.165 * i
        box(b, (0, 0, 0), (0.14, TRACK_W * 0.9, 0.035), m["steel"], matrix=place(x, 0.85, glacis(x) + 0.02, pitch=GLACIS_SLOPE),
            bevel=0.006)
        box(b, (0, 0, 0.026), (0.03, TRACK_W * 0.8, 0.02), m["steel"], matrix=place(x, 0.85, glacis(x) + 0.02, pitch=GLACIS_SLOPE))
    box(b, (3.22, 0, 0.58), (0.08, 2.3, 0.2), m["paint"], bevel=0.01)

    # Driver's hatch on the centre line just ahead of the turret, with a periscope ahead of it on the glacis.
    hatch = Vector((1.62, 0.0, glacis(1.62)))
    cyl(b, hatch, hatch + Vector((0, 0, 0.06)), 0.3, m["paint"], sides=20)
    cyl(b, hatch + Vector((0, 0, 0.06)), hatch + Vector((0, 0, 0.09)), 0.26, m["paint"], sides=20)
    box(b, hatch + Vector((-0.04, 0.0, 0.11)), (0.05, 0.18, 0.04), m["steel"])
    p = Vector((1.95, 0.0, glacis(1.95) + 0.05))
    box(b, p, (0.12, 0.22, 0.1), m["paint"], bevel=0.01)
    box(b, p + Vector((0.061, 0, 0)), (0.004, 0.17, 0.06), m["glass"])

    # Engine deck at the rear: two big grilles across, access panels with bolts, a raised air intake.
    for x0, w in ((-2.95, 0.6), (-2.25, 0.6)):
        box(b, (x0, 0.0, DECK_Z + 0.012), (w, 2.1, 0.024), m["paint"], bevel=0.006)
        for i in range(8):
            box(b, (x0 - w / 2 + 0.05 + i * (w - 0.1) / 7, 0.0, DECK_Z + 0.03), (0.03, 2.0, 0.02), m["steel"])
    for x0, y0 in ((-1.35, 0.75), (-1.35, -0.75)):
        box(b, (x0, y0, DECK_Z + 0.012), (0.75, 0.6, 0.024), m["paint"], bevel=0.006)
        for dx in (-0.3, 0.3):
            for dy in (-0.24, 0.24):
                cyl(b, (x0 + dx, y0 + dy, DECK_Z + 0.024), (x0 + dx, y0 + dy, DECK_Z + 0.036), 0.015, m["steel"], sides=6)
    box(b, (-1.6, 1.25, DECK_Z + 0.09), (0.7, 0.3, 0.18), m["paint"], bevel=0.02)   # air intake box (left)
    for i in range(6):
        box(b, (-1.88 + i * 0.11, 1.25, DECK_Z + 0.185), (0.05, 0.26, 0.012), m["steel"])

    # Exhaust: a louvred outlet on the left hull side above the track, toward the rear.
    box(b, (-1.55, 1.37, 1.25), (0.55, 0.04, 0.2), m["steel"], bevel=0.01)
    for i in range(5):
        box(b, (-1.77 + i * 0.11, 1.39, 1.25), (0.05, 0.01, 0.17), m["paint"])

    # Fender stowage: boxes along both fenders (our own sizes and spacing), a tool rack and the tow cable.
    for side, spots in ((1, (-0.4, 0.55, 1.3)), (-1, (-2.4, -1.5, -0.4, 0.55, 1.3))):
        for k, x in enumerate(spots):
            ln = 0.78 if k % 2 == 0 else 0.7
            h = 0.3 + 0.03 * (k % 3)
            box(b, (x, side * 1.53, FENDER_Z + h / 2), (ln, 0.36, h), m["paint"], bevel=0.02)
            box(b, (x, side * 1.685, FENDER_Z + h - 0.06), (0.06, 0.012, 0.05), m["steel"])
            for dx in (-ln / 2 + 0.06, ln / 2 - 0.06):
                box(b, (x + dx, side * 1.5, FENDER_Z + h / 2), (0.03, 0.38, h + 0.01), m["paint"])  # straps
    cyl(b, (-3.0, 1.55, FENDER_Z + 0.06), (-2.0, 1.55, FENDER_Z + 0.06), 0.025, m["paint"], sides=8)  # crowbar
    box(b, (-2.45, 1.55, FENDER_Z + 0.03), (1.1, 0.24, 0.05), m["steel"])
    pts = [Vector((x, 1.56, FENDER_Z + 0.12 + 0.03 * math.sin(x * 2.4))) for x in [-0.95 + 0.11 * i for i in range(26)]]
    common.tube(b, pts, [0.018] * len(pts), m["steel"], 6, uv_scale=4.0, colour_fn=lambda co, d, t: colour_hull(co, d))
    del pts

    # Faction marks: a cream wedge and two bars on the glacis.
    wedge(b, m["mark"], place(2.15, 1.0, glacis(2.15) + 0.004, pitch=GLACIS_SLOPE), 0.22)
    for k in range(2):
        x = 2.35 + 0.07 * k
        box(b, (0, 0, 0), (0.05, 0.2, 0.002), m["mark"], matrix=place(x, -1.0, glacis(x) + 0.004, pitch=GLACIS_SLOPE))
    return b.build("Hull")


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

def wheel_profile(r, hw=WHEEL_HW, gap=WHEEL_GAP):
    """Dual road wheel (two discs with a gap for the guide horns): rubber tyres, dished steel discs, a hub.
    Lines are written for the +y disc so each normal (direction turned by -90 degrees in (r, y)) points out of the
    solid; the -y disc is the mirror image."""
    tyre = r - 0.06
    y0 = gap / 2
    y1 = gap / 2 + hw
    plus = [
        [(tyre, y0), (r - 0.012, y0), (r, y0 + 0.015), (r, y1 - 0.015), (r - 0.012, y1), (tyre, y1)],
        [(tyre, y1), (tyre - 0.02, y1 + 0.01), (0.17, y1 + 0.04), (0.12, y1 + 0.04)],
        [(0.12, y1 + 0.04), (0.11, y1 + 0.08), (0.0, y1 + 0.085)],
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
    Wheel_<S>7 (rear), idler Wheel_<S>8 (front), return rollers Wheel_<S>9..11, each with its pivot on its axle; and
    the track links Link_<S><k> (pivot at the link's centre on the loop) under an empty Track<S>. Suspension arms go
    into `arms` (the hull). Returns (track empty, wheels, links, wheel radii by name, track loop)."""
    s = "L" if side > 0 else "R"
    yc = side * GAUGE / 2
    wheels, radii = [], {}
    y0, y1 = WHEEL_GAP / 2, WHEEL_GAP / 2 + WHEEL_HW

    def frame(x, z):
        return Matrix.Translation((x, yc, z))

    for i, x in enumerate(WHEEL_X):
        b = MeshBuilder()
        lathe(b, wheel_profile(WHEEL_R), m["paint"], frame(x, WHEEL_Z), sides=22)
        band = [[(WHEEL_R - 0.055, y0 + 0.0), (WHEEL_R + 0.002, y0 + 0.012), (WHEEL_R + 0.002, y1 - 0.012), (WHEEL_R - 0.055, y1)]]
        lathe(b, band + mirror_profile(band), m["rubber"], frame(x, WHEEL_Z), sides=22)
        for k in range(8):  # hub bolts
            a = 2 * math.pi * k / 8
            p = frame(x, WHEEL_Z) @ Vector((0.08 * math.cos(a), side * (y1 + 0.085), 0.08 * math.sin(a)))
            cyl(b, p, p + Vector((0, side * 0.02, 0)), 0.012, m["steel"], sides=6, colour_fn=colour_low)
        name = f"Wheel_{s}{i + 1}"
        wheels.append(part(b, name, (x, yc, WHEEL_Z)))
        radii[name] = WHEEL_R + LINK_T
        # Trailing suspension arm to the hull (pivot ahead of the wheel; does not turn).
        box(arms, (0.2, -side * 0.26, 0.1), (0.46, 0.09, 0.11), m["paint"], matrix=frame(x, WHEEL_Z),
            colour=colour_low(Vector((0, 0, 0.5)), Vector((0, 0, 1))))

    # Sprocket (rear, the drive): toothed rings either side of the guide gap, with a hub.
    sx, sz, sr = SPROCKET
    b = MeshBuilder()
    sprocket = [[(0.1, 0.05), (sr - 0.07, 0.05)], [(sr - 0.07, 0.05), (sr - 0.07, 0.2)],
                [(sr - 0.07, 0.2), (0.13, 0.22), (0.0, 0.24)]]
    lathe(b, sprocket + mirror_profile(sprocket), m["paint"], frame(sx, sz), sides=20)
    for sgn in (-1, 1):
        for k in range(14):  # 14 teeth
            a = 2 * math.pi * (k + 0.5) / 14
            c = frame(sx, sz) @ Vector(((sr - 0.03) * math.cos(a), sgn * 0.125, (sr - 0.03) * math.sin(a)))
            box(b, (0, 0, 0), (0.06, 0.13, 0.06), m["steel"], matrix=Matrix.Translation(c) @ Matrix.Rotation(-a, 4, "Y"), bevel=0.01)
    cyl(b, frame(sx, sz) @ Vector((0, -side * 0.3, 0)), frame(sx, sz) @ Vector((0, side * 0.3, 0)), 0.1, m["paint"], sides=12,
        colour_fn=colour_low)
    wheels.append(part(b, f"Wheel_{s}7", (sx, yc, sz)))
    radii[f"Wheel_{s}7"] = sr + LINK_T / 2
    # Idler (front): a plain dual wheel.
    ix, iz, ir = IDLER
    b = MeshBuilder()
    lathe(b, wheel_profile(ir), m["paint"], frame(ix, iz), sides=20)
    wheels.append(part(b, f"Wheel_{s}8", (ix, yc, iz)))
    radii[f"Wheel_{s}8"] = ir + LINK_T / 2
    # Return rollers.
    for k, (rx, rz, rr) in enumerate(ROLLERS):
        b = MeshBuilder()
        lathe(b, [[(0.0, -0.16), (rr - 0.01, -0.16), (rr, -0.15), (rr, 0.15), (rr - 0.01, 0.16), (0.0, 0.16)]], m["rubber"],
              frame(rx, rz), sides=12)
        cyl(b, frame(rx, rz) @ Vector((0, -side * 0.3, 0)), frame(rx, rz) @ Vector((0, 0, 0)), 0.045, m["paint"], sides=8,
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
    col = lc(mat @ Vector((0, 0, 0)), (mat.to_3x3() @ Vector((0, 0, 1))))
    # Shoe plate.
    box(b, (0, 0, -LINK_T / 2), (LINK_PITCH * 0.86, TRACK_W, LINK_T), m["steel"], matrix=mat, colour=col, bevel=0.006, uv_scale=2.0)
    # Grouser bar across the outer face.
    box(b, (0.02, 0, 0.012), (0.03, TRACK_W * 0.92, 0.024), m["steel"], matrix=mat, colour=col, uv_scale=2.0)
    # Two raised pads on the outer face halves (gives the dark/light pattern seen from above).
    box(b, (-0.035, TRACK_W * 0.25, 0.006), (0.05, TRACK_W * 0.36, 0.012), m["steel"], matrix=mat, colour=col)
    box(b, (-0.035, -TRACK_W * 0.25, 0.006), (0.05, TRACK_W * 0.36, 0.012), m["steel"], matrix=mat, colour=col)
    # Guide horn on the inner face, end connectors.
    box(b, (0, 0, -LINK_T - 0.04), (0.07, 0.05, 0.08), m["steel"], matrix=mat, colour=col, bevel=0.008)
    for sgn in (-1, 1):
        box(b, (LINK_PITCH * 0.46, sgn * (TRACK_W / 2 - 0.03), -LINK_T / 2), (0.05, 0.05, LINK_T * 1.3), m["steel"], matrix=mat, colour=col)


def track_path():
    """The track's centre loop (shoe mid-plane) in (x, z), clockwise when seen from +Y (top run going forward...
    i.e. bottom run rear to front, round the front idler, back over the rollers, down round the rear sprocket)."""
    half = LINK_T / 2
    pts = []

    def arc(cx, cz, r, a0, a1, n):
        for i in range(n + 1):
            a = a0 + (a1 - a0) * i / n
            pts.append(Vector((cx + r * math.cos(a), cz + r * math.sin(a))))

    first = WHEEL_X[0]
    pts.append(Vector((first - 0.25, half)))
    for x in WHEEL_X:
        pts.append(Vector((x, half)))
    fx, fz, fr = IDLER
    rr = fr + half
    arc(fx, fz, rr, -math.pi / 2 - 0.5, math.pi / 2, 28)
    top = []
    prev_x, prev_z = fx, fz + rr
    for rx, rz, rad in reversed(ROLLERS):
        zt = rz + rad + half
        top.append(Vector(((prev_x + rx) / 2, min(prev_z, zt) - 0.03)))
        top.append(Vector((rx, zt)))
        prev_x, prev_z = rx, zt
    bx, bz, br = SPROCKET
    brr = br + half
    top.append(Vector(((prev_x + bx) / 2, min(prev_z, bz + brr) - 0.03)))
    pts.extend(top)
    arc(bx, bz, brr, math.pi / 2, math.pi * 1.5 - 0.4, 24)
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
    """Turret cross-sections along local x (pivot at the ring centre): (x, base half width, side half width, top half
    width, z base, z side, z top). A low rounded turret, widest a little ahead of the ring centre, its front cheeks
    curving in to the gun, a short rounded rear. Eight points a section, so it reads rounded (cast) yet faceted."""
    rows = [
        (-1.22, 0.52, 0.56, 0.34, 0.06, 0.28, 0.5),
        (-1.06, 0.84, 0.88, 0.58, 0.0, 0.3, 0.62),
        (-0.6, 1.02, 1.06, 0.74, 0.0, 0.32, 0.7),
        (0.2, 1.1, 1.13, 0.78, 0.0, 0.33, 0.72),
        (0.75, 1.02, 1.05, 0.68, 0.0, 0.32, 0.69),
        (1.08, 0.78, 0.8, 0.46, 0.02, 0.3, 0.62),
        (1.27, 0.42, 0.44, 0.26, 0.06, 0.28, 0.52),
    ]
    out = []
    for x, wb, wm, wt, zb, zm, zt in rows:
        wu = wt + 0.62 * (wm - wt)
        zu = zm + 0.6 * (zt - zm)
        sec = [(-wb, zb), (wb, zb), (wm, zm), (wu, zu), (wt, zt), (-wt, zt), (-wu, zu), (-wm, zm)]
        out.append([Vector((x, y, z)) for y, z in sec])
    return out


def build_turret(m):
    b = MeshBuilder()

    def colour_t(co, n):  # built in turret-local space; colours use world height
        return colour_hull(co + TURRET_PIVOT, n)

    loft(b, turret_sections(), m["paint"], colour_fn=colour_t, bevel=0.02)
    # Ring collar.
    lathe(b, [[(1.0, -0.04), (1.04, -0.02), (1.04, 0.04), (1.0, 0.06)]], m["paint"], Matrix.Rotation(math.pi / 2, 4, "X"),
          sides=32, colour_fn=colour_t)
    # Gun opening: a recessed collar round the gun's root in the turret front.
    box(b, (1.2, 0, 0.36), (0.16, 0.5, 0.36), m["paint"], bevel=0.03, colour=colour_t(Vector((1.2, 0, 0.36)), Vector((1, 0, 0))))
    # Commander's cupola (right), with vision blocks, a hatch and the 12.7 mm machine gun on a ring mount.
    cup = Vector((-0.2, -0.5, 0.68))
    cyl(b, cup, cup + Vector((0, 0, 0.13)), 0.36, m["paint"], sides=22, colour_fn=colour_t)
    cyl(b, cup + Vector((0, 0, 0.13)), cup + Vector((0, 0, 0.18)), 0.3, m["paint"], sides=22, colour_fn=colour_t, r2=0.27)
    box(b, cup + Vector((-0.03, 0.0, 0.2)), (0.05, 0.22, 0.03), m["steel"])
    for k in range(5):
        a = -1.2 + 0.6 * k
        p = cup + Vector((0.34 * math.cos(a), 0.34 * math.sin(a), 0.08))
        box(b, (0, 0, 0), (0.05, 0.11, 0.07), m["paint"], matrix=place(p.x, p.y, p.z, yaw=a), colour=colour_t(p, Vector((0, 0, 1))))
        box(b, (0.026, 0, 0), (0.004, 0.08, 0.045), m["glass"], matrix=place(p.x, p.y, p.z, yaw=a))
    mg = cup + Vector((0.12, 0.2, 0.2))
    box(b, mg + Vector((0.0, 0, 0.06)), (0.08, 0.06, 0.12), m["steel"])                        # cradle post
    box(b, mg + Vector((0.12, 0, 0.14)), (0.42, 0.11, 0.1), m["steel"], bevel=0.01)            # receiver
    box(b, mg + Vector((0.08, -0.1, 0.12)), (0.16, 0.1, 0.12), m["paint"], bevel=0.01)         # ammunition box
    cyl(b, mg + Vector((0.33, 0, 0.15)), mg + Vector((1.1, 0, 0.15)), 0.022, m["steel"], sides=8, colour_fn=colour_t)
    cyl(b, mg + Vector((1.02, 0, 0.15)), mg + Vector((1.12, 0, 0.15)), 0.03, m["steel"], sides=8, colour_fn=colour_t)
    # Gunner's hatch (left) with the gunner's sight box ahead of it on the roof.
    gh = Vector((-0.25, 0.5, 0.7))
    cyl(b, gh, gh + Vector((0, 0, 0.06)), 0.28, m["paint"], sides=18, colour_fn=colour_t)
    box(b, gh + Vector((0, 0, 0.08)), (0.05, 0.2, 0.03), m["steel"])
    box(b, (0.55, 0.48, 0.76), (0.34, 0.24, 0.2), m["paint"], bevel=0.02, colour=(1, 0.1, 1, 1))
    box(b, (0.725, 0.48, 0.76), (0.01, 0.18, 0.1), m["glass"])
    for dy in (-0.105, 0.105):
        box(b, (0.7, 0.48 + dy, 0.76), (0.06, 0.012, 0.15), m["paint"])
    # Smoke grenade launchers: four tubes each side on the front cheeks, angled out and up.
    for side in (1, -1):
        base = Vector((0.82, side * 0.92, 0.5))
        box(b, base, (0.38, 0.12, 0.12), m["paint"], bevel=0.015)
        for k in range(4):
            p = base + Vector((-0.14 + 0.095 * k, side * 0.02, 0.05))
            d = Vector((0.6, side * 0.55, 0.6)).normalized()
            cyl(b, p, p + d * 0.22, 0.04, m["paint"], sides=10, colour_fn=colour_t)
            cyl(b, p + d * 0.22, p + d * 0.225, 0.032, m["steel"], sides=10, colour_fn=colour_t)
    # Rear stowage bin across the turret rear (our shape), a canvas bundle on it, the snorkel tube beside it.
    box(b, (-1.42, 0, 0.32), (0.4, 1.5, 0.42), m["paint"], bevel=0.025, colour=colour_t(Vector((-1.42, 0, 0.5)), Vector((0, 0, 1))))
    for dy in (-0.5, 0.0, 0.5):
        box(b, (-1.625, dy, 0.38), (0.012, 0.05, 0.08), m["steel"])
    bundle = MeshBuilder()
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=3, use_grid_fill=True)
    rng = random.Random(3)
    for v in bm.verts:
        v.co = Vector((v.co.x * 0.36, v.co.y * 1.1, v.co.z * 0.2))
        v.co += Vector((rng.uniform(-1, 1) * 0.015, rng.uniform(-1, 1) * 0.02, rng.uniform(-1, 1) * 0.015))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.03, segments=1, affect="EDGES", clamp_overlap=True)
    common.bmesh_into(bundle, bm, m["canvas"], Matrix.Translation((-1.38, 0.12, 0.6)), colour_fn=colour_t, smooth=False)
    bm.free()
    b.append(bundle)
    cyl(b, (-1.66, -0.62, 0.22), (-1.66, 0.62, 0.22), 0.07, m["paint"], sides=12, colour_fn=colour_t)   # snorkel tube
    for y in (-0.45, 0.45):
        box(b, (-1.64, y, 0.22), (0.06, 0.05, 0.17), m["steel"])
    # Antenna on the rear left of the roof.
    cyl(b, (-0.85, 0.55, 0.62), (-0.85, 0.55, 0.7), 0.04, m["paint"], sides=10, colour_fn=colour_t)
    cyl(b, (-0.85, 0.55, 0.7), (-0.88, 0.55, 2.3), 0.007, m["steel"], sides=5, colour_fn=colour_t, caps=False)
    # Marks: a cream wedge and the turret number bars on each side.
    for side in (1, -1):
        mat = Matrix.Translation((0.05, side * 1.135, 0.2)) @ Matrix.Rotation(-side * math.pi / 2, 4, "X")
        wedge(b, m["mark"], mat, 0.2)
        for k in range(3):
            box(b, (0, 0, 0), (0.035, 0.004, 0.13), m["mark"], matrix=Matrix.Translation((-0.32 + 0.07 * k, side * 1.13, 0.2)))
    # Recognition diamond on the roof between the hatches (reads from above, where the player's camera is).
    box(b, (0, 0, 0), (0.4, 0.4, 0.006), m["recog"], matrix=place(-0.62, 0.0, 0.632, yaw=math.pi / 4))
    return b.build("Turret")


def build_gun(m):
    """125 mm smoothbore with a thermal sleeve in sections and a bore evacuator, no muzzle brake; the coaxial 7.62 mm
    machine gun's barrel out of the gun shield to its right. Local origin = trunnions."""
    b = MeshBuilder()

    def colour_g(co, n):
        return colour_hull(co + TURRET_PIVOT + GUN_PIVOT_LOCAL, n)

    # Gun shield (a short armoured collar round the root).
    shield = [[Vector((x, y, z)) for y, z in ((-0.26, -0.2), (0.26, -0.2), (0.28, 0.16), (-0.28, 0.16))] for x in (0.12, 0.34)]
    shield.append([Vector((0.44, y * 0.62, z * 0.62)) for y, z in ((-0.26, -0.2), (0.26, -0.2), (0.28, 0.16), (-0.28, 0.16))])
    loft(b, shield, m["paint"], colour_fn=colour_g, bevel=0.015)
    # Barrel: a slow taper from the shield to the muzzle, sleeve bands, the evacuator about 40 % out.
    r0, r1 = 0.105, 0.078
    x0, x1 = 0.42, MUZZLE_X
    rad = lambda x: r0 + (r1 - r0) * (x - x0) / (x1 - x0)  # noqa: E731
    ev0, ev1 = 2.05, 2.7
    cyl(b, (x0, 0, 0), (ev0, 0, 0), rad(x0), m["paint"], sides=16, colour_fn=colour_g, r2=rad(ev0))
    cyl(b, (ev0, 0, 0), (ev0 + 0.08, 0, 0), rad(ev0), m["paint"], sides=16, colour_fn=colour_g, r2=0.145)
    cyl(b, (ev0 + 0.08, 0, 0), (ev1 - 0.08, 0, 0), 0.145, m["paint"], sides=16, colour_fn=colour_g)
    cyl(b, (ev1 - 0.08, 0, 0), (ev1, 0, 0), 0.145, m["paint"], sides=16, colour_fn=colour_g, r2=rad(ev1))
    cyl(b, (ev1, 0, 0), (x1, 0, 0), rad(ev1), m["paint"], sides=16, colour_fn=colour_g, r2=r1)
    for x in (1.1, 1.7, 3.4, 4.15):  # sleeve section bands
        cyl(b, (x, 0, 0), (x + 0.05, 0, 0), rad(x) + 0.012, m["paint"], sides=16, colour_fn=colour_g)
    cyl(b, (x1 - 0.06, 0, 0), (x1, 0, 0), r1 + 0.01, m["steel"], sides=16, colour_fn=colour_g)  # muzzle ring
    cyl(b, (x1 - 0.001, 0, 0), (x1 + 0.002, 0, 0), 0.0625, m["glass"], sides=12, colour_fn=colour_g)  # the dark bore
    # Coaxial machine gun: its port in the shield and the short barrel.
    box(b, (0.36, COAX.y, COAX.z), (0.16, 0.09, 0.09), m["paint"], bevel=0.012)
    cyl(b, (0.3, COAX.y, COAX.z), (COAX.x, COAX.y, COAX.z), 0.017, m["steel"], sides=8, colour_fn=colour_g)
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
    """Simple shapes ragdolls and dropped rifles hit: lower hull between the tracks, upper hull over the tracks to the
    deck at 1.50, the glacis, the running gear each side (skirts down to near the ground), the turret (body, front,
    rear bin, cupola) and the gun barrel."""
    boxes = [
        gbox("Hull", (-0.1, 0, 0.8), (6.4, 1.96, 0.62)),                    # lower hull between the tracks
        gbox("Hull", (-0.87, 0, 1.3), (4.85, 3.4, 0.4)),                    # upper hull to the flat deck at 1.50
    ]
    mid = Vector(((GLACIS_X0 + GLACIS_X1) / 2, 0, (DECK_Z + NOSE_Z) / 2))
    down = Vector((math.sin(GLACIS_SLOPE), 0, -math.cos(GLACIS_SLOPE))) * 0.2  # the box's top face lies on the glacis
    boxes.append(gbox("Hull", mid + down, (1.95, 3.3, 0.4), pitch=GLACIS_SLOPE))
    for side in (1, -1):
        boxes.append(gbox("Hull", (0.0, side * 1.36, 0.58), (6.75, 0.72, 1.04)))  # tracks and skirts, z 0.06..1.10
    tp = TURRET_PIVOT
    boxes.append(gbox("Turret", tp + Vector((-0.2, 0, 0.36)), (1.9, 2.2, 0.72), origin=tp))       # body
    boxes.append(gbox("Turret", tp + Vector((0.95, 0, 0.33)), (0.66, 1.6, 0.62), origin=tp))      # front cheeks
    boxes.append(gbox("Turret", tp + Vector((-1.4, 0, 0.36)), (0.5, 1.5, 0.56), origin=tp))       # rear bin and bundle
    boxes.append(gbox("Turret", tp + Vector((-0.15, -0.45, 0.88)), (0.75, 0.75, 0.36), origin=tp))  # cupola and HMG
    gun = TURRET_PIVOT + GUN_PIVOT_LOCAL
    boxes.append(gbox("Gun", gun + Vector(((0.3 + MUZZLE_X) / 2, 0, 0)), (MUZZLE_X - 0.3, 0.24, 0.24), origin=gun))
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
    link_set = set(links)
    for obj in meshes:
        fn = colour_low if obj in low else colour_hull
        origin = Vector(obj["origin"])
        col = obj.data.color_attributes["Col"]
        for v in obj.data.vertices:
            r, g, _, _ = fn(v.co + origin, v.normal)
            col.data[v.index].color = (r, g, 1.0, 1.0)
        if obj not in link_set:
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
        "muzzle": game(Vector((MUZZLE_X + 0.03, 0, 0))),
        "coax": game(COAX + Vector((0.03, 0, 0))),
        "exhaust": [game(Vector((-1.55, 1.42, 1.25)))],
        "exhaust_dir": game(Vector((0, 1, 0.3))),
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
                       pitch=32, yaw=-38, distance=15, device=dev, lens=50)
        preview.render(parts, os.path.join(common.PREVIEWS, "tank_side_low.png"), size=800, width=1800, samples=48,
                       pitch=4, yaw=0, distance=18, device=dev, lens=50, focus=(1.4, 0.0, 1.1))
        preview.render(parts, os.path.join(common.PREVIEWS, "tank_game.png"), size=900, width=1400, samples=48, pitch=40,
                       yaw=180 - 15, distance=55, device=dev, lens=85)
