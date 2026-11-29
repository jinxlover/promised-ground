"""Convert a generate.py NPZ (Kimodo SOMA-30 skeleton) to BVH at 30 fps with root motion.

    python npz_to_bvh.py IN.npz OUT.bvh
    python npz_to_bvh.py --reference OUT_DIR      # write the rest-pose reference (JSON + 1-frame BVH)

BVH layout (read this before retargeting)
- Units metres, Y up, Kimodo's world frame: the character starts at the origin facing +Z; its LEFT side is +X.
  Blender's BVH importer with default axes maps this to Z up, facing -Y.
- Root joint is Hips. Its position channels are the pelvis' world position every frame (root motion). Kimodo's
  synthetic floor "root" bone is not written.
- Rest pose = Kimodo's standard SOMA T-pose (`skeleton.neutral_joints` from the model's joints.p): standing, arms
  straight out sideways (left arm along +X, right along -X), facing +Z. OFFSETs are the T-pose joint-to-parent
  vectors in world axes, and every bone's local frame at rest is the WORLD frame (no per-bone roll). So a joint's
  channel rotation is its rotation relative to the T-pose, expressed in parent space; its world orientation is the
  product down the chain.
- Channel order Zrotation Xrotation Yrotation, meaning R = Rz(z) * Rx(x) * Ry(y) (intrinsic, applied in the listed
  order), degrees.
- Retargeting rule for task 2: do NOT copy these rotations onto bones of another rig by name or by its own rest
  pose. Pose the target rig in the same T-pose as `soma30_reference.json` (or measure its rest-to-T-pose offset),
  then transfer per-bone WORLD orientation deltas from that T-pose, and/or solve from world joint positions.
- The plugin's own data (and the NPZ fields `positions`/`rotations_xyzw`) use a different "BONES-SEED" rest whose
  zero-rotation pose is not a T-pose; this script no longer writes that layout.

Check: after writing, the BVH FILE is parsed back (its own offsets, channel order and Euler values), forward
kinematics is run from it, and joint positions are compared with the model's own joint positions
(`posed_joints30`). Over 5 mm anywhere and the file is deleted and the script fails. Finger-end markers
(`*HandThumbEnd`, `*HandMiddleEnd`) are excluded: the model places those through its 77-joint hand, so they sit
2-6 cm away from a straight 30-joint chain and are cosmetic. `--break-order` writes deliberately wrong Euler values
to prove the check catches it.
"""

import json
import os
import sys

import numpy as np
from scipy.spatial.transform import Rotation

CHANNELS = "ZXY"
TOLERANCE_M = 0.005


def load(npz_path):
    d = np.load(npz_path)
    names = [str(n) for n in d["joint_names"]][1:]            # drop synthetic floor root
    parents = [int(p) - 1 for p in d["parents"][1:]]           # 30-joint indices; Hips -> -1
    std = d["local_rot_std_xyzw"].astype(np.float64)           # (T, 30, 4)
    neutral = d["neutral_joints30"].astype(np.float64)         # (30, 3) standard T-pose positions
    root = d["root_positions"].astype(np.float64)              # (T, 3) pelvis world position
    return d, names, parents, std, neutral, root, float(d["fps"])


def write_bvh(path, names, parents, neutral, root, eulers, fps):
    J = len(names)
    children = {j: [c for c in range(J) if parents[c] == j] for j in range(J)}
    hips = parents.index(-1)
    order, lines = [], ["HIERARCHY"]

    def emit(j, depth):
        ind = "  " * depth
        order.append(j)
        off = neutral[j] - (neutral[parents[j]] if parents[j] >= 0 else neutral[j] * 0)
        if j == hips:
            lines.extend([f"ROOT {names[j]}", "{", f"  OFFSET {off[0]:.6f} {off[1]:.6f} {off[2]:.6f}",
                      "  CHANNELS 6 Xposition Yposition Zposition Zrotation Xrotation Yrotation"])
        else:
            lines.extend([f"{ind}JOINT {names[j]}", f"{ind}{{", f"{ind}  OFFSET {off[0]:.6f} {off[1]:.6f} {off[2]:.6f}",
                      f"{ind}  CHANNELS 3 Zrotation Xrotation Yrotation"])
        if children[j]:
            for c in children[j]:
                emit(c, depth + 1)
        else:
            n = np.linalg.norm(off)
            tip = off / n * 0.05 if n > 1e-6 else np.array([0.0, 0.05, 0.0])
            lines.extend([f"{ind}  End Site", f"{ind}  {{", f"{ind}    OFFSET {tip[0]:.6f} {tip[1]:.6f} {tip[2]:.6f}",
                      f"{ind}  }}"])
        lines.append(f"{ind}}}")

    emit(hips, 0)
    T = root.shape[0]
    lines.extend(["MOTION", f"Frames: {T}", f"Frame Time: {1.0 / fps:.8f}"])
    hips_pos = root - neutral[hips]   # Xposition.. are added to the root OFFSET (zero for Hips)
    for t in range(T):
        vals = list(hips_pos[t])
        for j in order:
            vals.extend(eulers[t, j])
        lines.append(" ".join(f"{v:.6f}" for v in vals))
    with open(path, "w", encoding="ascii", newline="\n") as f:
        f.write("\n".join(lines) + "\n")


def parse_bvh(path):
    """Minimal independent BVH reader: returns names, parents, offsets, channel lists and per-frame values."""
    tokens = open(path, encoding="ascii").read().split()
    i, names, parents, offsets, channels, stack = 0, [], [], [], [], []
    last = None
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
    frames = int(tokens[i + 2]); i += 6  # MOTION Frames: N Frame Time: x
    width = sum(len(c) for c in channels)
    data = np.array([float(v) for v in tokens[i:i + frames * width]]).reshape(frames, width)
    return names, parents, offsets, channels, data


def bvh_fk(path):
    names, parents, offsets, channels, data = parse_bvh(path)
    T = data.shape[0]
    rot = [None] * len(names); pos = [None] * len(names)
    col = 0
    for j in range(len(names)):
        local_t = np.tile(offsets[j], (T, 1))
        R = np.tile(np.eye(3), (T, 1, 1))
        for ch in channels[j]:
            v = data[:, col]; col += 1
            if ch.endswith("position"):
                local_t[:, "XYZ".index(ch[0])] += v
            else:
                R = R @ Rotation.from_euler(ch[0].lower(), v, degrees=True).as_matrix()
        p = parents[j]
        if p < 0:
            rot[j], pos[j] = R, local_t
        else:
            rot[j] = rot[p] @ R
            pos[j] = pos[p] + np.einsum("tij,tj->ti", rot[p], local_t)
    out = {n: pos[j] for j, n in enumerate(names) if n is not None}
    return out


def check_file(path, names, model_joints):
    fk = bvh_fk(path)
    errs = {n: float(np.linalg.norm(fk[n] - model_joints[:, j], axis=1).max())
            for j, n in enumerate(names) if not n.endswith("End")}
    worst = max(errs, key=errs.get)
    return errs[worst], worst


def convert(npz_path, out_path, break_order=False):
    d, names, parents, std, neutral, root, fps = load(npz_path)
    seq = "xyz" if break_order else CHANNELS  # wrong decomposition, still labelled Z X Y in the header
    eulers = Rotation.from_quat(std.reshape(-1, 4)).as_euler(seq.upper(), degrees=True).reshape(std.shape[:2] + (3,))
    write_bvh(out_path, names, parents, neutral, root, eulers, fps)
    err, worst = check_file(out_path, names, d["posed_joints30"].astype(np.float64))
    if err > TOLERANCE_M:
        os.remove(out_path)
        raise ValueError(f"BVH file check failed: {worst} is {err * 1000:.1f} mm from the model; {out_path} deleted")
    return err


def write_reference(out_dir, npz_path):
    d, names, parents, std, neutral, root, fps = load(npz_path)
    os.makedirs(out_dir, exist_ok=True)
    ref = {
        "skeleton": "Kimodo SOMA-30 (Kimodo-SOMA-RP-v1.1), standard T-pose",
        "units": "metres", "up": "+Y", "facing": "+Z", "character_left": "+X",
        "rest_pose": "standing T-pose: arms straight out sideways, left arm along +X, right along -X",
        "bone_local_axes_at_rest": "identical to the world axes for every bone (no roll)",
        "bvh_channel_order": "Zrotation Xrotation Yrotation, R = Rz*Rx*Ry, degrees",
        "hips_height_m": float(neutral[parents.index(-1)][1] - neutral[:, 1].min()),
        "joints": [{"name": n, "parent": names[p] if p >= 0 else None,
                    "rest_world_position": [round(float(v), 6) for v in neutral[j]],
                    "offset_from_parent": [round(float(v), 6) for v in
                                           (neutral[j] - neutral[p] if p >= 0 else neutral[j])]}
                   for j, (n, p) in enumerate(zip(names, parents))],
    }
    with open(os.path.join(out_dir, "soma30_reference.json"), "w", encoding="utf-8") as f:
        json.dump(ref, f, indent=1)
    hips = parents.index(-1)
    write_bvh(os.path.join(out_dir, "soma30_tpose.bvh"), names, parents, neutral,
              neutral[hips][None, :] * 0 + neutral[hips], np.zeros((1, len(names), 3)), fps)


if __name__ == "__main__":
    args = sys.argv[1:]
    if args[:1] == ["--reference"] and len(args) == 3:
        write_reference(args[1], args[2])
        print(f"wrote {args[1]}\\soma30_reference.json and soma30_tpose.bvh")
    elif len(args) in (2, 3) and (len(args) == 2 or args[2] == "--break-order"):
        e = convert(args[0], args[1], break_order=len(args) == 3)
        print(f"wrote {args[1]} (file parsed back: max joint error {e * 1000:.2f} mm vs the model, finger ends excluded)")
    else:
        raise SystemExit(__doc__)
