"""B11 step 1: moves every human clip made on the old 29-joint skeleton onto the 39-joint one. Plain Python + numpy.

    python tools/mixamo/convert_old_clips.py OLD_SKINNED.glb [assets/anim]

Until the Mixamo moves replace them (B11's later steps), the game's own clips must still fit every human model, because
Skeleton.Require wants one skeleton everywhere. Each frame: every old joint's turn away from its bind is put on the new
joint of the same name (world space, so the new joint places don't matter); the pelvis stays where it was; arms and
legs are then bent (two-bone IK) so hands and feet land exactly where they did, which keeps the rifle in the hands and
the feet on the ground. The new joints follow: twist joints hold their rest turn under their parent (no roll yet),
the thumb's second joint likewise, the middle finger moves with the index. Files that are not on the old skeleton are
left alone. Written over themselves.
"""
import glob, os, struct, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "blender")); sys.path.insert(0, HERE)
import export_body as E  # noqa: E402
import skeleton as S  # noqa: E402


def read(path):
    d = open(path, "rb").read()
    if d[:4] != b"WLAN": raise ValueError(path)
    _, J, N, fps, flags = struct.unpack_from("<IIIfI", d, 4); at, names, parents = 24, [], []
    for _ in range(J):
        n = d[at]; at += 1; names.append(d[at:at + n].decode()); at += n; parents.append(struct.unpack_from("<i", d, at)[0]); at += 4
    a = np.frombuffer(d, "<f4", offset=at).reshape(N, 3 + 4 * J).astype(float)
    return dict(names=names, parents=parents, fps=fps, flags=flags, root=a[:, :3].copy(), q=a[:, 3:].reshape(N, J, 4).copy())


def write(path, names, parents, fps, flags, root, q):
    q = q / np.linalg.norm(q, axis=2, keepdims=True)
    for t in range(1, len(q)):
        flip = (q[t] * q[t - 1]).sum(1) < 0; q[t][flip] *= -1
    out = bytearray(b"WLAN" + struct.pack("<IIIfI", 1, len(names), len(q), fps, flags))
    for n, p in zip(names, parents): out += bytes([len(n)]) + n.encode() + struct.pack("<i", p)
    out += np.concatenate([root, q.reshape(len(q), -1)], 1).astype("<f4").tobytes(); open(path, "wb").write(out)


def q2m(q):
    x, y, z, w = q / np.linalg.norm(q)
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def norm(v):
    n = np.linalg.norm(v); return v / n if n > 1e-12 else v


def rot_min(a, b):
    a, b = norm(a), norm(b); v = np.cross(a, b); c = float(np.dot(a, b))
    if c < -0.999999:
        ax = norm(np.cross(a, [1, 0, 0] if abs(a[0]) < 0.9 else [0, 1, 0])); return 2 * np.outer(ax, ax) - np.eye(3)
    vx = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + vx + vx @ vx / (1 + c)


class Rig:
    def __init__(self, names, parents, bind):
        self.names, self.parents, self.bind = names, parents, bind; self.ix = {n: k for k, n in enumerate(names)}
        self.R = bind[:, :3, :3]
        self.t = np.array([(np.linalg.inv(bind[p]) @ bind[k])[:3, 3] if p >= 0 else bind[k][:3, 3] for k, p in enumerate(parents)])
        self.kids = [[c for c, p in enumerate(parents) if p == k] for k in range(len(names))]

    def world(self, root, q):
        Rw = np.zeros((len(self.names), 3, 3)); P = np.zeros((len(self.names), 3))
        for k, p in enumerate(self.parents):
            L = q2m(q[k])
            if p < 0: Rw[k], P[k] = L, root
            else: Rw[k], P[k] = Rw[p] @ L, P[p] + Rw[p] @ self.t[k]
        return Rw, P

    def positions(self, Rw, root):
        P = np.zeros((len(self.names), 3))
        for k, p in enumerate(self.parents):
            P[k] = root if p < 0 else P[p] + Rw[p] @ self.t[k]
        return P

    def below(self, j):
        out = [j]
        for c in self.kids[j]: out += self.below(c)
        return out


def hinge_pole(rig, Rw, a, b, knee, dn):
    """Which way the elbow or knee points, from its hinge as the game measures it (RagdollBake.HingeAxis): elbows bend
    toward +X of the rest pose, knees toward -X. The joint sits on the far side of the bend."""
    u = norm(rig.bind[b][:3, 3] - rig.bind[a][:3, 3]); bend = np.array([-1.0 if knee else 1.0, 0, 0])
    axis = Rw[a] @ rig.R[a].T @ norm(np.cross(u, bend))
    return -np.cross(axis, dn)


def two_bone(rig, Rw, root, a, b, c, target, knee):
    """Turns a and b (whole chains below) so joint c lands on target, in the plane the limb is bent in now; a limb
    that is straight or bent the wrong way bends the way its hinge allows."""
    P = rig.positions(Rw, root); pa, pb, pc = P[a], P[b], P[c]
    l1, l2 = np.linalg.norm(pb - pa), np.linalg.norm(pc - pb)
    d = target - pa; dist = float(np.clip(np.linalg.norm(d), abs(l1 - l2) + 1e-5, l1 + l2 - 1e-5)); dn = norm(d)
    pole = (pb - pa) - dn * np.dot(pb - pa, dn); want = hinge_pole(rig, Rw, a, b, knee, dn); want = want - dn * np.dot(want, dn)
    if np.linalg.norm(pole) < 0.02 or np.dot(pole, want) < 0: pole = want
    pole = norm(pole)
    ca = (l1 * l1 + dist * dist - l2 * l2) / (2 * l1 * dist); sa = np.sqrt(max(0.0, 1 - ca * ca))
    knee = pa + l1 * (ca * dn + sa * pole)
    D = rot_min(pb - pa, knee - pa)
    for k in rig.below(a): Rw[k] = D @ Rw[k]
    P = rig.positions(Rw, root)
    D = rot_min(P[c] - P[b], pa + dn * dist - P[b])
    for k in rig.below(b): Rw[k] = D @ Rw[k]


def convert(clip, old, new):
    N = len(clip["q"]); J = len(new.names)
    root_out = np.zeros((N, 3)); q_out = np.zeros((N, J, 4))
    copy = {}
    for s in ("Left", "Right"):
        copy.update({f"{s}HandMiddle1": f"{s}HandIndex1", f"{s}HandMiddle2": f"{s}HandIndex2"})
    hips_shift = new.bind[new.ix["Hips"]][:3, 3] - old.bind[old.ix["Hips"]][:3, 3]
    for t in range(N):
        Ro, Po = old.world(clip["root"][t], clip["q"][t])
        Rw = np.zeros((J, 3, 3))
        for k, n in enumerate(new.names):
            src = copy.get(n, n)
            if src in old.ix:
                o = old.ix[src]; Rw[k] = Ro[o] @ old.R[o].T @ new.R[k]
            else:   # twist joints, second thumb joint: their rest turn under the parent
                p = new.parents[k]; Rw[k] = Rw[p] @ new.R[p].T @ new.R[k]
        h = old.ix["Hips"]
        root = Po[h] + Ro[h] @ old.R[h].T @ hips_shift
        for s in ("Left", "Right"):
            for a, b, c in ((f"{s}UpLeg", f"{s}Leg", f"{s}Foot"), (f"{s}Arm", f"{s}ForeArm", f"{s}Hand")):
                keep = {k: Rw[k].copy() for k in new.below(new.ix[c])}
                two_bone(new, Rw, root, new.ix[a], new.ix[b], new.ix[c], Po[old.ix[c]], knee=a.endswith("UpLeg"))
                for k, R in keep.items(): Rw[k] = R
                # twist joints ride their parents again after the bend
                for tw, par in ((f"{s}ArmTwist", f"{s}Arm"), (f"{s}ForeArmTwist", f"{s}ForeArm")):
                    i, p = new.ix[tw], new.ix[par]; Rw[i] = Rw[p] @ new.R[p].T @ new.R[i]
        root_out[t] = root
        for k, p in enumerate(new.parents):
            L = Rw[k] if p < 0 else Rw[p].T @ Rw[k]
            q_out[t, k] = mat_to_quat(L)
    # the clip starts over the same spot on the ground as before (the pelvis's own point moved inside it)
    root_out[:, [0, 2]] -= root_out[0, [0, 2]] - clip["root"][0, [0, 2]]
    return root_out, q_out


def mat_to_quat(R):
    u, _, vt = np.linalg.svd(R); R = u @ vt
    t = np.trace(R)
    if t > 0:
        s = np.sqrt(t + 1) * 2; q = [(R[2, 1] - R[1, 2]) / s, (R[0, 2] - R[2, 0]) / s, (R[1, 0] - R[0, 1]) / s, 0.25 * s]
    elif R[0, 0] > R[1, 1] and R[0, 0] > R[2, 2]:
        s = np.sqrt(1 + R[0, 0] - R[1, 1] - R[2, 2]) * 2; q = [0.25 * s, (R[0, 1] + R[1, 0]) / s, (R[0, 2] + R[2, 0]) / s, (R[2, 1] - R[1, 2]) / s]
    elif R[1, 1] > R[2, 2]:
        s = np.sqrt(1 + R[1, 1] - R[0, 0] - R[2, 2]) * 2; q = [(R[0, 1] + R[1, 0]) / s, 0.25 * s, (R[1, 2] + R[2, 1]) / s, (R[0, 2] - R[2, 0]) / s]
    else:
        s = np.sqrt(1 + R[2, 2] - R[0, 0] - R[1, 1]) * 2; q = [(R[0, 2] + R[2, 0]) / s, (R[1, 2] + R[2, 1]) / s, 0.25 * s, (R[1, 0] - R[0, 1]) / s]
    q = np.array(q); return q / np.linalg.norm(q)


def rigs(old_glb):
    js, b = E.read_glb(old_glb); f = E.skin_facts(js, b)
    obind = np.array([np.linalg.inv(np.array(m, float).reshape(4, 4).T) for m in f["ibm"]])
    for k in range(len(obind)):
        u, _, vt = np.linalg.svd(obind[k][:3, :3]); obind[k][:3, :3] = u @ vt
    names, parents, bind, _, _ = S.load()
    return Rig(f["names"], f["parents"], obind), Rig(names, parents, bind)


def main():
    a = sys.argv[1:]
    old, new = rigs(a[0]); folder = a[1] if len(a) > 1 else os.path.join(HERE, "..", "..", "assets", "anim")
    done = 0
    for path in sorted(glob.glob(os.path.join(folder, "*.wlanim"))):
        c = read(path)
        if c["names"] != old.names or c["parents"] != old.parents: continue
        root, q = convert(c, old, new)
        # check: every hand and foot where it was, within a millimetre
        for t in range(len(q)):
            Ro, Po = old.world(c["root"][t], c["q"][t]); Rn, Pn = new.world(root[t], q[t])
            err = max(np.linalg.norm(Pn[new.ix[n]] - Po[old.ix[n]]) for n in ("LeftHand", "RightHand", "LeftFoot", "RightFoot", "Rifle"))
            if err > 0.002: print(f"  {os.path.basename(path)} frame {t}: a hand or foot moved {err * 1000:.1f} mm")
        write(path, new.names, new.parents, c["fps"], c["flags"], root, q); done += 1
    print("converted", done, "clips")


if __name__ == "__main__":
    main()
