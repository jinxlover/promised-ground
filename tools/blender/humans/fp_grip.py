"""v0.1.5 (v015-fp): first-person hands that hold the weapon (plain Python + numpy; build_fp.py calls it).

The crowd's aim clip puts his hands near the weapon, not on it: fine at forty metres, a loose claw a hand's length from the eye. In first person the hands are
made where they belong in the aim clip's first frame (the frame HeldView lines the weapon up by): the right hand round the pistol grip, the index finger on the
trigger, the thumb over the back of the grip; the left hand under the fore-end, fingers up its far side, thumb along its near side; the sleeves from his own
elbows to the cuffs. Each piece is then carried back into his bind pose through the joint it rides (palm on the hand, each finger segment on its own finger
joint, the ring and little fingers on the middle one's, the sleeve on the forearm), so his own clips move them: the trigger finger pulls in the fire clip,
the hands follow the weapon through the reload. Nothing of another game: the shapes are a hand's, the sizes his.

Frame: the weapon's own (its Rifle joint): metres, x right, y along the bore, z up.
"""
import numpy as np

# Per weapon: the pistol grip (top middle, bottom middle, half width, half depth, the trigger's face) and the fore-end where the left hand lies (y from, y to,
# the middle's height, half width, half height). From tools/blender/weapons/build_lasers.py (rifle_stock, foregrip, the gun's and the pistol's own lofts).
GRIPS = {
    "rifle": dict(top=(0, -0.012, -0.030), bottom=(0, -0.052, -0.118), hw=0.0175, hd=0.024, trigger=(0.0, 0.031, -0.047), fore=(0.245, 0.335, -0.012, 0.030, 0.034)),
    "gun": dict(top=(0, -0.012, -0.036), bottom=(0, -0.052, -0.118), hw=0.019, hd=0.025, trigger=(0.0, 0.031, -0.055), fore=(0.250, 0.340, -0.018, 0.034, 0.040)),
    "pistol": dict(top=(0, -0.012, -0.032), bottom=(0, -0.048, -0.113), hw=0.0175, hd=0.023, trigger=(0.0, 0.031, -0.045), fore=(0.150, 0.205, 0.009, 0.027, 0.042)),
    # v0.1.5 (fp): the flamer's flamer (on his body, suit.py): its slanted grip, and the left hand round the barrel and the fuel line under it.
    "flamer": dict(top=(0, 0.010, -0.030), bottom=(0, -0.066, -0.112), hw=0.017, hd=0.022, trigger=(0.0, 0.040, -0.045), fore=(0.300, 0.390, 0.0, 0.022, 0.028)),
    # The launcher's tube (weapon_tube_fp, as build_fp.held places it: TUBE_BACK 0.10 behind the Rifle joint, its axis at z 0; v0.1.6: on his shoulder in his tube clips): the right
    # hand round its trigger grip (the tube's own y 0.206 top, 0.188 bottom), the left under the tube where the rifle's handguard would be (mixamo_clips.tube_place puts it there).
    "tube": dict(top=(0, 0.106, -0.058), bottom=(0, 0.088, -0.123), hw=0.016, hd=0.020, trigger=(0.0, 0.135, -0.070), fore=(0.245, 0.335, 0.0, 0.047, 0.047),
                 # v0.1.7 (fp, round 14: the left hand lay flat and open under the bare tube): its front grip (build_lasers.build_tube, TUBE_FRONT 0.33 less the 0.10 the tube
                 # sits back): top middle, bottom middle, half width, half depth. The left hand closes round it as the right does round the trigger grip.
                 front=dict(top=(0, 0.230, -0.054), bottom=(0, 0.210, -0.134), hw=0.0145, hd=0.0185)),
}
GRIP_OF = {"weapon_laser_rifle_fp": "rifle", "weapon_laser_marksman_fp": "rifle", "weapon_laser_shortgun_fp": "rifle", "weapon_laser_gun_fp": "gun", "weapon_laser_pistol_fp": "pistol"}


def _u(v):
    v = np.asarray(v, float); n = np.linalg.norm(v); return v / n if n > 1e-12 else v


class Mesh:
    def __init__(self):
        self.p, self.j, self.kind, self.tri, self.away = [], [], [], [], []  # away: a point each triangle faces away from (set right in orient())
        self.tex = []  # v0.1.5 (fp): each point's place on the hands' own skin sheet (fp_skin.py): (tile, round, along), or None (the sleeve wears his jacket)

    def add(self, pts, joints, kind, tex=None):
        first = len(self.p); self.p += list(pts); self.j += [joints] * len(pts); self.kind += [kind] * len(pts); self.tex += list(tex) if tex is not None else [None] * len(pts); return first

    def sweep(self, path, radii, joints_of, kind, k=10, flat=0.85, cap0=True, cap1=True, up=(0, 0, 1), tile=None, back_of=None):
        """A tube along `path` (N,3) with `radii` (N); joints_of(i) gives each ring's joints ((j1, j2), (w1, w2)). Rounded ends. tile: its place on the skin sheet, round it
        from back_of(centre) (the back of the finger, where the nail is: the middle of the tile) and along it from the first ring to the last."""
        path = np.asarray(path, float); n = len(path); T = [_u(path[min(i + 1, n - 1)] - path[max(i - 1, 0)]) for i in range(n)]
        ref = _u(np.cross(T[0], up) if abs(np.dot(T[0], _u(up))) < 0.95 else np.cross(T[0], (1, 0, 0))); rings = []
        for i in range(n):
            side = _u(ref - T[i] * np.dot(ref, T[i])); ref = side; top = np.cross(T[i], side)
            pts = [path[i] + (side * np.cos(a) + top * np.sin(a) * flat) * radii[i] for a in np.linspace(0, 2 * np.pi, k, endpoint=False)]
            tex = None if tile is None else [(tile, round_of(q, path[i], T[i], back_of(path[i])), i / (n - 1)) for q in pts]
            rings.append(self.add(pts, joints_of(i), kind, tex))
        for ri, (r0, r1) in enumerate(zip(rings, rings[1:])):
            mid = (path[ri] + path[ri + 1]) / 2
            for i in range(k):
                a, b, c, d = r0 + i, r0 + (i + 1) % k, r1 + i, r1 + (i + 1) % k; self.tri += [[a, b, c], [b, d, c]]; self.away += [mid, mid]
        for end, ring, out in ((cap0, rings[0], -T[0]), (cap1, rings[-1], T[-1])):
            if not end: continue
            i = 0 if ring == rings[0] else n - 1; c = self.add([path[i] + out * radii[i] * 0.75], joints_of(i), kind, None if tile is None else [(tile, 0.5, float(i > 0))])
            for q in range(k): self.tri.append([ring + q, ring + (q + 1) % k, c]); self.away.append(path[i] - out * radii[i])

    def slab(self, grid_out, grid_in, joints, kind, tile=None):
        """A thick curved plate between an outer and an inner grid of points (rows, cols, 3), closed round its rim. tile: on the skin sheet, the outer face (the back of
        the hand) in the middle half of the tile, the inner face (the palm) in the outer quarters."""
        R, C = grid_out.shape[:2]; rc = [(r, c) for r in range(R) for c in range(C)]
        to = None if tile is None else [(tile, 0.27 + 0.46 * c / (C - 1), 0.04 + 0.92 * r / (R - 1)) for r, c in rc]; ti = None if tile is None else [(tile, 0.97 - 0.2 * c / (C - 1), 0.04 + 0.92 * r / (R - 1)) for r, c in rc]
        o = self.add(grid_out.reshape(-1, 3), joints, kind, to); i_ = self.add(grid_in.reshape(-1, 3), joints, kind, ti)
        at = lambda base, r, c: base + r * C + c  # noqa: E731
        middle = (grid_out.reshape(-1, 3).mean(0) + grid_in.reshape(-1, 3).mean(0)) / 2
        for r in range(R - 1):
            for c in range(C - 1):
                self.tri += [[at(o, r, c), at(o, r + 1, c), at(o, r, c + 1)], [at(o, r + 1, c), at(o, r + 1, c + 1), at(o, r, c + 1)]]; self.away += [grid_in[r, c], grid_in[r + 1, c + 1]]
                self.tri += [[at(i_, r, c), at(i_, r, c + 1), at(i_, r + 1, c)], [at(i_, r + 1, c), at(i_, r, c + 1), at(i_, r + 1, c + 1)]]; self.away += [grid_out[r, c], grid_out[r + 1, c + 1]]
        rim = [(r, 0) for r in range(R)] + [(R - 1, c) for c in range(1, C)] + [(r, C - 1) for r in range(R - 2, -1, -1)] + [(0, c) for c in range(C - 2, 0, -1)]
        for (r0, c0), (r1, c1) in zip(rim, rim[1:] + rim[:1]):
            a, b, c, d = at(o, r0, c0), at(o, r1, c1), at(i_, r0, c0), at(i_, r1, c1); self.tri += [[a, c, b], [b, c, d]]
            inner = grid_out[min(max(r0, 1), R - 2), min(max(c0, 1), C - 2)]; self.away += [inner, inner]  # the rim faces away from the plate's inside

    def orient(self):
        """Every triangle turned to face away from its own inside point; then smooth normals."""
        p = np.array(self.p, float); t = np.array(self.tri, np.int64); aw = np.array(self.away, float)
        fn = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]); flip = (fn * (p[t].mean(1) - aw)).sum(1) < 0; t[flip] = t[flip][:, [0, 2, 1]]
        fn = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]); n = np.zeros_like(p)
        for k in range(3): np.add.at(n, t[:, k], fn)
        self.tri = t; return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def round_of(q, centre, axis, back):
    """Where a point is round a limb, 0..1, the back (back: a direction from the limb's middle) at 0.5 and the seam on the far side."""
    axis = _u(axis); d = np.asarray(q, float) - centre; d = d - axis * np.dot(d, axis); b = np.asarray(back, float) - axis * np.dot(back, axis)
    return float(0.5 + np.arctan2(np.dot(np.cross(b, d), axis), np.dot(b, d)) / (2 * np.pi))


TILES = {"wrist": 0, "palm": 1, "thumb": 2, "index": 3, "middle": 4, "ring": 5, "little": 6}  # the skin sheet's tiles (fp_skin.py)


def _finger_joints(J, side, which):
    f = {"index": "Index", "middle": "Middle", "ring": "Middle", "little": "Middle", "thumb": "Thumb"}[which]
    return J(side + "Hand" + f + "1"), J(side + "Hand" + f + "2")


def _finger(m, pts, r0, r1, J, side, which, back_of, k=10):
    """A finger along pts (knuckle, middle joint, last joint, tip): its first bone on <finger>1, the rest on <finger>2, blended at the middle joint."""
    pts = np.asarray(pts, float); path = []
    for a, b in zip(pts, pts[1:]): path += [a + (b - a) * t for t in (0, 0.33, 0.66)]
    path.append(pts[-1]); n = len(path); j1, j2 = _finger_joints(J, side, which)
    def jw(i):
        t = i / (n - 1)
        if t < 0.27: return ((j1, 0), (1.0, 0.0))
        if t < 0.40: return ((j1, j2), (0.5, 0.5))
        return ((j2, 0), (1.0, 0.0))
    radii = [r0 + (r1 - r0) * i / (n - 1) for i in range(n)]; radii[0] *= 1.05
    m.sweep(path, radii, jw, "hand", k=k, flat=0.88, tile=TILES[which], back_of=back_of)


def right_hand(m, g, J):
    """Round the pistol grip: palm on its back and right, three fingers round its front, index on the trigger, thumb over its back to the left side."""
    T, B = np.array(g["top"], float), np.array(g["bottom"], float); a = _u(B - T); x = np.array([1.0, 0, 0]); f = _u(np.cross(a, x)); f = f if f[1] > 0 else -f
    hw, hd, L = g["hw"], g["hd"], np.linalg.norm(B - T)
    def on(s, th, off):  # a point on the grip's skin, s along it (0 top), th round it (0 right, 90 front, 180 left, 270 back), off outwards
        c = T + a * L * s; d = x * np.cos(np.radians(th)) * hw + f * np.sin(np.radians(th)) * hd; return c + d + _u(d) * off
    hand = (J("RightHand"), 0), (1.0, 0.0); back = lambda c: (c - T) - a * np.dot(c - T, a)  # noqa: E731  # out from the grip's middle
    th = np.linspace(-88, 12, 7); s = np.linspace(0.06, 0.88, 6)
    m.slab(np.array([[on(si, t, 0.0115) for t in th] for si in s]), np.array([[on(si, t, 0.0015) for t in th] for si in s]), hand, "hand", tile=TILES["palm"])
    for which, si, r in (("middle", 0.27, 0.0094), ("ring", 0.50, 0.0089), ("little", 0.73, 0.0079)):
        _finger(m, [on(si, 8, 0.0095), on(si, 72, 0.0092), on(si + 0.02, 128, 0.0090), on(si + 0.03, 168, 0.0085)], r, r * 0.84, J, "Right", which, back)
    knuckle = on(0.04, 12, 0.010); _finger(m, [knuckle, knuckle + np.array([-0.004, 0.026, -0.004]), np.array(g["trigger"]) + np.array([0.008, 0.004, 0.006]), np.array(g["trigger"]) + np.array([0.0, -0.002, -0.006])],
                                           0.0092, 0.0078, J, "Right", "index", back)
    _finger(m, [on(-0.02, -70, 0.013), on(-0.06, -128, 0.011), on(-0.02, -175, 0.0105), on(0.08, 150, 0.0095)], 0.0118, 0.0095, J, "Right", "thumb", back)
    return on(0.62, -62, 0.004)  # the heel of the hand: the wrist runs into it


def left_hand(m, g, J):
    """Under the fore-end: palm under it and up its near side, four fingers up its far side, thumb along its near side pointing ahead."""
    y0, y1, zc, hw, hh = g["fore"]; xc = g.get("fore_x", 0.0)  # v0.1.5 (fp, round 12): the fore-end's middle across, where the weapon is shifted sideways (the launcher's tube)
    def on(y, ph, off):  # ph round the fore-end: 0 right, 90 up, 180 left, 270 under
        d = np.array([np.cos(np.radians(ph)) * hw, 0, np.sin(np.radians(ph)) * hh]); return np.array([xc, y, zc]) + d + _u(d) * off
    hand = (J("LeftHand"), 0), (1.0, 0.0); ys = np.linspace(y0 + 0.004, y1 - 0.004, 6); ph = np.linspace(196, 302, 7); back = lambda c: np.array([c[0] - xc, 0, c[2] - zc])  # noqa: E731
    m.slab(np.array([[on(y, p, 0.0115) for p in ph] for y in ys]), np.array([[on(y, p, 0.0015) for p in ph] for y in ys]), hand, "hand", tile=TILES["palm"])
    span = y1 - y0
    for which, t, r in (("index", 0.88, 0.0090), ("middle", 0.64, 0.0094), ("ring", 0.40, 0.0089), ("little", 0.17, 0.0079)):
        y = y0 + span * t; _finger(m, [on(y, 296, 0.0095), on(y + 0.002, 334, 0.0092), on(y + 0.004, 10, 0.0090), on(y + 0.006, 50, 0.0085)], r, r * 0.84, J, "Left", which, back)
    # v0.1.7 (fp, round 14: from the eye the left hand read as a flat open palm: all that showed was the thumb lying straight along the near side): the thumb curls up the
    # near side and over onto the top, pointing ahead, as a hand clamps a fore-end; bent at its joints, its back and nail towards the eye.
    _finger(m, [on(y0 + 0.004, 228, 0.013), on(y0 + span * 0.30, 198, 0.0115), on(y0 + span * 0.60, 160, 0.0105), on(y0 + span * 0.90, 132, 0.0095)], 0.0118, 0.0095, J, "Left", "thumb", back)
    return on(y0 + 0.006, 236, 0.004)  # the heel of the hand


def left_grip(m, g, J):
    """v0.1.7 (fp): the left hand round an upright front grip (the launcher's tube): right_hand mirrored across the grip (palm on its left side and back, the four fingers
    round its front to its right side, the thumb over its back to the right), no finger on a trigger. g: dict(top, bottom, hw, hd)."""
    T, B = np.array(g["top"], float), np.array(g["bottom"], float); a = _u(B - T); x = np.array([1.0, 0, 0]); f = _u(np.cross(a, x)); f = f if f[1] > 0 else -f
    hw, hd, L = g["hw"], g["hd"], np.linalg.norm(B - T)
    def on(s, th, off):  # as right_hand's, mirrored: th 0 left, 90 front, 180 right, 270 back
        c = T + a * L * s; d = -x * np.cos(np.radians(th)) * hw + f * np.sin(np.radians(th)) * hd; return c + d + _u(d) * off
    hand = (J("LeftHand"), 0), (1.0, 0.0); back = lambda c: (c - T) - a * np.dot(c - T, a)  # noqa: E731
    th = np.linspace(-88, 12, 7); s = np.linspace(0.06, 0.88, 6)
    m.slab(np.array([[on(si, t, 0.0115) for t in th] for si in s]), np.array([[on(si, t, 0.0015) for t in th] for si in s]), hand, "hand", tile=TILES["palm"])
    for which, si, r in (("index", 0.08, 0.0090), ("middle", 0.32, 0.0094), ("ring", 0.55, 0.0089), ("little", 0.77, 0.0079)):
        _finger(m, [on(si, 8, 0.0095), on(si, 72, 0.0092), on(si + 0.02, 128, 0.0090), on(si + 0.03, 168, 0.0085)], r, r * 0.84, J, "Left", which, back)
    _finger(m, [on(-0.02, -70, 0.013), on(-0.06, -128, 0.011), on(-0.02, -175, 0.0105), on(0.08, 150, 0.0095)], 0.0118, 0.0095, J, "Left", "thumb", back)
    return on(0.62, -62, 0.004)  # the heel of the hand: the wrist runs into it


def sleeve(m, elbow, wrist, side, J, sleeve_from=0.06):
    """The padded sleeve from just past his elbow to a cuff short of the wrist, and the bare wrist into the palm's heel."""
    ax = wrist - elbow; L = np.linalg.norm(ax); ax = ax / L; fa, tw, hd = J(side + "ForeArm"), J(side + "ForeArmTwist"), J(side + "Hand")
    ts = [sleeve_from / L, 0.3, 0.5, 0.64, 0.74, 0.79, 0.80]; rs = [0.050, 0.049, 0.047, 0.044, 0.046, 0.047, 0.036]
    # v0.1.8 (fp, round 15 r6_reload: reaching for the cell, his forearm stood up the middle of the view as a plain grey pipe): quilted as his jacket is, in padded bands,
    # each swelling between two stitched seams where the cloth is drawn in, so its outline and its light break up along it as cloth does. The cuff keeps its own rings.
    bands, t0, t1 = 3, ts[0], 0.70; q_ts, q_rs = [], []
    for b in range(bands):
        a0, a1 = t0 + (t1 - t0) * b / bands, t0 + (t1 - t0) * (b + 1) / bands
        for share, swell in ((0.0, 0.93), (0.3, 1.04), (0.7, 1.04)):
            if b == 0 and share == 0.0: continue  # the cut end stays as it was
            t = a0 + (a1 - a0) * share; q_ts.append(t); q_rs.append(float(np.interp(t, ts[:4], rs[:4])) * swell)
    ts, rs = [ts[0]] + q_ts + [t1, 0.74, 0.79, 0.80], [rs[0]] + q_rs + [float(np.interp(t1, ts[:4], rs[:4])) * 0.93, 0.046, 0.047, 0.036]
    path = [elbow + ax * L * t for t in ts]; wob = [1 + 0.05 * np.sin(t * 21) for t in ts]
    jw = lambda i: ((fa, 0), (1.0, 0.0)) if ts[i] < 0.3 else ((fa, tw), (0.5, 0.5)) if ts[i] < 0.5 else ((tw, 0), (1.0, 0.0)) if ts[i] < 0.8 else ((tw, hd), (0.7, 0.3))  # noqa: E731
    m.sweep(path, [r * w for r, w in zip(rs, wob)], jw, "sleeve", k=16, flat=0.9, cap1=False)
    m.sweep([elbow + ax * L * 0.74, elbow + ax * L * 0.90, wrist], [0.029, 0.026, 0.022], lambda i: ((tw, hd), (0.5, 0.5)) if i == 0 else ((hd, 0), (1.0, 0.0)), "hand", k=12, flat=0.72,
            tile=TILES["wrist"], back_of=lambda c: np.array([0, 0, 1.0]))


def surface_samples(p, tris, n=6000, seed=5):
    """Points spread over triangles by their area, each with its normal and the area it stands for."""
    p = np.asarray(p, float); t = np.asarray(tris, np.int64); a, b, c = p[t[:, 0]], p[t[:, 1]], p[t[:, 2]]; cr = np.cross(b - a, c - a); area = np.linalg.norm(cr, axis=1) / 2
    ok = area > 1e-10; a, b, c, cr, area = a[ok], b[ok], c[ok], cr[ok], area[ok]; rng = np.random.default_rng(seed); pick = rng.choice(len(area), n, p=area / area.sum())
    r1, r2 = rng.random(n), rng.random(n); s1 = np.sqrt(r1); q = a[pick] * (1 - s1)[:, None] + b[pick] * (s1 * (1 - r2))[:, None] + c[pick] * (s1 * r2)[:, None]
    return q, cr[pick] / (2 * area[pick])[:, None], np.full(n, area.sum() / n)


def contact_shade(points, normals, samples, reach=0.04):
    """v0.1.5 (fp): how open each point is to the sky, 0..1, from the surfaces near it (the weapon, the other fingers, the palm): the held view traces no light (its lens is not the
    world's), so without this a finger in the crease of the grip was lit like the back of the hand. Each nearby piece of surface in front of the point shuts off about the share of
    the sky it covers (a disc's solid angle over the half sphere's)."""
    q, qn, qa = samples; out = np.ones(len(points))
    for i, (x, nx) in enumerate(zip(points, normals)):
        d = q - x; dist = np.linalg.norm(d, axis=1); near = (dist < reach) & (dist > 0.003)
        if not near.any(): continue
        dd = d[near] / dist[near, None]; facing = np.clip(dd @ nx, 0, 1) * np.clip(-(qn[near] * dd).sum(1), 0.15, 1)
        shut = (facing * qa[near] / (np.pi * dist[near] ** 2 + qa[near])).sum() * 0.6; out[i] = max(0.4, 1 - shut)
    return out


def build(names, ibm, G, rifle, grip_key, shift=(0, 0, 0), weapon=None):
    """Both hands on the weapon and both sleeves, in his bind space: (points, joints (N,2), weights (N,2), triangles, kinds). G: each joint's model-space matrix in the aim
    clip's first frame; rifle: the Rifle joint; shift: where the weapon sits off its joint (the launcher's lifted tube); weapon: its points and triangles on the joint (the
    weapon's own frame), for the hands' contact shading."""
    J = lambda n: names.index(n); g = dict(GRIPS[grip_key]); m = Mesh()  # noqa: E731
    sh = np.asarray(shift, float); g.update(top=tuple(np.add(g["top"], sh)), bottom=tuple(np.add(g["bottom"], sh)), trigger=tuple(np.add(g["trigger"], sh)))
    y0, y1, zc, hw, hh = g["fore"]; g["fore"] = (y0 + sh[1], y1 + sh[1], zc + sh[2], hw, hh); g["fore_x"] = sh[0]  # round 12: the shift's sideways part too (the tube's lift is 6.7 cm across)
    R = G[rifle]; Ri = np.linalg.inv(R); local = lambda n: (Ri @ G[J(n)][:, 3])[:3]  # noqa: E731
    wr = right_hand(m, g, J); sleeve(m, local("RightForeArm"), wr, "Right", J)
    if "front" in g:  # v0.1.7 (fp): a front grip (the launcher's tube), shifted as the weapon is
        fr = dict(g["front"]); fr.update(top=tuple(np.add(fr["top"], sh)), bottom=tuple(np.add(fr["bottom"], sh))); wl = left_grip(m, fr, J)
    else: wl = left_hand(m, g, J)
    sleeve(m, local("LeftForeArm"), wl, "Left", J)
    nrm = m.orient(); p = np.array(m.p, float); posed = (R @ np.c_[p, np.ones(len(p))].T).T[:, :3]; posed_n = (R[:3, :3] @ nrm.T).T
    hs = surface_samples(p, m.tri, 5000, 3); ws = surface_samples(*weapon, 7000, 4) if weapon is not None else (np.zeros((0, 3)), np.zeros((0, 3)), np.zeros(0))
    shade = contact_shade(p, nrm, (np.vstack([hs[0], ws[0]]), np.vstack([hs[1], ws[1]]), np.concatenate([hs[2], ws[2]])))
    # Back into the bind pose through each point's own joints (exact in the reference frame, whatever the blend).
    js = np.array([jw[0] for jw in m.j], np.int64); ws = np.array([jw[1] for jw in m.j], float); bind = np.zeros_like(posed); bn = np.zeros_like(posed)
    S = {k: G[k] @ ibm[k] for k in set(js.reshape(-1).tolist())}
    for i in range(len(posed)):
        M = S[js[i, 0]] * ws[i, 0] + (S[js[i, 1]] * ws[i, 1] if ws[i, 1] > 0 else 0); Mi = np.linalg.inv(M); bind[i] = (Mi @ np.append(posed[i], 1))[:3]; bn[i] = _u(Mi[:3, :3] @ posed_n[i])
    tex = np.array([t if t is not None else (-1, 0.0, 0.0) for t in m.tex], np.float32)
    return bind.astype(np.float32), bn.astype(np.float32), js, ws.astype(np.float32), np.array(m.tri, np.int64), np.array(m.kind), tex, shade.astype(np.float32)


def aim_pose(m, clip_path):
    """Each joint's model-space matrix in a clip's first frame, decoded as the game does (rotations from the clip, the root's place from it, the rest from the skeleton)."""
    import struct
    js = m["js"]; skin = js["skins"][0]; nodes = js["nodes"]; jn = skin["joints"]; idx = {j: i for i, j in enumerate(jn)}; parent = [-1] * len(jn)
    for i, j in enumerate(jn):
        for c in nodes[j].get("children", []):
            if c in idx: parent[idx[c]] = i
    rest = [np.array(nodes[j].get("translation", [0, 0, 0]), float) for j in jn]
    data = open(clip_path, "rb").read(); _, n_j, n_f, fps, flags = struct.unpack_from("<IIIfI", data, 4); at = 24; cn = []
    for _ in range(n_j):
        k = data[at]; at += 1; cn.append(data[at:at + k].decode()); at += k + 4
    arr = np.frombuffer(data, dtype="<f4", offset=at).reshape(n_f, 3 + 4 * n_j); root, q = arr[0, :3], arr[0, 3:].reshape(n_j, 4)
    def mat(qq):
        x, y, z, w = qq / np.linalg.norm(qq); return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    G = {}
    for k, name in enumerate(m["names"]):
        M = np.eye(4); M[:3, :3] = mat(q[cn.index(name)]) if name in cn else np.eye(3); M[:3, 3] = root if parent[k] < 0 else rest[k]
        G[k] = M if parent[k] < 0 else G[parent[k]] @ M
    return G
