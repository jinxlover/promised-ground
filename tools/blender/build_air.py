"""The aircraft of v0.3.10 and what they drop (GAME_BIBLE 8.55, docs/reports/v0310-art-air.md). Our own designs, built in code: air_kit.py (shapes, atlas, painter, files),
air_parts.py (wheels, guns, seats, fans), air_sparrow.py, air_billygoat.py, air_lifter.py, air_drops.py. A rebuild gives the same files.

Run headless, one job at a time, through the cutoff (everything is painted and baked on the processor):
    python tools/run.py --max 20 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/build_air.py -- build sparrow
    ... -- build sparrow whole          only the whole craft (or hurt, or wreck)
    ... -- build drops                  the loads
    ... -- build ship                   the ship's own bombing craft (air_ship.py): flight_craft, its two doors, its sidecar
    ... -- shots sparrow [view ...] [--out DIR] [--size W H] [--samples N] [--gpu]     review pictures (--gpu only through run.py --gpu)

build <craft>: assets/models/<craft>_*.glb with their .body.json, <craft>.vehicle.json (every moving piece, its place, axis and range; seats, muzzles, hooks), and the maps in
assets/textures/models/<craft>_hull/body/ and <craft>_hull_damaged/body/ (2048) and <craft>_wreck/body/ (1024). All the pieces of a craft wear the hull's one set.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import air_kit as ak  # noqa: E402
import common  # noqa: E402
import vehicle_kit as vk  # noqa: E402

CRAFT = ("sparrow", "billygoat", "lifter")
WHOLE = ("drops", "ship")   # these build themselves: no hurt form, no wreck
OUT = r"E:\Dirtside-data\v0310-art\air"


def module(name):
    return __import__("air_" + name)


def body_json(name, painted, wears=None):
    """The crowd's body file. A piece wears its hull's maps, so it has no paint block of its own (its paint mask is the hull's)."""
    lo, hi = bounds(name)
    d = {"_": "Written by tools/blender/build_air.py (v0.3.10). Faces +X.", "height": round(hi.z, 2), "radius": round(max(hi.x - lo.x, hi.y - lo.y) / 2, 2), "acts": {}, "looks": {}, "glow": [0, 0, 0]}
    if painted:
        d["paint"] = {"zones": "machine", "bare": [0.20, 0.20, 0.21], "rim": [0.42, 0.40, 0.38], "number": painted if isinstance(painted, list) else [0, 0, 0, 0]}
    if wears:
        d["wears"] = wears
    common.write_json(name + ".body.json", d)


def bounds(name):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(common.MODELS, name + ".glb"))
    new = [o for o in bpy.data.objects if o not in before]
    co = [v.co for o in new if o.type == "MESH" and o.name.startswith("LOD0") for v in o.data.vertices]
    out = [Vector([f(c[i] for c in co) for i in range(3)]) for f in (min, max)]
    for o in new:
        bpy.data.objects.remove(o)
    return out


def settled(level):
    import air_break as br
    return br.settle(level) if not level.name.endswith("_2") else level


def build(name, states):
    m = module(name)
    if name in WHOLE:
        m.build()
        return
    hull = name + "_hull"
    side = os.path.join(common.MODELS, name + ".vehicle.json")
    counts = json.load(open(side, encoding="utf-8")).get("triangles", {}) if os.path.exists(side) else {}
    if "whole" in states:
        common.reset_scene()
        made = ak.make(hull, m.pieces(), m.HOW, seed=m.SEED)
        counts.update(made)
        for f in made:
            body_json(f, m.NUMBER if f == hull else None, None if f == hull else hull)
    if "hurt" in states:
        common.reset_scene()
        obj, _ = m.body("hurt")
        counts.update(ak.make(hull + "_damaged", {hull + "_damaged": {"obj": obj, "caps": m.HURT_CAPS, "least": 0.25}}, dict(m.HURT, burns=m.HITS, less={"bone": 0.35, "dark": 0.3, "iron": 0.8}, small=0.12), seed=m.SEED + 1))
        body_json(hull + "_damaged", m.NUMBER)
    if "wreck" in states:
        common.reset_scene()
        counts.update(ak.make(name + "_wreck", {name + "_wreck": {"obj": m.wreck(), "caps": m.WRECK_CAPS, "least": 0.25, "after": settled}}, {"burnt": True, "flow": False, "laid": True}, tex=1024, seed=m.SEED + 2,
                              thrown={k: (name + "_wreck", t) for k, t in m.THROWN.items()}))
        body_json(name + "_wreck", None)
        for k in m.THROWN:
            body_json(k, None, name + "_wreck")
    d = m.places()
    d["triangles"] = {k: counts[k] for k in sorted(counts)}
    common.write_json(name + ".vehicle.json", d)


# ---- Standing a craft in a scene, as the game will --------------------------------------------------------------
def blender(v):
    return Vector((v[0], -v[2], v[1]))


def turned(axis, deg):
    return Matrix.Rotation(math.radians(deg), 4, blender(axis))


def stand(name, pose=None, at=(0, 0, 0), yaw=0.0, roll=0.0, pitch=0.0, lod=0, state="", loads=None, glass=True, ropes=0.0):
    """The craft in pieces from its sidecar. pose: {moving piece: degrees, or metres for a slide}; loads: {"racks": model, "bay": model}; ropes: metres let out."""
    v = json.load(open(os.path.join(common.MODELS, name + ".vehicle.json"), encoding="utf-8"))
    pose = pose or {}
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    mid = blender(v["middle"])
    root.matrix_world = Matrix.Translation(Vector(at)) @ Matrix.Translation(mid) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(-pitch), 4, "Y") @ Matrix.Rotation(math.radians(roll), 4, "X") @ Matrix.Translation(-mid)
    frames = {"": Matrix.Identity(4)}

    def put(model, m):
        o = ak.bring(model, lod)
        o.parent = root
        o.matrix_parent_inverse = Matrix.Identity(4)
        o.matrix_local = m
        return o
    put(v["variants"]["damaged"] if state == "hurt" else v["pieces"]["Hull"], Matrix.Identity(4))
    if glass and "glass" in v:
        put(v["glass"]["piece"], Matrix.Identity(4))
    todo = dict(v["moving"])
    while todo:
        for k, p in list(todo.items()):
            on = p.get("on", "")
            if on and on not in frames:
                continue
            q = pose.get(k, p.get("rest", 0.0))
            m = frames[on] @ Matrix.Translation(blender(p["at"]))
            m = m @ (Matrix.Translation(blender(p["slide"]) * q) if "slide" in p else turned(p["axis"], q))
            frames[k] = m
            if p.get("piece"):
                put(p["piece"], m)
            todo.pop(k)
    if "cable" in v and pose.get("hook", 0) > 0:
        put(v["cable"]["piece"], Matrix.Translation(blender(v["cable"]["at"])) @ Matrix.Diagonal((1, 1, pose["hook"] / v["cable"]["long"], 1)))
    if ropes and "rope" in v:
        for s in v["ropes"]:
            put(v["rope"]["piece"], Matrix.Translation(blender(s)) @ Matrix.Diagonal((1, 1, ropes / v["rope"]["long"], 1)))
            put(v["rope"]["end"], Matrix.Translation(blender(s) - Vector((0, 0, ropes))))
    if "wheels" in v:
        for k in v["wheels"]["at"]:
            put(v["wheels"]["piece"], frames[k] @ Matrix.Translation(blender(v["wheels"]["on_leg"])))
    for where, model in (loads or {}).items():
        spots = v[where] if isinstance(v[where], list) else [v[where]["at"]]
        for s in spots:
            hang = json.load(open(os.path.join(common.MODELS, "round_air.json"), encoding="utf-8"))[model]["hang"]
            put(model, Matrix.Translation(blender(s) - Vector((0, 0, hang))) @ Matrix.Rotation(math.radians(90), 4, "Z") @ Matrix.Identity(4))
    return root


def scene(size, samples, gpu, sky="day", plain=False):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 5
    sc.cycles.device = "CPU"
    if gpu:
        pr = bpy.context.preferences.addons["cycles"].preferences
        pr.compute_device_type = "OPTIX"
        pr.get_devices()
        for d in pr.devices:
            d.use = d.type == "OPTIX"
        sc.cycles.device = "GPU"
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    sc.view_settings.exposure = 0.85
    w = bpy.data.worlds.new("sky")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes["Background"]
    # a low sun under a hazed ember sky (ART.md 2), and a band of bright haze for the plates to mirror
    tc, sep, ramp = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeSeparateXYZ"), nt.nodes.new("ShaderNodeValToRGB")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    nt.links.new(sep.outputs[2], ramp.inputs[0])
    e = ramp.color_ramp.elements
    e[0].position, e[0].color = 0.0, (0.13, 0.12, 0.115, 1)
    e[1].position, e[1].color = 1.0, (0.19, 0.185, 0.20, 1)
    for pos, c in ((0.02, (0.80, 0.68, 0.60, 1)), (0.16, (0.60, 0.52, 0.48, 1)), (0.5, (0.32, 0.30, 0.31, 1))):
        ramp.color_ramp.elements.new(pos).color = c
    nt.links.new(ramp.outputs[0], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 0.9
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.data.angle, sun.data.color = 5.5, math.radians(0.8), (1.0, 0.95, 0.88)
    sun.rotation_euler = (math.radians(58), 0, math.radians(124))
    sc.collection.objects.link(sun)
    me = bpy.data.meshes.new("ground")
    me.from_pydata([(-400, -400, 0), (400, -400, 0), (400, 400, 0), (-400, 400, 0)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new("ground", me)
    sc.collection.objects.link(g)
    m = bpy.data.materials.new("ash")
    m.use_nodes = True
    n = m.node_tree
    b = n.nodes["Principled BSDF"]
    b.inputs["Roughness"].default_value = 0.95
    co, no, ra, bu = n.nodes.new("ShaderNodeTexCoord"), n.nodes.new("ShaderNodeTexNoise"), n.nodes.new("ShaderNodeValToRGB"), n.nodes.new("ShaderNodeBump")
    n.links.new(co.outputs["Object"], no.inputs["Vector"])
    no.inputs["Scale"].default_value, no.inputs["Detail"].default_value, no.inputs["Roughness"].default_value = 0.9, 12, 0.65
    ra.color_ramp.elements[0].position, ra.color_ramp.elements[0].color = 0.35, (0.075, 0.07, 0.068, 1)
    ra.color_ramp.elements[1].position, ra.color_ramp.elements[1].color = 0.68, (0.19, 0.18, 0.17, 1)
    n.links.new(no.outputs[0], ra.inputs[0])
    n.links.new(ra.outputs[0], b.inputs["Base Color"])
    bu.inputs["Strength"].default_value, bu.inputs["Distance"].default_value = 0.6, 0.15
    n.links.new(no.outputs[0], bu.inputs["Height"])
    n.links.new(bu.outputs[0], b.inputs["Normal"])
    me.materials.append(m)
    return sc


def sun(way):
    """Turns the sun: the bearing it shines from, degrees from the front (X) toward the craft's left (Y)."""
    bpy.data.objects["sun"].rotation_euler[2] = math.radians(way + 90)


def camera(at, to, lens=60.0, wide=None):
    c = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    c.location = at
    c.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    if wide:
        c.data.type, c.data.ortho_scale = "ORTHO", wide
    c.data.lens, c.data.clip_end = lens, 3000
    bpy.context.scene.collection.objects.link(c)
    bpy.context.scene.camera = c
    return c


def man(at, yaw=0.0):
    """Our rifleman in his bind pose, for size."""
    try:
        o = ak.bring("soldier_rifle", 0)
        o.matrix_world = Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ o.matrix_world
        return o
    except Exception as e:   # noqa: BLE001  (a size mark only)
        print("  no soldier:", e)
        return vk.stand_in_man(at)


def far(name, pose=None):
    """The battle's own camera (18 degrees tall, 46 down), about 60 m across: the craft at its middle level, one in the air at 25 m, beside the Ox and some men."""
    v = json.load(open(os.path.join(common.MODELS, "ox.vehicle.json"), encoding="utf-8"))
    m = Matrix.Translation((4.0, -11.5, 0)) @ Matrix.Rotation(math.radians(20), 4, "Z")
    for piece, at in (("ox_hull", Vector()), ("ox_turret", blender(v["turret_at"])), ("ox_gun", blender(v["turret_at"]) + blender(v["gun_at"]))):
        ak.bring(piece, 0).matrix_world = m @ Matrix.Translation(at)
    for x, y, a in ((9, -6.5, 30), (10.5, -7.4, 10), (9.6, -8.6, 50), (-7.5, -9.0, 200), (-8.8, -8.2, 180), (-8.0, -10.2, 220)):
        man((x, y, 0), a)
    stand(name, pose, lod=1)
    stand(name, dict(module(name).AIR), at=(14.5, 9.0, 8.0), yaw=14, roll=24, pitch=-3, lod=1)
    sun(60)
    d = 60.0 / 2 / (math.tan(math.radians(9)) * 16 / 9)
    h = Vector((0.66, -0.75, 0)).normalized()
    c = camera(h * d * math.cos(math.radians(43)) + Vector((-1.5, -1.0, d * math.sin(math.radians(43)) + 2)), (-1.5, -1.0, 2.0))
    c.data.sensor_fit, c.data.sensor_height, c.data.lens = "VERTICAL", 24.0, 12.0 / math.tan(math.radians(9))


def people(name):
    """Plain figures in every seat and place of the sidecar, the panes left out: to see that they fit."""
    v = json.load(open(os.path.join(common.MODELS, name + ".vehicle.json"), encoding="utf-8"))
    for c in v["crew"] + v.get("seats", []):
        f, at = blender(c["face"]), blender(c["at"])
        low = "seat" in c or c.get("kneels")   # a kneeling man is as high as one on a low seat
        vk.stand_in_man(at + Vector((0, 0, c.get("seat", 0.40 if low else 0.0))), seated=bool(low), facing=math.atan2(f.y, f.x), colour="A08A60" if c in v["crew"] else "6B6A62")


def shots(name, views, out, size, samples, gpu):
    m = module(name)
    for view in views or list(m.VIEWS):
        common.reset_scene()
        sc = scene(size, samples, gpu)
        m.VIEWS[view](sys.modules[__name__], sc)
        sc.render.image_settings.file_format = "PNG"
        sc.render.filepath = os.path.join(out, f"{name}_{view}.png")
        bpy.ops.render.render(write_still=True)
        print("  shot", sc.render.filepath, flush=True)


if __name__ == "__main__":
    a = common.script_args()

    def opt(k, n, d):
        if k not in a:
            return d
        i = a.index(k)
        v = a[i + 1:i + 1 + n]
        del a[i:i + 1 + n]
        return v if n else True
    folder, size, samples, gpu = opt("--out", 1, [OUT])[0], opt("--size", 2, ("1280", "720")), int(opt("--samples", 1, ["48"])[0]), opt("--gpu", 0, False)
    os.makedirs(folder, exist_ok=True)
    mode, what, rest = a[0], a[1], a[2:]
    if mode == "build":
        for c in (CRAFT + WHOLE if what == "all" else (what,)):
            build(c, rest or ["whole", "hurt", "wreck"])
    else:
        shots(what, rest, folder, tuple(int(s) for s in size), samples, bool(gpu))
    print("build_air done:", mode, what)
