"""Mantaflow smoke and fire bakes for Winter Line's volumetric effects (task 7). Blender 4.2, headless, CPU only.

    blender -b --factory-startup --python tools/blender/bake_blast.py -- <preset> [bake] [preview] [--frames N]

Presets: proof (48^3, 20 frames: proves the headless path), mfblast (Mantaflow ground blast), mfsmoke (Mantaflow
white smoke). The game assets are procedural now (procedural_volume.py); these remain as the simulation route.
Stages: `bake` builds the scene, saves E:\\WinterLine-data\\blender\\vol_<preset>.blend and bakes the OpenVDB cache to
E:\\WinterLine-data\\volumes\\<preset>\\cache (a re-run deletes that cache and bakes again: restartable, not resumable);
`preview` opens the saved .blend and renders Cycles CPU previews of several frames to
E:\\WinterLine-data\\volumes\\<preset>\\previews. Default: both. Then run export_wlvol.py. build_volumes.py runs all of
it with time and memory limits.

Blender world: metres, Z up, the ground is z = 0 and the domain's bottom face sits on it, centred on x = y = 0.
"""
import json
import math
import os
import random
import re
import shutil
import sys
import time

import bpy
from mathutils import Vector

VOLUMES = r"E:\WinterLine-data\volumes"
WORK = r"E:\WinterLine-data\blender"


def script_args():
    argv = sys.argv
    return argv[argv.index("--") + 1:] if "--" in argv else []


# Domain size (x, y, z) in metres, base resolution on the longest side, noise upres factor, frames, fps.
PRESETS = {
    "proof": dict(size=(16.0, 16.0, 16.0), res=48, noise=0, frames=20, fps=24, store=(48, 48, 48)),
    "mfblast": dict(size=(18.0, 18.0, 24.0), res=128, noise=2, frames=90, fps=24, store=(96, 128, 96)),
    "mfsmoke": dict(size=(20.0, 20.0, 40.0 / 3.0), res=96, noise=2, frames=90, fps=24, store=(96, 64, 96)),
}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def add_mesh(kind, name, **kw):
    getattr(bpy.ops.mesh, f"primitive_{kind}_add")(**kw)
    o = bpy.context.object
    o.name = name
    return o


def make_domain(p):
    sx, sy, sz = p["size"]
    d = add_mesh("cube", "Domain", size=1.0, location=(0.0, 0.0, sz / 2))
    d.scale = (sx, sy, sz)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    m = d.modifiers.new("Fluid", "FLUID")
    m.fluid_type = "DOMAIN"
    # Off while the flows are built: evaluating a half-built domain sometimes threw "'NoneType' object has no
    # attribute 'getDataPointer'" from a view layer update. bake() turns it back on.
    m.show_viewport = False
    ds = m.domain_settings
    ds.domain_type = "GAS"
    ds.resolution_max = p["res"]
    ds.use_adaptive_domain = False
    for side in ("front", "back", "left", "right", "top"):
        setattr(ds, f"use_collision_border_{side}", False)
    ds.use_collision_border_bottom = True  # smoke rolls along the ground
    ds.cache_type = "ALL"
    ds.cache_frame_start = 1
    ds.cache_frame_end = p["frames"]
    ds.cache_data_format = "OPENVDB"
    ds.cache_noise_format = "OPENVDB"
    ds.openvdb_cache_compress_type = "BLOSC"
    try:
        ds.openvdb_data_depth = "32"  # full floats: pyopenvdb reads them directly
    except TypeError:
        pass
    if p["noise"]:
        ds.use_noise = True
        ds.noise_scale = p["noise"]
    return d, ds


def flow(obj, kind="BOTH", source="MESH"):
    m = obj.modifiers.new("Fluid", "FLUID")
    m.fluid_type = "FLOW"
    fs = m.flow_settings
    fs.flow_type = kind
    fs.flow_behavior = "INFLOW"
    fs.flow_source = source
    fs.subframes = 2
    obj.hide_render = True
    obj.display_type = "WIRE"
    return fs


def inflow_window(fs, start, end):
    """Emit only for frames start..end (use_inflow is animatable)."""
    for f, on in ((1, start <= 1), (start, True), (end, True), (end + 1, False)):
        fs.use_inflow = on
        fs.keyframe_insert("use_inflow", frame=f)
    act = fs.id_data.animation_data.action
    for fc in act.fcurves:
        for k in fc.keyframe_points:
            k.interpolation = "CONSTANT"


def lumpy_texture(name, scale, seed=0):
    t = bpy.data.textures.new(name, "CLOUDS")
    t.noise_basis = "VORONOI_F1" if seed % 2 else "BLENDER_ORIGINAL"
    t.noise_scale = scale
    t.noise_depth = 2
    t.contrast = 2.5
    return t


def blob(name, loc, radius, rng, rough=0.35):
    """An icosphere with noisy displacement, so emission and initial velocity are not a perfect sphere."""
    o = add_mesh("ico_sphere", name, subdivisions=3, radius=radius, location=loc)
    tex = bpy.data.textures.new(name + "_disp", "CLOUDS")
    tex.noise_scale = radius * 0.6
    disp = o.modifiers.new("Disp", "DISPLACE")
    disp.texture = tex
    disp.strength = radius * rough
    disp.mid_level = 0.5
    bpy.ops.object.modifier_apply(modifier="Disp")
    return o


def build_proof(p, ds):
    ds.vorticity = 0.3
    rng = random.Random(1)
    core = blob("Core", (0.0, 0.0, 0.6), 1.2, rng)
    fs = flow(core, "BOTH")
    fs.fuel_amount = 1.5
    fs.temperature = 2.0
    fs.use_initial_velocity = True
    fs.velocity_normal = 6.0
    inflow_window(fs, 1, 4)


def unit(az, el):
    return Vector((math.cos(el) * math.cos(az), math.cos(el) * math.sin(az), math.sin(el)))


def textured(fs, tex, size):
    fs.use_texture = True
    fs.noise_texture = tex
    fs.texture_map_type = "AUTO"
    fs.texture_size = size


def dirt_fingers(rng, count, speed, lifetime, size, seed):
    """Particles thrown from an upper half-sphere at the blast centre; each one emits dense dark smoke along its
    ballistic path, leaving a column (the thrown dirt fingers)."""
    import bmesh
    em = add_mesh("ico_sphere", "DirtEmitter", subdivisions=3, radius=0.7, location=(0.0, 0.0, 0.25))
    bm = bmesh.new()
    bm.from_mesh(em.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < 0.2], context="VERTS")
    bm.to_mesh(em.data)
    bm.free()
    em.modifiers.new("Dirt", "PARTICLE_SYSTEM")
    psys = em.particle_systems[-1]
    psys.seed = seed
    st = psys.settings
    st.count = count
    st.frame_start = 1
    st.frame_end = 2
    st.lifetime = lifetime
    st.lifetime_random = 0.45
    st.emit_from = "FACE"
    st.use_emit_random = True
    st.normal_factor = speed
    st.object_align_factor = (0.0, 0.0, speed * 0.8)
    st.factor_random = speed * 0.35
    st.particle_size = size
    st.size_random = 0.5
    st.render_type = "NONE"
    st.effector_weights.gravity = 1.0
    fs = flow(em, "SMOKE", "PARTICLES")
    fs.particle_system = psys
    fs.use_particle_size = True
    fs.particle_size = 1.0
    fs.density = 1.6
    fs.temperature = 0.3
    fs.subframes = 4
    return fs


def build_blast(p, ds):
    """Hero ground blast: a short fireball (fuel burns out in a few frames), ~30 lumpy puffs thrown outward and up
    at staggered times (some carry fuel, so fire rides out into the lumps), and dirt columns from thrown particles."""
    rng = random.Random(7)
    ds.vorticity = p.get("vort", 0.12)
    ds.alpha = 0.15            # dirt-laden smoke barely rises by itself...
    ds.beta = 1.8              # ...the hot gas lifts it
    ds.burning_rate = 0.45
    ds.flame_smoke = 1.0
    ds.flame_vorticity = p.get("fvort", 0.3)
    ds.use_dissolve_smoke = True
    ds.use_dissolve_smoke_log = True
    ds.dissolve_speed = 160
    ds.use_adaptive_timesteps = True
    ds.cfl_condition = 2.5
    ds.timesteps_max = 12
    if p["noise"]:
        ds.noise_strength = 2.0
        ds.noise_pos_scale = 2.0
        ds.noise_time_anim = 0.12

    lumps = lumpy_texture("lumps", 0.55)
    core = blob("Core", (0.0, 0.0, 1.0), 2.4, rng)
    fs = flow(core, "BOTH")
    fs.fuel_amount = 5.0
    fs.temperature = 3.0
    fs.density = 0.6
    fs.use_initial_velocity = True
    fs.velocity_normal = p.get("core_speed", 24.0)
    textured(fs, lumps, 0.7)
    inflow_window(fs, 1, 6)

    for i in range(p.get("puffs", 40)):
        az = rng.uniform(0.0, 2 * math.pi)
        el = math.radians(rng.uniform(12.0, 82.0))
        d = unit(az, el)
        loc = d * rng.uniform(0.6, 1.8) + Vector((0.0, 0.0, 0.35))
        o = blob(f"Puff{i:02d}", loc, rng.uniform(0.6, 1.2), rng, rough=0.45)
        burning = i % 2 == 0
        fs = flow(o, "BOTH" if burning else "SMOKE")
        fs.density = rng.uniform(1.5, 2.5)
        fs.temperature = rng.uniform(1.5, 2.5)
        fs.fuel_amount = 2.0 if burning else 0.0
        fs.use_initial_velocity = True
        speed = rng.uniform(6.0, 13.0) * p.get("puff_speed", 1.0)
        fs.velocity_coord = tuple(d * speed)
        fs.velocity_normal = rng.uniform(1.0, 3.0)
        textured(fs, lumps, rng.uniform(0.4, 0.9))
        start = rng.randint(2, 8)
        inflow_window(fs, start, start + rng.randint(2, 5))

    dirt_fingers(rng, count=p.get("fingers", 16), speed=p.get("finger_speed", 12.0), lifetime=15, size=0.6, seed=11)


def build_smoke(p, ds):
    """White smoke cloud: many puffs released near the ground over the first ~40 frames plus a textured ground
    source, warm enough to lift gently and roll; it spreads into a lumpy low cloud."""
    rng = random.Random(23)
    ds.vorticity = 0.15
    ds.alpha = 0.35
    ds.beta = 0.5
    ds.use_dissolve_smoke = True
    ds.use_dissolve_smoke_log = True
    ds.dissolve_speed = 400
    ds.cfl_condition = 3.0
    ds.timesteps_max = 6
    if p["noise"]:
        ds.noise_strength = 1.4
        ds.noise_pos_scale = 2.0
        ds.noise_time_anim = 0.1
    lumps = lumpy_texture("lumps", 0.6)
    base = add_mesh("cylinder", "Source", vertices=24, radius=1.4, depth=0.6, location=(0.0, 0.0, 0.4))
    fs = flow(base, "SMOKE")
    fs.density = 2.5
    fs.temperature = 0.6
    fs.use_initial_velocity = True
    fs.velocity_coord = (0.0, 0.0, 2.5)
    textured(fs, lumps, 0.5)
    inflow_window(fs, 1, 45)
    for i in range(p.get("puffs", 30)):
        az = rng.uniform(0.0, 2 * math.pi)
        r = rng.uniform(0.0, 3.2)
        loc = Vector((r * math.cos(az), r * math.sin(az), rng.uniform(0.4, 1.1)))
        o = blob(f"Puff{i:02d}", loc, rng.uniform(0.7, 1.3), rng, rough=0.45)
        fs = flow(o, "SMOKE")
        fs.density = rng.uniform(2.0, 3.0)
        fs.temperature = rng.uniform(0.4, 1.0)
        fs.use_initial_velocity = True
        out = rng.uniform(1.0, 3.5)
        fs.velocity_coord = (out * math.cos(az), out * math.sin(az), rng.uniform(2.0, 5.0))
        textured(fs, lumps, rng.uniform(0.4, 0.9))
        start = rng.randint(1, 50)
        inflow_window(fs, start, start + rng.randint(2, 6))


def preview_scene(preset, p):
    """Snow ground, sun, a 7 m vehicle-sized block for scale, a volume material on the domain and two cameras."""
    scene = bpy.context.scene
    ground = add_mesh("plane", "Ground", size=80.0, location=(0.0, 0.0, 0.0))
    gm = bpy.data.materials.new("snow")
    gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.85, 0.87, 0.9, 1.0)
    gm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
    ground.data.materials.append(gm)
    tank = add_mesh("cube", "ScaleTank", size=1.0, location=(11.0, -4.0, 1.1))
    tank.scale = (7.0, 3.4, 2.2)
    tm = bpy.data.materials.new("olive")
    tm.use_nodes = True
    tm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.08, 0.1, 0.05, 1.0)
    tank.data.materials.append(tm)

    bpy.ops.object.light_add(type="SUN", rotation=(math.radians(55), 0.0, math.radians(140)))
    sun = bpy.context.object
    sun.data.energy = 4.0
    sun.data.angle = math.radians(2)
    world = bpy.data.worlds.new("sky")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.55, 0.62, 0.75, 1.0)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.6

    sz = p["size"][2]
    cams = {}
    w = max(p["size"][0], sz)
    for name, loc, look in (("game", (-0.75 * w, -1.0 * w, 1.25 * w), (0.0, 0.0, sz * 0.25)),
                            ("side", (0.0, -1.75 * w, sz * 0.45), (0.0, 0.0, sz * 0.45))):
        bpy.ops.object.camera_add(location=loc)
        cam = bpy.context.object
        cam.name = "Cam_" + name
        direction = Vector(look) - Vector(loc)
        cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        cam.data.lens = 42
        cams[name] = cam

    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 24
    scene.cycles.use_denoising = True
    scene.cycles.volume_step_rate = 1.0
    scene.cycles.volume_max_steps = 512
    scene.cycles.volume_bounces = 2  # dense white smoke looks grey without multiple scattering
    scene.render.resolution_x = 640
    scene.render.resolution_y = 480
    scene.view_settings.view_transform = "AgX"
    return cams


def volume_material(domain, preset):
    mat = bpy.data.materials.new("vol")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")
    if preset.endswith("smoke"):
        pv.inputs["Color"].default_value = (0.9, 0.9, 0.92, 1.0)
        pv.inputs["Density"].default_value = 6.0
        pv.inputs["Blackbody Intensity"].default_value = 0.0
    else:
        pv.inputs["Color"].default_value = (0.11, 0.085, 0.065, 1.0)  # brown-black blast smoke
        pv.inputs["Density"].default_value = 4.0
        pv.inputs["Blackbody Intensity"].default_value = 1.0
    nt.links.new(pv.outputs["Volume"], out.inputs["Volume"])
    domain.data.materials.clear()
    domain.data.materials.append(mat)


def render_previews(preset, p, frames):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(WORK, f"vol_{p['name']}.blend"))
    domain = bpy.data.objects["Domain"]
    cams = preview_scene(preset, p)
    volume_material(domain, preset)
    outdir = os.path.join(VOLUMES, p["name"], "previews")
    os.makedirs(outdir, exist_ok=True)
    scene = bpy.context.scene
    paths = []
    for view, cam in cams.items():
        scene.camera = cam
        for f in frames:
            scene.frame_set(f)
            path = os.path.join(outdir, f"{view}_{f:03d}.png")
            scene.render.filepath = path
            t = time.time()
            bpy.ops.render.render(write_still=True)
            print(f"[preview] {path} {time.time() - t:.1f}s", flush=True)
            paths.append(path)
    contact_sheet(paths, len(frames), os.path.join(outdir, "sheet.png"))


def contact_sheet(paths, cols, out):
    import numpy as np
    imgs = []
    for path in paths:
        im = bpy.data.images.load(path)
        w, h = im.size
        a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
        imgs.append(a)
        bpy.data.images.remove(im)
    h, w = imgs[0].shape[:2]
    rows = (len(imgs) + cols - 1) // cols
    sheet = np.ones((rows * h, cols * w, 4), dtype=np.float32)
    for i, a in enumerate(imgs):
        r, c = divmod(i, cols)
        y0 = (rows - 1 - r) * h  # Blender images are stored bottom row first
        sheet[y0:y0 + h, c * w:(c + 1) * w] = a
    img = bpy.data.images.new("sheet", cols * w, rows * h, alpha=True)
    img.pixels = sheet.ravel()
    img.filepath_raw = out
    img.file_format = "PNG"
    img.save()
    print(f"[preview] sheet {out}", flush=True)


def bake(preset, p):
    reset()
    scene = bpy.context.scene
    scene.render.fps = p["fps"]
    scene.frame_start = 1
    scene.frame_end = p["frames"]
    domain, ds = make_domain(p)
    root = os.path.join(VOLUMES, p["name"])
    cache = os.path.join(root, "cache")
    if os.path.isdir(cache):
        shutil.rmtree(cache)
    os.makedirs(cache)
    ds.cache_directory = cache
    {"proof": build_proof, "mfblast": build_blast, "mfsmoke": build_smoke}[preset](p, ds)
    os.makedirs(WORK, exist_ok=True)
    domain.modifiers["Fluid"].show_viewport = True
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, f"vol_{p['name']}.blend"))
    domain = bpy.data.objects["Domain"]
    t = time.time()
    with bpy.context.temp_override(object=domain, active_object=domain, selected_objects=[domain]):
        result = bpy.ops.fluid.bake_all()
    took = time.time() - t
    if result != {"FINISHED"}:
        raise RuntimeError(f"bake_all returned {result}")
    missing = [f for f in range(1, p["frames"] + 1)
               if not os.path.exists(os.path.join(cache, "data", f"fluid_data_{f:04d}.vdb"))]
    if missing:
        raise RuntimeError(f"bake finished but {len(missing)} cache frames are missing (first {missing[0]})")
    ds = domain.modifiers["Fluid"].domain_settings
    meta = dict(preset=preset, name=p["name"], size=p["size"], res=p["res"], noise=p["noise"], frames=p["frames"], fps=p["fps"],
                store=p["store"], domain_resolution=list(ds.domain_resolution), bake_seconds=round(took, 1),
                result=list(result), ground_z=0.0, centre_xy=(0.0, 0.0))
    with open(os.path.join(root, "meta.json"), "w") as fh:
        json.dump(meta, fh, indent=1)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, f"vol_{p['name']}.blend"))
    print(f"[bake] {preset} {result} {took:.1f}s res {list(ds.domain_resolution)}", flush=True)


def main():
    args = script_args()
    preset = args[0]
    p = dict(PRESETS[preset])
    p["name"] = preset
    # Test overrides (a tagged test bake goes to its own folder and cannot be exported): --res N --noise N --tag T
    for key, cast in (("frames", int), ("res", int), ("noise", int), ("tag", str), ("finger_speed", float),
                      ("puff_speed", float), ("core_speed", float), ("vort", float), ("fvort", float)):
        if f"--{key}" in args:
            p[key] = cast(args[args.index(f"--{key}") + 1])
    if "tag" in p:
        if not re.fullmatch(r"\w+", p["tag"]):
            sys.exit(f"--tag must be letters, digits or _ (got {p['tag']!r})")
        p["name"] = f"{preset}_{p['tag']}"
    elif any(k in p and p[k] != PRESETS[preset][k] for k in ("res", "noise", "frames")) or any(
            f"--{k}" in args for k in ("finger_speed", "puff_speed", "core_speed", "vort", "fvort")):
        sys.exit("test overrides need --tag NAME, so they cannot replace the real cache")
    stages = [a for a in args[1:] if a in ("bake", "preview")] or ["bake", "preview"]
    if "bake" in stages:
        bake(preset, p)
    if "preview" in stages:
        n = p["frames"]
        frames = sorted({max(1, round(n * f)) for f in (0.033, 0.07, 0.11, 0.2, 0.33, 0.5, 0.75, 1.0)})
        render_previews(preset, p, frames)


if __name__ == "__main__":
    main()
