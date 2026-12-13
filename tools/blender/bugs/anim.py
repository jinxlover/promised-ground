"""Clips for one bug: python anim.py hurrier [clip ...]. Writes assets/anim/bug_<name>_<clip>.wlanim (30 a second, see Anim/AnimClip.cs).

A clip is a function of time giving the body's place and turn, small turns of the other joints, and where each foot is. Legs are solved to
the feet, so a planted foot cannot slide; every walking clip stands still while the ground would move back under it at the stated speed.
Axes: +X forward, +Y left, +Z up. A turn is a rotation vector; about +Y a positive one lifts what is behind the joint and lowers what is in front.
"""
import importlib, os, struct, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from kit import *
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..")); FPS = 30; TAU = 2 * np.pi
LEGS = ("leg_l1", "leg_r1", "leg_l2", "leg_r2")

def rv(v):
    v = np.asarray(v, float); a = np.linalg.norm(v)
    if a < 1e-9: return np.eye(3)
    k = v / a; K = np.array([[0, -k[2], k[1]], [k[2], 0, -k[0]], [-k[1], k[0], 0]]); return np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K
def quat(R):
    t = np.trace(R); q = np.empty(4)
    if t > 0: s = np.sqrt(t + 1) * 2; q[:] = (R[2, 1] - R[1, 2]) / s, (R[0, 2] - R[2, 0]) / s, (R[1, 0] - R[0, 1]) / s, s / 4
    else:
        i = int(np.argmax(np.diag(R))); j, k = (i + 1) % 3, (i + 2) % 3; s = np.sqrt(max(1 + R[i, i] - R[j, j] - R[k, k], 1e-12)) * 2; q[i] = s / 4; q[j] = (R[j, i] + R[i, j]) / s; q[k] = (R[k, i] + R[i, k]) / s; q[3] = (R[k, j] - R[j, k]) / s
    return q / np.linalg.norm(q)
def basis(d, n): d = unit(d); n = unit(n - d * np.dot(n, d)); return np.stack([d, n, np.cross(d, n)], 1)
def mir(v): return A(-v[0], v[1], -v[2])
def key(t, *ks):
    """Smooth value through (time, value) pairs; flat at the ends."""
    ts = [k[0] for k in ks]; vs = np.array([k[1] for k in ks], float)
    if t <= ts[0]: return vs[0]
    if t >= ts[-1]: return vs[-1]
    return PchipInterpolator(ts, vs, axis=0)(t)

class Pose:
    def __init__(s, an): s.pos = an.rig.pos[0].copy(); s.rot = np.zeros(3); s.j = {}; s.foot = {n: an.rest[n][4].copy() for n in LEGS}; s.curl = {n: 0. for n in LEGS}; s.pitch = {n: 0. for n in LEGS}; s.free = {}; s.pad = {}
    def add(s, j, v): s.j[j] = s.j.get(j, np.zeros(3)) + A(*v)
    def both(s, j, v): s.add(j, v); s.add(swap_lr(j), mir(A(*v)))

class Animator:
    def __init__(s, B):
        s.B = B; s.rig = B.rig; s.S = B.S; s.n = len(s.rig.names); g = s.rig; s.rest = {}
        for n in LEGS:
            p = [g.at(n + x) for x in ("_a", "_b", "_c", "_d")]; s.rest[n] = p + [B.toes[n]]
        m = assemble(B.c, g, {k: (0, 0, 2, 2, False) for k in [c.name for c in B.c]}, 8, 1); s.V, s.J, s.W = m["P"], m["J"].astype(int), m["W"]; s.core = np.array([not g.names[j].startswith(("leg", "arm", "feel", "palp", "jaw", "head")) for j in s.J[:, 0]])
    def solve(s, P):
        """World turns and places of every joint."""
        g = s.rig; R = [None] * s.n; X = [None] * s.n; L = [None] * s.n
        for i, nm in enumerate(g.names):
            p = g.parent[i]; leg = next((n for n in LEGS if nm.startswith(n + "_")), None)
            if p < 0: L[i] = R[i] = rv(P.rot); X[i] = P.pos; continue
            X[i] = X[p] + R[p] @ (g.pos[i] - g.pos[p])
            if leg and leg not in P.free:
                if nm.endswith("_a"): s.leg(P, leg, R[p], X[i])
                R[i] = s._w[leg][nm[-1]]; L[i] = R[p].T @ R[i]
            else: L[i] = rv(P.j.get(nm, np.zeros(3))); R[i] = R[p] @ L[i]
        return L, R, X
    def leg(s, P, n, Rp, H):
        p0, p1, p2, p3, p4 = s.rest[n]; T = P.foot[n]; z = A(0, 0, 1); up = Rp @ z; loc = Rp.T @ (T - H); r0 = p4 - p0; az = np.arctan2(loc[1], loc[0]) - np.arctan2(r0[1], r0[0]); az = (az + np.pi) % TAU - np.pi
        lift = P.curl[n]; Ra = Rp @ rv(z * az * .75) @ rv(P.j.get(n + "_a", np.zeros(3))); q1 = H + Ra @ (p1 - p0); out = unit(Rp @ rv(z * az) @ unit((p4 - p0) * A(1, 1, 0)))
        # foot: keeps its rest turn on the ground, tips when lifted
        side = np.cross(z, unit((p4 - p3) * A(1, 1, 0))); Rd = rv(side * P.pitch[n]); ank = T + Rd @ (p3 - p4)
        l2, l3 = np.linalg.norm(p2 - p1), np.linalg.norm(p3 - p2); d = ank - q1; D = np.linalg.norm(d); D2 = np.clip(D, abs(l2 - l3) * 1.05, (l2 + l3) * .995); d = d / D; s.reach = max(s.reach, D / (l2 + l3)) if hasattr(s, "reach") else D / (l2 + l3)
        a = np.arccos(np.clip((l2 ** 2 + D2 ** 2 - l3 ** 2) / (2 * l2 * D2), -1, 1)); rp = p2 - p1; rd = unit(p3 - p1); pole0 = rp - rd * np.dot(rp, rd); pole = Rp @ rv(z * az) @ pole0; pole = unit(pole - d * np.dot(pole, d)); k = q1 + (d * np.cos(a) + pole * np.sin(a)) * l2; an = q1 + d * D2
        nr = np.cross(p2 - p1, p3 - p2); nw = np.cross(k - q1, an - k); s._w[n] = dict(a=Ra, b=basis(k - q1, nw) @ basis(p2 - p1, nr).T, c=basis(an - k, nw) @ basis(p3 - p2, nr).T, d=Rd)
    def skin(s, R, X):
        pos = np.array(s.rig.pos); Rm = np.stack(R); Xm = np.stack(X); v = 0
        for k in range(4): j = s.J[:, k]; v = v + s.W[:, k:k + 1] * (np.einsum("nij,nj->ni", Rm[j], s.V - pos[j]) + Xm[j])
        return v
    def clip(s, name, frames, f, loops, ground=None, only=None):
        """f(t, u) -> Pose, t seconds, u 0..1. ground: keep the lowest point on the ground from this time on (bodies that fall)."""
        s.reach = 0; s._w = {}; roots, qs, feet = [], [], []; last = None
        for i in range(frames):
            t = i / FPS; u = i / (frames - 1); P = f(t, u % 1 if loops else u); L, R, X = s.solve(P)
            if ground is not None:
                low = s.skin(R, X)[s.core if only else slice(None), 2].min() + .015 * s.S; k = ss(ground[0], ground[1], t); dz = -low if low < 0 else -low * k; P.pos = P.pos + A(0, 0, dz); L, R, X = s.solve(P)
            if getattr(s, "after", None): s.after(P, t, u); L, R, X = s.solve(P)           # v0.3.10: what a kind works out once its body is placed (the Snuffer's pads, chin and limp stalks: snuffer_ground.py)
            q = np.stack([quat(l) for l in L])
            if last is not None: q = np.where((q * last).sum(1, keepdims=True) < 0, -q, q)
            last = q; roots.append(X[0]); qs.append(q); feet.append([X[s.rig.i(n + "_d")] + R[s.rig.i(n + "_d")] @ (s.rest[n][4] - s.rest[n][3]) for n in LEGS])
        roots, qs = np.array(roots), np.array(qs); err = np.abs(np.abs((qs[0] * qs[-1]).sum(1)) - 1).max() if loops else 0; assert err < 1e-4, (name, err)
        assert np.isfinite(qs).all(); V = np.abs(np.diff(np.array(feet), axis=0)).max()
        y = yup(roots); r = np.array(qs); r = np.stack([r[..., 0], r[..., 2], -r[..., 1], r[..., 3]], -1); p = os.path.join(ROOT, "assets", "anim", f"{s.B.name}_{name}.wlanim"); os.makedirs(os.path.dirname(p), exist_ok=True)
        with open(p, "wb") as fh:
            fh.write(b"WLAN" + struct.pack("<IIIfI", 1, s.n, frames, FPS, int(loops)))
            for n, pa in zip(s.rig.names, s.rig.parent): b = n.encode(); fh.write(struct.pack("<B", len(b)) + b + struct.pack("<i", pa))
            for k in range(frames): fh.write(y[k].astype("<f4").tobytes() + r[k].astype("<f4").tobytes())
        s.feet = np.array(feet); print(f"{name}: {frames} frames, longest leg reach {s.reach:.3f}"); return np.array(feet)

# ---------------------------------------------------------------- shared movement
def feelers(P, t, T, amp=1.0, seed=0):
    """Never still. T: loop length, so whole numbers of beats."""
    for k, (sd, ph) in enumerate((("l", 0.), ("r", 2.1))):
        w = lambda n, p=0: np.sin(TAU * n * t / T + ph + p + seed); m = 1 if sd == "l" else -1; b = max(1, round(T * .8))
        P.add(f"feel_{sd}_a", A(m * .10 * w(b), .22 * w(b + 1, 1), m * .30 * w(max(1, b - 1), 2)) * amp); P.add(f"feel_{sd}_b", A(0, .30 * w(2 * b, .6), m * .28 * w(b + 2, 1.4)) * amp)
def jaws(P, a): P.both("jaw_l", (0, 0, a));
def mouth(P, t, T, amp=1.0): b = max(1, round(T * 1.4)); P.both("palp_l", A(.12 * np.sin(TAU * b * t / T), .20 * np.sin(TAU * (b + 1) * t / T), 0) * amp)
def plates(P, f, amp): [P.add(f"plate_{i + 1}", (0, amp * f(i), 0)) for i in range(5)]

def gait(an, P, u, speed, T, duty, phases, lift, width=1.0, push=0.0, shift=0.0):
    """Feet of a walking cycle. Planted for the share duty, moving back at the stated speed."""
    trav = speed * T * duty
    for n in LEGS:
        w = (u + phases[n]) % 1; r = an.rest[n][4]; y = r[1] * width
        if w < duty: s = w / duty; P.foot[n] = A(r[0] + shift + trav * (.5 - s), y, r[2]); P.pitch[n] = 0
        else:
            s = (w - duty) / (1 - duty); e = s - np.sin(TAU * s) / TAU * .75; h = np.sin(np.pi * s ** .85) ** 1.2
            P.foot[n] = A(r[0] + shift + trav * (-.5 + e), y * (1 - .06 * h), r[2] + lift * h); P.pitch[n] = -.95 * np.sin(np.pi * np.clip(s * 1.15, 0, 1)) * (1 - .4 * s) * (1 if an.S < 3 else .6)

def check_planted(an, feet, speed, duty, phases, frames):
    """Slide of planted feet against ground that moves back at the stated speed, metres."""
    worst = 0
    for k, n in enumerate(LEGS):
        u = (np.arange(frames) / (frames - 1) + phases[n]) % 1
        for i in range(frames - 1):
            if u[i] < duty - 1e-9 and u[i + 1] < duty and u[i + 1] > u[i]: worst = max(worst, abs(feet[i + 1, k, 0] - feet[i, k, 0] + speed / FPS))
    print(f"  planted feet slide {worst * 1000:.2f} mm a frame"); assert worst < .002 * an.S, worst

def swing(x): return np.sin(TAU * x)

if __name__ == "__main__":
    kind = sys.argv[1]; m = importlib.import_module(kind); B = m.build(); an = Animator(B); m.clips(an, set(sys.argv[2:]))
