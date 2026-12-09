"""v0.1.5 (v015-fp): close stills of a man's first-person arms and weapon in his aim pose, in his own textures, from beside them (Blender, CPU, a minute).
For looking at the hands and the weapon's shapes between game captures; the game's own captures (tools/fpcompare.smoke.txt) are what is judged.

    python tools/run.py --max 10 -- E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/humans/preview_fp.py -- --kind soldier_rifle --out DIR [--clip aim --frac 0]
"""
import math, os, sys
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.dirname(HERE))
import build_soldier_1944 as S  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))


def material(name, model):
    """The game's own Diffuse of a material's set (own.<set> of the body, own.<set>@<weapon>), on a plain shader."""
    set_, _, other = name[4:].partition("@"); body = model.split(".")[0]; folder = os.path.join(ROOT, "assets", "textures", "models", other or body, set_)
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    if os.path.exists(os.path.join(folder, "Diffuse.png")):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(folder, "Diffuse.png")); nt.links.new(t.outputs[0], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.6; b.inputs["Metallic"].default_value = 0.5 if set_ in ("gun", "steel") else 0.0
    return m


def main():
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; get = lambda f, d: a[a.index(f) + 1] if f in a else d  # noqa: E731
    kind, out, clip, frac = get("--kind", "soldier_rifle"), get("--out", r"E:\Dirtside-data\v015-fp\preview"), get("--clip", "aim"), float(get("--frac", "0"))
    os.makedirs(out, exist_ok=True); S.common.reset_scene() if hasattr(S, "common") else None
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    cam = S.render_setup(); sc = bpy.context.scene; sc.cycles.samples = 24
    bpy.data.objects["ground"].location.z = -1.0
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", kind + ".fp.glb"), bone_heuristic="TEMPERANCE")
    made = [o for o in bpy.data.objects if o not in before]; rig = next(o for o in made if o.type == "ARMATURE")
    for o in made:
        if o.type != "MESH": continue
        o.hide_render = o.name.split(".")[0] != "LOD0"
        for i, slot in enumerate(o.material_slots):
            if slot.material: o.material_slots[i].material = material(slot.material.name, kind)
    body = kind if kind in ("soldier_rifle", "soldier_gunner", "soldier_flame", "soldier_sergeant") else "soldier_rifle"
    S.pose_rig(rig, S.clip_skin_matrices(f"{body}_{clip}", frac))
    # The weapon's grip, from the Rifle bone, is where the shots look.
    pb = rig.pose.bones.get("Rifle"); grip = rig.matrix_world @ pb.head if pb else Vector((0.3, 0, 1.3))
    # From the eye, as HeldView puts the weapon (steer.json held: hip, eyeRelief, viewFov; the hip turn left out): the weapon's frame is its Rifle bone's.
    import json
    h = json.load(open(os.path.join(ROOT, "data", "battle", "steer.json")))["steer"]["held"]; Rw = rig.matrix_world @ pb.matrix if pb else Matrix.Identity(4)
    fb = json.load(open(os.path.join(ROOT, "assets", "models", kind + ".fp.body.json"))); own = "held" in fb  # v0.1.6 (fp): the launcher's tube: held.tubeHip, its own sights
    hip = h["tubeHip"] if own else h["hip"]; rear = fb.get("sight", [0, -0.012, 0.094])
    G2B = Matrix(((1, 0, 0), (0, 0, -1), (0, 1, 0)))  # the weapon frame's axes in Blender (x right, y along the bore, z up) are the bone's own
    for name, local in (("y_eye_hip", Vector((-hip[0], -hip[2], -hip[1]))), ("z_eye_sights", Vector((rear[0], rear[1] - h["eyeRelief"], rear[2])))):
        cam.location = Rw @ local; fwd = (Rw.to_3x3() @ Vector((0, 1, 0))).normalized(); up = (Rw.to_3x3() @ Vector((0, 0, 1))).normalized()
        cam.rotation_euler = fwd.to_track_quat("-Z", "Y").to_euler(); cam.data.sensor_fit = "VERTICAL"; cam.data.angle_y = math.radians(h["viewFov"]); cam.data.clip_start = 0.01
        sc.render.resolution_x, sc.render.resolution_y = 1280, 720; sc.render.filepath = os.path.join(out, f"{kind}_{clip}_{name}.png"); bpy.ops.render.render(write_still=True)
    cam.data.sensor_fit = "AUTO"
    for name, az, el, dist in (("a_right_side", -30, 10, 0.55), ("b_left_side", 160, 15, 0.55), ("c_over_shoulder", 200, 35, 0.6), ("d_below", -80, -25, 0.5), ("e_front", 90, 10, 0.8)):
        S.shoot(cam, os.path.join(out, f"{kind}_{clip}_{name}.png"), grip, az, el, dist, res=(900, 600), lens=35); bpy.ops.render.render(write_still=True)
    sys.stdout.flush(); os._exit(0)


main()
