"""v0.1.5 (v015-fp): the sergeant's number board and its staff ride his back (Spine2) as one stiff piece.

suit.py weighted the staff by nearness (Spine1, LeftShoulder, Neck) and the board wholly to the Neck, so every turn of his head bent the staff and swung
the board forward; in first person the staff crossed the eye's view as a long dark bar down the left of the screen. suit.py now hangs them on Spine2;
this applies the same to the shipped files without rebuilding the soldier (no Blender, a second):

    python tools/blender/humans/fix_staff.py [--models assets/models]

Changes soldier_sergeant.glb (every level; his gore pieces are not skinned, nothing to change). Then cut his first-person body again:
    python tools/blender/humans/build_fp.py --kinds soldier_sergeant
"""
import os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.dirname(HERE))
import menglb as G  # noqa: E402

# The staff (suit.py: a 0.011 m pole at the back's left, x = back - 0.03, from 1.14 m to 2.02 m) and the board on top (2.0 m to 2.22 m), glTF model space.
POLE_X, POLE_Z, POLE_R = -0.207, -0.17, 0.016


def staff(P):
    pole = (np.abs(P[:, 0] - POLE_X) < POLE_R) & (np.abs(P[:, 2] - POLE_Z) < POLE_R) & (P[:, 1] > 1.13) & (P[:, 1] < 2.03)
    board = (P[:, 1] >= 1.995) & (P[:, 0] < -0.18) & (P[:, 2] < -0.01) & (P[:, 2] > -0.33)
    return pole | board


def fix(path):
    m = G.load(path); spine2 = m["names"].index("Spine2"); n = 0
    for lod in m["lods"]:
        for p in lod:
            a = p["attr"]
            if "JOINTS_0" not in a: continue
            s = staff(a["POSITION"]); n += int(s.sum())
            a["JOINTS_0"][s] = np.array([spine2, 0, 0, 0], a["JOINTS_0"].dtype); a["WEIGHTS_0"][s] = np.array([1, 0, 0, 0], a["WEIGHTS_0"].dtype)
    G.save(m, path, m["js"].get("asset", {}).get("generator", "Dirtside")); print(f"{os.path.basename(path)}: {n} vertices of the staff and board now on Spine2")
    return n


if __name__ == "__main__":
    a = sys.argv[1:]; models = a[a.index("--models") + 1] if "--models" in a else os.path.join(HERE, "..", "..", "..", "assets", "models")
    assert fix(os.path.join(models, "soldier_sergeant.glb")) > 0, "no staff found"
