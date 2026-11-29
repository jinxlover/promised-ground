"""Blender review of one motion clip: measurements plus a stick-figure video from two cameras.

    blender -b --factory-startup --python review_blender.py -- --input CLIP.bvh|CLIP.fbx --out DIR --name NAME

Writes DIR/NAME_metrics.json, DIR/NAME_game/####.png (about 40 degrees down, three-quarter view, following
the character) and DIR/NAME_side/####.png (side view at hip height, following). ffmpeg joins them later.

Measurements (all from joint centres in world space, metres, ground at z = 0):
- foot slide: a foot joint is planted when it is within 3 cm of its lowest height in the clip and moving
  slower than 0.5 m/s horizontally; the slide reported is the horizontal distance it still travels while
  planted (sum over each planted run; worst run and mean speed).
- ground penetration: lowest height of any foot/toe joint centre ("ground_penetration_cm") and of any joint at
  all ("lowest_joint_any_cm", "lowest_joint_name"). These are joint centres, not a mesh surface: there is no
  shoe or hand geometry here, so a value near or below 0 means the real mesh would sink in by at least that much.
- jitter: mean and 99th percentile of the second difference (mm per frame^2) and third difference (mm per
  frame^3) of all joint positions.
- travel: pelvis start-to-end distance on the ground, path length, mean speed and pelvis heights.

The whole run (import, measure, render) is stopped by a watchdog after --max-seconds (default 600).
"""

import argparse
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--input", required=True)
    p.add_argument("--out", required=True)
    p.add_argument("--name", required=True)
    p.add_argument("--fps", type=int, default=30)
    p.add_argument("--size", default="960x540")
    p.add_argument("--no-render", action="store_true")
    p.add_argument("--max-seconds", type=int, default=600, help="hard time limit for the whole run")
    p.add_argument("--frames", type=int, default=0, help="use only the first N frames (Unreal bakes add a repeated last frame)")
    return p.parse_args(argv)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_clip(path, fps):
    scene = bpy.context.scene
    scene.render.fps = fps
    ext = os.path.splitext(path)[1].lower()
    if ext == ".bvh":
        bpy.ops.import_anim.bvh(filepath=path, global_scale=1.0, frame_start=0, use_fps_scale=False,
                                update_scene_fps=False, update_scene_duration=True, rotate_mode="NATIVE")
    elif ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path, use_anim=True, ignore_leaf_bones=False,
                                 automatic_bone_orientation=False)
    else:
        raise SystemExit(f"unsupported input {path}")
    arms = [o for o in scene.objects if o.type == "ARMATURE"]
    if len(arms) != 1:
        raise SystemExit(f"expected one armature, found {len(arms)}")
    arm = arms[0]
    for o in list(scene.objects):
        if o.type == "MESH":
            bpy.data.objects.remove(o, do_unlink=True)
    action = arm.animation_data.action if arm.animation_data else None
    if action is None:
        raise SystemExit("no animation on the armature")
    f0, f1 = (int(round(v)) for v in action.frame_range)
    scene.frame_start, scene.frame_end = f0, f1
    return arm, f0, f1


def sample(arm, f0, f1):
    scene = bpy.context.scene
    names = [b.name for b in arm.pose.bones]
    out = np.zeros((f1 - f0 + 1, len(names), 3))
    for i, f in enumerate(range(f0, f1 + 1)):
        scene.frame_set(f)
        mw = arm.matrix_world
        for j, pb in enumerate(arm.pose.bones):
            out[i, j] = (mw @ pb.head)[:]
    return names, out


def find(names, *keys, side=None):
    for key in keys:
        for i, n in enumerate(names):
            low = n.lower()
            if key in low and (side is None or low.startswith(side) or f"_{side[0]}" in low or side in low):
                return i
    return None


def runs(mask):
    out, start = [], None
    for i, m in enumerate(mask):
        if m and start is None:
            start = i
        if not m and start is not None:
            out.append((start, i - 1))
            start = None
    if start is not None:
        out.append((start, len(mask) - 1))
    return out


def measure(names, P, fps):
    T = P.shape[0]
    floor = 0.0  # both routes put the ground at z = 0; toe joint centres sit about 2 cm above the sole
    feet = {}
    for side in ("left", "right"):
        cand = [i for i, n in enumerate(names) if n.lower().startswith(side) and
                any(k in n.lower() for k in ("foot", "toe", "ankle", "ball"))]
        feet[side] = cand
    result = {"frames": T, "seconds": T / fps, "floor_frame0_m": round(floor, 4), "feet": {}}
    worst_slide = 0.0
    for side, idx in feet.items():
        for j in idx:
            h = P[:, j, 2]
            v = np.zeros(T)
            v[1:] = np.linalg.norm(np.diff(P[:, j, :2], axis=0), axis=1) * fps
            planted = (h < h.min() + 0.03) & (v < 0.5)
            slides = []
            for a, b in runs(planted):
                if b > a:
                    slides.append(float(np.sum(np.linalg.norm(np.diff(P[a:b + 1, j, :2], axis=0), axis=1))))
            planted_frames = int(planted.sum())
            total = float(sum(slides))
            rec = {
                "min_height_above_floor_cm": round((h.min() - floor) * 100, 2),
                "planted_frames": planted_frames,
                "slide_total_cm": round(total * 100, 2),
                "slide_worst_run_cm": round(max(slides) * 100, 2) if slides else 0.0,
                "slide_mean_speed_cm_s": round(total / max(planted_frames, 1) * fps * 100, 2),
            }
            worst_slide = max(worst_slide, rec["slide_worst_run_cm"])
            result["feet"][names[j]] = rec
    acc = P[2:] - 2 * P[1:-1] + P[:-2]
    acc_mag = np.linalg.norm(acc, axis=2) * 1000
    jerk = np.linalg.norm(P[3:] - 3 * P[2:-1] + 3 * P[1:-2] - P[:-3], axis=2) * 1000
    result["jitter"] = {
        "accel_mean_mm_per_frame2": round(float(acc_mag.mean()), 3),
        "accel_p99_mm_per_frame2": round(float(np.percentile(acc_mag, 99)), 3),
        "jerk_mean_mm_per_frame3": round(float(jerk.mean()), 3),
        "jerk_p99_mm_per_frame3": round(float(np.percentile(jerk, 99)), 3),
    }
    hips = find(names, "hips", "pelvis")
    if hips is None:
        hips = 0
    hp = P[:, hips, :2]
    path = float(np.sum(np.linalg.norm(np.diff(hp, axis=0), axis=1)))
    disp = float(np.linalg.norm(hp[-1] - hp[0]))
    result["travel"] = {
        "hips_joint": names[hips],
        "start_to_end_m": round(disp, 3),
        "path_length_m": round(path, 3),
        "mean_speed_m_s": round(path / (T / fps), 3),
        "hips_height_start_m": round(float(P[0, hips, 2] - floor), 3),
        "hips_height_end_m": round(float(P[-1, hips, 2] - floor), 3),
        "hips_height_min_m": round(float(P[:, hips, 2].min() - floor), 3),
    }
    all_feet = [j for v in feet.values() for j in v]
    if all_feet:
        result["ground_penetration_cm"] = round(float((P[:, all_feet, 2].min() - floor) * 100), 2)
        result["worst_planted_slide_run_cm"] = round(worst_slide, 2)
    lowest_any = float(P[:, :, 2].min() - floor)
    result["lowest_joint_any_cm"] = round(lowest_any * 100, 2)
    result["lowest_joint_name"] = names[int(np.argmin(P[:, :, 2].min(axis=0)))]
    return result, hips, floor


def material(name, rgb):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1.0)
    return m


def build_stick_figure(arm, names, floor):
    """Stick figure driven by constraints: a ball on every joint (Copy Location to the bone head) and a rod
    from each joint to its parent (Copy Location + Stretch To). Exact, and independent of bone rolls."""
    scene = bpy.context.scene
    mats = {"L": material("left", (0.85, 0.25, 0.2)), "R": material("right", (0.2, 0.45, 0.9)),
            "C": material("centre", (0.85, 0.85, 0.8))}

    def tag(name):
        low = name.lower()
        if low.startswith("left") or low.startswith("l_"):
            return "L"
        if low.startswith("right") or low.startswith("r_"):
            return "R"
        return "C"

    def make_mesh(kind, radius):
        import bmesh
        bm = bmesh.new()
        if kind == "ball":
            bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=radius)
        else:  # rod along +Y from 0 to 1
            mat = Matrix.Translation((0, 0.5, 0)) @ Matrix.Rotation(math.radians(90), 4, "X")
            bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=radius, radius2=radius, depth=1.0,
                                  matrix=mat)
        me = bpy.data.meshes.new(kind)
        bm.to_mesh(me)
        bm.free()
        return me

    ball, head_ball, rod = make_mesh("ball", 0.03), make_mesh("ball", 0.11), make_mesh("rod", 0.018)
    for bone in arm.data.bones:
        low = bone.name.lower()
        is_head = low == "head" or (low.endswith("head") and "end" not in low)
        b = bpy.data.objects.new("J_" + bone.name, (head_ball if is_head else ball).copy())
        b.data.materials.append(mats[tag(bone.name)])
        scene.collection.objects.link(b)
        c = b.constraints.new("COPY_LOCATION")
        c.target, c.subtarget, c.head_tail = arm, bone.name, 0.0
        if bone.parent is None:
            continue
        r = bpy.data.objects.new("R_" + bone.name, rod.copy())
        r.data.materials.append(mats[tag(bone.name)])
        scene.collection.objects.link(r)
        c = r.constraints.new("COPY_LOCATION")
        c.target, c.subtarget, c.head_tail = arm, bone.parent.name, 0.0
        s = r.constraints.new("STRETCH_TO")
        s.target, s.subtarget, s.head_tail = arm, bone.name, 0.0
        s.rest_length = 1.0
        s.volume = "NO_VOLUME"


def build_ground(floor, centre):
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=41, y_subdivisions=41, size=20.0,
                                    location=(centre[0], centre[1], floor))
    grid = bpy.context.active_object
    grid.data.materials.append(material("ground", (0.55, 0.58, 0.6)))
    wire = grid.copy()
    wire.data = grid.data.copy()
    bpy.context.scene.collection.objects.link(wire)
    wire.location.z += 0.002
    m = wire.modifiers.new("Wire", "WIREFRAME")
    m.thickness = 0.012
    wire.data.materials.clear()
    wire.data.materials.append(material("lines", (0.3, 0.32, 0.35)))


def follow_target(P, hips, floor, fps):
    hp = P[:, hips, :2]
    k = max(1, fps // 2)
    pad = np.pad(hp, ((k, k), (0, 0)), mode="edge")
    kernel = np.ones(2 * k + 1) / (2 * k + 1)
    sm = np.stack([np.convolve(pad[:, a], kernel, mode="valid") for a in range(2)], axis=1)
    target = bpy.data.objects.new("Follow", None)
    bpy.context.scene.collection.objects.link(target)
    f0 = bpy.context.scene.frame_start
    for i in range(len(sm)):
        target.location = (sm[i, 0], sm[i, 1], floor + 0.8)
        target.keyframe_insert("location", frame=f0 + i)
    return target, sm


def add_camera(name, target, offset, lens):
    cam_data = bpy.data.cameras.new(name)
    cam_data.lens = lens
    cam = bpy.data.objects.new(name, cam_data)
    bpy.context.scene.collection.objects.link(cam)
    cam.parent = target
    cam.location = offset
    c = cam.constraints.new("TRACK_TO")
    c.target = target
    c.track_axis = "TRACK_NEGATIVE_Z"
    c.up_axis = "UP_Y"
    return cam


def render_views(out_dir, name, size, target, travel_dir):
    scene = bpy.context.scene
    w, h = (int(v) for v in size.split("x"))
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.show_shadows = True
    scene.display.shading.show_cavity = False
    scene.render.resolution_x, scene.render.resolution_y = w, h
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    world = bpy.data.worlds.new("W")
    scene.world = world
    world.color = (0.12, 0.13, 0.15)
    fwd = Vector((travel_dir[0], travel_dir[1], 0.0)).normalized()
    side = Vector((-fwd.y, fwd.x, 0.0))
    # Game-like: 40 degrees down, looking from the front-right three-quarter, about 7 m away.
    dist, pitch = 7.0, math.radians(40)
    horiz = (fwd * 0.6 + side * 0.8).normalized()
    game_off = horiz * dist * math.cos(pitch) + Vector((0, 0, dist * math.sin(pitch)))
    views = {
        "game": add_camera("CamGame", target, game_off, 70),
        "side": add_camera("CamSide", target, side * 6.0 + Vector((0, 0, 0.1)), 45),
    }
    for view, cam in views.items():
        scene.camera = cam
        scene.render.filepath = os.path.join(out_dir, f"{name}_{view}", "")
        bpy.ops.render.render(animation=True)


def main():
    args = parse_args()
    import threading

    def _expire():
        print("review_blender: time limit reached, exiting", flush=True)
        os._exit(3)

    timer = threading.Timer(args.max_seconds, _expire)
    timer.daemon = True
    timer.start()
    os.makedirs(args.out, exist_ok=True)
    clear_scene()
    arm, f0, f1 = import_clip(args.input, args.fps)
    if args.frames:
        f1 = min(f1, f0 + args.frames - 1)
        bpy.context.scene.frame_end = f1
    names, P = sample(arm, f0, f1)
    metrics, hips, floor = measure(names, P, args.fps)
    metrics["input"] = args.input
    metrics["bones"] = names
    with open(os.path.join(args.out, f"{args.name}_metrics.json"), "w", encoding="utf-8") as f:
        json.dump(metrics, f, indent=2)
    print("METRICS " + json.dumps({k: v for k, v in metrics.items() if k != "bones"}))
    if args.no_render:
        return
    target, sm = follow_target(P, hips, floor, args.fps)
    d = sm[-1] - sm[0]
    if np.linalg.norm(d) < 0.5:
        # Hardly travels (e.g. going prone): use the pelvis-to-toes facing on frame 0 instead.
        lt = find(names, "toe", side="left")
        d = (P[0, lt, :2] - P[0, hips, :2]) if lt is not None else np.array([0.0, 1.0])
    build_ground(floor, sm[0])
    build_stick_figure(arm, names, floor)
    render_views(args.out, args.name, args.size, target, d)


if __name__ == "__main__":
    main()
