"""The Ox, the battle tank (docs/design/VEHICLES.md "The Ox", GAME_BIBLE 8.7 / 8.13). Our own design, built in code.

Run headless, one job at a time, through the cutoff:
    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/build_ox.py -- build
    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/build_ox.py -- render

build  : makes three pieces, paints their masks, exports assets/models/ox_hull.glb, ox_turret.glb, ox_gun.glb, their
         <piece>.body.json (crowd format, docs/BODIES.md), ox.vehicle.json (how they fit together) and the textures in
         assets/textures/models/ox_<piece>/body/ (Diffuse, nor_gl, arm, paint). Keeps E:/Dirtside-data/blender/ox.blend.
render : the same pieces in the default colours (Registry Issue: black plates, white nose plate, orange roof plate),
         Cycles on the processor at low samples, to E:/Dirtside-data/build4-prep/tank-renders/*.png.

Shape, in Blender metres (X the front, Y the tank's left, Z up; the game gets X front, Y up, Z its right):
- Hull 7.2 long, 3.6 wide without skirts. Engine under a long low nose: 2.1 m, 18 degrees, tip 0.87 m up. Turret
  centre 0.3 m behind the hull's. Behind the turret a 1.5 m rider deck with a rail; under it a two-leaf back door
  0.9 m high. Tracks 0.75 wide, five skirt strips a side on two bolts each, a toothed comb before each track.
- Turret: a blunt six-sided slab 3.0 wide, 3.6 long, 1.15 high. Two roof halves of four slates each slope outwards
  from a 0.7 m slot along its whole length; the slates run along the turret and lap, the roof overhangs the walls by
  15 cm. One orange plate across the slot. A machine gun in the turret's back.
- Gun: 110 mm, short and thick, two rings, a pale ring at the mouth, 0.8 m past the nose. Its iron back lies in the
  slot; the gun dips 22 degrees and then the back rises out of the roof by about half a metre (the neck).
Pieces and pivots: the hull's origin is on the ground under its middle; the turret's is the ring centre on the deck
(rides the hull as a second body); the gun's is the trunnion (it pitches about the tank's left-right axis).
Paint zones (docs/BODIES.md): plates (none), coat R (skirts, rails), panel G (nose number plate), accent B (the roof
plate), band A (back door, turret's rear band). Iron, rubber, the pale muzzle ring and the slits are unpainted.
"""
import json
import math
import os
import random
import struct
import sys
import zlib

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import common  # noqa: E402

RENDERS = r"E:\Dirtside-data\build4-prep\tank-renders"
TEX = 1024            # map size of every set (the paint masks of all kinds share one size: 1024)
BUDGET = (40000, 12000)  # like the truck: LOD0, LOD1

# ---- Dimensions (metres) ----------------------------------------------------------------------------------------
HALF_L = 3.6
DECK = 1.55            # top of the deck plates
CORE_TOP = 1.50        # under the deck plates
SPONSON_LOW = 0.95
BELLY = 0.42
NOSE_TIP = (3.6, 0.87)
GLACIS_X = 1.5         # where the nose starts sloping
SLOPE = math.tan(math.radians(18))
WALL_Y = 1.68          # hull side walls; deck plates overhang to 1.8
TRACK_Y, TRACK_W = 1.375, 0.75
TURRET_AT = Vector((-0.3, 0.0, DECK))   # hull frame
GUN_AT = Vector((1.5, 0.0, 0.60))       # turret frame
MUZZLE_X = 3.2                          # gun frame
DIP, LIFT = 22.0, 12.0
SLOT = 0.35
ROOF_TOP, ROOF_OUT, ROOF_EDGE = 1.15, 1.65, 0.78   # turret roof: at the slot, outer overhang edge y, its height
ROOF_TAN = (ROOF_TOP - ROOF_EDGE) / (ROOF_OUT - SLOT)
TURRET_PLAN = [(1.8, -1.0), (1.8, 1.0), (0.9, 1.5), (-1.8, 1.5), (-1.8, -1.5), (0.9, -1.5)]

# ---- Zones ------------------------------------------------------------------------------------------------------
# name: (paint.png channel or None, painted, Registry Issue sRGB for renders, unpainted albedo sRGB, roughness, metal)
ZONES = {
    "plates": (None, True, "302E2B", None, 0.62, 0.0),
    "coat": (0, True, "4A4845", None, 0.70, 0.0),
    "panel": (1, True, "CEC7BC", None, 0.55, 0.0),
    "accent": (2, True, "E87C2F", None, 0.55, 0.0),
    "band": (3, True, "CEC7BC", None, 0.60, 0.0),
    "iron": (None, False, "4E4C48", (78, 76, 72), 0.68, 0.55),
    "rubber": (None, False, "1E1D1C", (32, 31, 30), 0.92, 0.0),
    "pale": (None, False, "D6CEBC", (214, 206, 188), 0.45, 0.25),
    "dark": (None, False, "0A0A0B", (12, 12, 13), 0.35, 0.0),
}
ZONE_ORDER = list(ZONES)


def lin(hexstr):
    v = int(hexstr, 16)
    return tuple(((c / 255) / 12.92 if c / 255 <= 0.04045 else ((c / 255 + 0.055) / 1.055) ** 2.4) for c in (v >> 16 & 255, v >> 8 & 255, v & 255))


# ---- Geometry ---------------------------------------------------------------------------------------------------
class Piece:
    """One exported piece. Faces carry a material per zone and kind: z (own unwrap), s (shares a small swatch of its
    zone: wheels, links, rails) and d (detail: swatch, and left out of LOD1: bolts, teeth, grousers)."""

    def __init__(self, name):
        self.name, self.bm, self.keys = name, bmesh.new(), []

    def mat(self, zone, kind):
        key = f"{kind}.{zone}"
        if key not in self.keys:
            self.keys.append(key)
        return self.keys.index(key)

    def solid(self, cos, faces, zone, kind="z", bevel=0.0):
        vs = [self.bm.verts.new(Vector(c)) for c in cos]
        fs = [self.bm.faces.new([vs[i] for i in f]) for f in faces]
        mi = self.mat(zone, kind)
        for f in fs:
            f.material_index = mi
        bmesh.ops.recalc_face_normals(self.bm, faces=fs)
        if bevel > 0:
            edges = list({e for f in fs for e in f.edges})
            r = bmesh.ops.bevel(self.bm, geom=edges, offset=bevel, offset_type="OFFSET", segments=1, profile=0.5,
                                affect="EDGES", clamp_overlap=True)
            for f in r["faces"]:
                f.material_index = mi
        return fs

    def prism(self, low, high, zone, kind="z", bevel=0.0):
        """Two loops of the same count (bottom, top): caps and side quads."""
        n = len(low)
        faces = [list(range(n)), list(range(n, 2 * n))] + [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
        return self.solid(list(low) + list(high), faces, zone, kind, bevel)

    def box(self, centre, size, zone, kind="z", rot=None, bevel=0.0):
        c, (sx, sy, sz) = Vector(centre), size
        m = rot or Matrix.Identity(3)
        low = [c + m @ Vector((x * sx / 2, y * sy / 2, -sz / 2)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        high = [c + m @ Vector((x * sx / 2, y * sy / 2, sz / 2)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        return self.prism(low, high, zone, kind, bevel)

    def side_prism(self, profile, y0, y1, zone, kind="z", bevel=0.0):
        """A side profile [(x, z)] pushed from y0 to y1."""
        return self.prism([(x, y0, z) for x, z in profile], [(x, y1, z) for x, z in profile], zone, kind, bevel)

    def slab(self, top, thick, zone, kind="z", bevel=0.0, up=None):
        """A plate whose top face has these four corners, `thick` deep below it (`up`: which way its top faces)."""
        top = [Vector(p) for p in top]
        n = (top[1] - top[0]).cross(top[3] - top[0]).normalized()
        if (up is not None and n.dot(Vector(up)) < 0) or (up is None and n.z < 0):
            n = -n
        return self.prism([p - n * thick for p in top], top, zone, kind, bevel)

    def cyl(self, centre, axis, r, length, zone, kind="s", seg=16):
        c = Vector(centre)
        ax = {"x": Vector((1, 0, 0)), "y": Vector((0, 1, 0)), "z": Vector((0, 0, 1))}[axis] if isinstance(axis, str) else Vector(axis).normalized()
        a = ax.orthogonal().normalized()
        b = ax.cross(a)
        ring = [a * math.cos(2 * math.pi * k / seg) * r + b * math.sin(2 * math.pi * k / seg) * r for k in range(seg)]
        return self.prism([c - ax * length / 2 + p for p in ring], [c + ax * length / 2 + p for p in ring], zone, kind)

    def bolt(self, at, normal, zone="plates", size=0.05):
        n = Vector(normal).normalized()
        a = n.orthogonal().normalized()
        m = Matrix((a, n.cross(a), n)).transposed()
        self.box(Vector(at) + n * 0.01, (size, size, 0.02), zone, "d", m)

    def finish(self):
        """The Blender object: zone materials, flat faces, ngons split."""
        bmesh.ops.triangulate(self.bm, faces=[f for f in self.bm.faces if len(f.verts) > 4])
        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        for key in self.keys:
            mesh.materials.append(bpy.data.materials.get(key) or bpy.data.materials.new(key))
        for p in mesh.polygons:
            p.use_smooth = False
        mesh.validate()
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def roof_z(y):
    return ROOF_TOP - (abs(y) - SLOT) * ROOF_TAN


def roof_front(y):
    """Where the roof ends in front at side distance y: the front face and the cheek, pushed out by the 15 cm overhang."""
    y = abs(y)
    return min(1.95, 3.909 - 1.8 * y)


def track_loop():
    """The centre line of the track links: the outline round the wheels, sprocket, idler and rollers, in (x, z)."""
    circles = [(x, 0.38, 0.33) for x in np.linspace(-2.55, 2.45, 6)] + [(3.12, 0.60, 0.30), (-3.22, 0.52, 0.28)] + \
              [(x, 0.80, 0.08) for x in (-1.6, 0.0, 1.6)]
    pts = []
    for cx, cz, r in circles:
        for k in range(72):
            a = 2 * math.pi * k / 72
            pts.append((cx + (r + 0.025) * math.cos(a), cz + (r + 0.025) * math.sin(a)))
    pts = sorted(set((round(x, 5), round(z, 5)) for x, z in pts))

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lower, upper = [], []
    for p in pts:
        while len(lower) >= 2 and cross(lower[-2], lower[-1], p) <= 0:
            lower.pop()
        lower.append(p)
    for p in reversed(pts):
        while len(upper) >= 2 and cross(upper[-2], upper[-1], p) <= 0:
            upper.pop()
        upper.append(p)
    hull = lower[:-1] + upper[:-1]  # counter-clockwise in (x, z)
    seglen = [math.dist(hull[i], hull[(i + 1) % len(hull)]) for i in range(len(hull))]
    total = sum(seglen)
    count = round(total / 0.155)
    step = total / count
    out, i, along = [], 0, 0.0
    for k in range(count):
        s = k * step
        while along + seglen[i] < s:
            along += seglen[i]
            i += 1
        t = (s - along) / seglen[i]
        a, b = hull[i], hull[(i + 1) % len(hull)]
        out.append(((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t), ((b[0] - a[0]) / seglen[i], (b[1] - a[1]) / seglen[i])))
    return out, step, circles


def build_hull():
    p = Piece("ox_hull")
    tip_x, tip_z = NOSE_TIP
    # Core between the tracks: engine under the long nose, belly 0.42 m up.
    p.side_prism([(-3.55, BELLY), (-3.55, CORE_TOP), (GLACIS_X, CORE_TOP), (tip_x - 0.05, tip_z - 0.04), (3.25, BELLY)], -1.0, 1.0, "plates")
    # Sponsons over the tracks (walls at 1.68; the deck plates overhang them).
    for s in (-1, 1):
        y0, y1 = sorted((s * 0.99, s * WALL_Y))
        p.side_prism([(-3.55, SPONSON_LOW), (-3.55, CORE_TOP), (GLACIS_X, CORE_TOP), (GLACIS_X + (CORE_TOP - SPONSON_LOW) / SLOPE, SPONSON_LOW)], y0, y1, "plates", bevel=0.01)
    # Deck and nose plates: five strips running along the hull, lapped (every other one a little higher), overhanging.
    strips = [(-1.80, -1.07), (-1.10, -0.36), (-0.39, 0.39), (0.36, 1.10), (1.07, 1.80)]
    for k, (y0, y1) in enumerate(strips):
        lift = 0.012 * (k % 2)
        z = DECK + lift
        p.slab([(-3.62, y0, z), (GLACIS_X, y0, z), (GLACIS_X, y1, z), (-3.62, y1, z)], 0.05, "plates", bevel=0.01)
        outer = min(abs(y0), abs(y1)) > 0.9
        end = GLACIS_X + (DECK - SPONSON_LOW) / SLOPE if outer else tip_x
        ze = DECK - (end - GLACIS_X) * SLOPE
        p.slab([(GLACIS_X, y0, z), (end, y0, ze + lift), (end, y1, ze + lift), (GLACIS_X, y1, z)], 0.05, "plates", bevel=0.01)
        for edge in (y0 + 0.06, y1 - 0.06):  # bolts in even rows along both edges
            for x in np.arange(-3.4, GLACIS_X - 0.1, 0.5):
                p.bolt((x, edge, z), (0, 0, 1))
            n = Vector((SLOPE, 0, 1)).normalized()
            for d in np.arange(0.25, (end - GLACIS_X) / math.cos(math.atan(SLOPE)) - 0.1, 0.45):
                x = GLACIS_X + d * math.cos(math.atan(SLOPE))
                p.bolt((x, edge, DECK + lift - (x - GLACIS_X) * SLOPE), n)
    # The white plate with the number, on the nose near its tip (seen from the front and from above).
    def glacis(x):
        return DECK - (x - GLACIS_X) * SLOPE + 0.014
    p.slab([(2.85, -0.32, glacis(2.85)), (3.45, -0.32, glacis(3.45)), (3.45, 0.32, glacis(3.45)), (2.85, 0.32, glacis(2.85))], 0.02, "panel", bevel=0.005)
    # Driver's hatch and his slit behind an iron lid (left of the middle), near the top of the nose.
    hx = 2.05
    hz = DECK - (hx - GLACIS_X) * SLOPE
    rot = Matrix.Rotation(math.atan(SLOPE), 3, "Y")
    p.box((hx, 0.55, hz + 0.04), (0.55, 0.55, 0.05), "plates", rot=rot, bevel=0.01)
    p.box((hx + 0.33, 0.55, hz - 0.03), (0.06, 0.34, 0.05), "dark", "s", rot=rot)
    p.box((hx + 0.38, 0.55, hz + 0.02), (0.10, 0.40, 0.03), "iron", "s", rot=rot)
    # Engine louvres on the nose over each track, and the exhausts that blow out sideways.
    for s in (-1, 1):
        x0 = 2.3
        z0 = DECK - (x0 - GLACIS_X) * SLOPE
        p.box((x0, s * 1.42, z0 + 0.06), (0.9, 0.52, 0.06), "iron", "s", rot=rot)
        for k in range(5):
            p.box((x0 - 0.36 + k * 0.18, s * 1.42, z0 + 0.10), (0.06, 0.48, 0.03), "dark", "d", rot=rot)
        p.box((2.6, s * (WALL_Y + 0.05), 1.25), (0.45, 0.10, 0.18), "iron", "s")
    # Back: two door leaves 0.9 m high (band colour, so the back reads), hinges and handles; tow eyes at the corners.
    for s in (-1, 1):
        y0, y1 = sorted((s * 0.03, s * 0.72))
        p.box((-3.575, (y0 + y1) / 2, 0.95), (0.05, y1 - y0, 0.90), "band", bevel=0.008)
        for z in (0.68, 1.22):
            p.box((-3.61, s * 0.74, z), (0.06, 0.08, 0.14), "iron", "d")
        p.box((-3.615, s * 0.12, 0.98), (0.05, 0.05, 0.20), "iron", "d")
        p.box((-3.6, s * 1.45, 0.75), (0.16, 0.12, 0.16), "iron", "s")
        p.box((3.62, s * 0.80, 0.80), (0.14, 0.12, 0.14), "iron", "s")
    # Rider deck behind the turret: a rail on posts round its sides and back (six ride, in two rows).
    for x in (-2.2, -2.9, -3.55):
        for s in (-1, 1):
            p.box((x, s * 1.70, DECK + 0.27), (0.05, 0.05, 0.50), "coat", "s")
    for s in (-1, 1):
        p.box((-2.875, s * 1.70, DECK + 0.52), (1.40, 0.05, 0.05), "coat", "s")
        p.box((-3.55, s * 1.2, DECK + 0.27), (0.05, 0.05, 0.50), "coat", "s")
    p.box((-3.55, 0.0, DECK + 0.52), (0.05, 3.45, 0.05), "coat", "s")
    # Skirt rails and five skirt strips a side down to the axles, each on two bolts.
    for s in (-1, 1):
        p.box((-0.05, s * 1.745, 0.97), (6.6, 0.13, 0.06), "coat", "s")
        xs = np.linspace(-3.25, 3.15, 6)
        for k in range(5):
            x0, x1 = xs[k] + 0.03, xs[k + 1] - 0.03
            p.box(((x0 + x1) / 2, s * 1.825, 0.69), (x1 - x0, 0.03, 0.58), "coat", bevel=0.006)
            for x in (x0 + 0.15, x1 - 0.15):
                p.bolt((x, s * 1.84, 0.92), (0, s, 0), "coat", 0.06)
    # Tracks: links on a band, round six double road wheels, a toothed sprocket in front, an idler behind, rollers on top.
    loop, step, circles = track_loop()
    for s in (-1, 1):
        y = s * TRACK_Y
        for (x, z), (tx, tz) in loop:
            t = Vector((tx, 0, tz))
            n = Vector((tz, 0, -tx))  # outward for a counter-clockwise loop
            m = Matrix((t, Vector((0, 1, 0)), n)).transposed()
            c = Vector((x, y, z))
            p.box(c, (step * 0.92, TRACK_W, 0.04), "iron", "d", m)
            p.box(c + n * 0.03, (0.035, TRACK_W * 0.92, 0.025), "iron", "d", m)
        band_low, band_high = [], []
        ring = []
        for (x, z), (tx, tz) in loop:
            n = Vector((tz, 0, -tx))
            c = Vector((x, y, z)) - n * 0.035
            ring.append([c + Vector((0, -0.33, 0)) - n * 0.01, c + Vector((0, 0.33, 0)) - n * 0.01, c + Vector((0, 0.33, 0)) + n * 0.01, c + Vector((0, -0.33, 0)) + n * 0.01])
        cos = [v for r in ring for v in r]
        nr = len(ring)
        faces = [[i * 4 + k, i * 4 + (k + 1) % 4, ((i + 1) % nr) * 4 + (k + 1) % 4, ((i + 1) % nr) * 4 + k] for i in range(nr) for k in range(4)]
        p.solid(cos, faces, "iron", "s")
        for cx, cz, r in circles:
            if r == 0.33:
                for dy in (-0.2, 0.2):
                    p.cyl((cx, y + dy, cz), "y", r, 0.2, "rubber")
                    p.cyl((cx, y + dy + 0.105 * (1 if dy > 0 else -1), cz), "y", 0.18, 0.02, "iron", seg=10)
            elif r == 0.08:
                p.cyl((cx, y, cz), "y", r, 0.5, "iron", seg=10)
            else:
                p.cyl((cx, y, cz), "y", r - 0.02, 0.55, "iron")
                if cx > 0:  # the sprocket's teeth
                    for k in range(12):
                        a = 2 * math.pi * k / 12
                        p.box((cx + (r - 0.01) * math.cos(a), y, cz + (r - 0.01) * math.sin(a)), (0.07, 0.6, 0.07), "iron", "d", Matrix.Rotation(-a, 3, "Y"))
        # The comb: an iron bar before the track with teeth raking back over it, on two brackets.
        p.box((3.56, y, 0.56), (0.08, 0.84, 0.12), "iron", "s")
        for k in range(7):
            p.box((3.47, y - 0.36 + k * 0.12, 0.50), (0.14, 0.05, 0.05), "iron", "d", Matrix.Rotation(math.radians(-25), 3, "Y"))
        for dy in (-0.38, 0.38):
            p.box((3.45, y + dy, 0.72), (0.26, 0.06, 0.30), "iron", "s")
    return p


def build_turret():
    p = Piece("ox_turret")
    # Two halves of the six-sided slab beside the slot, their tops under the roof slates.
    for s in (-1, 1):
        plan = [(1.8, s * SLOT), (1.8, s * 1.0), (0.9, s * 1.5), (-1.8, s * 1.5), (-1.8, s * SLOT)]
        if s < 0:
            plan.reverse()
        p.prism([(x, y, 0.0) for x, y in plan], [(x, y, roof_z(y) - 0.07) for x, y in plan], "plates", bevel=0.012)
    p.box((-0.15, 0, 0.025), (3.3, 2 * SLOT + 0.02, 0.05), "plates")         # the slot's floor
    p.box((1.57, 0, 0.08), (0.26, 2 * SLOT + 0.02, 0.16), "plates")          # its chin under the gun
    # Four slates a side, running along the turret, lapped: each one nearer the slot sits on the next one out.
    width = (ROOF_OUT - SLOT) / 4
    for s in (-1, 1):
        for k in range(4):
            yi, yo = SLOT + k * width - (0.0 if k == 0 else 0.04), SLOT + (k + 1) * width
            lift = 0.022 * (3 - k)
            corners = []
            for x_end, y in ((-1.95, yi), (None, yi), (None, yo), (-1.95, yo)):
                x = x_end if x_end is not None else roof_front(y)
                corners.append((x, s * y, roof_z(y) + lift))
            if s < 0:
                corners = [corners[0], corners[3], corners[2], corners[1]]
            p.slab(corners, 0.05, "plates", bevel=0.01)
            for x in np.arange(-1.75, roof_front(yo) - 0.12, 0.4):  # a row of bolts along each slate's low edge
                yb = yo - 0.05
                p.bolt((x, s * yb, roof_z(yb) + lift), (0, s * ROOF_TAN, 1))
    # The orange plate: 1.5 m long and 1.5 m across without the slot, half on each side of it, on the inner slates.
    for s in (-1, 1):
        y0, y1 = SLOT + 0.02, 1.10
        lift, low = 0.083, 0.060  # over the lapped slates (their tops step down outwards)
        c = [(-1.1, s * y0, roof_z(y0) + lift), (0.4, s * y0, roof_z(y0) + lift), (0.4, s * y1, roof_z(y1) + low), (-1.1, s * y1, roof_z(y1) + low)]
        p.slab(c if s > 0 else [c[0], c[3], c[2], c[1]], 0.02, "accent", bevel=0.005)
    # Back: a pale band across the rear wall (the turret's back reads), and the machine gun that looks behind.
    for s in (-1, 1):
        p.box((-1.815, s * 0.95, 0.66), (0.03, 1.1, 0.12), "band", bevel=0.004)
    p.box((-1.88, -0.80, 0.42), (0.16, 0.30, 0.26), "plates", bevel=0.008)
    p.cyl((-2.2, -0.80, 0.44), "x", 0.045, 0.5, "iron", seg=10)
    p.cyl((-2.6, -0.80, 0.44), "x", 0.022, 0.4, "iron", "d", seg=8)
    # Slits behind iron lids: one in each cheek and each half of the front.
    for s in (-1, 1):
        for (x, y, ang) in ((1.82, 0.7, 0.0), (1.36, 1.27, math.atan2(0.9, 0.5))):
            r = Matrix.Rotation(s * ang, 3, "Z")
            out = Vector((math.cos(ang), s * math.sin(ang), 0))
            p.box(Vector((x, s * y, 0.50)) + out * 0.01, (0.04, 0.26, 0.05), "dark", "s", rot=r)
            p.box(Vector((x, s * y, 0.56)) + out * 0.04, (0.08, 0.32, 0.03), "iron", "s", rot=r)
    # Six smoke tins, three a side on a rack near the back, pointing up and out.
    for s in (-1, 1):
        p.box((-1.1, s * 1.53, 0.42), (0.9, 0.06, 0.12), "coat", "s")
        for k in range(3):
            p.cyl((-1.4 + k * 0.3, s * 1.62, 0.50), (0, s * 0.6, 0.8), 0.07, 0.26, "coat", seg=10)
    # A small commander's hatch on the left slates, the gunner's sight box on the right front, grab bars.
    p.slab([(-1.8, 0.95, roof_z(0.95) + 0.07), (-1.25, 0.95, roof_z(0.95) + 0.07), (-1.25, 1.35, roof_z(1.35) + 0.05), (-1.8, 1.35, roof_z(1.35) + 0.05)], 0.04, "plates", bevel=0.006)
    p.box((1.1, -0.75, roof_z(0.75) + 0.16), (0.36, 0.28, 0.22), "plates", bevel=0.008)
    p.box((1.29, -0.75, roof_z(0.75) + 0.18), (0.02, 0.20, 0.05), "dark", "s")
    for s in (-1, 1):
        p.box((-0.2, s * 1.54, 0.66), (1.4, 0.03, 0.03), "iron", "d")
    return p


def build_gun():
    p = Piece("ox_gun")
    # The gun's back: lies in the slot flush with the roof; dip the gun and it rises out (the neck). Pale (panel
    # colour), so the neck reads from far away (VEHICLES.md: "make the neck taller and paler").
    p.box((-0.825, 0, 0.20), (1.85, 0.56, 0.70), "panel", bevel=0.012)
    for x in np.arange(-1.6, 0.0, 0.3):
        for y in (-0.2, 0.2):
            p.bolt((x, y, 0.55), (0, 0, 1), "panel")
    p.cyl((0, 0, 0), "y", 0.10, 0.72, "iron", seg=12)                          # trunnions
    p.box((0.43, 0, 0.0), (0.14, 1.0, 0.76), "plates", bevel=0.012)             # mantlet
    p.box((0.565, 0, 0.0), (0.13, 0.52, 0.52), "plates", bevel=0.01)
    # The barrel in two rings, an iron collar at each joint, the pale ring at the mouth, the bore.
    p.cyl((0.68, 0, 0), "x", 0.23, 0.12, "iron", "z")
    p.cyl((1.30, 0, 0), "x", 0.19, 1.12, "plates", "z")
    p.cyl((1.92, 0, 0), "x", 0.23, 0.12, "iron", "z")
    p.cyl((2.515, 0, 0), "x", 0.165, 1.07, "plates", "z")
    p.cyl((3.125, 0, 0), "x", 0.20, 0.15, "pale", "z")
    p.cyl((3.203, 0, 0), "x", 0.055, 0.008, "dark", seg=10)
    # The machine gun beside it, on its right.
    p.box((0.58, -0.38, 0.16), (0.14, 0.12, 0.12), "plates")
    p.cyl((0.92, -0.38, 0.16), "x", 0.022, 0.55, "iron", "d", seg=8)
    return p


PIVOTS = {"ox_hull": Vector(), "ox_turret": TURRET_AT, "ox_gun": TURRET_AT + GUN_AT}


# ---- Textures ---------------------------------------------------------------------------------------------------
def unwrap(obj):
    """z faces: Smart UV Project and pack into the left 0.88 of the square. s and d faces: a small swatch of their
    zone in the right-hand column (they share texels: one colour, no markings)."""
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    unique = {i for i, m in enumerate(mesh.materials) if m.name.startswith("z.")}
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    for poly in mesh.polygons:
        poly.select = poly.material_index in unique
    for e in mesh.edges:
        e.select = False
    for v in mesh.vertices:
        v.select = False
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.context.tool_settings.mesh_select_mode = (False, False, True)
    margin = 10 / TEX
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=margin, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, margin_method="FRACTION", margin=margin)
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = mesh.uv_layers.active.data
    for poly in mesh.polygons:
        name = mesh.materials[poly.material_index].name
        if poly.material_index in unique:
            for li in poly.loop_indices:
                uv[li].uv = uv[li].uv * 0.88
            continue
        j = ZONE_ORDER.index(name.split(".", 1)[1])
        cu, cv = 0.94, 0.05 + 0.1 * j
        n = poly.normal
        for li in poly.loop_indices:
            co = mesh.vertices[mesh.loops[li].vertex_index].co
            a, b = common.box_uv(co, n, 1.0)
            uv[li].uv = (cu + 0.03 * math.sin(a * 2.1 + b), cv + 0.03 * math.sin(b * 1.7 - a))


def noise(size, seed):
    """Soft value noise 0..1 (a few octaves), for grain under the paint and the order it chips in."""
    rng = np.random.default_rng(seed)
    out = np.zeros((size, size), np.float32)
    amp, total = 1.0, 0.0
    for cells in (8, 32, 128, 512):
        g = rng.random((cells + 1, cells + 1)).astype(np.float32)
        t = np.linspace(0, cells, size, endpoint=False)
        i = t.astype(int)
        f = t - i
        f = f * f * (3 - 2 * f)
        a = g[i][:, i] * (1 - f)[None, :] + g[i][:, i + 1] * f[None, :]
        b = g[i + 1][:, i] * (1 - f)[None, :] + g[i + 1][:, i + 1] * f[None, :]
        out += amp * (a * (1 - f)[:, None] + b * f[:, None])
        total += amp
        amp *= 0.55
    return out / total


def write_rgba(path, img):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    h, w, _ = img.shape
    raw = b"".join(b"\0" + img[r].tobytes() for r in range(h))

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    with open(path, "wb") as fh:
        fh.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b""))


def paint_maps(obj, model, seed):
    """Diffuse (neutral grey where painted, alpha 1; real colour, alpha 0, where not), arm (AO, roughness, metal, chip
    order in alpha), paint (R coat, G panel, B accent, A band) and a flat nor_gl, all TEX square."""
    mesh = obj.data
    mesh.calc_loop_triangles()
    uv = mesh.uv_layers.active.data
    W = H = TEX
    grain, chip = noise(TEX, seed), noise(TEX, seed + 1)
    diffuse = np.zeros((H, W, 4), np.uint8)
    arm = np.zeros((H, W, 4), np.uint8)
    paint = np.zeros((H, W, 4), np.uint8)
    filled = np.zeros((H, W), bool)
    rng = random.Random(seed)
    tone = {}

    def put(yy, xx, zone, face, swatch):
        ch, painted, _, albedo, rough, metal = ZONES[zone]
        g = grain[yy, xx]
        n = len(yy)
        if painted:
            grey = np.clip(128 + face + (g - 0.5) * 30, 90, 170).astype(np.uint8)
            diffuse[yy, xx] = np.stack([grey, grey, grey, np.full(n, 255, np.uint8)], -1)
            order = np.full(n, 0.12) if swatch else np.clip(0.25 + chip[yy, xx] * 0.75, 0, 1)
            arm[yy, xx] = np.stack([np.full(n, 245), np.full(n, round(rough * 255)), np.zeros(n), order * 255], -1).astype(np.uint8)
        else:
            col = np.clip(np.array(albedo)[None, :] * (0.9 + 0.2 * g[:, None]), 0, 255).astype(np.uint8)
            diffuse[yy, xx] = np.concatenate([col, np.zeros((n, 1), np.uint8)], -1)
            arm[yy, xx] = np.stack([np.full(n, 235), np.full(n, round(rough * 255)), np.full(n, round(metal * 255)), np.full(n, 255)], -1).astype(np.uint8)
        pv = np.zeros((n, 4), np.uint8)
        if ch is not None:
            pv[:, ch] = 255
        paint[yy, xx] = pv
        filled[yy, xx] = True

    # The swatches: one square of each zone in the right-hand column, for every face that shares texels.
    for zone in {m.name.split(".", 1)[1] for m in mesh.materials if not m.name.startswith("z.")}:
        j = ZONE_ORDER.index(zone)
        cu, cv = 0.94, 0.05 + 0.1 * j
        xs = np.arange(int((cu - 0.036) * W), int((cu + 0.036) * W))
        ys = np.arange(int((1 - cv - 0.036) * H), int((1 - cv + 0.036) * H))
        yy, xx = [a.ravel() for a in np.meshgrid(ys, xs, indexing="ij")]
        put(yy, xx, zone, 0.0, True)
    for tri in mesh.loop_triangles:
        name = mesh.materials[tri.material_index].name
        kind, zone = name.split(".", 1)
        if kind != "z":
            continue
        pts = np.array([(uv[li].uv[0] * W - 0.5, (1 - uv[li].uv[1]) * H - 0.5) for li in tri.loops])
        x0, y0 = np.floor(pts.min(0)).astype(int)
        x1, y1 = np.ceil(pts.max(0)).astype(int)
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, W - 1), min(y1, H - 1)
        if x1 < x0 or y1 < y0:
            continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        (ax, ay), (bx, by), (cx, cy) = pts
        d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(d) < 1e-12:
            continue
        l1 = ((by - cy) * (xs - cx) + (cx - bx) * (ys - cy)) / d
        l2 = ((cy - ay) * (xs - cx) + (ax - cx) * (ys - cy)) / d
        inside = (l1 >= -0.02) & (l2 >= -0.02) & (1 - l1 - l2 >= -0.02)
        if not inside.any():
            continue
        put(ys[inside], xs[inside], zone, tone.setdefault(tri.polygon_index, rng.uniform(-6, 6)), False)
    # Spread every map a few pixels past the islands so nothing bleeds in from the empty space (mips, far views).
    for _ in range(6):
        grow = ~filled
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            src = np.roll(np.roll(filled, dy, 0), dx, 1) & grow
            for img in (diffuse, arm, paint):
                img[src] = np.roll(np.roll(img, dy, 0), dx, 1)[src]
            filled |= src
            grow = ~filled
    empty = ~filled
    diffuse[empty] = (128, 128, 128, 0)
    arm[empty] = (255, 200, 0, 255)
    folder = common.own_set_dir(model, "body")
    write_rgba(os.path.join(folder, "Diffuse.png"), diffuse)
    write_rgba(os.path.join(folder, "arm.png"), arm)
    write_rgba(os.path.join(folder, "paint.png"), paint)
    common.write_png(os.path.join(folder, "nor_gl.png"), TEX, TEX, (128, 128, 255, 255))
    used = filled.mean()
    print(f"  {model}: maps written to {folder} ({used * 100:.0f}% of the square used)")


def vertex_masks(obj, dirt_from):
    """COLOR_0: r snow allowance (none here), g dirt (low down), b cavity, a edge wear."""
    mesh = obj.data
    col = mesh.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
    for v in mesh.vertices:
        z = v.co.z + dirt_from
        col.data[v.index].color = (0.0, max(0.0, min(1.0, 1.0 - z / 1.3)) * 0.8, 1.0, 1.0)
    mesh.color_attributes.active_color = col
    common.bake_cavity(obj, rays=10, distance=0.5)
    common.edge_wear(obj, amount=0.7)


def lod1(obj):
    """The far level: no detail faces (bolts, teeth, link plates; the track band stays), then thinned to the budget."""
    far = obj.copy()
    far.data = obj.data.copy()
    bpy.context.scene.collection.objects.link(far)
    bm = bmesh.new()
    bm.from_mesh(far.data)
    detail = {i for i, m in enumerate(far.data.materials) if m.name.startswith("d.")}
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in detail], context="FACES")
    bm.to_mesh(far.data)
    bm.free()
    tris = common.triangle_count(far)
    if tris > BUDGET[1] * 0.95:
        mod = far.modifiers.new("thin", "DECIMATE")
        mod.ratio = BUDGET[1] * 0.9 / tris
        bpy.ops.object.select_all(action="DESELECT")
        far.select_set(True)
        bpy.context.view_layer.objects.active = far
        bpy.ops.object.modifier_apply(modifier="thin")
    return far


def to_own(obj):
    mat = common.own_material("body")
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.material_index = 0


# ---- Sidecars ---------------------------------------------------------------------------------------------------
def game(v):
    """Blender (X front, Y left, Z up) to the game's model axes (X front, Y up, Z right)."""
    return [round(v[0], 4), round(v[2], 4), round(-v[1], 4)]


def write_sidecars(loop):
    note = "Written by tools/blender/build_ox.py. Faces +X, origin as in ox.vehicle.json. Paint zones 'machine': the soldier's channels (R coat, G panel, B accent, A band; none plates), but the accent (the roof plate) is coloured on both sides."
    bodies = {
        "ox_hull": {"height": 1.6, "radius": 3.7, "number": [0.0, 1.01, 0.42, 0.2]},
        "ox_turret": {"height": 1.25, "radius": 2.1, "number": [0, 0, 0, 0]},
        "ox_gun": {"height": 0.8, "radius": 3.3, "number": [0, 0, 0, 0]},
    }
    for name, b in bodies.items():
        common.write_json(name + ".body.json", {
            "_": note, "height": b["height"], "radius": b["radius"], "acts": {}, "looks": {}, "glow": [0, 0, 0],
            "paint": {"zones": "machine", "bare": [0.20, 0.20, 0.21], "rim": [0.42, 0.40, 0.38], "number": b["number"]}})
    bottom = sorted({round(x, 3) for (x, z), _ in loop if z < 0.05})
    xs = np.linspace(bottom[0] + 0.1, bottom[-1] - 0.1, 7)
    turret_world = TURRET_AT
    gun_world = TURRET_AT + GUN_AT
    deck_seats = [game((x, y, DECK + 0.45)) for x in (-2.55, -3.15) for y in (-1.1, 0.0, 1.1)]
    common.write_json("ox.vehicle.json", {
        "_": "The Ox (docs/design/VEHICLES.md). Three bodies: ox_hull (origin on the ground under the hull's middle), ox_turret riding it at turret_at (hull frame, game axes: X front, Y up, Z right), ox_gun at gun_at in the turret's frame, pitching about its Z axis: down to gun_pitch.down degrees (its iron back then rises neck_rise m out of the roof), up to gun_pitch.up. Collision boxes and points are in the whole tank's frame at rest, turret ahead, gun level. muzzle and coax are in the gun's frame, rear_gun in the turret's.",
        "kind": "tracked", "sink": 0.03,
        "pieces": {"Hull": "ox_hull", "Turret": "ox_turret", "Gun": "ox_gun"},
        "turret": "Turret", "gun": "Gun",
        "turret_at": game(TURRET_AT), "gun_at": game(GUN_AT),
        "gun_pitch": {"down": DIP, "up": LIFT}, "neck_rise": 0.6,
        "muzzle": [MUZZLE_X, 0.0, 0.0], "coax": game((1.2, -0.38, 0.16)),
        "rear_gun": {"at": game((-2.85, -0.80, 0.44)), "dir": [-1.0, 0.0, 0.0]},
        "exhaust": [game((2.85, 1.73, 1.25)), game((2.85, -1.73, 1.25))], "exhaust_dir": [0.3, 0.2, 0.0],
        "contacts": [game((x, s * TRACK_Y, 0.0)) for s in (1, -1) for x in xs],
        "wheels": {}, "tracks": [],
        "track_y": TRACK_Y, "track_width": TRACK_W,
        "size": {"long": 7.2, "wide": 3.6, "high": 2.7, "gun_out": round(TURRET_AT.x + GUN_AT.x + MUZZLE_X - HALF_L, 3)},
        "deck": {"centre": game((-2.85, 0.0, DECK)), "half": [0.7, 0.0, 1.65], "seats": deck_seats},
        "door": {"at": game((-3.62, 0.0, 0.95)), "out": [-1.0, 0.0, 0.0]},
        "exits": [game((-4.3, 0.9, 0.0)), game((-4.3, -0.9, 0.0))],
        "collision": [
            {"node": "Hull", "centre": game((0.0, 0.0, 0.98)), "half": [3.6, 0.56, 1.8], "rotation": [0, 0, 0, 1]},
            {"node": "Hull", "centre": game((0.0, 0.0, 0.45)), "half": [3.5, 0.45, 1.85], "rotation": [0, 0, 0, 1]},
            {"node": "Turret", "centre": game((turret_world.x, 0.0, DECK + 0.6)), "half": [1.9, 0.6, 1.6], "rotation": [0, 0, 0, 1]},
            {"node": "Gun", "centre": game((gun_world.x + 1.9, 0.0, gun_world.z)), "half": [1.35, 0.22, 0.22], "rotation": [0, 0, 0, 1]},
        ],
    })


# ---- Build ------------------------------------------------------------------------------------------------------
def make_pieces():
    return {"ox_hull": build_hull().finish(), "ox_turret": build_turret().finish(), "ox_gun": build_gun().finish()}


def build():
    common.reset_scene()
    loop, _, _ = track_loop()
    pieces = make_pieces()
    for seed, (name, obj) in enumerate(pieces.items()):
        print(f"{name}: {common.triangle_count(obj)} triangles at LOD0")
        unwrap(obj)
        paint_maps(obj, name, 11 + seed * 7)
        vertex_masks(obj, PIVOTS[name].z)
    for name, obj in pieces.items():
        far = lod1(obj)
        for o in (obj, far):
            to_own(o)
            common.triangulate_ngons(o)
        obj.name, far.name = "LOD0", "LOD1"
        common.export_glb([obj, far], os.path.join(common.MODELS, name + ".glb"), BUDGET[0], BUDGET[1])
        obj.name, far.name = name, name + "_far"
        far.hide_render = True
        if name != "ox_hull":
            obj.location = PIVOTS[name]
            far.location = PIVOTS[name]
    write_sidecars(loop)
    common.save_work("ox")


# ---- Render -----------------------------------------------------------------------------------------------------
def shade(mat, zone):
    _, _, hexcol, _, rough, metal = ZONES[zone]
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    tex = nt.nodes.new("ShaderNodeTexNoise")
    tex.inputs["Scale"].default_value = 6.0
    tex.inputs["Detail"].default_value = 6.0
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs[0].default_value = 0.35
    mix.inputs[6].default_value = lin(hexcol) + (1.0,)
    nt.links.new(tex.outputs["Color"], mix.inputs[7])
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal if zone not in ("plates", "coat", "panel", "accent", "band") else 0.1


def plain(name, rgb, rough=0.9):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = lin(rgb) + (1.0,)
    b.inputs["Roughness"].default_value = rough
    return m


def scene_setup():
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 40
    sc.cycles.use_denoising = True
    sc.cycles.denoiser = "OPENIMAGEDENOISE"
    sc.cycles.max_bounces = 4
    sc.render.film_transparent = False
    sc.render.image_settings.file_format = "PNG"
    world = bpy.data.worlds.new("sky")
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = lin("9AA3A8") + (1.0,)
    bg.inputs["Strength"].default_value = 1.5
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 4.5
    sun.data.angle = math.radians(3)
    sun.rotation_euler = (math.radians(50), 0, math.radians(-35))
    sc.collection.objects.link(sun)
    ground = bpy.data.meshes.new("ground")
    ground.from_pydata([(-60, -60, 0), (60, -60, 0), (60, 60, 0), (-60, 60, 0)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new("ground", ground)
    ground.materials.append(plain("earth", "5E5446", 0.95))
    sc.collection.objects.link(g)
    return sc


def stand_in_man(at):
    """A plain 1.8 m figure for scale."""
    sc = bpy.context.scene
    mesh = bpy.data.meshes.new("man")
    bm = bmesh.new()
    for c, s in (((0, 0, 0.45), (0.25, 0.35, 0.9)), ((0, 0, 1.25), (0.3, 0.5, 0.7)), ((0, 0, 1.7), (0.24, 0.24, 0.22))):
        r = bmesh.ops.create_cube(bm, size=1.0)
        for v in r["verts"]:
            v.co = Vector((v.co.x * s[0] + c[0], v.co.y * s[1] + c[1], v.co.z * s[2] + c[2]))
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(plain("man", "6B6A62"))
    obj = bpy.data.objects.new("man", mesh)
    obj.location = at
    sc.collection.objects.link(obj)


def bank_and_bug():
    """For the neck test: a bank of earth before the tank and a low dark body at its foot."""
    sc = bpy.context.scene
    mesh = bpy.data.meshes.new("bank")
    mesh.from_pydata([(5.0, -4, 0), (6.4, -4, 1.2), (8.5, -4, 1.2), (8.5, -4, 0), (5.0, 4, 0), (6.4, 4, 1.2), (8.5, 4, 1.2), (8.5, 4, 0)], [],
                     [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)])
    mesh.materials.append(plain("bank", "54493B"))
    sc.collection.objects.link(bpy.data.objects.new("bank", mesh))
    bug = bpy.data.meshes.new("bug")
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=6, radius=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * 1.1, v.co.y * 0.7, max(v.co.z, -0.1) * 0.55 + 0.05))
    bm.to_mesh(bug)
    bm.free()
    bug.materials.append(plain("bug", "3A2A2C", 0.5))
    b = bpy.data.objects.new("bug", bug)
    b.location = (4.6, 0, 0)
    sc.collection.objects.link(b)


def camera(name, loc, target, lens=50.0, ortho=None):
    cam = bpy.data.objects.new(name, bpy.data.cameras.new(name))
    cam.location = loc
    d = Vector(target) - Vector(loc)
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    if ortho:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = ortho
    else:
        cam.data.lens = lens
    bpy.context.scene.collection.objects.link(cam)
    return cam


def render():
    common.reset_scene()
    sc = scene_setup()
    pieces = make_pieces()
    for obj in pieces.values():
        for m in obj.data.materials:
            shade(m, m.name.split(".", 1)[1])
    pieces["ox_turret"].location = TURRET_AT
    gun = pieces["ox_gun"]
    gun.location = TURRET_AT + GUN_AT
    os.makedirs(RENDERS, exist_ok=True)
    stand_in_man((-4.6, -2.2, 0))
    centre = Vector((0.3, 0, 1.2))
    shots = [
        ("ox_front34", (11.5, -9.5, 5.0), centre, 45, None, (1600, 1000), 0.0),
        ("ox_side", (0.2, -30, 1.4), (0.2, 0, 1.4), None, 11.5, (1600, 800), 0.0),
        ("ox_rear34", (-11.5, 9.0, 5.5), centre, 45, None, (1600, 1000), 0.0),
        ("ox_top", (0.4, 0, 30), (0.4, 0, 0), None, 9.5, (1400, 1000), 0.0),
    ]
    for name, loc, target, lens, ortho, (w, h), dip in shots:
        sc.render.resolution_x, sc.render.resolution_y = w, h
        if name == "ox_top":
            cam = camera(name, loc, target, ortho=ortho)
            cam.rotation_euler = (0, 0, 0)
        else:
            cam = camera(name, loc, target, lens or 50, ortho)
        sc.camera = cam
        gun.rotation_euler = (0, math.radians(dip), 0)
        sc.render.filepath = os.path.join(RENDERS, name + ".png")
        bpy.ops.render.render(write_still=True)
        print("  rendered", sc.render.filepath)
    # The neck test (VEHICLES.md): two small pictures at game height, gun level and gun down over a bank, a bug below.
    bpy.data.objects.remove(bpy.data.objects["man"])
    bank_and_bug()
    for name, dip in (("ox_neck_level", 0.0), ("ox_neck_dipped", DIP)):
        sc.render.resolution_x, sc.render.resolution_y = 900, 560
        cam = camera(name, (1.0, -24, 21), (1.5, 0, 1.0), 50)
        sc.camera = cam
        gun.rotation_euler = (0, math.radians(dip), 0)
        sc.render.filepath = os.path.join(RENDERS, name + ".png")
        bpy.ops.render.render(write_still=True)
        print("  rendered", sc.render.filepath)


if __name__ == "__main__":
    mode = (common.script_args() or ["build"])[0]
    {"build": build, "render": render}[mode]()
    print("build_ox done:", mode)
