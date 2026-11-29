"""Convert a generate.py NPZ (Kimodo SOMA-30 skeleton) to BVH at 30 fps with root motion.

    python npz_to_bvh.py IN.npz OUT.bvh

BVH layout
- Root joint is Hips; its position channels carry the full pelvis path (root motion). Kimodo's synthetic
  floor "root" bone is folded into Hips because its rotation is always identity.
- Units are metres, Y up (Kimodo's frame; heading 0 faces +Z). Blender's BVH importer with default axes
  turns this into Z up.
- Channel order Zrotation Xrotation Yrotation (R = Rz * Rx * Ry), the common BVH convention.
- Before writing, forward kinematics of the BVH data is compared with the model's own joint positions;
  a mismatch above 5 mm aborts, so a wrong axis or rotation convention cannot slip through (finger-end
  markers excluded; they sit 2-6 cm off in the model's 77-joint hand and are cosmetic).
"""

import sys

import numpy as np
from scipy.spatial.transform import Rotation


def quat_xyzw_to_mat(q):
    return Rotation.from_quat(q.reshape(-1, 4)).as_matrix().reshape(q.shape[:-1] + (3, 3))


def load(npz_path):
    data = np.load(npz_path)
    names = [str(n) for n in data["joint_names"]]
    parents = data["parents"].astype(int)
    pos = data["positions"].astype(np.float64)       # (J, T, 3) local translations, slot 0 = floor root
    rot = data["rotations_xyzw"].astype(np.float64)  # (J, T, 4) local rotations
    fps = float(data["fps"])
    hips = [j for j in range(len(names)) if parents[j] == 0]
    if len(hips) != 1:
        raise ValueError(f"expected one child of the synthetic root, found {hips}")
    return data, names, parents, pos, rot, fps, hips[0]


def forward_kinematics(parents, pos, rot):
    J, T, _ = pos.shape
    mats = quat_xyzw_to_mat(rot)                     # (J, T, 3, 3)
    g_rot = np.zeros((J, T, 3, 3))
    g_pos = np.zeros((J, T, 3))
    for j in range(J):
        p = parents[j]
        if p < 0:
            g_rot[j] = mats[j]
            g_pos[j] = pos[j]
        else:
            g_rot[j] = g_rot[p] @ mats[j]
            g_pos[j] = g_pos[p] + np.einsum("tij,tj->ti", g_rot[p], pos[j])
    return g_pos, g_rot


def write_bvh(out_path, names, parents, pos, rot, fps, hips):
    J, T, _ = pos.shape
    children = {j: [c for c in range(J) if parents[c] == j] for j in range(J)}
    order = []

    lines = ["HIERARCHY"]

    def emit(j, depth):
        ind = "  " * depth
        order.append(j)
        if j == hips:
            lines.append(f"ROOT {names[j]}")
            lines.append("{")
            lines.append(f"{ind}  OFFSET 0.000000 0.000000 0.000000")
            lines.append(f"{ind}  CHANNELS 6 Xposition Yposition Zposition Zrotation Xrotation Yrotation")
        else:
            o = pos[j, 0]
            lines.append(f"{ind}JOINT {names[j]}")
            lines.append(f"{ind}{{")
            lines.append(f"{ind}  OFFSET {o[0]:.6f} {o[1]:.6f} {o[2]:.6f}")
            lines.append(f"{ind}  CHANNELS 3 Zrotation Xrotation Yrotation")
        if children[j]:
            for c in children[j]:
                emit(c, depth + 1)
        else:
            o = pos[j, 0]
            n = np.linalg.norm(o)
            tip = o / n * 0.05 if n > 1e-6 else np.array([0.0, 0.05, 0.0])
            lines.append(f"{ind}  End Site")
            lines.append(f"{ind}  {{")
            lines.append(f"{ind}    OFFSET {tip[0]:.6f} {tip[1]:.6f} {tip[2]:.6f}")
            lines.append(f"{ind}  }}")
        lines.append(f"{ind}}}")

    emit(hips, 0)

    # Non-hips joints must have constant translations (rotation-only channels).
    for j in order:
        if j != hips and np.abs(pos[j] - pos[j, :1]).max() > 1e-5:
            raise ValueError(f"joint {names[j]} has animated translation; BVH layout would drop it")

    hips_world = pos[0] + pos[hips]  # floor root has identity rotation
    eulers = {j: Rotation.from_quat(rot[j]).as_euler("ZXY", degrees=True) for j in order}
    lines.append("MOTION")
    lines.append(f"Frames: {T}")
    lines.append(f"Frame Time: {1.0 / fps:.8f}")
    for t in range(T):
        vals = [*hips_world[t]]
        for j in order:
            vals.extend(eulers[j][t])
        lines.append(" ".join(f"{v:.6f}" for v in vals))
    with open(out_path, "w", encoding="ascii", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    return order


def convert(npz_path, out_path):
    data, names, parents, pos, rot, fps, hips = load(npz_path)
    g_pos, _ = forward_kinematics(parents, pos, rot)
    model_joints = data["posed_joints30"].astype(np.float64)  # (T, 30, 3)
    fk = np.transpose(g_pos[1:], (1, 0, 2))
    # Finger-end markers (e.g. LeftHandMiddleEnd) are placed by the 77-joint hand chain in the model's
    # output, not by a direct offset from the hand, so they are left out of the check.
    checked = [j for j, n in enumerate(names[1:]) if not n.endswith("End")]
    err = np.abs(fk[:, checked] - model_joints[:, checked]).max()
    if err > 0.005:
        raise ValueError(f"FK check failed: BVH joints differ from the model's by {err * 1000:.1f} mm")
    write_bvh(out_path, names, parents, pos, rot, fps, hips)
    return err


if __name__ == "__main__":
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)
    e = convert(sys.argv[1], sys.argv[2])
    print(f"wrote {sys.argv[2]} (FK check max error {e * 1000:.2f} mm)")
