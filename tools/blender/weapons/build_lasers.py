"""The laser small arms (v0.1.2, lasers W2; GAME_BIBLE 8.4 and 8.20: our own designs, never another game's files).

Run headless, one job at a time, through the cutoff:
    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/weapons/build_lasers.py [-- name ...]
    names: rifle gun marksman shortgun pistol fp (the rifle's first person) gun_fp marksman_fp shortgun_fp pistol_fp tube_fp flamer_fp (v0.1.5: the launcher's
    tube and the flamer's flamer in first person) cartridge (default all)

Writes assets/models/weapon_laser_<name>.glb with its sidecar weapon_laser_<name>.weapon.json (Scene/HeldWeapon.cs reads it:
points, ragdoll box, the bolt's weapon and colour), flat own sets for each part's look (gun iron, stock wood, bright steel,
the glow of the cartridge window and the sleeve's holes), and assets/models/spent_cartridge.glb (library materials: the
ground draws it through the mesh pass). STANDALONE: none of them is put into a soldier model here; the humans track binds
them to the Mixamo skeleton's Rifle bone (W5). The first-person rifle (weapon_laser_rifle_fp) is the rifle finer, for the
held view.

Frame: the soldier's Rifle joint (glTF local): metres, bore +Y, top +Z, right +X. Every weapon keeps today's points within
2 cm, so the clips made for today's guns fit (checked here and in V012BoltWindowTests): right grip (0, 0, -0.05), left hand
(0, 0.22, -0.012), stock end (0, -0.37, 0.02), the muzzle socket of its soldier model (rifle, marksman's and short gun
0.66, machine gun 0.81, pistol 0.41; all at z 0.018). The pistol's left hand sits on its body at y 0.20.

Shape language (GAME_BIBLE 8.4, 8.20): flat pressed-iron boxes with every bolt on show; the cooling sleeve full of round
holes round the emitter (each hole a disc of the glow look inside it); the fat square cartridge with the pressed cross and
a narrow window down its right side; wooden stocks; the machine gun the same box larger on two folding legs; the marksman's
a longer, thicker sleeve and a tube sight in a cloth sleeve; the short gun a short box with a fat flared emitter mouth; the
pistol the short square machine pistol with a short sleeve and a wire stock.
"""
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import common  # noqa: E402
import build_weapons_1944 as w44  # noqa: E402  (its Geo, masks, sizes and bounds; nothing of its weapons)

V = Vector
Geo = w44.Geo
deg = math.radians
BZ = 0.018                     # the bore's height in the Rifle frame
SIGHT_Z = 0.094                # v0.1.5 (fp): the first-person rifle's sight line (the rear ring's middle, the front post's tip), parallel to the bore
TODAY = {"grip_right": (0.0, 0.0, -0.05), "grip_left": (0.0, 0.22, -0.012), "stock_end": (0.0, -0.37, 0.02)}
MUZZLE = {"rifle": 0.66, "gun": 0.81, "marksman": 0.66, "shortgun": 0.66, "pistol": 0.41, "fp": 0.66}
COLOUR = {"rifle": "rifle", "gun": "gun", "marksman": "marksman", "shortgun": "shortgun", "pistol": "pistol", "fp": "rifle"}
for _k in ("gun", "marksman", "shortgun", "pistol"):  # v0.1.5 (fp): every laser's first-person variant, weapon_laser_<name>_fp
    MUZZLE[_k + "_fp"], COLOUR[_k + "_fp"] = MUZZLE[_k], COLOUR[_k]
LOOKS = {"gun": ((46, 47, 49), 0.55, 0.85), "wood": ((104, 70, 40), 0.7, 0.0), "steel": ((150, 152, 156), 0.35, 1.0),
         "glow": ((215, 230, 255), 0.3, 0.0), "cloth": ((92, 86, 70), 0.9, 0.0),
         "olive": ((74, 76, 58), 0.6, 0.0), "signal": ((170, 84, 34), 0.6, 0.0), "rubber": ((38, 36, 34), 0.85, 0.0)}  # v0.1.5 (fp): the launcher's warhead and band, the flamer's hose
# v0.1.5 (fp, round 12): the two weapons held in first person that are not lasers, finer, with their own sets (they had none: the launcher's tube wore five plain library
# paints, the flamer's flamer was part of his body sheet). Frames: the tube's is held_tube's (origin in its middle, +Y along it; build_fp shifts it as CrowdPart does), the
# flamer's is his Rifle joint's, the same numbers as his crowd flamer (humans/suit.py flamer, flamer_wood) so the clips and grips made for it still fit.
OTHER = {"tube_fp": ("weapon_tube_fp", 0.75, 0.0), "flamer_fp": ("weapon_flamer_fp", 0.82, 0.018)}  # (the flamer: his body.json muzzle) key: (model, muzzle along +Y, its height)


# ------------------------------------------------------------------------------------------------ parts

def sleeve(g, y0, y1, r, rows=4, holes=7, n=14):
    """The cooling sleeve: a tube from y0 to y1 at the bore, a lip at each end, and rows of round holes along it, each a
    disc of the glow look sunk a hair under the surface with an iron rim round it."""
    g.lathe([(r - 0.004, 0), (r, 0.004), (r, (y1 - y0) - 0.004), (r - 0.004, y1 - y0)], (0, y0, BZ), (0, 1, 0), "gun", n=n)
    g.ring_band((0, y0 + 0.006, BZ), (0, 1, 0), r - 0.001, r + 0.003, 0.012, "gun", n=n)
    g.ring_band((0, y1 - 0.006, BZ), (0, 1, 0), r - 0.001, r + 0.003, 0.012, "gun", n=n)
    hr = min(0.0065, r * 0.24); span = (y1 - y0) - 0.04
    for k in range(rows):
        a = deg(90 + (k - (rows - 1) / 2) * (150 / max(1, rows - 1)))  # over the top and both sides, not underneath
        out = V((math.cos(a), 0, math.sin(a)))
        for j in range(holes):
            y = y0 + 0.02 + span * (j + 0.5 * (k % 2)) / (holes - 0.5)
            if y > y1 - 0.02:
                continue
            c = V((0, y, BZ)) + out * (r + 0.0004)
            g.lathe([(0, 0), (hr, 0), (hr, 0.0008), (0, 0.0008)], c - out * 0.0012, out, "glow", n=8)


def emitter(g, y0, y1, r, flare=1.0, n=14):
    """The emitter head in front of the sleeve: a ribbed focusing ring, a short throat and the lens (the glow look) at the
    muzzle; flare widens the mouth (the short gun). n: segments round (v0.1.7: finer in first person)."""
    L = y1 - y0
    g.lathe([(0, 0), (r * 0.9, 0), (r * 0.9, L * 0.18), (r * 1.05, L * 0.22), (r * 1.05, L * 0.38), (r * 0.85, L * 0.42),
             (r * 0.85, L * 0.55), (r * 1.0 * flare, L * 0.92), (r * 1.0 * flare, L), (r * 0.7 * flare, L), (r * 0.6 * flare, L * 0.97)],
            (0, y0, BZ), (0, 1, 0), "gun", n=n)
    g.lathe([(0, 0), (r * 0.6 * flare, 0), (r * 0.6 * flare, 0.002), (0, 0.004)], (0, y0 + L * 0.97, BZ), (0, 1, 0), "glow", n=n)
    for k in range(3):  # the ribs that hold the focusing ring
        g.ring_band((0, y0 + L * (0.24 + 0.05 * k), BZ), (0, 1, 0), r * 1.0, r * 1.12, 0.004, "steel", n=n)


def cartridge(g, y0, y1, depth, half, tilt=12.0, window=True, cross=True, look="gun"):
    """The fat square cartridge under the box: tilted forward like the old magazine, a pressed cross on each flat side, a
    narrow window down its right side (the glow look; it dims as the charges run down)."""
    R = Matrix.Rotation(deg(tilt), 3, "X"); pivot = V((0, (y0 + y1) / 2, -0.03)); zb = -0.03 - depth
    g.box((-half, y0, zb), (half, y1, -0.030), look, rot=R, pivot=pivot)
    g.box((-half - 0.002, y0 - 0.002, zb - 0.006), (half + 0.002, y1 + 0.002, zb), "steel", rot=R, pivot=pivot)  # the base plate
    if cross:
        mid = (y0 + y1) / 2; h = (depth - 0.02) / 2
        for x in (-half - 0.0015, half + 0.0015):
            for t in (33, -33):
                g.box((x - 0.0015, mid - 0.004, zb + 0.012), (x + 0.0015, mid + 0.004, -0.042), look, rot=R @ Matrix.Rotation(deg(t), 3, "X"), pivot=V((0, mid, zb + 0.012 + h)))
    if window:
        g.box((half + 0.0012, y1 - 0.016, zb + 0.016), (half + 0.0028, y1 - 0.008, -0.040), "glow", rot=R, pivot=pivot)


def bolts_row(g, y0, y1, z, n, x=0.0285):
    """Every bolt on show: a row of round heads down each side of the box."""
    for i in range(n):
        y = y0 + (y1 - y0) * i / max(1, n - 1)
        for s in (-1, 1):
            g.cyl((s * x, y, z), (s * (x + 0.0025), y, z), 0.0032, "steel", n=6)


def rifle_box(g, front=0.205, back=-0.085, wide=0.027, top=0.050, bottom=-0.034):
    """The receiver: a flat pressed box, its top cover, the rail, the cocking stud and the trigger guard."""
    g.box((-wide, back, bottom), (wide, front, top), "gun")
    g.box((-wide + 0.008, back + 0.015, top), (wide - 0.008, front - 0.055, top + 0.016), "gun")
    g.box((-0.005, back + 0.02, top + 0.016), (0.005, front - 0.06, top + 0.022), "steel")
    g.box((wide, 0.03, 0.004), (wide + 0.006, 0.12, 0.038), "gun"); g.box((wide + 0.006, 0.10, 0.016), (wide + 0.025, 0.114, 0.030), "steel")
    g.pipe([(0, 0.060, bottom + 0.002), (0, 0.050, bottom - 0.028), (0, 0.002, bottom - 0.028), (0, -0.012, bottom + 0.004)], 0.004, "steel", n=6)
    g.box((-0.0025, 0.03, bottom - 0.022), (0.0025, 0.038, bottom), "steel")
    bolts_row(g, back + 0.02, front - 0.02, top - 0.012, 5, x=wide)
    bolts_row(g, back + 0.02, front - 0.02, bottom + 0.012, 5, x=wide)


def rifle_stock(g, butt=-0.375, drop=1.0, n=10):
    """The wooden stock and pistol grip of today's rifle (suit.py rifle_wood), the butt plate in steel. n: segments round (v0.1.7: finer in first person)."""
    g.loft_y([(butt, -0.090 * drop, 0.044, 0.021, 5), (butt + 0.025, -0.092 * drop, 0.045, 0.024, 5), (-0.18, -0.052, 0.036, 0.022, 5), (-0.085, -0.034, 0.040, 0.024, 5)], "wood", n=n)
    g.loft_z([(-0.028, -0.012, 0.018, 0.028, 4), (-0.075, -0.034, 0.017, 0.024, 4), (-0.120, -0.052, 0.018, 0.026, 4)], "wood", n=n)
    g.loft_y([(butt - 0.004, -0.092 * drop, 0.046, 0.022, 5), (butt + 0.004, -0.093 * drop, 0.047, 0.023, 5)], "steel", n=n)


def foregrip(g, y0=0.185, y1=0.36, n=10):
    """The wooden fore-end under the sleeve where the left hand lies (y 0.22)."""
    g.loft_y([(y0, -0.040, 0.004, 0.029, 5), (y0 + 0.17, -0.036, 0.000, 0.027, 5), (y1 + 0.015, -0.030, -0.004, 0.020, 5)], "wood", n=n)


def fine_box(g, front=0.205, back=-0.085, wide=0.027, top=0.050, bottom=-0.034, fore=None):
    """v0.1.7 (fp, round 14: "flat, matte and blocky"; GAME_BIBLE 8.30): what a pressed receiver shows a hand's length from the eye, in its own shape language (8.4, 8.20):
    a stiffening swage pressed along each side, the top cover's hinge pin and its latch, ribs pressed across the cover either side of the rail (they stop glare off the top
    and catch every highlight), the cartridge catch and the selector on the left (the side the eye sees), sling loops, a steel cap on the fore-end's nose. Every part
    is a separate pressed or turned piece set onto the box, so the bevels catch the light on each. fore: the fore-end's last section (y, z bottom, z top, half width), or None."""
    mid = (top + bottom) / 2 + 0.004; L0, L1 = back + 0.026, front - 0.030
    for x in (-1, 1):  # the swage: a long low rib pressed out of each side, between the bolt rows
        g.box((x * wide - 0.0011 if x < 0 else wide, L0, mid - 0.0045), (-wide if x < 0 else wide + 0.0011, L1, mid + 0.0045), "gun")
        g.box((x * wide - 0.0006 if x < 0 else wide, L0 + 0.004, mid + 0.0085), (-wide if x < 0 else wide + 0.0006, L1 - 0.004, mid + 0.0105), "gun")   # and a fine bead above it
    cw = wide - 0.008; c0, c1 = back + 0.015, front - 0.055   # the top cover (rifle_box): its hinge pin across the back, its latch at the front
    g.cyl((-cw - 0.002, c0 + 0.004, top + 0.006), (cw + 0.002, c0 + 0.004, top + 0.006), 0.0042, "steel", n=12)
    g.box((-0.009, c1 - 0.002, top + 0.004), (0.009, c1 + 0.008, top + 0.013), "steel")
    for k in range(9):  # the anti-glare ribs across the cover, either side of the rail
        y = c0 + 0.016 + (c1 - c0 - 0.03) * k / 8
        for x0, x1 in ((-cw + 0.002, -0.0065), (0.0065, cw - 0.002)):
            g.box((x0, y - 0.0011, top + 0.016), (x1, y + 0.0011, top + 0.0172), "gun")
    g.box((-wide - 0.0022, 0.040, bottom + 0.004), (-wide, 0.056, bottom + 0.014), "steel")   # the cartridge catch, a pressed button on the left over the cartridge's back
    g.cyl((-wide, -0.030, mid - 0.002), (-wide - 0.0025, -0.030, mid - 0.002), 0.0068, "steel", n=14)   # the selector's boss on the left over the grip
    g.box((-wide - 0.0040, -0.058, mid - 0.0055), (-wide - 0.0022, -0.030, mid + 0.0015), "steel", rot=Matrix.Rotation(deg(-20), 3, "X"), pivot=V((-wide - 0.003, -0.030, mid - 0.002)))  # its lever, back and down
    g.pipe([(-0.006, back + 0.004, bottom + 0.001), (-0.006, back - 0.006, bottom - 0.010), (0.006, back - 0.006, bottom - 0.010), (0.006, back + 0.004, bottom + 0.001)], 0.0018, "steel", n=6)  # rear sling loop
    if fore is not None:
        fy, zb, zt, hw = fore
        g.loft_y([(fy - 0.009, zb - 0.0015, zt + 0.001, hw + 0.0015, 5), (fy + 0.002, zb + 0.001, zt, hw + 0.0005, 5)], "steel", n=18)   # the fore-end's steel nose cap
        g.pipe([(-0.005, fy - 0.004, zb - 0.001), (-0.005, fy - 0.004, zb - 0.012), (0.005, fy - 0.004, zb - 0.012), (0.005, fy - 0.004, zb - 0.001)], 0.0018, "steel", n=6)  # front sling loop


def lead(g, a, b, c, r=0.0045):
    """The power lead from the cartridge's top into the base of the sleeve."""
    g.pipe([V(a), V(a).lerp(V(b), 0.5) + V((0.004, 0, -0.006)), V(b), V(c)], r, "steel", n=6)


def irons(g, rear_y, rear_base, front_y, front_base, sleeve_r, z=None, front_band=True):
    """v0.1.5 (fp): iron sights the eye can look through, on one line `z` (default SIGHT_Z) parallel to the bore: a pressed rear ring at `rear_y` on a base at height
    `rear_base`, between two ears; a front post at `front_y` on a band round the sleeve (radius `sleeve_r`) or a block at `front_base`, between two guard ears.
    Returns the two points HeldView lines up with the eye: the ring's middle and the post's tip."""
    z = SIGHT_Z if z is None else z
    g.box((-0.016, rear_y - 0.024, rear_base), (0.016, rear_y + 0.016, rear_base + 0.004), "gun")                     # the rear sight's base
    for x in (-1, 1):
        g.box((x * 0.0105, rear_y - 0.012, rear_base + 0.004), (x * 0.0155, rear_y + 0.012, z + 0.012), "gun")     # its ears
    g.box((-0.0055, rear_y - 0.003, rear_base + 0.004), (0.0055, rear_y + 0.003, z - 0.0080), "gun")                 # the ring's foot
    g.ring_band((0, rear_y, z), (0, 1, 0), 0.0034, 0.0085, 0.005, "gun", n=20)                                       # the ring: the eye looks through its hole
    if front_band:
        g.ring_band((0, front_y, BZ), (0, 1, 0), sleeve_r - 0.001, sleeve_r + 0.004, 0.020, "gun", n=22)              # the front sight's band round the sleeve
    top = BZ + sleeve_r + 0.003 if front_band else front_base
    g.box((-0.0055, front_y - 0.008, top - 0.004), (0.0055, front_y + 0.008, top + 0.006), "gun")                    # its block
    g.box((-0.0014, front_y - 0.003, top + 0.006), (0.0014, front_y + 0.003, z), "steel")                            # the post, its tip on the line
    for x in (-1, 1):
        g.box((x * 0.0075, front_y - 0.006, top + 0.002), (x * 0.0105, front_y + 0.006, z + 0.004), "gun")          # the post's guard ears
    return {"sight": [0.0, rear_y, z], "sight_front": [0.0, front_y, z]}


BEVEL = 0.0017  # v0.1.7 (fp, round 14: blocky): the round on every hard edge (was 0.9 mm: a hair at a hand's length, the faces met as sharp as cardboard)


def fine_finish(g, points):
    """v0.1.5 (fp): a first-person weapon, seen a hand's length from the eye: every hard edge rounded so it catches the light as made iron does, then triangles.
    v0.1.7: 1.7 mm in three steps (pressed iron's edges are rolled by the die and worn by hands); clamped where parts are thinner."""
    obj = g.finish("LOD0"); bev = obj.modifiers.new("edges", "BEVEL"); bev.width = BEVEL; bev.segments = 3; bev.limit_method = "ANGLE"; bev.angle_limit = deg(40); bev.use_clamp_overlap = True
    bev.harden_normals = True; tri = obj.modifiers.new("tris", "TRIANGULATE"); bpy.context.view_layer.objects.active = obj
    for m in (bev, tri): bpy.ops.object.modifier_apply(modifier=m.name)
    return obj, points


# ------------------------------------------------------------------------------------------------ the weapons

def build_rifle(fine=False):
    g = Geo(["gun", "wood", "steel", "glow"]); n = 22 if fine else 14; r = 18 if fine else 10
    rifle_box(g); rifle_stock(g, n=r); foregrip(g, n=r)
    if fine: fine_box(g, fore=(0.375, -0.030, -0.004, 0.020))
    sleeve(g, 0.205, 0.54, 0.027, rows=4 if not fine else 5, holes=7 if not fine else 9, n=n)
    emitter(g, 0.54, 0.66, 0.022, n=24 if fine else 14)
    cartridge(g, 0.062, 0.156, 0.150, 0.021)
    lead(g, (0.012, 0.150, -0.032), (0.016, 0.190, -0.018), (0.014, 0.215, 0.000))
    if not fine:
        g.box((-0.005, 0.50, 0.044), (0.005, 0.515, 0.076), "gun")       # front sight on the sleeve's lip
        g.box((-0.013, -0.02, 0.064), (0.013, 0.0, 0.080), "gun")        # rear sight
        return g.finish("LOD0"), {}
    # the held view sees it close: iron sights to look through, the window frame, screws on the cover, a sling loop
    points = irons(g, -0.012, 0.072, 0.508, 0, 0.027)
    g.box((0.0225, 0.07, -0.150), (0.0245, 0.15, -0.140), "steel", rot=Matrix.Rotation(deg(12), 3, "X"), pivot=V((0, 0.109, -0.105)))
    for y in (-0.06, 0.02, 0.10):
        g.cyl((0, y, 0.066), (0, y, 0.069), 0.003, "steel", n=6)
    g.pipe([(0.02, -0.25, -0.07), (0.03, -0.25, -0.085), (0.02, -0.25, -0.10)], 0.002, "steel", n=5)
    return fine_finish(g, points)


def build_gun(fine=False):
    g = Geo(["gun", "wood", "steel", "glow"])
    rifle_box(g, front=0.245, back=-0.16, wide=0.040, top=0.064, bottom=-0.042)
    if fine: fine_box(g, front=0.245, back=-0.16, wide=0.040, top=0.064, bottom=-0.042, fore=(0.36, -0.046, -0.004, 0.031))
    g.box((-0.034, -0.08, 0.064), (0.034, 0.17, 0.086), "gun"); g.box((-0.052, 0.03, 0.006), (0.052, 0.13, 0.052), "gun")
    g.loft_y([(-0.375, -0.080, 0.050, 0.022, 5), (-0.34, -0.082, 0.050, 0.026, 5), (-0.16, -0.036, 0.040, 0.026, 5)], "wood", n=10)
    g.loft_z([(-0.034, -0.012, 0.019, 0.028, 4), (-0.120, -0.052, 0.019, 0.027, 4)], "wood", n=10)
    g.loft_y([(0.19, -0.050, 0.000, 0.033, 5), (0.36, -0.046, -0.004, 0.031, 5)], "wood", n=10)   # fore-end, the left hand at 0.22
    sleeve(g, 0.245, 0.68, 0.036, rows=5, holes=9)
    emitter(g, 0.68, 0.81, 0.028)
    cartridge(g, 0.040, 0.170, 0.150, 0.030)
    g.pipe([(0.0, 0.155, 0.086), (0, 0.165, 0.128), (0, 0.245, 0.128), (0, 0.255, 0.086)], 0.009, "steel", n=6)  # carry handle
    g.ring_band((0, 0.60, BZ), (0, 1, 0), 0.036, 0.043, 0.03, "steel", n=14)
    for x in (-0.026, 0.026):  # the two folding legs, folded along the sleeve
        g.pipe([(x * 0.7, 0.60, -0.020), (x, 0.42, -0.050), (x * 1.2, 0.27, -0.052)], 0.0075, "steel", n=6)
        g.box((x * 1.2 - 0.008, 0.255, -0.062), (x * 1.2 + 0.008, 0.275, -0.046), "steel")
    lead(g, (0.02, 0.165, -0.032), (0.03, 0.215, -0.02), (0.026, 0.255, 0.005), r=0.006)
    if fine:  # over the carry handle
        return fine_finish(g, irons(g, -0.012, 0.086, 0.640, 0, 0.036, z=0.150))
    g.box((-0.005, 0.625, 0.054), (0.005, 0.645, 0.130), "gun"); g.box((-0.014, -0.02, 0.086), (0.014, 0.0, 0.112), "gun")
    return g.finish("LOD0"), {}


def build_marksman(fine=False):
    g = Geo(["gun", "wood", "steel", "glow", "cloth"]); r = 18 if fine else 10
    rifle_box(g); rifle_stock(g, n=r); foregrip(g, n=r)
    if fine: fine_box(g, fore=(0.375, -0.030, -0.004, 0.020))
    sleeve(g, 0.205, 0.56, 0.031, rows=5, holes=9, n=22 if fine else 14)
    emitter(g, 0.56, 0.66, 0.024, n=24 if fine else 14)
    cartridge(g, 0.062, 0.156, 0.110, 0.021)
    lead(g, (0.012, 0.150, -0.032), (0.018, 0.190, -0.016), (0.016, 0.215, 0.000))
    # The tube sight in its cloth sleeve, on two rings over the box.
    for y in (0.02, 0.15):
        g.box((-0.006, y - 0.006, 0.066), (0.006, y + 0.006, 0.084), "steel"); g.ring_band((0, y, 0.098), (0, 1, 0), 0.016, 0.020, 0.012, "steel", n=12)
    if fine:  # the eye looks down the tube: its glint is a ring round the far end, not a disc across it
        # v0.1.6 (fp, round 13): open at both ends. The lathe closes its ends, so down the sights the eye met a disc of cloth (round 13, m2_sights). Now the cloth
        # sleeve is a band round a steel tube with a bore the eye looks through, a steel eyecup at the back and a collar at the front.
        # Lengths along the bore (y): eyecup -0.070..-0.054, tube and sleeve -0.054..0.182, collar 0.182..0.194; they meet end to end, never overlapping faces.
        g.ring_band((0, 0.064, 0.098), (0, 1, 0), 0.0177, 0.019, 0.236, "cloth", n=20)
        g.ring_band((0, 0.064, 0.098), (0, 1, 0), 0.0125, 0.0175, 0.236, "steel", n=20)
        g.ring_band((0, -0.062, 0.098), (0, 1, 0), 0.0125, 0.0205, 0.016, "steel", n=20)
        g.ring_band((0, 0.188, 0.098), (0, 1, 0), 0.0125, 0.0200, 0.012, "steel", n=20)
        g.ring_band((0, 0.188, 0.098), (0, 1, 0), 0.0115, 0.0140, 0.004, "glow", n=20)
        return fine_finish(g, {"sight": [0.0, -0.066, 0.098], "sight_front": [0.0, 0.188, 0.098]})
    g.lathe([(0.014, 0), (0.019, 0.004), (0.019, 0.26), (0.014, 0.264)], (0, -0.07, 0.098), (0, 1, 0), "cloth", n=12)
    g.lathe([(0, 0), (0.012, 0), (0.012, 0.004), (0, 0.004)], (0, 0.193, 0.098), (0, 1, 0), "glow", n=12)  # the lens's glint
    return g.finish("LOD0"), {}


def build_shortgun(fine=False):
    g = Geo(["gun", "wood", "steel", "glow"])
    rifle_box(g, front=0.18, back=-0.10, wide=0.030); r = 18 if fine else 10
    rifle_stock(g, butt=-0.37, n=r)
    g.loft_y([(0.19, -0.040, 0.004, 0.031, 5), (0.33, -0.036, 0.000, 0.029, 5)], "wood", n=r)
    if fine: fine_box(g, front=0.18, back=-0.10, wide=0.030, fore=(0.33, -0.036, 0.000, 0.029))
    sleeve(g, 0.18, 0.40, 0.032, rows=4, holes=5, n=22 if fine else 14)
    emitter(g, 0.40, 0.66, 0.030, flare=1.9, n=24 if fine else 14)   # the fat flared mouth that throws the fan
    cartridge(g, 0.050, 0.150, 0.120, 0.025)
    lead(g, (0.014, 0.144, -0.032), (0.02, 0.170, -0.018), (0.018, 0.19, 0.000))
    for k in range(4):  # ribs along the flare, at the four corners
        a = deg(45 + 90 * k); x, z = math.cos(a) * 0.036, BZ + math.sin(a) * 0.036
        g.box((x - 0.003, 0.44, z - 0.003), (x + 0.003, 0.56, z + 0.003), "steel")
    if fine:
        return fine_finish(g, irons(g, -0.012, 0.072, 0.380, 0, 0.032))
    return g.finish("LOD0"), {}


def build_pistol(fine=False):
    g = Geo(["gun", "wood", "steel", "glow"])
    g.box((-0.026, -0.12, -0.032), (0.026, 0.205, 0.050), "gun"); g.box((-0.018, -0.09, 0.050), (0.018, 0.14, 0.062), "gun")
    bolts_row(g, -0.10, 0.185, 0.038, 4, x=0.026); bolts_row(g, -0.10, 0.185, -0.020, 4, x=0.026)
    g.loft_z([(-0.030, -0.012, 0.018, 0.028, 4), (-0.115, -0.048, 0.018, 0.026, 4)], "wood", n=10)
    sleeve(g, 0.205, 0.36, 0.022, rows=3, holes=4)
    emitter(g, 0.36, 0.41, 0.018)
    cartridge(g, 0.075, 0.125, 0.110, 0.018, tilt=0.0)
    g.box((-0.012, -0.30, -0.045), (0.012, -0.285, 0.045), "steel")   # the wire stock's butt
    g.pipe([(0, -0.12, 0.02), (0, -0.29, 0.02)], 0.008, "steel", n=6); g.pipe([(0, -0.12, -0.015), (0, -0.29, -0.03)], 0.008, "steel", n=6)
    if not fine: g.box((-0.005, 0.33, 0.040), (0.005, 0.345, 0.070), "gun")
    g.pipe([(0, 0.060, -0.030), (0, 0.050, -0.060), (0, 0.002, -0.060), (0, -0.012, -0.028)], 0.004, "steel", n=6)
    own = {"grip_left": [0.0, 0.20, -0.012], "stock_end": [0.0, -0.30, 0.0]}
    if fine:
        return fine_finish(g, {**own, **irons(g, -0.060, 0.062, 0.338, 0, 0.022, z=0.086)})
    return g.finish("LOD0"), own


def build_cartridge():
    """The spent cartridge: the fat square pack, its cross pressed in, the window dead and grey. Library materials (the
    ground draws it through the mesh pass): metal.casing and paint.window. Stands upright, centred on its middle."""
    common.reset_scene(); bm = bmesh.new(); mats = ["metal.casing", "paint.window"]
    w, d, h = 0.042, 0.050, 0.150
    def box(lo, hi, m, rot=None, pivot=None):
        lo, hi = V(lo), V(hi); c = [V((x, y, z)) for x in (lo.x, hi.x) for y in (lo.y, hi.y) for z in (lo.z, hi.z)]
        if rot is not None:
            p = V(pivot) if pivot is not None else (lo + hi) / 2; c = [p + rot @ (q - p) for q in c]
        v = [bm.verts.new(q) for q in c]
        for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
            bm.faces.new([v[i] for i in f]).material_index = mats.index(m)
    box((-w / 2, -d / 2, -h / 2), (w / 2, d / 2, h / 2), "metal.casing")
    box((-w / 2 - 0.002, -d / 2 - 0.002, -h / 2 - 0.006), (w / 2 + 0.002, d / 2 + 0.002, -h / 2), "metal.casing")
    for x in (-w / 2 - 0.0012, w / 2 + 0.0012):
        for t in (33, -33):
            box((x - 0.0012, -0.004, -h / 2 + 0.012), (x + 0.0012, 0.004, h / 2 - 0.012), "metal.casing", rot=Matrix.Rotation(deg(t), 3, "X"), pivot=V((x, 0, 0)))
    box((-0.006, d / 2, -h / 2 + 0.016), (0.006, d / 2 + 0.0015, h / 2 - 0.010), "paint.window")
    box((-0.010, -0.010, h / 2), (0.010, 0.010, h / 2 + 0.008), "metal.casing")   # the contact stud
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("LOD0"); bm.to_mesh(mesh); bm.free()
    mesh.materials.append(common.material("metal.casing", (0.20, 0.20, 0.21, 1), 0.5, 0.9)); mesh.materials.append(common.material("paint.window", (0.06, 0.065, 0.07, 1), 0.35, 0.0))
    for p in mesh.polygons:
        p.use_smooth = False
    uv = mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            co = mesh.vertices[mesh.loops[li].vertex_index].co; n = poly.normal
            uv.data[li].uv = (co.y * 6, co.z * 6) if abs(n.x) > 0.5 else (co.x * 6, co.z * 6) if abs(n.y) > 0.5 else (co.x * 6, co.y * 6)
    obj = bpy.data.objects.new("LOD0", mesh); bpy.context.scene.collection.objects.link(obj)
    col = mesh.color_attributes.new("Col", "FLOAT_COLOR", "POINT"); mesh.color_attributes.active_color = col
    for v in mesh.vertices:
        col.data[v.index].color = (0.0, 0.35, 1.0, 1.0)
    obj.matrix_world = w44.TO_BLENDER
    path = os.path.join(common.MODELS, "spent_cartridge.glb"); common.export_glb([obj], path, max_tris=600)
    print(f"[lasers] spent_cartridge: {common.triangle_count(obj)} tris"); return path


TUBE_SIGHT = (0.0, -0.16, 0.074)
TUBE_FRONT = 0.33  # v0.1.7 (fp): the front grip's place along the tube (its own frame)  # v0.1.6 (fp): the rear ring's middle; the frame's post tip is (0, 0.116, 0.074): the sight line, parallel to the bore


def build_tube(fine=True):
    """The launcher's tube, as held_tube (humans/build_held.py) but made to be seen at the eye: a 1.1 m tube in a dark coat with two steel clamp bands, the olive
    warhead in front, the orange band and an open venturi at the back, a frame sight, the wooden trigger grip (his right hand's) with its trigger in a guard, a rubber shoulder pad."""
    g = Geo(["gun", "olive", "signal", "steel", "wood", "rubber"]); n = 28; L = 1.1
    g.lathe([(0.0, 0.0), (0.036, 0.0), (0.036, 0.05), (0.057, 0.05), (0.057, 0.066), (0.046, 0.10), (0.045, 0.104), (0.045, L - 0.02), (0.044, L - 0.016), (0.0, L - 0.016)],
            (0, -L / 2 - 0.05, 0), (0, 1, 0), "gun", n=n)                                                     # the tube, its back opening into the venturi
    g.cyl((0, -L / 2 - 0.045, 0), (0, -L / 2 - 0.04, 0), 0.0362, "steel", n=n)                                # the venturi's throat, bare steel in the dark
    g.ring_band((0, -0.48, 0), (0, 1, 0), 0.0449, 0.0472, 0.07, "signal", n=n)                                 # the orange band: the back blast's end
    g.lathe([(0.0, 0.0), (0.044, 0.0), (0.047, 0.004), (0.066, 0.05), (0.068, 0.15), (0.060, 0.20), (0.032, 0.245), (0.012, 0.258), (0.0, 0.262)],
            (0, L / 2 - 0.02, 0), (0, 1, 0), "olive", n=n)                                                     # the warhead
    g.ring_band((0, L / 2 - 0.01, 0), (0, 1, 0), 0.0445, 0.0485, 0.016, "steel", n=n)                         # its seat
    for y in (-0.22, 0.20):                                                                                     # clamp bands: the shoulder's and the grip's, a bolt either side
        g.ring_band((0, y, 0), (0, 1, 0), 0.0448, 0.0488, 0.034, "steel", n=n)
        for x in (-1, 1): g.cyl((x * 0.0485, y, 0), (x * 0.0525, y, 0), 0.006, "steel", n=8)
    # The trigger grip, where his right hand holds it (fp_grip GRIPS tube, less the shift: top (0, 0.206, -0.058), bottom (0, 0.188, -0.123)), its foot leaning back; trigger and guard ahead of it.
    g.box((-0.010, 0.185, -0.125), (0.010, 0.215, -0.040), "wood", rot=Matrix.Rotation(deg(-15), 3, "X"), pivot=V((0, 0.2, -0.045)))
    g.pipe([(0, 0.222, -0.046), (0, 0.262, -0.068), (0, 0.256, -0.090), (0, 0.205, -0.094)], 0.0028, "steel", n=6)  # the trigger guard
    g.box((-0.003, 0.231, -0.080), (0.003, 0.239, -0.050), "steel", rot=Matrix.Rotation(deg(14), 3, "X"), pivot=V((0, 0.235, -0.050)))  # the trigger
    g.box((-0.022, -0.24, -0.062), (0.022, -0.06, -0.040), "rubber")                                           # the shoulder pad under the tube, on his shoulder (v0.1.6: where the
                                                                                                                # tube clips rest it, mixamo_clips.TUBE_REST -0.15)
    g.box((-0.013, 0.08, 0.043), (0.013, 0.16, 0.050), "steel")                                                # the sight's foot on the tube
    for x in (-1, 1): g.box((x * 0.0105, 0.11, 0.050), (x * 0.0135, 0.122, 0.096), "gun")                    # its frame: two posts
    g.box((-0.0135, 0.11, 0.092), (0.0135, 0.122, 0.096), "gun"); g.box((-0.0012, 0.112, 0.074), (0.0012, 0.120, 0.092), "steel")  # the bar and its post
    for y in (0.09, 0.15): g.cyl((0, y, 0.050), (0, y, 0.053), 0.003, "steel", n=6)
    # v0.1.7 (fp, round 14: his left hand lay flat and open under the bare tube; GAME_BIBLE 8.30): a wooden front grip on its own clamp band, a hand's width ahead of the
    # trigger grip, leaning back as that one does; his left hand closes round it (fp_grip GRIPS tube "front": these numbers less the 0.10 the tube sits back on the joint).
    g.ring_band((0, TUBE_FRONT, 0), (0, 1, 0), 0.0448, 0.0488, 0.030, "steel", n=n)
    for x in (-1, 1): g.cyl((x * 0.0485, TUBE_FRONT, 0), (x * 0.0525, TUBE_FRONT, 0), 0.006, "steel", n=8)
    g.box((-0.011, TUBE_FRONT - 0.017, -0.058), (0.011, TUBE_FRONT + 0.017, -0.044), "steel")                     # the band's foot
    g.loft_z([(-0.054, TUBE_FRONT, 0.0145, 0.0185, 4), (-0.095, TUBE_FRONT - 0.010, 0.0140, 0.0180, 4), (-0.134, TUBE_FRONT - 0.020, 0.0150, 0.0190, 4)], "wood", n=18)
    g.loft_z([(-0.134, TUBE_FRONT - 0.020, 0.0155, 0.0195, 4), (-0.140, TUBE_FRONT - 0.021, 0.0155, 0.0195, 4)], "steel", n=18)  # its steel heel
    # v0.1.6 (fp; GAME_BIBLE 8.26): the rear sight ring a hand's width behind the frame, its middle on the post's tip's line (TUBE_SIGHT), on a stem from its own foot
    g.box((-0.010, -0.178, 0.043), (0.010, -0.142, 0.050), "steel")
    g.box((-0.0022, -0.1615, 0.050), (0.0022, -0.1585, 0.0655), "gun")
    g.ring_band((0, -0.16, TUBE_SIGHT[2]), (0, 1, 0), 0.0045, 0.0095, 0.003, "gun", n=16)
    return fine_finish(g, {})


def build_flamer(fine=True):
    """The flamer's flamer as the eye sees it: his crowd flamer's shapes and numbers (humans/suit.py), rounder and with its parts told apart (iron in a dark coat, bright
    steel igniter line and nozzle, wooden grip and fore-end, the rubber hose to his bottle)."""
    g = Geo(["gun", "steel", "wood", "rubber"]); n = 24
    g.box((-0.026, -0.10, -0.030), (0.026, 0.16, 0.046), "gun"); g.box((-0.018, -0.06, 0.046), (0.018, 0.10, 0.062), "gun")      # the valve body and its top
    g.lathe([(0, 0), (0.020, 0), (0.020, 0.18), (0.015, 0.19), (0.015, 0.48), (0, 0.48)], (0, 0.155, 0.012), (0, 1, 0), "gun", n=n)  # the barrel
    g.lathe([(0.0, 0.0), (0.0155, 0.0), (0.0155, 0.16), (0.024, 0.18), (0.028, 0.20), (0.020, 0.20), (0.0, 0.19)], (0, 0.615, 0.012), (0, 1, 0), "steel", n=n)  # the nozzle on its end
    g.pipe([(0.0, 0.20, -0.022), (0.0, 0.50, -0.030), (0, 0.80, -0.030), (0, 0.835, -0.012)], 0.006, "steel", n=8)            # the igniter line
    g.pipe([(0, -0.09, -0.02), (-0.05, -0.18, -0.16), (-0.06, -0.26, -0.30)], 0.014, "rubber", n=10)                           # the hose to the bottle
    for y in (-0.03, 0.03, 0.09): g.cyl((0.026, y, 0.03), (0.029, y, 0.03), 0.004, "steel", n=6)                               # bolts down the valve body
    for y in (0.17, 0.33, 0.52): g.ring_band((0, y, 0.012), (0, 1, 0), 0.0195 if y < 0.3 else 0.0148, 0.0225 if y < 0.3 else 0.0178, 0.012, "steel", n=n)  # barrel bands
    g.loft_z([(-0.028, -0.012, 0.018, 0.028, 4), (-0.115, -0.048, 0.018, 0.026, 4)], "wood", n=12)                            # the grip
    g.loft_y([(0.17, -0.034, 0.0, 0.026, 5), (0.29, -0.034, 0.0, 0.026, 5)], "wood", n=12)                                    # the fore-end
    g.pipe([(0, 0.012, -0.03), (0, 0.045, -0.06), (0, 0.035, -0.085), (0, 0.0, -0.085)], 0.003, "steel", n=6)                 # the trigger guard
    return fine_finish(g, {})


def fp_sizes(sizes):
    """v0.1.7 (fp, round 14: the rifle read soft and flat at 1362 px a metre, about one texel to two screen pixels at the hip): every first-person set at twice its size, at
    most 2048 (the bugs' sheets are 2048 already); the glow set stays (it is lit, not looked at)."""
    return {s: n if s == "glow" else min(2048, n * 2) for s, n in sizes.items()}


def build_other(key):
    """weapon_tube_fp, weapon_flamer_fp: own sets (flat, for bake_fp_looks.py) and a sidecar with the muzzle; no laser's points to keep."""
    model, muzzle, mz = OTHER[key]; common.reset_scene(); obj, _ = {"tube_fp": build_tube, "flamer_fp": build_flamer}[key]()
    w44.masks(obj, V((0, 0, 1))); sizes = fp_sizes(w44.choose_sizes(obj, model)); common.unwrap_own([obj], margin_px=8, size=max(sizes.values()))
    for st, size in sizes.items():
        alb, rough, metal = LOOKS[st]; common.write_flat_set(model, st, size, alb, rough, metal, overwrite=True)
    lo, hi = w44.bounds(obj); tris = common.triangle_count(obj); obj.matrix_world = w44.TO_BLENDER
    common.export_glb([obj], os.path.join(common.MODELS, model + ".glb"), max_tris=60000)
    points = {"muzzle": [0.0, muzzle, mz], "muzzle_dir": [0.0, 1.0, 0.0]}
    if key == "tube_fp": points.update(sight=list(TUBE_SIGHT), sight_front=[0.0, 0.116, TUBE_SIGHT[2]])  # v0.1.6 (fp): the rear ring and the frame's post, which HeldView lines up with the eye
    data = {"id": key, "model": model + ".glb", "kind": key[:-3], "attach": "Rifle", "points": points,
            "ragdoll_box": {"centre": w44.r5((lo + hi) / 2), "half_extents": w44.r5((hi - lo) / 2), "note": "box in the model frame (before the hold offset)"},
            "dimensions": {"length_m": round(float(max(hi - lo)), 4), "bounds_min": w44.r5(lo), "bounds_max": w44.r5(hi)}, "triangles": tris,
            "own_sets": {st: {"size": sizes[st]} for st in sorted(sizes)}, "for": "the first-person view only (tools/blender/humans/build_fp.py); the crowd keeps its own"}
    common.write_json(model + ".weapon.json", data); print(f"[lasers] {model}: {tris} tris, sets {sizes}, length {data['dimensions']['length_m']} m")
    return data


BUILDS = {"rifle": build_rifle, "gun": build_gun, "marksman": build_marksman, "shortgun": build_shortgun, "pistol": build_pistol, "fp": lambda: build_rifle(fine=True),
          "gun_fp": lambda: build_gun(fine=True), "marksman_fp": lambda: build_marksman(fine=True), "shortgun_fp": lambda: build_shortgun(fine=True), "pistol_fp": lambda: build_pistol(fine=True)}


def build(key):
    model = "weapon_laser_" + ("rifle_fp" if key == "fp" else key)
    common.reset_scene()
    obj, own_points = BUILDS[key]()
    w44.masks(obj, V((0, 0, 1)))
    sizes = w44.choose_sizes(obj, model)
    if key.endswith("fp"): sizes = fp_sizes(sizes)
    common.unwrap_own([obj], margin_px=8, size=max(sizes.values()))
    for s, size in sizes.items():
        alb, rough, metal = LOOKS[s]
        common.write_flat_set(model, s, size, alb, rough, metal, overwrite=True)
    dens = common.texel_density([obj], model)
    lo, hi = w44.bounds(obj); tris = common.triangle_count(obj)
    points = {"muzzle": [0.0, MUZZLE[key], BZ], "muzzle_dir": [0.0, 1.0, 0.0], **{k: list(v) for k, v in TODAY.items()}, **own_points,
              "eject": [0.03, 0.11, -0.10], "eject_dir": [0.6, 0.0, -0.8], "window": [0.024, 0.13, -0.10]}
    # Today's points, within 2 cm (the clips were made for them).
    want = {**{k: list(v) for k, v in TODAY.items()}, **({"grip_left": [0.0, 0.22, -0.012], "stock_end": [0.0, -0.30, 0.0]} if key.startswith("pistol") else {})}
    for k, v in want.items():
        if (V(points[k]) - V(v)).length > 0.02:
            raise ValueError(f"{model}: {k} at {points[k]} is more than 2 cm from today's {v}")
    if hi.y < MUZZLE[key] - 0.02 or hi.y > MUZZLE[key] + 0.02:
        raise ValueError(f"{model}: the muzzle end is at y {hi.y:.3f}, the socket at {MUZZLE[key]}")
    obj.matrix_world = w44.TO_BLENDER
    path = os.path.join(common.MODELS, model + ".glb")
    common.export_glb([obj], path, max_tris=60000 if key.endswith("fp") else 6000)  # a first-person weapon is only ever one, at the eye
    centre, half = (lo + hi) / 2, (hi - lo) / 2
    data = {
        "id": "laser_" + key, "model": model + ".glb", "kind": "laser", "frame": w44.FRAMES["rifle"], "attach": "Rifle",
        "hold_offset": {"translation": [0.0, 0.0, 0.0], "rotation_xyz_deg": [0.0, 0.0, 0.0]},
        "points": {k: w44.r5(v) for k, v in points.items()},
        "ragdoll_box": {"centre": w44.r5(centre), "half_extents": w44.r5(half), "note": "box in the model frame (before the hold offset)"},
        "dimensions": {"length_m": round(float(max(hi - lo)), 4), "bounds_min": w44.r5(lo), "bounds_max": w44.r5(hi)},
        "triangles": tris,
        "own_sets": {s: {"size": sizes[s], "px_per_m": round(dens.get(s) or 0)} for s in sorted(sizes)},
        "bolt": {"weapon": COLOUR[key], "note": "the bolt's colour is planet.json look.bolts.byWeapon of this weapon"},
        "looks": {"gun": "pressed iron", "wood": "the stock", "steel": "bolts, plates, the lead", "glow": "the cartridge window and the sleeve's holes, lit in the bolt's colour", "cloth": "the sight's sleeve"},
        "for": "the humans track (W5) binds it to the Mixamo skeleton's Rifle bone; standalone until then",
    }
    common.write_json(model + ".weapon.json", data)
    print(f"[lasers] {model}: {tris} tris, sets {sizes}, length {data['dimensions']['length_m']} m, muzzle end {hi.y:.3f}")
    return data


def main():
    args = common.script_args()
    keys = [a for a in args if a in BUILDS or a in OTHER or a == "cartridge"] or list(BUILDS) + list(OTHER) + ["cartridge"]
    for k in keys:
        build_cartridge() if k == "cartridge" else build_other(k) if k in OTHER else build(k)


if __name__ == "__main__":
    main()
