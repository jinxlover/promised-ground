"""The Plough, remade (Build 5 item 35): an excavator-like digger with a long arm (boom and stick) and a toothed scoop,
our own design, built in code (plan: build5-prep/AD-plough.md sections 3-4, 8-9 as corrected by check5-AD; owner's
answers in build5-notes: white boom and black stick in the default scheme, spoil heaped at the back toward base, the
rear blade for looks and steadying, a wreck model, damage shown as scorch).

Run headless, one job at a time, through the cutoff (Cycles on the processor), with the art worktree as the output
(DIRTSIDE_ASSETS_ROOT=E:/Dirtside-data/wt/b5-vehicle-models-art in the environment):
    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/build_plough.py -- build
    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/build_plough.py -- render 1

build : plough_hull, plough_cab, plough_boom, plough_stick, plough_bucket, plough_blade (each LOD0 + LOD1, its own
        body.json, crowd format, paint "machine"), plough_wreck (one file, burnt, arm slumped, unpainted) and
        plough.vehicle.json: the chain of pieces and pivots, the dig cycle, the bucket's tip, variants.
render <round>: E:/Dirtside-data/build5-prep/plough-renders/plough_r<round>_*.png (never overwritten); round 0 drafts.

Shape, Blender metres (X front, Y left, Z up; origin on the ground under the middle):
- Tracks 4.6 long, 0.6 links, 3.4 over the tracks; sprocket behind, idler in front, seven rollers. A carbody and a
  slew ring 2.2 across on top (1.15 up).
- The cab piece turns on the ring: a 3.0 m deck, a squared cab on the left front (slab sides, slits behind iron lids,
  an overhanging roof with the orange plate), the engine house, the counterweight with its white number, the coal-gas
  drum behind the cab, timber on a rack on the right. The boom's foot pin right of the cab.
- Boom 5.8 m (a bent box beam), stick 3.0 m, scoop 1.24 m wide (the trench floor) and 1.4 deep, six square pale teeth.
  Reach about 9.5 m; in a 1.7 m trench the scoop works 4.5-7.5 m out.
- A rear blade 3.4 x 0.6 m on two push arms (for looks and steadying).
- Paint (docs/BODIES.md "machine"): plates black (none); R coat = blade and counterweight; G panel = boom and the number;
  B accent = the cab roof's plate; A band = a band on the stick at its pin. The STICK is on plates, so it is black in the
  default scheme as the owner asked (white boom, black stick); C0's note put the stick on accent, which is orange in
  Registry Issue: see STICK_ZONE and the report's question. Iron, rubber and teeth are unpainted.
Pieces and pivots, all exported in their own frames with the pivot at the origin and the piece at rest (angle 0):
the boom and stick lie along +X, the bucket hangs on from the stick's end, the blade sits down.
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import common  # noqa: E402
import vehicle_kit as vk  # noqa: E402
from vehicle_kit import Piece, game  # noqa: E402
import vehicle_tracks as vt  # noqa: E402

vt.patch_kit(vk)   # v0.1.2 (vehiclelook): the links run (their strips, vehicle_tracks.py)

RENDERS = os.path.join(vk.PREP, "plough-renders")
STICK_ZONE = "plates"     # black in the default scheme (owner: "white boom and black stick"); "accent" would follow C0's note

TRACK_Y, TRACK_W, TRACK_HALF, TRACK_R, TRACK_ZC = 1.4, 0.6, 1.95, 0.40, 0.40
LINKS = 58
LINK_STEP = (4 * TRACK_HALF + 2 * math.pi * TRACK_R) / LINKS   # v0.1.2: one link along the loop (m)
SLEW_AT = Vector((0.0, 0.0, 1.15))
BOOM_AT = Vector((0.75, -0.25, 0.55))      # the boom's foot pin in the cab's frame
L_BOOM, L_STICK = 5.8, 3.0
BLADE_AT = Vector((-1.95, 0.0, 0.55))
BUCKET_W = 1.24
SHELL = [(-0.05, 0.10), (0.6, 0.25), (1.15, 0.0), (1.40, -0.55), (1.25, -1.05)]   # the scoop's back, in its frame (x, z)
TEETH_DIR = Vector((-0.15, 0, -0.5)).normalized()
TIP = Vector((SHELL[-1][0], 0, SHELL[-1][1])) + TEETH_DIR * 0.22
LIMITS = {"cab": (-180, 180), "boom": (-45, 60), "stick": (-150, -35), "bucket": (-100, 60), "blade": (0, 15)}
TROUGH = (0.62, 0.86, 1.7)                 # trench floor half, lip half, depth (Earth.cs)

PIECES = ("plough_hull", "plough_cab", "plough_boom", "plough_stick", "plough_bucket", "plough_blade")
CAPS = {"plough_hull": (11000, 3500), "plough_cab": (5000, 1600), "plough_boom": (1500, 500), "plough_stick": (1200, 400),
        "plough_bucket": (1500, 500), "plough_blade": (800, 300)}
WRECK_BUDGET = (21000, 7000)


def ry(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Y")


def rz(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Z")


def tr(v):
    return Matrix.Translation(Vector(v))


# ---- Pieces -----------------------------------------------------------------------------------------------------
def stadium(t):
    """A point and its outward normal at share t (0..1) round a track loop (x, z)."""
    straight = 2 * TRACK_HALF
    arc = math.pi * TRACK_R
    total = 2 * straight + 2 * arc
    d = (t % 1.0) * total
    if d < straight:                                   # top, front to back
        return Vector((TRACK_HALF - d, 0, TRACK_ZC + TRACK_R)), Vector((0, 0, 1))
    d -= straight
    if d < arc:                                        # back round the sprocket
        a = math.pi / 2 + d / TRACK_R
        n = Vector((math.cos(a), 0, math.sin(a)))
        return Vector((-TRACK_HALF, 0, TRACK_ZC)) + n * TRACK_R, n
    d -= arc
    if d < straight:                                   # bottom, back to front
        return Vector((-TRACK_HALF + d, 0, TRACK_ZC - TRACK_R)), Vector((0, 0, -1))
    d -= straight
    a = -math.pi / 2 + d / TRACK_R
    n = Vector((math.cos(a), 0, math.sin(a)))
    return Vector((TRACK_HALF, 0, TRACK_ZC)) + n * TRACK_R, n


def hull(burnt=False):
    p = Piece("plough_hull", burnt)
    rng = random.Random(5)
    links = LINKS
    for s in (1, -1):
        y = s * TRACK_Y
        for k in range(links):
            if burnt and rng.random() < 0.12:
                continue
            c, n = stadium(k / links)
            t = Vector((-n.z, 0, n.x))
            m = Matrix((t, Vector((0, 1, 0)), n)).transposed()
            if burnt:
                p.box(c + Vector((0, y, 0)) + n * 0.03, (0.17, TRACK_W, 0.06), "iron", "s", m)
                p.box(c + Vector((0, y, 0)) + n * 0.075, (0.04, TRACK_W * 0.95, 0.035), "iron", "d", m)
            else:   # v0.1.2 (vehiclelook): a running link (its grouser painted on its strip)
                vt.add_link(p, c + Vector((0, y, 0)) + n * 0.03, t, n, Vector((0, 1, 0)), LINK_STEP, TRACK_W, 0.06, s)
        p.cyl((-TRACK_HALF, y, TRACK_ZC), "y", TRACK_R - 0.05, 0.5, "iron", "s", seg=16)      # sprocket
        for k in range(12):
            a = 2 * math.pi * k / 12
            p.box((-TRACK_HALF + math.cos(a) * (TRACK_R - 0.03), y, TRACK_ZC + math.sin(a) * (TRACK_R - 0.03)), (0.07, 0.12, 0.07), "iron", "d")
        p.cyl((TRACK_HALF, y, TRACK_ZC), "y", TRACK_R - 0.06, 0.5, "iron", "s", seg=16)       # idler
        for k in range(7):
            p.cyl((-1.5 + 0.5 * k, y, 0.17), "y", 0.11, 0.45, "iron", "s", seg=10)
        for x in (-0.7, 0.7):
            p.cyl((x, y, 0.72), "y", 0.07, 0.3, "iron", "s", seg=8)
        p.box((0, y, TRACK_ZC), (2 * TRACK_HALF - 0.3, 0.38, 0.42), "plates", bevel=0.02)          # track frame
        for x in (-1.2, -0.4, 0.4, 1.2):
            p.bolt((x, y + s * 0.2, TRACK_ZC + 0.1), (0, s, 0))
        p.box((-TRACK_HALF, s * 1.15, 0.55), (0.25, 0.16, 0.3), "iron", "s")                        # blade pin brackets
    p.box((0, 0, 0.82), (2.8, 2.1, 0.58), "plates", bevel=0.02)                                     # carbody
    for s in (1, -1):
        p.box((0, s * 1.0, 0.6), (1.8, 0.6, 0.32), "plates")
    p.cyl((0, 0, 1.125), "z", 1.1, 0.05, "iron", "s", seg=32)                                       # slew ring
    p.box((1.45, 0, 0.75), (0.1, 1.6, 0.4), "plates", cut=True)                                     # front guard
    return p


def cab(burnt=False):
    """The turning deck (origin: the slew ring's centre, 1.15 up)."""
    p = Piece("plough_cab", burnt)
    p.box((-0.3, 0, 0.15), (3.6, 3.0, 0.3), "plates", bevel=0.02, cut=True)                            # deck
    prof = [(-2.25, 0.3), (-1.35, 0.3), (-1.35, 1.25), (-2.05, 1.25), (-2.32, 1.0), (-2.32, 0.55)]
    p.side_prism(prof, -1.45, 1.45, "coat", bevel=0.02)                                                # counterweight
    if not burnt:
        p.box((-2.325, 0, 0.82), (0.015, 0.7, 0.3), "panel")                                          # the white number
    p.box((-0.68, 0, 0.72), (1.35, 2.9, 0.84), "plates", bevel=0.015)                                  # engine house
    for k in range(5):
        p.line((-1.25 + 0.22 * k, -1.452, 0.5), (-1.25 + 0.22 * k, -1.452, 0.95), (0, -1, 0), 0.03)
    for y in (-1.05, -1.3):                                                                            # timber on its rack
        for k in range(3):
            p.box((-0.6, y, 1.2 + 0.11 * k), (2.1, 0.12, 0.1), "wood")
    for x in (-1.4, 0.2):
        p.box((x, -1.18, 1.3), (0.06, 0.6, 0.45), "iron", "s")
    p.cyl((-0.25, 1.0, 1.65), "z", 0.26, 1.0, "iron", "s", seg=16)                                     # coal-gas drum
    p.tube([(-0.25, 1.0, 2.1), (-0.25, 1.0, 2.25), (0.05, 0.9, 2.25), (0.05, 0.6, 1.8)], 0.04, "iron", "s")
    p.cyl((-0.95, -0.55, 1.55), "z", 0.06, 1.2, "iron", "s", seg=8)                                    # exhaust
    # the cab: slab sides, slits behind iron lids, overhanging roof with the orange plate
    p.box((0.75, 0.85, 1.15), (1.4, 1.2, 1.7), "plates", bevel=0.02)
    for (c, n, size) in (((1.457, 0.85, 1.62), (1, 0, 0), (0.005, 0.9, 0.14)), ((0.75, 1.457, 1.62), (0, 1, 0), (1.0, 0.005, 0.12)),
                         ((0.75, 0.243, 1.62), (0, -1, 0), (1.0, 0.005, 0.12))):
        p.box(c, size, "dark" if not burnt else "char")
        hinge = Vector(c) + Vector(n) * 0.03 + Vector((0, 0, 0.12))
        ax = Vector(n).cross(Vector((0, 0, 1)))
        m = Matrix.Rotation(math.radians(-32), 3, ax)
        lid = Vector((size[0] + 0.04 if n[0] == 0 else 0.03, size[1] + 0.04 if n[1] == 0 else 0.03, 0.22))
        p.box(hinge + m @ Vector((0, 0, -0.11)) + Vector(n) * 0.02, tuple(lid), "plates", rot=m, cut=True)
        p.hinge(hinge, ax, 0.3)
    p.line((0.2, 1.455, 0.4), (0.2, 1.455, 1.9), (0, 1, 0))
    p.line((1.1, 1.455, 0.4), (1.1, 1.455, 1.9), (0, 1, 0))
    p.box((1.0, 1.47, 1.1), (0.12, 0.03, 0.04), "iron", "d")
    p.box((0.75, 0.85, 2.04), (1.65, 1.45, 0.08), "plates", bevel=0.01, cut=True)
    if not burnt:
        p.box((0.75, 0.85, 2.095), (1.1, 0.9, 0.03), "accent")
    for x in (0.05, 1.45):
        for y in (0.2, 1.5):
            p.bolt((x, y, 2.085), (0, 0, 1))
    # the boom's foot: two cheek plates and the pin boss; the lift rams' anchors on the deck
    for s in (1, -1):
        p.box((BOOM_AT.x, BOOM_AT.y + s * 0.27, 0.42), (0.6, 0.05, 0.45), "plates", cut=True)
        p.box((1.28, BOOM_AT.y + s * 0.16, 0.2), (0.25, 0.08, 0.25), "iron", "s")
    p.cyl(BOOM_AT, "y", 0.1, 0.65, "iron", "s", seg=12)
    p.tube([(-1.9, 1.45, 0.3), (-1.9, 1.45, 0.75), (0.0, 1.45, 0.75), (0.0, 1.45, 0.3)], 0.022, "iron", "s")   # hand rail
    p.box((0.2, 1.62, 0.15), (0.5, 0.3, 0.04), "iron", "s")                                            # step
    return p


def loft(p, spine, sections, zone, kind="z"):
    """A box beam along a spine: rectangle (width, height) at each spine point, square to the spine."""
    rings = []
    for i, (pt, (w, h)) in enumerate(zip(spine, sections)):
        a = Vector(spine[max(i - 1, 0)])
        b = Vector(spine[min(i + 1, len(spine) - 1)])
        t = (b - a).normalized()
        side = Vector((0, 1, 0))
        up = t.cross(side).normalized() * -1
        if up.z < 0:
            up = -up
        c = Vector(pt)
        rings.append([c + side * (w / 2) * sy + up * (h / 2) * sz for sy, sz in ((1, 1), (-1, 1), (-1, -1), (1, -1))])
    cos = [v for r in rings for v in r]
    faces = []
    for i in range(len(rings) - 1):
        for k in range(4):
            faces.append([i * 4 + k, i * 4 + (k + 1) % 4, (i + 1) * 4 + (k + 1) % 4, (i + 1) * 4 + k])
    faces += [[0, 1, 2, 3][::-1], [(len(rings) - 1) * 4 + k for k in range(4)]]
    return p.solid(cos, faces, zone, kind)


def ram(p, a, b, r=0.09, split=0.6):
    a, b = Vector(a), Vector(b)
    m = a.lerp(b, split)
    t = (b - a).normalized()
    p.cyl((a + m) / 2, t, r, (m - a).length, "iron", "s", seg=10)
    p.cyl((m + b) / 2, t, r * 0.55, (b - m).length, "pale", "s", seg=8)


def boom(burnt=False):
    """The boom (origin: its foot pin; its chord along +X to the stick's pin at L_BOOM)."""
    p = Piece("plough_boom", burnt)
    spine = [(0.0, 0, 0.0), (0.7, 0, 0.28), (2.4, 0, 0.5), (4.6, 0, 0.3), (L_BOOM, 0, 0.0)]
    secs = [(0.42, 0.42), (0.42, 0.58), (0.40, 0.55), (0.38, 0.46), (0.36, 0.36)]
    loft(p, spine, secs, "panel")
    for x, z in ((0.0, 0.0), (L_BOOM, 0.0)):
        p.cyl((x, 0, z), "y", 0.12, 0.52, "iron", "s", seg=12)
    for s in (1, -1):                                       # the lift rams under it (fixed to the boom)
        ram(p, (0.55, s * 0.17, -0.48), (2.3, s * 0.17, 0.15), 0.09, 0.55)
    ram(p, (2.0, 0, 0.85), (L_BOOM + 0.25, 0, 0.55), 0.085, 0.6)     # the stick's ram on its back
    for x in (1.2, 2.4, 3.6, 4.8):
        p.bolt((x, 0.2, 0.36), (0, 1, 0))
        p.bolt((x, -0.2, 0.36), (0, -1, 0))
    return p


def stick(burnt=False):
    """The stick (origin: the boom's tip pin; +X to the bucket's pin at L_STICK)."""
    p = Piece("plough_stick", burnt)
    loft(p, [(-0.5, 0, 0.2), (0.0, 0, 0.05), (L_STICK, 0, 0.0)], [(0.34, 0.5), (0.36, 0.46), (0.3, 0.3)], STICK_ZONE)
    p.box((0.35, 0, 0.03), (0.22, 0.38, 0.5), "band")                       # the band at the pin
    ram(p, (0.0, 0, 0.36), (2.5, 0, 0.26), 0.075, 0.55)                     # the scoop's ram
    for s in (1, -1):
        p.box((2.75, s * 0.2, 0.12), (0.5, 0.04, 0.22), "iron", "s")       # link plates
    p.cyl((L_STICK, 0, 0), "y", 0.09, 0.46, "iron", "s", seg=10)
    p.cyl((-0.45, 0, 0.2), "y", 0.08, 0.42, "iron", "s", seg=10)
    return p


def bucket(burnt=False):
    """The scoop (origin: its pin on the stick's end): a curved back, side plates, six square pale teeth, cutters."""
    p = Piece("plough_bucket", burnt)
    hw = BUCKET_W / 2
    pts = [Vector((x, 0, z)) for x, z in SHELL]
    for a, b in zip(pts, pts[1:]):
        p.slab([a + Vector((0, hw, 0)), b + Vector((0, hw, 0)), b + Vector((0, -hw, 0)), a + Vector((0, -hw, 0))], 0.04, "iron",
               up=(b - a).cross(Vector((0, 1, 0))) * -1, cut=False)
    for s in (1, -1):
        side = [(x, s * (hw + 0.005), z) for x, z in SHELL]
        p.prism(side, [(x, s * (hw + 0.035), z) for x, z in SHELL], "iron")
    lip = Vector((SHELL[-1][0], 0, SHELL[-1][1]))
    m = Matrix((TEETH_DIR, Vector((0, 1, 0)), TEETH_DIR.cross(Vector((0, 1, 0))))).transposed()
    for k in range(6):
        y = -hw + 0.1 + (2 * hw - 0.2) * k / 5
        p.box(lip + TEETH_DIR * 0.11 + Vector((0, y, 0)), (0.22, 0.09, 0.06), "pale", "s", m)
    for s in (1, -1):
        p.box(lip + Vector((0.1, s * (hw + 0.03), 0.2)), (0.4, 0.03, 0.15), "pale", "s")   # side cutters
    p.box(lip + Vector((0.02, 0, 0.02)), (0.08, 2 * hw, 0.05), "pale", "s")               # the cutting edge
    for a, b in ((pts[1], pts[2]), (pts[2], pts[3]), (pts[3], pts[4])):
        c = (a + b) / 2
        n = (b - a).cross(Vector((0, 1, 0))).normalized() * -1
        for y in (-0.4, 0.0, 0.4):
            p.box(c + n * 0.03 + Vector((0, y, 0)), (0.06, 0.12, 0.03), "iron", "d")       # wear strips
    p.cyl((0, 0, 0), "y", 0.09, 0.5, "iron", "s", seg=10)
    p.cyl((0.45, 0, 0.30), "y", 0.07, 0.4, "iron", "s", seg=10)
    return p


def blade(burnt=False):
    """The rear blade (origin: its push arms' pins on the hull; exported down, its edge on the ground)."""
    p = Piece("plough_blade", burnt)
    prof = [(-0.70, -0.52), (-0.80, -0.30), (-0.84, -0.05), (-0.80, 0.08)]
    for a, b in zip(prof, prof[1:]):
        a, b = Vector((a[0], 0, a[1])), Vector((b[0], 0, b[1]))
        p.slab([a + Vector((0, 1.7, 0)), b + Vector((0, 1.7, 0)), b + Vector((0, -1.7, 0)), a + Vector((0, -1.7, 0))], 0.05, "coat", up=(-1, 0, 0))
    p.box((-0.70, 0, -0.50), (0.06, 3.4, 0.05), "pale", "s")                   # the cut edge
    for s in (1, -1):
        p.span((0, s * 1.15, 0), (-0.72, s * 1.15, -0.25), 0.12, "iron", "s")  # push arms
        p.cyl((0, s * 1.15, 0), "y", 0.07, 0.2, "iron", "s", seg=8)
    ram(p, (0.05, 0, 0.32), (-0.75, 0, -0.08), 0.07, 0.6)
    return p


MAKERS = {"plough_hull": hull, "plough_cab": cab, "plough_boom": boom, "plough_stick": stick, "plough_bucket": bucket, "plough_blade": blade}


# ---- Posing (picture only; the same maths the game's chain would do) --------------------------------------------
def matrices(slew=0.0, boom_a=0.0, stick_a=-150.0, curl=0.0, blade_a=0.0):
    """World matrices of each piece (Blender), angles in degrees, + raises the tip (game pitch about Z)."""
    m_cab = tr(SLEW_AT) @ rz(slew)
    m_boom = m_cab @ tr(BOOM_AT) @ ry(-boom_a)
    m_stick = m_boom @ tr((L_BOOM, 0, 0)) @ ry(-stick_a)
    m_bucket = m_stick @ tr((L_STICK, 0, 0)) @ ry(-curl)
    m_blade = tr(BLADE_AT) @ ry(-blade_a)
    return {"plough_hull": Matrix.Identity(4), "plough_cab": m_cab, "plough_boom": m_boom, "plough_stick": m_stick,
            "plough_bucket": m_bucket, "plough_blade": m_blade}


def solve(reach, height):
    """Two-link IK: boom and stick angles (degrees) that put the bucket's pin at `reach` m out from the slew ring and
    `height` m above the ground (in the cab's frame)."""
    px, pz = BOOM_AT.x, SLEW_AT.z + BOOM_AT.z
    dx, dz = reach - px, height - pz
    d = max(abs(L_BOOM - L_STICK) + 0.01, min(L_BOOM + L_STICK - 0.01, math.hypot(dx, dz)))
    a = math.atan2(dz, dx)
    b = math.acos(max(-1.0, min(1.0, (L_BOOM ** 2 + d ** 2 - L_STICK ** 2) / (2 * L_BOOM * d))))
    boom_a = a + b
    tx, tz = px + L_BOOM * math.cos(boom_a), pz + L_BOOM * math.sin(boom_a)
    stick_abs = math.atan2(height - tz, reach - tx)
    return math.degrees(boom_a), math.degrees(stick_abs - boom_a)


def tip_of(pose):
    """Where the teeth's tip stands (Blender, hull frame) in a pose."""
    return matrices(*pose)["plough_bucket"] @ TIP


def solve_tip(reach, height, curl, slew=0.0):
    """A pose whose teeth's tip stands `reach` m out from the slew ring and `height` m above the ground, the scoop
    curled `curl` degrees (the pin target is moved until the tip lands; a few rounds)."""
    pin = Vector((reach, height))
    pose = (slew, 0.0, -90.0, curl, 0.0)
    for _ in range(12):
        b, st = solve(pin.x, pin.y)
        pose = (0.0, b, st, curl, 0.0)
        t = tip_of(pose)
        err = Vector((t.x - reach, t.z - height))
        if err.length < 0.01:
            break
        pin -= err
    return (slew,) + pose[1:]


# The dig cycle: where the teeth's TIP goes (reach out from the slew ring, height above the ground), the scoop's curl
# and the slew. One scoop about every 3 s (war.json plough; the picture times it). Spoil goes 90 degrees to the base
# side (the owner: heaped at the back, toward base); -90 here is the Plough's right.
CYCLE = [("reach", 8.2, 0.6, -70, 0), ("bite", 6.4, -1.55, -15, 0), ("scoop", 5.3, -1.25, 50, 0),
         ("lift", 5.6, 2.0, 70, 0), ("swing", 5.4, 2.4, 70, -45), ("dump", 5.2, 2.2, -95, -90)]
STOWED = (0.0, 23.0, -138.0, 5.0, 12.0)    # slew, boom, stick, curl, blade (driving); b5-art-join: was (0, 0, -150, 40), which buried the teeth 0.48 m


def pose_of(phase):
    for name, reach, height, curl, slew in CYCLE:
        if name == phase:
            return solve_tip(reach, height, curl, slew)
    raise KeyError(phase)


# ---- Build ------------------------------------------------------------------------------------------------------
def wreck():
    """The burnt Plough as one file: the hull with links gone, the deck turned, the arm slumped onto the ground."""
    mats = matrices(slew=24, boom_a=-14, stick_a=-156, curl=95, blade_a=0)
    objs = [vk.place(MAKERS[n](True).finish(), mats[n]) for n in PIECES]
    return vk.join(objs, "plough_wreck")


def spec(tris):
    chain = [
        {"piece": "plough_cab", "parent": "plough_hull", "at": game(SLEW_AT), "axis": [0.0, 1.0, 0.0], "min": LIMITS["cab"][0], "max": LIMITS["cab"][1], "_": "the slew (yaw)"},
        {"piece": "plough_boom", "parent": "plough_cab", "at": game(BOOM_AT), "axis": [0.0, 0.0, 1.0], "min": LIMITS["boom"][0], "max": LIMITS["boom"][1]},
        {"piece": "plough_stick", "parent": "plough_boom", "at": game((L_BOOM, 0, 0)), "axis": [0.0, 0.0, 1.0], "min": LIMITS["stick"][0], "max": LIMITS["stick"][1], "_": "from the boom"},
        {"piece": "plough_bucket", "parent": "plough_stick", "at": game((L_STICK, 0, 0)), "axis": [0.0, 0.0, 1.0], "min": LIMITS["bucket"][0], "max": LIMITS["bucket"][1], "_": "the curl"},
        {"piece": "plough_blade", "parent": "plough_hull", "at": game(BLADE_AT), "axis": [0.0, 0.0, 1.0], "min": LIMITS["blade"][0], "max": LIMITS["blade"][1], "_": "down (0) while digging, up when driving"},
    ]
    keys = []
    for name, reach, height, curl, slew in CYCLE:
        _, b, st, _, _ = solve_tip(reach, height, curl, slew)
        keys.append({"phase": name, "reach": reach, "height": height, "curl": curl, "slew": slew, "boom": round(b, 2), "stick": round(st, 2)})
    data = {
        "_": "The Plough, remade (Build 5 item 35; tools/blender/build_plough.py). Six pieces, each its own crowd kind, exported in its own frame with its pivot at the origin and at rest (angle 0: the boom and stick along +X, the scoop hanging on from the stick's end, the blade down). chain: each piece rides its parent at 'at' (the parent's frame, game axes X front, Y up, Z right) and turns about 'axis' by an angle in degrees within min..max; + raises a tip (pitch about Z) or turns left (yaw about Y). The picture poses the arm; the rules only say what phase it is in.",
        "kind": "tracked", "sink": 0.03,
        "pieces": {"Hull": "plough_hull", "Turret": "plough_cab", "Gun": "plough_boom", "Stick": "plough_stick", "Bucket": "plough_bucket", "Blade": "plough_blade"},
        "turret": "Turret", "gun": "Gun", "turret_at": game(SLEW_AT), "gun_at": game(BOOM_AT), "gun_pitch": {"down": 45.0, "up": 60.0},
        "chain": chain,
        "lengths": {"boom": L_BOOM, "stick": L_STICK, "_": "pin to pin (m)"},
        "tip": game(TIP), "tip_": "The teeth's tip in the scoop's frame (from the scoop's pin).",
        "bucket_width": BUCKET_W,
        "stowed": {"slew": STOWED[0], "boom": STOWED[1], "stick": STOWED[2], "bucket": STOWED[3], "blade": STOWED[4], "_": "Driving: the boom raised, the stick tucked under it, the scoop just ahead of the front idler with its teeth about half a metre off the ground."},
        "dig_cycle": {"keys": keys, "_": "reach and height: where the teeth's TIP stands in the cab's frame (m out from the slew ring, m above the ground; tip as above); curl, slew in degrees; boom and stick: the two-link answer for that tip at that curl (lengths above), for reference. At the bite the picture moves the tip target to the real trench end (its distance and depth, ground - 1.7 m). Spoil is dumped at slew -90 (the Plough's right): the picture turns the cab so the dump is on the base side (the owner: spoil at the back, toward base), and the scoop opens (curl -95)."},
        "variants": {"repaired": "plough_hull", "wreck": "plough_wreck", "_": "No damaged model (the owner): damage shows as scorch, drawn by the picture. The wreck is one file (burnt, links gone, the arm slumped)."},
        "bands": {"wreck": "data/battle/war.json vehicleLooks.wreckAt"},
        "contacts": [game((x, s * TRACK_Y, 0.0)) for s in (1, -1) for x in np.linspace(-TRACK_HALF, TRACK_HALF, 7)],
        "wheels": {}, "tracks": [], "track_y": TRACK_Y, "track_width": TRACK_W,
        "track_uv": vt.sidecar(LINK_STEP),
        "springs": {"bogies": [round(-1.5 + 0.5 * k, 3) for k in range(7)], "track_y": TRACK_Y, "wheel_r": 0.11,
                    "travel": 0.1, "springHz": 1.6, "damping": 0.7, "pitchPerAccel": 0.016, "rollPerSide": 0.01, "jolt": 0.04,
                    "_": "v0.1.2 (vehiclelook, picture only): the rollers' x along each track (m, hull frame) on their own springs: travel (m), frequency (Hz), damping (share of critical), the hull's nose-up per m/s2 of braking and lean per m/s2 sideways (radians), the jolt (m/s) off a lip."},
        "exhaust": [game((-0.95, -0.55, SLEW_AT.z + 2.15))], "exhaust_dir": [0.0, 1.0, 0.0],
        "crew": {"driver": game(SLEW_AT + Vector((0.8, 0.85, 1.0))), "mate": game(SLEW_AT + Vector((0.4, 0.85, 1.0)))},
        "size": {"long": 9.0, "wide": 3.4, "high": 3.4, "reach": round(L_BOOM + L_STICK + BOOM_AT.x, 2)},
        "paint": {"zones": "machine", "boom and the counterweight's number": "panel (green): white in the default scheme",
                  "stick": f"{STICK_ZONE} (black in the default scheme)", "band on the stick": "band (alpha)", "cab roof plate": "accent (blue)",
                  "blade face and counterweight": "coat (red)", "unpainted": "iron, rubber, the pale teeth", "wreck": "no paint at all"},
        "triangles": tris,
        "collision": [
            {"node": "Hull", "centre": game((0, 0, 0.6)), "half": [2.35, 0.6, 1.7], "rotation": [0, 0, 0, 1]},
            {"node": "Turret", "centre": game((-0.3, 0, 1.9)), "half": [2.0, 0.9, 1.5], "rotation": [0, 0, 0, 1]},
        ],
    }
    common.write_json("plough.vehicle.json", data)


def build():
    common.reset_scene()
    tris = {}
    for k, name in enumerate(PIECES):
        lift = {"plough_hull": 0.0, "plough_cab": SLEW_AT.z, "plough_boom": SLEW_AT.z + BOOM_AT.z, "plough_stick": 2.0,
                "plough_bucket": 1.0, "plough_blade": BLADE_AT.z}[name]
        tris[name] = vk.make_model(MAKERS[name]().finish(), name, 121 + 7 * k, lift, CAPS[name][1], CAPS[name])
        height, radius = {"plough_hull": (1.2, 2.8), "plough_cab": (2.2, 2.5), "plough_boom": (0.7, 3.0), "plough_stick": (0.6, 1.8),
                          "plough_bucket": (1.4, 1.0), "plough_blade": (0.7, 1.8)}[name]
        vk.write_body(name, height, radius, painted=True)
    tris["plough_wreck"] = vk.make_model(wreck(), "plough_wreck", 177, 0.0, WRECK_BUDGET[1], WRECK_BUDGET)
    vk.write_body("plough_wreck", 2.6, 6.0, painted=False)
    whole = [sum(tris[n][i] for n in PIECES) for i in (0, 1)]
    print(f"the whole Plough: {whole[0]} triangles at LOD0, {whole[1]} at LOD1 (plan about 21k / 7k)")
    spec({n: list(t) for n, t in tris.items()})
    common.save_work("plough")


# ---- Render -----------------------------------------------------------------------------------------------------
def place_plough(at=(0, 0, 0), yaw=0.0, pose=STOWED, wrecked=False):
    """Imports the pieces and poses them; returns the root (hull)."""
    root = bpy.data.objects.new("plough_root", None)
    bpy.context.scene.collection.objects.link(root)
    root.location, root.rotation_euler = at, (0, 0, yaw)
    if wrecked:
        w = vk.import_model("plough_wreck")
        w.parent = root
        return root
    mats = matrices(*pose)
    for n in PIECES:
        o = vk.import_model(n)
        o.parent = root
        o.matrix_parent_inverse = Matrix.Identity(4)
        o.matrix_basis = mats[n]
    return root


def flat_ground():
    old = bpy.data.objects.get("ground")
    if old:
        bpy.data.objects.remove(old)
    g = bpy.data.meshes.new("ground")
    g.from_pydata([(-400, -400, 0), (400, -400, 0), (400, 400, 0), (-400, 400, 0)], [], [(0, 1, 2, 3)])
    g.materials.append(bpy.data.materials.get("ground") or vk.plain("ground", "77777A", 0.95))
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("ground", g))


def ground_with_trench(x0, x1, section=None):
    """The grey ground with a trench along X from x0 to x1 (Earth.cs: floor half 0.62, lip half 0.86, 1.7 deep), built
    as plain faces. section (an x): from there on the ground in front (y < 0) is left out and the cut face drawn, so a
    side view shows the trench's length in section."""
    old = bpy.data.objects.get("ground")
    if old:
        bpy.data.objects.remove(old)
    f, l, d = TROUGH
    S = 400.0
    quads = []

    def rect(xa, xb, ya, yb, z=0.0):
        quads.append([(xa, ya, z), (xb, ya, z), (xb, yb, z), (xa, yb, z)])
    if section is None:
        rect(-S, x0, -S, S)
        rect(x1, S, -S, S)
        rect(x0, x1, l, S)
        rect(x0, x1, -S, -l)
        quads.append([(x0, -l, 0), (x1, -l, 0), (x1, -f, -d), (x0, -f, -d)])
        quads.append([(x0, -f, -d), (x1, -f, -d), (x1, f, -d), (x0, f, -d)])
        ends = [(x0, -l, 0), (x0, -f, -d), (x0, f, -d), (x0, l, 0)]
    else:
        rect(-S, section, -S, S)
        rect(section, x0, 0, S)
        rect(x1, S, 0, S)
        rect(x0, x1, l, S)
        quads.append([(x0, 0, -d), (x1, 0, -d), (x1, f, -d), (x0, f, -d)])
        ends = [(x0, 0, -d), (x0, f, -d), (x0, l, 0), (x0, 0, 0)]
        cut = [[(section, 0, -3), (x0, 0, -3), (x0, 0, 0), (section, 0, 0)], [(x0, 0, -3), (x1, 0, -3), (x1, 0, -d), (x0, 0, -d)],
               [(x1, 0, -3), (S, 0, -3), (S, 0, 0), (x1, 0, 0)]]
    quads.append([(x0, f, -d), (x1, f, -d), (x1, l, 0), (x0, l, 0)])
    quads.append(ends)
    verts, faces = [], []
    for q in quads:
        faces.append(tuple(range(len(verts), len(verts) + len(q))))
        verts += q
    m = bpy.data.meshes.new("ground")
    m.from_pydata(verts, [], faces)
    m.materials.append(bpy.data.materials.get("ground") or vk.plain("ground", "77777A", 0.95))
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("ground", m))
    if section is not None:
        cm = bpy.data.meshes.new("cut")
        cv, cf = [], []
        for q in cut:
            cf.append(tuple(range(len(cv), len(cv) + 4)))
            cv += q
        cm.from_pydata(cv, [], cf)
        cm.materials.append(bpy.data.materials.get("cutface") or vk.plain("cutface", "4E4C4A", 0.98))
        bpy.context.scene.collection.objects.link(bpy.data.objects.new("cutface", cm))


def peg(at):
    m = bpy.data.meshes.new("peg")
    bm = bmesh.new()
    r = bmesh.ops.create_cube(bm, size=1.0)
    for v in r["verts"]:
        v.co = Vector((v.co.x * 0.06 + at[0], v.co.y * 0.06 + at[1], (v.co.z + 0.5) * 0.5))
    bm.to_mesh(m)
    bm.free()
    m.materials.append(bpy.data.materials.get("peg") or vk.plain("peg", "D6CEBC", 0.6))
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("peg", m))


def spoil_bank(x0, x1, y, width=2.6, height=0.55, seed=4):
    """A heap of spoil along the trench on the base side, uneven (noise), as the Plough's dumps leave it."""
    rng = random.Random(seed)
    m = bpy.data.meshes.new("spoil")
    nx, ny = 60, 12
    verts, faces = [], []
    for i in range(nx + 1):
        x = x0 + (x1 - x0) * i / nx
        lump = 0.75 + 0.25 * math.sin(x * 1.7) + 0.15 * rng.random()
        for j in range(ny + 1):
            t = j / ny
            yy = y - width / 2 + width * t
            z = height * lump * math.sin(math.pi * t) ** 0.8 * min(1.0, (i / 6) if i < 6 else ((nx - i) / 6) if i > nx - 6 else 1.0)
            verts.append((x, yy, max(z, 0.0) + 0.002))
    for i in range(nx):
        for j in range(ny):
            a = i * (ny + 1) + j
            faces.append((a, a + ny + 1, a + ny + 2, a + 1))
    m.from_pydata(verts, [], faces)
    m.materials.append(bpy.data.materials.get("spoil") or vk.plain("spoil", "5E5C59", 0.98))
    o = bpy.data.objects.new("spoil", m)
    bpy.context.scene.collection.objects.link(o)
    return o


def heap(at, r=1.3, h=0.8):
    m = bpy.data.meshes.new("heap")
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=r, radius2=0.15, depth=h)
    for v in bm.verts:
        v.co = Vector((v.co.x + at[0], v.co.y + at[1], v.co.z + h / 2))
    bm.to_mesh(m)
    bm.free()
    m.materials.append(bpy.data.materials.get("spoil") or vk.plain("spoil", "5E5C59", 0.98))
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("heap", m))


def clods(centre, n=14, spread=0.6, drop=1.6, seed=9):
    rng = random.Random(seed)
    mat = bpy.data.materials.get("spoil") or vk.plain("spoil", "5E5C59", 0.98)
    for k in range(n):
        m = bpy.data.meshes.new("clod")
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=rng.uniform(0.06, 0.16))
        for v in bm.verts:
            v.co *= rng.uniform(0.7, 1.2)
        bm.to_mesh(m)
        bm.free()
        m.materials.append(mat)
        o = bpy.data.objects.new("clod", m)
        o.location = Vector(centre) + Vector((rng.uniform(-spread, spread), rng.uniform(-spread, spread), -rng.uniform(0, drop)))
        bpy.context.scene.collection.objects.link(o)


def bug(at, scale=1.0):
    m = bpy.data.meshes.new("bug")
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=6, radius=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * 1.1 * scale, v.co.y * 0.7 * scale, (max(v.co.z, -0.1) * 0.55 + 0.05) * scale))
    bm.to_mesh(m)
    bm.free()
    m.materials.append(bpy.data.materials.get("bug") or vk.plain("bug", "3A2A2C", 0.5))
    o = bpy.data.objects.new("bug", m)
    o.location = at
    bpy.context.scene.collection.objects.link(o)


def tile(paths, cols, dst, gap=8):
    """One sheet from several renders (row by row), for the cycle."""
    ims = []
    for p_ in paths:
        im = bpy.data.images.load(p_, check_existing=False)
        w, h = im.size
        px = np.array(im.pixels[:], np.float32).reshape(h, w, 4)[::-1]
        if im.colorspace_settings.name != "sRGB":
            px[..., :3] = np.where(px[..., :3] <= 0.0031308, px[..., :3] * 12.92, 1.055 * np.power(np.clip(px[..., :3], 0, 1), 1 / 2.4) - 0.055)
        ims.append(px)
        bpy.data.images.remove(im)
    h, w = ims[0].shape[:2]
    rows = (len(ims) + cols - 1) // cols
    out = np.ones((rows * h + (rows + 1) * gap, cols * w + (cols + 1) * gap, 4), np.float32)
    for k, im in enumerate(ims):
        r_, c_ = divmod(k, cols)
        y0, x0 = gap + r_ * (h + gap), gap + c_ * (w + gap)
        out[y0:y0 + h, x0:x0 + w] = im
    vk.write_rgba(dst, np.clip(out * 255 + 0.5, 0, 255).astype(np.uint8))


def render(round_no):
    common.reset_scene()
    sc = vk.scene_setup(grey=True, samples=32 if round_no else 12)
    shots = vk.Shots(RENDERS, f"plough_r{round_no}_", round_no)
    place_plough(pose=STOWED)
    vk.stand_in_man((-3.6, -3.0, 0))
    c = Vector((1.0, 0, 1.4))
    shots.shoot(sc, vk.camera("front34", (13.0, -11.0, 6.0), c, 38), "front34", (1600, 1000))
    shots.shoot(sc, vk.camera("rear34", (-12.0, 9.5, 6.0), c, 38), "rear34", (1600, 1000))
    shots.shoot(sc, vk.camera("side", (1.6, -30, 1.7), (1.6, 0, 1.7), ortho=11.5), "side", (1600, 900))
    top = vk.camera("top", (1.6, 0, 30), (1.6, 0, 0), ortho=11.5)
    top.rotation_euler = (0, 0, 0)
    shots.shoot(sc, top, "top", (1600, 900))
    # the reach, in section: the arm at full reach, the scoop at the floor of a 1.7 m trench
    for o in list(bpy.data.objects):
        if o.type == "EMPTY" or o.type == "MESH" and o.name != "ground":
            bpy.data.objects.remove(o)
    ground_with_trench(5.0, 25.0, section=-20.0)
    place_plough(pose=solve_tip(8.6, -1.6, -25))
    vk.stand_in_man((-3.6, 0.3, 0))
    shots.shoot(sc, vk.camera("reach", (4.0, -30, 0.6), (4.0, 0, 0.6), ortho=16.0), "reach", (1600, 900))
    # the cycle: six poses over the trench end
    for o in list(bpy.data.objects):
        if o.type in ("EMPTY", "MESH") and o.name != "ground":
            bpy.data.objects.remove(o)
    ground_with_trench(5.0, 15.0)
    spoil_bank(0.8, 15.0, -5.0)
    frames = []
    for phase, *_ in CYCLE:
        root = place_plough(pose=pose_of(phase))
        frames.append(shots.shoot(sc, vk.camera("cycle_" + phase, (7.0, -18.0, 13.0), (2.6, -2.0, 0.6), 34), "cycle_" + phase, (800, 520)))
        for o in [o for o in bpy.data.objects if o.parent == root] + [root]:
            bpy.data.objects.remove(o)
    sheet = shots.path("cycle")
    tile(frames, 3, sheet)
    shots.made.append(sheet)
    # the dig scene: a half-dug 20 m trench, the bank on the base side, the scoop dumping, clods in the air
    place_plough(pose=pose_of("dump"))
    heap((-0.2, -5.3), 1.4, 0.75)
    clods((-0.2, -5.1, 2.2), 16, 0.5, 1.4)
    clods((5.4, 0.0, 0.3), 6, 0.4, 0.3, seed=3)
    for x in (17.5, 20.0, 22.5, 25.0):
        for y in (-0.86, 0.86):
            peg((x, y))
    for k in range(6):
        vk.stand_in_man((2.0 + 1.2 * k, -9.0 - 0.3 * (k % 2), 0), facing=1.2)
    for k, (x, y) in enumerate(((16, 14), (21, 17), (12, 18))):
        bug((x, y, 0), 1.2)
    shots.shoot(sc, vk.camera("dig_scene", (24.0, -18.0, 13.0), (7.0, -2.0, 0.5), 32), "dig_scene", (1800, 1100))
    # the game's camera: the Plough digging, an Ox and a squad for scale
    import build_truck as bt
    bt.import_ox((-6.0, -16.0, 0), yaw=0.4)
    bt.squad((6.0, -14.0))
    path = shots.shoot(sc, vk.rts_camera("rtscam", (2.0, -3.0, 0.8)), "rtscam", (1920, 1080))
    shots.zoom(path, "rtscam_zoom", (830, 400, 1090, 660), 5)
    # the wreck beside a whole one
    for o in list(bpy.data.objects):
        if o.type in ("EMPTY", "MESH") and o.name != "ground":
            bpy.data.objects.remove(o)
    flat_ground()
    place_plough((0, 7.0, 0), pose=STOWED)
    place_plough((0, -3.0, 0), wrecked=True)
    shots.shoot(sc, vk.camera("wreck", (15.0, -14.0, 7.5), (1.5, 1.0, 1.2), 36), "wreck", (1700, 1000))
    vk.owner_loop(RENDERS, "The Plough (remade)", "plough", "tools/blender/build_plough.py", round_no, [
        f"shape round on grey (Build 5 item 35; files plough_r{round_no}_*)",
        "- `front34`, `rear34`, `top`: stowed for driving (the stick tucked under the boom, the scoop just ahead of the front idler). `side`: orthographic, a 1.85 m man.",
        "- `reach`: in section, the arm at full reach with the scoop at the floor of a 1.7 m trench.",
        "- `cycle`: one sheet of six poses, left to right, top to bottom: reach, bite, scoop, lift, swing, dump. The scoop bites the trench end, lifts, swings 90 degrees to the base side and opens. One scoop about every 3 s.",
        "- `dig_scene`: a 20 m trench line half dug (pegs mark the rest), the spoil heaped as a bank at the back, toward base (our men stand on that side; bugs far off on the other), the scoop dumping, clods in the air.",
        "- `rtscam` and `rtscam_zoom`: the game's camera: the Plough dumping, an Ox and a squad.",
        "- `wreck`: the wreck model (burnt, links gone, the deck turned, the arm slumped onto the ground) beside a whole one. Its damage before death shows as scorch, drawn by the game (no damaged model).",
        "- Paint shown: Registry Issue: the boom on the scheme's panel (white), the stick black (the scheme's plates), the cab roof's plate the accent (orange), the blade and counterweight the coat.",
    ])
    print("rendered:", shots.made)


if __name__ == "__main__":
    args = common.script_args() or ["build"]
    if args[0] == "build":
        build()
    elif args[0] == "render":
        render(int(args[1]) if len(args) > 1 else 1)
    print("build_plough done:", args)
