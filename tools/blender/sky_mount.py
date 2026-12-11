"""v0.3.4 (track v034-sky, B03; GAME_BIBLE 8.48 "the sky mount"): the turning twin- or triple-barrelled 30 mm mount under its hood of seven iron slats, made once
for the Sky gun (two barrels, its legs rolling on the pit's rail) and the Thatch (three barrels, on its turret ring; v034-thatch imports this module).

    import sky_mount as sm
    hood, guns, joints = sm.make_mount(barrels=2, d=0, on="pit")    # two place kits (kit.py) and the joints {"mountAt", "barrelsAt"}
    sm.hood(k, barrels, on), sm.guns(k, barrels)                     # draw into a kit you have (a building's, a ruin's)
    sm.to_bpy(kit, name)                                             # a kit as a Blender mesh object, one material slot per layer (the Thatch's pipeline)

Space (kit.py): metres, X to the mount's left, Y up, Z ahead (the barrels point +Z at no elevation). The hood's origin is its foot on the ground (or the ring) at the
middle; it turns about Y. The guns' origin is the trunnions (PIVOT above the hood's origin, war.json skyGun.mount.muzzleUp); they rise about -X (the place pass turns
the one moving part by its phase: the pitch). Barrel tips LENGTH ahead of the trunnions (mount.muzzleOut), GAP apart (mount.gap). The layer's wheels are on the -X side,
the loader's clips on +X (war.json skyGun.posts). The middle slat stops short of the front: the slot the barrels rise through, so they reach 85 degrees clear of the hood.
Grey iron and plate, one orange plate on the hood's back edge, no brown plate, no shovels, nothing taken from any other game. Nothing here holds game rules."""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "humans"))
import kit  # noqa: E402
from kit import Kit, SPIN  # noqa: E402

RAIL = 1.55                    # the pit's rail the hood's legs roll on (m from the middle)
HOOD_R = 1.1                   # the hood's arch radius (its half width)
HOOD_Y = 1.25                  # the arch's springing line above the foot
HOOD_Z0, HOOD_Z1 = -1.45, 0.95 # the hood's back and front edges
PIVOT = (0.0, 1.6, 0.0)        # the trunnions above the foot (barrelsAt)
LENGTH = 2.4                   # the barrel tips ahead of the trunnions
GAP = 0.36                     # between two barrels side by side
SLATS = 7


def lv(k, *v):
    """Pick by level: near, middle, far."""
    return v[min(k.d, len(v) - 1)]


def arc_pt(a, r=HOOD_R, y0=HOOD_Y):
    """A point of the hood's arch: a 0 at its left foot (+X), pi at its right."""
    return (r * math.cos(a), y0 + r * math.sin(a))


def wheel(k, c, r, axis=(1, 0, 0), layer="iron"):
    """A hand wheel: a flat rim and its spokes (near level), a disc further off."""
    if k.d == 2: return
    ax = kit.V(axis).normalized(); c = kit.V(c)
    k.lathe([(r * .8, 0), (r, 0), (r, .035), (r * .8, .035), (r * .8, 0)], c, ax, layer, 14)
    if k.d == 0:
        u = (kit.V((0, 1, 0)) if abs(ax.y) < .9 else kit.V((1, 0, 0))).cross(ax).normalized(); w = ax.cross(u)
        for i in range(3):
            a = i * math.pi / 3; d = u * math.cos(a) + w * math.sin(a); k.bar(c + ax * .017 - d * r * .8, c + ax * .017 + d * r * .8, .02, .02, layer)


def hood(k, barrels=2, on="pit", bent=None):
    """The turning part above the foot: the pedestal (on a pit) or the turret ring (a vehicle), the trunnion cheeks, the layer's two hand wheels, the hood of seven
    slats on two arches and its sills, its legs to the rail (pit) or posts to the ring, one orange plate on its back edge, the loader's clip rack.
    bent: a random.Random for a ruin's hood (slats knocked loose and bent, the arches twisted)."""
    far = k.d == 2; cy = PIVOT[1]; z0, z1 = HOOD_Z0, HOOD_Z1; j = (lambda s: bent.uniform(-s, s)) if bent else (lambda s: 0.0)
    if on == "pit": k.cyl((0, 0, 0), (0, .62, 0), .42, "iron", lv(k, 14, 10, 6), bevel=.03)
    else: k.cyl((0, 0, 0), (0, .25, 0), 1.25, "iron", lv(k, 24, 16, 8), bevel=.03)
    span = (barrels - 1) * GAP; cheek = span / 2 + .32
    for s in (-1, 1): k.box((s * cheek, (.6 + cy + .16) / 2, 0), (.08, cy + .16 - .6, .64), "plate", .02)
    if not far:
        k.cyl((-cheek - .06, cy, 0), (cheek + .06, cy, 0), .085, "iron", 10)
        wheel(k, (-cheek - .1, 1.05, -.18), .17); wheel(k, (-cheek - .1, 1.35, -.32), .13)
        k.box((cheek + .3, 1.0, -.5), (.32, .5, .5), "timber", .02)
        for i in range(lv(k, 4, 2, 0)): k.box((cheek + .22 + (i % 2) * .16, 1.31, -.62 + (i // 2) * .24), (.08, .12, .2), "brass", 0)
    n = lv(k, 8, 5, 3)
    for z, tw in ((z0, j(6)), (z1, j(6))):
        for i in range(n):
            a0, a1 = math.pi * i / n, math.pi * (i + 1) / n; (x0, y0), (x1, y1) = arc_pt(a0), arc_pt(a1)
            k.bar((x0, y0, z + tw * x0 * .02), (x1, y1, z + tw * x1 * .02), .07, .09, "iron", up=(0, 0, 1))
    for s in (-1, 1): k.bar((s * HOOD_R, HOOD_Y, z0 - .05), (s * HOOD_R, HOOD_Y, z1 + .05), .1, .1, "iron")
    if on == "pit":
        for s in (-1, 1):
            for z in (z0 + .3, z1 - .2):
                d = math.hypot(s * HOOD_R, z); fx, fz = s * HOOD_R / d * RAIL, z / d * RAIL
                k.bar((s * HOOD_R, HOOD_Y, z), (fx, .12, fz), .1, .1, "iron")
                if not far: k.bar((0, .1, 0), (fx, .1, fz), .08, .08, "iron")
                if not far: k.cyl((fx - fz / RAIL * .07, .1, fz + fx / RAIL * .07), (fx + fz / RAIL * .07, .1, fz - fx / RAIL * .07), .1, "iron", 8)
    else:
        for s in (-1, 1):
            for z in (z0 + .3, z1 - .2): k.bar((s * HOOD_R, HOOD_Y, z), (s * min(HOOD_R, 1.1), .25, z * .8), .09, .09, "iron")
    slot = {3} if barrels <= 2 else {2, 3, 4}; seg = math.pi / SLATS; gap = math.radians(2.2); m = lv(k, 3, 2, 1)
    for i in range(SLATS):
        a0, a1 = i * seg + gap / 2, (i + 1) * seg - gap / 2; parts = [(z0, z1)]
        if i in slot: parts = [(z0, -.45)]                      # the slot the barrels rise through
        elif i == 1 and not far: parts = [(z0, .05), (.45, z1)]   # the spotter's slot, low on the left, ahead of his place
        for za, zb in parts:
            lift, turn = (j(.25), j(25)) if bent else (0, 0)
            for q in range(m):
                b0 = a0 + (a1 - a0) * q / m; b1 = a0 + (a1 - a0) * (q + 1) / m; (x0, y0), (x1, y1) = arc_pt(b0, HOOD_R + .06), arc_pt(b1, HOOD_R + .06); zc = (za + zb) / 2
                k.bar((x0, y0 + lift, zc + turn * .01 * x0), (x1, y1 + lift, zc + turn * .01 * x1), .035, zb - za, "plate", up=(0, 0, 1))
    k.box((0, HOOD_Y + HOOD_R + .1, z0 + .2), (.42, .04, .3), "orange", 0)  # one orange plate, the hood's back edge
    if k.d == 0:
        for z in (z0, z1): k.rivets([kit.V((arc_pt(a)[0] * 1.03, arc_pt(a)[1] * 1.0 + .03, z)) for a in (.6, 1.2, 1.9, 2.5)], (0, 1, 0))


def guns(k, barrels=2, moving=True):
    """The guns above the trunnions: a cradle across them, each gun's receiver, feed tray with a clip in it, recoil sleeve, barrel and muzzle brake, the layer's ring
    sight on the -X side. moving: one turning part about -X (the place pass pitches it); a ruin's lie still."""
    if moving: k.moving(SPIN, (0, 0, 0), (-1, 0, 0), 1.0)
    far = k.d == 2; span = (barrels - 1) * GAP
    k.box((0, 0, -.05), (span + .34, .16, .3), "iron", .02)
    for b in range(barrels):
        x = -span / 2 + b * GAP
        k.box((x, 0, -.2), (.17, .22, .8), "steel", .02)
        if not far: k.box((x, .17, -.25), (.12, .1, .5), "iron", .01); k.box((x, .25, -.25), (.07, .06, .42), "brass", 0)
        k.cyl((x, 0, .2), (x, 0, .7), .075, "iron", lv(k, 10, 8, 5))
        k.cyl((x, 0, .7), (x, 0, LENGTH - .15), .043, "steel", lv(k, 8, 6, 4))
        k.cyl((x, 0, LENGTH - .15), (x, 0, LENGTH), .066, "iron", lv(k, 8, 6, 4))
    if not far:
        sx = -span / 2 - .26; k.bar((sx, .06, .1), (sx, .34, .1), .03, .03, "iron"); k.lathe([(.08, 0), (.1, 0), (.1, .012), (.08, .012), (.08, 0)], (sx, .42, .1), (0, 0, 1), "iron", 12)
    if moving: k.still()


def make_mount(barrels=2, d=0, on="pit"):
    """Two kits at level d (0 near, 1 middle, 2 far): the hood (turning about Y at its foot) and the guns (rising about -X at the trunnions), and their joints."""
    h = Kit(d); hood(h, barrels, on); g = Kit(d); guns(g, barrels)
    return h, g, {"mountAt": [0.0, 0.0, 0.0], "barrelsAt": [PIVOT[0], PIVOT[1], PIVOT[2]]}


def to_bpy(k, name, materials=None):
    """A kit's faces as a Blender mesh object in the vehicles' Blender space (vehicle_kit.py: X ahead, Y left, Z up): the kit's Z ahead, X left, Y up become X, Y, Z
    (a turn of the axes: the faces keep their winding). One material slot per layer, named after it (materials: {layer: bpy material} to use instead)."""
    import bpy
    verts, faces, mats, slots = [], [], [], {}
    for pts, layer, *_ in k.faces:
        name_ = kit.NAMES[layer] if isinstance(layer, int) else layer
        if name_ not in slots: slots[name_] = len(slots)
        base = len(verts); verts += [(p.z, p.x, p.y) for p in pts]; faces.append(tuple(range(base, base + len(pts)))); mats.append(slots[name_])
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.update(calc_edges=True)
    for nm in slots:
        m = (materials or {}).get(nm) or bpy.data.materials.get(nm) or bpy.data.materials.new(nm); me.materials.append(m)
    for p, mi in zip(me.polygons, mats): p.material_index = mi
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob); return ob
