"""Cycles CPU previews of a .wlvol, rendered from the bytes the game will load (task 7).

    blender -b --factory-startup --python tools/blender/preview_wlvol.py -- <file.wlvol> <outdir> [--kind blast|smoke]
        [--frames 2,5,9] [--size 640x480] [--samples 32] [--width-m 30]

For each chosen frame it decodes density and temperature (byte/255 * max), writes an OpenVDB file (Blender Z up:
x = game X, y = -game Z, z = game Y), loads it as a Volume object with its pivot (bottom-face centre) at the origin
and renders two views: "game" (the game's camera: 40 degree pitch, 18 degree vertical field of view, view about
30 m wide) and "side" (low and level, for the shape). A 7 m olive block stands 11 m to the side for scale and a
snow-white ground plane takes the shadows. Writes <outdir>/{game,side}_NNN.png and sheet.png.
Look settings only for judging: smoke albedo brown-black for a blast, white for smoke; extinction 9 / m at
density 1; blackbody from the temperature in kelvin.
"""
import math
import os
import struct
import sys
import time

import bpy
import numpy as np
import pyopenvdb as vdb
from mathutils import Vector


def args_after():
    argv = sys.argv
    return argv[argv.index("--") + 1:] if "--" in argv else []


def opt(args, name, default):
    return args[args.index(name) + 1] if name in args else default


def read_header(path):
    with open(path, "rb") as fh:
        head = fh.read(40)
    if head[:4] != b"WLVL":
        raise RuntimeError(f"{path}: not a .wlvol")
    version, dx, dy, dz, frames, fps, voxel, dmax, tmax = struct.unpack("<5I4f", head[4:40])
    return dict(dx=dx, dy=dy, dz=dz, frames=frames, fps=fps, voxel=voxel, dmax=dmax, tmax=tmax)


def frame_arrays(path, h, f):
    n = h["dx"] * h["dy"] * h["dz"] * 2
    mm = np.memmap(path, dtype=np.uint8, mode="r", offset=40 + f * n, shape=(n,))
    a = np.array(mm).reshape(h["dz"], h["dy"], h["dx"], 2)
    d = a[..., 0].astype(np.float32) / 255.0 * h["dmax"]
    t = a[..., 1].astype(np.float32) / 255.0 * h["tmax"]
    return d, t


def to_blender(a):
    """game [Z, Y, X] -> Blender index [x, y, z] with y = -game Z, z = game Y."""
    return np.ascontiguousarray(a[::-1].transpose(2, 0, 1))


def write_vdb(path, h, d, t):
    grids = []
    for name, a in (("density", d), ("temperature", t)):
        g = vdb.FloatGrid()
        g.copyFromArray(to_blender(a), ijk=(0, 0, 0), tolerance=0.0)
        g.name = name
        g.transform = vdb.createLinearTransform(voxelSize=h["voxel"])
        grids.append(g)
    vdb.write(path, grids=grids)


def setup_scene(h, kind, size, samples, width_m):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    bpy.ops.mesh.primitive_plane_add(size=120.0)
    ground = bpy.context.object
    gm = bpy.data.materials.new("snow")
    gm.use_nodes = True
    bsdf = gm.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.82, 0.85, 0.9, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.9
    ground.data.materials.append(gm)
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(11.0, 4.0, 1.1))
    tank = bpy.context.object
    tank.scale = (7.0, 3.4, 2.2)
    tm = bpy.data.materials.new("olive")
    tm.use_nodes = True
    tm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.08, 0.1, 0.05, 1.0)
    tank.data.materials.append(tm)
    bpy.ops.object.light_add(type="SUN", rotation=(math.radians(52), 0.0, math.radians(-35)))
    sun = bpy.context.object
    sun.data.energy = 4.5
    sun.data.angle = math.radians(1.5)
    world = bpy.data.worlds.new("sky")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.6, 0.67, 0.8, 1.0)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.7

    w, hgt = (int(x) for x in size.split("x"))
    scene.render.resolution_x, scene.render.resolution_y = w, hgt
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.volume_bounces = 2
    scene.cycles.volume_step_rate = 0.5
    scene.cycles.volume_max_steps = 1024
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.exposure = 0.6  # snow reads white, as in the game's grade

    mat = bpy.data.materials.new("vol")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")
    pv.inputs["Density"].default_value = 9.0
    pv.inputs["Density Attribute"].default_value = "density"
    pv.inputs["Temperature Attribute"].default_value = "temperature"
    pv.inputs["Temperature"].default_value = 1.0  # the attribute already holds kelvin
    if kind == "smoke":
        pv.inputs["Color"].default_value = (0.92, 0.92, 0.93, 1.0)
        pv.inputs["Blackbody Intensity"].default_value = 0.0
    else:
        pv.inputs["Color"].default_value = (0.13, 0.1, 0.075, 1.0)
        pv.inputs["Blackbody Intensity"].default_value = 5.0
    nt.links.new(pv.outputs["Volume"], out.inputs["Volume"])

    aspect = w / hgt
    cams = {}
    focus = Vector((0.0, 0.0, 4.0))
    fov = math.radians(18.0)
    for name, pitch, yaw, width in (("game", 40.0, -30.0, width_m), ("side", 6.0, 0.0, width_m * 0.9)):
        dist = width / 2 / (math.tan(fov / 2) * aspect)
        p, y = math.radians(pitch), math.radians(yaw)
        back = Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p)))
        cam_data = bpy.data.cameras.new(name)
        cam_data.sensor_fit = "VERTICAL"
        cam_data.angle_y = fov
        cam_data.clip_end = 1000.0
        cam = bpy.data.objects.new("Cam_" + name, cam_data)
        scene.collection.objects.link(cam)
        cam.location = focus + back * dist
        cam.rotation_euler = (focus - cam.location).to_track_quat("-Z", "Y").to_euler()
        cams[name] = cam
    return mat, cams


def contact_sheet(paths, cols, out):
    imgs = []
    for path in paths:
        im = bpy.data.images.load(path)
        w, h = im.size
        imgs.append(np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4))
        bpy.data.images.remove(im)
    h, w = imgs[0].shape[:2]
    rows = (len(imgs) + cols - 1) // cols
    sheet = np.ones((rows * h, cols * w, 4), dtype=np.float32)
    for i, a in enumerate(imgs):
        r, c = divmod(i, cols)
        y0 = (rows - 1 - r) * h
        sheet[y0:y0 + h, c * w:(c + 1) * w] = a
    img = bpy.data.images.new("sheet", cols * w, rows * h, alpha=True)
    img.pixels = sheet.ravel()
    img.filepath_raw = out
    img.file_format = "PNG"
    img.save()


def main():
    args = args_after()
    path, outdir = args[0], args[1]
    kind = opt(args, "--kind", "smoke" if "smoke" in os.path.basename(path) else "blast")
    h = read_header(path)
    frames = [int(x) for x in opt(args, "--frames", "2,5,9,17,29,44,67,89").split(",")]
    frames = [f for f in frames if f < h["frames"]]
    os.makedirs(outdir, exist_ok=True)
    vdbdir = os.path.join(outdir, "vdb")
    os.makedirs(vdbdir, exist_ok=True)
    mat, cams = setup_scene(h, kind, opt(args, "--size", "640x480"), int(opt(args, "--samples", "32")),
                           float(opt(args, "--width-m", "30")))
    scene = bpy.context.scene
    rendered = {name: [] for name in cams}
    for f in frames:
        d, t = frame_arrays(path, h, f)
        vpath = os.path.join(vdbdir, f"f{f:03d}.vdb")
        write_vdb(vpath, h, d, t)
        vol = bpy.data.volumes.new(f"v{f}")
        vol.filepath = vpath
        obj = bpy.data.objects.new(f"vol{f}", vol)
        scene.collection.objects.link(obj)
        obj.location = (-h["dx"] * h["voxel"] / 2, -h["dz"] * h["voxel"] / 2, 0.0)
        obj.data.materials.append(mat)
        for name, cam in cams.items():
            scene.camera = cam
            out = os.path.join(outdir, f"{name}_{f:03d}.png")
            scene.render.filepath = out
            t0 = time.time()
            bpy.ops.render.render(write_still=True)
            print(f"[preview] {out} {time.time() - t0:.1f}s", flush=True)
            rendered[name].append(out)
        bpy.data.objects.remove(obj)
        bpy.data.volumes.remove(vol)
    contact_sheet(rendered["game"] + rendered["side"], len(frames), os.path.join(outdir, "sheet.png"))
    print(f"[preview] sheet {os.path.join(outdir, 'sheet.png')}", flush=True)


if __name__ == "__main__":
    main()
