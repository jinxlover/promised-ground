"""Soldier animation clips (stage 2, task 2): retarget Kimodo BVH onto SoldierRig, export the skinned soldier and the
.wlanim clips, check them, and render review videos.

    blender -b --factory-startup --disable-autoexec E:\\WinterLine-data\\blender\\soldier.blend \\
        --python tools/blender/export_clips.py -- STAGE [--clip NAME ...] [--force] [--max-seconds N]

STAGE
    solve    retarget each clip (tools/motion/clips.json) -> E:\\WinterLine-data\\motion\\retarget\\<clip>.npz
    export   skinned soldier glbs + assets/anim/<clip>.wlanim for every solved clip, then the checks. Exit 1 if
             any clip fails a check (its .wlanim is not written; the failures are printed and in checks.json).
    render   skinned review frames (game camera 40 degrees down + side view) and <clip>.mp4 in
             E:\\WinterLine-data\\motion\\review\\clips\\; `reel` joins them into review\\all_clips.mp4.
    sheet    a small contact sheet per clip (to choose between attempts quickly).
Every stage skips work whose output exists unless --force, so a cut-off run resumes. soldier.blend is never saved.

The skinned soldier: SoldierMesh plus the rifle, skinned to SoldierRig's 33 bones plus "Rifle" (child of LeftHand,
rigid to it: the left hand holds the handguard, the right hand is solved to the pistol grip in every frame).

Checks (each fails the export):
- planted-foot slide < 3 cm: every boot vertex that is within 1 cm of the ground moves less than 3 cm horizontally
  for as long as it stays there (independent of the contact labels used to lock the feet);
- no vertex (soldier or rifle) more than 3 cm below the ground;
- rifle clips: both palms within 5 cm of their grips on every frame where that hand holds the rifle;
- loops: on every bone, frame 1 differs from the constant-velocity continuation across the seam by < 5 degrees
  (the closing frame repeats frame 0, so the check is on the motion's continuity, not on equality);
- the .wlanim, decoded with the game's rules (AnimClip / Pose / Skeleton) and skinned with the glb's own inverse
  bind matrices and weights, matches Blender's skinning within 1 mm.
"""
import json
import math
import os
import struct
import subprocess
import sys
import threading

import bpy
import numpy as np
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import common  # noqa: E402
import retarget as rt  # noqa: E402
from build_soldier import BONES, FACTIONS  # noqa: E402

MOTION = r"E:\WinterLine-data\motion"
RETARGET_DIR = os.path.join(MOTION, "retarget")
REVIEW_DIR = os.path.join(MOTION, "review", "clips")
REFERENCE = os.path.join(MOTION, "reference", "soma30_reference.json")
ANIM_DIR = os.path.join(common.ASSETS, "anim")
CLIPS_JSON = os.path.join(common.PROJECT, "tools", "motion", "clips.json")
ALL_BONES = BONES + ["Rifle"]

# Blender armature space -> game model space (front +X, up +Y, right +Z): turn the rig to face +X (Rz +90), then
# glTF's Y-up swizzle (x, y, z) -> (x, z, -y).
RZ = np.array([[0.0, -1, 0, 0], [1, 0, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]])
YUP = np.array([[1.0, 0, 0, 0], [0, 0, 1, 0], [0, -1, 0, 0], [0, 0, 0, 1]])
K = YUP @ RZ

SLIDE_LIMIT, GROUND_LIMIT, GRIP_LIMIT, SEAM_LIMIT_DEG, MATCH_LIMIT = 0.03, 0.03, 0.05, 5.0, 0.001
TOUCH = 0.01


def log(*a):
    print("[clips]", *a, flush=True)


def watchdog(seconds):
    def _expire():
        log(f"time limit {seconds}s reached, exiting")
        os._exit(3)
    t = threading.Timer(seconds, _expire)
    t.daemon = True
    t.start()


# ------------------------------------------------------------------------------------------------ scene setup

def setup():
    """Rig + skinned mesh with the rifle joined and skinned to a new Rifle bone. Returns (arm, mesh, rig)."""
    common_names = [o.name for o in bpy.data.objects if o.name.startswith("soldier_")]
    for n in common_names:
        bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
    arm = bpy.data.objects["SoldierRig"]
    mesh = bpy.data.objects["SoldierMesh"]
    rifle = bpy.data.objects["Rifle"]
    arm.animation_data_create()
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    rig0 = rt.Rig(arm, mesh, BONES)
    B_rifle = rt.Retargeter(rig0).rifle_bone_rest()
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones.new("Rifle")
    head = B_rifle[:3, 3]
    eb.head = head.tolist()
    eb.tail = (head + B_rifle[:3, 1] * 0.3).tolist()
    eb.align_roll(B_rifle[:3, 2].tolist())
    eb.parent = arm.data.edit_bones["LeftHand"]
    eb.use_deform = True
    bpy.ops.object.mode_set(mode="OBJECT")
    got = np.array(arm.data.bones["Rifle"].matrix_local)
    if np.abs(got[:3, :3] - B_rifle[:3, :3]).max() > 1e-4 or np.abs(got[:3, 3] - B_rifle[:3, 3]).max() > 1e-5:
        raise RuntimeError("Rifle bone rest frame did not come out as asked")
    # The rifle mesh (rifle frame) placed where the rest-pose left hand holds it, weighted to the Rifle bone.
    rm = rifle.data.copy()
    rifle_rest = got @ rt.mat4(rt.Q_RIFLE_BONE.T, np.zeros(3))
    rm.transform(Matrix(rifle_rest.tolist()))
    r_obj = bpy.data.objects.new("RifleSkinned", rm)
    bpy.context.scene.collection.objects.link(r_obj)
    g = r_obj.vertex_groups.new(name="Rifle")
    g.add(list(range(len(rm.vertices))), 1.0, "REPLACE")
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    r_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.join()
    rifle.hide_render = True
    rifle.hide_viewport = True
    rig = rt.Rig(arm, mesh, ALL_BONES)
    return arm, mesh, rig


def load_specs():
    with open(CLIPS_JSON, encoding="utf-8") as f:
        return json.load(f)


# ------------------------------------------------------------------------------------------------ solve

def solve(rig, specs, names, force):
    os.makedirs(RETARGET_DIR, exist_ok=True)
    for name in names:
        spec = specs["clips"][name]
        out = os.path.join(RETARGET_DIR, f"{name}.npz")
        if os.path.exists(out) and not force:
            log(f"{name}: solved already")
            continue
        src_name = spec["source"]
        bvh = os.path.join(MOTION, "bvh", "direct", "attempts", f"{src_name}.bvh")
        npz = os.path.join(MOTION, "npz", "direct", f"{src_name}.npz")
        src = rt.Source(bvh, npz, REFERENCE)
        loop = bool(spec.get("loop", False))
        if "frames" in spec:
            first, last = spec["frames"]
        elif loop:
            first, last, cost = rt.find_loop(src, *spec.get("loop_search", [10, 20, 60]))
            log(f"{name}: loop search picked frames {first}-{last} (cost {cost:.0f})")
        else:
            first, last = 0, src.T - 1
        W, hips, heel, toe = rt.prepare_frames(src, first, last, loop, spec.get("seam_fade", True))
        ret = rt.Retargeter(rig, src)
        log(f"{name}: {src_name} frames {first}-{last} ({'loop' if loop else 'one-shot'}), scale {ret.scale:.3f}")
        P, diag = rt.solve_clip(ret, spec, W, hips, heel, toe, loop, log=lambda *a: log(name, *a))
        np.savez_compressed(out, P=P, miss_r=diag["miss_r"], miss_l=diag["miss_l"], w_right=diag["w_right"],
                            body_lift=diag["body_lift"], rifle_lift=diag["rifle_lift"],
                            contact_L=diag["contacts"]["L"], contact_R=diag["contacts"]["R"],
                            loop=loop, source=src_name, frames=np.array([first, last]))
        log(f"{name}: {len(P)} frames, right-hand reach miss max {diag['miss_r'].max() * 100:.1f} cm, "
            f"left {diag['miss_l'].max() * 100:.1f} cm, body lift max {diag['body_lift'].max() * 100:.1f} cm")


# ------------------------------------------------------------------------------------------------ glb

def read_glb(path):
    data = open(path, "rb").read()
    magic, _, length = struct.unpack_from("<III", data, 0)
    if magic != 0x46546C67 or length != len(data):
        raise ValueError(f"{path}: not a glb")
    jlen, _ = struct.unpack_from("<II", data, 12)
    gj = json.loads(data[20:20 + jlen])
    blen, _ = struct.unpack_from("<II", data, 20 + jlen)
    binary = data[28 + jlen:28 + jlen + blen]
    comp = {5126: ("f", 4), 5125: ("I", 4), 5123: ("H", 2), 5121: ("B", 1)}
    width = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}

    def accessor(i):
        a = gj["accessors"][i]
        bv = gj["bufferViews"][a["bufferView"]]
        fmt, size = comp[a["componentType"]]
        n = width[a["type"]]
        stride = bv.get("byteStride", size * n)
        off = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        dt = np.dtype("<" + fmt)
        out = np.empty((a["count"], n), dtype=dt)
        for k in range(a["count"]):
            out[k] = np.frombuffer(binary, dtype=dt, count=n, offset=off + k * stride)
        if a.get("normalized") and fmt in "BH":
            out = out.astype(float) / (255.0 if fmt == "B" else 65535.0)
        return out
    return gj, accessor


def node_world(gj):
    parents = {}
    for i, n in enumerate(gj["nodes"]):
        for c in n.get("children", []):
            parents[c] = i

    def local(n):
        if "matrix" in n:
            return np.array(n["matrix"]).reshape(4, 4).T
        t = n.get("translation", [0, 0, 0])
        x, y, z, w = n.get("rotation", [0, 0, 0, 1])
        s = n.get("scale", [1, 1, 1])
        R = quat_to_mat(np.array([x, y, z, w]))
        return rt.mat4(R @ np.diag(s), t)
    world = {}

    def get(i):
        if i not in world:
            m = local(gj["nodes"][i])
            world[i] = get(parents[i]) @ m if i in parents else m
        return world[i]
    for i in range(len(gj["nodes"])):
        get(i)
    return world, parents


def quat_to_mat(q):
    x, y, z, w = q / np.linalg.norm(q)
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def mat_to_quat(R):
    """xyzw, w >= 0."""
    t = np.trace(R)
    if t > 0:
        s = math.sqrt(t + 1.0) * 2
        q = np.array([(R[2, 1] - R[1, 2]) / s, (R[0, 2] - R[2, 0]) / s, (R[1, 0] - R[0, 1]) / s, 0.25 * s])
    elif R[0, 0] > R[1, 1] and R[0, 0] > R[2, 2]:
        s = math.sqrt(1.0 + R[0, 0] - R[1, 1] - R[2, 2]) * 2
        q = np.array([0.25 * s, (R[0, 1] + R[1, 0]) / s, (R[0, 2] + R[2, 0]) / s, (R[2, 1] - R[1, 2]) / s])
    elif R[1, 1] > R[2, 2]:
        s = math.sqrt(1.0 + R[1, 1] - R[0, 0] - R[2, 2]) * 2
        q = np.array([(R[0, 1] + R[1, 0]) / s, 0.25 * s, (R[1, 2] + R[2, 1]) / s, (R[0, 2] - R[2, 0]) / s])
    else:
        s = math.sqrt(1.0 + R[2, 2] - R[0, 0] - R[1, 1]) * 2
        q = np.array([(R[0, 2] + R[2, 0]) / s, (R[1, 2] + R[2, 1]) / s, 0.25 * s, (R[1, 0] - R[0, 1]) / s])
    q /= np.linalg.norm(q)
    return q if q[3] >= 0 else -q


class SkinnedGlb:
    """What the game will load: joints (skin order), parents, inverse binds (column convention), vertices, weights."""

    def __init__(self, path):
        gj, acc = read_glb(path)
        skin = gj["skins"][0]
        self.joint_nodes = skin["joints"]
        self.names = [gj["nodes"][j]["name"] for j in self.joint_nodes]
        world, parents = node_world(gj)
        jpos = {n: k for k, n in enumerate(self.joint_nodes)}
        self.parents = [jpos.get(parents.get(j, -1), -1) for j in self.joint_nodes]
        ibm = acc(skin["inverseBindMatrices"]).astype(float)
        self.IBM = np.array([m.reshape(4, 4).T for m in ibm])
        self.Bind = np.linalg.inv(self.IBM)
        # Nodes above the root joint must not move anything (model space = scene space).
        root_node = self.joint_nodes[self.names.index("Hips")]
        above = parents.get(root_node)
        self.above_root = world[above] if above is not None else np.eye(4)
        bind_err = max(np.abs(world[j] - self.Bind[k]).max() for k, j in enumerate(self.joint_nodes))
        self.bind_vs_nodes = float(bind_err)
        pos, jo, we = [], [], []
        for m in gj["meshes"]:
            for p in m["primitives"]:
                a = p["attributes"]
                pos.append(acc(a["POSITION"]).astype(float))
                jo.append(acc(a["JOINTS_0"]).astype(int))
                we.append(acc(a["WEIGHTS_0"]).astype(float))
        self.pos, self.joints, self.weights = np.concatenate(pos), np.concatenate(jo), np.concatenate(we)
        self.weights /= self.weights.sum(1, keepdims=True)
        dom = self.joints[np.arange(len(self.pos)), np.argmax(self.weights, 1)]
        ix = {n: k for k, n in enumerate(self.names)}
        self.boot = np.nonzero(np.isin(dom, [ix[f"{s}{b}"] for s in ("Left", "Right") for b in ("Foot", "ToeBase")]))[0]
        self.rifle = np.nonzero(dom == ix["Rifle"])[0]
        self.rest_local_t = np.array([(np.linalg.inv(self.Bind[p]) @ self.Bind[k])[:3, 3] if p >= 0 else self.Bind[k][:3, 3]
                                      for k, p in enumerate(self.parents)])

    def skin(self, S, subset=None):
        """S (J,4,4) column-convention skin matrices -> vertices."""
        idx = self.joints if subset is None else self.joints[subset]
        w = self.weights if subset is None else self.weights[subset]
        v = self.pos if subset is None else self.pos[subset]
        vh = np.concatenate([v, np.ones((len(v), 1))], 1)
        out = np.zeros((len(v), 3))
        for k in range(4):
            out += w[:, k:k + 1] * np.einsum("vab,vb->va", S[idx[:, k]][:, :3, :], vh)
        return out


def export_skinned(arm, mesh, out_paths):
    """Turns the rig to face +X (in memory only) and writes the skinned soldier for each faction."""
    arm.data.transform(Matrix(RZ.tolist()))
    mesh.data.transform(Matrix(RZ.tolist()))
    mats = {m.name: m for m in mesh.data.materials if m}
    mesh.name = "LOD0"
    for faction, path in out_paths.items():
        for name, mat in mats.items():
            col = FACTIONS[faction][name]
            mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*col, 1.0)
            mat.diffuse_color = (*col, 1.0)
        bpy.ops.object.select_all(action="DESELECT")
        mesh.select_set(True)
        arm.select_set(True)
        bpy.context.view_layer.objects.active = mesh
        common.triangulate_ngons(mesh)
        tris = common.triangle_count(mesh)
        if tris > 30000:
            raise ValueError(f"skinned soldier has {tris} triangles, budget 30000")
        bpy.ops.export_scene.gltf(
            filepath=path, export_format="GLB", use_selection=True, export_apply=False, export_yup=True,
            export_normals=True, export_texcoords=True, export_tangents=True, export_materials="EXPORT",
            export_image_format="NONE", export_vertex_color="ACTIVE", export_all_vertex_colors=False,
            export_animations=False, export_skins=True, export_def_bones=True, export_rest_position_armature=True,
            export_morph=False, export_cameras=False, export_lights=False, export_extras=False)
        log(f"wrote {path} ({os.path.getsize(path) / 1e6:.2f} MB, {tris} triangles)")
    mesh.name = "SoldierMesh"
    inv = np.linalg.inv(RZ)
    arm.data.transform(Matrix(inv.tolist()))
    mesh.data.transform(Matrix(inv.tolist()))


# ------------------------------------------------------------------------------------------------ .wlanim

def clip_tracks(P, rig, glb):
    """Blender pose matrices (N, J, 4, 4) -> (root (N,3), local quats (N, J, 4) xyzw in glb joint order, S (N,J,4,4))."""
    N = len(P)
    order = [rig.ix[n] for n in glb.names]
    Kinv = np.linalg.inv(K)
    S = np.einsum("ab,njbc,jcd,de->njae", K, P[:, order], rig.Binv[order], Kinv)
    G = np.einsum("njab,jbc->njac", S, glb.Bind)
    root = np.zeros((N, 3))
    quats = np.zeros((N, len(order), 4))
    worst_t = 0.0
    for t in range(N):
        for k, p in enumerate(glb.parents):
            L = G[t, k] if p < 0 else np.linalg.inv(G[t, p]) @ G[t, k]
            quats[t, k] = mat_to_quat(L[:3, :3])
            if p >= 0:
                worst_t = max(worst_t, float(np.linalg.norm(L[:3, 3] - glb.rest_local_t[k])))
        root[t] = G[t, 0][:3, 3]
    if worst_t > 1e-3:
        raise ValueError(f"bones change length ({worst_t * 1000:.2f} mm): a pose is not a pure rotation per bone")
    for t in range(1, N):   # keep neighbouring quaternions on the same side
        flip = np.einsum("jc,jc->j", quats[t], quats[t - 1]) < 0
        quats[t, flip] *= -1
    return root, quats, S


def decode_like_game(root, quats, glb):
    """Pose.ModelMatrices + SkinMatrices of the C# side, in column convention: G = G_parent * T(rest) * R(q)."""
    N, J = quats.shape[:2]
    S = np.zeros((N, J, 4, 4))
    for t in range(N):
        G = [None] * J
        for k, p in enumerate(glb.parents):
            m = rt.mat4(quat_to_mat(quats[t, k]), root[t] if p < 0 else glb.rest_local_t[k])
            G[k] = m if p < 0 else G[p] @ m
            S[t, k] = G[k] @ glb.IBM[k]
    return S


def write_wlanim(path, names, parents, fps, loops, root, quats):
    with open(path, "wb") as f:
        f.write(b"WLAN")
        f.write(struct.pack("<IIIfI", 1, len(names), len(root), fps, 1 if loops else 0))
        for n, p in zip(names, parents):
            b = n.encode("utf-8")
            f.write(struct.pack("<B", len(b)) + b + struct.pack("<i", p))
        for t in range(len(root)):
            f.write(struct.pack("<3f", *root[t]))
            f.write(quats[t].astype("<f4").tobytes())


def read_wlanim(path):
    data = open(path, "rb").read()
    assert data[:4] == b"WLAN"
    _, J, N, fps, flags = struct.unpack_from("<IIIfI", data, 4)
    at, names, parents = 24, [], []
    for _ in range(J):
        n = data[at]; at += 1
        names.append(data[at:at + n].decode()); at += n
        parents.append(struct.unpack_from("<i", data, at)[0]); at += 4
    arr = np.frombuffer(data, dtype="<f4", offset=at).reshape(N, 3 + 4 * J).astype(float)
    return names, parents, fps, bool(flags & 1), arr[:, :3], arr[:, 3:].reshape(N, J, 4)


# ------------------------------------------------------------------------------------------------ checks

def touch_slide(V, touch=TOUCH, detail=False):
    """V (N, n, 3) game space. For each vertex, the furthest it moves horizontally while it stays within `touch` of
    the ground (Y), over every such stretch. Returns the per-vertex maximum (n,) (and, with detail, the frame where
    each vertex's worst stretch started and reached its maximum)."""
    on = V[:, :, 1] < touch
    start = V[0][:, [0, 2]].copy()
    t_start = np.zeros(V.shape[1], int)
    worst = np.zeros(V.shape[1])
    w_from, w_at = np.zeros(V.shape[1], int), np.zeros(V.shape[1], int)
    for t in range(len(V)):
        new = on[t] & (~on[t - 1] if t > 0 else np.ones(V.shape[1], bool))
        start[new] = V[t, new][:, [0, 2]]
        t_start[new] = t
        d = np.linalg.norm(V[t][:, [0, 2]] - start, axis=1)
        better = on[t] & (d > worst)
        worst = np.where(better, d, worst)
        w_from = np.where(better, t_start, w_from)
        w_at = np.where(better, t, w_at)
    return (worst, w_from, w_at) if detail else worst


def seam_error(quats):
    """Degrees per bone: frame 1 against the constant-velocity continuation of frames N-2 -> N-1 (= frame 0)."""
    N = len(quats)
    out = []
    for k in range(quats.shape[1]):
        Ra, Rb, R1 = (quat_to_mat(quats[N - 2, k]), quat_to_mat(quats[N - 1, k]), quat_to_mat(quats[1, k]))
        pred = Rb @ Ra.T @ Rb
        out.append(rt.rot_angle_deg(R1 @ pred.T))
    return np.array(out)


def interior_accel(quats):
    """The same measure inside the clip (largest over frames), for comparison."""
    worst = np.zeros(quats.shape[1])
    for t in range(1, len(quats) - 1):
        for k in range(quats.shape[1]):
            Ra, Rb, Rc = (quat_to_mat(quats[t - 1, k]), quat_to_mat(quats[t, k]), quat_to_mat(quats[t + 1, k]))
            worst[k] = max(worst[k], rt.rot_angle_deg(Rc @ (Rb @ Ra.T @ Rb).T))
    return worst


def run_checks(name, spec, solved, root, quats, S_blender, glb, ret_palm):
    loops = bool(solved["loop"])
    S_game = decode_like_game(root, quats, glb)
    probe = np.linspace(0, len(root) - 1, 6).astype(int)
    match = max(float(np.abs(glb.skin(S_game[t]) - glb.skin(S_blender[t])).max()) for t in probe)
    res = {"frames": int(len(root)), "loops": loops, "seconds": (len(root) - 1) / rt.FPS,
           "decode_match_mm": round(match * 1000, 3)}
    V = np.array([glb.skin(S_game[t]) for t in range(len(root))])
    if loops:   # two passes, the second one cycle further on, so contacts across the seam are measured too
        off = root[-1] - root[0]
        off[1] = 0.0
        V2 = np.concatenate([V[:-1], V + off], 0)
    else:
        V2 = V
    ground = float(V[:, :, 1].min())
    slide, s_from, s_at = touch_slide(V2[:, glb.boot], detail=True)
    kw = int(np.argmax(slide))
    vw = glb.boot[kw]
    res["boot_slide_worst"] = {"joint": glb.names[int(glb.joints[vw, np.argmax(glb.weights[vw])])],
                               "frames": [int(s_from[kw]), int(s_at[kw])],
                               "height_cm": [round(float(V2[f, vw, 1]) * 100, 2) for f in range(int(s_from[kw]), int(s_at[kw]) + 1)][:12]}
    travel = root[-1] - root[0]
    res.update({"lowest_vertex_cm": round(ground * 100, 2), "boot_slide_cm": round(float(slide.max()) * 100, 2),
                "boot_slide_p99_cm": round(float(np.percentile(slide[slide > 0], 99)) * 100 if (slide > 0).any() else 0.0, 2),
                "ground_speed": round(float(math.hypot(travel[0], travel[2]) / max(res["seconds"], 1e-6)), 3),
                "travel_m": [round(float(v), 3) for v in travel]})
    # Hands on grips: palm points against grip points, both carried by the skin matrices (game data).
    ix = {n: k for k, n in enumerate(glb.names)}
    grip_err = {}
    hold = {"L": np.ones(len(root), bool), "R": solved["w_right"] > 0.999}
    for s, n in (("L", "LeftHand"), ("R", "RightHand")):
        palm_rest_g = (K @ np.append(ret_palm["palm"][s], 1.0))[:3]
        grip_rest_g = (K @ np.append(ret_palm["grip_rest"][s], 1.0))[:3]
        errs = []
        for t in range(len(root)):
            if not hold[s][t]:
                continue
            p = (S_game[t, ix[n]] @ np.append(palm_rest_g, 1))[:3]
            g = (S_game[t, ix["Rifle"]] @ np.append(grip_rest_g, 1))[:3]
            errs.append(np.linalg.norm(p - g))
        grip_err[s] = (round(float(max(errs)) * 100, 2) if errs else None, int(hold[s].sum()))
    res["grip_cm"] = {s: grip_err[s][0] for s in "LR"}
    res["right_hand_on_rifle_frames"] = grip_err["R"][1]
    fails = []
    if match > MATCH_LIMIT:
        fails.append(f"decoded clip differs from Blender's skinning by {match * 1000:.2f} mm")
    if ground < -GROUND_LIMIT:
        fails.append(f"a vertex is {-ground * 100:.1f} cm below the ground")
    if slide.max() >= SLIDE_LIMIT:
        fails.append(f"a planted boot vertex slides {slide.max() * 100:.1f} cm")
    if spec.get("rifle_clip", True):
        for s in "LR":
            e = grip_err[s][0]
            if e is not None and e / 100 > GRIP_LIMIT:
                fails.append(f"{'left' if s == 'L' else 'right'} palm {e:.1f} cm from its grip")
    if loops:
        seam = seam_error(quats)
        inner = interior_accel(quats)
        k = int(np.argmax(seam))
        res["seam_deg_max"] = round(float(seam.max()), 2)
        res["seam_worst_bone"] = glb.names[k]
        res["interior_accel_deg_max"] = round(float(inner.max()), 2)
        res["interior_accel_worst_bone"] = glb.names[int(np.argmax(inner))]
        res["closing_frame_vs_first_deg"] = round(max(rt.rot_angle_deg(quat_to_mat(quats[-1, j]) @ quat_to_mat(quats[0, j]).T)
                                                     for j in range(quats.shape[1])), 4)
        if seam.max() >= SEAM_LIMIT_DEG:
            fails.append(f"loop seam {seam.max():.1f} degrees on {glb.names[k]}")
    res["fails"] = fails
    return res


def export_all(arm, mesh, rig, specs, names, force):
    os.makedirs(ANIM_DIR, exist_ok=True)
    paths = {"a": os.path.join(common.MODELS, "soldier_skinned.glb"), "b": os.path.join(common.MODELS, "soldier_skinned_b.glb")}
    export_skinned(arm, mesh, paths)
    glb = SkinnedGlb(paths["a"])
    if glb.names != ALL_BONES:
        log(f"note: glb joint order {glb.names}")
    if np.abs(glb.above_root - np.eye(4)).max() > 1e-6:
        raise ValueError("the glb has a transform above the root joint")
    log(f"glb: {len(glb.names)} joints, {len(glb.pos)} vertices, bind vs joint nodes {glb.bind_vs_nodes:.2e}")
    ret0 = rt.Retargeter(rig)
    grip_rest = {}
    B_rifle_frame = rig.B[rig.ix["Rifle"]] @ rt.mat4(rt.Q_RIFLE_BONE.T, np.zeros(3))
    for s, grip in (("L", rt.GRIP_L), ("R", rt.GRIP_R)):
        f_dir = rt.norm(rt.HAND_DIR[s])
        palm_n = rt.norm(rt.PALM_N[s] - f_dir * np.dot(rt.PALM_N[s], f_dir))
        grip_rest[s] = (B_rifle_frame @ np.append(grip - palm_n * rt.GRIP_OFFSET, 1.0))[:3]
    palm_info = {"palm": ret0.palm, "grip_rest": grip_rest}
    # Points the game needs on the rifle, in the Rifle joint's own frame (multiply by the joint's model matrix).
    ir = glb.names.index("Rifle")
    pts = {"muzzle": [0.69, 0.0, 0.042], "sight": rt.SIGHT.tolist(), "stock_end": rt.STOCK_END.tolist(),
           "grip_right": rt.GRIP_R.tolist(), "grip_left": rt.GRIP_L.tolist()}
    rifle_local = {}
    for k, v in pts.items():
        rest_g = K @ B_rifle_frame @ np.append(v, 1.0)
        rifle_local[k] = [round(float(c), 5) for c in (glb.IBM[ir] @ rest_g)[:3]]
    with open(os.path.join(RETARGET_DIR, "rifle_points.json"), "w", encoding="utf-8") as f:
        json.dump({"note": "Rifle joint local coordinates (glTF joint frame of soldier_skinned.glb)", **rifle_local}, f, indent=1)
    log("rifle points (Rifle joint local): " + json.dumps(rifle_local))
    results, failed = {}, []
    checks_path = os.path.join(RETARGET_DIR, "checks.json")
    if os.path.exists(checks_path):
        results = json.load(open(checks_path, encoding="utf-8"))
    for name in names:
        solved_path = os.path.join(RETARGET_DIR, f"{name}.npz")
        if not os.path.exists(solved_path):
            log(f"{name}: not solved, skipped")
            continue
        solved = dict(np.load(solved_path))
        root, quats, S = clip_tracks(solved["P"], rig, glb)
        loops = bool(solved["loop"])
        if loops:
            err = max(rt.rot_angle_deg(quat_to_mat(quats[-1, j]) @ quat_to_mat(quats[0, j]).T) for j in range(quats.shape[1]))
            if err > 0.5:
                raise ValueError(f"{name}: closing frame is {err:.2f} degrees from frame 0; the loop solve is broken")
            quats[-1] = quats[0]
            root[-1, 1] = root[0, 1]
            S[-1] = decode_like_game(root[-1:], quats[-1:], glb)[0]
            S[-1] = S[-1]
        res = run_checks(name, specs["clips"][name], solved, root, quats, S, glb, palm_info)
        res["source"] = str(solved["source"])
        res["source_frames"] = [int(v) for v in solved["frames"]]
        out = os.path.join(ANIM_DIR, f"{name}.wlanim")
        if res["fails"]:
            failed.append(name)
            log(f"{name}: FAIL " + "; ".join(res["fails"]))
            if os.path.exists(out):
                os.remove(out)
        else:
            write_wlanim(out, glb.names, glb.parents, rt.FPS, loops, root, quats)
            n2, p2, fps2, l2, r2, q2 = read_wlanim(out)
            assert n2 == glb.names and p2 == glb.parents and l2 == loops
            assert np.abs(r2 - root).max() < 1e-5 and np.abs(q2 - quats).max() < 1e-5
            res["bytes"] = os.path.getsize(out)
            log(f"{name}: ok " + json.dumps({k: v for k, v in res.items() if k != "fails"}))
        results[name] = res
        with open(checks_path, "w", encoding="utf-8") as f:
            json.dump(results, f, indent=1)
    return failed


# ------------------------------------------------------------------------------------------------ render

def key_action(arm, rig, P, name):
    """An action that plays the solved pose matrices on the Blender rig (frame 1 = clip frame 0)."""
    act = bpy.data.actions.new(name)
    arm.animation_data.action = act
    pbs = [arm.pose.bones[n] for n in rig.names]
    for t in range(len(P)):
        for i, pb in enumerate(pbs):
            p = rig.parent[i]
            if p < 0:
                basis = rig.Binv[i] @ P[t, i]
            else:
                basis = rig.Binv[i] @ rig.B[p] @ np.linalg.inv(P[t, p]) @ P[t, i]
            pb.matrix_basis = Matrix(basis.tolist())
            pb.keyframe_insert("location", frame=t + 1)
            pb.keyframe_insert("rotation_quaternion", frame=t + 1)
    for fc in act.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = "LINEAR"
    return act


def material(name, rgb):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1.0)
    return m


def build_stage(centre):
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=61, y_subdivisions=61, size=30.0, location=(centre[0], centre[1], 0.0))
    grid = bpy.context.active_object
    grid.data.materials.append(material("ground", (0.62, 0.64, 0.66)))
    wire = grid.copy()
    wire.data = grid.data.copy()
    bpy.context.scene.collection.objects.link(wire)
    wire.location.z += 0.002
    m = wire.modifiers.new("Wire", "WIREFRAME")
    m.thickness = 0.01
    wire.data.materials.clear()
    wire.data.materials.append(material("lines", (0.33, 0.35, 0.38)))


def render_clip(arm, mesh, rig, name, P, loops, size=(640, 480), sheet=False):
    scene = bpy.context.scene
    if loops:   # two passes so the seam shows
        cyc = P[-1, 0, :3, 3] - P[0, 0, :3, 3]
        cyc[2] = 0.0
        P2 = P[1:].copy()
        P2[:, :, :3, 3] += cyc
        P = np.concatenate([P, P2], 0)
    for o in list(bpy.data.objects):
        if o.name.startswith(("Stage", "Cam", "Follow", "Grid")):
            bpy.data.objects.remove(o, do_unlink=True)
    key_action(arm, rig, P, f"clip_{name}")
    N = len(P)
    scene.frame_start, scene.frame_end = 1, N
    scene.render.fps = 30
    hips = P[:, 0, :3, 3]
    k = 15
    pad = np.pad(hips[:, :2], ((k, k), (0, 0)), mode="edge")
    sm = np.stack([np.convolve(pad[:, a], np.ones(2 * k + 1) / (2 * k + 1), mode="valid") for a in range(2)], 1)
    follow = bpy.data.objects.new("Follow", None)
    scene.collection.objects.link(follow)
    for t in range(N):
        follow.location = (sm[t, 0], sm[t, 1], 0.75)
        follow.keyframe_insert("location", frame=t + 1)
    build_stage(sm[0])
    scene.render.engine = "BLENDER_WORKBENCH"
    sh = scene.display.shading
    sh.light, sh.color_type, sh.show_shadows, sh.show_cavity = "STUDIO", "MATERIAL", True, True
    sh.cavity_type = "WORLD"
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.world = scene.world or bpy.data.worlds.new("W")
    scene.world.color = (0.12, 0.13, 0.15)
    for o in bpy.data.objects:
        if o.type == "MESH" and o not in (mesh,) and not o.name.startswith("Grid"):
            o.hide_render = True
    mesh.hide_render = False
    fwd = np.array([0.0, -1.0, 0.0])
    right = np.array([-1.0, 0.0, 0.0])
    dist, pitch = 5.5, math.radians(40)
    horiz = rt.norm(fwd * 0.75 + right * 0.66)
    views = {"game": (horiz * dist * math.cos(pitch) + np.array([0, 0, dist * math.sin(pitch)]), 50),
             "side": (right * 5.5 + np.array([0, 0, 0.15]), 50)}
    frames_dir = {}
    for view, (off, lens) in views.items():
        cd = bpy.data.cameras.new(f"Cam_{view}")
        cd.lens = lens
        cam = bpy.data.objects.new(f"Cam_{view}", cd)
        scene.collection.objects.link(cam)
        cam.parent = follow
        cam.location = off.tolist()
        c = cam.constraints.new("TRACK_TO")
        c.target, c.track_axis, c.up_axis = follow, "TRACK_NEGATIVE_Z", "UP_Y"
        scene.camera = cam
        d = os.path.join(REVIEW_DIR, "frames", f"{name}_{view}")
        os.makedirs(d, exist_ok=True)
        for f in os.listdir(d):
            os.remove(os.path.join(d, f))
        scene.render.filepath = os.path.join(d, "")
        if sheet:
            for k, t in enumerate(np.linspace(1, N, 8).astype(int)):
                scene.frame_set(int(t))
                scene.render.filepath = os.path.join(d, f"{k + 1:04d}.png")
                bpy.ops.render.render(write_still=True)
        else:
            bpy.ops.render.render(animation=True)
        frames_dir[view] = d
    return frames_dir, N


FONT = "C\\:/Windows/Fonts/arial.ttf"


def label(text, y=12, size=22):
    text = text.replace(":", "\\:").replace("'", "")
    return (f"drawtext=fontfile='{FONT}':text='{text}':x=12:y={y}:fontsize={size}:fontcolor=white:"
            "box=1:boxcolor=black@0.55:boxborderw=6")


def make_video(name, frames_dir, title, sheet=False):
    out = os.path.join(REVIEW_DIR, f"{name}{'_sheet.png' if sheet else '.mp4'}")
    g, s = (os.path.join(frames_dir[v], "%04d.png") for v in ("game", "side"))
    if sheet:
        filt = f"[0:v]tile=8x1[a];[1:v]tile=8x1[b];[a][b]vstack=inputs=2,{label(title)}"
        cmd = ["ffmpeg", "-y", "-loglevel", "error", "-start_number", "1", "-i", g, "-start_number", "1", "-i", s,
               "-filter_complex", filt, "-frames:v", "1", out]
    else:
        filt = (f"[0:v]{label(title + '  -  game camera, 40 deg down')},drawtext=fontfile='{FONT}':text='%{{frame_num}}':"
                f"start_number=0:x=w-60:y=h-34:fontsize=20:fontcolor=white[a];[1:v]{label('side view')}[b];"
                "[a][b]hstack=inputs=2,format=yuv420p")
        cmd = ["ffmpeg", "-y", "-loglevel", "error", "-framerate", "30", "-start_number", "1", "-i", g, "-framerate", "30",
               "-start_number", "1", "-i", s, "-filter_complex", filt, "-c:v", "libx264", "-crf", "18",
               "-movflags", "+faststart", out]
    subprocess.run(cmd, check=True, timeout=600)
    return out


def make_reel(names, specs):
    lst = os.path.join(REVIEW_DIR, "reel_list.txt")
    with open(lst, "w", encoding="utf-8") as f:
        for n in names:
            p = os.path.join(REVIEW_DIR, f"{n}.mp4")
            if os.path.exists(p):
                f.write(f"file '{p}'\n")
    out = os.path.join(MOTION, "review", "all_clips.mp4")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-f", "concat", "-safe", "0", "-i", lst, "-c", "copy", out],
                   check=True, timeout=600)
    log(f"wrote {out}")


# ------------------------------------------------------------------------------------------------ main

def main():
    global REVIEW_DIR
    args = common.script_args()
    stage = args[0] if args else "solve"
    names = [args[i + 1] for i, a in enumerate(args) if a == "--clip"]
    force = "--force" in args
    secs = int(args[args.index("--max-seconds") + 1]) if "--max-seconds" in args else 1800
    watchdog(secs)
    specs = load_specs()
    names = names or list(specs["clips"])
    arm, mesh, rig = setup()
    if stage == "solve":
        solve(rig, specs, names, force)
    elif stage == "export":
        failed = export_all(arm, mesh, rig, specs, names, force)
        if failed:
            log("checks FAILED for: " + ", ".join(failed))
            sys.stdout.flush()
            os._exit(1)
    elif stage in ("render", "sheet"):
        os.makedirs(REVIEW_DIR, exist_ok=True)
        for name in names:
            solved_path = os.path.join(RETARGET_DIR, f"{name}.npz")
            out = os.path.join(REVIEW_DIR, f"{name}{'_sheet.png' if stage == 'sheet' else '.mp4'}")
            if not os.path.exists(solved_path):
                log(f"{name}: not solved")
                continue
            if os.path.exists(out) and not force:
                log(f"{name}: rendered already")
                continue
            solved = np.load(solved_path)
            frames_dir, N = render_clip(arm, mesh, rig, name, solved["P"], bool(solved["loop"]), sheet=stage == "sheet",
                                        size=(480, 360) if stage == "sheet" else (640, 480))
            title = f"{name} ({str(solved['source'])}{', loop x2' if bool(solved['loop']) else ''})"
            log(f"wrote {make_video(name, frames_dir, title, sheet=stage == 'sheet')}")
    elif stage == "attempts":
        # Every generated attempt of each clip, solved in memory with the clip's spec, as a contact sheet.
        import glob
        REVIEW_DIR = os.path.join(MOTION, "review", "attempts_t2")
        os.makedirs(REVIEW_DIR, exist_ok=True)
        for name in names:
            spec = dict(specs["clips"][name])
            prefix = spec["source"].rsplit("_a", 1)[0]
            for bvh in sorted(glob.glob(os.path.join(MOTION, "bvh", "direct", "attempts", f"{prefix}_a*.bvh"))):
                src_name = os.path.basename(bvh)[:-4]
                out = os.path.join(REVIEW_DIR, f"{name}__{src_name}_sheet.png")
                if os.path.exists(out) and not force:
                    continue
                src = rt.Source(bvh, os.path.join(MOTION, "npz", "direct", f"{src_name}.npz"), REFERENCE)
                W, hips, heel, toe = rt.prepare_frames(src, 0, src.T - 1, False)
                P, _ = rt.solve_clip(rt.Retargeter(rig, src), spec, W, hips, heel, toe, False, log=lambda *a: None)
                fd, _ = render_clip(arm, mesh, rig, f"{name}__{src_name}", P, False, sheet=True, size=(480, 360))
                log(f"wrote {make_video(f'{name}__{src_name}', fd, src_name + ' : ' + str(spec['source']), sheet=True)}")
    elif stage == "reel":
        make_reel(names, specs)
    else:
        raise SystemExit(__doc__)
    sys.stdout.flush()
    os._exit(0)


if __name__ == "__main__":
    main()
