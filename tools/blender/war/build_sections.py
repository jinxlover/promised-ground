"""v0.3.3 (v033-ages, H02): the ship's sections falling from orbit on their own engines (GAME_BIBLE 8.40), drawn by Effects/FxRounds.cs from the war's AgeNow alone.

    E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/war/build_sections.py -- build
    E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/war/build_sections.py -- render [--out DIR]

build   assets/models/fall_section_<x>.glb (LOD0, LOD1) and each one's own set assets/textures/models/fall_section_<x>/body/{Diffuse,nor_gl,arm}.png, for the Quarters,
        the Foundry stack and the Mast; and prints the nozzles (each bell's mouth) for data/battle/planet.json look.landing.engines.
render  review stills on a grey ground (default E:/Dirtside-data/v033-prep/ages-renders).

What falls is what stands: the place builders of tools/blender/humans/build_war.py (section_quarters, section_foundry, section_mast) run again with FALL set, which only
turns each bell's mouth hot ("fire"). LOD0 is the place's middle level, LOD1 its far level. Each face is mapped into one painted sheet of the ship's materials (build_orbit.py's
layout and painter, one island a face); the hot mouths paint fully glowing (Diffuse alpha 0: shaders/round.frag lights them in the look's colour), the lit ports dark glass (it is
in flight). Frame: the place's own (metres, X right, Y up, Z out of its front, the foot of its bells at Y 0), so it stands upright as it falls and touches down where it stands.
"""
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)); BLENDER = os.path.dirname(HERE)
sys.path.insert(0, HERE); sys.path.insert(0, BLENDER); sys.path.insert(0, os.path.join(BLENDER, "humans"))
import common  # noqa: E402
import build_rounds as br  # noqa: E402
import build_orbit as bo  # noqa: E402
import kit  # noqa: E402
import build_war as bw  # noqa: E402

SECTIONS = ("section_quarters", "section_foundry", "section_mast")
SIZE = 2048
# the places' layers as the falling sheet paints them (build_orbit.LAYERS); the bells' hot mouths glow whole
bo.LAYERS["mouth"] = ((255, 222, 168), 0.4, 0.0, 1.0, 0.05, "none")
LAYER = {"concrete": "plate", "plate": "plate", "iron": "iron", "steel": "steel", "rust": "rust", "brass": "brass", "brick": "rust", "sheet": "sheet", "timber": "timber", "burlap": "timber",
         "lumps": "soot", "orange": "orange", "bone": "bone", "belt": "iron", "grate": "iron", "glow": "glass", "fire": "mouth", "earth": "soot"}


def faces_of(name, d):
    """The section's faces at level d in build_orbit's form (points, layer, cavity): the place's own, its bells hot."""
    bw.FALL = True
    try:
        k = kit.Kit(d); bw.KINDS[name][0](k)
    finally:
        bw.FALL = False
    out = []
    for pts, layer, wear, uv, normals, part, step, soot, turn in k.faces:
        nm = kit.NAMES[layer]; ly = LAYER.get(nm, "iron")
        if soot >= .85 and ly in ("steel", "iron", "plate"): ly = "soot"
        n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
        if n.length < 1e-9 and len(pts) > 3: n = (pts[2] - pts[0]).cross(pts[3] - pts[0])
        if n.length < 1e-9: continue
        out.append(([Vector(p) for p in pts], ly, 1.0 - .35 * soot))
    return out


def nozzles(name):
    """Each bell's mouth (x, 0, z), for planet.json look.landing.engines."""
    return [[round(x, 2), 0.0, round(z, 2)] for x, z, top, r in bw.BELLS[name]]


def build():
    engines = {}
    for name in SECTIONS:
        model = "fall_" + name; common.reset_scene(); near, far = faces_of(name, 1), faces_of(name, 2); islands, s = bo.layout(near, SIZE)
        obj0 = br.finish(bo.to_mesh(near, islands, s), "LOD0", sharp_deg=30); obj1 = br.finish(bo.to_mesh(far, None, s, (near, islands, s)), "LOD1", sharp_deg=30)
        bo.paint_faces(model, near, islands, s, SIZE); common.export_glb([obj0, obj1], os.path.join(common.MODELS, model + ".glb"), max_tris=12000, lod1_max=3000)
        engines[name] = nozzles(name); print(f"[sections] {model}: LOD0 {common.triangle_count(obj0)} tris, LOD1 {common.triangle_count(obj1)}", flush=True)
    print("ENGINES " + json.dumps(engines), flush=True)


def render(out):
    common.reset_scene(); os.makedirs(out, exist_ok=True); sc = bpy.context.scene
    sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.render.resolution_x = 1600; sc.render.resolution_y = 900
    sc.render.threads_mode = "FIXED"; sc.render.threads = 8
    world = bpy.data.worlds.new("w"); world.use_nodes = True; world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.42, 0.44, 0.48, 1); world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.6; sc.world = world
    sun = bpy.data.lights.new("sun", "SUN"); sun.energy = 3.5; so = bpy.data.objects.new("sun", sun); so.rotation_euler = (math.radians(50), 0, math.radians(30)); sc.collection.objects.link(so)
    bpy.ops.mesh.primitive_plane_add(size=300, location=(0, 0, 0)); ground = bpy.context.active_object; gm = bpy.data.materials.new("g"); gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.25, 0.24, 0.22, 1); ground.data.materials.append(gm)
    for i, name in enumerate(SECTIONS):
        model = "fall_" + name; before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(common.MODELS, model + ".glb"))
        for o in set(bpy.data.objects) - before:
            if o.type != "MESH": continue
            if o.name.startswith("LOD1"): bpy.data.objects.remove(o); continue
            m = bpy.data.materials.new(model); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]; folder = common.own_set_dir(model, "body")
            t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(folder, "Diffuse.png")); nt.links.new(t.outputs[0], b.inputs["Base Color"])
            inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1.0; nt.links.new(t.outputs[1], inv.inputs[1])
            b.inputs["Emission Color"].default_value = (1.0, .8, .55, 1); nt.links.new(inv.outputs[0], b.inputs["Emission Strength"])
            o.data.materials.clear(); o.data.materials.append(m); o.matrix_world = Matrix.Translation(((i - 1) * 30, 0, 6 + i * 4)) @ o.matrix_world
    cam = bpy.data.cameras.new("c"); co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co
    target = bpy.data.objects.new("t", None); sc.collection.objects.link(target); tt = co.constraints.new("TRACK_TO"); tt.target = target; tt.track_axis = "TRACK_NEGATIVE_Z"; tt.up_axis = "UP_Y"
    for nm, at, look in (("falling_sections", (40, -75, 25), (0, 0, 14)), ("falling_bells", (20, -40, -6), (0, 0, 8))):
        if nm == "falling_bells": bpy.data.objects.remove(ground)   # from beneath: the hot mouths
        co.location = at; target.location = look; cam.lens = 35; sc.render.filepath = os.path.join(out, nm + ".png"); bpy.ops.render.render(write_still=True); print("render:", sc.render.filepath, flush=True)


def main():
    args = common.script_args(); out = args[args.index("--out") + 1] if "--out" in args else r"E:\Dirtside-data\v033-prep\ages-renders"
    if "build" in args: build()
    if "render" in args: render(out)
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    main()
