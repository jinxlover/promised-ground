"""v0.3.10: what of the Snuffer touches something, worked out after a clip's pose is made (anim.py calls Touch.frame for every frame):

pads     P.pad[side] = dict(w, at, yaw, floor): the forelimb is solved so that its pad stands flat at a place on the ground (w 0..1), or is kept at least floor above it
chin     P.chin = 0..1: the head (jaws too) never goes into the ground; at 1 it lies on it. Feelers are kept out of it always
stalks   P.limp = a Limp: after a death the four stems are only weight. Each is a stem, a bend and a stalk, falling, and stopped by the ground, the back, the legs and each other, with a
         little bounce, then still. Where a stalk ends up is what it lies on, so none can stand in the air or pass through another
All in the bug's own axes (+X ahead, +Y its left, +Z up), metres."""
import numpy as np
from scipy.spatial.transform import Rotation as Rn, Slerp
from kit import *
from anim import rv

G = 8.83
def log(R): return Rn.from_matrix(R).as_rotvec()
def least(a, b):
    """The smallest turn that takes direction a to direction b."""
    a, b = unit(a), unit(b); c = np.cross(a, b); s = np.linalg.norm(c); d = float(np.dot(a, b))
    if s < 1e-9: return np.eye(3) if d > 0 else rv(np.pi * unit(np.cross(a, A(0, 1, 0))))
    return rv(c / s * np.arctan2(s, d))
def part_turn(Ra, Rb, w): return Ra @ rv(log(Ra.T @ Rb) * w)
def over(x, floor, soft=.025):
    """x, but never under floor; rounded where they meet, so nothing jerks."""
    return floor + soft * np.logaddexp(0, (x - floor) / soft)

class Touch:
    def __init__(s, an):
        s.an = an; g = s.g = an.rig; B = an.B; s.left = {}; s.pad = {}
        for sd in "lr": s.pad[sd] = grid_mesh(B.by(f"arm_{sd}_pad"), 0)["P"]
        s.head = s.take(lambda c: c.part == "head" and not c.name.startswith("feel_")); s.feel = {sd: {k: s.take(lambda c: c.name == f"feel_{sd}_{k}") for k in "ab"} for sd in "lr"}
        pts = []; rn = np.random.default_rng(4)                       # the body as points on its surface with their normals, 5 cm apart: what a falling stalk can lie on
        for c in B.c:
            if not c.body or c.lods[0] is None or c.name.startswith(("yoke", "bladder", "strap", "duct", "stalk", "feel", "eye", "ha", "hh", "palp", "jaw", "maxl")) or any(x in c.name for x in ("_claw", "_heel", "_spur", "_t0", "_t1", "_t2", "_o0", "_o1", "_f0", "_f1", "_us")) or (c.part or "").startswith("stalk"): continue
            m = grid_mesh(c, 0); P, t = m["P"], m["tri"]; a, b, d = P[t[:, 0]], P[t[:, 1]], P[t[:, 2]]; n = np.cross(b - a, d - a); ar = np.linalg.norm(n, axis=1) / 2; k = rn.choice(len(t), max(4, int(ar.sum() / .0016)), p=ar / ar.sum()); u = rn.random((len(k), 2)); u = np.where(u.sum(1, keepdims=True) > 1, 1 - u, u)
            q = a[k] + (b - a)[k] * u[:, :1] + (d - a)[k] * u[:, 1:]; nn = unit(n[k])
            if c.kind == "plate": top = ((q - np.stack([q[:, 0], 0 * q[:, 0], np.full(len(q), 1.10)], 1)) * nn).sum(1) > .05; q, nn = q[top], nn[top]             # a plate's underside stops nothing: it would throw a stalk lying on the plate through it
            J, W = weights(c, q, g); pts.append((q, nn, J, W))
        s.V, s.N, s.J, s.W = [np.concatenate([p[i] for p in pts]) for i in range(4)]
    def take(s, pick):
        out = [(m["P"], *weights(c, m["P"], s.g)) for c in s.an.B.c if c.body and pick(c) and (m := grid_mesh(c, 0)) is not None]; return [np.concatenate([o[i] for o in out]) for i in range(3)]
    def skin(s, VJW, R, X, N=None):
        V, J, W = VJW; J = J.astype(int); pos = np.array(s.g.pos); Rm, Xm = np.stack(R), np.stack(X); v = n = 0
        for k in range(4):
            w = W[:, k:k + 1]
            if not w.any(): continue
            v = v + w * (np.einsum("nij,nj->ni", Rm[J[:, k]], V - pos[J[:, k]]) + Xm[J[:, k]]); n = n + w * np.einsum("nij,nj->ni", Rm[J[:, k]], N) if N is not None else 0
        return v if N is None else (v, unit(n))
    def frame(s, P, t, u):
        if getattr(P, "chin", None) is not None: s.chin(P, P.chin)
        for sd, how in getattr(P, "pad", {}).items(): s.arm(P, sd, **how)
        if getattr(P, "feel_up", True): s.feelers(P)
        if getattr(P, "limp", None) is not None: P.limp.frame(P, t)

    def arm(s, P, sd, w=0.0, at=None, yaw=0.0, floor=None, lay=.45):
        g = s.g; _, R, X = s.an.solve(P); n = f"arm_{sd}"; a, b, c = (g.i(n + x) for x in ("_a", "_b", "_c")); V = s.pad[sd]; s0, s1, s2 = g.pos[a], g.pos[b], g.pos[c]; sole = A(*((V[:, :2].min(0) + V[:, :2].max(0)) / 2), V[:, 2].min()); m = 1 if sd == "l" else -1
        Rc = R[c] if w <= 0 else part_turn(R[c], rv(A(0, 0, yaw * m)), w); free = X[c] + R[c] @ (sole - s2); spot = free if w <= 0 else mix(free, A(*at), w); an_ = spot - Rc @ (sole - s2)
        if floor is not None: low = float(((V - s2) @ Rc.T)[:, 2].min() + an_[2]); fl = floor if at is None else mix(floor, min(floor, at[2]), ss(.4, 1, w)); an_[2] += (over(low, fl) if w < .5 else max(low, fl)) - low
        if np.linalg.norm(an_ - X[c]) < 1e-6 and w <= 0: return
        S = X[a]; l1, l2 = np.linalg.norm(s1 - s0), np.linalg.norm(s2 - s1); d = an_ - S; D = np.linalg.norm(d); D2 = np.clip(D, abs(l1 - l2) * 1.05, (l1 + l2) * .998); s.left[sd] = max(s.left.get(sd, 0), abs(D - D2) * (w > .95)); d = d / D
        e = X[b] - S; pole = e - d * np.dot(e, d); out = R[0] @ A(.0, m * .5, .6); pole = mix(unit(pole), unit(out - d * np.dot(out, d)), .85 * ss(0, 1, w) * lay); pole = unit(pole - d * np.dot(pole, d)); ca = np.clip((l1 * l1 + D2 * D2 - l2 * l2) / (2 * l1 * D2), -1, 1); k = S + (d * ca + pole * np.sqrt(1 - ca * ca)) * l1; w_ = S + d * D2
        Ra = least(R[a] @ (s1 - s0), k - S) @ R[a]; Rb = least(R[b] @ (s2 - s1), w_ - k) @ R[b]; P.j[n + "_a"] = log(R[g.parent[a]].T @ Ra); P.j[n + "_b"] = log(Ra.T @ Rb); P.j[n + "_c"] = log(Rb.T @ Rc)

    def chin(s, P, w):
        neck, head = P.j.get("neck", np.zeros(3)), P.j.get("head", np.zeros(3))
        def low(k): P.j["neck"] = neck + A(0, -.45 * k, 0); P.j["head"] = head + A(0, -.55 * k, 0); _, R, X = s.an.solve(P); return float(s.skin(s.head, R, X)[:, 2].min())
        z = low(0)
        if z < 0 or w > 0:
            a, b = (0., 1.4) if z < 0 else (-.7, 0.)
            for _ in range(14): m = (a + b) / 2; a, b = (m, b) if low(m) < 0 else (a, m)
            low(b if z < 0 else b * w)
    def feelers(s, P):
        g = s.g
        for sd in "lr":
            for k in "ab":
                nm = f"feel_{sd}_{k}"; j = g.i(nm); _, R, X = s.an.solve(P); nxt = g.at(f"feel_{sd}_b") if k == "a" else s.feel[sd]["b"][0][np.argmax(np.linalg.norm(s.feel[sd]["b"][0] - g.at(nm), axis=1))]; V = s.feel[sd][k]
                limp = 0 if getattr(P, "limp", None) is None else P.chin; z0 = float(s.skin(V, R, X)[:, 2].min())
                if z0 > .006 and not limp: continue
                d = R[j] @ (nxt - g.pos[j]); ax = unit(np.cross(d, A(0, 0, 1))); a, b = (0., 1.6) if z0 < .006 else (-1.5, 0.)
                for _ in range(12):
                    m = (a + b) / 2; Rw = rv(ax * m) @ R[j]; z = ((V[0] - g.pos[j]) @ Rw.T)[:, 2].min() + X[j][2]; a, b = (m, b) if z < .006 else (a, m)
                b = b if z0 < .006 else b * limp * (.35 if k == "a" else 1); P.j[nm] = log(R[g.parent[j]].T @ rv(ax * b) @ R[j])               # a dead one's hang down on the ground

class Limp:
    """The four stems as dead weight from time t0 on. kicks: [(time, stem, (x, y, z) metres a second at the stalk's tip)], in the body's axes: what throws them apart when it falls."""
    A_, B_, RD, RS = .40, 2.64, .100, .150                          # hinge to bend, bend to the stalk's tip, how thick a stalk and its stem are (half)
    SUB = 10
    def __init__(s, touch, t0, kicks=(), side=.88, down=.72, bend=.85, carry=1.0, darts=True):
        s.t, s.t0, s.kicks, s.side, s.bend, s.down = touch, t0, list(kicks), side, bend, down; s.carry = carry; s.x = None; s.prev = None; s.end = s.held = None
        s.s = np.linspace(.12, 2.60, 40) / s.B_; s.r = np.where(s.s * s.B_ < .50, s.RS, s.RD); s.ws = np.where(s.s * s.B_ < .50, 1, 1)
    def bodies(s, P):
        _, R, X = s.t.an.solve(P); p = s.t.g.i("abd_a"); H = np.stack([X[s.t.g.i(f"stalk_{i}_a")] for i in (1, 2, 3, 4)]); C, N = s.t.skin((s.t.V, s.t.J, s.t.W), R, X, s.t.N); return R, X, R[p], H, C, N
    def frame(s, P, t):
        g = s.t.g; R, X, Rp, H, C, N = s.bodies(P); ia = [g.i(f"stalk_{i}_a") for i in (1, 2, 3, 4)]; ib = [g.i(f"stalk_{i}_b") for i in (1, 2, 3, 4)]; ex = A(1, 0, 0)
        if t < s.t0 - 1e-6 or s.x is None:
            B = np.stack([X[j] for j in ib]); T = B + np.stack([R[j] @ ex for j in ib]) * s.B_
            if s.prev is not None: s.v = np.concatenate([B - s.prev[4], T - s.prev[5]]) * 30 * s.carry
            if t >= s.t0 - 1e-6: s.x = np.concatenate([B, T]); s.tw = [(least(ex, R[j] @ ex).T @ R[j]) for j in ib]; s.tA = [log(least(ex, Rp.T @ R[j] @ ex).T @ Rp.T @ R[j])[0] for j in ia]; s.tB = [log(least(ex, R[i].T @ R[j] @ ex).T @ R[i].T @ R[j])[0] for i, j in zip(ia, ib)]
            s.prev = (Rp, H, C, N, B, T); s.last = t; return
        Rp0, H0, C0, N0 = s.prev[:4]; n = s.SUB; h = (t - s.last) / n
        for k in range(n):
            f = (k + 1) / n; now = s.last + h * (k + 1); s.step(part_turn(Rp0, Rp, f), mix(H0, H, f), mix(C0, C, f), N, h, now, (C - C0) / (t - s.last))
            for q in [q for q in s.kicks if s.last + h * k < q[0] <= now]: s.v[q[1] + 3] += Rp @ A(*q[2]); s.v[q[1] - 1] += Rp @ A(*q[2]) * .13
        s.prev = (Rp, H, C, N, None, None); s.last = t
        if s.end and t > s.end - .30:                                 # at rest: from here they only go where the body goes
            if s.held is None: s.held = [(Rp.T @ (s.x[i] - H[i]), Rp.T @ (s.x[i + 4] - H[i])) for i in range(4)]
            s.x = np.stack([H[i] + Rp @ s.held[i][q] for q in (0, 1) for i in range(4)]); s.v[:] = 0
        for i in range(4):
            dA = Rp.T @ unit(s.x[i] - H[i]); La = least(ex, dA) @ rv(A(s.tA[i], 0, 0)); Ra = Rp @ La; dB = Ra.T @ unit(s.x[i + 4] - s.x[i]); P.j[f"stalk_{i + 1}_a"] = log(La); P.j[f"stalk_{i + 1}_b"] = log(least(ex, dB) @ rv(A(s.tB[i], 0, 0)))
    def joints(s, Rp, H):
        x = s.x
        for i in range(4):
            d = Rp.T @ unit(x[i] - H[i]); d = unit(A(max(d[0], -.18), np.clip(d[1], -s.side, s.side), max(d[2], -s.down))); x[i] = H[i] + Rp @ d * s.A_; dw = Rp @ d
            e = x[i + 4] - x[i]; e = unit(e); a = np.arccos(np.clip(np.dot(dw, e), -1, 1))
            if a > s.bend: e = rv(unit(np.cross(dw, e)) * s.bend) @ dw
            e = Rp.T @ e; e = Rp @ unit(A(max(e[0], -.10), e[1], e[2])); x[i + 4] = x[i] + e * s.B_          # none falls over backwards: the hinge stops upright, and the bladders are behind it
    def step(s, Rp, H, C, N, h, now, vC):
        x0 = s.x.copy(); s.v[:, 2] -= G * h * np.r_[1., 1, 1, 1, 1.35, 1.35, 1.35, 1.35]; s.v *= np.exp(-h * .9); v0 = s.v.copy(); s.x = s.x + s.v * h; hit = np.zeros((8, 3)); near = []
        for i in range(4): q = mix(s.x[i], s.x[i + 4], s.s[:, None]); lo, hi = q.min(0) - .30, q.max(0) + .30; near.append(np.flatnonzero(((C > lo) & (C < hi)).all(1)))
        for it in range(5):
            s.joints(Rp, H)
            for i in range(4):
                q = mix(s.x[i], s.x[i + 4], s.s[:, None]); dep = s.r - q[:, 2]; j = int(np.argmax(dep))
                if dep[j] > 0: s.push(i, s.s[j], A(0, 0, 1.) * dep[j], hit)
                I = near[i]
                if len(I):
                    c, n = C[I], N[I]; e = s.x[i + 4] - s.x[i]; tt = np.clip((c - s.x[i]) @ e / (e @ e), s.s[0], s.s[-1]); d = s.x[i] + tt[:, None] * e - c; dn = (d * n).sum(1); dl = (d * d).sum(1) - dn * dn; dep = np.where((dl < .050 ** 2) & (dn > -.06) & (tt * s.B_ > .55), s.RD - dn, -1); j = int(np.argmax(dep))  # the stem itself may press into the wet flesh it grows from: a push so near the hinge would fling the far end
                    if dep[j] > 0: s.push(i, tt[j], n[j] * min(dep[j], .05), hit)
            for i in range(4):
                for k in range(i + 1, 4):
                    q, p = mix(s.x[i], s.x[i + 4], s.s[:, None]), mix(s.x[k], s.x[k + 4], s.s[:, None]); d = q[:, None] - p[None]; D = np.sqrt((d * d).sum(-1)); dep = s.r[:, None] + s.r[None] + .008 - D; a, b = np.unravel_index(int(np.argmax(dep)), dep.shape)
                    if dep[a, b] > 0: e = d[a, b] / max(D[a, b], 1e-6) * dep[a, b] / 2; s.push(i, s.s[a], e, hit); s.push(k, s.s[b], -e, hit)
        s.joints(Rp, H); s.v = np.clip((s.x - x0) / h, -14, 14)
        for j in range(8):
            l = np.linalg.norm(hit[j])
            if l > 1e-6:
                n = hit[j] / l; vn = float(v0[j] @ n); vt = s.v[j] - n * (s.v[j] @ n); s.v[j] = s.v[j] - vt * min(1., h * 4)
                out = .25 + (-vn * .16 if vn < -1.2 else 0); s.v[j] -= n * max(0., float(s.v[j] @ n) - out)                                                                 # what stops it may throw it back a little, never hurl it
    def push(s, i, k, d, hit):
        wa, wb = .35, 1.0; l = 1 / ((1 - k) ** 2 * wa + k * k * wb); s.x[i] += d * l * wa * (1 - k); s.x[i + 4] += d * l * wb * k; hit[i] += d * (1 - k); hit[i + 4] += d * k
