"""v0.1.6 (v016-fp): stills of the launcher with his tube on his shoulder, as the crowd draws him (his body in a tube clip, held_tube on the Rifle joint as
CrowdPart.Props places it). For checking the shoulder carry between game captures; the game's own captures (tools/fpcompare.smoke.txt) are what is judged.

    python tools/run.py --max 10 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/humans/preview_tube.py -- --out DIR [--clips tube_aim,tube_walk] [--frac 0.3]
"""
import math, os, struct, sys
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.dirname(HERE))
import build_soldier_1944 as S  # noqa: E402
import suit_paint  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
TUBE_BACK = 0.10  # CrowdPart.TubeBack, mixamo_clips.TUBE_BACK


def rifle_world(clip, frac):
    """The Rifle joint's game-space matrix at a fraction of the clip (the game's decoding)."""
    names, parents, ibm, rest_t = S.shipped_skin(); cn, cp, root, quats = S.read_wlanim(os.path.join(ROOT, "assets", "anim", clip + ".wlanim"))
    t = int(round(frac * (len(root) - 1))); G = {}
    for k, name in enumerate(names):
        q = quats[t, cn.index(name)] if name in cn else np.array([0, 0, 0, 1.0]); m = np.eye(4); m[:3, :3] = S.quat_to_mat(q); p = parents[k]
        m[:3, 3] = root[t] if p < 0 else rest_t[k]; G[k] = m if p < 0 else G[p] @ m
    return G[names.index("Rifle")]


def main():
    a = sys.argv[sys.argv.index("--") + 1:]; get = lambda f, d: a[a.index(f) + 1] if f in a else d  # noqa: E731
    out = get("--out", r"E:\Dirtside-data\v016-fp\stills"); clips = get("--clips", "tube_aim,tube_idle,tube_walk,tube_run,tube_fire,tube_reload,tube_kneel_aim,tube_crouch_walk,tube_prone_aim").split(",")
    frac = float(get("--frac", "0.3")); os.makedirs(out, exist_ok=True)
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    cam = S.render_setup(); sc = bpy.context.scene; sc.cycles.samples = 16
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", "soldier_rifle.glb"), bone_heuristic="TEMPERANCE")
    made = [o for o in bpy.data.objects if o not in before]; rig = next(o for o in made if o.type == "ARMATURE"); mat = suit_paint.review_mat("soldier_rifle")
    for o in made:
        if o.type != "MESH": continue
        o.hide_render = not o.name.startswith("LOD0"); o.data.materials.clear(); o.data.materials.append(mat)
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", "held_tube.glb"))
    tube = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    for o in tube: o.hide_render = not (o.name.startswith("LOD0") or len(tube) == 1)
    GB = np.array(S.GAME_FROM_BL); IB = np.linalg.inv(GB)
    for clip in clips:
        S.pose_rig(rig, S.clip_skin_matrices(f"soldier_rifle_{clip}", frac))
        M = rifle_world(f"soldier_rifle_{clip}", frac); off = np.eye(4); off[1, 3] = -TUBE_BACK; W = IB @ (M @ off) @ GB
        for o in tube: o.parent = None; o.matrix_world = Matrix(W.tolist())
        hips = rig.matrix_world @ rig.pose.bones["Hips"].head; target = Vector((hips.x, hips.y, hips.z + 0.35))
        for view, az, el in (("right", -70, 8), ("front", 20, 10), ("left", 110, 10), ("back", 200, 20)):
            S.shoot(cam, os.path.join(out, f"{clip}_{view}.png"), target, az, el, 3.2, res=(640, 760), lens=50)
    sys.stdout.flush(); os._exit(0)


main()
