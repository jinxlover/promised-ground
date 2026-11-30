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
RETARGET_DIR = DEFAULT_RETARGET_DIR = os.path.join(MOTION, "retarget")
NO_CONTACTS = False   # --no-contacts: solve with every contact label off (to prove the slide gate fails)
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
STANCE_COVERAGE = 0.90           # share of the source's stance frames on which the boot must touch the ground
AIM_YAW_LIMIT, AIM_PITCH_LIMIT = 4.0, 8.0   # degrees, frames that aim
STOCK_LIMIT = 0.13               # metres, stock end to the right shoulder joint while aiming
PEN_VERTS = 10                   # rifle vertices more than 1.5 cm inside the body that fail a frame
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
        if spec.get("locks") == "geometry":
            # Lock the feet where the source geometry shows them down and still (low and slow), not on Kimodo's
            # contact labels: in a crawl the labels miss the feet resting on the ground between pushes.
            src.heel, src.toe = src.geo_heel, src.geo_toe
            for s_ in spec.get("flat_feet", []):
                # Heel and toe stance merged into one flat lock for this foot: a crawling soldier's boot rests on
                # its toes and is pushed against; it does not roll heel-to-toe (switching pivots slid it 3.2 cm).
                m = src.geo_heel[s_] | src.geo_toe[s_]
                src.heel = {**src.heel, s_: m}
                src.toe = {**src.toe, s_: m}
        if NO_CONTACTS:
            src.heel = {k: np.zeros_like(v) for k, v in src.heel.items()}
            src.toe = {k: np.zeros_like(v) for k, v in src.toe.items()}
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
        np.savez_compressed(out, P=P, miss_r=diag["miss_r"], miss_l=diag["miss_l"], w_right=diag["w_right"], w_aim=diag["w_aim"],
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
        self.boot_side = {s[0]: np.nonzero(np.isin(dom, [ix[f"{s}Foot"], ix[f"{s}ToeBase"]]))[0] for s in ("Left", "Right")}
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


RAY_DIRS = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)]
HAND_BONES = ("Hand", "HandIndex1", "HandIndex2", "HandThumb1")
DEPTH_TOL = 0.004                # metres a rifle part may sit in a body surface (contact), deeper is a fault
POCKET_BONES = ("RightShoulder", "RightArm", "Spine2", "Spine1")   # the shoulder pocket the butt rests in
# Where (from the right shoulder joint) and how deep a shouldered butt may sit in the pocket, and how deep the cheek
# may rest on the stock comb while aiming. Bounded by what stays hidden at close zoom: butt 4.3 cm into the pocket
# (kneel_aim f0, kneel_fire f54) and cheek 2.7 cm (kneel_aim f27) are not visible from any side
# (review/stage2-task2b/crop_kneel_aim_shoulder_pocket.png, crop_cheek_and_pocket_kneel.png).
POCKET_RADIUS, POCKET_DEPTH = 0.16, 0.045
CHEEK_BONES, CHEEK_DEPTH = ("Head", "Neck"), 0.03
STOCK_X = -0.15                  # rifle frame x behind which is the stock


def enclosed(tree, p):
    """True when body surface lies in all six axis directions from p (used with the nearest-face sign test)."""
    from mathutils import Vector
    return all(tree.ray_cast(Vector(p), Vector(d))[0] is not None for d in RAY_DIRS)


def _plane(P):
    n = np.zeros(3)
    for k in range(len(P)):   # Newell normal
        a, b = P[k], P[(k + 1) % len(P)]
        n += np.array([(a[1] - b[1]) * (a[2] + b[2]), (a[2] - b[2]) * (a[0] + b[0]), (a[0] - b[0]) * (a[1] + b[1])])
    ln = np.linalg.norm(n)
    return (n / ln if ln > 1e-12 else n), P.mean(0)


def _inside_poly(q, P, n):
    """q (already on P's plane) inside the convex polygon P."""
    for k in range(len(P)):
        a, b = P[k], P[(k + 1) % len(P)]
        if np.dot(np.cross(b - a, q - a), n) < -1e-9:
            return False
    return True


def _depth_behind(points, P, other):
    """Deepest that `points` lie behind polygon P (against its normal) while projecting inside it, capped by each
    point's distance to the nearest surface of `other` (the BVH P belongs to): a point beyond a thin part's far side
    is not deep inside it."""
    from mathutils import Vector
    n, c = _plane(P)
    best = 0.0
    for q in points:
        d = float(np.dot(q - c, n))
        if d < 0 and _inside_poly(q - d * n, P, n):
            near = other.find_nearest(Vector(q))[3]
            best = max(best, min(-d, near if near is not None else -d))
    return best


class RifleContact:
    """Rifle-in-body measure by penetration depth (task 2b review). For every pair of crossing faces (rifle face x
    body face, BVH triangle overlap: thin crossings are found and open kit shells cannot hide them) the depth is the
    larger of: how far the body face's corners sit inside the rifle face (rifle normals point out, so a pouch
    corner pushed through one big receiver face is measured) and how far the rifle face's corners sit behind the
    body face, each capped by the point's distance to the other object's nearest surface (a point beyond a thin
    part's far side is not deep in it). A frame fails when any pair is deeper than DEPTH_TOL. Buried rifle vertices
    (nearest-face sign test + enclosed()) are only reported: that test flags the gaps between the open kit shells
    and the face, and anything truly buried crosses the body surface somewhere, which the depth test measures.
    Allowed, bounded: a hand that holds the rifle on that frame (left always, right while it holds) and its wrist
    within 8 cm of the wrist joint; the butt (behind STOCK_X) in the shoulder pocket, only while the right hand
    holds (the rifle is shouldered), only POCKET_BONES faces within POCKET_RADIUS of the right shoulder joint, at most
    POCKET_DEPTH deep; the cheek on the stock only while aiming, at most CHEEK_DEPTH deep. A free hand or arm, the
    belly, the thighs and the pack are never allowed."""

    def __init__(self, rig, mesh):
        self.rig = rig
        rifle = set(int(i) for i in rig.rifle_verts)
        dom = rig.vidx[:, 0]
        self.body_polys, self.body_bone, self.rifle_polys = [], [], []
        for p in mesh.data.polygons:
            vs = tuple(p.vertices)
            if any(v in rifle for v in vs):
                if all(v in rifle for v in vs):
                    self.rifle_polys.append(vs)
            else:
                self.body_polys.append(vs)
                self.body_bone.append(rig.names[int(np.bincount(dom[list(vs)]).argmax())])
        self.body_bone = np.array(self.body_bone)
        Bf = rig.B[rig.ix["Rifle"]] @ rt.mat4(rt.Q_RIFLE_BONE.T, np.zeros(3))
        xs = (np.linalg.inv(Bf) @ rig.rest_h[rig.rifle_verts].T)[0]
        self.rx_of = {int(v): float(x) for v, x in zip(rig.rifle_verts, xs)}
        self.rifle_poly_x = np.array([np.mean([self.rx_of[v] for v in vs]) for vs in self.rifle_polys])
        self.hand_verts = {s: np.concatenate([rig.verts_of[f"{rt.SIDE[s]}{b}"] for b in HAND_BONES]) for s in "LR"}

    def frame(self, V, hold_r, P, aiming=False):
        """Returns (deepest unallowed depth in metres, buried vertices, {bone: deepest depth})."""
        from mathutils import Vector
        from mathutils.bvhtree import BVHTree
        rig = self.rig
        verts = [tuple(v) for v in V]
        body = BVHTree.FromPolygons(verts, self.body_polys)
        rifle = BVHTree.FromPolygons(verts, self.rifle_polys)
        holding = {"L"} | ({"R"} if hold_r else set())
        exempt_hand = {f"{rt.SIDE[s]}{b}" for s in holding for b in HAND_BONES}
        wrist = {f"{rt.SIDE[s]}ForeArm": P[rig.ix[f"{rt.SIDE[s]}Hand"]][:3, 3] for s in holding}
        shoulder = P[rig.ix["RightArm"]][:3, 3]
        worst, bones = 0.0, {}
        for ri, bi in rifle.overlap(body):
            bone = str(self.body_bone[bi])
            if bone in exempt_hand:
                continue
            RP = V[list(self.rifle_polys[ri])]
            BP = V[list(self.body_polys[bi])]
            if bone in wrist and np.linalg.norm(RP.mean(0) - wrist[bone]) < 0.08:
                continue
            d = max(_depth_behind(BP, RP, rifle), _depth_behind(RP, BP, body))
            stock = self.rifle_poly_x[ri] < STOCK_X
            if stock and hold_r and bone in POCKET_BONES and np.linalg.norm(RP - shoulder, axis=1).min() < POCKET_RADIUS:
                d = d - POCKET_DEPTH + DEPTH_TOL if d > POCKET_DEPTH else 0.0
            elif stock and aiming and bone in CHEEK_BONES:
                d = d - CHEEK_DEPTH + DEPTH_TOL if d > CHEEK_DEPTH else 0.0
            if d > DEPTH_TOL:
                worst = max(worst, d)
                bones[bone] = max(bones.get(bone, 0.0), round(d * 100, 1))
        palms = V[np.concatenate([self.hand_verts[s] for s in sorted(holding)])]
        buried = 0
        for i in rig.rifle_verts:
            p = V[i]
            if np.min(np.linalg.norm(palms - p, axis=1)) < 0.08:
                continue
            loc, nrm, fi, dist = body.find_nearest(Vector(p))
            if loc is None or dist <= 0.015 or (Vector(p) - loc).dot(nrm) >= 0 or not enclosed(body, p):
                continue
            bone = str(self.body_bone[fi])
            stock = self.rx_of[int(i)] < STOCK_X
            if stock and hold_r and bone in POCKET_BONES and np.linalg.norm(np.array(loc) - shoulder) < POCKET_RADIUS and dist <= POCKET_DEPTH:
                continue
            if stock and aiming and bone in CHEEK_BONES and dist <= CHEEK_DEPTH:
                continue
            buried += 1
        return worst, buried, bones


def rifle_body_penetration(rig, mesh, P, hold_r, aiming, contact=None):
    """Per frame (deepest unallowed crossing depth in metres, buried rifle vertices); the worst frame is logged."""
    contact = contact or RifleContact(rig, mesh)
    depth, buried, worst = np.zeros(len(P)), np.zeros(len(P), int), (0.0, None, {})
    for t in range(len(P)):
        d, n, bones = contact.frame(rig.skin(P[t]), bool(hold_r[t]), P[t], bool(aiming[t]))
        depth[t], buried[t] = d, n
        if d > worst[0]:
            worst = (d, t, bones)
    log(f"    rifle in the body: deepest {depth.max() * 100:.1f} cm (frame {worst[1]}, {worst[2]}); buried vertices: max {buried.max()}")
    return depth, buried


def gate_selftest(arm, mesh, rig):
    """Known-bad placements must fail the rifle-in-body gate and the clean pose must pass (kneel_aim frame 0, both
    hands holding, aiming): the rifle moved so that it goes through the right forearm, the left thigh, a hip pouch,
    the pack edge; through the free right hand and under the free right arm's stock (right hand not holding); the
    butt into the belly and into a thigh; a pouch corner 2 cm into one big receiver face; the barrel 6 mm into the
    top of the forearm and into the side of a thigh."""
    contact = RifleContact(rig, mesh)
    P0 = np.load(os.path.join(RETARGET_DIR, "kneel_aim.npz"))["P"][0].copy()
    V0 = rig.skin(P0)
    ix = rig.ix
    dom = rig.vidx[:, 0]
    centre = V0.mean(0)
    ir = ix["Rifle"]

    def head(b):
        return P0[ix[b]][:3, 3]

    def place(local_pt, world_pt, bore, up=(0.0, 0.0, 1.0)):
        """Rifle pose putting rifle-frame point local_pt at world_pt, bore along `bore`."""
        Rr = rt.rifle_axes(bore, up)
        P = P0.copy()
        P[ir] = rt.mat4(Rr, world_pt - Rr @ np.asarray(local_pt)) @ rt.mat4(rt.Q_RIFLE_BONE, np.zeros(3))
        return P

    def kit_point(bones, score, inward_cm=2.0):
        vs = np.setdiff1d(np.nonzero(np.isin(dom, [ix[b] for b in bones]))[0], rig.rifle_verts)
        p = V0[vs[np.argmax(score(V0[vs]))]]
        inward = rt.norm(np.array([centre[0] - p[0], centre[1] - p[1], 0.0]))
        return p, inward

    def surface(bone, a, b):
        """A vertex on the outside of limb segment a-b (most lateral from the body centre) and its outward normal."""
        vs = rig.verts_of[bone]
        u = rt.norm(head(b) - head(a))
        q = V0[vs]
        t = np.clip((q - head(a)) @ u, 0.2 * np.linalg.norm(head(b) - head(a)), 0.8 * np.linalg.norm(head(b) - head(a)))
        axis_pt = head(a) + np.outer(t, u)
        off = q - axis_pt
        k = int(np.argmax(off[:, 2] if bone.endswith("ForeArm") else -np.abs(off[:, 2]) + np.linalg.norm(off[:, :2] - 0, axis=1)))
        return q[k], rt.norm(off[k]), u

    fa_mid = (head("RightForeArm") + head("RightHand")) / 2
    fa_dir = rt.norm(head("RightHand") - head("RightForeArm"))
    th_mid = (head("LeftUpLeg") + head("LeftLeg")) / 2
    th_dir = rt.norm(head("LeftLeg") - head("LeftUpLeg"))
    pouch, pouch_in = kit_point(["Hips"], lambda v: np.abs(v[:, 0] - centre[0]) - 0.3 * np.abs(v[:, 2] - head("Hips")[2]))
    pack, pack_in = kit_point(["Spine1", "Spine2"], lambda v: v[:, 1] + v[:, 2])
    belly = head("Spine") + np.array([0.0, -0.16, 0.05])          # in front of the lower spine (front is -Y)
    fa_top, fa_n, _ = surface("RightForeArm", "RightForeArm", "RightHand")
    th_side, th_n, _ = surface("LeftUpLeg", "LeftUpLeg", "LeftLeg")
    bar = np.array([0.57, 0.0, 0.042])    # on the barrel axis (radius 8.5 mm)
    cases = [
        ("rifle through the right forearm", place([0.1, 0, 0], fa_mid, np.cross(fa_dir, [0, 0, 1.0])), True),
        ("rifle through the left thigh", place([0.1, 0, 0], th_mid, np.cross(th_dir, [1.0, 0, 0])), True),
        ("rifle through a hip pouch", place([0.1, 0, 0], pouch + pouch_in * 0.02, np.cross(pouch_in, [0, 0, 1.0])), True),
        ("rifle through the pack edge", place([0.1, 0, 0], pack + pack_in * 0.02, np.cross(pack_in, [0, 0, 1.0])), True),
        ("muzzle through the free right hand", place([0.6, 0, 0.042], head("RightHand") + (V0[rig.verts_of["RightHand"]].mean(0) - head("RightHand")), [0.0, -1.0, 0.0]), False),
        ("stock under the free right arm (through it)", place([-0.3, 0, 0.022], (head("RightArm") + head("RightForeArm")) / 2, rt.norm(np.cross(head("RightForeArm") - head("RightArm"), [0, 0, 1.0]))), False),
        ("butt into the belly", place([-0.33, 0, 0.02], belly, [0.0, -1.0, 0.0]), True),
        ("butt into the thigh", place([-0.33, 0, 0.02], th_mid, np.cross(th_dir, [1.0, 0, 0])), True),
        ("pouch corner 2 cm into a receiver face", place([0.05, -0.013 + 0.02, 0.012], pouch, np.cross(pouch_in, [0, 0, 1.0]), up=[0, 0, 1.0]), True),
        ("barrel 6 mm into the top of the forearm", place(bar, fa_top + fa_n * (0.0085 - 0.006), rt.norm(np.cross(fa_n, fa_dir))), False),
        ("barrel 6 mm into the side of the thigh", place(bar, th_side + th_n * (0.0085 - 0.006), th_dir), True),
    ]
    d, n, bones = contact.frame(V0, True, P0, True)
    ok = d <= DEPTH_TOL
    log(f"gate self-test: clean kneel_aim pose -> deepest {d * 100:.1f} cm {bones}, {n} buried: {'passes (right)' if ok else 'FAILS (wrong)'}")
    for name, P, hold_r in cases:
        d, n, bones = contact.frame(rig.skin(P), hold_r, P, True)
        bad = d > DEPTH_TOL
        log(f"gate self-test: {name} -> deepest {d * 100:.1f} cm {bones}, {n} buried: {'fails (right)' if bad else 'PASSES (wrong)'}")
        ok = ok and bad
    return ok


def run_checks(name, spec, solved, root, quats, S_blender, glb, info, stance, pen):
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
                               "frames": [int(s_from[kw]), int(s_at[kw])]}
    travel = root[-1] - root[0]
    res.update({"lowest_vertex_cm": round(ground * 100, 2), "boot_slide_cm": round(float(slide.max()) * 100, 2),
                "ground_speed": round(float(math.hypot(travel[0], travel[2]) / max(res["seconds"], 1e-6)), 3),
                "travel_m": [round(float(v), 3) for v in travel]})
    checks = []   # (key, failed, message)
    measured = {}   # key -> (value, "min" | "max"): the checks a clip may carry a bounded exception for
    # Planted coverage: on every frame the unprocessed source shows a foot down and still (geometric stance, not the
    # lock labels), that boot must touch the ground (lowest vertex within TOUCH), so the slide check really
    # measures it. Without this a boot held just above TOUCH would never be measured.
    res["stance"] = {}
    ix = {n: k for k, n in enumerate(glb.names)}
    for s in "LR":
        st = stance["heel"][s] | stance["toe"][s]
        # Stance slide, measured on the joints whatever their height: over each source stance run, how far the
        # ankle (heel stance) or the ball joint (toe stance) moves horizontally from where the run started.
        worst_st = 0.0
        for chan, joint in (("heel", f"{rt.SIDE[s]}Foot"), ("toe", f"{rt.SIDE[s]}ToeBase")):
            m = stance[chan][s]
            J = np.array([(S_game[t, ix[joint]] @ glb.Bind[ix[joint]])[:3, 3] for t in range(len(root))])
            if loops:
                off = root[-1] - root[0]
                off[1] = 0.0
                J = np.concatenate([J[:-1], J + off], 0)
                m = np.concatenate([m[:-1], m], 0)
            for a, b in rt.runs(m):
                worst_st = max(worst_st, float(np.linalg.norm(J[a:b][:, [0, 2]] - J[a][[0, 2]], axis=1).max()))
        res.setdefault("stance_slide_cm", {})[s] = round(worst_st * 100, 2)
        measured[f"stance_slide_{s}"] = (worst_st * 100, "max")
        checks.append((f"stance_slide_{s}", worst_st >= SLIDE_LIMIT,
                       f"{'left' if s == 'L' else 'right'} foot moves {worst_st * 100:.1f} cm during a source stance"))
        low = V[:, glb.boot_side[s], 1].min(1)
        touch = low < TOUCH
        cov = float(touch[st].mean()) if st.any() else 1.0
        res["stance"][s] = {"stance_frames": int(st.sum()), "touching_frames": int(touch.sum()),
                            "coverage": round(cov, 3),
                            "stance_height_p95_cm": round(float(np.percentile(low[st], 95)) * 100, 2) if st.any() else None}
        measured[f"stance_coverage_{s}"] = (cov, "min")
        measured[f"stance_hover_{s}"] = (float(np.percentile(low[st], 95)) * 100 if st.any() else 0.0, "max")
        checks.append((f"stance_coverage_{s}", cov < STANCE_COVERAGE,
                       f"{'left' if s == 'L' else 'right'} boot touches on {cov * 100:.0f} % of its {int(st.sum())} stance frames"))
    # Hands on grips: palm points against grip points, both carried by the skin matrices (game data).
    ix = {n: k for k, n in enumerate(glb.names)}
    grip_err = {}
    hold = {"L": np.ones(len(root), bool), "R": solved["w_right"] > 0.999}
    for s, n in (("L", "LeftHand"), ("R", "RightHand")):
        palm_rest_g = (K @ np.append(info["palm"][s], 1.0))[:3]
        grip_rest_g = (K @ np.append(info["grip_rest"][s], 1.0))[:3]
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
    # Rifle aim and stock: muzzle direction (game: forward +X, right +Z) and stock end to the right shoulder joint.
    pt = info["rifle_rest_g"]
    mz = np.array([(S_game[t, ix["Rifle"]] @ np.append(pt["muzzle"], 1))[:3] for t in range(len(root))])
    sk = np.array([(S_game[t, ix["Rifle"]] @ np.append(pt["stock_end"], 1))[:3] for t in range(len(root))])
    sh = np.array([(S_game[t, ix["RightArm"]] @ glb.Bind[ix["RightArm"]])[:3, 3] for t in range(len(root))])
    d = mz - sk
    yaw = np.degrees(np.arctan2(d[:, 2], d[:, 0]))
    pitch = np.degrees(np.arctan2(d[:, 1], np.hypot(d[:, 0], d[:, 2])))
    stock = np.linalg.norm(sk - sh, axis=1)
    aim = solved["w_aim"] > 0.999 if "w_aim" in solved else np.zeros(len(root), bool)
    res["aim_frames"] = int(aim.sum())
    if aim.any():
        res["aim_yaw_deg"] = [round(float(yaw[aim].min()), 1), round(float(yaw[aim].max()), 1)]
        res["aim_pitch_deg"] = [round(float(pitch[aim].min()), 1), round(float(pitch[aim].max()), 1)]
        res["stock_to_shoulder_cm"] = round(float(stock[aim].max()) * 100, 1)
        worst = float(np.abs(yaw[aim]).max())
        checks.append(("aim_yaw", worst > AIM_YAW_LIMIT, f"aiming {worst:.1f} degrees off the clip's forward"))
        wp = float(np.abs(pitch[aim]).max())
        checks.append(("aim_pitch", wp > AIM_PITCH_LIMIT, f"muzzle {wp:.1f} degrees off level while aiming"))
        checks.append(("stock_to_shoulder", stock[aim].max() > STOCK_LIMIT,
                       f"stock {stock[aim].max() * 100:.1f} cm from the right shoulder joint while aiming"))
    depth, buried = pen
    bad = depth > DEPTH_TOL   # buried vertices are reported, not gated (see RifleContact)
    res["rifle_in_body_depth_cm"] = round(float(depth.max()) * 100, 2)
    res["rifle_in_body_buried_max"] = int(buried.max())
    res["rifle_in_body_frames"] = int(bad.sum())
    res["rifle_in_body_worst_frame"] = int(np.argmax(depth + buried))
    measured["rifle_in_body"] = (float(depth.max()) * 100, "max")
    # Report only (the user, 2026-11-30: small rifle clipping is accepted; it no longer fails a clip).
    res["rifle_in_body_report"] = (f"rifle in the body on {int(bad.sum())} frames (up to {depth.max() * 100:.1f} cm deep, "
                                   f"{int(buried.max())} vertices buried)")
    if bad.any():
        log(f"    note (not a failure): {res['rifle_in_body_report']}")
    checks.append(("decode", match > MATCH_LIMIT, f"decoded clip differs from Blender's skinning by {match * 1000:.2f} mm"))
    checks.append(("ground", ground < -GROUND_LIMIT, f"a vertex is {-ground * 100:.1f} cm below the ground"))
    checks.append(("slide", slide.max() >= SLIDE_LIMIT, f"a planted boot vertex slides {slide.max() * 100:.1f} cm"))
    if spec.get("rifle_clip", True):
        checks.append(("right_hold", grip_err["R"][1] < len(root),
                       f"right hand holds the rifle on {grip_err['R'][1]} of {len(root)} frames"))
        for s in "LR":
            e = grip_err[s][0]
            checks.append((f"grip_{s}", e is not None and e / 100 > GRIP_LIMIT,
                           f"{'left' if s == 'L' else 'right'} palm {e} cm from its grip"))
    if loops:
        seam = seam_error(quats)
        inner = interior_accel(quats)
        k = int(np.argmax(seam))
        res["seam_deg_max"] = round(float(seam.max()), 2)
        res["seam_worst_bone"] = glb.names[k]
        res["interior_accel_deg_max"] = round(float(inner.max()), 2)
        checks.append(("seam", seam.max() >= SEAM_LIMIT_DEG, f"loop seam {seam.max():.1f} degrees on {glb.names[k]}"))
    # Exceptions are bounded: {"limit": number, "reason": text} replaces the limit of that one check for this clip
    # (coverage: minimum share; slide: maximum cm; rifle_in_body: maximum vertices), and a coverage exception may
    # add "max_hover_cm" (95th percentile height of the boot over its stance frames). Anything beyond fails.
    exceptions = spec.get("exceptions", {})
    res["fails"], res["excepted"] = [], {}
    for key, bad, m in checks:
        if not bad:
            continue
        ex = exceptions.get(key)
        if ex is None or key not in measured:
            res["fails"].append(m)
            continue
        value, kind = measured[key]
        over = value < ex["limit"] if kind == "min" else value > ex["limit"]
        side = key.rsplit("_", 1)[-1]
        if "max_hover_cm" in ex:
            over = over or measured[f"stance_hover_{side}"][0] > ex["max_hover_cm"]
        if over:
            res["fails"].append(m + f" (beyond its exception limit {ex})")
        else:
            res["excepted"][key] = {"measured": m, "value": round(value, 3), "limit": ex["limit"], "reason": ex["reason"]}
    res["unused_exceptions"] = [k for k in exceptions if not any(key == k and bad for key, bad, _ in checks)]
    return res


def clip_stance(solved, n_frames):
    """Geometric stance (retarget.geometric_stance on the unprocessed source joints) on the clip's output frames."""
    src_name = str(solved["source"])
    src = rt.Source(os.path.join(MOTION, "bvh", "direct", "attempts", f"{src_name}.bvh"),
                    os.path.join(MOTION, "npz", "direct", f"{src_name}.npz"), REFERENCE)
    first = int(solved["frames"][0])
    idx = np.arange(first, first + n_frames)
    if bool(solved["loop"]):
        idx[-1] = first        # the closing frame is frame 0 again
    return {"heel": {s: src.geo_heel[s][idx] for s in "LR"}, "toe": {s: src.geo_toe[s][idx] for s in "LR"}}


def export_all(arm, mesh, rig, specs, names, force):
    """Everything goes to a staging folder first; the assets are replaced only when every clip passes."""
    import shutil
    stage = os.path.join(MOTION, "staging")
    if os.path.exists(stage):
        shutil.rmtree(stage)
    os.makedirs(os.path.join(stage, "anim"))
    missing = [n for n in names if not os.path.exists(os.path.join(RETARGET_DIR, f"{n}.npz"))]
    if missing:
        log("not solved: " + ", ".join(missing))
        return missing
    paths = {"a": os.path.join(stage, "soldier_skinned.glb"), "b": os.path.join(stage, "soldier_skinned_b.glb")}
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
    # Points the game needs on the rifle, in the Rifle joint's own frame (multiply by the joint's model matrix).
    ir = glb.names.index("Rifle")
    pts = {"muzzle": [0.69, 0.0, 0.042], "sight": rt.SIGHT.tolist(), "stock_end": rt.STOCK_END.tolist(),
           "grip_right": rt.GRIP_R.tolist(), "grip_left": rt.GRIP_L.tolist()}
    rifle_local, rifle_rest_g = {}, {}
    for k, v in pts.items():
        rifle_rest_g[k] = (K @ B_rifle_frame @ np.append(v, 1.0))[:3]
        rifle_local[k] = [round(float(c), 5) for c in (glb.IBM[ir] @ np.append(rifle_rest_g[k], 1.0))[:3]]
    with open(os.path.join(RETARGET_DIR, "rifle_points.json"), "w", encoding="utf-8") as f:
        json.dump({"note": "Rifle joint local coordinates (glTF joint frame of soldier_skinned.glb)", **rifle_local}, f, indent=1)
    log("rifle points (Rifle joint local): " + json.dumps(rifle_local))
    info = {"palm": ret0.palm, "grip_rest": grip_rest, "rifle_rest_g": rifle_rest_g}
    results, failed = {}, []
    checks_path = os.path.join(RETARGET_DIR, "checks.json")
    for name in names:
        solved = dict(np.load(os.path.join(RETARGET_DIR, f"{name}.npz")))
        root, quats, S = clip_tracks(solved["P"], rig, glb)
        loops = bool(solved["loop"])
        if loops:
            err = max(rt.rot_angle_deg(quat_to_mat(quats[-1, j]) @ quat_to_mat(quats[0, j]).T) for j in range(quats.shape[1]))
            if err > 0.5:
                raise ValueError(f"{name}: closing frame is {err:.2f} degrees from frame 0; the loop solve is broken")
            quats[-1] = quats[0]
            root[-1, 1] = root[0, 1]
            S[-1] = decode_like_game(root[-1:], quats[-1:], glb)[0]
        spec = specs["clips"][name]
        pen = rifle_body_penetration(rig, mesh, solved["P"], solved["w_right"] > 0.5, solved["w_aim"] > 0.5)
        res = run_checks(name, spec, solved, root, quats, S, glb, info, clip_stance(solved, len(root)), pen)
        res["source"] = str(solved["source"])
        res["source_frames"] = [int(v) for v in solved["frames"]]
        if res["fails"]:
            failed.append(name)
            log(f"{name}: FAIL " + "; ".join(res["fails"]))
        else:
            out = os.path.join(stage, "anim", f"{name}.wlanim")
            write_wlanim(out, glb.names, glb.parents, rt.FPS, loops, root, quats)
            n2, p2, fps2, l2, r2, q2 = read_wlanim(out)
            assert n2 == glb.names and p2 == glb.parents and l2 == loops
            assert np.abs(r2 - root).max() < 1e-5 and np.abs(q2 - quats).max() < 1e-5
            res["bytes"] = os.path.getsize(out)
            log(f"{name}: ok")
        results[name] = res
        with open(checks_path, "w", encoding="utf-8") as f:
            json.dump(results, f, indent=1)
    if failed or set(names) != set(specs["clips"]) or RETARGET_DIR != DEFAULT_RETARGET_DIR:
        log("assets left unchanged (" + ("checks failed" if failed else "not the full default set") + ")")
        return failed
    # All clips passed: replace the assets and remove .wlanim files no clip owns any more.
    os.makedirs(ANIM_DIR, exist_ok=True)
    for f in os.listdir(ANIM_DIR):
        if f.endswith(".wlanim") and f[:-7] not in names:
            os.remove(os.path.join(ANIM_DIR, f))
            log(f"removed stale {f}")
    for n in names:
        shutil.copyfile(os.path.join(stage, "anim", f"{n}.wlanim"), os.path.join(ANIM_DIR, f"{n}.wlanim"))
    for p_ in paths.values():
        shutil.copyfile(p_, os.path.join(common.MODELS, os.path.basename(p_)))
    log(f"assets updated: {len(names)} clips, 2 glbs")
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
    global REVIEW_DIR, RETARGET_DIR, NO_CONTACTS
    args = common.script_args()
    if "--retarget-dir" in args:
        RETARGET_DIR = args[args.index("--retarget-dir") + 1]
    NO_CONTACTS = "--no-contacts" in args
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
    elif stage == "gatetest":
        if not gate_selftest(arm, mesh, rig):
            log("gate self-test FAILED")
            sys.stdout.flush()
            os._exit(1)
        log("gate self-test passed")
    elif stage == "reel":
        make_reel(names, specs)
    else:
        raise SystemExit(__doc__)
    sys.stdout.flush()
    os._exit(0)


if __name__ == "__main__":
    main()
