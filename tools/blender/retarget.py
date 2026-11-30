"""Retarget Kimodo SOMA-30 BVH motion (tools/motion, task 1) onto SoldierRig (stage 2, task 2).

Library used by export_clips.py inside Blender (`soldier.blend` open). The retarget rule of tools/motion/README.md:
nothing is copied by bone name or against SoldierRig's own A-pose rest.

1. Source world orientations. The BVH rest is Kimodo's standard T-pose and every BVH bone frame equals the world axes,
   so a joint's world rotation W_j(t) is its rotation relative to the T-pose. Kimodo axes (Y up, facing +Z, left +X)
   become the rig's Blender axes (Z up, facing -Y, left +X) through M: (x, y, z) -> (x, -z, y).
2. SoldierRig's T-pose. For each soldier bone, A_i is the smallest rotation taking its rest (A-pose) direction to the
   direction of the matching SOMA segment in the T-pose (soma30_reference.json); A_i @ Rest_i is the bone in the T-pose.
3. Transfer. Soldier bone world rotation R_i(t) = W_src(t) @ A_i @ Rest_i; heads follow from the soldier's own bone
   lengths. The hips path is the SOMA hips path scaled by the leg-length ratio.
4. Solve from world positions. Legs: two-bone IK to the ankles; while Kimodo's own contact prediction (NPZ
   foot_contacts: heel, toe) says a foot is down it is locked (heel phase: ankle fixed; toe phase: ball fixed, the foot
   rolls over it) and the sole is put on the ground (z = 0) from the real boot vertices. Arms: the rifle is a bone,
   child of LeftHand and rigid to it; its wanted frame comes from the source hands ("carry"), the right shoulder
   pocket ("aim") or the left hand alone ("left"); the left arm is solved to hold it, the right arm to its pistol
   grip. Fingers curl round the grips. Whole-mesh skinning then checks nothing is under the ground and lifts the body
   (or the rifle) where it is, smoothed over time.

Matrices are 4x4 / 3x3 numpy arrays in Blender armature space, pose matrices like PoseBone.matrix.
"""
import json
import math

import numpy as np

FPS = 30.0
M_K2B = np.array([[1.0, 0, 0], [0, 0, -1.0], [0, 1.0, 0]])   # Kimodo (Y up, +Z front) -> Blender (Z up, -Y front)

# Soldier bone -> (SOMA joint whose world rotation drives it, SOMA joint at the end of the matching segment, or a
# T-pose direction in Kimodo axes where the segment has no single child).
MAP = {
    "Hips": ("Hips", "Spine1"), "Spine": ("Spine1", "Spine2"), "Spine1": ("Spine2", "Chest"),
    "Spine2": ("Chest", "Neck1"), "Neck": ("Neck1", "Neck2"), "Head": ("Head", (0.0, 1.0, 0.0)),
}
for _s in ("Left", "Right"):
    MAP.update({
        f"{_s}Shoulder": (f"{_s}Shoulder", f"{_s}Arm"), f"{_s}Arm": (f"{_s}Arm", f"{_s}ForeArm"),
        f"{_s}ForeArm": (f"{_s}ForeArm", f"{_s}Hand"), f"{_s}Hand": (f"{_s}Hand", f"{_s}HandMiddleEnd"),
        f"{_s}UpLeg": (f"{_s}Leg", f"{_s}Shin"), f"{_s}Leg": (f"{_s}Shin", f"{_s}Foot"),
        f"{_s}Foot": (f"{_s}Foot", f"{_s}ToeBase"), f"{_s}ToeBase": (f"{_s}ToeBase", (0.0, 0.0, 1.0)),
    })
SIDE = {"L": "Left", "R": "Right"}
SWING_CLEAR = 0.018   # metres a swinging boot keeps above the ground

# Rifle frame (x forward along the bore, y left, z up; origin at the top of the pistol grip), as build_soldier.py.
GRIP_R = np.array([0.0, 0.0, -0.05])
GRIP_L = np.array([0.22, 0.0, -0.012])
STOCK_END = np.array([-0.37, 0.0, 0.02])
SIGHT = np.array([0.03, 0.0, 0.095])
HAND_DIR = {"R": np.array([0.9, 0.0, -0.42]), "L": np.array([0.25, -0.85, 0.45])}   # finger direction, rifle frame
PALM_N = {"R": np.array([0.0, 1.0, 0.0]), "L": np.array([0.0, 0.0, 1.0])}           # palm normal, rifle frame
GRIP_OFFSET = 0.03
CURL = (1.2, 1.25, 0.5)        # index base, index tip (added to the base), thumb; radians, as build_soldier.py
POCKET = np.array([0.045, -0.06, -0.035])   # stock in the shoulder pocket, chest rest frame offset from the shoulder
# Rifle bone axes in the rifle frame: bone Y along the bore, bone Z up (bone X = Y x Z).
Q_RIFLE_BONE = np.array([[0.0, 1.0, 0.0], [-1.0, 0.0, 0.0], [0.0, 0.0, 1.0]])


# ------------------------------------------------------------------------------------------------ small maths

def norm(v):
    v = np.asarray(v, float)
    n = np.linalg.norm(v)
    return v / n if n > 1e-12 else v


def rot_axis_angle(axis, angle):
    x, y, z = norm(axis)
    c, s, C = math.cos(angle), math.sin(angle), 1 - math.cos(angle)
    return np.array([[c + x * x * C, x * y * C - z * s, x * z * C + y * s],
                     [y * x * C + z * s, c + y * y * C, y * z * C - x * s],
                     [z * x * C - y * s, z * y * C + x * s, c + z * z * C]])


def rot_min(a, b):
    """Smallest rotation taking direction a to direction b."""
    a, b = norm(a), norm(b)
    v = np.cross(a, b)
    s, c = np.linalg.norm(v), float(np.dot(a, b))
    if s < 1e-9:
        if c > 0:
            return np.eye(3)
        return rot_axis_angle(np.cross(a, [1.0, 0, 0] if abs(a[0]) < 0.9 else [0, 1.0, 0]), math.pi)
    return rot_axis_angle(v / s, math.atan2(s, c))


def frame_from(y_axis, z_hint):
    y = norm(y_axis)
    x = np.cross(y, z_hint)
    if np.linalg.norm(x) < 1e-6:
        x = np.cross(y, [1.0, 0, 0] if abs(y[0]) < 0.9 else [0, 1.0, 0])
    x = norm(x)
    return np.stack([x, y, np.cross(x, y)], axis=1)


def rot_between_frames(y0, h0, y1, h1):
    return frame_from(y1, h1) @ frame_from(y0, h0).T


def log_rot(R):
    c = max(-1.0, min(1.0, (np.trace(R) - 1) / 2))
    ang = math.acos(c)
    if ang < 1e-9:
        return np.zeros(3)
    if ang > math.pi - 1e-5:
        w, v = np.linalg.eigh((R + R.T) / 2)
        return v[:, np.argmax(w)] * ang
    axis = np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]]) / (2 * math.sin(ang))
    return axis * ang


def exp_rot(w):
    a = np.linalg.norm(w)
    return np.eye(3) if a < 1e-12 else rot_axis_angle(w / a, a)


def rot_angle_deg(R):
    return math.degrees(math.acos(max(-1.0, min(1.0, (np.trace(R) - 1) / 2))))


def mat4(R, t):
    m = np.eye(4)
    m[:3, :3] = R
    m[:3, 3] = t
    return m


def rifle_axes(forward, up=(0.0, 0.0, 1.0)):
    x = norm(forward)
    y = norm(np.cross(up, x))
    return np.stack([x, y, np.cross(x, y)], axis=1)


def blend_mats(a, b, t):
    """Rigid blend of two 4x4 transforms (rotation along the shortest arc, translation linear)."""
    R = exp_rot(log_rot(b[:3, :3] @ a[:3, :3].T) * t) @ a[:3, :3]
    return mat4(R, a[:3, 3] * (1 - t) + b[:3, 3] * t)


def twist_about(D, axis):
    """Twist angle of rotation D about `axis` (swing-twist decomposition)."""
    w = log_rot(D)
    ang = np.linalg.norm(w)
    if ang < 1e-9:
        return 0.0
    a = norm(axis)
    qw, qv = math.cos(ang / 2), math.sin(ang / 2) * (w / ang)
    return 2 * math.atan2(float(np.dot(qv, a)), qw)


def runs(mask):
    """[start, end) index pairs of True runs."""
    out, start = [], None
    for i, m in enumerate(mask):
        if m and start is None:
            start = i
        elif not m and start is not None:
            out.append((start, i)); start = None
    if start is not None:
        out.append((start, len(mask)))
    return out


def clean_mask(mask, min_run=3, max_gap=2):
    m = np.array(mask, bool)
    for a, b in runs(~m):
        if 0 < a and b < len(m) and b - a <= max_gap:
            m[a:b] = True
    for a, b in runs(m):
        if b - a < min_run:
            m[a:b] = False
    return m


def smooth_up(x, radius=4, sigma=2.0, cyclic=False):
    """A smooth curve that is never below x: running max, then a gaussian blur, then max with x again. cyclic: x's
    last value closes a loop (equals the first), and the smoothing wraps round."""
    if cyclic:
        core = x[:-1]
        pad = radius + 4 * int(sigma) + 4
        ext = np.concatenate([core[-pad:], core, core[:pad]])
        sm = smooth_up(ext, radius, sigma)[pad:pad + len(core)]
        return np.append(sm, sm[0])
    n = len(x)
    mx = np.array([x[max(0, i - radius):i + radius + 1].max() for i in range(n)])
    k = np.exp(-0.5 * (np.arange(-3 * int(sigma) - 1, 3 * int(sigma) + 2) / sigma) ** 2)
    k /= k.sum()
    pad = len(k) // 2
    sm = np.convolve(np.pad(mx, pad, mode="edge"), k, mode="valid")
    return np.maximum(sm, x)


# ------------------------------------------------------------------------------------------------ BVH source

def read_bvh(path):
    """Kimodo BVH (npz_to_bvh.py layout) -> names, parents, world positions (T,J,3), world rotations (T,J,3,3),
    in Kimodo axes. Numpy only; the channel order is taken from the file (R = product in listed order)."""
    tokens = open(path, encoding="ascii").read().split()
    i, names, parents, offsets, channels, stack, last = 0, [], [], [], [], [], None
    while tokens[i] != "MOTION":
        tok = tokens[i]
        if tok in ("ROOT", "JOINT"):
            names.append(tokens[i + 1]); parents.append(stack[-1] if stack else -1)
            offsets.append(None); channels.append([]); last = len(names) - 1; i += 2
        elif tok == "End":
            names.append(None); parents.append(stack[-1]); offsets.append(None); channels.append([])
            last = len(names) - 1; i += 2
        elif tok == "{":
            stack.append(last); i += 1
        elif tok == "}":
            stack.pop(); i += 1
        elif tok == "OFFSET":
            offsets[last] = np.array([float(v) for v in tokens[i + 1:i + 4]]); i += 4
        elif tok == "CHANNELS":
            n = int(tokens[i + 1]); channels[last] = tokens[i + 2:i + 2 + n]; i += 2 + n
        else:
            i += 1
    frames, frame_time = int(tokens[i + 2]), float(tokens[i + 5])
    i += 6
    width = sum(len(c) for c in channels)
    data = np.array([float(v) for v in tokens[i:i + frames * width]]).reshape(frames, width)
    T = frames
    rot, pos, col = [None] * len(names), [None] * len(names), 0
    for j in range(len(names)):
        local_t = np.tile(offsets[j], (T, 1))
        R = np.tile(np.eye(3), (T, 1, 1))
        for ch in channels[j]:
            v = data[:, col]; col += 1
            if ch.endswith("position"):
                local_t[:, "XYZ".index(ch[0])] += v
            else:
                a = np.radians(v)
                c, s = np.cos(a), np.sin(a)
                m = np.tile(np.eye(3), (T, 1, 1))
                if ch[0] == "X":
                    m[:, 1, 1], m[:, 1, 2], m[:, 2, 1], m[:, 2, 2] = c, -s, s, c
                elif ch[0] == "Y":
                    m[:, 0, 0], m[:, 0, 2], m[:, 2, 0], m[:, 2, 2] = c, s, -s, c
                else:
                    m[:, 0, 0], m[:, 0, 1], m[:, 1, 0], m[:, 1, 1] = c, -s, s, c
                R = R @ m
        p = parents[j]
        if p < 0:
            rot[j], pos[j] = R, local_t
        else:
            rot[j] = rot[p] @ R
            pos[j] = pos[p] + np.einsum("tij,tj->ti", rot[p], local_t)
    keep = [j for j in range(len(names)) if names[j] is not None]
    idx = {j: k for k, j in enumerate(keep)}
    return ([names[j] for j in keep], [idx.get(parents[j], -1) for j in keep],
            np.stack([pos[j] for j in keep], 1), np.stack([rot[j] for j in keep], 1), 1.0 / frame_time)


STANCE_HEIGHT = 0.04    # metres above the joint's own floor (5th percentile of its height in the clip)
STANCE_SPEED = 0.30     # metres per second, horizontal


def geometric_stance(p, fps=FPS):
    """Frames where a foot joint (positions (T, 3), Z up, unprocessed source motion) is down and still: within
    STANCE_HEIGHT of its floor and slower than STANCE_SPEED horizontally. Runs shorter than 3 frames are dropped."""
    z = p[:, 2]
    floor = np.percentile(z, 5)
    v = np.linalg.norm(np.gradient(p[:, :2], axis=0), axis=1) * fps
    m = (z < floor + STANCE_HEIGHT) & (v < STANCE_SPEED)
    return clean_mask(m, min_run=3, max_gap=1)


class Source:
    """One source clip in Blender axes: world positions P (T,J,3), world rotations W (T,J,3,3), contacts."""

    def __init__(self, bvh_path, npz_path, reference_path):
        names, parents, P, W, fps = read_bvh(bvh_path)
        if abs(fps - FPS) > 0.01:
            raise ValueError(f"{bvh_path}: {fps} fps, expected {FPS}")
        self.names, self.parents = names, parents
        self.ix = {n: k for k, n in enumerate(names)}
        self.P = np.einsum("ij,tkj->tki", M_K2B, P)
        self.W = np.einsum("ij,tkjl,ml->tkim", M_K2B, W, M_K2B)
        ref = json.load(open(reference_path, encoding="utf-8"))
        self.tpose = {j["name"]: M_K2B @ np.array(j["rest_world_position"]) for j in ref["joints"]}
        fc = np.load(npz_path)["foot_contacts"].astype(float)   # [L_heel, L_toe, L_toeend, R_heel, R_toe, R_toeend]
        if len(fc) != len(self.P):
            raise ValueError(f"{npz_path}: {len(fc)} contact frames, BVH has {len(self.P)}")
        self.kimodo_heel = {"L": fc[:, 0] > 0.5, "R": fc[:, 3] > 0.5}
        self.kimodo_toe = {"L": fc[:, 1] > 0.5, "R": fc[:, 4] > 0.5}
        self.geo_heel, self.geo_toe = {}, {}
        for s_, n_ in (("L", "Left"), ("R", "Right")):
            self.geo_heel[s_] = geometric_stance(self.P[:, self.ix[f"{n_}Foot"]])
            self.geo_toe[s_] = geometric_stance(self.P[:, self.ix[f"{n_}ToeBase"]])
        # Locks use Kimodo's predicted contacts. geo_* (stance seen in the unprocessed source geometry: low and still)
        # is not used for locking; export_clips.py uses it to decide which frames the slide check must measure.
        self.heel, self.toe = self.kimodo_heel, self.kimodo_toe
        self.T = len(self.P)

    def leg_length(self):
        t = self.tpose
        return float(np.mean([np.linalg.norm(t[f"{s}Shin"] - t[f"{s}Leg"]) + np.linalg.norm(t[f"{s}Foot"] - t[f"{s}Shin"])
                              for s in ("Left", "Right")]))

    def segment_dir(self, bone):
        j, end = MAP[bone]
        if isinstance(end, tuple):
            return norm(M_K2B @ np.array(end))
        return norm(self.tpose[end] - self.tpose[j])

    def hips_forward(self, t):
        # Front plus up, flattened: standing that is the front, lying face down it is toward the head.
        W = self.W[t, self.ix["Hips"]]
        f = W @ np.array([0.0, -1.0, 0.0]) + W @ np.array([0.0, 0.0, 1.0])
        return norm(np.array([f[0], f[1], 0.0]))


def find_loop(src, start_min, min_len, max_len, end_max=None):
    """Best cycle [a, b] (b closes it): smallest pose difference between a and b, in local joint rotations (degrees,
    summed), hips height and hips velocity, also one frame either side (so the motion continues, not just matches)."""
    J = src.W.shape[1]
    par = src.parents
    local = np.array([[src.W[t, j] if par[j] < 0 else src.W[t, par[j]].T @ src.W[t, j] for j in range(J)]
                      for t in range(src.T)])
    hips = src.P[:, src.ix["Hips"]]
    vel = np.gradient(hips, axis=0) * FPS
    end_max = src.T - 2 if end_max is None else end_max
    best = None
    for a in range(max(start_min, 1), end_max - min_len):
        for b in range(a + min_len, min(a + max_len, end_max) + 1):
            cost = 0.0
            for d in (-1, 0, 1):
                ang = np.arccos(np.clip((np.einsum("jii->j", np.einsum("jab,jcb->jac", local[a + d], local[b + d])) - 1) / 2, -1, 1))
                cost += math.degrees(float(ang.sum()))
            # heading-free velocity: horizontal speed and vertical velocity
            sa, sb = np.linalg.norm(vel[a, :2]), np.linalg.norm(vel[b, :2])
            cost += 100 * abs(hips[a, 2] - hips[b, 2]) / 0.01 * 0.1 + 20 * abs(sa - sb) + 20 * abs(vel[a, 2] - vel[b, 2])
            if best is None or cost < best[0]:
                best = (cost, a, b)
    return best[1], best[2], best[0]


def prepare_frames(src, first, last, loop, seam_fade=True):
    """The clip's source frames as arrays in clip space (hips over the origin at frame 0, facing / travelling -Y):
    W (N,J,3,3), hips (N,3), heel/toe contact masks. A loop's last frame closes the cycle: rotations equal frame 0's
    (the difference between the source frames is spread linearly over the cycle, per joint in world space), hips
    height equals frame 0's and the hips are one cycle further on."""
    idx = np.arange(first, last + 1)
    W = src.W[idx].copy()
    hips = src.P[idx, src.ix["Hips"]].copy()
    heel = {s: src.heel[s][idx].copy() for s in "LR"}
    toe = {s: src.toe[s][idx].copy() for s in "LR"}
    n = len(idx) - 1
    if loop:
        # Cross-fade the cycle's last K frames into the source frames that lead into its first frame, so the motion
        # arrives at frame 0 with the velocity it really has there (not only the same pose).
        K = min(12, n // 3, first) if seam_fade else 0
        if K >= 2:
            cyc_h = src.P[last, src.ix["Hips"]] - src.P[first, src.ix["Hips"]]
            for k in range(n - K, n + 1):
                u = (k - (n - K)) / K
                sw = u * u * (3 - 2 * u)
                e = first + k - n            # the frame leading into `first`
                for j in range(W.shape[1]):
                    W[k, j] = exp_rot(log_rot(src.W[e, j] @ W[k, j].T) * sw) @ W[k, j]
                hips[k] = hips[k] * (1 - sw) + (src.P[e, src.ix["Hips"]] + cyc_h) * sw
                if sw >= 0.5:
                    for s_ in "LR":
                        heel[s_][k], toe[s_][k] = src.heel[s_][e], src.toe[s_][e]
        w = np.arange(n + 1) / n
        for j in range(W.shape[1]):
            E = log_rot(W[0, j] @ W[n, j].T)
            for t in range(n + 1):
                W[t, j] = exp_rot(E * w[t]) @ W[t, j]
        hips[:, 2] += w * (hips[0, 2] - hips[n, 2])
        if np.linalg.norm(hips[n, :2] - hips[0, :2]) < 0.15:
            # A stationary loop (idle, aiming): no travel per cycle, or planted feet would creep away pass by pass.
            hips[:, :2] += np.outer(w, hips[0, :2] - hips[n, :2])
        for s in "LR":   # the closing frame is frame 0 again
            heel[s][n], toe[s][n] = heel[s][0], toe[s][0]
        travel = hips[n] - hips[0]
        forward = norm([travel[0], travel[1], 0.0]) if np.linalg.norm(travel[:2]) > 1e-6 else src.hips_forward(first)
    else:
        forward = src.hips_forward(first)
    # Turn about Z so `forward` becomes -Y, and put the frame-0 hips over the origin.
    yaw = math.atan2(-forward[0], -forward[1])
    Rz = rot_axis_angle([0, 0, 1], yaw)
    W = np.einsum("ij,tkjl->tkil", Rz, W)
    hips = hips @ Rz.T
    hips[:, :2] -= hips[0, :2]
    return W, hips, heel, toe


# ------------------------------------------------------------------------------------------------ the rig

class Rig:
    """SoldierRig rest data (armature space) and the skinned mesh as arrays for fast linear blend skinning."""

    def __init__(self, arm_obj, mesh_obj, bone_order):
        self.names = list(bone_order)
        self.ix = {n: k for k, n in enumerate(self.names)}
        bones = arm_obj.data.bones
        self.parent = [self.ix[bones[n].parent.name] if bones[n].parent else -1 for n in self.names]
        for i, p in enumerate(self.parent):
            if p >= i:
                raise ValueError(f"bone order: {self.names[i]} comes before its parent")
        self.B = np.array([np.array(bones[n].matrix_local) for n in self.names])
        self.Binv = np.linalg.inv(self.B)
        self.head = self.B[:, :3, 3].copy()
        self.off = np.zeros((len(self.names), 3))   # head offset in the parent's rest frame
        for i, p in enumerate(self.parent):
            if p >= 0:
                self.off[i] = self.B[p][:3, :3].T @ (self.head[i] - self.head[p])
        me = mesh_obj.data
        V = len(me.vertices)
        self.rest = np.array([v.co[:] for v in me.vertices])
        self.polys = [tuple(pl.vertices) for pl in me.polygons]
        gname = {g.index: g.name for g in mesh_obj.vertex_groups}
        idx, wts = np.zeros((V, 4), int), np.zeros((V, 4))
        for v in me.vertices:
            gw = sorted(((g.weight, self.ix[gname[g.group]]) for g in v.groups
                         if gname[g.group] in self.ix and g.weight > 0), reverse=True)[:4]
            if not gw:
                raise ValueError(f"vertex {v.index} has no bone weight")
            tot = sum(w for w, _ in gw)
            for k, (w, b) in enumerate(gw):
                idx[v.index, k], wts[v.index, k] = b, w / tot
        self.vidx, self.vw = idx, wts
        self.rest_h = np.concatenate([self.rest, np.ones((V, 1))], 1)
        dom = idx[:, 0]
        self.verts_of = {n: np.nonzero(dom == self.ix[n])[0] for n in self.names}
        self.foot_verts = {s: np.concatenate([self.verts_of[f"{SIDE[s]}Foot"], self.verts_of[f"{SIDE[s]}ToeBase"]])
                           for s in "LR"}
        self.rifle_verts = self.verts_of.get("Rifle", np.zeros(0, int))
        # Rest foot vertices in their dominant bone's frame (rigid approximation used while solving the soles).
        self.foot_local = {}
        for s in "LR":
            vs = self.foot_verts[s]
            self.foot_local[s] = (dom[vs], np.einsum("vab,vb->va", self.Binv[dom[vs]], self.rest_h[vs])[:, :3])

    def skin(self, Pm, subset=None):
        """Linear blend skinning: pose matrices (J,4,4) -> vertex positions (V,3), or those of `subset`."""
        S = np.einsum("jab,jbc->jac", Pm, self.Binv)[:, :3, :]
        idx = self.vidx if subset is None else self.vidx[subset]
        w = self.vw if subset is None else self.vw[subset]
        v = self.rest_h if subset is None else self.rest_h[subset]
        out = np.zeros((len(v), 3))
        for k in range(4):
            out += w[:, k:k + 1] * np.einsum("vab,vb->va", S[idx[:, k]], v)
        return out

    def palm_rest(self, s):
        n = SIDE[s]
        vs = np.concatenate([self.verts_of[f"{n}{b}"] for b in ("Hand", "HandIndex1", "HandIndex2", "HandThumb1")])
        return self.rest[vs].mean(0)


def two_bone(a, target, l1, l2, pole_dir):
    d_vec = target - a
    dist = np.linalg.norm(d_vec)
    d = min(max(dist, abs(l1 - l2) + 1e-4), l1 + l2 - 1e-4)
    direction = d_vec / max(dist, 1e-9)
    x = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
    h = math.sqrt(max(l1 * l1 - x * x, 0.0))
    q = pole_dir - direction * np.dot(pole_dir, direction)
    if np.linalg.norm(q) < 1e-6:
        q = np.cross(direction, [1.0, 0, 0])
    return a + direction * x + norm(q) * h


# ------------------------------------------------------------------------------------------------ the solver

class Retargeter:
    def __init__(self, rig, src=None):
        """src None: only the rig-side relations (hand <-> rifle), e.g. to place the Rifle bone."""
        self.rig, self.src = rig, src
        r = rig
        if src is not None:
            legs = np.mean([np.linalg.norm(r.head[r.ix[f"{s}Leg"]] - r.head[r.ix[f"{s}UpLeg"]]) +
                            np.linalg.norm(r.head[r.ix[f"{s}Foot"]] - r.head[r.ix[f"{s}Leg"]]) for s in ("Left", "Right")])
            self.scale = legs / src.leg_length()
            self.A = {b: rot_min(r.B[r.ix[b]][:3, 1], src.segment_dir(b)) for b in MAP}
        self.palm = {s: r.palm_rest(s) for s in "LR"}
        self.prev_twist = {}
        self._hand_offsets()

    def _hand_offsets(self):
        """Constant hand <-> rifle relations: rifle = hand pose @ O[s]; finger local rotations for a grip."""
        r = self.rig
        self.O, self.finger_local = {}, {}
        for s in "LR":
            n = SIDE[s]
            ih = r.ix[f"{n}Hand"]
            f_dir = norm(HAND_DIR[s])
            palm_n = norm(PALM_N[s] - f_dir * np.dot(PALM_N[s], f_dir))
            f0 = r.B[ih][:3, 1]
            p0 = np.array([-1.0, 0, 0]) if s == "L" else np.array([1.0, 0, 0])
            p0 = norm(p0 - f0 * np.dot(p0, f0))
            R_hand = rot_between_frames(f0, p0, f_dir, palm_n)
            grip = GRIP_R if s == "R" else GRIP_L
            wrist = grip - palm_n * GRIP_OFFSET - R_hand @ (self.palm[s] - r.head[ih])
            Hw = R_hand @ r.B[ih][:3, :3]
            self.O[s] = np.linalg.inv(mat4(Hw, wrist))
            axis = norm(np.cross(f_dir, palm_n))
            for tight, key in ((1.0, "grip"), (0.5, "free")):
                for f, ang in (("HandIndex1", CURL[0]), ("HandIndex2", CURL[0] + CURL[1]), ("HandThumb1", CURL[2])):
                    fi = r.ix[f"{n}{f}"]
                    Fw = rot_axis_angle(axis, ang * tight) @ R_hand @ r.B[fi][:3, :3]
                    self.finger_local[(s, f, key)] = Hw.T @ Fw

    def rifle_bone_rest(self):
        """Rest matrix for the Rifle bone: the rifle held by the left hand's rest pose."""
        r = self.rig
        return r.B[r.ix["LeftHand"]] @ self.O["L"] @ mat4(Q_RIFLE_BONE, np.zeros(3))

    # ---- kinematics
    def transfer(self, Wt):
        r = self.rig
        R = np.array(r.B[:, :3, :3])
        for bone, (j, _) in MAP.items():
            i = r.ix[bone]
            R[i] = Wt[self.src.ix[j]] @ self.A[bone] @ r.B[i][:3, :3]
        return R

    def heads(self, R, hips_head):
        r = self.rig
        h = np.zeros((len(r.names), 3))
        for i, p in enumerate(r.parent):
            h[i] = hips_head if p < 0 else h[p] + R[p] @ r.off[i]
        return h

    def mats(self, R, hips_head):
        h = self.heads(R, hips_head)
        return np.array([mat4(R[i], h[i]) for i in range(len(R))]), h

    def keep_children(self, R, bone, old):
        """After `bone`'s world rotation changed from `old`, its descendants keep their local rotations."""
        r = self.rig
        b = r.ix[bone]
        D = R[b] @ old.T
        stack = [c for c, p in enumerate(r.parent) if p == b]
        while stack:
            c = stack.pop()
            R[c] = D @ R[c]
            stack.extend(k for k, p in enumerate(r.parent) if p == c)

    def solve_limb(self, R, hips_head, upper, lower, end, target, pole_point):
        """Two-bone IK: turns `upper`, then `lower`, minimally from their current rotations so `end`'s head reaches
        `target` with the middle joint toward `pole_point`. Descendants keep their local rotations. Returns the miss."""
        r = self.rig
        iu, il, ie = r.ix[upper], r.ix[lower], r.ix[end]
        h = self.heads(R, hips_head)
        a = h[iu]
        l1, l2 = np.linalg.norm(h[il] - a), np.linalg.norm(h[ie] - h[il])
        mid = two_bone(a, target, l1, l2, pole_point - a)
        old = R[iu].copy()
        R[iu] = rot_min(h[il] - a, mid - a) @ R[iu]
        self.keep_children(R, upper, old)
        h = self.heads(R, hips_head)
        reach = a + (target - a) if np.linalg.norm(target - a) < l1 + l2 - 1e-4 else a + norm(target - a) * (l1 + l2 - 1e-4)
        old = R[il].copy()
        R[il] = rot_min(h[ie] - h[il], reach - h[il]) @ R[il]
        self.keep_children(R, lower, old)
        return float(np.linalg.norm(self.heads(R, hips_head)[ie] - target))

    def sole_lift(self, s, R_foot, R_toe, ankle):
        """How far the foot must go up for its lowest boot vertex to be on the ground (negative: it is above)."""
        r = self.rig
        dom, local = r.foot_local[s]
        n = SIDE[s]
        toe_head = ankle + R_foot @ r.off[r.ix[f"{n}ToeBase"]]
        is_toe = dom == r.ix[f"{n}ToeBase"]
        z = np.where(is_toe, (local @ R_toe.T)[:, 2] + toe_head[2], (local @ R_foot.T)[:, 2] + ankle[2])
        return -float(z.min())

    def chest_frame(self, R):
        r = self.rig
        i = r.ix["Spine2"]
        D = R[i] @ r.B[i][:3, :3].T
        return D, norm(D @ np.array([0.0, -1.0, 0.0])), norm(D @ np.array([0.0, 0.0, 1.0]))

    def palm_world(self, Pm, s):
        r = self.rig
        ih = r.ix[f"{SIDE[s]}Hand"]
        return (Pm[ih] @ r.Binv[ih] @ np.append(self.palm[s], 1.0))[:3]

    def wanted_rifle(self, mode, Pm, R, h, spec=None):
        """The rifle frame (4x4) a mode asks for, from the transferred (FK) pose.
        ready: stock in the right shoulder pocket, muzzle along spec["ready_dir"] in the chest's rest frame (front -Y,
               left +X, up +Z; default low ready, down and a little left), so the rifle rides with the torso;
        aim:   stock in the pocket, pointing at the source's left hand (spec["aim_from"] = "hands") or level along
               the chest's heading pitched by spec["aim_pitch"] degrees ("chest");
        carry: from the source hands (right palm on the pistol grip, barrel toward the left palm);
        left:  rigid in the transferred left hand (right arm free)."""
        spec = spec or {}
        r = self.rig
        D, fwd, up = self.chest_frame(R)
        if mode == "left":
            return Pm[r.ix["LeftHand"]] @ self.O["L"]
        if mode == "crawl":
            # Held in the left hand by the handguard, lying on its side (crawl_cant), muzzle forward along the
            # pelvis' heading (steadier than the chest while crawling).
            ih = r.ix["Hips"]
            Dh = R[ih] @ r.B[ih][:3, :3].T
            hf, hu = Dh @ np.array([0.0, -1.0, 0.0]), Dh @ np.array([0.0, 0.0, 1.0])
            flat = norm([hf[0] + hu[0], hf[1] + hu[1], 0.0])
            cant = math.radians(spec.get("crawl_cant", -90.0))
            gl = self.palm_world(Pm, "L")
            f_dir = norm(HAND_DIR["L"])
            palm_n = norm(PALM_N["L"] - f_dir * np.dot(PALM_N["L"], f_dir))
            grip_pt = GRIP_L - palm_n * GRIP_OFFSET
            if spec.get("crawl_dir") == "heading":
                # Parallel to the body along the pelvis heading, turned crawl_out degrees (positive = muzzle out).
                left = Dh @ np.array([1.0, 0.0, 0.0])
                left = norm([left[0], left[1], 0.0])
                o, pz = math.radians(spec.get("crawl_out", 0.0)), math.radians(spec.get("crawl_pitch", 4.0))
                d = norm(flat * math.cos(o) + left * math.sin(o))
                flat = norm(d * math.cos(pz) + np.array([0.0, 0.0, math.sin(pz)]))
            if spec.get("crawl_anchor"):
                # The rifle dragged beside the soldier instead of following the source's crawling left hand: its
                # handguard at crawl_anchor = [forward, left, height above the ground] from the left shoulder
                # joint (pelvis heading frame); the left arm reaches down to it, the right arm does the pulling.
                fw_a, lf_a, z_a = spec["crawl_anchor"]
                left = Dh @ np.array([1.0, 0.0, 0.0])
                left = norm([left[0], left[1], 0.0])
                gl = h[r.ix["LeftArm"]] + norm([hf[0] + hu[0], hf[1] + hu[1], 0.0]) * fw_a + left * lf_a
                gl[2] = z_a
            Rr = rifle_axes(flat) @ rot_axis_angle([1.0, 0, 0], cant)
            return mat4(Rr, gl - Rr @ grip_pt)
        if mode == "side":
            # One-handed carry in the left hand along the left side (right arm busy, e.g. throwing): handguard at
            # side_grip = [left, forward, up] from the left shoulder joint in the chest's level heading frame,
            # muzzle forward and down by side_pitch degrees, sights up.
            # side_frame "hips": heading and anchor from the pelvis (the hips joint) instead of the chest and the
            # left shoulder, so a twisting upper body (a throw) does not swing the rifle into the torso.
            zup = np.array([0.0, 0.0, 1.0])
            if spec.get("side_frame") == "hips":
                ih = r.ix["Hips"]
                Dh = R[ih] @ r.B[ih][:3, :3].T
                hf, hu = Dh @ np.array([0.0, -1.0, 0.0]), Dh @ np.array([0.0, 0.0, 1.0])
                flat = norm([hf[0] + hu[0], hf[1] + hu[1], 0.0])
                anchor = h[ih]
            else:
                flat = norm([fwd[0] + up[0], fwd[1] + up[1], 0.0])
                anchor = h[r.ix["LeftArm"]]
            lft = np.cross(zup, flat)
            sl, sf, su = spec.get("side_grip", [0.08, 0.2, -0.42])
            grip = anchor + lft * sl + flat * sf + zup * su
            if spec.get("side_yaw"):
                # muzzle turned in toward the centre line (positive) by side_yaw degrees: the stock, behind the
                # left-hand grip, swings out away from the body
                yw = math.radians(spec["side_yaw"])
                flat = norm(flat * math.cos(yw) - lft * math.sin(yw))
            pz = math.radians(spec.get("side_pitch", 30.0))
            Rr = rifle_axes(flat * math.cos(pz) - zup * math.sin(pz))
            if spec.get("side_cant"):
                # rolled about the bore by side_cant degrees (positive: sights toward the left)
                Rr = Rr @ rot_axis_angle([1.0, 0, 0], -math.radians(spec["side_cant"]))
            return mat4(Rr, grip - Rr @ GRIP_L)
        if mode == "off":
            # Held off the shoulder (going down to / getting up from prone, task 2b round 4): the stock end at
            # off_stock = [left, forward, up] from the right shoulder joint in the chest's level heading frame
            # (standing: in front of the shoulder; lying: beside the face, toward the head), bore along the heading
            # turned off_yaw degrees to the left and pitched off_pitch degrees (negative = muzzle down), sights up.
            # Nothing of the body sits in front of the shoulder there, so the rifle stays clear while the head and
            # chest close down toward the ground.
            flat = norm([fwd[0] + up[0], fwd[1] + up[1], 0.0])
            zup = np.array([0.0, 0.0, 1.0])
            lft = np.cross(zup, flat)
            ol, of, ou = spec.get("off_stock", [-0.02, 0.14, -0.04])
            stock = h[r.ix["RightArm"]] + lft * ol + flat * of + zup * ou
            yw, pz = math.radians(spec.get("off_yaw", 6.0)), math.radians(spec.get("off_pitch", -8.0))
            d = norm(flat * math.cos(yw) + lft * math.sin(yw))
            Rr = rifle_axes(d * math.cos(pz) + zup * math.sin(pz))
            return mat4(Rr, stock - Rr @ STOCK_END)
        if mode == "ready":
            # (task 2b review: butt 3 cm further forward than before, it sat up to 5 cm inside the vest)
            pocket = h[r.ix["RightArm"]] + D @ np.array(spec.get("pocket", [0.05, -0.11, -0.05]))
            ready_dir = spec.get("ready_dir", [0.3, -1.0, -0.5])
            frame_key = spec.get("ready_frame", "heading")
            if frame_key == "chest":
                F, rup = D, up
            else:   # the chest's heading only (level), so leaning does not tip the muzzle into the ground
                flat = norm([fwd[0] + up[0], fwd[1] + up[1], 0.0])   # standing: chest front; lying: toward the head
                zup = np.array([0.0, 0.0, 1.0])
                F, rup = np.stack([np.cross(zup, flat), -flat, zup], axis=1), zup
                if isinstance(frame_key, (int, float)):
                    # a number: follow that share of the chest's lean (0 = level heading, 1 = the chest)
                    F = slerp_mat(F, D, float(frame_key))
                    rup = F @ np.array([0.0, 0.0, 1.0])
            aim = norm(F @ norm(ready_dir))
            Rr = rifle_axes(aim, rup)
            return mat4(Rr, pocket - Rr @ STOCK_END)
        pR, pL = self.palm_world(Pm, "R"), self.palm_world(Pm, "L")
        if mode == "carry":
            g = GRIP_L - GRIP_R
            Rr = frame_from(pL - pR, norm(up + fwd)) @ frame_from(g, [0.0, 0.0, 1.0]).T
            grip_r = pR + Rr @ np.array([0.0, 1.0, 0.0]) * GRIP_OFFSET
            return mat4(Rr, grip_r - Rr @ GRIP_R)
        if mode == "aim":
            pocket = h[r.ix["RightArm"]] + D @ np.array(spec.get("aim_pocket", spec.get("pocket", POCKET)))
            if spec.get("aim_from", "hands") == "forward":
                # Level (aim_pitch) along the clip's forward, -Y here = +X in the game: the clip is turned so the
                # source's own aim points there (solve_clip, "align_aim").
                p = math.radians(spec.get("aim_pitch", 0.0))
                aim = np.array([0.0, -math.cos(p), math.sin(p)])
            elif spec.get("aim_from", "hands") == "chest":
                flat = norm([fwd[0] + up[0], fwd[1] + up[1], 0.0])   # standing: chest front; lying: toward the head
                p = math.radians(spec.get("aim_pitch", 0.0))
                aim = flat * math.cos(p) + np.array([0, 0, math.sin(p)])
            else:
                aim = pL - pocket
                aim = norm(aim) if np.linalg.norm(aim) > 0.1 else fwd
            Rr = rifle_axes(aim)
            return mat4(Rr, pocket - Rr @ STOCK_END)
        raise ValueError(mode)

    def solve_arm(self, R, hips_head, s, hand_target, weight, pole_point):
        """Moves one hand toward hand_target (4x4) by `weight` (0 = keep the transferred arm)."""
        r = self.rig
        n = SIDE[s]
        if weight <= 1e-4:
            return 0.0
        Pm, h = self.mats(R, hips_head)
        ih = r.ix[f"{n}Hand"]
        tgt = blend_mats(Pm[ih], hand_target, weight)
        # Collar bone helps when the hand is out of reach: it turns toward the target, at most 25 degrees.
        ic, ia, ifa0 = r.ix[f"{n}Shoulder"], r.ix[f"{n}Arm"], r.ix[f"{n}ForeArm"]
        reach = np.linalg.norm(h[ifa0] - h[ia]) + np.linalg.norm(h[ih] - h[ifa0])
        over = np.linalg.norm(tgt[:3, 3] - h[ia]) - reach * 0.97
        if over > 0:
            d0 = h[ia] - h[ic]
            want = tgt[:3, 3] - h[ic]
            full = rot_min(d0, want)
            ang = min(math.radians(25), np.linalg.norm(log_rot(full)), over / max(np.linalg.norm(d0), 1e-6))
            if ang > 1e-4:
                old = R[ic].copy()
                R[ic] = exp_rot(norm(log_rot(full)) * ang) @ R[ic]
                self.keep_children(R, f"{n}Shoulder", old)
        miss = self.solve_limb(R, hips_head, f"{n}Arm", f"{n}ForeArm", f"{n}Hand", tgt[:3, 3], pole_point)
        # Hand rotation: as wanted; the forearm takes half of the twist so the wrist does not wrap.
        ifa = r.ix[f"{n}ForeArm"]
        local_rest = r.B[ifa][:3, :3].T @ r.B[ih][:3, :3]
        follow = R[ifa] @ local_rest
        tw = twist_about(tgt[:3, :3] @ follow.T, R[ifa][:, 1])
        # Keep the twist continuous from frame to frame (no flip where it passes +-180 degrees).
        prev = self.prev_twist.get(s)
        if prev is not None:
            tw += 2 * math.pi * round((prev - tw) / (2 * math.pi))
        self.prev_twist[s] = tw
        old = R[ifa].copy()
        R[ifa] = rot_axis_angle(R[ifa][:, 1], tw * 0.5) @ R[ifa]
        self.keep_children(R, f"{n}ForeArm", old)
        old = R[ih].copy()
        R[ih] = tgt[:3, :3]
        self.keep_children(R, f"{n}Hand", old)
        return miss

    def set_fingers(self, R, s, key):
        r = self.rig
        n = SIDE[s]
        Hw = R[r.ix[f"{n}Hand"]]
        for f in ("HandIndex1", "HandIndex2", "HandThumb1"):
            R[r.ix[f"{n}{f}"]] = Hw @ self.finger_local[(s, f, key)]


# ------------------------------------------------------------------------------------------------ whole clip

def interp_keys(keys, n, default):
    """[[frame, value], ...] -> per-frame values (linear), default when no keys."""
    if not keys:
        return np.full(n, float(default))
    f = np.array([k[0] for k in keys], float)
    v = np.array([k[1] for k in keys], float)
    return np.interp(np.arange(n), f, v)


def rifle_weights(spec, n):
    """Per-frame weights of the rifle modes: spec["rifle"] = [[frame, mode], ...] with blends of spec["blend"]
    frames centred on each change."""
    keys = spec.get("rifle", [[0, "carry"]])
    modes = sorted({m for _, m in keys})
    blend = spec.get("blend", 8)
    w = {m: np.zeros(n) for m in modes}
    for t in range(n):
        cur = keys[0][1]
        for k, (f, m) in enumerate(keys):
            if t >= f:
                cur = m
        w[cur][t] = 1.0
    out = {}
    k = np.ones(blend) / blend if blend > 1 else np.ones(1)
    for m in modes:
        pad = len(k) // 2
        out[m] = np.convolve(np.pad(w[m], (pad, len(k) - 1 - pad), mode="edge"), k, mode="valid")
    return out


# The rifle's stock and receiver as a box in the rifle frame (x along the bore, z up), from the rifle mesh: the
# magazine and pistol grip below it are left out (the hands hold those).
RIFLE_BOX = (np.array([-0.37, -0.018, -0.042]), np.array([0.20, 0.018, 0.066]))


class RifleContactSolver:
    """Rifle push-out for the solver (task 2b review), the same measure as export_clips.RifleContact: crossing
    rifle / body faces (BVH overlap), depth = body corners inside the rifle face or rifle corners behind the body
    face, capped by the distance to the other's nearest surface. Each pair deeper than it may be asks the rifle to
    move: along the body face normal (rifle corner inside the body) or against the rifle face normal (body corner
    inside the rifle). Allowed as in the gate, with margin: the hands that hold it and their wrists; the butt in the
    pocket while the right hand holds it (3.5 cm); the cheek on the stock while aiming (2 cm); else 2 mm."""
    ALLOW = {"pocket": 0.035, "cheek": 0.02, "other": 0.002}
    POCKET = ("RightShoulder", "RightArm", "Spine2", "Spine1")
    CHEEK = ("Head", "Neck")
    HANDS = ("Hand", "HandIndex1", "HandIndex2", "HandThumb1")

    def __init__(self, r):
        self.r = r
        rifle = set(int(i) for i in r.rifle_verts)
        dom = r.vidx[:, 0]
        self.body_polys, self.body_bone, self.rifle_polys = [], [], []
        for vs in r.polys:
            if any(v in rifle for v in vs):
                if all(v in rifle for v in vs):
                    self.rifle_polys.append(vs)
            else:
                self.body_polys.append(vs)
                self.body_bone.append(r.names[int(np.bincount(dom[list(vs)]).argmax())])
        Bf = r.B[r.ix["Rifle"]] @ mat4(Q_RIFLE_BONE.T, np.zeros(3))
        xs = (np.linalg.inv(Bf) @ r.rest_h[r.rifle_verts].T)[0]
        rx = {int(v): float(x) for v, x in zip(r.rifle_verts, xs)}
        self.rifle_x = np.array([np.mean([rx[v] for v in vs]) for vs in self.rifle_polys])

    @staticmethod
    def _plane(P):
        n = np.zeros(3)
        for k in range(len(P)):
            a, b = P[k], P[(k + 1) % len(P)]
            n += np.array([(a[1] - b[1]) * (a[2] + b[2]), (a[2] - b[2]) * (a[0] + b[0]), (a[0] - b[0]) * (a[1] + b[1])])
        ln = np.linalg.norm(n)
        return (n / ln if ln > 1e-12 else n), P.mean(0)

    def _behind(self, pts, P, other):
        from mathutils import Vector
        n, c = self._plane(P)
        best = 0.0
        for q in pts:
            d = float(np.dot(q - c, n))
            if d >= 0:
                continue
            on = q - d * n
            if all(np.dot(np.cross(P[(k + 1) % len(P)] - P[k], on - P[k]), n) >= -1e-9 for k in range(len(P))):
                near = other.find_nearest(Vector(q))[3]
                best = max(best, min(-d, near if near is not None else -d))
        return best, n

    def push(self, V, Pm, hold_r, aiming):
        from mathutils.bvhtree import BVHTree
        r = self.r
        verts = [tuple(v) for v in V]
        body = BVHTree.FromPolygons(verts, self.body_polys)
        rifle = BVHTree.FromPolygons(verts, self.rifle_polys)
        holding = ["L"] + (["R"] if hold_r else [])
        hands = {f"{SIDE[s_]}{b}" for s_ in holding for b in self.HANDS}
        wrists = {f"{SIDE[s_]}ForeArm": Pm[r.ix[f"{SIDE[s_]}Hand"]][:3, 3] for s_ in holding}
        sh = Pm[r.ix["RightArm"]][:3, 3]
        pos, neg = np.zeros(3), np.zeros(3)
        for ri, bi in rifle.overlap(body):
            bone = self.body_bone[bi]
            if bone in hands:
                continue
            RP, BP = V[list(self.rifle_polys[ri])], V[list(self.body_polys[bi])]
            if bone in wrists and np.linalg.norm(RP.mean(0) - wrists[bone]) < 0.08:
                continue
            d1, nr = self._behind(BP, RP, rifle)      # body corner inside the rifle: move the rifle against nr
            d2, nb = self._behind(RP, BP, body)       # rifle corner inside the body: move the rifle along nb
            stock = self.rifle_x[ri] < -0.15
            allow = self.ALLOW["other"]
            if stock and hold_r and bone in self.POCKET and np.linalg.norm(RP - sh, axis=1).min() < 0.16:
                allow = self.ALLOW["pocket"]
            elif stock and aiming and bone in self.CHEEK:
                allow = self.ALLOW["cheek"]
            for d, v in ((d1, -nr), (d2, nb)):
                if d > allow:
                    m = v * (d - allow)
                    pos, neg = np.maximum(pos, m), np.minimum(neg, m)
        return pos + neg


def blur_cols(a, sigma=1.5, cyclic=False):
    """Gaussian blur of each column over time (signed values; cyclic for loops)."""
    k = np.exp(-0.5 * (np.arange(-4, 5) / sigma) ** 2)
    k /= k.sum()
    out = np.zeros_like(a)
    for c in range(a.shape[1]):
        x = a[:, c]
        if cyclic:
            core = x[:-1]
            ext = np.concatenate([core[-4:], core, core[:4]])
            sm = np.convolve(ext, k, mode="valid")
            out[:, c] = np.append(sm, sm[0])
        else:
            out[:, c] = np.convolve(np.pad(x, 4, mode="edge"), k, mode="valid")
    return out


def rifle_depth(q, x_min=None, tol=0.006, z_max=None):
    """Deepest that points q (rifle frame) sit inside RIFLE_BOX, less a touch tolerance (0 when all are outside).
    x_min: only the part of the box ahead of it (e.g. the receiver, where the cheek may rest on the stock)."""
    lo, hi = RIFLE_BOX
    if x_min is not None:
        lo = np.array([max(lo[0], x_min), lo[1], lo[2]])
    if z_max is not None:
        hi = np.array([hi[0], hi[1], z_max])
    d = np.minimum(q - lo, hi - q).min(axis=1)
    return float(max(0.0, d.max() - tol)) if len(q) else 0.0


def recoil_curve(rc, n):
    """Per-frame recoil 0..1 from {"frames": [shot frames], ...}: up to full in 2 frames, then back down
    (e-folding 3.5 frames). None without shots."""
    if not rc:
        return None
    k = np.zeros(n)
    for s in rc["frames"]:
        for t in range(int(s), n):
            d = t - s
            k[t] = max(k[t], d / 2.0 if d < 2 else math.exp(-(d - 2) / 3.5))
    return k


def slerp_mat(A, B, t):
    return exp_rot(log_rot(B @ A.T) * t) @ A


def foot_targets(ret, Rfk, hips, heel, toe, s, lock_at=0.5):
    """One foot's wanted ankle position (x, y; height is solved later), lock weight, contact mask and world rotations
    of the foot and toe bones, from Kimodo's heel / toe contacts. Phases inside a contact: heel only (ankle fixed,
    the foot may still turn about the heel), flat (heel and toe: ankle fixed, foot and toe frozen), toe only (ball
    fixed, toe frozen, the foot rolls over the ball). Rotations ease back to the transferred ones over 4 frames."""
    r = ret.rig
    n = SIDE[s]
    N = len(hips)
    i_foot, i_toe = r.ix[f"{n}Foot"], r.ix[f"{n}ToeBase"]
    ank, Rf, Rt = np.zeros((N, 3)), Rfk[:, i_foot].copy(), Rfk[:, i_toe].copy()
    for t in range(N):
        ank[t] = ret.heads(Rfk[t], hips[t])[i_foot]
    off = r.off[i_toe]
    heel_m, toe_m = clean_mask(heel[s]), clean_mask(toe[s])
    contact = heel_m | toe_m
    phase = np.where(heel_m & toe_m, 2, np.where(heel_m, 1, np.where(toe_m, 3, 0)))   # 1 heel, 2 flat, 3 toe
    # Inside a contact, a heel-down / toe-only flicker shorter than 6 frames joins the phase before it (each switch
    # moves the pivot, so flickers would walk a planted foot away).
    for a, b in runs(contact):
        segs = []
        for t in range(a, b):
            k = 3 if phase[t] == 3 else 1
            if segs and segs[-1][2] == k:
                segs[-1][1] = t + 1
            else:
                segs.append([t, t + 1, k])
        for i, (u, v, k) in enumerate(segs):
            if v - u < 6 and len(segs) > 1:
                other = segs[i - 1][2] if i > 0 else segs[i + 1][2]
                for t in range(u, v):
                    phase[t] = 3 if other == 3 else (2 if toe_m[t] else 1)
                segs[i][2] = other
    # Toe-phase pivot: halfway between the ball joint and the sole under it (a pivot at the joint itself drags the
    # ball pad forward as the heel rises; one at the sole drags the toes), in the foot bone's frame.
    off = r.off[i_toe] - r.B[i_foot][:3, :3].T @ np.array([0.0, 0.0, 0.0175])
    # Heel pivot: the back of the sole, in the foot bone's frame.
    dom, local = r.foot_local[s]
    fl = local[dom == i_foot]
    hoff = fl[np.argmin(fl[:, 1] * 0.0 + fl @ (r.B[i_foot][:3, :3].T @ np.array([0.0, 0.3, -1.0])) * -1)]
    Rf_t, Rt_t = Rf.copy(), Rt.copy()
    frozen_f = np.zeros(N, bool)
    frozen_t = np.zeros(N, bool)
    for a, b in runs(contact):
        cur_f = cur_t = None
        for t in range(a, b):
            if phase[t] == 2:
                cur_f = Rf_t[t - 1] if (t > a and frozen_f[t - 1]) else Rf[t]
                cur_t = Rt_t[t - 1] if (t > a and frozen_t[t - 1]) else Rt[t]
                Rf_t[t], Rt_t[t] = cur_f, cur_t
                frozen_f[t] = frozen_t[t] = True
            elif phase[t] == 3:
                cur_t = Rt_t[t - 1] if (t > a and frozen_t[t - 1]) else Rt[t]
                Rt_t[t] = cur_t
                frozen_t[t] = True
    # Ease out of frozen rotations.
    for arr, fz, fk in ((Rf_t, frozen_f, Rf), (Rt_t, frozen_t, Rt)):
        for t in range(1, N):
            if fz[t - 1] and not fz[t]:
                for k in range(4):
                    u = t + k
                    if u >= N or fz[u]:
                        break
                    arr[u] = slerp_mat(arr[t - 1], fk[u], (k + 1) / 5)
    lock_ank = ank.copy()
    weight = np.zeros(N)
    spans = runs(contact)
    for a, b in spans:
        point, mode = None, None
        for t in range(a, b):
            m = "ball" if phase[t] == 3 else "heel"
            if m != mode:
                if mode is None:
                    o = off if m == "ball" else hoff
                    span = [u for u in range(t, b) if (phase[u] == 3) == (m == "ball")] or [t]
                    pts_ = np.array([ank[u] + Rf_t[u] @ o for u in span])
                    # lock_at: where along the contact the foot is planted (0.5 = its mean position; toward 1 =
                    # where the source foot ends up, reachable when the body moves on over a dragging foot).
                    point = pts_.mean(0) if lock_at == 0.5 else pts_[min(len(pts_) - 1, int(round(lock_at * (len(pts_) - 1))))]
                elif m == "ball":    # heel lifts: keep the ball where the locked foot has it
                    point = point - Rf_t[t - 1] @ hoff + Rf_t[t - 1] @ off
                else:                # heel comes down: keep the heel where the foot rolled back onto it
                    point = point - Rf_t[t] @ off + Rf_t[t] @ hoff
                mode = m
            lock_ank[t] = point - Rf_t[t] @ (off if mode == "ball" else hoff)
            weight[t] = 1.0
    target = ank.copy()
    target[weight > 0, :2] = lock_ank[weight > 0, :2]
    for a, b in spans:
        for k in range(1, 4):
            t = a - k
            if t >= 0 and weight[t] == 0:
                w = 1 - k / 4
                target[t, :2] = ank[t, :2] * (1 - w) + lock_ank[a, :2] * w
                weight[t] = w * 0.999
        for k in range(1, 5):
            t = b - 1 + k
            if t < N and weight[t] == 0:
                w = 1 - k / 5
                target[t, :2] = ank[t, :2] * (1 - w) + lock_ank[b - 1, :2] * w
                weight[t] = w * 0.999
    return target, weight, contact, Rf_t, Rt_t


def solve_clip(ret, spec, W, hips, heel, toe, loop, log=print):
    """Retargets one clip. Returns pose matrices (N,J,4,4) and diagnostics."""
    r = ret.rig
    N = len(hips)
    hips = hips * ret.scale
    Rfk = np.array([ret.transfer(W[t]) for t in range(N)])
    if spec.get("align_aim"):
        # Turn the whole clip about the vertical so the source's own mean aim (shoulder pocket -> left hand, over the
        # frames that aim) points along the clip's forward (-Y here, +X in the game).
        rw0 = rifle_weights(spec, N)
        dirs = []
        for t in range(N):
            if rw0.get("aim", np.zeros(N))[t] < 0.999:
                continue
            Pm, h = ret.mats(Rfk[t], hips[t])
            D, _, _ = ret.chest_frame(Rfk[t])
            pocket = h[r.ix["RightArm"]] + D @ np.array(spec.get("aim_pocket", spec.get("pocket", POCKET)))
            d = ret.palm_world(Pm, "L") - pocket
            dirs.append(norm([d[0], d[1], 0.0]))
        m = norm(np.mean(dirs, 0))
        yaw = math.atan2(-m[0], -m[1])
        Rz = rot_axis_angle([0, 0, 1], yaw)
        Rfk = np.einsum("ij,tkjl->tkil", Rz, Rfk)
        hips = hips @ Rz.T
        log(f"    turned {math.degrees(yaw):+.1f} deg so the aim points forward")
    lift = spec.get("spine_lift", 0.0)
    if lift:
        # Straighten a rounded back (degrees of extension, split Spine 30 % / Spine1 35 % / Spine2 35 %); the hips
        # and legs keep the source motion, the head and arms ride on the chest.
        for t in range(N):
            for bone, part in (("Spine", 0.3), ("Spine1", 0.35), ("Spine2", 0.35)):
                D, _, _ = ret.chest_frame(Rfk[t])
                axis = D @ np.array([-1.0, 0.0, 0.0])
                old = Rfk[t, r.ix[bone]].copy()
                Rfk[t, r.ix[bone]] = rot_axis_angle(axis, math.radians(lift * part)) @ old
                ret.keep_children(Rfk[t], bone, old)
    air = spec.get("airborne")
    if air:
        # A flight phase: between take-off and landing (clip frames a, b) the whole body rises on a parabola that
        # peaks at air["height"] metres; no foot may be locked inside it.
        a, b = air["frames"]
        for t in range(a, b + 1):
            hips[t, 2] += 4.0 * air["height"] * (t - a) * (b - t) / float((b - a) ** 2)
        for s_ in "LR":
            heel[s_] = heel[s_].copy(); toe[s_] = toe[s_].copy()
            heel[s_][a + 1:b] = False; toe[s_][a + 1:b] = False
    recoil = recoil_curve(spec.get("recoil"), N)
    if recoil is not None and loop:
        raise ValueError("recoil is for one-shot clips")
    if recoil is not None:
        # Each shot rocks the upper body back (Spine1 40 % / Spine2 60 % of recoil["spine"] degrees); the stock rides
        # the shoulder pocket, so it comes back with it. The muzzle climb is added to the rifle below.
        for t in range(N):
            if recoil[t] < 1e-4:
                continue
            for bone, part in (("Spine1", 0.4), ("Spine2", 0.6)):
                D, _, _ = ret.chest_frame(Rfk[t])
                axis = D @ np.array([-1.0, 0.0, 0.0])
                old = Rfk[t, r.ix[bone]].copy()
                Rfk[t, r.ix[bone]] = rot_axis_angle(axis, math.radians(spec["recoil"]["spine"] * part * recoil[t])) @ old
                ret.keep_children(Rfk[t], bone, old)
    look = spec.get("look_up", 0.0)
    if look:
        # Lift the head (degrees, split neck 40 % / head 60 %) where the source looks at its feet.
        for t in range(N):
            D, _, _ = ret.chest_frame(Rfk[t])
            axis = D @ np.array([-1.0, 0.0, 0.0])
            for bone, part in (("Neck", 0.4), ("Head", 0.6)):
                old = Rfk[t, r.ix[bone]].copy()
                Rfk[t, r.ix[bone]] = rot_axis_angle(axis, math.radians(look * part)) @ old
                ret.keep_children(Rfk[t], bone, old)
    # Loops: contacts and locks are worked out on three cycles in a row and the middle one is kept, so the cut
    # falls in the middle of a smooth sequence and the result repeats exactly.
    if loop:
        L = N - 1
        reps = 3
        cyc = hips[L] - hips[0]
        cyc[2] = 0.0
        ext = lambda a: np.concatenate([a[:L]] * reps + [a[:1]], 0)  # noqa: E731
        R_e = ext(Rfk)
        hips_e = np.concatenate([hips[:L] + k * cyc for k in range(reps)] + [hips[:1] + reps * cyc], 0)
        heel_e = {s: ext(heel[s]) for s in "LR"}
        toe_e = {s: ext(toe[s]) for s in "LR"}
        sl = slice(L, 2 * L + 1)
    else:
        R_e, hips_e, heel_e, toe_e, sl = Rfk, hips, heel, toe, slice(0, N)
    feet = {}
    for s in "LR":
        tgt, w, c, rf, rtoe = foot_targets(ret, R_e, hips_e, heel_e, toe_e, s, spec.get("lock_at", 0.5))
        tgt, w, c, rf, rtoe = tgt[sl].copy(), w[sl], c[sl], rf[sl], rtoe[sl]
        if loop:
            # Rolling heel <-> toe inside one contact can leave a lock a little off after a whole cycle; spread that
            # (measured: it shows up in the slide check) so the loop closes exactly.
            e = tgt[-1, :2] - (tgt[0, :2] + cyc[:2])
            tgt[:, :2] -= np.outer(np.arange(len(tgt)) / (len(tgt) - 1), e)
            tgt[:, :2] -= cyc[:2]          # the middle cycle, moved back so the clip starts over the origin
        feet[s] = (tgt, w, c, rf, rtoe)
    Rfk = R_e[sl]
    hips = hips_e[sl] - (cyc if loop else 0.0)
    N = len(hips)

    rw = rifle_weights(spec, N)
    # blend_bulge: 4 w (1 - w) of the mode weights (1 halfway through a change, 0 outside changes)
    bulge = (np.max([4 * w * (1 - w) for w in rw.values()], axis=0) if spec.get("blend_bulge") else None)
    w_right = sum(rw[m] for m in rw if m not in ("left", "side"))
    w_right = np.minimum(w_right, interp_keys(spec.get("right_hand"), N, 1.0))
    body_lift = np.zeros(N)
    rifle_lift = np.zeros(N)
    # Body clearance of the rifle (task 2b review): the face and the left forearm must not cut into the receiver /
    # stock. Each pass measures how deep the skinned head / left forearm vertices sit inside the rifle's body (a box
    # round stock + receiver + sight, rifle frame) and lifts (and tilts) the head / moves the left elbow away by
    # that much, smoothed over time like the lift passes. (The right forearm was cleared by lowering GRIP_R.)
    body_clear = spec.get("body_clear", True)
    elbow_lift_l = np.zeros(N)
    elbow_dir_l = np.zeros((N, 3))
    head_lift = np.zeros(N)
    fa_verts_l = r.verts_of["LeftForeArm"]
    head_verts = np.concatenate([r.verts_of["Head"], r.verts_of["Neck"]])
    # Rifle push-out (task 2b review): body vertices inside the rifle's body (box round stock + receiver, rifle
    # frame) beyond what may touch move the rifle out, opposite to the face each would leave by; both arms then
    # follow by IK to the grips. Allowed: the butt in the pocket while the right hand holds it (POCKET_*), the cheek on
    # the stock while aiming; the hands that hold it and their wrists are left out.
    push = np.zeros((N, 3))
    contact = RifleContactSolver(r) if body_clear and spec.get("rifle_push", True) and len(r.rifle_verts) else None
    out = None
    for it in range(7):
        out, need_body, need_rifle, diag = [], np.zeros(N), np.zeros(N), {"miss_r": np.zeros(N), "miss_l": np.zeros(N)}
        need_head, need_elbow_l = np.zeros(N), np.zeros(N)
        need_push = np.zeros((N, 3))
        ret.prev_twist = {}
        for t in range(N):
            R = Rfk[t].copy()
            hh = hips[t] + np.array([0, 0, body_lift[t]])
            # Legs.
            for s in "LR":
                n = SIDE[s]
                tgt, w, _, rf, rtoe = feet[s]
                i_foot, i_toe = r.ix[f"{n}Foot"], r.ix[f"{n}ToeBase"]
                Rf_world, Rt_world = rf[t], rtoe[t]
                h = ret.heads(R, hh)
                ank = h[i_foot].copy()
                ank[:2] = tgt[t, :2]
                if spec.get("feet_keep_height"):
                    # Lying down the body rests on its thick kit (body_lift); the feet stay at the source's height
                    # above the ground instead of being lifted with it (lifted, a prone soldier's boots hover).
                    ank[2] -= body_lift[t]
                lift = ret.sole_lift(s, Rf_world, Rt_world, ank)
                # Planted: sole on the ground. Swinging: at least SWING_CLEAR above it (less while landing), so a
                # low swing never scrapes along the snow.
                ank[2] += lift if w[t] >= 1.0 else max(lift + SWING_CLEAR, 0.0)
                knee = h[r.ix[f"{n}Leg"]]
                pole = knee + R[r.ix[f"{n}UpLeg"]] @ (r.B[r.ix[f"{n}UpLeg"]][:3, :3].T @ np.array([0.0, -0.3, 0.0]))
                ret.solve_limb(R, hh, f"{n}UpLeg", f"{n}Leg", f"{n}Foot", ank, pole)
                R[i_foot], R[i_toe] = Rf_world, Rt_world   # world orientation: transferred, or frozen while planted
            if head_lift[t] > 1e-5:
                # Lift the head, and tilt it toward the left shoulder by head_tilt of that angle (the face moves
                # off the rifle line, which runs on the right of it).
                D, _, _ = ret.chest_frame(R)
                tilt = spec.get("head_tilt", 0.0)
                for bone, part in (("Neck", 0.4), ("Head", 0.6)):
                    old = R[r.ix[bone]].copy()
                    Q = rot_axis_angle(D @ np.array([-1.0, 0.0, 0.0]), head_lift[t] * part)
                    if tilt:
                        Q = rot_axis_angle(D @ np.array([0.0, -1.0, 0.0]), tilt * head_lift[t] * part) @ Q
                    R[r.ix[bone]] = Q @ old
                    ret.keep_children(R, bone, old)
            # Rifle and arms.
            Pm, h = ret.mats(R, hh)
            wanted = None
            for m, wm in rw.items():
                if wm[t] <= 1e-4:
                    continue
                M = ret.wanted_rifle(m, Pm, R, h, spec)
                wanted = M if wanted is None else blend_mats(wanted, M, wm[t] / max(sum(rw[k][t] for k in rw if k <= m), 1e-6))
            wanted = wanted.copy()
            if bulge is not None and bulge[t] > 1e-4:
                # Mode change: the rifle swings out by blend_bulge (chest's level heading frame, as "pocket": x left,
                # y back (negative = forward), z up), peaking halfway, so the stock goes round the body, not through.
                _, fwd_b, up_b = ret.chest_frame(R)
                flat = norm([fwd_b[0] + up_b[0], fwd_b[1] + up_b[1], 0.0])
                zup = np.array([0.0, 0.0, 1.0])
                Fh = np.stack([np.cross(zup, flat), -flat, zup], axis=1)
                wanted[:3, 3] += Fh @ np.array(spec["blend_bulge"]) * bulge[t]
            if recoil is not None and recoil[t] > 1e-4:
                # Muzzle climb: the rifle turns up about its stock end by recoil["pitch"] degrees at the peak.
                s_end = wanted[:3, :3] @ STOCK_END + wanted[:3, 3]
                Q = rot_axis_angle(wanted[:3, :3] @ np.array([0.0, 1.0, 0.0]), -math.radians(spec["recoil"]["pitch"] * recoil[t]))
                wanted[:3, :3] = Q @ wanted[:3, :3]
                wanted[:3, 3] = s_end - wanted[:3, :3] @ STOCK_END
            wanted[2, 3] += rifle_lift[t]
            wanted[:3, 3] += push[t]
            elbow_l = h[r.ix["LeftForeArm"]] + np.array(spec.get("pole_l", [0.15, 0.1, -0.15]))
            target_l = wanted @ np.linalg.inv(ret.O["L"])
            if spec.get("pole_l_rifle"):
                # elbow pole as a point in the wanted rifle's frame (x along the bore, y left, z up), so the
                # forearm comes in from that side of the rifle instead of lying along it
                elbow_l = (wanted @ np.append(spec["pole_l_rifle"], 1.0))[:3]
            elbow_l = elbow_l + elbow_dir_l[t] * 4.0 * elbow_lift_l[t]
            w_left = 1.0   # "left" mode asks for the transferred hand itself (plus any lift), so IK keeps it
            diag["miss_l"][t] = ret.solve_arm(R, hh, "L", target_l, w_left, elbow_l)
            Pm, h = ret.mats(R, hh)
            rifle = Pm[r.ix["LeftHand"]] @ ret.O["L"]
            target_r = rifle @ np.linalg.inv(ret.O["R"])
            elbow_r = h[r.ix["RightForeArm"]] + np.array([-0.15, 0.1, -0.15])
            if spec.get("pole_r_rifle"):
                # elbow pole in the rifle's frame (as pole_l_rifle): the right forearm off the stock
                elbow_r = (rifle @ np.append(spec["pole_r_rifle"], 1.0))[:3]
            ret.solve_arm(R, hh, "R", target_r, w_right[t], elbow_r)
            ret.set_fingers(R, "L", "grip")
            ret.set_fingers(R, "R", "grip" if w_right[t] > 0.5 else "free")
            Pm, h = ret.mats(R, hh)
            ih = r.ix["RightHand"]
            diag["miss_r"][t] = np.linalg.norm(Pm[ih][:3, 3] - target_r[:3, 3]) if w_right[t] > 0.999 else 0.0
            # Rifle bone: rigid to the left hand.
            ir = r.ix["Rifle"]
            Pm[ir] = Pm[r.ix["LeftHand"]] @ r.Binv[r.ix["LeftHand"]] @ r.B[ir]
            R[ir] = Pm[ir][:3, :3]
            # Ground: the lowest vertex of the body (not the feet, they are solved) and of the rifle.
            V = r.skin(Pm)
            z = V[:, 2]
            feet_set = np.concatenate([r.foot_verts["L"], r.foot_verts["R"]])
            mask = np.ones(len(z), bool)
            mask[feet_set] = False
            mask[r.rifle_verts] = False
            need_body[t] = max(0.0, -(z[mask].min() + 0.005))
            need_rifle[t] = max(0.0, -(z[r.rifle_verts].min() + 0.003)) if len(r.rifle_verts) else 0.0
            if body_clear:
                Mr = Pm[r.ix["LeftHand"]] @ ret.O["L"]
                Mi = np.linalg.inv(Mr)
                if contact is not None:
                    need_push[t] = contact.push(V, Pm, hold_r=w_right[t] > 0.5,
                                                aiming=rw.get("aim", np.zeros(N))[t] > 0.5)
                need_head[t] = rifle_depth(V[head_verts] @ Mi[:3, :3].T + Mi[:3, 3], x_min=-0.15 if rw.get("aim", np.zeros(N))[t] > 0.5 else None, z_max=0.12)   # receiver + sight (+ stock unless aiming: cheek weld)
                # The left forearm (the hand holds the handguard; its wrist end may touch) must stay off the
                # receiver and stock behind the hand: the elbow is raised by the depth found.
                q = V[fa_verts_l] @ Mi[:3, :3].T + Mi[:3, 3]
                palm = (Mi @ np.append(ret.palm_world(Pm, "L"), 1.0))[:3]
                q = q[np.linalg.norm(q - palm, axis=1) > 0.08]
                need_elbow_l[t] = rifle_depth(q)
                if need_elbow_l[t] > 0:
                    # away from the bore, on the side the forearm is on
                    lo, hi = RIFLE_BOX
                    inside = q[np.all((q > lo) & (q < hi), axis=1)]
                    side = np.array([0.0, inside[:, 1].mean(), inside[:, 2].mean() - 0.012])
                    Mr = Pm[r.ix["LeftHand"]] @ ret.O["L"]
                    elbow_dir_l[t] = norm(Mr[:3, :3] @ norm(side))
            out.append(Pm)
        if (need_body.max() < 0.002 and need_rifle.max() < 0.002 and np.abs(need_push).max() < 0.002
                and need_head.max() < 0.003 and need_elbow_l.max() < 0.003):
            break
        if body_clear:
            push = blur_cols(push + need_push, cyclic=loop)
            log(f"    pass {it + 1}: rifle pushed out of the body up to {np.linalg.norm(push, axis=1).max() * 100:.1f} cm")
        if body_clear:
            head_lift = np.minimum(smooth_up(head_lift + need_head / 0.10, cyclic=loop), math.radians(spec.get("head_lift_max", 12.0)))
        if it >= 3:
            continue   # the lift / elbow passes keep their four rounds; extra rounds settle the push and the head
        if body_clear:
            elbow_lift_l = smooth_up(elbow_lift_l + need_elbow_l, cyclic=loop)
            log(f"    pass {it + 1}: left elbow moved up to {elbow_lift_l.max() * 400:.0f} cm, head up to {math.degrees(head_lift.max()):.0f} deg clear of the rifle")
        body_lift = smooth_up(body_lift + need_body, cyclic=loop)
        rifle_lift = smooth_up(rifle_lift + need_rifle, cyclic=loop)
        log(f"    pass {it + 1}: lifting the body up to {body_lift.max() * 100:.1f} cm, the rifle up to {rifle_lift.max() * 100:.1f} cm")
    diag.update({"body_lift": body_lift, "rifle_lift": rifle_lift, "contacts": {s: feet[s][2] for s in "LR"},
                 "lock_weight": {s: feet[s][1] for s in "LR"}, "w_right": w_right,
                 "w_aim": rw.get("aim", np.zeros(N))})
    return np.array(out), diag
