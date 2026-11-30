"""Review stills for the 1944 weapons (Task 5 builder W): close views of each weapon and weapons in the shipped
soldier's hands on clip frames, plus a launcher-to-head clearance figure. Workbench render, no project files written.

Run: E:\\Blender\\4.2\\blender.exe -b --factory-startup --python tools/blender/preview_weapons_1944.py [-- stage ...]
     stages: close hands clear game (default all).
Out: E:/WinterLine-data/review/1944-weapons/ (default).

Posing: the clip solves in E:/WinterLine-data/motion/retarget/<clip>.npz hold Blender pose matrices P (frames, 29, 4, 4)
in build_soldier.BONES + ["Rifle"] order. Game skin matrix S_j = K @ P_j @ IBM_j (K as export_clips.py), so the
posed Rifle joint in game space is K @ P_rifle and a weapon vertex goes to K @ P_rifle @ hold @ v.
"""
import json
import math
import os
import struct
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import common  # noqa: E402

OUT = r"E:\WinterLine-data\review\1944-weapons"
STAGES = common.script_args() or ["close", "hands", "clear", "game"]
RETARGET = r"E:\WinterLine-data\motion\retarget"
RZ = np.array([[0.0, -1, 0, 0], [1, 0, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]])
YUP = np.array([[1.0, 0, 0, 0], [0, 0, 1, 0], [0, -1, 0, 0], [0, 0, 0, 1]])
K = YUP @ RZ
GAME_TO_BLENDER = np.array([[1.0, 0, 0], [0, 0, -1], [0, 1, 0]])   # glTF/game (x, y, z) -> Blender (x, -z, y)
BONES = ["Hips", "Spine", "Spine1", "Spine2", "Neck", "Head"]
for _s in ("Left", "Right"):
    BONES += [f"{_s}Shoulder", f"{_s}Arm", f"{_s}ForeArm", f"{_s}Hand", f"{_s}HandThumb1", f"{_s}HandIndex1",
              f"{_s}HandIndex2", f"{_s}UpLeg", f"{_s}Leg", f"{_s}Foot", f"{_s}ToeBase"]
ALL = BONES + ["Rifle"]
COLOURS = {"wood": (0.42, 0.26, 0.13), "metal": (0.16, 0.16, 0.17), "tube": (0.30, 0.31, 0.19),
           "shield": (0.33, 0.34, 0.21), "parts": (0.25, 0.26, 0.16), "rocket": (0.27, 0.28, 0.2),
           "rockets": (0.27, 0.28, 0.2), "frame": (0.5, 0.38, 0.24), "body": (0.55, 0.53, 0.48)}


def read_glb(path):
    b = open(path, "rb").read()
    jl = struct.unpack("<I", b[12:16])[0]
    js = json.loads(b[20:20 + jl])
    bin_ = b[20 + jl + 8:]

    def acc(i):
        a = js["accessors"][i]
        v = js["bufferViews"][a["bufferView"]]
        n = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}[a["type"]]
        dt = {5126: np.float32, 5125: np.uint32, 5123: np.uint16, 5121: np.uint8}[a["componentType"]]
        off = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        stride = v.get("byteStride", 0)
        item = np.dtype(dt).itemsize * n
        if stride and stride != item:
            raw = np.frombuffer(bin_, np.uint8, stride * a["count"], off).reshape(a["count"], stride)[:, :item]
            out = np.frombuffer(raw.tobytes(), dt).reshape(a["count"], n)
        else:
            out = np.frombuffer(bin_, dt, a["count"] * n, off).reshape(a["count"], n)
        out = out.astype(np.float64)
        if a.get("normalized"):
            out /= {5121: 255.0, 5123: 65535.0}[a["componentType"]]
        return out
    return js, acc


def load_weapon(name):
    """[(set, verts (N,3) glTF, tris (M,3))] of a weapon glb."""
    js, acc = read_glb(os.path.join(common.MODELS, name + ".glb"))
    out = []
    for m in js["meshes"]:
        for pr in m["primitives"]:
            mat = js["materials"][pr["material"]]["name"]
            out.append((common.own_set(mat) or mat, acc(pr["attributes"]["POSITION"]),
                        acc(pr["indices"]).astype(int).reshape(-1, 3)))
    return out


def load_soldier():
    js, acc = read_glb(os.path.join(common.MODELS, "soldier_skinned.glb"))
    sk = js["skins"][0]
    names = [js["nodes"][j]["name"] for j in sk["joints"]]
    ibm = acc(sk["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
    parts = []
    for m in js["meshes"]:
        for pr in m["primitives"]:
            a = pr["attributes"]
            parts.append((acc(a["POSITION"]), acc(a["JOINTS_0"]).astype(int), acc(a["WEIGHTS_0"]),
                          acc(pr["indices"]).astype(int).reshape(-1, 3)))
    return names, ibm, parts


def pose_soldier(sold, P):
    """Posed body in game space with the old rifle removed; also the head-region triangles."""
    names, ibm, parts = sold
    S = np.array([K @ P[ALL.index(n)] @ ibm[k] for k, n in enumerate(names)])
    ir, ih, ineck = names.index("Rifle"), names.index("Head"), names.index("Neck")
    verts, tris, head = [], [], []
    base = 0
    for pos, J, W, T in parts:
        hom = np.c_[pos, np.ones(len(pos))]
        posed = np.zeros((len(pos), 3))
        for c in range(4):
            posed += W[:, c:c + 1] * np.einsum("nab,nb->na", S[J[:, c]], hom)[:, :3]
        rifle_w = np.where(J == ir, W, 0).sum(1)
        head_w = np.where((J == ih) | (J == ineck), W, 0).sum(1)
        keep = rifle_w < 0.5
        tk = T[keep[T].all(1)]
        verts.append(posed)
        tris.append(tk + base)
        head.append(T[(head_w[T] > 0.5).all(1) & keep[T].all(1)] + base)
        base += len(pos)
    return np.concatenate(verts), np.concatenate(tris), np.concatenate(head)


def hold_matrix(data):
    h = data.get("hold_offset", {})
    t = h.get("translation", [0, 0, 0])
    r = [math.radians(a) for a in h.get("rotation_xyz_deg", [0, 0, 0])]
    m = Matrix.Translation(t) @ Matrix.Rotation(r[2], 4, "Z") @ Matrix.Rotation(r[1], 4, "Y") @ Matrix.Rotation(r[0], 4, "X")
    return np.array(m)


def make_obj(name, verts_game, tris, colour, matrix_game=None, convert=True):
    v = np.asarray(verts_game, float)
    if matrix_game is not None:
        v = (np.c_[v, np.ones(len(v))] @ matrix_game.T)[:, :3]
    vb = v @ GAME_TO_BLENDER.T if convert else v
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vb.tolist(), [], tris.tolist())
    mesh.update()
    mat = bpy.data.materials.new(name + "_m")
    mat.diffuse_color = (*colour, 1.0)
    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def scene_setup(res=(1200, 700)):
    common.reset_scene()
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "MATERIAL"
    sc.display.shading.show_cavity = True
    sc.display.shading.show_shadows = True
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.film_transparent = False
    sc.world = bpy.data.worlds.new("w")
    sc.world.color = (0.75, 0.78, 0.82)
    sc.display.render_aa = "8"
    return sc


def camera(loc, target, ortho=None, lens=50):
    cam = bpy.data.cameras.new("cam")
    if ortho:
        cam.type = "ORTHO"
        cam.ortho_scale = ortho
    cam.lens = lens
    cam.clip_start = 0.01
    cam.clip_end = 200
    obj = bpy.data.objects.new("cam", cam)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = Vector(loc)
    d = Vector(target) - Vector(loc)
    obj.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = obj
    return obj


def render(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("[preview] wrote", path)


def ground(z=0.0, size=40):
    make_obj("ground", [[-size, z, -size], [size, z, -size], [size, z, size], [-size, z, size]],
             np.array([[0, 1, 2], [0, 2, 3]]), (0.9, 0.92, 0.95))


def close_views(name):
    data = json.load(open(os.path.join(common.MODELS, name + ".weapon.json")))
    prims = load_weapon(name)
    lo, hi = np.array(data["dimensions"]["bounds_min"]), np.array(data["dimensions"]["bounds_max"])
    c = (lo + hi) / 2
    length = float(max(hi - lo))
    views = {"right": (c + np.array([1.0, 0, 0]) * 3, None), "left": (c + np.array([-1.0, 0, 0]) * 3, None),
             "three_quarter": (c + np.array([0.9, -0.9, 0.6]) * length * 1.1, None),
             "front": (c + np.array([0.35, 1.0, 0.25]) * length * 0.9, None)}
    if data["kind"] == "carried":
        views = {"side": (c + np.array([0.0, 0, 1.0]) * 3, None), "back": (c + np.array([-1.0, 0, 0]) * 3, None),
                 "three_quarter": (c + np.array([-0.9, 0.5, 0.9]) * length * 1.6, None)}
    conv = data["kind"] == "carried"
    for view, (eye, _) in views.items():
        scene_setup()
        for s, v, t in prims:
            make_obj(f"{name}_{s}", v, t, COLOURS.get(s, (0.5, 0.5, 0.5)), convert=conv)
        # Held weapons and the rocket are modelled Z up (shown as they are); the pack is in game space (Y up).
        eye_b = GAME_TO_BLENDER @ eye if conv else eye
        tgt_b = GAME_TO_BLENDER @ c if conv else c
        if view in ("right", "left", "side", "back"):
            camera(eye_b, tgt_b, ortho=length * 1.08)
        else:
            camera(eye_b, tgt_b, lens=50)
        render(os.path.join(OUT, f"{name}_{view}.png"))


def in_hands(sold, weapon, clip, frame, extra=(), tag=""):
    data = json.load(open(os.path.join(common.MODELS, weapon + ".weapon.json")))
    P = np.load(os.path.join(RETARGET, clip + ".npz"))["P"]
    frame = min(frame, len(P) - 1)
    verts, tris, head = pose_soldier(sold, P[frame])
    G = K @ P[frame][ALL.index("Rifle")] @ hold_matrix(data)
    prims = load_weapon(weapon)
    scene_setup((1000, 1000))
    ground()
    make_obj("body", verts, tris, COLOURS["body"])
    for s, v, t in prims:
        make_obj(f"w_{s}", v, t, COLOURS.get(s, (0.5, 0.5, 0.5)), G)
    for e_name, e_mat in extra:
        for s, v, t in load_weapon(e_name):
            make_obj(f"e_{s}", v, t, COLOURS.get(s, (0.5, 0.5, 0.5)), e_mat(P[frame]))
    hips = (K @ P[frame][0])[:3, 3]
    tgt = hips + np.array([0, 0.25, 0])
    eye = tgt + np.array([1.8, 0.5, 1.6])      # game space: front +X, up +Y, right +Z (front right, a bit above)
    camera(GAME_TO_BLENDER @ eye, GAME_TO_BLENDER @ tgt, lens=45)
    render(os.path.join(OUT, f"hands_{weapon}_{clip}{tag}.png"))
    eye = tgt + np.array([-0.4, 0.9, -1.6])    # from the left, behind (sees the head against the tube)
    camera(GAME_TO_BLENDER @ eye, GAME_TO_BLENDER @ tgt, lens=45)
    render(os.path.join(OUT, f"hands_{weapon}_{clip}{tag}_left.png"))


def clip_clearance(sold, weapon, clip):
    data = json.load(open(os.path.join(common.MODELS, weapon + ".weapon.json")))
    P = np.load(os.path.join(RETARGET, clip + ".npz"))["P"]
    """How far right of the clip's rifle line (Rifle joint +X) the tube axis must sit to clear the head, neck and
    helmet vertices (shipped shell) by 1 cm, worst frame; and the gap with the current hold offset."""
    tz, tr = data["points"]["muzzle"][2], 0.0465
    y0, y1 = data["dimensions"]["bounds_min"][1], data["dimensions"]["bounds_max"][1]
    hx = data["hold_offset"]["translation"][0]
    need, worst_f = -1.0, -1
    for f in range(0, len(P), 2):
        verts, tris, head = pose_soldier(sold, P[f])
        G = K @ P[f][ALL.index("Rifle")]
        h = verts[np.unique(head)]
        loc = (np.c_[h, np.ones(len(h))] @ np.linalg.inv(G).T)[:, :3]
        loc = loc[(loc[:, 1] > y0) & (loc[:, 1] < y1)]
        dz = np.abs(loc[:, 2] - tz)
        band = dz < tr + 0.01
        if band.any():
            req = float((loc[band, 0] + np.sqrt(np.maximum((tr + 0.01) ** 2 - dz[band] ** 2, 0))).max())
            if req > need:
                need, worst_f = req, f
    return {"tube_x_needed_m": round(need, 3), "hold_x_m": hx, "clears": hx >= need, "worst_frame": worst_f}


def game_view(sold):
    """Three soldiers at roughly the strategy camera's distance: M1, Kar98k, Panzerschreck (kneel_aim)."""
    scene_setup((1200, 700))
    ground()
    for i, (weapon, clip, fr) in enumerate((("weapon_m1", "idle_ready", 0), ("weapon_kar98k", "kneel_aim", 0),
                                            ("weapon_rpzb54", "kneel_aim", 0), ("weapon_rpzb54", "run", 6))):
        data = json.load(open(os.path.join(common.MODELS, weapon + ".weapon.json")))
        P = np.load(os.path.join(RETARGET, clip + ".npz"))["P"]
        verts, tris, _ = pose_soldier(sold, P[fr])
        off = np.array([0, 0, i * 1.6])
        root = (K @ P[fr][0])[:3, 3] * np.array([1, 0, 1])
        make_obj(f"body{i}", verts - root + off, tris, COLOURS["body"])
        G = K @ P[fr][ALL.index("Rifle")] @ hold_matrix(data)
        T = np.eye(4)
        T[:3, 3] = off - root
        for s, v, t in load_weapon(weapon):
            make_obj(f"w{i}_{s}", v, t, COLOURS.get(s, (0.5, 0.5, 0.5)), T @ G)
    tgt = np.array([0, 0.8, 2.4])
    eye = tgt + np.array([9.0, 9.0, 4.0])
    camera(GAME_TO_BLENDER @ eye, GAME_TO_BLENDER @ tgt, lens=50)
    render(os.path.join(OUT, "game_view_lineup.png"))


def main():
    os.makedirs(OUT, exist_ok=True)
    if "close" in STAGES:
        for name in ("weapon_m1", "weapon_kar98k", "weapon_rpzb54", "weapon_rpzb54_rocket", "weapon_rpzb54_rocket_pair"):
            close_views(name)
    sold = load_soldier()
    if "hands" in STAGES:
        in_hands(sold, "weapon_m1", "kneel_aim", 0)
        in_hands(sold, "weapon_kar98k", "idle_ready", 0)
        in_hands(sold, "weapon_rpzb54", "kneel_aim", 0)
        in_hands(sold, "weapon_rpzb54", "idle_ready", 0)
        in_hands(sold, "weapon_rpzb54", "run", 6)
    if "clear" in STAGES:
        report = {}
        for clip in ("kneel_aim", "kneel_fire", "idle_ready", "crouch_walk", "run"):
            report[clip] = clip_clearance(sold, "weapon_rpzb54", clip)
            print("[preview] rpzb54 head clearance", clip, report[clip])
        with open(os.path.join(OUT, "rpzb54_head_clearance.json"), "w") as f:
            json.dump(report, f, indent=1)
    if "game" in STAGES:
        game_view(sold)


if __name__ == "__main__":
    main()
