"""Surfaces, noise, atlas, rig and .glb writing for the bugs. Plain Python 3 with numpy and scipy (no Blender).

A bug is a list of Comp: a surface f(u, v) -> points (u around or across, v along), sampled coarsely for the game mesh and
once per texel for the fine version, so the baked maps line up exactly. Blender axes: +X forward, +Y the bug's left, +Z up.
"""
import json, struct
import numpy as np
from scipy.interpolate import PchipInterpolator, CubicSpline
from scipy import ndimage as ndi

F = np.float32

# ---------------------------------------------------------------- small maths
def A(*v): return np.array(v, float)
def unit(v): return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)
def ss(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(a, b, t): return a + (b - a) * t
def bump(x, c, w): return np.exp(-((x - c) / w) ** 2)
def curve(knots, vals):
    """Monotone curve through (knot, value)."""
    return PchipInterpolator(np.array(knots, float), np.array(vals, float), extrapolate=True)
def even(vals): return curve(np.linspace(0, 1, len(vals)), vals)

# ---------------------------------------------------------------- noise (gradient noise, 3D, float32)
_rng = np.random.default_rng(11)
_P = np.tile(_rng.permutation(256), 3).astype(np.int32)
_G = unit(_rng.normal(size=(256, 3))).astype(F)
def noise(p, seed=0):
    """About -1..1, shape p[..., 3]."""
    p = np.asarray(p, F) + F(seed * 17.31)
    i = np.floor(p); f = p - i; i = i.astype(np.int32) & 255
    w = f * f * f * (f * (f * 6 - 15) + 10); out = 0
    for dx in (0, 1):
        a = _P[i[..., 0] + dx]
        for dy in (0, 1):
            b = _P[a + i[..., 1] + dy]
            for dz in (0, 1):
                g = _G[_P[b + i[..., 2] + dz]]
                d = g[..., 0] * (f[..., 0] - dx) + g[..., 1] * (f[..., 1] - dy) + g[..., 2] * (f[..., 2] - dz)
                wt = (w[..., 0] if dx else 1 - w[..., 0]) * (w[..., 1] if dy else 1 - w[..., 1]) * (w[..., 2] if dz else 1 - w[..., 2])
                out = out + d * wt
    return out * F(1.7)
def fbm(p, octaves=4, seed=0, gain=0.5):
    s = 0; a = 1.0; n = 0.0
    for o in range(octaves): s = s + a * noise(p * F(2.03 ** o), seed + o * 3); n += a; a *= gain
    return s / n
def ridged(p, octaves=3, seed=0):
    s = 0; a = 1.0; n = 0.0
    for o in range(octaves): s = s + a * (1 - np.abs(noise(p * F(2.1 ** o), seed + o * 5))); n += a; a *= 0.5
    return s / n
def cells(p, seed=0):
    """Distance to the nearest random point (Worley F1) and F2 - F1."""
    p = np.asarray(p, F); i = np.floor(p).astype(np.int32); f = p - i; f1 = np.full(p.shape[:-1], 9, F); f2 = f1.copy()
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            for dz in (-1, 0, 1):
                h = _P[_P[_P[(i[..., 0] + dx + seed) & 255] + ((i[..., 1] + dy) & 255)] + ((i[..., 2] + dz) & 255)]
                o = _G[h] * F(0.5) + F(0.5)
                d = np.sqrt((o[..., 0] + dx - f[..., 0]) ** 2 + (o[..., 1] + dy - f[..., 1]) ** 2 + (o[..., 2] + dz - f[..., 2]) ** 2)
                f2 = np.minimum(f2, np.maximum(f1, d)); f1 = np.minimum(f1, d)
    return f1, f2 - f1

# ---------------------------------------------------------------- surfaces
class Surf:
    """Callable (U, V) -> (P, attrs). size = (metres across, metres along) for the atlas."""
    closed = True
    def __init__(self, f, closed=True): self.f = f; self.closed = closed
    def __call__(self, U, V):
        P, a = self.f(np.asarray(U, float), np.asarray(V, float)); return P, a
    def size(self):
        u = np.linspace(0, 1, 33); v = np.linspace(0, 1, 33); P, _ = self(*np.meshgrid(u, v))
        w = np.linalg.norm(np.diff(P, axis=1), axis=-1).sum(1); h = np.linalg.norm(np.diff(P, axis=0), axis=-1).sum(0)
        return float(np.percentile(w, 70)), float(np.percentile(h, 60))

def loft(pts, rs, ru, up=(0, 0, 1), knots=None, sect=None, post=None, caps=(0.06, 0.06), power=2.0, keels=(), shape=None, tip=0.0):
    """A limb-like surface along a curve. rs/ru: side and up radii (lists spread evenly over the curve, or curves).
    keels: (angle in turns from the top, height share, width in turns). shape(U, V) multiplies the radius. power 2 = ellipse, 1 = diamond.
    u = 0 is the underside (the seam). attrs: t along, fu/fv metres round and along."""
    pts = np.array(pts, float); n = len(pts)
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]; L = d[-1]
    C = CubicSpline(d / L, pts, axis=0) if n > 2 else (lambda t: pts[0] + (pts[1] - pts[0]) * np.asarray(t)[..., None])
    dC = C.derivative() if n > 2 else (lambda t: np.broadcast_to(pts[1] - pts[0], np.shape(t) + (3,)))
    rs = rs if callable(rs) else even(rs); ru = ru if callable(ru) else even(ru); up = unit(A(*up))
    def f(U, V):
        T = unit(dC(V)); S = unit(np.cross(T, up)); N = np.cross(S, T)
        th = (U - 0.5) * 2 * np.pi; c, s = np.cos(th), np.sin(th)        # th = 0 on top, +-pi underneath
        k = (np.abs(c) ** power + np.abs(s) ** power) ** (-1 / power)
        e = np.ones_like(V)
        if caps[0]: x = np.clip(V / caps[0], 0, 1); e = e * np.sqrt(np.maximum(1 - (1 - x) ** 2, 0))
        if caps[1]: x = np.clip((1 - V) / caps[1], 0, 1); e = e * np.sqrt(np.maximum(1 - (1 - x) ** 2, 0))
        for ang, hgt, wid in keels:
            dd = (U - 0.5 - ang + 0.5) % 1 - 0.5; h = hgt(V) if callable(hgt) else hgt
            k = k * (1 + h * np.exp(-(dd / wid) ** 2))
        if shape: k = k * shape(U, V)
        P = C(V) + (S * (rs(V) * k * e * s)[..., None]) + (N * (ru(V) * k * e * c)[..., None])
        at = dict(t=V, u=U, fv=V * L, fu=(U - 0.5) * 2 * np.pi * np.maximum(rs(V), ru(V)))
        if post: P = post(P, U, V, at) if post.__code__.co_argcount == 4 else post(P)
        return P, at
    s = Surf(f); s.length = L; s.at = C; return s

def plate(axis, s0, s1, W, H, low=0.75, phi=1.9, thick=0.016, keel=0.10, keel_w=0.16, flare=0.05, dip=0.02, chev=0.05, lobe=0.03, corner=0.05,
          ridges=0.03, jag=0.012, seed=1, round_=0.9, side_flare=0.02, sag=None, side_wave=.018, bumps=None):
    """A curved overlapping shell with thickness. axis(s) -> point on the body's line (s from s0 at the front to s1 at the back).
    v: 0 front edge .. 0.62 the back rim .. 1 back to the front along the underside. u across.
    W, H: half width and height curves over a = 0..1. low: how far below the line the sides drop. chev/lobe/corner: the points of the back rim."""
    W = W if callable(W) else even(W); H = H if callable(H) else even(H); r = np.random.default_rng(seed); ph = r.uniform(0, 100, 4)
    LIP = 0.60; Ls = float(np.linalg.norm(axis(s1) - axis(s0)))
    def rim(b):
        ab = np.abs(b); j = np.interp(b, np.linspace(-1, 1, 41), ndi.gaussian_filter1d(r_j, 0.7))
        return chev * np.exp(-ab / 0.16) + lobe * np.exp(-((ab - 0.52) / 0.13) ** 2) + corner * np.exp(-((ab - 0.93) / 0.10) ** 2) + jag * j
    r_j = r.uniform(-1, 1, 41); r_j = np.where(np.abs(r_j) > 0.55, r_j * 1.6, r_j * 0.5)
    def top(a, b, off):
        """Outer surface at share a (front..back) and b (-1..1), pushed in by off."""
        s = s0 + (s1 - s0) * a; C = axis(s); e = 1e-3; T = unit(axis(s - e) - axis(s + e)); S = unit(np.cross(A(0, 0, 1), T)); N = np.cross(T, S)
        fi = b * phi * (.80 + .20 * ss(0, .85, a) + side_wave * np.sin(a * 9 + np.sign(b) * .8 + ph[0])); w, h = W(a), H(a); sn, cs = np.sin(fi), np.cos(fi)
        y = w * np.sign(sn) * np.abs(sn) ** round_; z = np.where(cs > 0, h * np.abs(cs) ** round_, -low * h * np.abs(cs) ** 1.1)
        rad = unit(S * (sn / np.maximum(w, 1e-4))[..., None] + N * (cs / np.maximum(h, 1e-4))[..., None])
        lift = keel * h * np.exp(-np.abs(b / keel_w) ** 1.35) * (0.35 + 0.65 * a) + ridges * h * np.exp(-((np.abs(b) - 0.48) / 0.07) ** 2) * ss(0.1, 0.9, a)
        lift = lift + flare * ss(0.62, 1.0, a) ** 1.5 * (1 - 0.35 * np.abs(b)) - dip * np.exp(-((a - 0.66) / 0.16) ** 2) + side_flare * ss(0.72, 1.0, np.abs(b)) ** 1.5 * ss(0.1, 0.5, a)
        if bumps: lift = lift + bumps(a, b)
        lift = lift - off
        back = rim(b) * ss(0.35, 1.0, a) ** 1.6
        return C + S * y[..., None] + N * z[..., None] + rad * lift[..., None] - T * back[..., None]
    def f(U, V):
        b = U * 2 - 1; ab = np.abs(b); on = V <= LIP
        a = np.where(on, V / LIP, (1 - V) / (1 - LIP)); t = np.where(on, 0.0, 1.0)
        # thickness: rounded at the back lip, thin at the front, closing at the sides
        # the last tenth of each side of the lip rolls over
        q = np.clip((1 - a) / 0.07, 0, 1); roll = np.sqrt(np.maximum(1 - (1 - q) ** 2, 0)); side = np.sqrt(np.maximum(1 - ab ** 14, 0))
        fr = 0.25 + 0.75 * ss(0, 0.35, a); fr = fr * ss(-0.001, 0.02, a)
        th = thick * fr * (0.75 + 0.5 * ss(0.5, 1, a)) * side
        off = th * (0.5 - 0.5 * roll) + t * th * roll
        P = top(a, b, off)
        w = W(0.6); dr = np.minimum((1 - a) * Ls, (1 - ab) * phi * w * 1.2)
        return P, dict(t=a, u=U, rim=dr, fu=b * phi * w, fv=a * Ls, under=t, ab=ab, a=a)
    sf = Surf(f, closed=False); sf.lip = LIP; sf.top = top; return sf

def ball(c, r, axes=None):
    """A squashed ball. axes: 3x3 rows; r: three radii."""
    r = np.broadcast_to(np.array(r, float), 3); M = np.eye(3) if axes is None else np.array(axes, float); c = A(*c)
    def f(U, V):
        th = U * 2 * np.pi; ph = V * np.pi; q = np.stack([np.cos(ph), np.sin(ph) * np.cos(th), np.sin(ph) * np.sin(th)], -1) * r
        return c + q @ M, dict(t=V, u=U, fu=U * 6.28 * r[1], fv=V * 3.14 * r[0])
    return Surf(f)

def frame(x, up=(0, 0, 1)):
    x = unit(A(*x)); y = np.cross(A(*up), x); y = unit(y) if np.linalg.norm(y) > 1e-6 else A(0, 1, 0); return np.stack([x, y, np.cross(x, y)])

def thorn(base, dirn, length, r, bend=(0, 0, 0), flat=1.0, up=(0, 0, 1)):
    base, d = A(*base), unit(A(*dirn)); b = A(*bend)
    return loft([base - d * r * 0.6, base + d * length * 0.45 + b * length * 0.12, base + d * length + b * length * 0.45],
                curve([0, .12, .3, .6, 1], A(1.25, 1.0, .72, .42, .06) * r * flat), curve([0, .12, .3, .6, 1], A(1.25, 1.0, .72, .42, .06) * r), up=up, caps=(0.04, 0.03))

# ---------------------------------------------------------------- components
class Comp:
    """kind: paint. w: joint name or f(P) -> {joint: weight array}. lods: per level (rows v, columns u) or None = left out.
    share: name of the component whose atlas island this one uses (a copy or a mirror image). part: breakable part it belongs to."""
    def __init__(s, name, surf, kind, w, lods, part=None, share=None, dens=1.0, mir=False, body=True, gore=False, **a):
        s.name, s.surf, s.kind, s.w, s.lods, s.part, s.share, s.dens, s.mir, s.attr = name, surf, kind, w, lods, part, share, dens, mir, a
        s.body, s.gore = body, gore
    def mirrored(s, swap):
        f = s.surf; g = Surf(lambda U, V: (lambda r: (r[0] * A(1, -1, 1), r[1]))(f(U, V)), f.closed)
        w = swap(s.w) if isinstance(s.w, str) else (lambda P, w=s.w: {swap(k): x for k, x in w(P * A(1, -1, 1)).items()})
        return Comp(swap(s.name), g, s.kind, w, s.lods, swap(s.part) if s.part else None, s.share or s.name, s.dens, not s.mir, s.body, s.gore, **s.attr)

def swap_lr(n):
    for a, b in (("_l", "_r"), ("_r", "_l")):
        i = n.find(a)
        while i >= 0:
            j = i + 2
            if j == len(n) or n[j] in "_0123456789": return n[:i] + b + n[j:]
            i = n.find(a, i + 1)
    return n

def spread(spec, closed, lip=None):
    """Row or column positions from a count or an explicit list."""
    if not np.isscalar(spec): return np.array(spec, float)
    return np.linspace(0, 1, int(spec))

def grid_mesh(c, lod):
    """The game mesh of one component: verts, normals, tangents, uv (island 0..1), triangles; None if absent at this level."""
    sp = c.lods[lod] if lod < len(c.lods) else None
    if sp is None: return None
    v, u = spread(sp[0], True), spread(sp[1], True); U, V = np.meshgrid(u, v); P, _ = c.surf(U, V)
    nv, nu = P.shape[:2]; vid = np.arange(nv * nu).reshape(nv, nu); a, b, cc, d = vid[:-1, :-1], vid[:-1, 1:], vid[1:, 1:], vid[1:, :-1]
    X = P.reshape(-1, 3); tri = np.concatenate([np.stack([a, b, cc], -1).reshape(-1, 3), np.stack([a, cc, d], -1).reshape(-1, 3)])
    nrm = np.cross(X[tri[:, 1]] - X[tri[:, 0]], X[tri[:, 2]] - X[tri[:, 0]]); ok = np.linalg.norm(nrm, axis=1) > 1e-10; tri, nrm = tri[ok], nrm[ok]
    # which way is out: away from the middle for closed things; the surfaces are written so that this is the same test for all
    flip = outward(c) < 0
    if flip: tri = tri[:, ::-1]; nrm = -nrm
    key = np.round(X / 1e-6).astype(np.int64); _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel()
    N = np.zeros((inv.max() + 1, 3))
    for k in range(3):
        e1 = unit(X[tri[:, (k + 1) % 3]] - X[tri[:, k]]); e2 = unit(X[tri[:, (k + 2) % 3]] - X[tri[:, k]])
        ang = np.arccos(np.clip((e1 * e2).sum(1), -1, 1)); np.add.at(N, inv[tri[:, k]], unit(nrm) * ang[:, None])
    N = unit(N)[inv]
    # tangents: along +u in the image; bitangent points up the image (towards smaller v)
    G = np.gradient(P, u, axis=1) if nu > 1 else np.zeros_like(P); Gv = np.gradient(P, v, axis=0); T = G.copy()
    ln = np.linalg.norm(G, axis=-1); bad = ln < 1e-3 * ln.max()
    for i in range(nv):
        if bad[i].any():
            j = min(range(nv), key=lambda k: (bad[k].any(), abs(k - i))); T[i] = G[j]
    T = T.reshape(-1, 3); T = unit(T - N * (T * N).sum(1, keepdims=True)); B = -Gv.reshape(-1, 3)
    w = np.sign((np.cross(N, T) * B).sum(1)); w = np.where(np.median(w) < 0, -1.0, 1.0) * np.ones(len(N))
    used = np.zeros(len(X), bool); used[tri.ravel()] = True; m = np.cumsum(used) - 1
    return dict(P=X[used], N=N[used], T=np.c_[T, w][used], uv=np.stack([U, V], -1).reshape(-1, 2)[used], tri=m[tri], full=(P, N.reshape(P.shape), T.reshape(P.shape), w[0], u, v, flip))

def outward(c):
    """+1 if (du x dv) faces outwards: signed volume of a medium grid."""
    if hasattr(c, "_out"): return c._out
    U, V = np.meshgrid(np.linspace(0, 1, 25), np.linspace(0, 1, 33)); P, _ = c.surf(U, V); P = P - P.reshape(-1, 3).mean(0)
    a, b, cc, d = P[:-1, :-1], P[:-1, 1:], P[1:, 1:], P[1:, :-1]
    vol = (a * np.cross(b, cc)).sum() + (a * np.cross(cc, d)).sum(); c._out = 1 if vol > 0 else -1; return c._out

# ---------------------------------------------------------------- atlas
PAD = 4
def pack(comps, size):
    """{name: (x, y, w, h)} in texels: islands as large as fit, as whole rectangles (rows = v, columns = u)."""
    own = [c for c in comps if not c.share]; dims = {c.name: np.array(c.surf.size()) * c.dens for c in own}
    def attempt(k):
        rects = sorted(((max(8, int(d[0] * k)), max(8, int(d[1] * k)), n) for n, d in dims.items()), key=lambda r: (-max(r[0], r[1]), -r[0]))
        sky = [(0, 0, size)]; out = {}                                    # (x, y, width) skyline
        for w, h, n in rects:
            best = None
            for ww, hh, rot in ((w, h, False), (h, w, True)):
                W, H = ww + 2 * PAD, hh + 2 * PAD
                for i, (x, y, _) in enumerate(sky):
                    if x + W > size: continue
                    yy = 0; left = W; j = i
                    while left > 0 and j < len(sky): yy = max(yy, sky[j][1]); left -= sky[j][2]; j += 1
                    if yy + H <= size and (best is None or (yy + H, x) < best[0]): best = ((yy + H, x), x, yy, W, H, rot)
            if best is None: return None
            _, x, y, W, H, rot = best; out[n] = (x + PAD, y + PAD, W - 2 * PAD, H - 2 * PAD, rot); new = []
            for sx, sy, sw in sky:
                if sx + sw <= x or sx >= x + W: new.append((sx, sy, sw)); continue
                if sx < x: new.append((sx, sy, x - sx))
                if sx + sw > x + W: new.append((x + W, sy, sx + sw - x - W))
            new.append((x, y + H, W)); new.sort(); sky = new
        return out
    lo, hi = 10.0, 20000.0; best = None
    for _ in range(26):
        k = (lo * hi) ** 0.5; r = attempt(k)
        if r: best, lo = (r, k), k
        else: hi = k
    print(f"atlas {size}: {best[1]:.0f} px/m, {len(own)} islands, filled {sum(r[2] * r[3] for r in best[0].values()) / size ** 2:.2f}")
    return best[0]
def island_uv(uv, rect, size):
    """Island coordinates (0..1) to glTF UV. Samples sit on texel centres of the first and last texel."""
    x, y, w, h, rot = rect; u, v = uv[:, 0], uv[:, 1]
    if rot: return np.stack([(x + .5 + v * (w - 1)) / size, (y + .5 + u * (h - 1)) / size], 1)
    return np.stack([(x + .5 + u * (w - 1)) / size, (y + .5 + v * (h - 1)) / size], 1)

def island_grid(rect):
    x, y, w, h, rot = rect; nu, nv = (h, w) if rot else (w, h); return np.meshgrid(np.linspace(0, 1, nu), np.linspace(0, 1, nv))

def normals(P, out, closed):
    """Unit normals of a texel grid (rows v, columns u)."""
    if closed:
        Q = np.concatenate([P[:, -3:-1], P, P[:, 1:3]], 1); du = np.gradient(Q, axis=1)[:, 2:-2]
    else: du = np.gradient(P, axis=1)
    dv = np.gradient(P, axis=0); n = np.cross(du, dv) * out; l = np.linalg.norm(n, axis=-1); med = np.median(l)
    bad = l < 1e-4 * med
    n = unit(n)
    if bad.any():                                                        # poles: use the nearest good row
        good = np.where(~bad.any(1))[0]
        for i in np.where(bad.any(1))[0]: n[i] = n[good[np.argmin(abs(good - i))]]
    return n

def tangent_map(c, lod_mesh, hiN, rect):
    """The fine normals in the tangent frame the game interpolates over the LOD0 triangles."""
    P, N, T, w, u, v, flip = lod_mesh["full"]; U, V = island_grid(rect)
    j = np.clip(np.searchsorted(u, U, "right") - 1, 0, len(u) - 2); i = np.clip(np.searchsorted(v, V, "right") - 1, 0, len(v) - 2)
    fu = (U - u[j]) / (u[j + 1] - u[j]); fv = (V - v[i]) / (v[i + 1] - v[i]); upper = fu >= fv
    wa = np.where(upper, 1 - fu, 1 - fv); wb = np.where(upper, fu - fv, 0); wc = np.where(upper, fv, fu); wd = np.where(upper, 0, fv - fu)
    def I(X): return X[i, j] * wa[..., None] + X[i, j + 1] * wb[..., None] + X[i + 1, j + 1] * wc[..., None] + X[i + 1, j] * wd[..., None]
    n = unit(I(N)); t = I(T); t = unit(t - n * (t * n).sum(-1, keepdims=True)); b = np.cross(n, t) * w
    if rect[4]:                                                          # island lies on its side: image x runs along v, image y along u
        t, b = -b, -t
    r = np.stack([(hiN * t).sum(-1), (hiN * b).sum(-1), np.maximum((hiN * n).sum(-1), 0.08)], -1); return unit(r)

def place(atlas, img, rect):
    """Writes an island with a gutter of repeated edge texels."""
    x, y, w, h, rot = rect
    if rot: img = img.swapaxes(0, 1)
    pad = [(PAD, PAD), (PAD, PAD)] + [(0, 0)] * (img.ndim - 2); atlas[y - PAD:y + h + PAD, x - PAD:x + w + PAD] = np.pad(img, pad, "edge")

# ---------------------------------------------------------------- rig
class Rig:
    """Joints with identity rest rotation: name -> (parent, position)."""
    def __init__(s): s.names, s.parent, s.pos = [], [], []
    def add(s, name, parent, pos):
        s.names.append(name); s.parent.append(s.names.index(parent) if parent else -1); s.pos.append(A(*pos)); return name
    def add_lr(s, name, parent, pos):
        for n in (name, swap_lr(name)):
            q = A(*pos) if n == name else A(*pos) * A(1, -1, 1)
            s.add(n, parent if n == name else swap_lr(parent), q)
    def at(s, name): return s.pos[s.names.index(name)]
    def i(s, name): return s.names.index(name)

def weights(c, P, rig):
    n = len(P); J = np.zeros((n, 4), np.uint16); Wt = np.zeros((n, 4), F)
    if isinstance(c.w, str): J[:, 0] = rig.i(c.w); Wt[:, 0] = 1; return J, Wt
    d = c.w(P); names = list(d); M = np.stack([np.broadcast_to(d[k], n) for k in names], 1); ids = np.array([rig.i(k) for k in names])
    o = np.argsort(-M, 1)[:, :4]; w = np.take_along_axis(M, o, 1); w = np.where(w < 0.01, 0, w); w /= w.sum(1, keepdims=True)
    J[:, :o.shape[1]] = np.where(w > 0, ids[o], 0); Wt[:, :o.shape[1]] = w; return J, Wt

def assemble(comps, rig, atlas, size, lod, pick=lambda c: c.body, origin=None):
    out = dict(P=[], N=[], T=[], uv=[], J=[], W=[], tri=[], G=[]); at = 0
    for c in comps:
        if not pick(c): continue
        m = grid_mesh(c, lod)
        if m is None: continue
        J, W = weights(c, m["P"], rig); out["P"].append(m["P"] - (0 if origin is None else origin)); out["N"].append(m["N"]); out["G"].append(np.full(len(m["P"]), float(c.attr.get("salveglow", 0)), F))   # v0.3.1: the Medbug's crop glows (vertex colour r, crowd.frag)
        rect = atlas[c.share or c.name]; T = m["T"].copy()
        if rect[4]:                                                      # rotated island: the image's x direction is +v
            B = np.cross(m["N"], T[:, :3]) * T[:, 3:]; T[:, :3] = -B; T[:, 3] *= -1
        out["T"].append(T); q = m["uv"]
        if hasattr(c, "uvbox"): u0, u1, v0, v1 = c.uvbox; w = np.where(q[:, 1] <= .5, q[:, 1] * 2, 2 - q[:, 1] * 2); vv = v0 + (v1 - v0) * w; q = np.stack([u0 + (u1 - u0) * q[:, 0], np.where(q[:, 1] <= .5, vv, 1 - vv * (.4 / .6))], 1)
        out["uv"].append(island_uv(q, rect, size)); out["J"].append(J); out["W"].append(W); out["tri"].append(m["tri"] + at); at += len(m["P"])
    return {k: np.concatenate(v) for k, v in out.items()}

def yup(v): return np.stack([v[..., 0], v[..., 2], -v[..., 1]], -1)

def write_glb(path, lods, material, rig=None, names=None):
    """lods: list of assembled meshes, as nodes LOD0.. (or the given names). Blender axes in, glTF axes out."""
    blob = bytearray(); views, accs, meshes, nodes = [], [], [], []
    def acc(a, typ, comp, target=None, mm=False):
        a = np.ascontiguousarray(a); 
        while len(blob) % 4: blob.append(0)
        views.append(dict(buffer=0, byteOffset=len(blob), byteLength=a.nbytes, **(dict(target=target) if target else {}))); blob.extend(a.tobytes())
        d = dict(bufferView=len(views) - 1, componentType=comp, count=len(a), type=typ)
        if mm: d["min"], d["max"] = a.min(0).tolist(), a.max(0).tolist()
        accs.append(d); return len(accs) - 1
    for k, m in enumerate(lods):
        col = np.tile(np.array([0, 0, 1, 1], F), (len(m["P"]), 1))
        if "G" in m and len(m["G"]) == len(col): col[:, 0] = m["G"]                     # v0.3.1: where a body's own light shines through most (the Medbug's crop); 0 for every other kind
        at = dict(POSITION=acc(yup(m["P"]).astype(F), "VEC3", 5126, 34962, True), NORMAL=acc(yup(m["N"]).astype(F), "VEC3", 5126, 34962),
                  TANGENT=acc(np.c_[yup(m["T"][:, :3]), m["T"][:, 3]].astype(F), "VEC4", 5126, 34962), TEXCOORD_0=acc(m["uv"].astype(F), "VEC2", 5126, 34962), COLOR_0=acc(col, "VEC4", 5126, 34962))
        if rig: at["JOINTS_0"] = acc(m["J"].astype(np.uint16), "VEC4", 5123, 34962); at["WEIGHTS_0"] = acc(m["W"].astype(F), "VEC4", 5126, 34962)
        idx = acc(m["tri"].astype(np.uint32).ravel(), "SCALAR", 5125, 34963); n = names[k] if names else f"LOD{k}"
        meshes.append(dict(name=n, primitives=[dict(attributes=at, indices=idx, material=0)])); nodes.append(dict(name=n, mesh=k, **(dict(skin=0) if rig else {})))
    js = dict(asset=dict(version="2.0", generator="Dirtside bugs"), scene=0, meshes=meshes, accessors=accs, bufferViews=views,
              materials=[dict(name=material, pbrMetallicRoughness=dict(baseColorFactor=[1, 1, 1, 1], metallicFactor=1, roughnessFactor=1))])
    roots = list(range(len(nodes)))
    if rig:
        base = len(nodes); pos = yup(np.array(rig.pos))
        for i, n in enumerate(rig.names):
            p = rig.parent[i]; t = pos[i] - (pos[p] if p >= 0 else 0); d = dict(name=n, translation=[float(x) for x in t]); ch = [base + j for j, q in enumerate(rig.parent) if q == i]
            if ch: d["children"] = ch
            nodes.append(d)
        ib = np.tile(np.eye(4, dtype=F), (len(pos), 1, 1)); ib[:, 3, :3] = -pos            # column-major storage
        js["skins"] = [dict(joints=[base + i for i in range(len(pos))], inverseBindMatrices=acc(ib.reshape(-1, 16), "MAT4", 5126), skeleton=base)]; roots.append(base)
    js["nodes"] = nodes; js["scenes"] = [dict(nodes=roots)]
    while len(blob) % 4: blob.append(0)
    js["buffers"] = [dict(byteLength=len(blob))]; t = json.dumps(js, separators=(",", ":")).encode(); t += b" " * (-len(t) % 4)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(t) + len(blob))); f.write(struct.pack("<II", len(t), 0x4E4F534A) + t); f.write(struct.pack("<II", len(blob), 0x004E4942) + bytes(blob))
