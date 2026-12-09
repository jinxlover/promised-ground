"""v0.1.5 (v015-fp); v0.1.7 (fp, round 14: "stiff reload hands"): first-person reload clips, made from a man's own aim pose (plain Python + numpy, a second).

His crowd reload, seen from his own eye, threw the weapon across the view and opened his left hand flat in the air; v0.1.5 held every joint 70 % of the way back to the aim
pose, so the weapon hardly moved and the hands stood still through a three-second reload: stiff. <body>_fp_reload is now made for the eye from the aim clip's first frame
(the pose the held view lines the weapon up by), by reaching his arms to places on the weapon:

  - the weapon hangs from his left hand (the skeleton's Rifle joint is the left hand's child), so the left hand keeps it and turns it over a little: the cartridge's side
    and window come up towards the eye, the muzzle lifts, and it jolts when the new cell is struck home;
  - his right hand leaves the grip, finds the cartridge (presses its catch: the spent one drops), goes down out of sight to his belt for a fresh one, comes back under
    the cartridge, strikes it home and returns to the grip. The flamer has no cartridge: his right hand goes up to the valve on his flamer's body and works it.

The right arm reaches by two-bone IK (shoulder and elbow; the elbow kept on the side it was on), the hand turned as given against the weapon. Every other joint holds
the aim frame (fingers too, so they stay closed round what they hold). It begins and ends on the aim frame, so the held view eases in and out of it.
build_fp.py points the first-person Reload at it.

    python tools/blender/humans/fp_clips.py
"""
import os, struct, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE); sys.path.insert(0, os.path.dirname(HERE))
ANIM = os.path.join(ROOT, "assets", "anim"); MODELS = os.path.join(ROOT, "assets", "models")
BODIES = ("soldier_rifle", "soldier_gunner", "soldier_sergeant", "soldier_flame")  # the clip bodies of every man whose hands hold a weapon in first person (fp_grip.GRIPS; the launcher plays his tube's)
GRIP = {"soldier_rifle": "rifle", "soldier_gunner": "gun", "soldier_sergeant": "pistol", "soldier_flame": "flamer"}
# Where the right hand goes on the weapon, from where it holds the grip, in the weapon's frame (m: x right, y along the bore, z up): the low back corner of the cartridge
# (build_lasers.cartridge: the rifle's, the marksman's and the short gun's share his clips, so the rifle's, which is the deepest), the gun's, the pistol's; the flamer's valve.
REACH = {"rifle": (0.006, 0.112, -0.074), "gun": (0.008, 0.118, -0.076), "pistol": (0.006, 0.118, -0.052), "flamer": (0.040, 0.058, 0.066)}

# Keys (share of the clip): the weapon's turn in the left hand (roll about the bore, + turns its top to the right; pitch, + lifts the muzzle), degrees.
# + rolls the top away to the right, so the underside and the cartridge swing towards the eye (above and to the left of the weapon).
# The third number: how far the left arm brings it up and in towards the eye (share of LIFT), so the cartridge and the right hand's work are in sight, not under the frame.
TURN = [(0.00, 0, 0, 0), (0.14, 34, 9, 1), (0.60, 34, 9, 1), (0.645, 31, 12, 1.06), (0.70, 34, 9, 1), (0.84, 8, 2, 0.25), (0.94, 0, 0, 0), (1.00, 0, 0, 0)]
TURN_FLAMER = [(0.00, 0, 0, 0), (0.16, 10, 4, 0.6), (0.74, 10, 4, 0.6), (0.90, 0, 0, 0), (1.00, 0, 0, 0)]
LIFT = (-0.07, -0.01, 0.15)  # m in the weapon's frame at the aim pose (left, back, up)
# The right hand: (share, place as "grip" or "reach" plus an offset in the weapon's frame (m), its turn about the weapon's x axis, degrees (+ tips the fingers up)).
HAND = [(0.00, "grip", (0, 0, 0), 0), (0.08, "grip", (0, 0, 0), 0), (0.20, "reach", (0, -0.010, 0.0), -10), (0.27, "reach", (0, 0, 0.006), -10),
        (0.34, "reach", (0.010, -0.012, -0.040), -18), (0.44, "grip", (0.12, 0.0, -0.21), -35), (0.51, "grip", (0.13, 0.01, -0.23), -40),
        (0.585, "reach", (0, 0, -0.035), -12), (0.645, "reach", (0, 0, 0.004), -8), (0.70, "reach", (0, 0, -0.010), -8), (0.80, "grip", (0.010, -0.010, -0.030), 0),
        (0.88, "grip", (0, 0, 0), 0), (1.00, "grip", (0, 0, 0), 0)]
# The flamer works the valve: two turns of the wrist there (the hand's turn about the weapon's y axis instead), then back.
HAND_FLAMER = [(0.00, "grip", (0, 0, 0), 0), (0.10, "grip", (0, 0, 0), 0), (0.26, "reach", (0, 0, 0), 0), (0.36, "reach", (0, 0.004, 0.002), 38), (0.44, "reach", (0, 0, 0), 0),
               (0.54, "reach", (0, 0.004, 0.002), 38), (0.62, "reach", (0, 0, 0), 0), (0.80, "grip", (0.006, -0.006, 0.02), 0), (0.90, "grip", (0, 0, 0), 0), (1.00, "grip", (0, 0, 0), 0)]


def read(path):
    data = open(path, "rb").read(); assert data[:4] == b"WLAN"; _, J, N, fps, flags = struct.unpack_from("<IIIfI", data, 4); at, names = 24, []
    for _ in range(J):
        n = data[at]; at += 1; names.append(data[at:at + n].decode()); at += n + 4
    return data[:at], names, np.frombuffer(data, "<f4", offset=at).reshape(N, 3 + 4 * J).copy()


def q2m(q):
    x, y, z, w = np.asarray(q, float) / np.linalg.norm(q)
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def m2q(m):
    t = np.trace(m)
    if t > 0:
        s = np.sqrt(t + 1) * 2; q = [(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, s / 4]
    elif m[0, 0] > m[1, 1] and m[0, 0] > m[2, 2]:
        s = np.sqrt(1 + m[0, 0] - m[1, 1] - m[2, 2]) * 2; q = [s / 4, (m[0, 1] + m[1, 0]) / s, (m[0, 2] + m[2, 0]) / s, (m[2, 1] - m[1, 2]) / s]
    elif m[1, 1] > m[2, 2]:
        s = np.sqrt(1 + m[1, 1] - m[0, 0] - m[2, 2]) * 2; q = [(m[0, 1] + m[1, 0]) / s, s / 4, (m[1, 2] + m[2, 1]) / s, (m[0, 2] - m[2, 0]) / s]
    else:
        s = np.sqrt(1 + m[2, 2] - m[0, 0] - m[1, 1]) * 2; q = [(m[0, 2] + m[2, 0]) / s, (m[1, 2] + m[2, 1]) / s, s / 4, (m[1, 0] - m[0, 1]) / s]
    q = np.array(q); return q / np.linalg.norm(q)


def rot(axis, deg):
    a = np.radians(deg); c, s = np.cos(a), np.sin(a); x, y, z = np.asarray(axis, float) / np.linalg.norm(axis)
    return np.array([[c + x * x * (1 - c), x * y * (1 - c) - z * s, x * z * (1 - c) + y * s], [y * x * (1 - c) + z * s, c + y * y * (1 - c), y * z * (1 - c) - x * s], [z * x * (1 - c) - y * s, z * y * (1 - c) + x * s, c + z * z * (1 - c)]])


def T(R=None, p=None):
    M = np.eye(4)
    if R is not None: M[:3, :3] = R
    if p is not None: M[:3, 3] = p
    return M


def skeleton(body):
    import menglb as G
    m = G.load(os.path.join(MODELS, body + ".glb")); js = m["js"]; nodes = js["nodes"]; jn = js["skins"][0]["joints"]; idx = {j: i for i, j in enumerate(jn)}; parent = [-1] * len(jn)
    for i, j in enumerate(jn):
        for c in nodes[j].get("children", []):
            if c in idx: parent[idx[c]] = i
    return m["names"], parent, [np.array(nodes[j].get("translation", [0, 0, 0]), float) for j in jn]


def fk(names, parent, rest, root, R):
    G = [None] * len(names)
    for k in range(len(names)):  # parents come first in the skin's order
        assert parent[k] < k, "joints out of order"
        M = T(R[k], root if parent[k] < 0 else rest[k]); G[k] = M if parent[k] < 0 else G[parent[k]] @ M
    return G


def track(keys, u):
    """Catmull-Rom through the keys' values (tuples), at share u."""
    ts = [k[0] for k in keys]; i = max(0, min(len(keys) - 2, int(np.searchsorted(ts, u, side="right")) - 1)); t0, t1 = ts[i], ts[i + 1]; s = 0 if t1 <= t0 else (u - t0) / (t1 - t0)
    v = lambda j: np.array(keys[max(0, min(len(keys) - 1, j))][1:], float)  # noqa: E731
    p0, p1, p2, p3 = v(i - 1), v(i), v(i + 1), v(i + 2)
    return 0.5 * (2 * p1 + (-p0 + p2) * s + (2 * p0 - 5 * p1 + 4 * p2 - p3) * s * s + (-p0 + 3 * p1 - 3 * p2 + p3) * s ** 3)


def reach_arm(G, j_arm, j_fore, j_hand, target, rot_hand):
    """Two-bone IK: new globals for the upper arm, the forearm and the hand so the hand joint is at `target` turned `rot_hand` (all model space). The elbow stays on the
    side it was on, a little lower."""
    S, E0, W0 = G[j_arm][:3, 3], G[j_fore][:3, 3], G[j_hand][:3, 3]; a, b = np.linalg.norm(E0 - S), np.linalg.norm(W0 - E0)
    d_vec = target - S; d = np.clip(np.linalg.norm(d_vec), abs(a - b) + 1e-3, a + b - 1e-3); u = d_vec / np.linalg.norm(d_vec); tgt = S + u * d
    perp = lambda v, ax: v - ax * np.dot(v, ax)  # noqa: E731
    pole = perp(E0 - S, u); pole = pole / (np.linalg.norm(pole) or 1); down = perp(np.array([0, -1.0, 0]), u); pole = pole + min(1.0, np.linalg.norm(target - W0) / 0.15) * 0.35 * down / (np.linalg.norm(down) or 1); pole /= np.linalg.norm(pole)  # lower only as it reaches away
    ca = np.clip((a * a + d * d - b * b) / (2 * a * d), -1, 1); E = S + u * a * ca + pole * a * np.sqrt(max(0.0, 1 - ca * ca))

    def frame(x, y):
        x = x / np.linalg.norm(x); y = perp(y, x); y = y / (np.linalg.norm(y) or 1); return np.stack([x, y, np.cross(x, y)], 1)
    up_new = frame(E - S, tgt - E) @ frame(E0 - S, W0 - E0).T @ G[j_arm][:3, :3]
    fore_new = frame(tgt - E, S - E) @ frame(W0 - E0, S - E0).T @ G[j_fore][:3, :3]
    return T(up_new, S), T(fore_new, E), T(rot_hand, tgt)


def make(body):
    head, names, rel = read(os.path.join(ANIM, f"{body}_reload.wlanim")); _, an, aim = read(os.path.join(ANIM, f"{body}_aim.wlanim")); N = len(rel)
    sk_names, parent, rest = skeleton(body); assert set(names) <= set(sk_names), body
    J = sk_names.index; q0 = {n: aim[0, 3 + 4 * an.index(n):7 + 4 * an.index(n)] for n in an}; root0 = aim[0, :3].astype(float)
    R0 = [q2m(q0[n]) if n in q0 else np.eye(3) for n in sk_names]; G0 = fk(sk_names, parent, rest, root0, R0)
    rifle, lhand, lfore, larm, lsh = J("Rifle"), J("LeftHand"), J("LeftForeArm"), J("LeftArm"), J("LeftShoulder"); rsh, rarm, rfore, rhand = J("RightShoulder"), J("RightArm"), J("RightForeArm"), J("RightHand")
    assert parent[rifle] == lhand and parent[rhand] == rfore and parent[rfore] == rarm and parent[rarm] == rsh, body
    Gr0 = G0[rifle]; rifle_local = np.linalg.inv(G0[lhand]) @ Gr0; L = (np.linalg.inv(Gr0) @ G0[lhand][:, 3])[:3]  # the left hand in the weapon's frame: the turn's pivot
    H0 = np.linalg.inv(Gr0) @ G0[rhand]; P0 = H0[:3, 3]  # the right hand against the weapon at the grip
    grip = GRIP[body]; reach = P0 + np.array(REACH[grip]); flamer = grip == "flamer"; turn_keys = TURN_FLAMER if flamer else TURN; hand_keys = HAND_FLAMER if flamer else HAND
    place_keys = [(u, *((P0 if at == "grip" else reach) + np.array(off)), deg) for u, at, off, deg in hand_keys]
    out = rel.copy(); most = 0.0
    for t in range(N):
        u = t / (N - 1); roll, pitch, lift = track(turn_keys, u); Rw = rot((1, 0, 0), pitch) @ rot((0, 1, 0), roll)
        Gr = Gr0 @ T(None, L + np.array(LIFT) * lift) @ T(Rw) @ T(None, -L); Gl = Gr @ np.linalg.inv(rifle_local)  # the left hand turned about itself and brought up, the weapon with it
        Larm, Lfore, Lhand = reach_arm(G0, larm, lfore, lhand, Gl[:3, 3], Gl[:3, :3]); Gr = Lhand @ rifle_local  # the weapon where the left hand really got to
        k = track(place_keys, u); p, deg = k[:3], k[3]; Rh = rot((0, 1, 0), deg) if flamer else rot((1, 0, 0), deg)
        Ht = Gr @ T(H0[:3, :3] @ Rh, p)  # the hand's wanted place and turn, against the weapon as it is now
        Garm, Gfore, Ghand = reach_arm(G0, rarm, rfore, rhand, Ht[:3, 3], Ht[:3, :3]); most = max(most, float(np.linalg.norm(Ghand[:3, 3] - Ht[:3, 3])))
        local = {larm: G0[lsh][:3, :3].T @ Larm[:3, :3], lfore: Larm[:3, :3].T @ Lfore[:3, :3], lhand: Lfore[:3, :3].T @ Lhand[:3, :3], rarm: G0[rsh][:3, :3].T @ Garm[:3, :3], rfore: Garm[:3, :3].T @ Gfore[:3, :3], rhand: Gfore[:3, :3].T @ Ghand[:3, :3]}
        out[t, :3] = root0
        for kk, n in enumerate(names):
            j = sk_names.index(n); out[t, 3 + 4 * kk:7 + 4 * kk] = m2q(local[j]) if j in local else q0.get(n, out[t, 3 + 4 * kk:7 + 4 * kk])
    for t in (0, N - 1):  # it starts and ends exactly on the aim frame
        assert all(abs(abs(float(np.dot(out[t, 3 + 4 * kk:7 + 4 * kk], q0[n]))) - 1) < 1e-4 for kk, n in enumerate(names) if n in q0), (body, t)
    path = os.path.join(ANIM, f"{body}_fp_reload.wlanim"); open(path, "wb").write(head + out.astype("<f4").tobytes()); print("wrote", path, N, f"frames; hand short of its mark by at most {most * 100:.1f} cm")


if __name__ == "__main__":
    for b in BODIES: make(b)
