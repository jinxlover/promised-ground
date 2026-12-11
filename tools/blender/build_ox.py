"""The Ox, the battle tank (docs/design/VEHICLES.md "The Ox", GAME_BIBLE 8.7 / 8.13). Our own design, built in code.

Run headless, one job at a time, through the cutoff:
    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/build_ox.py -- build
    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/build_ox.py -- render

build  : makes three pieces, paints their masks, exports assets/models/ox_hull.glb, ox_turret.glb, ox_gun.glb, their
         <piece>.body.json (crowd format, docs/BODIES.md), ox.vehicle.json (how they fit together) and the textures in
         assets/textures/models/ox_<piece>/body/ (Diffuse, nor_gl, arm, paint). Keeps E:/Dirtside-data/blender/ox.blend.
render : imports the exported .glb files with their own maps, coloured in the default colours (Registry Issue: black
         plates, white nose plate, orange roof plate) the way crowd.frag reads the masks (chips, dust, worn edges),
         Cycles on the processor at low samples, to E:/Dirtside-data/build4-prep/tank-renders/ox_r2_*.png (run build first).

Round 2 (the owner on round 1): the rear machine gun stands on the deck rail on a pintle, an ammo box under it and a belt
from the box into the gun's feed. The belt is its own mesh node `belt` under the hull's LOD0, its UVs laid along its
length inside BELT_RECT, so the game scrolls it as feeding (ox.vehicle.json "belt"). More detail: bevels, weld seams,
panel lines, bolt rows, toothed links, sprocket and idler teeth, wheel rims and hubs, tools and stowage, hatches with
hinges, periscopes, chips and dust low down, and the pale line on the plates' cut edges (kind c faces).

v0.1.2 (lasers W2, plan B16; GAME_BIBLE 8.20): the deck gun is a laser machine gun. Its slotted jacket and flash hider are
a cooling sleeve full of round holes with an emitter head and lens; the ammunition box is a cartridge drum (a fat round
pack on its side, a pressed cross on each face, a window round its rim); the belt is a power lead from the drum into the
gun. The lead keeps the belt's node, UV strip and period (ox.vehicle.json "belt"), so the game still slides it as the
gunner fires: the strip is painted as a dark cable with bright bands, so the slide reads as charge running into the gun.

Shape, in Blender metres (X the front, Y the tank's left, Z up; the game gets X front, Y up, Z its right):
- Hull 7.2 long, 3.6 wide without skirts. Engine under a long low nose: 2.1 m, 18 degrees, tip 0.87 m up. Turret
  centre 0.3 m behind the hull's. Behind the turret a 1.5 m rider deck with a rail; under it a two-leaf back door
  0.9 m high. Tracks 0.75 wide, five skirt strips a side on two bolts each, a toothed comb before each track.
- Turret: a blunt six-sided slab 3.0 wide, 3.6 long, 1.15 high. Two roof halves of four slates each slope outwards
  from a 0.7 m slot along its whole length; the slates run along the turret and lap, the roof overhangs the walls by
  15 cm. One orange plate across the slot. (Round 1's machine gun in the turret's back is now on the deck rail.)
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
import vehicle_kit as vk  # noqa: E402
import vehicle_tracks as vt  # noqa: E402

RENDERS = r"E:\Dirtside-data\build4-prep\tank-renders"
ROUND = "ox_r2_"      # render file prefix; never overwrite an earlier round (OWNER_LOOP.md)
TEX = 1024            # map size of every set (the paint masks of all kinds share one size: 1024)
BUDGET = (40000, 12000)  # like the truck: LOD0, LOD1 (per file, check_assets.py); the whole tank stays inside it too
LOD1_CAP = {"ox_hull": 9000, "ox_hull_damaged": 9000, "ox_turret": 2200, "ox_gun": 800}   # the three far levels together: the truck's 12k
PACK = 0.80           # the own unwrap fills the left of the square up to here (v0.1.2: 0.855 before the track strips)
TRACK_LEFT = (0.803, 0.02, 0.829, 0.98)   # v0.1.2 (vehiclelook): each track's links on their own strip, slid as it runs
TRACK_RIGHT = (0.833, 0.02, 0.859, 0.98)
WRECK_BUDGET = (40000, 10000)  # v0.1.2: the burnt Ox, one file (the whole tank's budget)
SOOT = []                      # v0.1.2: [(centre (Blender, hull frame), radius)] soot patches of the model being painted
BELT_RECT = (0.862, 0.02, 0.898, 0.98)   # u0, v0, u1, v1 of the belt's strip (hull maps): whole rounds along v
CUT_RECT = (0.905, 0.955, 0.975, 0.99)   # the cut-edge strip: dark, a pale line across the middle
ROUND_PITCH = 0.022   # metres from one round of the belt to the next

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
    "cut": (None, False, "3A3835", (58, 56, 53), 0.60, 0.30),      # kind c only: a plate's cut edge, pale line in CUT_RECT
    "brass": (None, False, "201F1E", (32, 31, 30), 0.55, 0.20),    # kind b only: the deck gun's power lead (v0.1.2), painted in BELT_RECT
}
ZONE_ORDER = list(ZONES)[:9]   # the swatch column (kinds s and d)

# The rear machine gun on the deck rail (hull frame, Blender axes). The pintle stands on the deck at the back rail's
# middle; the gun looks back over it; its ammo box hangs on the pintle's left, under the feed; the belt rises into it.
MG_PINTLE = Vector((-3.55, 0.0, 2.22))    # where it turns (top of the post)
MG_Z = 2.30                               # the gun's bore height
MG_MUZZLE = Vector((-4.38, 0.0, MG_Z))
MG_FEED = Vector((-3.465, 0.07, 2.31))    # the belt enters here (the feed tray, the gun's left)
MG_BOX = (Vector((-3.465, 0.20, 1.86)), (0.30, 0.13, 0.22))  # the cartridge drum's place: centre, size (under the rail; v0.1.2)
BELT_X = (-3.482, -3.448)                 # the power lead's width (v0.1.2: a cable, not a belt of rounds), clear of the rail
MG_SLEEVE = (-3.70, -4.20, 0.042)         # v0.1.2: the cooling sleeve from, to (x) and its radius
MG_DRUM_R = 0.115                         # v0.1.2: the cartridge drum's radius (its axis across the gun, Y)


def lin(hexstr):
    v = int(hexstr, 16)
    return tuple(((c / 255) / 12.92 if c / 255 <= 0.04045 else ((c / 255 + 0.055) / 1.055) ** 2.4) for c in (v >> 16 & 255, v >> 8 & 255, v & 255))


# ---- Geometry ---------------------------------------------------------------------------------------------------
class Piece:
    """One exported piece. Faces carry a material per zone and kind: z (own unwrap), s (shares a small swatch of its
    zone: wheels, links, rails), d (detail: swatch, and left out of LOD1: bolts, teeth, grousers, welds), c (a plate's
    cut edge: the shared strip with the pale line) and b (the belt: its own strip, laid along its length)."""

    burnt = False

    def __init__(self, name):
        self.name, self.bm, self.keys = name, bmesh.new(), []
        self.belt_s = self.bm.verts.layers.float.new("belt_s")   # along the belt: 0 at the box, 1 at the gun
        self.belt_t = self.bm.verts.layers.float.new("belt_t")   # across it: 0 at the cases' end, 1 at the bullets'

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

    def box(self, centre, size, zone, kind="z", rot=None, bevel=0.0, cut=False):
        """cut: the box is a plate (skirts): its edge faces round the thinnest side show the cut line."""
        c, (sx, sy, sz) = Vector(centre), size
        m = rot or Matrix.Identity(3)
        low = [c + m @ Vector((x * sx / 2, y * sy / 2, -sz / 2)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        high = [c + m @ Vector((x * sx / 2, y * sy / 2, sz / 2)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        fs = self.prism(low, high, zone, kind, bevel)
        if cut:
            k = min(range(3), key=lambda i: size[i])
            self.mark_cut(fs, m @ Vector([1.0 if i == k else 0.0 for i in range(3)]))
        return fs

    def mark_cut(self, fs, normal):
        """A plate's cut edge (the faces square to its face) shows what it is made of: a thin pale line (VEHICLES.md
        section 2, plates that are half bug)."""
        n = Vector(normal).normalized()
        mi = self.mat("cut", "c")
        for f in fs:
            if f.is_valid:
                f.normal_update()
                if abs(f.normal.dot(n)) < 0.25:
                    f.material_index = mi

    def weld(self, a, b, normal, zone="plates", width=0.024, step=0.055):
        """A weld bead along a joint: short lumps side by side, every other one a little wider and turned."""
        a, b, n = Vector(a), Vector(b), Vector(normal).normalized()
        length = (b - a).length
        t = (b - a) / length
        count = max(1, int(length / step))
        for k in range(count):
            c = a + t * (length * (k + 0.5) / count)
            turn = Matrix.Rotation(0.35 if k % 2 else -0.35, 3, n)
            tt = turn @ t
            m = Matrix((tt, n.cross(tt), n)).transposed()
            self.box(c + n * 0.005, (length / count * 1.1, width * (0.8 + 0.3 * (k % 2)), 0.014), zone, "d", m)

    def line(self, a, b, normal, width=0.012):
        """A panel line: a thin dark strip lying on the plate."""
        a, b, n = Vector(a), Vector(b), Vector(normal).normalized()
        t = (b - a).normalized()
        m = Matrix((t, n.cross(t), n)).transposed()
        self.box((a + b) / 2 + n * 0.002, ((b - a).length, width, 0.004), "dark", "d", m)

    def tube(self, pts, r, zone, kind="s", seg=6):
        """A round tube through points (cable), its rings carried along without twisting."""
        pts = [Vector(p) for p in pts]
        tangents = [(pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(len(pts))]
        a = tangents[0].orthogonal().normalized()
        cos = []
        for p, t in zip(pts, tangents):
            a = (a - t * a.dot(t)).normalized()
            b = t.cross(a)
            cos += [p + (a * math.cos(2 * math.pi * k / seg) + b * math.sin(2 * math.pi * k / seg)) * r for k in range(seg)]
        faces = [[i * seg + k, i * seg + (k + 1) % seg, (i + 1) * seg + (k + 1) % seg, (i + 1) * seg + k]
                 for i in range(len(pts) - 1) for k in range(seg)]
        return self.solid(cos, faces, zone, kind)

    def hinge(self, centre, axis, length, r=0.028):
        self.cyl(centre, axis, r, length, "iron", "d", seg=8)

    def belt(self, path, width_x, thick=0.012, zone="brass"):
        """The ammo belt: a ribbon along `path` (points from the box to the gun), its width along X (the rounds lie
        along the bore). Top, bottom and both edges have their own vertices, each carrying belt_s (along) and belt_t
        (across), so unwrap() lays the whole belt along its strip and the game can scroll it."""
        pts = [Vector(p) for p in path]
        run = [0.0]
        for i in range(1, len(pts)):
            run.append(run[-1] + (pts[i] - pts[i - 1]).length)
        x0, x1 = width_x
        mi = self.mat(zone, "b")
        rings = []
        for i, p in enumerate(pts):
            t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            n = t.cross(Vector((1, 0, 0))).normalized()   # the belt's face normal
            rings.append((p, n, run[i] / run[-1]))
        faces = []

        def strip(corner_a, corner_b, ta, tb, facing):
            first = None
            for p, n, s in rings:
                va = self.bm.verts.new(corner_a(p, n))
                vb = self.bm.verts.new(corner_b(p, n))
                va[self.belt_s], va[self.belt_t] = s, ta
                vb[self.belt_s], vb[self.belt_t] = s, tb
                if first is not None:
                    f = self.bm.faces.new([first[0], va, vb, first[1]])
                    f.normal_update()
                    if f.normal.dot(facing(n)) < 0:
                        f.normal_flip()
                    faces.append(f)
                first = (va, vb)
        half = thick / 2
        strip(lambda p, n: Vector((x1, p.y, p.z)) + n * half, lambda p, n: Vector((x0, p.y, p.z)) + n * half, 0.0, 1.0, lambda n: n)    # top
        strip(lambda p, n: Vector((x0, p.y, p.z)) - n * half, lambda p, n: Vector((x1, p.y, p.z)) - n * half, 1.0, 0.0, lambda n: -n)   # under
        strip(lambda p, n: Vector((x0, p.y, p.z)) + n * half, lambda p, n: Vector((x0, p.y, p.z)) - n * half, 1.0, 0.92, lambda n: Vector((-1, 0, 0)))  # bullets' edge
        strip(lambda p, n: Vector((x1, p.y, p.z)) - n * half, lambda p, n: Vector((x1, p.y, p.z)) + n * half, 0.0, 0.08, lambda n: Vector((1, 0, 0)))   # cases' edge
        for f in faces:
            f.material_index = mi
        return run[-1]

    hole = vk.Piece.hole   # v0.1.2 (vehiclelook): shot holes on the damaged Ox

    def side_prism(self, profile, y0, y1, zone, kind="z", bevel=0.0):
        """A side profile [(x, z)] pushed from y0 to y1."""
        return self.prism([(x, y0, z) for x, z in profile], [(x, y1, z) for x, z in profile], zone, kind, bevel)

    def slab(self, top, thick, zone, kind="z", bevel=0.0, up=None, cut=None):
        """A plate whose top face has these four corners, `thick` deep below it (`up`: which way its top faces).
        cut (default: black plates do): its edge faces show the pale cut line."""
        top = [Vector(p) for p in top]
        n = (top[1] - top[0]).cross(top[3] - top[0]).normalized()
        if (up is not None and n.dot(Vector(up)) < 0) or (up is None and n.z < 0):
            n = -n
        fs = self.prism([p - n * thick for p in top], top, zone, kind, bevel)
        if cut or (cut is None and zone == "plates"):
            self.mark_cut(fs, n)
        return fs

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


def glacis_z(x):
    """Top of the nose plates at x (the middle strips)."""
    return DECK - (x - GLACIS_X) * SLOPE


def bezier(a, b, c, d, t):
    u = 1 - t
    return a * u ** 3 + b * 3 * u * u * t + c * 3 * u * t * t + d * t ** 3


def track_link(p, c, t, n, step, y_axis=Vector((0, 1, 0)), kind="d", side=0):
    """One link at c: its plate, a grouser across the outside, a guide tooth on the inside (it runs between the
    paired road wheels) and an end connector at each side. v0.1.2 (vehiclelook): kind "t" is a link of a track that
    runs: its plate (grouser painted on) lies on its side's strip (vehicle_tracks.py), so the game slides it."""
    m = Matrix((t, y_axis, n)).transposed()
    if kind == "t":
        vt.add_link(p, c, t, n, y_axis, step, TRACK_W, 0.05, side)
    else:
        p.box(c, (step * 0.92, TRACK_W, 0.04), "iron", kind, m)
        p.box(c + n * 0.03, (0.035, TRACK_W * 0.92, 0.025), "iron", "d", m)
    p.box(c - n * 0.055, (0.06, 0.07, 0.07), "iron", "d", m)
    for s in (-1, 1):
        p.box(c + y_axis * s * (TRACK_W / 2 + 0.018), (0.06, 0.036, 0.05), "iron", "d", m)


def rail_gun(p):
    """The rear machine gun on the deck rail (the owner on round 1): a pintle post bolted to the deck and clamped to the
    back rail, a yoke, the gun looking back, its ammo box hung under the feed and the belt rising into it. Returns the
    belt's length."""
    px, pz = MG_PINTLE.x, MG_PINTLE.z
    p.box((px, 0, DECK + 0.012), (0.2, 0.2, 0.024), "iron", "s")
    for dx, dy in ((-0.07, -0.07), (0.07, -0.07), (0.07, 0.07), (-0.07, 0.07)):
        p.bolt((px + dx, dy, DECK + 0.024), (0, 0, 1), "iron", 0.03)
    p.box((px, 0, (DECK + pz) / 2), (0.06, 0.06, pz - DECK), "iron", "s")
    p.box((px, 0, DECK + 0.52), (0.10, 0.11, 0.09), "iron", "s")            # the clamp round the back rail
    p.bolt((px - 0.05, 0.0, DECK + 0.52), (-1, 0, 0), "iron", 0.03)
    # The yoke on its turning head.
    p.box((px, 0, pz), (0.09, 0.09, 0.04), "iron", "s")
    p.box((px, 0, pz + 0.026), (0.15, 0.16, 0.012), "iron", "s")
    for s in (-1, 1):
        p.box((px, s * 0.064, MG_Z - 0.02), (0.11, 0.014, 0.10), "iron", "s")
    p.cyl((px, 0, MG_Z - 0.01), "y", 0.016, 0.15, "iron", "d", seg=8)
    # The gun: receiver, feed cover and tray, grips at the back; v0.1.2: the cooling sleeve with its round holes, the emitter head and its lens.
    p.box((-3.54, 0, MG_Z), (0.48, 0.10, 0.13), "iron", "s", bevel=0.008)
    p.box((-3.47, 0, MG_Z + 0.073), (0.22, 0.104, 0.016), "iron", "s")
    p.hinge((-3.36, 0, MG_Z + 0.08), "y", 0.10, r=0.012)
    p.box(MG_FEED, (0.09, 0.04, 0.035), "iron", "s")
    p.box((-3.465, -0.07, MG_Z - 0.035), (0.07, 0.03, 0.09), "iron", "s", rot=Matrix.Rotation(math.radians(-15), 3, "X"))
    p.box((-3.287, 0, MG_Z), (0.026, 0.12, 0.12), "iron", "s")
    for s in (-1, 1):
        p.box((-3.235, s * 0.045, MG_Z - 0.01), (0.032, 0.026, 0.12), "rubber", "s")
    p.box((-3.258, 0, MG_Z + 0.01), (0.012, 0.06, 0.02), "iron", "d")
    x0, x1, sr = MG_SLEEVE
    p.cyl(((x0 + x1) / 2, 0, MG_Z), "x", sr, x0 - x1, "iron", "s", seg=12)
    for x in (x0 - 0.01, x1 + 0.01):
        p.cyl((x, 0, MG_Z), "x", sr + 0.006, 0.016, "iron", "s", seg=12)
    for k in range(5):           # the holes: rows over the top and both sides, each a dark disc on the sleeve
        a = math.radians(90 + (k - 2) * 37)
        out = Vector((0, math.cos(a), math.sin(a)))
        for j in range(8):
            x = x0 - 0.04 - j * (x0 - x1 - 0.08) / 7.5 - (0.03 if k % 2 else 0)
            p.cyl(Vector((x, 0, MG_Z)) + out * (sr + 0.001), out, 0.011, 0.003, "dark", "d", seg=8)
    p.cyl((x1 - 0.035, 0, MG_Z), "x", 0.034, 0.07, "iron", "s", seg=12)            # the emitter's focusing ring
    for k in range(3):
        p.cyl((x1 - 0.015 - k * 0.02, 0, MG_Z), "x", 0.040, 0.006, "iron", "d", seg=12)
    p.cyl(((x1 - 0.07 + MG_MUZZLE.x) / 2, 0, MG_Z), "x", 0.028, x1 - 0.07 - MG_MUZZLE.x, "iron", "s", seg=12)   # the throat to the mouth
    p.cyl((MG_MUZZLE.x - 0.001, 0, MG_Z), "x", 0.022, 0.004, "pale", "d", seg=12)   # the lens
    p.box((-4.08, 0, MG_Z + 0.045), (0.015, 0.008, 0.03), "iron", "d")
    p.box((-3.34, 0, MG_Z + 0.095), (0.02, 0.03, 0.03), "iron", "d")
    # v0.1.2: the cartridge drum, its axis across the gun, in a cradle on an arm off the post, under the feed: a fat round
    # pack with a pressed cross on each face, a window round its rim, a clamp band and the socket the lead leaves from.
    c, size = MG_BOX
    r = MG_DRUM_R
    bottom, top = c.z - r, c.z + r
    p.box((px, 0.085, bottom + 0.02), (0.04, 0.11, 0.04), "iron", "s")
    p.box((c.x, c.y, bottom - 0.012), (0.20, size[1] + 0.03, 0.024), "iron", "s")
    for s in (-1, 1):
        p.box((c.x + s * 0.095, c.y, bottom + 0.04), (0.012, size[1] + 0.03, 0.08), "iron", "s")
    p.cyl(c, "y", r, size[1], "coat", "z", seg=20)
    p.cyl(c, "y", r + 0.006, 0.02, "iron", "s", seg=20)                              # the clamp band round its middle
    for s in (-1, 1):
        face = c + Vector((0, s * (size[1] / 2 + 0.002), 0))
        p.cyl(face, "y", r * 0.82, 0.004, "coat", "s", seg=20)
        for t in (45, -45):                                                           # the pressed cross
            m = Matrix.Rotation(math.radians(t), 3, "Y")
            p.box(face, (r * 1.5, 0.006, 0.014), "iron", "d", m)
        p.cyl(face + Vector((0, s * 0.004, 0)), "y", 0.018, 0.006, "iron", "d", seg=10)   # the hub stud
    for k in range(10):                                                               # the window round its rim
        a = 2 * math.pi * (k + 0.5) / 10
        p.box(c + Vector((math.cos(a) * (r + 0.002), 0, math.sin(a) * (r + 0.002))), (0.03, 0.03, 0.006), "pale", "d", Matrix.Rotation(-a + math.pi / 2, 3, "Y"))
    p.cyl((c.x, c.y, top + 0.01), "z", 0.024, 0.03, "iron", "s", seg=10)               # the socket the lead leaves from
    # The power lead (the belt's node and strip): up out of the socket, over, and down into the gun's feed.
    a = Vector((0, c.y, top + 0.02))
    b = Vector((0, c.y + 0.005, top + 0.19))
    d = Vector((0, MG_FEED.y + 0.10, MG_FEED.z + 0.035))
    e = Vector((0, MG_FEED.y + 0.01, MG_FEED.z))
    return p.belt([bezier(a, b, d, e, t) for t in np.linspace(0, 1, 25)], BELT_X, thick=0.028)


def build_hull(state="repaired", p=None):
    """v0.1.2 (vehiclelook): state "repaired", "damaged" (skirt strips gone, holes, soot, broken links, the drum hanging) or
    "wreck" (built on a burnt kit Piece: links burnt through, a track thrown, skirts gone)."""
    p = p or Piece("ox_hull")
    rng_w = random.Random(41)
    tip_x, tip_z = NOSE_TIP
    # Core between the tracks: engine under the long nose, belly 0.42 m up.
    p.side_prism([(-3.55, BELLY), (-3.55, CORE_TOP), (GLACIS_X, CORE_TOP), (tip_x - 0.05, tip_z - 0.04), (3.25, BELLY)], -1.0, 1.0, "plates", bevel=0.02)
    # Sponsons over the tracks (walls at 1.68; the deck plates overhang them).
    for s in (-1, 1):
        y0, y1 = sorted((s * 0.99, s * WALL_Y))
        p.side_prism([(-3.55, SPONSON_LOW), (-3.55, CORE_TOP), (GLACIS_X, CORE_TOP), (GLACIS_X + (CORE_TOP - SPONSON_LOW) / SLOPE, SPONSON_LOW)], y0, y1, "plates", bevel=0.015)
    # Deck and nose plates: five strips running along the hull, lapped (every other one a little higher), overhanging.
    strips = [(-1.80, -1.07), (-1.10, -0.36), (-0.39, 0.39), (0.36, 1.10), (1.07, 1.80)]
    n_nose = Vector((SLOPE, 0, 1)).normalized()
    for k, (y0, y1) in enumerate(strips):
        lift = 0.012 * (k % 2)
        z = DECK + lift
        p.slab([(-3.62, y0, z), (GLACIS_X, y0, z), (GLACIS_X, y1, z), (-3.62, y1, z)], 0.05, "plates", bevel=0.012)
        outer = min(abs(y0), abs(y1)) > 0.9
        end = GLACIS_X + (DECK - SPONSON_LOW) / SLOPE if outer else tip_x
        ze = DECK - (end - GLACIS_X) * SLOPE
        p.slab([(GLACIS_X, y0, z), (end, y0, ze + lift), (end, y1, ze + lift), (GLACIS_X, y1, z)], 0.05, "plates", bevel=0.012)
        for edge in (y0 + 0.06, y1 - 0.06):  # bolts in even rows along both edges
            for x in np.arange(-3.4, GLACIS_X - 0.1, 0.5):
                p.bolt((x, edge, z), (0, 0, 1))
            for d in np.arange(0.25, (end - GLACIS_X) / math.cos(math.atan(SLOPE)) - 0.1, 0.45):
                x = GLACIS_X + d * math.cos(math.atan(SLOPE))
                p.bolt((x, edge, DECK + lift - (x - GLACIS_X) * SLOPE), n_nose)
        # Panel lines: where the rider deck's plates begin, and across the nose.
        p.line((-2.12, y0 + 0.03, z), (-2.12, y1 - 0.03, z), (0, 0, 1))
        if not outer:
            x = 2.68
            p.line((x, y0 + 0.03, glacis_z(x) + lift), (x, y1 - 0.03, glacis_z(x) + lift), n_nose)
    # The weld along the nose's tip, where the nose meets the lower front plate.
    p.weld((tip_x - 0.02, -0.98, tip_z - 0.06), (tip_x - 0.02, 0.98, tip_z - 0.06), (0.8, 0, 0.6))
    # The white plate with the number, on the nose near its tip, on four bolts.
    p.slab([(2.85, -0.32, glacis_z(2.85) + 0.014), (3.45, -0.32, glacis_z(3.45) + 0.014), (3.45, 0.32, glacis_z(3.45) + 0.014), (2.85, 0.32, glacis_z(2.85) + 0.014)], 0.02, "panel", bevel=0.005)
    for x in (2.9, 3.4):
        for y in (-0.27, 0.27):
            p.bolt((x, y, glacis_z(x) + 0.016), n_nose, "panel", 0.04)
    # Driver's hatch on two hinges, a handle; his slit behind an iron lid; a periscope each side of the hatch.
    hx = 2.05
    hz = glacis_z(hx)
    rot = Matrix.Rotation(math.atan(SLOPE), 3, "Y")
    p.box((hx, 0.55, hz + 0.04), (0.55, 0.55, 0.05), "plates", rot=rot, bevel=0.01)
    for dy in (-0.17, 0.17):
        x = hx - 0.29
        p.hinge((x, 0.55 + dy, glacis_z(x) + 0.06), "y", 0.12)
    p.box((hx + 0.02, 0.55, hz + 0.075), (0.22, 0.03, 0.03), "iron", "d", rot=rot)
    p.box((hx + 0.33, 0.55, hz - 0.03), (0.06, 0.34, 0.05), "dark", "s", rot=rot)
    p.box((hx + 0.38, 0.55, hz + 0.02), (0.10, 0.40, 0.03), "iron", "s", rot=rot)
    for y in (0.15, 0.95):
        x = 1.88
        p.box((x, y, glacis_z(x) + 0.05), (0.10, 0.13, 0.09), "plates", rot=rot, bevel=0.006)
        p.box((x + 0.051, y, glacis_z(x) + 0.06), (0.006, 0.10, 0.035), "dark", "d", rot=rot)
    # Spare track links stowed on the nose, right of the hatch, under two bars.
    for k in range(5):
        x = 1.78 + k * 0.17
        c = Vector((x, -0.55, glacis_z(x) + 0.075))
        track_link(p, c, Vector((math.cos(math.atan(SLOPE)), 0, -math.sin(math.atan(SLOPE)))), n_nose, 0.17, kind="s")
    for y in (-0.80, -0.30):
        x0, x1 = 1.68, 2.62
        p.box(((x0 + x1) / 2, y, glacis_z((x0 + x1) / 2) + 0.14), (x1 - x0, 0.035, 0.035), "iron", "s", rot=rot)
        for x in (x0, x1):
            p.box((x, y, glacis_z(x) + 0.08), (0.035, 0.035, 0.12), "iron", "s", rot=rot)
    # Two lamps near the tip, each in a guard of bars.
    for s in (-1, 1):
        x, y = 3.18, s * 0.78
        z = glacis_z(x) + 0.1
        p.box((x, y, z), (0.12, 0.16, 0.12), "iron", "s", bevel=0.006)
        p.box((x + 0.062, y, z), (0.006, 0.12, 0.08), "pale", "s")
        for dy in (-0.09, 0.09):
            p.box((x + 0.04, y + dy, z + 0.02), (0.16, 0.014, 0.014), "iron", "d", rot=Matrix.Rotation(math.radians(-20), 3, "Y"))
    # Engine louvres on the nose over each track, and the exhausts that blow out sideways, with their outlets.
    for s in (-1, 1):
        x0 = 2.3
        z0 = glacis_z(x0)
        p.box((x0, s * 1.42, z0 + 0.06), (0.9, 0.52, 0.06), "iron", "s", rot=rot)
        for k in range(5):
            p.box((x0 - 0.36 + k * 0.18, s * 1.42, z0 + 0.10), (0.06, 0.48, 0.03), "dark", "d", rot=rot)
        for x in (x0 - 0.42, x0 + 0.42):
            for y in (1.2, 1.64):
                p.bolt((x, s * y, glacis_z(x) + 0.095), n_nose, "iron", 0.035)
        p.box((2.6, s * (WALL_Y + 0.05), 1.25), (0.45, 0.10, 0.18), "iron", "s", bevel=0.008)
        p.box((2.6, s * (WALL_Y + 0.102), 1.25), (0.30, 0.006, 0.08), "dark", "s")
        for k in range(3):
            p.box((2.45 + k * 0.15, s * (WALL_Y + 0.11), 1.25), (0.025, 0.012, 0.16), "iron", "d")
    # Weld seams down the side walls where their plates join, and across the back where the sponsons meet the core.
    for s in (-1, 1):
        for x in (1.5, -1.0, -2.15):
            p.weld((x, s * (WALL_Y + 0.002), 1.0), (x, s * (WALL_Y + 0.002), 1.47), (0, s, 0))
        p.weld((-3.552, s * 0.99, 0.98), (-3.552, s * 0.99, 1.47), (-1, 0, 0))
        for x in np.arange(-3.3, 1.3, 0.4):
            p.bolt((x, s * (WALL_Y + 0.002), 1.04), (0, s, 0), "plates", 0.04)
    for y in np.arange(-1.55, 1.6, 0.31):
        p.bolt((-3.552, y, 1.44), (-1, 0, 0), "plates", 0.04)
    # Back: two door leaves 0.9 m high (band colour, so the back reads), hinges and handles; tow eyes at the corners.
    for s in (-1, 1):
        y0, y1 = sorted((s * 0.03, s * 0.72))
        p.box((-3.575, (y0 + y1) / 2, 0.95), (0.05, y1 - y0, 0.90), "band", bevel=0.008)
        for z in (0.68, 1.22):
            p.box((-3.61, s * 0.74, z), (0.06, 0.08, 0.14), "iron", "d")
        p.box((-3.615, s * 0.12, 0.98), (0.05, 0.05, 0.20), "iron", "d")
        p.box((-3.6, s * 1.45, 0.75), (0.16, 0.12, 0.16), "iron", "s")
        p.box((3.62, s * 0.80, 0.80), (0.14, 0.12, 0.14), "iron", "s")
        # A tail lamp under a guard, and a stowage bin on each back corner (lid on hinges, a latch).
        p.box((-3.575, s * 0.88, 1.40), (0.04, 0.10, 0.07), "dark", "s")
        p.box((-3.60, s * 0.88, 1.45), (0.07, 0.14, 0.014), "iron", "d")
        p.box((-3.70, s * 1.33, 1.22), (0.24, 0.62, 0.42), "coat", bevel=0.01)
        p.line((-3.821, s * 1.04, 1.36), (-3.821, s * 1.62, 1.36), (-1, 0, 0), 0.01)
        p.hinge((-3.80, s * 1.33, 1.44), "y", 0.5, r=0.018)
        p.box((-3.826, s * 1.33, 1.30), (0.014, 0.08, 0.06), "iron", "d")
    # Rider deck behind the turret: a rail on posts round its sides and back (six ride, in two rows), a middle rail
    # along the sides.
    for x in (-2.2, -2.9, -3.55):
        for s in (-1, 1):
            p.box((x, s * 1.70, DECK + 0.27), (0.05, 0.05, 0.50), "coat", "s")
    for s in (-1, 1):
        p.box((-2.875, s * 1.70, DECK + 0.52), (1.40, 0.05, 0.05), "coat", "s")
        p.box((-2.875, s * 1.70, DECK + 0.27), (1.40, 0.04, 0.04), "coat", "s")
        p.box((-3.55, s * 1.2, DECK + 0.27), (0.05, 0.05, 0.50), "coat", "s")
    p.box((-3.55, 0.0, DECK + 0.52), (0.05, 3.45, 0.05), "coat", "s")
    p.belt_len = rail_gun(p)
    # Tow cable along the left wall under the deck's edge: two runs, a loop in front, eyes at the back, three clamps.
    yc = WALL_Y + 0.035
    path = [(x, yc, 1.33) for x in np.linspace(-1.95, 2.0, 12)]
    path += [(2.0 + 0.095 * math.sin(a), yc, 1.235 + 0.095 * math.cos(a)) for a in np.linspace(0.3, math.pi - 0.3, 6)]
    path += [(x, yc, 1.14) for x in np.linspace(2.0, -1.95, 12)]
    p.tube(path, 0.022, "iron")
    for z in (1.33, 1.14):
        p.tube([(-1.95 - 0.06 + 0.055 * math.cos(a), yc, z + 0.055 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 11)], 0.014, "iron", "d")
    for x in (-1.2, 0.2, 1.4):
        p.box((x, yc + 0.01, 1.235), (0.05, 0.04, 0.27), "iron", "s")
    # A stowage box on the left wall's back end.
    p.box((-2.85, WALL_Y + 0.075, 1.24), (0.9, 0.15, 0.40), "coat", bevel=0.01)
    p.line((-3.29, WALL_Y + 0.151, 1.36), (-2.41, WALL_Y + 0.151, 1.36), (0, 1, 0), 0.01)
    for x in (-3.1, -2.6):
        p.box((x, WALL_Y + 0.155, 1.30), (0.06, 0.012, 0.05), "iron", "d")
    # Right wall: two track bars and a hammer in clamps (freeing a glued track takes bars), three water cans.
    yr = -(WALL_Y + 0.03)
    for z in (1.38, 1.31):
        p.box((-0.25, yr, z), (1.7, 0.035, 0.035), "iron", "s")
    p.box((0.75, yr, 1.15), (0.9, 0.032, 0.032), "iron", "s")
    p.box((1.24, yr, 1.15), (0.08, 0.06, 0.18), "iron", "s", bevel=0.006)
    for x in (-0.9, 0.4):
        p.box((x, yr - 0.005, 1.345), (0.05, 0.05, 0.14), "iron", "s")
    for x in (0.55, 1.0):
        p.box((x, yr - 0.005, 1.15), (0.05, 0.05, 0.07), "iron", "s")
    for k in range(3):
        x = -2.45 - k * 0.38
        y = -(WALL_Y + 0.085)
        p.box((x, y, 1.235), (0.34, 0.16, 0.44), "coat", bevel=0.012)
        for sgn in (-1, 1):
            p.box((x, y - 0.081, 1.235), (0.42, 0.012, 0.018), "coat", "d", rot=Matrix.Rotation(sgn * math.radians(52), 3, "Y"))
        p.box((x - 0.06, y, 1.47), (0.09, 0.03, 0.03), "iron", "d")
        p.box((x + 0.1, y, 1.465), (0.04, 0.05, 0.02), "iron", "d")
    p.box((-2.83, -(WALL_Y + 0.17), 1.30), (1.2, 0.012, 0.035), "dark", "s")
    p.box((-2.83, -(WALL_Y + 0.06), 1.005), (1.2, 0.16, 0.02), "iron", "s")
    # Skirt rails and five skirt strips a side down to the axles, each on two bolts; their cut edges show the line.
    for s in (-1, 1):
        p.box((-0.05, s * 1.745, 0.97), (6.6, 0.13, 0.06), "coat", "s")
        xs = np.linspace(-3.25, 3.15, 6)
        for k in range(5):
            x0, x1 = xs[k] + 0.03, xs[k + 1] - 0.03
            if (state == "damaged" and (s, k) in ((-1, 1), (-1, 2), (1, 4))) or (state == "wreck" and (s, k) != (1, 2)):
                continue   # torn off (the bolts stay)
            p.box(((x0 + x1) / 2, s * 1.825, 0.69), (x1 - x0, 0.03, 0.58), "coat", bevel=0.006, cut=True)
            for x in (x0 + 0.15, x1 - 0.15):
                p.bolt((x, s * 1.84, 0.92), (0, s, 0), "coat", 0.06)
    # Tracks: toothed links on a band, round six double road wheels with rims and hubs, a toothed sprocket in front,
    # a toothed idler behind, rollers on top.
    loop, step, circles = track_loop()
    for s in (-1, 1):
        y = s * TRACK_Y
        for (x, z), (tx, tz) in loop:
            if state == "wreck" and (rng_w.random() < 0.13 or (s < 0 and z < 0.1 and x > 0.4)):
                continue   # links burnt through; the right track thrown off its front half
            if state == "damaged" and s > 0 and z < 0.3 and x < -2.2 and rng_w.random() < 0.5:
                continue   # the left track's back links broken
            track_link(p, Vector((x, y, z)), Vector((tx, 0, tz)), Vector((tz, 0, -tx)), step, kind="s" if state == "wreck" else "t", side=s)
        ring = []
        for (x, z), (tx, tz) in loop:
            n = Vector((tz, 0, -tx))
            c = Vector((x, y, z)) - n * 0.035
            ring.append([c + Vector((0, -0.33, 0)) - n * 0.01, c + Vector((0, 0.33, 0)) - n * 0.01, c + Vector((0, 0.33, 0)) + n * 0.01, c + Vector((0, -0.33, 0)) + n * 0.01])
        cos = [v for r in ring for v in r]
        nr = len(ring)
        faces = [[i * 4 + k, i * 4 + (k + 1) % 4, ((i + 1) % nr) * 4 + (k + 1) % 4, ((i + 1) % nr) * 4 + k] for i in range(nr) for k in range(4)]
        p.solid(cos, faces, "iron", "s")
        out = 1 if s > 0 else -1
        for cx, cz, r in circles:
            if r == 0.33:
                for dy in (-0.2, 0.2):
                    p.cyl((cx, y + dy, cz), "y", r, 0.2, "rubber")
                    p.cyl((cx, y + dy, cz), "y", 0.25, 0.22, "iron", seg=12)                 # the rim
                face = y + out * 0.311
                p.cyl((cx, face, cz), "y", 0.10, 0.04, "iron", seg=10)                       # the hub
                p.cyl((cx, face + out * 0.025, cz), "y", 0.05, 0.02, "iron", "d", seg=8)
                for k in range(5):
                    a = 2 * math.pi * k / 5
                    p.bolt((cx + 0.075 * math.cos(a), face + out * 0.01, cz + 0.075 * math.sin(a)), (0, out, 0), "iron", 0.025)
                for k in range(6):
                    a = 2 * math.pi * k / 6 + 0.3
                    p.bolt((cx + 0.185 * math.cos(a), y + out * 0.311, cz + 0.185 * math.sin(a)), (0, out, 0), "iron", 0.03)
            elif r == 0.08:
                p.cyl((cx, y, cz), "y", r, 0.5, "iron", seg=10)
            else:
                front = cx > 0
                p.cyl((cx, y, cz), "y", 0.15, 0.62, "iron", seg=12)                          # the hub drum
                p.cyl((cx, y + out * 0.32, cz), "y", 0.09, 0.04, "iron", "s", seg=10)
                for k in range(6):
                    a = 2 * math.pi * k / 6
                    p.bolt((cx + 0.12 * math.cos(a), y + out * 0.312, cz + 0.12 * math.sin(a)), (0, out, 0), "iron", 0.03)
                teeth = 13 if front else 10
                for dy in (-0.17, 0.17):
                    p.cyl((cx, y + dy, cz), "y", r - 0.04, 0.10, "iron", seg=16)                # a toothed ring
                    for k in range(teeth):
                        a = 2 * math.pi * (k + (0.5 if dy > 0 else 0.0)) / teeth
                        tooth = (0.075, 0.09, 0.07) if front else (0.05, 0.11, 0.045)
                        p.box((cx + (r - 0.02) * math.cos(a), y + dy, cz + (r - 0.02) * math.sin(a)), tooth, "iron", "d", Matrix.Rotation(-a, 3, "Y"))
        # The comb: an iron bar before the track with teeth raking back over it, on two brackets.
        p.box((3.56, y, 0.56), (0.08, 0.84, 0.12), "iron", "s")
        for k in range(7):
            p.box((3.47, y - 0.36 + k * 0.12, 0.50), (0.14, 0.05, 0.05), "iron", "d", Matrix.Rotation(math.radians(-25), 3, "Y"))
        for dy in (-0.38, 0.38):
            p.box((3.45, y + dy, 0.72), (0.26, 0.06, 0.30), "iron", "s")
            p.bolt((3.45, y + dy + 0.031, 0.80), (0, 1, 0), "iron", 0.03)
            p.bolt((3.45, y + dy - 0.031, 0.80), (0, -1, 0), "iron", 0.03)
    if state == "damaged":   # v0.1.2: shot through the right sponson, the nose and the back plate
        for k, (at, n) in enumerate((((0.6, -WALL_Y - 0.005, 1.25), (0, -1, 0)), ((-1.4, -WALL_Y - 0.005, 1.1), (0, -1, 0)), ((-2.6, -WALL_Y - 0.005, 1.3), (0, -1, 0)),
                                      ((2.4, -0.6, glacis_z(2.4) + 0.06), (SLOPE, 0, 1)), ((-3.56, 0.5, 1.15), (-1, 0, 0)), ((1.0, WALL_Y + 0.005, 1.2), (0, 1, 0)))):
            p.hole(at, n, 0.08 + 0.03 * (k % 3), seed=70 + k)
    return p


def build_turret(p=None):
    p = p or Piece("ox_turret")
    # Two halves of the six-sided slab beside the slot, their tops under the roof slates.
    for s in (-1, 1):
        plan = [(1.8, s * SLOT), (1.8, s * 1.0), (0.9, s * 1.5), (-1.8, s * 1.5), (-1.8, s * SLOT)]
        if s < 0:
            plan.reverse()
        p.prism([(x, y, 0.0) for x, y in plan], [(x, y, roof_z(y) - 0.07) for x, y in plan], "plates", bevel=0.02)
    p.box((-0.15, 0, 0.025), (3.3, 2 * SLOT + 0.02, 0.05), "plates")         # the slot's floor
    p.box((1.57, 0, 0.08), (0.26, 2 * SLOT + 0.02, 0.16), "plates")          # its chin under the gun
    # Weld seams up the slab's corners and where the side plates join; a bolt row round its foot.
    cheek = Vector((0.5, 0.9, 0)).normalized()
    for s in (-1, 1):
        for (x, y), n in (((1.8, 1.0), Vector((1, 0, 0)) + cheek), ((0.9, 1.5), cheek + Vector((0, 1, 0))), ((-1.8, 1.5), Vector((-1, 1, 0)))):
            n = n.normalized()
            p.weld((x + n.x * 0.004, s * (y + n.y * 0.004), 0.04), (x + n.x * 0.004, s * (y + n.y * 0.004), roof_z(y) - 0.12), (n.x, s * n.y, 0))
        p.weld((-0.55, s * 1.502, 0.04), (-0.55, s * 1.502, roof_z(1.5) - 0.12), (0, s, 0))
        for x in np.arange(-1.65, 0.85, 0.32):
            p.bolt((x, s * 1.502, 0.08), (0, s, 0), "plates", 0.045)
        for y in (0.5, 0.8):
            p.bolt((1.802, s * y, 0.08), (1, 0, 0), "plates", 0.045)
        for t in (0.25, 0.5, 0.75):
            x, y = 1.8 - 0.9 * t, 1.0 + 0.5 * t
            p.bolt((x + cheek.x * 0.002, s * (y + cheek.y * 0.002), 0.08), (cheek.x, s * cheek.y, 0), "plates", 0.045)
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
        for x in (-1.0, 0.3):
            for y in (y0 + 0.08, y1 - 0.08):
                t = (y - y0) / (y1 - y0)
                p.bolt((x, s * y, roof_z(y0) + lift + (roof_z(y1) + low - roof_z(y0) - lift) * t + 0.002), (0, s * ROOF_TAN, 1), "accent", 0.04)
    # Back: a pale band across the rear wall (the turret's back reads), a rolled sheet strapped under it.
    for s in (-1, 1):
        p.box((-1.815, s * 0.95, 0.66), (0.03, 1.1, 0.12), "band", bevel=0.004)
    p.cyl((-1.93, 0, 0.40), "y", 0.11, 2.3, "coat", "s", seg=12)
    for y in (-0.85, 0.0, 0.85):
        p.cyl((-1.93, y, 0.40), "y", 0.116, 0.045, "dark", "s", seg=12)
    for y in (-1.05, 1.05):
        p.box((-1.86, y, 0.40), (0.12, 0.04, 0.05), "iron", "s")
    # Slits behind iron lids: one in each cheek and each half of the front.
    for s in (-1, 1):
        for (x, y, ang) in ((1.82, 0.7, 0.0), (1.36, 1.27, math.atan2(0.9, 0.5))):
            r = Matrix.Rotation(s * ang, 3, "Z")
            out = Vector((math.cos(ang), s * math.sin(ang), 0))
            p.box(Vector((x, s * y, 0.50)) + out * 0.01, (0.04, 0.26, 0.05), "dark", "s", rot=r)
            p.box(Vector((x, s * y, 0.56)) + out * 0.04, (0.08, 0.32, 0.03), "iron", "s", rot=r)
            for dy in (-0.12, 0.12):
                p.hinge(Vector((x, s * y, 0.575)) + out * 0.04 + r @ Vector((0, dy, 0)), r @ Vector((0, 1, 0)), 0.06, r=0.014)
    # Six smoke tins, three a side on a rack near the back, pointing up and out; a stowage box ahead of them.
    for s in (-1, 1):
        p.box((-1.1, s * 1.53, 0.42), (0.9, 0.06, 0.12), "coat", "s")
        for k in range(3):
            p.cyl((-1.4 + k * 0.3, s * 1.62, 0.50), (0, s * 0.6, 0.8), 0.07, 0.26, "coat", seg=10)
            p.cyl((-1.4 + k * 0.3 + 0.0, s * (1.62 + 0.6 * 0.13), 0.50 + 0.8 * 0.13), (0, s * 0.6, 0.8), 0.05, 0.01, "dark", "d", seg=10)
        p.box((0.25, s * 1.58, 0.30), (0.75, 0.16, 0.30), "coat", bevel=0.008)
        p.line((-0.1, s * 1.661, 0.40), (0.6, s * 1.661, 0.40), (0, s, 0), 0.01)
        p.box((0.25, s * 1.666, 0.34), (0.06, 0.012, 0.05), "iron", "d")
    # The commander's hatch on the left slates and the loader's on the right, each on two hinges with a handle;
    # periscopes before the commander's; the gunner's sight box on the right front; lifting eyes; grab bars; a whip.
    for s in (-1, 1):
        p.slab([(-1.8, s * 0.95, roof_z(0.95) + 0.07), (-1.25, s * 0.95, roof_z(0.95) + 0.07), (-1.25, s * 1.35, roof_z(1.35) + 0.05), (-1.8, s * 1.35, roof_z(1.35) + 0.05)][::s], 0.04, "plates", bevel=0.006)
        for y in (1.03, 1.27):
            p.hinge((-1.79, s * y, roof_z(y) + 0.085), "y", 0.09, r=0.022)
        p.box((-1.45, s * 1.15, roof_z(1.15) + 0.085), (0.2, 0.03, 0.03), "iron", "d")
        for x in (-1.0, 1.0):
            p.box((x, s * 1.47, roof_z(1.47) + 0.03), (0.10, 0.03, 0.08), "iron", "d")
    for y in (0.98, 1.15, 1.32):
        p.box((-1.15, y, roof_z(y) + 0.10), (0.08, 0.10, 0.09), "plates", bevel=0.005)
        p.box((-1.108, y, roof_z(y) + 0.11), (0.006, 0.08, 0.035), "dark", "d")
    p.box((1.1, -0.75, roof_z(0.75) + 0.16), (0.36, 0.28, 0.22), "plates", bevel=0.008)
    p.box((1.29, -0.75, roof_z(0.75) + 0.18), (0.02, 0.20, 0.05), "dark", "s")
    p.box((1.25, -0.75, roof_z(0.75) + 0.28), (0.16, 0.30, 0.02), "iron", "d")
    for s in (-1, 1):
        p.box((-0.2, s * 1.54, 0.66), (1.4, 0.03, 0.03), "iron", "d")
        for x in (-0.85, 0.45):
            p.box((x, s * 1.525, 0.66), (0.03, 0.05, 0.03), "iron", "d")
    p.box((-0.6, 1.45, roof_z(1.45) + 0.04), (0.08, 0.08, 0.06), "iron", "s")
    p.box((-0.6, 1.45, roof_z(1.45) + 0.75), (0.014, 0.014, 1.4), "iron", "s")
    return p


def build_gun(p=None):
    p = p or Piece("ox_gun")
    # The gun's back: lies in the slot flush with the roof; dip the gun and it rises out (the neck). Pale (panel
    # colour), so the neck reads from far away (VEHICLES.md: "make the neck taller and paler").
    p.box((-0.825, 0, 0.20), (1.85, 0.56, 0.70), "panel", bevel=0.015)
    for x in np.arange(-1.6, 0.0, 0.3):
        for y in (-0.2, 0.2):
            p.bolt((x, y, 0.55), (0, 0, 1), "panel")
    for s in (-1, 1):
        p.line((-1.7, s * 0.281, 0.42), (0.05, s * 0.281, 0.42), (0, s, 0), 0.012)
    p.cyl((0, 0, 0), "y", 0.10, 0.72, "iron", seg=12)                          # trunnions
    p.box((0.43, 0, 0.0), (0.14, 1.0, 0.76), "plates", bevel=0.015)             # mantlet
    p.box((0.565, 0, 0.0), (0.13, 0.52, 0.52), "plates", bevel=0.012)
    for s in (-1, 1):
        for z in (-0.27, -0.09, 0.09, 0.27):
            p.bolt((0.502, s * 0.40, z), (1, 0, 0), "plates", 0.045)
        p.box((0.43, s * 0.32, 0.405), (0.07, 0.03, 0.06), "iron", "d")       # lifting eyes
    # The barrel in two rings, an iron collar at each joint bolted round, the pale ring at the mouth, the bore.
    p.cyl((0.68, 0, 0), "x", 0.23, 0.12, "iron", "z")
    p.cyl((1.30, 0, 0), "x", 0.19, 1.12, "plates", "z")
    p.cyl((1.92, 0, 0), "x", 0.23, 0.12, "iron", "z")
    p.cyl((2.515, 0, 0), "x", 0.165, 1.07, "plates", "z")
    p.cyl((3.125, 0, 0), "x", 0.20, 0.15, "pale", "z")
    p.cyl((3.203, 0, 0), "x", 0.055, 0.008, "dark", seg=10)
    for x0, r in ((0.68, 0.205), (1.92, 0.205)):
        for k in range(8):
            a = 2 * math.pi * (k + 0.5) / 8
            p.bolt((x0 + 0.06, r * math.cos(a), r * math.sin(a)), (1, 0, 0), "iron", 0.035)
    # The machine gun beside it, on its right, in a slotted jacket.
    p.box((0.58, -0.38, 0.16), (0.14, 0.12, 0.12), "plates", bevel=0.006)
    p.cyl((0.78, -0.38, 0.16), "x", 0.03, 0.26, "iron", "s", seg=8)
    p.cyl((1.02, -0.38, 0.16), "x", 0.018, 0.22, "iron", "d", seg=8)
    return p


PIVOTS = {"ox_hull": Vector(), "ox_hull_damaged": Vector(), "ox_turret": TURRET_AT, "ox_gun": TURRET_AT + GUN_AT}


# ---- Textures ---------------------------------------------------------------------------------------------------
def belt_period(length):
    """(rounds seen on the belt, v period of one round). The strip holds one round more than the belt shows, so the
    game can shift the belt's v by up to one period without leaving the strip."""
    seen = max(4, round(length / ROUND_PITCH))
    return seen, (BELT_RECT[3] - BELT_RECT[1]) / (seen + 1)


def unwrap(obj):
    """z faces: Smart UV Project, packed into the left PACK of the square. s and d faces: a small swatch of their zone
    in the right-hand column (they share texels: one colour, no markings). c faces (cut edges): across the cut strip,
    so the pale line runs along the edge's middle. b faces (the belt): along the belt strip, v from the gun (BELT_RECT
    v0) back to the box, u across the rounds."""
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
    margin = 8 / TEX
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=margin, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, margin_method="FRACTION", margin=margin)
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = mesh.uv_layers.active.data
    bs = mesh.attributes.get("belt_s")
    bt = mesh.attributes.get("belt_t")
    seen, period = belt_period(obj.get("belt_len", 0.4))
    u0, v0, u1, v1 = BELT_RECT
    cu0, cv0, cu1, cv1 = CUT_RECT
    for poly in mesh.polygons:
        kind, zone = mesh.materials[poly.material_index].name.split(".", 1)
        if kind == "z":
            for li in poly.loop_indices:
                uv[li].uv = uv[li].uv * PACK
        elif kind == "b":
            for li in poly.loop_indices:
                vi = mesh.loops[li].vertex_index
                s, t = bs.data[vi].value, bt.data[vi].value
                uv[li].uv = (u0 + 0.004 + t * (u1 - u0 - 0.008), v0 + (1.0 - s) * seen * period)
        elif kind == "c":
            cos = [mesh.vertices[mesh.vertices[i].index].co for i in poly.vertices]
            edges = [(cos[(i + 1) % len(cos)] - cos[i]) for i in range(len(cos))]
            short = min(edges, key=lambda e: e.length)
            long_ = max(edges, key=lambda e: e.length)
            across_dir = short.normalized() if short.length > 1e-6 else Vector((0, 0, 1))
            along_dir = long_.normalized()
            a = [c.dot(across_dir) for c in cos]
            lo, hi = min(a), max(a)
            for li in poly.loop_indices:
                co = mesh.vertices[mesh.loops[li].vertex_index].co
                f = (co.dot(across_dir) - lo) / max(hi - lo, 1e-6)
                g = co.dot(along_dir)
                uv[li].uv = ((cu0 + cu1) / 2 + (cu1 - cu0) * 0.4 * math.sin(g * 1.7), cv0 + (cv1 - cv0) * (0.06 + 0.88 * f))
        else:
            j = ZONE_ORDER.index(zone)
            cu, cv = 0.94, 0.05 + 0.1 * j
            n = poly.normal
            for li in poly.loop_indices:
                co = mesh.vertices[mesh.loops[li].vertex_index].co
                a, b = common.box_uv(co, n, 1.0)
                uv[li].uv = (cu + 0.03 * math.sin(a * 2.1 + b), cv + 0.03 * math.sin(b * 1.7 - a))
    vt.map_uvs(obj, TRACK_LEFT, TRACK_RIGHT)   # v0.1.2 (vehiclelook): the running links on their strips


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


def stretch(a):
    """Spreads a noise field over 0..1 (2nd to 98th percentile), so its low end is a few spots, not nothing."""
    lo, hi = np.percentile(a, 2), np.percentile(a, 98)
    return np.clip((a - lo) / max(hi - lo, 1e-6), 0, 1).astype(np.float32)


def write_rgba(path, img):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    h, w, _ = img.shape
    raw = b"".join(b"\0" + img[r].tobytes() for r in range(h))

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    with open(path, "wb") as fh:
        fh.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b""))


def rect_pixels(rect):
    """Pixel rows and columns (image space, row 0 at the top) of a UV rectangle, and their u, v."""
    u0, v0, u1, v1 = rect
    xs = np.arange(int(math.floor(u0 * TEX)), int(math.ceil(u1 * TEX)))
    ys = np.arange(int(math.floor((1 - v1) * TEX)), int(math.ceil((1 - v0) * TEX)))
    yy, xx = [a.ravel() for a in np.meshgrid(ys, xs, indexing="ij")]
    return yy, xx, (xx + 0.5) / TEX, 1 - (yy + 0.5) / TEX


def paint_maps(obj, model, seed, lift):
    """Diffuse (neutral grey where painted, alpha 1; real colour, alpha 0, where not), arm (AO, roughness, metal, chip
    order in alpha), paint (R coat, G panel, B accent, A band) and a flat nor_gl, all TEX square. Chips come first low
    down and on edges (chip order lowest there); dust lightens the paint and the iron low down. `lift` is the piece's
    height on the tank (its pivot), so low means low on the tank."""
    mesh = obj.data
    mesh.calc_loop_triangles()
    uv = mesh.uv_layers.active.data
    W = H = TEX
    grain, chip, dust_n = noise(TEX, seed), stretch(noise(TEX, seed + 1)), noise(TEX, seed + 2)
    diffuse = np.zeros((H, W, 4), np.uint8)
    arm = np.zeros((H, W, 4), np.uint8)
    paint = np.zeros((H, W, 4), np.uint8)
    filled = np.zeros((H, W), bool)
    rng = random.Random(seed)
    tone = {}
    thin = {}
    for poly in mesh.polygons:
        vs = [mesh.vertices[i].co for i in poly.vertices]
        longest = max((vs[i] - vs[(i + 1) % len(vs)]).length for i in range(len(vs)))
        thin[poly.index] = 1.0 if longest > 0 and poly.area / longest < 0.03 else 0.0
    DUST = np.array((150, 132, 106), np.float32)

    spots = [(np.array(c, np.float32), r) for c, r in SOOT]

    def sooty(xyz):   # v0.1.2 (vehiclelook): the damaged Ox's soot and blistered paint
        if xyz is None or not spots:
            return None
        out = np.zeros(len(xyz), np.float32)
        for c, r in spots:
            out = np.maximum(out, np.clip(1.0 - np.linalg.norm(xyz - c[None, :], axis=1) / r, 0, 1) ** 0.8)
        return out

    def put(yy, xx, zone, face, swatch, h=None, edge=0.0, xyz=None):
        ch, painted, _, albedo, rough, metal = ZONES[zone]
        g = grain[yy, xx]
        n = len(yy)
        dust = np.zeros(n, np.float32) if h is None else np.clip(1.0 - h / 1.05, 0, 1) ** 1.5 * (0.45 + 0.55 * dust_n[yy, xx])
        soot = sooty(xyz)
        soot = np.zeros(n, np.float32) if soot is None else soot * (0.55 + 0.45 * chip[yy, xx])
        if painted:
            grey = np.clip((128 + face + (g - 0.5) * 30 + dust * 30) * (1 - 0.75 * soot), 20, 190).astype(np.uint8)
            diffuse[yy, xx] = np.stack([grey, grey, grey, np.full(n, 255, np.uint8)], -1)
            if swatch:
                order = np.full(n, 0.65)   # rails, bolts, small parts: one colour each, so they keep their paint
            else:
                low = np.zeros(n) if h is None else np.clip(1.0 - h / 1.25, 0, 1)
                order = np.clip(0.28 + chip[yy, xx] * 0.72 - 0.30 * low - 0.22 * edge - 0.08 * soot, 0, 1)
            arm[yy, xx] = np.stack([np.full(n, 245), np.full(n, round(rough * 255)), np.zeros(n), order * 255], -1).astype(np.uint8)
        else:
            col = np.array(albedo, np.float32)[None, :] * (0.9 + 0.2 * g[:, None])
            col = col * (1 - 0.4 * dust[:, None]) + DUST[None, :] * 0.4 * dust[:, None]
            col = col * (1 - 0.7 * soot[:, None])
            diffuse[yy, xx] = np.concatenate([np.clip(col, 0, 255).astype(np.uint8), np.zeros((n, 1), np.uint8)], -1)
            arm[yy, xx] = np.stack([np.full(n, 235), np.full(n, round(rough * 255)), np.full(n, round(metal * 255)), np.full(n, 255)], -1).astype(np.uint8)
        pv = np.zeros((n, 4), np.uint8)
        if ch is not None:
            pv[:, ch] = 255
        paint[yy, xx] = pv
        filled[yy, xx] = True

    def put_rgb(yy, xx, rgb, rough, metal):
        n = len(yy)
        diffuse[yy, xx] = np.concatenate([np.clip(rgb, 0, 255).astype(np.uint8), np.zeros((n, 1), np.uint8)], -1)
        arm[yy, xx] = np.stack([np.full(n, 235), np.clip(rough * 255, 0, 255), np.clip(metal * 255, 0, 255), np.full(n, 255)], -1).astype(np.uint8)
        paint[yy, xx] = 0
        filled[yy, xx] = True

    kinds = {m.name.split(".", 1)[0] for m in mesh.materials}
    # The swatches: one square of each zone in the right-hand column, for every face that shares texels.
    for zone in {m.name.split(".", 1)[1] for m in mesh.materials if m.name[0] in "sd"}:
        j = ZONE_ORDER.index(zone)
        cu, cv = 0.94, 0.05 + 0.1 * j
        xs = np.arange(int((cu - 0.036) * W), int((cu + 0.036) * W))
        ys = np.arange(int((1 - cv - 0.036) * H), int((1 - cv + 0.036) * H))
        yy, xx = [a.ravel() for a in np.meshgrid(ys, xs, indexing="ij")]
        put(yy, xx, zone, 0.0, True)
    # The cut strip: dark plate, a pale line through its middle (the shell layer).
    if "c" in kinds:
        yy, xx, u, v = rect_pixels(CUT_RECT)
        f = (v - CUT_RECT[1]) / (CUT_RECT[3] - CUT_RECT[1])
        pale = np.clip(1 - np.abs(f - 0.5) / 0.14, 0, 1)
        pale = np.clip(pale * 3, 0, 1)
        rgb = np.array((58, 56, 53), np.float32)[None, :] * (1 - pale[:, None]) + np.array((218, 208, 186), np.float32)[None, :] * pale[:, None]
        put_rgb(yy, xx, rgb * (0.92 + 0.16 * grain[yy, xx][:, None]), 0.6 - 0.15 * pale, 0.3 - 0.25 * pale)
    # v0.1.2 (lasers W2): the power lead's strip: a dark rubber cable, rounded across, one bright band of charge a period
    # (the bolt's red, pale and smooth), so the game's slide on each shot runs the charge into the gun.
    if "b" in kinds:
        seen, period = belt_period(obj.get("belt_len", 0.4))
        yy, xx, u, v = rect_pixels(BELT_RECT)
        phase = ((v - BELT_RECT[1]) / period) % 1.0
        across = np.clip((u - BELT_RECT[0]) / (BELT_RECT[2] - BELT_RECT[0]), 0, 1)
        round_ = 0.55 + 0.45 * np.sin(np.pi * across)
        rgb = np.array((30, 29, 28), np.float32)[None, :] * round_[:, None]
        rough = np.full(len(yy), 0.75)
        metal = np.full(len(yy), 0.05)
        band = np.clip(1 - np.abs(phase - 0.5) / 0.12, 0, 1) ** 1.5
        hot = np.array((232, 70, 46), np.float32)[None, :]
        rgb = rgb * (1 - band[:, None]) + hot * band[:, None] * (0.7 + 0.3 * round_[:, None])
        rough = rough * (1 - band) + 0.3 * band
        ridge = (phase < 0.06) | (phase > 0.94)
        rgb[ridge] = rgb[ridge] * 0.6
        put_rgb(yy, xx, rgb, rough, metal)
    for tri in mesh.loop_triangles:
        name = mesh.materials[tri.material_index].name
        kind, zone = name.split(".", 1)
        if kind != "z":
            continue
        pts = np.array([(uv[li].uv[0] * W - 0.5, (1 - uv[li].uv[1]) * H - 0.5) for li in tri.loops])
        zs = [mesh.vertices[vi].co.z + lift for vi in tri.vertices]
        cos = np.array([tuple(mesh.vertices[vi].co) for vi in tri.vertices], np.float32)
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
        a1, a2 = l1[inside], l2[inside]
        h = a1 * zs[0] + a2 * zs[1] + (1 - a1 - a2) * zs[2]
        xyz = a1[:, None] * cos[0][None, :] + a2[:, None] * cos[1][None, :] + (1 - a1 - a2)[:, None] * cos[2][None, :] if spots else None
        put(ys[inside], xs[inside], zone, tone.setdefault(tri.polygon_index, rng.uniform(-6, 6)), False, h, thin[tri.polygon_index], xyz)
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
    normal = np.zeros((H, W, 4), np.uint8)
    normal[:] = (128, 128, 255, 255)
    if "t" in kinds:   # v0.1.2 (vehiclelook): the running links, one per period on each track's strip
        vt.paint({"Diffuse": diffuse, "arm": arm, "paint": paint, "nor_gl": normal}, TEX, seed, TRACK_LEFT, TRACK_RIGHT)
    folder = common.own_set_dir(model, "body")
    write_rgba(os.path.join(folder, "Diffuse.png"), diffuse)
    write_rgba(os.path.join(folder, "arm.png"), arm)
    write_rgba(os.path.join(folder, "paint.png"), paint)
    write_rgba(os.path.join(folder, "nor_gl.png"), normal)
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
    # Our plates share their corners with their bevels, so a worn corner would fade the whole plate. Carry the colours
    # to the face corners and keep the wear only on the thin edge faces (the ones edge_wear chose).
    vals = [tuple(col.data[i].color) for i in range(len(mesh.vertices))]
    mesh.color_attributes.remove(col)
    col = mesh.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    for poly in mesh.polygons:
        vs = [mesh.vertices[i].co for i in poly.vertices]
        longest = max((vs[i] - vs[(i + 1) % len(vs)]).length for i in range(len(vs)))
        worn = longest >= 0.12 and poly.area / longest <= 0.05
        for li in poly.loop_indices:
            r, g, b, a = vals[mesh.loops[li].vertex_index]
            col.data[li].color = (r, g, b, a if worn else 1.0)
    mesh.color_attributes.active_color = col


def keep_faces(obj, keep, name):
    """A copy of obj with only the faces whose material passes `keep`."""
    out = obj.copy()
    out.data = obj.data.copy()
    out.name = name
    bpy.context.scene.collection.objects.link(out)
    bm = bmesh.new()
    bm.from_mesh(out.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not keep(out.data.materials[f.material_index].name)], context="FACES")
    bm.to_mesh(out.data)
    bm.free()
    return out


def lod1(obj, cap):
    """The far level: no detail faces (bolts, teeth, link plates, welds; the track band stays), then thinned to its
    share of the truck's 12k."""
    far = keep_faces(obj, lambda n: not n.startswith(("d.", "t.")), obj.name + "_far")   # v0.1.2: running links are near-only, like the plates they replaced
    tris = common.triangle_count(far)
    if tris > cap * 0.98:
        mod = far.modifiers.new("thin", "DECIMATE")
        mod.ratio = cap * 0.92 / tris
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
    for name in ("belt_s", "belt_t", "tl", "tw", "ts"):
        if name in obj.data.attributes:
            obj.data.attributes.remove(obj.data.attributes[name])


def export_with_belt(lod0, belt, far, path, far2=None):
    """Like common.export_glb, with the belt as its own mesh node `belt` under LOD0 (hull frame, no offset), so the
    game finds it by name and draws it with LOD0."""
    belt.parent = lod0
    belt.matrix_parent_inverse = Matrix.Identity(4)
    near = common.triangle_count(lod0) + common.triangle_count(belt)
    if near > BUDGET[0] or common.triangle_count(far) > BUDGET[1]:
        raise ValueError(f"{path}: over budget ({near} / {common.triangle_count(far)})")
    print(f"  {os.path.basename(path)} LOD0: {near} triangles (belt {common.triangle_count(belt)}), LOD1: {common.triangle_count(far)}")
    common.check_own_uvs([lod0, belt, far], path)
    common.texel_density([lod0, belt], os.path.splitext(os.path.basename(path))[0])
    bpy.ops.object.select_all(action="DESELECT")
    for o in (lod0, belt, far) + ((far2,) if far2 else ()):
        o.select_set(True)
    bpy.context.view_layer.objects.active = lod0
    bpy.ops.export_scene.gltf(
        filepath=path, export_format="GLB", use_selection=True, export_apply=True, export_yup=True,
        export_normals=True, export_texcoords=True, export_tangents=True, export_materials="EXPORT",
        export_image_format="NONE", export_vertex_color="ACTIVE", export_all_vertex_colors=False,
        export_animations=False, export_skins=False, export_morph=False, export_cameras=False, export_lights=False,
        export_extras=False)


# ---- Sidecars ---------------------------------------------------------------------------------------------------
def game(v):
    """Blender (X front, Y left, Z up) to the game's model axes (X front, Y up, Z right)."""
    return [round(v[0], 4), round(v[2], 4), round(-v[1], 4)]


def write_sidecars(loop, belt_len, step=0.155):
    note = "Written by tools/blender/build_ox.py. Faces +X, origin as in ox.vehicle.json. Paint zones 'machine': the soldier's channels (R coat, G panel, B accent, A band; none plates), but the accent (the roof plate) is coloured on both sides."
    bodies = {
        "ox_hull": {"height": 1.6, "radius": 3.7, "number": [0.0, 1.01, 0.42, 0.2]},
        "ox_hull_damaged": {"height": 1.6, "radius": 3.7, "number": [0.0, 1.01, 0.42, 0.2]},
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
    # Six riders in two rows; the back row's middle seat is the rail gun's: its grips are 0.2 m behind him.
    deck_seats = [game((x, y, DECK + 0.45)) for x in (-2.45, -3.05) for y in (-1.1, 0.0, 1.1)]
    seen, period = belt_period(belt_len)
    u0, v0, u1, v1 = BELT_RECT
    common.write_json("ox.vehicle.json", {
        "_": "The Ox (docs/design/VEHICLES.md). Three bodies: ox_hull (origin on the ground under the hull's middle), ox_turret riding it at turret_at (hull frame, game axes: X front, Y up, Z right), ox_gun at gun_at in the turret's frame, pitching about its Z axis: down to gun_pitch.down degrees (its iron back then rises neck_rise m out of the roof), up to gun_pitch.up. Collision boxes and points are in the whole tank's frame at rest, turret ahead, gun level. muzzle and coax are in the gun's frame; rear_gun (round 2: on the deck rail) and belt are in the hull's.",
        "kind": "tracked", "sink": 0.03,
        "pieces": {"Hull": "ox_hull", "Turret": "ox_turret", "Gun": "ox_gun"},
        "turret": "Turret", "gun": "Gun",
        "turret_at": game(TURRET_AT), "gun_at": game(GUN_AT),
        "gun_pitch": {"down": DIP, "up": LIFT}, "neck_rise": 0.6,
        "muzzle": [MUZZLE_X, 0.0, 0.0], "coax": game((1.2, -0.38, 0.16)),
        "rear_gun": {"piece": "Hull", "at": game(MG_MUZZLE), "pivot": game(MG_PINTLE), "dir": [-1.0, 0.0, 0.0], "gunner_seat": 4,
                     "_": "v0.1.2: a laser machine gun (cooling sleeve, emitter, a cartridge drum and its power lead) on a pintle at the back rail's middle, looking back. at: its muzzle; pivot: where it turns on the post. Fixed to the hull mesh (the model does not turn it). The back row's middle rider (deck.seats[4]) works it."},
        "belt": {"piece": "ox_hull", "node": "belt", "uv_rect": [u0, round(1 - v1, 4), u1, round(1 - v0, 4)], "period_v": round(period, 6), "rounds_seen": seen,
                 "_": "The rail gun's power lead (v0.1.2; it was the ammo belt): its own mesh node 'belt' under LOD0 in ox_hull.glb (hull frame; its triangles are also in LOD0's merged mesh). In the game's UVs (v down) every belt vertex lies in uv_rect: u across the rounds, v along the belt: the box end at low v (uv_rect's v0 + period_v), the gun end at uv_rect's v1. The texture in uv_rect repeats every period_v and holds one round more than the belt shows. To feed, sample at v - period_v * fract(rounds fed so far) (any vertex whose UV is inside uv_rect): the rounds then move from the box into the gun, one period per round fired. LOD1 has no belt."},
        "exhaust": [game((2.85, 1.73, 1.25)), game((2.85, -1.73, 1.25))], "exhaust_dir": [0.3, 0.2, 0.0],
        "contacts": [game((x, s * TRACK_Y, 0.0)) for s in (1, -1) for x in xs],
        "wheels": {}, "tracks": [],
        "track_y": TRACK_Y, "track_width": TRACK_W,
        "variants": {"repaired": "ox_hull", "damaged": "ox_hull_damaged", "wreck": "ox_wreck",
                     "_": "v0.1.2 (vehiclelook): the damaged hull (the turret and gun ride it as they ride the whole one) and the wreck, one burnt file with the turret slewed and the gun down. The picture picks by health (war.json vehicleLooks.damagedBelow); a dead Ox is drawn as its wreck."},
        "smoke": {"at": game((2.6, 0.0, 1.75)), "_": "over the engine louvres"},
        "headlamps": [game((3.24, s * 0.78, glacis_z(3.18) + 0.1)) for s in (1, -1)],
        "track_uv": vt.sidecar(step, TRACK_LEFT, TRACK_RIGHT),
        "springs": {"bogies": [round(x, 3) for x in np.linspace(-2.55, 2.45, 6)], "track_y": TRACK_Y, "wheel_r": 0.33,
                    "travel": 0.16, "springHz": 1.4, "damping": 0.6, "pitchPerAccel": 0.022, "rollPerSide": 0.012, "jolt": 0.05,
                    "_": "v0.1.2 (vehiclelook, picture only): the road wheels' x along each track (m, hull frame) on their own springs: how far a wheel may rise or drop (m), the spring's frequency (Hz) and damping (share of critical); the hull's nose-up per m/s2 of braking (radians), its lean per m/s2 sideways (radians), and the jolt (m/s) when a wheel drops off a lip."},
        "size": {"long": 7.2, "wide": 3.6, "high": 2.7, "gun_out": round(TURRET_AT.x + GUN_AT.x + MUZZLE_X - HALF_L, 3), "rail_gun_out": round(-HALF_L - MG_MUZZLE.x, 3)},
        "deck": {"centre": game((-2.85, 0.0, DECK)), "half": [0.7, 0.0, 1.65], "seats": deck_seats},
        "door": {"at": game((-3.62, 0.0, 0.95)), "out": [-1.0, 0.0, 0.0]},
        "exits": [game((-4.3, 0.9, 0.0)), game((-4.3, -0.9, 0.0))],
        "crew": {"inside": True, "gunner": {"at": game((-3.235 + 0.455, 0.0, DECK)), "face": [-1.0, 0.0, 0.0]},
                 "_": "v0.1.6 (crews): the crew ride inside, out of sight (its hatches are shut). Only the rail gunner (the crew's machine gunner) is drawn: kneeling on the back deck at his gun's grips (at: his feet, hull frame; face: the way he looks)."},
        "collision": [
            {"node": "Hull", "centre": game((0.0, 0.0, 0.98)), "half": [3.6, 0.56, 1.8], "rotation": [0, 0, 0, 1]},
            {"node": "Hull", "centre": game((0.0, 0.0, 0.45)), "half": [3.5, 0.45, 1.85], "rotation": [0, 0, 0, 1]},
            {"node": "Turret", "centre": game((turret_world.x, 0.0, DECK + 0.6)), "half": [1.9, 0.6, 1.6], "rotation": [0, 0, 0, 1]},
            {"node": "Gun", "centre": game((gun_world.x + 1.9, 0.0, gun_world.z)), "half": [1.35, 0.22, 0.22], "rotation": [0, 0, 0, 1]},
        ],
    })


# ---- Build ------------------------------------------------------------------------------------------------------
def make_pieces():
    hull = build_hull()
    belt_len = hull.belt_len
    obj = hull.finish()
    obj["belt_len"] = belt_len
    damaged = build_hull("damaged", Piece("ox_hull_damaged"))
    dobj = damaged.finish()
    dobj["belt_len"] = damaged.belt_len
    return {"ox_hull": obj, "ox_hull_damaged": dobj, "ox_turret": build_turret().finish(), "ox_gun": build_gun().finish()}


# v0.1.2 (vehiclelook): the damaged hull's soot (Blender, hull frame): up the right side from the holes, round the nose and over the back.
DAMAGED_SOOT = [((0.6, -1.7, 1.4), 1.4), ((-1.6, -1.7, 1.3), 1.2), ((2.5, -0.5, 1.2), 1.1), ((-3.4, 0.4, 1.3), 1.0)]


class WreckPiece(vk.Piece):
    """A burnt kit piece that takes the Ox's own geometry (build_hull, build_turret, build_gun): its power lead is a plain cable."""

    def __init__(self, name):
        super().__init__(name, burnt=True)

    def belt(self, path, width_x, thick=0.012, zone="brass"):
        pts = [Vector(q) for q in path]
        self.tube([Vector(((width_x[0] + width_x[1]) / 2, q.y, q.z)) for q in pts], 0.014, "iron", "s")
        return sum((pts[i] - pts[i - 1]).length for i in range(1, len(pts)))


def build_wreck():
    """v0.1.2 (vehiclelook): the burnt Ox as one file (the kit's pipeline, no paint): links burnt through and the right track thrown, skirts gone,
    the turret slewed 34 degrees, the gun dipped onto the nose, everything a little lower."""
    hull = build_hull("wreck", WreckPiece("ox_wreck_hull"))
    hull.belt_len = getattr(hull, "belt_len", 0.0)
    slew = Matrix.Rotation(math.radians(34), 4, "Z")
    turret = vk.place(build_turret(WreckPiece("ox_wreck_turret")).finish(), Matrix.Translation(TURRET_AT) @ slew)
    gun = vk.place(build_gun(WreckPiece("ox_wreck_gun")).finish(), Matrix.Translation(TURRET_AT) @ slew @ Matrix.Translation(GUN_AT) @ Matrix.Rotation(math.radians(DIP * 0.8), 4, "Y"))
    obj = vk.join([hull.finish(), turret, gun], "ox_wreck")
    vk.shift(obj, (0, 0, -0.06))
    tris = vk.make_model(obj, "ox_wreck", 201, 0.0, WRECK_BUDGET[1], WRECK_BUDGET)
    vk.write_body("ox_wreck", 2.6, 3.8, painted=False, note="The burnt Ox (v0.1.2, tools/blender/build_ox.py build). Faces +X, origin on the ground under the hull's middle.")
    return tris


def build():
    common.reset_scene()
    loop, _, _ = track_loop()
    pieces = make_pieces()
    belt_len = pieces["ox_hull"]["belt_len"]
    total = [0, 0]
    global SOOT
    for seed, (name, obj) in enumerate(pieces.items()):
        print(f"{name}: {common.triangle_count(obj)} triangles at LOD0")
        unwrap(obj)
        SOOT = DAMAGED_SOOT if name == "ox_hull_damaged" else []
        paint_maps(obj, name, 11 + seed * 7, PIVOTS[name].z)
        vertex_masks(obj, PIVOTS[name].z)
    SOOT = []
    for name, obj in pieces.items():
        belt = None
        if name in ("ox_hull", "ox_hull_damaged"):
            belt = keep_faces(obj, lambda n: n.startswith("b."), "belt")
            body = keep_faces(obj, lambda n: not n.startswith("b."), name + "_body")
            bpy.data.objects.remove(obj)
            obj = body
        far = lod1(obj, LOD1_CAP[name])
        far2 = vk.lod2(far)   # v0.3.7 (F33): the hull's third, farthest level (None for the turret and gun: their far level is small already)
        for o in (obj, far) + ((belt,) if belt else ()) + ((far2,) if far2 else ()):
            to_own(o)
            common.triangulate_ngons(o)
        obj.name, far.name = "LOD0", "LOD1"
        if far2:
            far2.name = "LOD2"
        path = os.path.join(common.MODELS, name + ".glb")
        if belt:
            export_with_belt(obj, belt, far, path, far2)
            belt.name = "belt"
        else:
            common.export_glb([obj, far] + ([far2] if far2 else []), path, BUDGET[0], BUDGET[1])
        if far2:
            bpy.data.objects.remove(far2)
        if name != "ox_hull_damaged":   # the whole tank: one hull at a time
            total[0] += common.triangle_count(obj) + (common.triangle_count(belt) if belt else 0)
            total[1] += common.triangle_count(far)
        obj.name, far.name = name, name + "_far"
        far.hide_render = True
        if name not in ("ox_hull", "ox_hull_damaged"):
            obj.location = PIVOTS[name]
            far.location = PIVOTS[name]
    print(f"the whole Ox: {total[0]} triangles at LOD0, {total[1]} at LOD1 (truck budget {BUDGET[0]} / {BUDGET[1]})")
    if total[0] > BUDGET[0] or total[1] > BUDGET[1]:
        raise ValueError("the whole Ox is over the truck's budget")
    print("ox_wreck:", build_wreck())
    write_sidecars(loop, belt_len, track_loop()[1])
    common.save_work("ox")


# ---- Render -----------------------------------------------------------------------------------------------------
def plain(name, rgb, rough=0.9):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = lin(rgb) + (1.0,)
    b.inputs["Roughness"].default_value = rough
    return m


def textured(model, colour_attr):
    """A preview of what crowd.frag does with the piece's own maps: neutral grey Diffuse times the army's colours
    through the paint masks, chips where the chip order is under the wear, iron and rubber as they are, dirt (COLOR_0
    g) and worn edges (COLOR_0 a) on top. Registry Issue colours."""
    folder = common.own_set_dir(model, "body")
    m = bpy.data.materials.new("show_" + model)
    m.use_nodes = True
    nt = m.node_tree
    N, L = nt.nodes, nt.links.new
    bsdf = N.get("Principled BSDF")

    def img(name, colour):
        t = N.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(os.path.join(folder, name + ".png"), check_existing=False)
        t.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"
        t.image.alpha_mode = "CHANNEL_PACKED"
        return t

    def rgb(hexstr=None, value=None):
        node = N.new("ShaderNodeRGB")
        node.outputs[0].default_value = (lin(hexstr) if hexstr else value) + (1.0,)
        return node.outputs[0]

    def mix(a, b, f):
        node = N.new("ShaderNodeMix")
        node.data_type = "RGBA"
        if isinstance(f, float):
            node.inputs[0].default_value = f
        else:
            L(f, node.inputs[0])
        L(a, node.inputs[6])
        L(b, node.inputs[7])
        return node.outputs[2]

    def math_node(op, a, b):
        node = N.new("ShaderNodeMath")
        node.operation = op
        for i, x in enumerate((a, b)):
            if isinstance(x, float):
                node.inputs[i].default_value = x
            else:
                L(x, node.inputs[i])
        return node.outputs[0]

    def ramp(value, lo, hi):
        """1 below lo, 0 above hi, smooth between."""
        node = N.new("ShaderNodeMapRange")
        node.interpolation_type = "SMOOTHSTEP"
        L(value, node.inputs["Value"])
        node.inputs["From Min"].default_value, node.inputs["From Max"].default_value = lo, hi
        node.inputs["To Min"].default_value, node.inputs["To Max"].default_value = 1.0, 0.0
        return node.outputs[0]

    D, A, P = img("Diffuse", True), img("arm", False), img("paint", False)
    sp = N.new("ShaderNodeSeparateColor")
    L(P.outputs["Color"], sp.inputs["Color"])
    col = rgb(ZONES["plates"][2])
    for zone, src in (("coat", sp.outputs[0]), ("panel", sp.outputs[1]), ("accent", sp.outputs[2]), ("band", P.outputs["Alpha"])):
        col = mix(col, rgb(ZONES[zone][2]), src)
    sd = N.new("ShaderNodeSeparateColor")
    L(D.outputs["Color"], sd.inputs["Color"])
    tone = math_node("DIVIDE", sd.outputs[1], 0.2159)
    sc = N.new("ShaderNodeVectorMath")
    sc.operation = "SCALE"
    L(col, sc.inputs[0])
    L(tone, sc.inputs["Scale"])
    w = 0.3 * (0.45 + 1.1 * 0.5)   # Registry Issue worn 0.3, an average body
    under = mix(rgb(value=(0.20, 0.20, 0.21)), rgb(value=(0.42, 0.40, 0.38)), ramp(A.outputs["Alpha"], w * 0.25, w * 0.6))
    coated = mix(sc.outputs[0], under, ramp(A.outputs["Alpha"], w - 0.04, w + 0.04))
    albedo = mix(D.outputs["Color"], coated, D.outputs["Alpha"])
    vc = N.new("ShaderNodeVertexColor")
    vc.layer_name = colour_attr
    sv = N.new("ShaderNodeSeparateColor")
    L(vc.outputs["Color"], sv.inputs["Color"])
    albedo = mix(albedo, rgb(value=(0.16, 0.13, 0.095)), math_node("MULTIPLY", sv.outputs[1], 0.45))
    albedo = mix(albedo, rgb(value=(0.25, 0.245, 0.215)), math_node("MULTIPLY", math_node("SUBTRACT", 1.0, vc.outputs["Alpha"]), 0.6))
    L(albedo, bsdf.inputs["Base Color"])
    sa = N.new("ShaderNodeSeparateColor")
    L(A.outputs["Color"], sa.inputs["Color"])
    L(sa.outputs[1], bsdf.inputs["Roughness"])
    L(sa.outputs[2], bsdf.inputs["Metallic"])
    return m


def import_piece(name):
    """The exported .glb, LOD0 shown (with the belt under it), LOD1 hidden, the own maps on it. Returns LOD0."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(common.MODELS, name + ".glb"))
    new = [o for o in bpy.data.objects if o not in before]
    root = None
    for o in new:
        if o.type != "MESH":
            continue
        if o.name.startswith("LOD1"):
            o.hide_render = True
            continue
        if o.name.startswith("LOD0"):
            root = o
        attr = o.data.color_attributes[0].name if o.data.color_attributes else "Col"
        o.data.materials.clear()
        o.data.materials.append(textured(name, attr))
    root.rotation_mode = "XYZ"   # the importer leaves quaternions; the gun's dip is set as Euler
    print(f"  imported {name}: {[o.name for o in new]}, root rotation {tuple(round(a, 4) for a in root.rotation_euler)}")
    return root


def scene_setup(size=400):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 40
    sc.cycles.use_denoising = True
    sc.cycles.denoiser = "OPENIMAGEDENOISE"
    sc.cycles.max_bounces = 4
    sc.render.film_transparent = False
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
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
    ground.from_pydata([(-size, -size, 0), (size, -size, 0), (size, size, 0), (-size, size, 0)], [], [(0, 1, 2, 3)])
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


def plateau_and_bug():
    """For the neck test (VEHICLES.md, the round 1 review): the Ox on a plateau whose edge drops 2.5 m about a metre
    past its gun's mouth, and a low dark body at the bottom about 11 m out, beyond the 6 m it can't see or hit."""
    sc = bpy.context.scene
    bpy.data.objects.remove(bpy.data.objects["ground"])
    edge, foot, drop, far = 5.4, 6.6, -2.5, 120.0
    xs_ys = [(-far, -far, 0), (edge, -far, 0), (edge, far, 0), (-far, far, 0),
             (foot, -far, drop), (far, -far, drop), (far, far, drop), (foot, far, drop)]
    mesh = bpy.data.meshes.new("plateau")
    mesh.from_pydata(xs_ys, [], [(0, 1, 2, 3), (1, 4, 7, 2), (4, 5, 6, 7)])
    mesh.materials.append(plain("bank", "5E5446", 0.95))
    sc.collection.objects.link(bpy.data.objects.new("plateau", mesh))
    bug = bpy.data.meshes.new("bug")
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=6, radius=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * 1.1, v.co.y * 0.7, max(v.co.z, -0.1) * 0.55 + 0.05))
    bm.to_mesh(bug)
    bm.free()
    bug.materials.append(plain("bug", "3A2A2C", 0.5))
    b = bpy.data.objects.new("bug", bug)
    b.location = (11.0, 0, drop)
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


def rts_camera(focus, width=115.0, aspect=16 / 9, toward=(11.5, -9.5)):
    """The game's normal battle view (PlayApp: LineWidth 115 m across; PlayCamera.PitchFor: 46 degrees down;
    OrbitCamera: 18 degrees tall)."""
    pitch = 42 + math.log(width / 70) / math.log(1100 / 70) * 22
    fov = math.radians(18)
    dist = width / 2 / (math.tan(fov / 2) * aspect)
    h = Vector((toward[0], toward[1], 0)).normalized()
    loc = Vector(focus) + h * dist * math.cos(math.radians(pitch)) + Vector((0, 0, dist * math.sin(math.radians(pitch))))
    cam = camera(ROUND + "rtscam", loc, focus)
    cam.data.sensor_fit = "VERTICAL"
    cam.data.sensor_height = 24.0
    cam.data.lens = 12.0 / math.tan(fov / 2)
    cam.data.clip_end = 2000
    print(f"  rts camera: {dist:.0f} m away, {pitch:.1f} degrees down")
    return cam


def zoom_crop(src, dst, box, scale):
    """A nearest-neighbour blow-up of part of a render (what the game's pixels hold, only bigger)."""
    im = bpy.data.images.load(src, check_existing=False)
    w, h = im.size
    px = np.array(im.pixels[:], np.float32).reshape(h, w, 4)[::-1]   # row 0 at the top
    x0, y0, x1, y1 = box
    part = px[y0:y1, x0:x1]
    part = np.repeat(np.repeat(part, scale, 0), scale, 1)
    srgb = np.where(part[..., :3] <= 0.0031308, part[..., :3] * 12.92, 1.055 * np.power(np.clip(part[..., :3], 0, 1), 1 / 2.4) - 0.055) \
        if im.colorspace_settings.name != "sRGB" else part[..., :3]
    out = np.concatenate([srgb, np.ones(part.shape[:2] + (1,), np.float32)], -1)
    write_rgba(dst, np.clip(out * 255 + 0.5, 0, 255).astype(np.uint8))
    bpy.data.images.remove(im)


def shoot(sc, cam, name, size, gun=None, dip=0.0):
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.camera = cam
    if gun is not None:
        gun.rotation_euler = (0, math.radians(dip), 0)
    sc.render.filepath = os.path.join(RENDERS, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("  rendered", sc.render.filepath)
    return sc.render.filepath


def render(neck_only=False):
    common.reset_scene()
    sc = scene_setup()
    hull = import_piece("ox_hull")
    turret = import_piece("ox_turret")
    gun = import_piece("ox_gun")
    turret.location = TURRET_AT
    gun.location = TURRET_AT + GUN_AT
    os.makedirs(RENDERS, exist_ok=True)
    stand_in_man((-4.9, -2.4, 0))
    centre = Vector((0.0, 0, 1.2))
    for name, loc, target, lens, ortho, size in (
            ("front34", (11.5, -9.5, 5.0), centre, 42, None, (1600, 1000)),
            ("side", (-0.1, -30, 1.4), (-0.1, 0, 1.4), None, 12.5, (1600, 800)),
            ("rear34", (-12.0, 9.0, 5.5), (-0.4, 0, 1.2), 42, None, (1600, 1000)),
            ("mg", (-5.3, 1.75, 3.05), (-3.68, 0.07, 2.08), 50, None, (1400, 1000))):
        if neck_only:
            break
        shoot(sc, camera(ROUND + name, loc, target, lens or 50, ortho), ROUND + name, size, gun, 0.0)
    if not neck_only:
        top = camera(ROUND + "top", (0.0, 0, 30), (0.0, 0, 0), ortho=10.5)
        top.rotation_euler = (0, 0, 0)
        shoot(sc, top, ROUND + "top", (1500, 1000), gun, 0.0)
        path = shoot(sc, rts_camera((0.0, 0.0, 0.8)), ROUND + "rtscam", (1920, 1080), gun, 0.0)
        zoom_crop(path, os.path.join(RENDERS, ROUND + "rtscam_zoom.png"), (870, 480, 1050, 600), 5)
    # The neck test (VEHICLES.md): two small pictures at game height, gun level and gun down over the plateau's
    # edge, the bug below.
    bpy.data.objects.remove(bpy.data.objects["man"])
    plateau_and_bug()
    for name, dip in (("neck_level", 0.0), ("neck_dipped", DIP)):
        shoot(sc, camera(ROUND + name, (3.0, -25, 11), (5.5, 0, -0.9), 50), ROUND + name, (900, 560), gun, dip)
    hull.select_set(False)


if __name__ == "__main__":
    mode = (common.script_args() or ["build"])[0]
    {"build": build, "render": render, "neck": lambda: render(neck_only=True)}[mode]()
    print("build_ox done:", mode)
