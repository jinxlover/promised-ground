"""v0.1.2 humans: a quick contact sheet of models for checking them (never shown as approved; the owner sees models in the game, board q16).

    E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/humans/preview_humans.py -- OUT.png model [model ...] [--soldiers soldier_officer,...]

Plain models (library paints) are put in a row at their real size; soldiers wear their own textures through suit_paint.review_mat. Cycles on the processor, few samples.
"""
import math, os, sys
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.dirname(HERE))
import common  # noqa: E402
import suit_paint  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))


def main():
    a = sys.argv[sys.argv.index("--") + 1:]; out = a[0]; opt = {a[i]: a[i + 1] for i in range(1, len(a) - 1) if a[i].startswith("--")}
    soldiers = opt["--soldiers"].split(",") if "--soldiers" in opt else []; angle = float(opt.get("--yaw", 30.0)); skip = {v for v in opt.values()}
    names = [x for x in a[1:] if not x.startswith("--") and x not in skip]
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; x = 0.0; groups = []
    for n in names + soldiers:
        before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", n + ".glb")); new = [o for o in bpy.data.objects if o not in before]
        meshes = [o for o in new if o.type == "MESH"]
        if n in soldiers:
            for o in meshes:
                if o.name.startswith("LOD") and not o.name.startswith("LOD0"): o.hide_render = True
            m = suit_paint.review_mat(n)
            for o in meshes: o.data.materials.clear(); o.data.materials.append(m)
        lo = min((o.matrix_world @ Vector(c)).x for o in meshes if not o.hide_render for c in o.bound_box); hi = max((o.matrix_world @ Vector(c)).x for o in meshes if not o.hide_render for c in o.bound_box)
        for o in new:
            if o.parent is None: o.location.x += x - lo
        x += (hi - lo) + .15; groups.append(n)
    bpy.ops.mesh.primitive_plane_add(size=60, location=(x / 2, 0, -.001)); g = bpy.context.active_object; gm = bpy.data.materials.new("ground"); gm.use_nodes = True; gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.16, .14, .11, 1); g.data.materials.append(gm)
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 4; sun.rotation_euler = (math.radians(50), 0, math.radians(30)); sc.collection.objects.link(sun)
    w = bpy.data.worlds.new("w"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.5, .55, .6, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .8; sc.world = w
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; span = max(x, .6); tall = 2.0 if soldiers else .5
    d = max(span * 1.25, tall * 2.2); t = math.radians(angle); cam.location = (x / 2 + math.sin(t) * 0, -d * math.cos(math.radians(15)), tall * .55 + d * math.sin(math.radians(15))); cam.rotation_euler = (math.radians(75), 0, 0); cam.data.lens = 50
    for o in bpy.data.objects:
        if o.parent is None and o.type in ("MESH", "ARMATURE", "EMPTY") and o.name != g.name: o.rotation_mode = "XYZ"; o.rotation_euler.z += math.radians(angle)
    if "--close" in opt:  # head and chest of the first model
        z = float(opt["--close"]); cam.location = (cam.location.x, -1.6, z + .25); cam.rotation_euler = (math.radians(82), 0, 0); cam.data.lens = 60
    sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 16; sc.render.resolution_x, sc.render.resolution_y = 1600, 700; sc.render.filepath = out
    bpy.ops.render.render(write_still=True); print("preview:", out, groups, flush=True); sys.stdout.flush(); os._exit(0)


if __name__ == "__main__": main()
