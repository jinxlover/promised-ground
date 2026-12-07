"""B11: Mixamo FBX -> numpy, the only step that needs Blender (-b, CPU only, nothing rendered).

    blender -b --factory-startup --python tools/mixamo/extract_fbx.py -- OUTDIR NNNN [NNNN ...]

NNNN is the file's number in E:/Mixamo/incoming (NNNN__Name.fbx). Writes OUTDIR/NNNN.npz: every Mixamo joint's world matrix
per frame and at rest (Blender's axes, metres), the names without the "mixamorig:" prefix, fps. Files already made are skipped.
The raw FBX files never go into the repo (Mixamo's terms): only the clips converted from them do.
"""
import bpy, glob, os, sys
import numpy as np

INCOMING = r"E:/Mixamo/incoming"
args = sys.argv[sys.argv.index("--") + 1:]
outdir, wanted = args[0], args[1:]
os.makedirs(outdir, exist_ok=True)
for w in wanted:
    out = os.path.join(outdir, f"{int(w):04d}.npz")
    if os.path.exists(out): continue
    found = glob.glob(os.path.join(INCOMING, f"{int(w):04d}__*.fbx"))
    if not found: print("missing", w, flush=True); continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=found[0])
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    act = arm.animation_data.action
    a, b = [int(round(x)) for x in act.frame_range]
    sc = bpy.context.scene
    names = [pb.name.split(":")[-1] for pb in arm.pose.bones]
    mw = np.array(arm.matrix_world)
    rest = np.array([mw @ np.array(bn.matrix_local) for bn in arm.data.bones])
    anim = []
    for fr in range(a, b + 1):
        sc.frame_set(fr)
        anim.append([mw @ np.array(pb.matrix) for pb in arm.pose.bones])
    np.savez(out, names=np.array(names), rest=rest, anim=np.array(anim), fps=sc.render.fps, first=a, source=os.path.basename(found[0]))
    print("wrote", out, len(anim), "frames", flush=True)
