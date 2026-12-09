"""v0.1.5 (v015-fp): the first-person forearms and hands, made for the eye (plain Python + numpy; build_fp.py calls it).

The crowd's man has mitten hands and a coarse sleeve, fine at forty metres and poor a hand's length from the eye. In first person his forearms and hands are
these instead: a padded sleeve with a turned-back cuff, a bare wrist, a palm, a thumb and four fingers, each finger in segments that bend at his own finger
joints (Index1/2, Middle1/2, Thumb1/2 on the shipped skeleton; the ring and little fingers follow the middle one), so his own clips close them round the grip
and the fore-end. Built in his bind pose, in his model space, from where his own joints are. They wear his own textures: each new point takes the texture
place of the nearest point of his own sleeve or hand (the jacket's cloth and the army's paint on the sleeve, his skin on the hand).
"""
import numpy as np

SIDES = ("Left", "Right")


def _unit(v):
    n = np.linalg.norm(v); return v / n if n > 1e-9 else v


class Mesh:
    """Points with their joints and weights (up to two joints each) and triangles."""
    def __init__(self):
        self.p, self.n, self.j, self.w, self.tri, self.kind = [], [], [], [], [], []
        self.tex = []  # v0.1.5 (fp): each point's place on the hands' own skin sheet (fp_skin.py): (tile, round, along), or None

    def ring(self, centre, axis, side, up, rx, ry, joints, weights, kind, k=12, tex=None):
        """A ring of k points round `axis` (an ellipse rx along `side`, ry along `up`); returns the first index. tex: (tile, along, the back's direction) on the skin sheet."""
        first = len(self.p); ax = np.cross(side, up)
        for i in range(k):
            a = 2 * np.pi * i / k; d = side * np.cos(a) * rx + up * np.sin(a) * ry
            self.p.append(centre + d); self.n.append(_unit(side * np.cos(a) / max(rx, 1e-6) + up * np.sin(a) / max(ry, 1e-6)))
            self.j.append(joints); self.w.append(weights); self.kind.append(kind); self.tex.append(None if tex is None else (tex[0], round_of(centre + d, centre, ax, tex[2]), tex[1]))
        return first

    def tube(self, rings, k=12):
        for r0, r1 in zip(rings, rings[1:]):
            for i in range(k):
                a, b = r0 + i, r0 + (i + 1) % k; c, d = r1 + i, r1 + (i + 1) % k
                self.tri += [[a, c, b], [b, c, d]]

    def cap(self, ring, tip, normal, joints, weights, kind, k=12, inward=False, tex=None):
        c = len(self.p); self.p.append(tip); self.n.append(_unit(normal)); self.j.append(joints); self.w.append(weights); self.kind.append(kind); self.tex.append(tex)
        for i in range(k):
            a, b = ring + i, ring + (i + 1) % k
            self.tri.append([a, b, c] if not inward else [b, a, c])


def _frame(axis, lateral):
    """Two directions square to `axis`: across (from `lateral`) and up (their cross)."""
    axis = _unit(axis); side = _unit(lateral - axis * np.dot(lateral, axis)); return side, _unit(np.cross(axis, side))


def _finger(m, start, d1, len1, d2, len2, r0, r1, side_hint, j1, j2, k=10, tile=None, back=None):
    """A finger from its knuckle: a segment of len1 along d1 bending at the next joint into a segment of len2 along d2, a rounded tip. j1, j2: its two joints.
    tile, back: its place on the skin sheet and where its back (the nail) faces; the bend sits a third of the way along (fp_skin.py's creases)."""
    s1, u1 = _frame(d1, side_hint); mid = start + d1 * len1; s2, u2 = _frame(d2, side_hint); tip = mid + d2 * len2
    rings = []
    for t, (c, s, u, r, jw) in enumerate([(start - d1 * 0.004, s1, u1, r0 * 1.08, ((j1, 0), (1.0, 0.0))), (start + d1 * len1 * 0.5, s1, u1, r0 * 0.97, ((j1, 0), (1.0, 0.0))),
                                          (mid, _unit(s1 + s2), _unit(u1 + u2), (r0 + r1) / 2 * 1.06, ((j1, j2), (0.5, 0.5))), (mid + d2 * len2 * 0.55, s2, u2, r1, ((j2, 0), (1.0, 0.0))),
                                          (tip - d2 * r1 * 0.55, s2, u2, r1 * 0.92, ((j2, 0), (1.0, 0.0)))]):
        rings.append(m.ring(c, None, s, u, r, r * 0.86, jw[0], jw[1], "hand", k, None if tile is None else (tile, (0.0, 1 / 6, 1 / 3, 1 / 3 + 0.55 * 2 / 3, 0.93)[t], back)))
    m.tube(rings, k); m.cap(rings[-1], tip, d2, (j2, 0), (1.0, 0.0), "hand", k, tex=None if tile is None else (tile, 0.5, 1.0))
    m.cap(rings[0], start - d1 * 0.010, -d1, (j1, 0), (1.0, 0.0), "hand", k, inward=True, tex=None if tile is None else (tile, 0.5, 0.0))  # closed inside the palm


def build(names, ibm, side, sleeve_from=0.08):
    """His forearm and hand on side "Left" or "Right", in bind (model) space: (points, normals, joints (N,2), weights (N,2), triangles, kinds)."""
    at = lambda n: np.linalg.inv(ibm[names.index(side + n)])[:3, 3]; J = lambda n: names.index(side + n)
    elbow, twist, wrist = at("ForeArm"), at("ForeArmTwist"), at("Hand")
    i1, i2, m1, m2, t1, t2 = at("HandIndex1"), at("HandIndex2"), at("HandMiddle1"), at("HandMiddle2"), at("HandThumb1"), at("HandThumb2")
    fwd = _unit(np.linalg.inv(ibm[J("Hand")])[:3, 1])                # the hand's own length (the joint's Y, down the fingers)
    lateral = _unit((i1 - m1) - fwd * np.dot(i1 - m1, fwd))          # from the little finger's side to the index's
    palm = _unit(np.cross(fwd, lateral)); palm = palm if np.dot(palm, t1 - wrist) > 0 else -palm  # the palm faces the thumb's side
    m = Mesh()
    # The sleeve: padded, a little wider at the elbow, its cuff turned back over the wrist; cut sleeve_from metres past the elbow (the eye never sees the upper arm).
    arm = _unit(wrist - elbow); s, u = _frame(arm, lateral); L = np.linalg.norm(wrist - elbow); rings = []
    for t, r, jw in [(sleeve_from / L, 0.052, ((J("ForeArm"), 0), (1.0, 0.0))), (0.35, 0.050, ((J("ForeArm"), J("ForeArmTwist")), (0.6, 0.4))), (0.55, 0.048, ((J("ForeArmTwist"), 0), (1.0, 0.0))),
                     (0.78, 0.045, ((J("ForeArmTwist"), 0), (1.0, 0.0))), (0.86, 0.049, ((J("ForeArmTwist"), J("Hand")), (0.8, 0.2))), (0.93, 0.050, ((J("ForeArmTwist"), J("Hand")), (0.6, 0.4))),
                     (0.94, 0.040, ((J("ForeArmTwist"), J("Hand")), (0.6, 0.4)))]:
        c = elbow + arm * L * t; wob = 1 + 0.04 * np.sin(t * 23)        # the cloth's padding is not a perfect tube
        rings.append(m.ring(c, None, s, u, r * wob, r * 0.9 * wob, jw[0], jw[1], "sleeve", 14))
    m.tube(rings, 14); m.cap(rings[0], elbow + arm * (sleeve_from - 0.01), -arm, (J("ForeArm"), 0), (1.0, 0.0), "sleeve", 14, inward=True)
    # Inside the cuff, the cuff's lining: the wrist, bare, from inside the sleeve to the heel of the hand.
    ws, wu = _frame(fwd, lateral); wr = [m.ring(wrist - fwd * 0.045, None, ws, wu, 0.031, 0.024, (J("ForeArmTwist"), J("Hand")), (0.5, 0.5), "hand", 12, (1, 0.0, -palm)),
                                          m.ring(wrist - fwd * 0.005, None, ws, wu, 0.030, 0.022, (J("Hand"), 0), (1.0, 0.0), "hand", 12, (1, 0.06, -palm))]
    # The palm: from the wrist to the knuckles, broad and flat, a heel under the thumb.
    knuckles = (i1 + m1) / 2 - lateral * 0.011 + fwd * 0.004
    for t, wid, th in [(0.2, 0.060, 0.030), (0.55, 0.080, 0.030), (0.85, 0.087, 0.026), (1.0, 0.086, 0.022)]:
        c = wrist + (knuckles - wrist) * t + palm * (0.002 if t < 0.9 else 0.0)
        wr.append(m.ring(c, None, ws, wu, wid / 2, th / 2, (J("Hand"), 0), (1.0, 0.0), "hand", 12, (1, 0.1 + 0.85 * t, -palm)))
    m.tube(wr, 12); m.cap(wr[-1], knuckles + fwd * 0.006, fwd, (J("Hand"), 0), (1.0, 0.0), "hand", 12, tex=(1, 0.5, 1.0)); m.cap(wr[0], wrist - fwd * 0.05, -fwd, (J("ForeArmTwist"), 0), (1.0, 0.0), "hand", 12, inward=True, tex=(1, 0.5, 0.0))
    # The fingers: the index and middle on their own joints; the ring and little fingers beside the middle, bending with it.
    di1, di2 = _unit(i2 - i1), fwd; dm1, dm2 = _unit(m2 - m1), fwd
    li, lm = np.linalg.norm(i2 - i1), np.linalg.norm(m2 - m1)
    _finger(m, i1, di1, li, di2, 0.040, 0.0090, 0.0078, lateral, J("HandIndex1"), J("HandIndex2"), tile=3, back=-palm)
    _finger(m, m1, dm1, lm, dm2, 0.043, 0.0094, 0.0080, lateral, J("HandMiddle1"), J("HandMiddle2"), tile=4, back=-palm)
    _finger(m, m1 - lateral * 0.0195 - fwd * 0.002, dm1, lm * 0.95, dm2, 0.040, 0.0088, 0.0076, lateral, J("HandMiddle1"), J("HandMiddle2"), tile=5, back=-palm)
    _finger(m, m1 - lateral * 0.037 - fwd * 0.010, dm1, lm * 0.80, dm2, 0.032, 0.0078, 0.0068, lateral, J("HandMiddle1"), J("HandMiddle2"), tile=6, back=-palm)
    # The thumb: from its root in the heel of the hand, on its own two joints. Its nail faces out past the index finger, away from the palm.
    dt1 = _unit(t2 - t1); _finger(m, t1 - dt1 * 0.012, dt1, np.linalg.norm(t2 - t1) + 0.012, dt1, 0.034, 0.0115, 0.0092, palm, J("HandThumb1"), J("HandThumb2"), tile=2, back=_unit(lateral * 0.85 - palm * 0.5))
    tex = np.array([t if t is not None else (-1, 0.0, 0.0) for t in m.tex], np.float32)
    return (np.array(m.p, np.float32), np.array(m.n, np.float32), np.array(m.j, np.int64), np.array(m.w, np.float32), np.array(m.tri, np.int64), np.array(m.kind), tex)


def round_of(q, centre, axis, back):
    """Where a point is round a limb, 0..1: the back (back: a direction) at 0.5, the seam on the far side (the palm's, out of the eye's way)."""
    axis = _unit(axis); d = np.asarray(q, float) - centre; d = d - axis * np.dot(d, axis); b = np.asarray(back, float) - axis * np.dot(back, axis)
    return float(0.5 + np.arctan2(np.dot(np.cross(b, d), axis), np.dot(b, d)) / (2 * np.pi))


def texture_places(points, kinds, src_pos, src_uv, src_tris, src_kind_of_tri):
    """For each new point the texture place of the nearest point on his own model's triangles of the same kind ("sleeve" or "hand"), by the triangle's own blend."""
    out = np.zeros((len(points), 2), np.float32)
    for kind in ("sleeve", "hand"):
        tri = src_tris[src_kind_of_tri == kind]; sel = np.where(kinds == kind)[0]
        if len(tri) == 0 or len(sel) == 0: continue
        a, b, c = src_pos[tri[:, 0]], src_pos[tri[:, 1]], src_pos[tri[:, 2]]
        for i in sel:
            p = points[i]; best, bi, bb = 1e9, 0, (1 / 3, 1 / 3, 1 / 3)
            # nearest point on each triangle (projected, then clamped to it by the barycentres)
            ab, ac, ap = b - a, c - a, p - a; d00, d01, d11 = (ab * ab).sum(1), (ab * ac).sum(1), (ac * ac).sum(1); d20, d21 = (ap * ab).sum(1), (ap * ac).sum(1)
            den = np.where(np.abs(d00 * d11 - d01 * d01) < 1e-14, 1e-14, d00 * d11 - d01 * d01); v = (d11 * d20 - d01 * d21) / den; w = (d00 * d21 - d01 * d20) / den
            v, w = np.clip(v, 0, 1), np.clip(w, 0, 1); over = v + w > 1; v[over], w[over] = v[over] / (v + w)[over], w[over] / (v + w)[over]
            q = a + ab * v[:, None] + ac * w[:, None]; d = ((q - p) ** 2).sum(1); k = int(np.argmin(d))
            u0 = 1 - v[k] - w[k]; out[i] = src_uv[tri[k, 0]] * u0 + src_uv[tri[k, 1]] * v[k] + src_uv[tri[k, 2]] * w[k]
    return out


def island_rect(uv, tris, grid=256):
    """The biggest square-sided patch of texture that lies wholly inside one of these triangles' texture islands (u0, v0, u1, v1): new points are laid
    out inside it, so no new triangle spans two islands (which drew streaks of the whole sheet across the hand)."""
    mask = np.zeros((grid, grid), bool)
    for t in tris:
        a, b, c = uv[t[0]] * grid, uv[t[1]] * grid, uv[t[2]] * grid; lo = np.floor(np.minimum(np.minimum(a, b), c)).astype(int); hi = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int)
        lo, hi = np.clip(lo, 0, grid - 1), np.clip(hi, 0, grid - 1)
        ys, xs = np.mgrid[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1]; q = np.stack([xs + 0.5, ys + 0.5], -1).reshape(-1, 2)
        v0, v1, v2 = c - a, b - a, q - a; d00, d01, d11 = v0 @ v0, v0 @ v1, v1 @ v1; den = d00 * d11 - d01 * d01
        if abs(den) < 1e-12: continue
        d20, d21 = v2 @ v0, v2 @ v1; u = (d11 * d20 - d01 * d21) / den; v = (d00 * d21 - d01 * d20) / den; inside = (u >= -0.02) & (v >= -0.02) & (u + v <= 1.02)
        mask[ys.reshape(-1)[inside], xs.reshape(-1)[inside]] = True
    best, rect, h = 0, (0, 0, 1, 1), np.zeros(grid, int)  # the largest rectangle under a histogram, row by row
    for y in range(grid):
        h = np.where(mask[y], h + 1, 0); stack = []
        for x in range(grid + 1):
            cur = h[x] if x < grid else 0; start = x
            while stack and stack[-1][1] >= cur:
                sx, sh = stack.pop(); area = sh * (x - sx) * min(sh, x - sx)  # favour squarish
                if area > best: best, rect = area, (sx, y - sh + 1, x, y + 1)
                start = sx
            stack.append((start, cur))
    x0, y0, x1, y1 = rect; pad = 1; return ((x0 + pad) / grid, (y0 + pad) / grid, (x1 - pad) / grid, (y1 - pad) / grid)


ARM_JOINTS = tuple(f"{s}{b}" for s in SIDES for b in ("ForeArm", "ForeArmTwist", "Hand", "HandThumb1", "HandThumb2", "HandIndex1", "HandIndex2", "HandMiddle1", "HandMiddle2"))


def _tangents(pos, nor, uv, tris):
    """Per-point tangents from the texture places (summed over the triangles, made square to the normal), w the handedness: his normal map reads right on them."""
    t = np.zeros_like(pos, dtype=np.float64); b = np.zeros_like(pos, dtype=np.float64)
    p0, p1, p2 = pos[tris[:, 0]], pos[tris[:, 1]], pos[tris[:, 2]]; u0, u1, u2 = uv[tris[:, 0]], uv[tris[:, 1]], uv[tris[:, 2]]
    e1, e2, d1, d2 = p1 - p0, p2 - p0, u1 - u0, u2 - u0; r = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; r = np.where(np.abs(r) < 1e-12, 1e-12, r)
    ft = (e1 * d2[:, 1:2] - e2 * d1[:, 1:2]) / r[:, None]; fb = (e2 * d1[:, 0:1] - e1 * d2[:, 0:1]) / r[:, None]
    for k in range(3): np.add.at(t, tris[:, k], ft); np.add.at(b, tris[:, k], fb)
    t = t - nor * (t * nor).sum(1, keepdims=True); bad = np.linalg.norm(t, axis=1) < 1e-9
    t[bad] = np.cross(nor[bad], [0, 1, 0]); t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9)
    w = np.where((np.cross(nor, t) * b).sum(1) < 0, -1.0, 1.0); return np.c_[t, w].astype(np.float32)


def arms(src_attr, src_tris, names, ibm, held=None, sheet=True):
    """Both forearms and hands as one set of glTF attributes in his bind space, wearing his own texture places: (attributes, triangles). held: hands already made
    round a weapon (fp_grip.build: points, normals, joints, weights, triangles, kinds); else hands on his own joints, as his clip holds them."""
    if held is None:
        P, N, Jn, W, T, K, X = [], [], [], [], [], [], []; base = 0
        for side in SIDES:
            p, n, j, w, t, k, x = build(names, ibm, side); P.append(p); N.append(n); Jn.append(j); W.append(w); T.append(t + base); K.append(k); X.append(x); base += len(p)
        p, n, j, w, t, k, tex = np.concatenate(P), np.concatenate(N), np.concatenate(Jn), np.concatenate(W), np.concatenate(T), np.concatenate(K), np.concatenate(X)
        # Every triangle faces out, as its points' normals do.
        fn = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]); flip = (fn * (n[t[:, 0]] + n[t[:, 1]] + n[t[:, 2]])).sum(1) < 0; t[flip] = t[flip][:, [0, 2, 1]]
        shade = np.ones(len(p))
    else:
        p, n, j, w, t, k, tex, shade = held
    left = np.isin(j[:, 0], [names.index("Left" + b) for b in ("ForeArm", "ForeArmTwist", "Hand", "HandThumb1", "HandThumb2", "HandIndex1", "HandIndex2", "HandMiddle1", "HandMiddle2")])
    # His own model: which of its triangles are sleeve and which hand, by the joint most of their points hang on.
    sp, suv, sj, sw = src_attr["POSITION"], src_attr["TEXCOORD_0"], src_attr["JOINTS_0"], src_attr["WEIGHTS_0"]; main = sj[np.arange(len(sj)), np.argmax(sw, 1)]
    hand_j = [names.index(s + b) for s in SIDES for b in ("Hand", "HandThumb1", "HandThumb2", "HandIndex1", "HandIndex2", "HandMiddle1", "HandMiddle2")]
    sleeve_j = [names.index(s + b) for s in SIDES for b in ("ForeArm", "ForeArmTwist")]
    caps = (suv[src_tris][:, :, 0] < -0.5).any(1); tri_main = main[src_tris[:, 0]]
    kind_of = np.where(np.isin(tri_main, hand_j), "hand", np.where(np.isin(tri_main, sleeve_j), "sleeve", "")); kind_of[caps] = ""
    # Texture places: the sleeve wrapped round (across) and along its length inside the jacket's biggest patch; the hand laid flat inside the skin's.
    uv = np.zeros((len(p), 2), np.float32); arm_axis = {}
    for side in SIDES:
        e, w_ = np.linalg.inv(ibm[names.index(side + "ForeArm")])[:3, 3], np.linalg.inv(ibm[names.index(side + "Hand")])[:3, 3]; arm_axis[side] = (e, w_)
    for kind in ("sleeve", "hand"):
        u0, v0, u1, v1 = island_rect(suv, src_tris[kind_of == kind]); sel = np.where(k == kind)[0]
        for i in sel:
            e, w_ = arm_axis[SIDES[0] if left[i] else SIDES[1]]; ax = w_ - e; L = np.linalg.norm(ax); ax = ax / L; q = p[i] - e; along = np.clip(np.dot(q, ax) / (L * 1.25), 0, 1)
            r = q - ax * np.dot(q, ax); ref = np.cross(ax, [0, 1, 0]); ref = ref / (np.linalg.norm(ref) or 1); ang = (np.arctan2(np.dot(np.cross(ref, r), ax), np.dot(ref, r)) / (2 * np.pi)) % 1
            uv[i] = (u0 + (u1 - u0) * ang, v0 + (v1 - v0) * along)
    uv = uv.astype(np.float32)
    # v0.1.5 (fp): the bare hands wear their own skin sheet (fp_skin.py: knuckles, creases, nails, the back of the hand and the palm told apart), not a corner of his
    # body's sheet stretched over them (one flat tone). Each hand point's (tile, round, along) is placed on it; a triangle across the seam (round 1 -> 0, on the
    # palm's side) has its points past the seam held at the tile's edge.
    skin = (tex[:, 0] >= 0) & sheet
    if skin.any():
        uv[skin] = sheet_place(tex[skin])
        hand_tris = skin[t].all(1); rr = tex[:, 1]
        for ti in np.where(hand_tris)[0]:
            r = rr[t[ti]]
            if r.max() - r.min() > 0.5:  # across the seam: points near 0 are given a copy at 1
                for c in range(3):
                    v = t[ti, c]
                    if r[c] < 0.5:
                        p = np.vstack([p, p[v]]); n = np.vstack([n, n[v]]); j = np.vstack([j, j[v]]); w = np.vstack([w, w[v]]); k = np.append(k, k[v]); left = np.append(left, left[v]); shade = np.append(shade, shade[v])
                        tex = np.vstack([tex, [tex[v, 0], 1.0, tex[v, 2]]]); uv = np.vstack([uv, sheet_place(tex[-1:])]).astype(np.float32); skin = np.append(skin, True); rr = tex[:, 1]; t[ti, c] = len(p) - 1
    col = np.zeros((len(p), 4)); scol = src_attr.get("COLOR_0")
    for kind in ("sleeve", "hand"):
        pts = np.unique(src_tris[kind_of == kind]); sel = np.where(k == kind)[0]
        if scol is None or len(pts) == 0: continue
        d = ((p[sel][:, None, :] - sp[pts][None, :, :]) ** 2).sum(2); col[sel] = scol[pts[np.argmin(d, 1)]]
    col[:, 2] *= shade  # v0.1.5 (fp): the contact shading (fp_grip.contact_shade) in the occlusion the crowd's shader reads (colour.b)
    joints = np.zeros((len(p), 4), np.uint8); joints[:, :2] = j; weights = np.zeros((len(p), 4), np.float32); weights[:, :2] = w
    attr = {"POSITION": p.astype(np.float32), "NORMAL": n.astype(np.float32), "TEXCOORD_0": uv, "TANGENT": _tangents(p.astype(np.float64), n.astype(np.float64), uv.astype(np.float64), t),
            "COLOR_0": col, "JOINTS_0": joints, "WEIGHTS_0": weights}
    on_skin = skin[t].all(1)
    return attr, t[~on_skin], t[on_skin]


SHEET = (4, 2)  # the skin sheet's tiles across and down (fp_skin.py paints the same layout)


def sheet_place(tex):
    """(tile, round, along) -> the place on the skin sheet (u right, v down)."""
    tile, r, a = tex[:, 0].astype(int), np.clip(tex[:, 1], 0, 1), np.clip(tex[:, 2], 0, 1)
    return np.c_[(tile % SHEET[0] + 0.03 + 0.94 * r) / SHEET[0], (tile // SHEET[0] + 0.03 + 0.94 * a) / SHEET[1]].astype(np.float32)
