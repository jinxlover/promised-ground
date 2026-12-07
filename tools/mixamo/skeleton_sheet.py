"""B11 step 1: the skeleton sheet, old rig against new, on the real soldier. Plain Python + numpy + matplotlib (no
graphics card: the bodies are skinned here and drawn as shaded triangles).

    python tools/mixamo/skeleton_sheet.py OLD_MODEL.glb OLD_ANIM_DIR NEW_MODEL.glb NEW_ANIM_DIR OUT.png

Rows: rest, standing aim, kneel in cover, the dig at its deepest, a run stride, arms straight overhead (the shoulder),
a wrist turned 90 degrees (the forearm: the new rig shares the turn with ForeArmTwist, as the clip converter will), and
close-ups of shoulder and hip in the kneel. Columns: side and front, old then new. Joints drawn on top.
"""
import os, struct, sys
import numpy as np
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.collections import PolyCollection

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from reskin import accessor  # noqa: E402
from convert_old_clips import read, q2m, rot_min  # noqa: E402
sys.path.insert(0, os.path.join(HERE, "..", "blender"))
import export_body as E  # noqa: E402


class Model:
    def __init__(self, path):
        js, b = E.read_glb(path); f = E.skin_facts(js, b)
        self.names, self.parents = f["names"], f["parents"]; self.ix = {n: k for k, n in enumerate(self.names)}
        self.ibm = np.array(f["ibm"], float).reshape(-1, 4, 4).transpose(0, 2, 1); self.bind = np.linalg.inv(self.ibm)
        self.t = np.array([(np.linalg.inv(self.bind[p]) @ self.bind[k])[:3, 3] if p >= 0 else self.bind[k][:3, 3] for k, p in enumerate(self.parents)])
        prim = js["meshes"][0]["primitives"][0]; at = prim["attributes"]
        self.v = accessor(js, b, at["POSITION"]).astype(float); self.j = accessor(js, b, at["JOINTS_0"]).astype(int)
        self.w = accessor(js, b, at["WEIGHTS_0"]).astype(float); self.tri = accessor(js, b, prim["indices"]).reshape(-1, 3).astype(int)
        self.kids = [[c for c, p in enumerate(self.parents) if p == k] for k in range(len(self.names))]

    def below(self, j):
        out = [j]
        for c in self.kids[j]: out += self.below(c)
        return out

    def pose_clip(self, clip, t):
        G = np.zeros((len(self.names), 4, 4))
        for k, p in enumerate(self.parents):
            L = np.eye(4); L[:3, :3] = q2m(clip["q"][t, k]); L[:3, 3] = clip["root"][t] if p < 0 else self.t[k]
            G[k] = L if p < 0 else G[p] @ L
        return G

    def turn(self, G, joint, axis, deg):
        """Turns a joint and everything below it about a model-space axis through the joint."""
        a = np.radians(deg); ax = np.array(axis, float); ax /= np.linalg.norm(ax)
        K = np.array([[0, -ax[2], ax[1]], [ax[2], 0, -ax[0]], [-ax[1], ax[0], 0]]); R = np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K
        j = self.ix[joint]; c = G[j][:3, 3].copy()
        for k in self.below(j):
            G[k][:3, :3] = R @ G[k][:3, :3]; G[k][:3, 3] = c + R @ (G[k][:3, 3] - c)
        return G

    def skin(self, G):
        S = G @ self.ibm; vh = np.c_[self.v, np.ones(len(self.v))]; out = np.zeros((len(self.v), 3))
        for k in range(4):
            out += self.w[:, k:k + 1] * np.einsum("vab,vb->va", S[self.j[:, k]][:, :3, :], vh)
        return out


def draw(ax, m, G, view, box):
    P = m.skin(G); a, b, depth = {"side": (0, 1, 2), "front": (2, 1, 0)}[view]
    T = P[m.tri]; n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    look = np.zeros(3); look[depth] = 1 if view == "side" else -1
    shade = 0.35 + 0.6 * np.abs(n @ look); order = np.argsort(T[:, :, depth].mean(1) * (1 if view == "front" else -1))
    ax.add_collection(PolyCollection(T[order][:, :, [a, b]], facecolors=np.c_[np.repeat(shade[order, None], 3, 1) * [0.86, 0.80, 0.72], np.ones(len(order))], edgecolors="none"))
    J = G[:, :3, 3]
    for k, p in enumerate(m.parents):
        if p >= 0: ax.plot([J[p, a], J[k, a]], [J[p, b], J[k, b]], "-", color=(0.8, 0.1, 0.1), lw=0.8)
    ax.plot(J[:, a], J[:, b], "o", color=(0.8, 0.1, 0.1), ms=1.5)
    ax.set_xlim(*box[0]); ax.set_ylim(*box[1]); ax.set_aspect("equal"); ax.set_xticks([]); ax.set_yticks([])


def main():
    old_m, old_dir, new_m, new_dir, out = sys.argv[1:6]
    M = {"old": (Model(old_m), old_dir), "new": (Model(new_m), new_dir)}
    WHOLE = ((-0.9, 0.9), (-0.05, 1.85))

    def clip_pose(name, frame):
        return lambda m, d: m.pose_clip(read(os.path.join(d, name + ".wlanim")), frame)

    def rest(m, d):
        return m.bind.copy()

    def overhead(m, d):
        G = m.bind.copy()
        for s, z in (("Left", -1), ("Right", 1)):
            m.turn(G, f"{s}Arm", (1, 0, 0), 120 * -z)
        return G

    def wrist(m, d):
        G = m.bind.copy()
        for s in ("Left", "Right"):
            h = m.ix[f"{s}Hand"]; e = m.ix[f"{s}ForeArm"]; axis = G[h][:3, 3] - G[e][:3, 3]
            m.turn(G, f"{s}Hand", axis, 90)
            if f"{s}ForeArmTwist" in m.ix: m.turn(G, f"{s}ForeArmTwist", axis, 45)
        return G
    rows = [("rest", rest, WHOLE), ("standing aim", clip_pose("soldier_rifle_aim", 0), WHOLE), ("kneel in cover", clip_pose("soldier_rifle_cover", 0), WHOLE),
            ("dig, deepest", clip_pose("soldier_rifle_dig", 14), WHOLE), ("run stride", clip_pose("soldier_rifle_run", 6), WHOLE),
            ("arms overhead", overhead, WHOLE), ("wrists turned 90", wrist, ((-0.7, 0.7), (0.5, 1.6))),
            ("kneel: hip close-up", clip_pose("soldier_rifle_cover", 0), ((-0.45, 0.45), (0.0, 0.9))),
            ("overhead: shoulder close-up", overhead, ((-0.5, 0.5), (1.05, 2.0)))]
    fig, axs = plt.subplots(len(rows), 4, figsize=(12, 3.2 * len(rows)))
    for r, (label, pose, box) in enumerate(rows):
        for c, (which, view) in enumerate((("old", "side"), ("new", "side"), ("old", "front"), ("new", "front"))):
            m, d = M[which]; draw(axs[r, c], m, pose(m, d), view, box)
            axs[r, c].set_title(f"{label}: {which} ({len(m.names)} joints), {view}", fontsize=8)
    plt.tight_layout(); plt.savefig(out, dpi=int(os.environ.get("DPI", "80"))); print("wrote", out)


if __name__ == "__main__":
    main()
