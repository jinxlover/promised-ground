"""The look test's troop carrier (task 5): an invented wheeled 8x8 armoured carrier, built here from primitives.

Run: blender -b --factory-startup --python tools/blender/build_carrier.py
Writes assets/models/carrier.glb, assets/models/carrier.vehicle.json and E:\\WinterLine-data\\blender\\carrier.blend.

Based on a real 8x8 infantry carrier of the Stryker / LAV III family for logical sense (user rule 2026-11-30: real
counterparts, minute details changed): about 6.8 x 2.7 m, roof about 2 m with a remote gun mount on top, 12.00 R20
size tyres (r 0.56 m), four axles with a wider middle gap, front two axles steering, driver front left, engine front
right with its grille and side exhaust, troops in the rear on benches facing in, two roof troop hatches, a rear ramp.
Our own: hull lines, stowage, lights, hatch and vision-block shapes, the spare wheel and tarp on the roof, markings.
A boat-shaped hull on eight big wheels (four axles, front two steering): sloped lower and upper sides, a long flat roof over the troop compartment, a
short sloped glacis, a rear ramp (hinged at the bottom, with a door in it), two roof hatches over the troops, driver's
and commander's hatches, a small remote gun mount, stowage boxes, grab rails, lights, tow hooks, the exhaust on the
right, the faction's cream wedge marks and the red-orange recognition diamond on the roof.

Model space as build_tank.py (Blender Z up, front +X, left +Y; origin on the ground under the hull centre).
Nodes under LOD0: Hull -> Turret -> Gun; Ramp (pivot on its hinge), Hatch_1 / Hatch_2 (pivots on their hinges);
Wheel_L1..4 / Wheel_R1..4 (front to rear, pivots on the axles); empty markers Seat_1..8 (troop benches, facing
in), Seat_Driver, Seat_Commander, Seat_Gunner, and Exit_Rear / Exit_Hatch_1 / Exit_Hatch_2 (where soldiers leave)
for stage 3's mount and dismount. Collision boxes, wheel radii and contacts go into the sidecar json.
"""
import math
import os
import random
import sys

import bmesh  # noqa: F401
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(__file__))
import common  # noqa: E402
from common import MeshBuilder, box  # noqa: E402
import build_tank as bt  # noqa: E402  (shared helpers: loft, cyl, lathe, place, part, wedge, colours, sidecar)

WHEEL_R = 0.56
WHEEL_W = 0.38
TRACK = 2.24                 # wheel centre to wheel centre across
AXLES = [2.05, 0.82, -0.82, -2.05]   # front to rear: 1.23 / 1.64 / 1.23 m (wider middle gap, as on real 8x8 carriers);
                                     # 0.11 m between neighbouring tyres; the rear tyre ends 0.75 m ahead of the ramp hinge
ROOF_Z = 2.0
TURRET_PIVOT = Vector((0.75, 0.0, ROOF_Z))
GUN_PIVOT_LOCAL = Vector((0.12, 0.0, 0.36))
RAMP_HINGE = Vector((-3.36, 0.0, 0.66))
HATCHES = {"Hatch_1": Vector((-1.25, 0.62, ROOF_Z)), "Hatch_2": Vector((-1.25, -0.62, ROOF_Z))}


def hull_sections():
    """(x, bottom z, side break z, roof z, bottom half width, break half width, roof half width), rear to front."""
    rows = [
        (-3.36, 0.66, 1.34, 1.92, 0.78, 1.30, 1.06),
        (-3.24, 0.62, 1.35, ROOF_Z, 0.78, 1.36, 1.12),
        (1.55, 0.62, 1.35, ROOF_Z, 0.78, 1.36, 1.12),
        (2.55, 0.66, 1.33, 1.70, 0.78, 1.33, 1.05),
        (3.25, 0.84, 1.26, 1.36, 0.70, 1.20, 0.98),
        (3.42, 1.0, 1.2, 1.24, 0.62, 1.10, 0.92),
    ]
    out = []
    for x, zb, zm, zt, wb, wm, wt in rows:
        zm = min(zm, zt - 0.03)
        sec = [(-wb, zb), (wb, zb), (wm, zm), (wt, zt), (-wt, zt), (-wm, zm)]
        out.append([Vector((x, y, z)) for y, z in sec])
    return out


def mats():
    m = bt.mats()
    return m


def build_hull(m):
    b = MeshBuilder()
    bt.loft(b, hull_sections(), m["paint"])
    rng = random.Random(11)
    # Mud flaps behind the rear wheels.
    for side in (1, -1):
        box(b, (AXLES[-1] - WHEEL_R - 0.1, side * 1.25, 0.72), (0.03, 0.34, 0.4), m["rubber"])  # mud flap behind the rear wheels
    # Stowage boxes on the upper sides between the wheels, a jerry can rack at the rear, grab rails on the roof edge.
    for side in (1, -1):
        for x0, x1 in ((-2.95, -1.75), (-0.4, 0.35)):
            c = Vector(((x0 + x1) / 2, side * 1.36, 1.5))
            box(b, (0, 0, 0), (x1 - x0, 0.2, 0.3), m["paint"], matrix=bt.place(c.x, c.y, c.z, roll=-side * 0.32), bevel=0.02)
            box(b, (0, side * 0.105, 0.0), (x1 - x0 - 0.1, 0.01, 0.03), m["steel"], matrix=bt.place(c.x, c.y, c.z, roll=-side * 0.32))
        pts = [Vector((x, side * 1.08, ROOF_Z + 0.07)) for x in (-3.1, -2.2, -1.3, -0.4)]
        common.tube(b, pts, [0.016] * len(pts), m["steel"], 6)
        for p in pts:
            bt.cyl(b, p, p - Vector((0, 0, 0.07)), 0.012, m["steel"], sides=5)
        # Headlights with guards on the nose, tow hooks.
        hl = Vector((3.22, side * 0.72, 1.36))
        bt.cyl(b, hl, hl + Vector((0.12, 0, 0.02)), 0.07, m["paint"], sides=14)
        bt.cyl(b, hl + Vector((0.12, 0, 0.02)), hl + Vector((0.13, 0, 0.022)), 0.058, m["glass"], sides=14)
        box(b, (3.45, side * 0.55, 0.98), (0.14, 0.08, 0.14), m["steel"], bevel=0.02)
        box(b, (-3.42, side * 0.85, 0.82), (0.14, 0.08, 0.14), m["steel"], bevel=0.02)
        # Rear lights.
        box(b, (-3.37, side * 1.1, 1.62), (0.04, 0.16, 0.1), m["paint"], bevel=0.005)
    # Driver's hatch (front left) and the commander's (front right) with vision blocks; engine grille on the right
    # front deck; exhaust box on the right side, front.
    for c in (Vector((2.0, 0.5, 1.62)), Vector((1.55, -0.55, ROOF_Z))):
        bt.cyl(b, c, c + Vector((0, 0, 0.07)), 0.3, m["paint"], sides=18)
        box(b, c + Vector((0, 0, 0.09)), (0.06, 0.2, 0.04), m["steel"])
        for a in (-0.5, 0.0, 0.5):
            p = c + Vector((0.28 * math.cos(a), 0.28 * math.sin(a), 0.06))
            box(b, (0, 0, 0), (0.06, 0.13, 0.08), m["paint"], matrix=bt.place(p.x, p.y, p.z, yaw=a))
            box(b, (0.031, 0, 0), (0.004, 0.1, 0.05), m["glass"], matrix=bt.place(p.x, p.y, p.z, yaw=a))
    slope = math.atan2(ROOF_Z - 1.70, 2.55 - 1.55)
    for i in range(9):
        x = 1.7 + i * 0.09
        z = ROOF_Z - (x - 1.55) * math.tan(slope) + 0.02
        box(b, (0, 0, 0), (0.04, 0.85, 0.02), m["steel"], matrix=bt.place(x, -0.55, z, pitch=slope))
    box(b, (2.3, -1.3, 1.45), (0.5, 0.12, 0.16), m["steel"], bevel=0.02)
    for i in range(6):
        box(b, (2.1 + i * 0.08, -1.37, 1.45), (0.04, 0.01, 0.15), m["paint"])
    # A tarp roll on the rear roof, right (the front roof stays clear). No spare wheel: removed at the user's request.
    bt.cyl(b, (-2.9, -0.62, ROOF_Z + 0.14), (-2.1, -0.62, ROOF_Z + 0.14), 0.14, m["canvas"], sides=14)
    # Faction marks: a cream wedge each side and on the rear, the recognition diamond on the roof.
    for side in (1, -1):
        bt.wedge(b, m["mark"], Matrix.Translation((-0.9, side * 1.33, 1.62)) @ Matrix.Rotation(-side * (math.pi / 2 - 0.42), 4, "X"), 0.34)
        for k in range(2):
            box(b, (0, 0, 0), (0.06, 0.004, 0.18), m["mark"],
                matrix=Matrix.Translation((-0.55 + 0.1 * k, side * 1.335, 1.62)) @ Matrix.Rotation(side * 0.42, 4, "X"))
    box(b, (0, 0, 0), (0.42, 0.42, 0.006), m["recog"], matrix=bt.place(-1.98, 0.0, ROOF_Z + 0.004, yaw=math.pi / 4))
    del rng
    return b


def build_wheel(m, name, x, side):
    """A big off-road tyre with chunky lugs and a steel hub, pivot on the axle."""
    b = MeshBuilder()
    yc = side * TRACK / 2
    frame = Matrix.Translation((x, yc, WHEEL_R))
    hw = WHEEL_W / 2
    # Written from the -y wall round the tread to the +y wall, so lathe() turns each normal out of the tyre.
    tyre = [list(reversed([(0.34, hw), (WHEEL_R - 0.07, hw), (WHEEL_R - 0.015, hw - 0.03), (WHEEL_R, hw - 0.08),
                           (WHEEL_R, -hw + 0.08), (WHEEL_R - 0.015, -hw + 0.03), (WHEEL_R - 0.07, -hw), (0.34, -hw)]))]
    bt.lathe(b, tyre, m["rubber"], frame, sides=26)
    hub = [[(0.34, hw), (0.3, hw + 0.01), (0.18, hw + 0.04), (0.1, hw + 0.09), (0.0, hw + 0.09)]]
    if side < 0:
        hub = bt.mirror_profile(hub)
    bt.lathe(b, hub, m["paint"], frame, sides=20)
    for k in range(20):  # tread lugs, staggered
        a = 2 * math.pi * k / 20
        off = 0.06 if k % 2 else -0.06
        c = frame @ Vector(((WHEEL_R + 0.012) * math.cos(a), off, (WHEEL_R + 0.012) * math.sin(a)))
        box(b, (0, 0, 0), (0.05, 0.2, 0.03), m["rubber"], matrix=Matrix.Translation(c) @ Matrix.Rotation(-a + math.pi / 2, 4, "Y"),
            colour=bt.colour_low(c, Vector((0, 0, 1))))
    for k in range(8):  # wheel nuts
        a = 2 * math.pi * k / 8
        p = frame @ Vector((0.14 * math.cos(a), side * (hw + 0.05), 0.14 * math.sin(a)))
        bt.cyl(b, p, p + Vector((0, side * 0.025, 0)), 0.016, m["steel"], sides=6, colour_fn=bt.colour_low)
    return bt.part(b, name, (x, yc, WHEEL_R))


def colour_wheel(co, n, origin):
    """Tyres read as dark rubber with a distinct painted hub from the game camera (the running-gear mud tint made
    them brown drums): little dirt on the tyre (a muddy band only where it meets the ground), light snow caked on the
    up-facing tread and shoulders; the hub (inside the tyre's bead, r < 0.34) keeps clean-ish paint."""
    d = co - Vector(origin)
    r = math.hypot(d.x, d.z)
    if r < 0.335:
        return (0.12 if n.z > 0.3 else 0.04, 0.18, 1.0, 1.0)
    dirt = 0.12 + 0.3 * max(0.0, min(1.0, (0.25 - co.z) / 0.25))
    snow = 0.35 if n.z > 0.45 else 0.06
    return (snow, dirt, 1.0, 1.0)


def build_turret(m):
    """A small remote gun mount on the roof: ring, armoured box with sight, ammunition box; pivot on the ring."""
    b = MeshBuilder()

    def ct(co, n):
        return bt.colour_hull(co + TURRET_PIVOT, n)

    bt.cyl(b, (0, 0, 0), (0, 0, 0.1), 0.46, m["paint"], sides=24, colour_fn=ct)
    bt.loft(b, [[Vector((x, y, z)) for y, z in ((-0.3, 0.1), (0.3, 0.1), (0.3, 0.42), (-0.3, 0.42))] for x in (-0.32, 0.2)]
            + [[Vector((0.3, y * 0.8, z)) for y, z in ((-0.3, 0.12), (0.3, 0.12), (0.3, 0.38), (-0.3, 0.38))]], m["paint"], colour_fn=ct)
    box(b, (-0.05, 0.36, 0.3), (0.3, 0.14, 0.2), m["paint"], bevel=0.015, colour=(0.1, 0.1, 1, 1))
    box(b, (0.1, -0.33, 0.48), (0.22, 0.14, 0.14), m["paint"], bevel=0.015, colour=(0.1, 0.1, 1, 1))
    box(b, (0.215, -0.33, 0.48), (0.01, 0.1, 0.08), m["glass"])
    return b.build("Turret")


def build_gun(m):
    """A heavy machine gun, local origin on its cradle trunnions."""
    b = MeshBuilder()

    def cg(co, n):
        return bt.colour_hull(co + TURRET_PIVOT + GUN_PIVOT_LOCAL, n)

    box(b, (0.05, 0, 0), (0.42, 0.14, 0.14), m["steel"], bevel=0.01, colour=(0.1, 0.1, 1, 1))
    bt.cyl(b, (0.25, 0, 0.01), (1.25, 0, 0.01), 0.028, m["steel"], sides=10, colour_fn=cg)
    bt.cyl(b, (1.25, 0, 0.01), (1.36, 0, 0.01), 0.04, m["steel"], sides=10, colour_fn=cg)
    return b.build("Gun")


def build_ramp(m):
    """The rear ramp, hinged at the bottom of the rear plate, with a door outline and handles; pivot on the hinge."""
    b = MeshBuilder()
    mat = bt.place(RAMP_HINGE.x - 0.04, 0, RAMP_HINGE.z)
    box(b, (0, 0, 0.58), (0.07, 1.7, 1.16), m["paint"], matrix=mat, bevel=0.012)
    box(b, (-0.04, 0.32, 0.6), (0.01, 0.62, 0.92), m["paint"], matrix=mat, bevel=0.004)   # door in the ramp
    box(b, (-0.05, 0.08, 0.62), (0.03, 0.04, 0.14), m["steel"], matrix=mat)
    for y in (-0.6, 0.6):
        bt.cyl(b, mat @ Vector((-0.02, y - 0.12, 0.0)), mat @ Vector((-0.02, y + 0.12, 0.0)), 0.05, m["paint"], sides=10)
    bt.wedge(b, m["mark"], mat @ Matrix.Translation((-0.045, -0.45, 0.75)) @ Matrix.Rotation(-math.pi / 2, 4, "Y"), 0.26)
    return bt.part(b, "Ramp", RAMP_HINGE)


def build_hatch(m, name, hinge):
    """A roof hatch, hinged along its outer edge; pivot on the hinge."""
    b = MeshBuilder()
    side = 1 if hinge.y > 0 else -1
    c = hinge + Vector((0, -side * 0.3, 0.02))
    box(b, c, (0.9, 0.56, 0.04), m["paint"], bevel=0.01)
    box(b, c + Vector((0, 0, 0.035)), (0.06, 0.25, 0.03), m["steel"])
    return bt.part(b, name, hinge)


def collision():
    g = bt.gbox
    boxes = [
        g("Hull", (-0.05, 0, 0.98), (6.62, 2.3, 0.72)),        # lower hull between and over the wheels, z 0.62..1.34
        g("Hull", (-0.85, 0, 1.67), (4.8, 2.6, 0.66)),          # upper hull, flat roof at 2.0
    ]
    slope = math.atan2(ROOF_Z - 1.24, 3.42 - 1.55)
    mid = Vector(((1.55 + 3.42) / 2, 0, (ROOF_Z + 1.24) / 2))
    down = Vector((math.sin(slope), 0, -math.cos(slope))) * 0.3
    boxes.append(g("Hull", mid + down, (2.02, 2.5, 0.6), pitch=slope))
    for side in (1, -1):
        row = AXLES[0] - AXLES[-1] + 2 * WHEEL_R
        boxes.append(g("Hull", ((AXLES[0] + AXLES[-1]) / 2, side * TRACK / 2, 0.6), (row, WHEEL_W, 1.04)))  # the wheel row, z 0.08..1.12
    boxes.append(g("Turret", TURRET_PIVOT + Vector((0, 0, 0.25)), (0.9, 0.9, 0.5), origin=TURRET_PIVOT))
    boxes.append(g("Ramp", RAMP_HINGE + Vector((-0.04, 0, 0.58)), (0.08, 1.7, 1.16), origin=RAMP_HINGE))
    for name, hinge in HATCHES.items():
        side = 1 if hinge.y > 0 else -1
        boxes.append(g(name, hinge + Vector((0, -side * 0.3, 0.02)), (0.9, 0.56, 0.04), origin=hinge))
    return boxes


def markers():
    """Seat and exit markers (empties): troop benches along both sides facing in, the crew, the exits."""
    out = {}
    for i in range(4):
        x = -2.75 + 0.62 * i
        out[f"Seat_{1 + i}"] = (x, 0.78, 0.98)
        out[f"Seat_{5 + i}"] = (x, -0.78, 0.98)
    out["Seat_Driver"] = (2.0, 0.5, 1.0)
    out["Seat_Commander"] = (1.55, -0.55, 1.3)
    out["Seat_Gunner"] = (0.75, 0.0, 1.2)
    out["Exit_Rear"] = (-4.9, 0.0, 0.0)
    for name, hinge in HATCHES.items():
        out["Exit_" + name] = (hinge.x, hinge.y * 0.5, ROOF_Z + 0.1)
    return out


def build():
    common.reset_scene()
    m = mats()
    hull = bt.part(build_hull(m), "Hull", (0, 0, 0))
    turret = build_turret(m)
    gun = build_gun(m)
    turret["origin"] = list(TURRET_PIVOT)
    gun["origin"] = list(TURRET_PIVOT + GUN_PIVOT_LOCAL)
    wheels, radii = [], {}
    for side, s in ((1, "L"), (-1, "R")):
        for i, x in enumerate(AXLES):
            name = f"Wheel_{s}{i + 1}"
            wheels.append(build_wheel(m, name, x, side))
            radii[name] = WHEEL_R
    ramp = build_ramp(m)
    hatches = [build_hatch(m, n, h) for n, h in HATCHES.items()]
    meshes = [hull, turret, gun, ramp] + hatches + wheels
    for obj in meshes:
        origin = Vector(obj["origin"])
        fn = (lambda co, n, o=origin: colour_wheel(co, n, o)) if obj in wheels else bt.colour_hull
        col = obj.data.color_attributes["Col"]
        for v in obj.data.vertices:
            r, g, _, _ = fn(v.co + origin, v.normal)
            col.data[v.index].color = (r, g, 1.0, 1.0)
        common.bake_cavity(obj, rays=10, distance=0.5)
        if obj not in wheels:
            common.edge_wear(obj, origin, seed=len(obj.name))
    lod0 = bpy.data.objects.new("LOD0", None)
    bpy.context.scene.collection.objects.link(lod0)
    hull.parent = lod0
    turret.parent = hull
    turret.location = TURRET_PIVOT
    gun.parent = turret
    gun.location = GUN_PIVOT_LOCAL
    for obj in [ramp] + hatches + wheels:
        obj.parent = lod0 if obj in wheels else hull
    empties = []
    for name, at in markers().items():
        e = bpy.data.objects.new(name, None)
        bpy.context.scene.collection.objects.link(e)
        e.parent = hull
        e.location = Vector(at)
        empties.append(e)
    path = os.path.join(common.MODELS, "carrier.glb")
    common.export_parts_glb(lod0, meshes + empties, path, max_tris=40000)
    contacts = []
    for side in (1, -1):
        for x in AXLES:
            for dx in (-0.12, 0.12):
                contacts.append(bt.game(Vector((x + dx, side * TRACK / 2, 0.0))))
    common.write_json("carrier.vehicle.json", {
        "kind": "wheeled",
        "sink": 0.04,
        "contacts": contacts,
        "wheels": radii,
        "wheel_side": {k: k[6] for k in radii},
        # Front two axles steer, in proportion to their distance ahead of the turning centre (between the rear two).
        "steer": {f"Wheel_{s}{i + 1}": round((AXLES[i] - (AXLES[2] + AXLES[3]) / 2) / (AXLES[0] - (AXLES[2] + AXLES[3]) / 2), 3)
                  for s in "LR" for i in (0, 1)},
        "wheelbase": AXLES[0] - (AXLES[2] + AXLES[3]) / 2,  # front axle to the turning centre
        "tracks": [],
        "turret": "Turret", "gun": "Gun",
        "muzzle": bt.game(Vector((1.38, 0, 0.01))),
        "exhaust": [bt.game(Vector((2.3, -1.4, 1.45)))],
        "exhaust_dir": bt.game(Vector((0, -1, 0.3))),
        "collision": collision(),
    })
    common.save_work("carrier")
    return meshes


if __name__ == "__main__":
    args = common.script_args()
    parts = build()
    if "--preview" in args:
        import preview
        preview.render(parts, os.path.join(common.PREVIEWS, "carrier_three_quarter.png"), size=900, width=1400, samples=32,
                       pitch=32, yaw=-38, distance=14, device="CPU", lens=50)
