"""v0.1.1 (track bugart, plan A1 2 and 4.2): shapes for the bug works, which are grown, packed and resin-set.

Tubes of paste, mounds, plates, terraces, ribs and pods, made on the places' own Kit (tools/blender/humans/kit.py, loaded by its path:
tools/blender/bugs/kit.py is the bug BODY kit and must never be imported by mistake).

Growth order and the optional pieces: every face carries one byte, written into the vertex's free Spare byte (PlaceModel.cs):

    Spare = growth << 3 | optional        growth 0..31 (0 the frame, laid first; 31 the life, last), optional 0..7

optional 0 is always there; 1..7 name a group of pieces the instance's own seed may leave out (extra ribs, plates, turf spread),
so no two works of one kind look alike. Hurt takes growth away in reverse (the life first, the frame last). The shader does both
(track bugwire, W2); the renders here imitate it (`grown_at`, `hurt_to`, `seeded`).

While building, the code byte rides in the face's step value (still faces never use it); `write` moves it to Spare.
"""
import importlib.util, json, math, os, struct, sys
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__)); BLENDER = os.path.dirname(HERE)


def _load(name, path):
    spec = importlib.util.spec_from_file_location(name, path); m = importlib.util.module_from_spec(spec); sys.modules[name] = m; spec.loader.exec_module(m); return m


kit = _load("places_kit", os.path.join(BLENDER, "humans", "kit.py"))
Kit, V = kit.Kit, Vector
ROOT = kit.ROOT
WAR = json.load(open(os.path.join(ROOT, "data", "battle", "war.json"), encoding="utf-8"))
HIVE = json.load(open(os.path.join(ROOT, "data", "battle", "hive.json"), encoding="utf-8"))["hive"]
SIZE = {b["name"]: (float(b["halfWide"]), float(b["halfDeep"]), float(b["height"])) for b in WAR["buildings"]}
GROUND = WAR["ground"]
BUG_LAYERS = ("turf", "paste", "shell", "copperrib", "resin", "sap", "blackglass")


# ------------------------------------------------------------------------------------------------ growth and the code byte

def code(g, opt=0):
    return (min(31, max(0, int(round(g * 31)))) << 3) | (opt & 7)


def grow(k, g, opt=0):
    """Faces made after this carry growth g (0..1) and optional group opt."""
    k.step = (code(g, opt) + .5) / 255; k.g, k.opt = g, opt


def face_code(f):
    """The code byte of a face made with grow()."""
    return int(f[6] * 255)


def growth_of(f): return (face_code(f) >> 3) / 31
def option_of(f): return face_code(f) & 7


def det(k, n, least=3):
    """Segments for this level: the middle level has half, the far a quarter."""
    return max(least, int(round(n / (1, 2, 4)[k.d])))


# ------------------------------------------------------------------------------------------------ the file

def write(name, build, info=None, folder=None):
    """As kit.write, but moves each vertex's code byte from Step to Spare (bug works have no moving parts) and marks the head."""
    kits = []; blob = b""; levels = []
    for d in range(3):
        k = Kit(d); grow(k, 0); build(k)
        if k.parts: raise RuntimeError(f"{name}: a bug work has no moving parts")
        v, nv, i, st = kit.arrays(k); a = bytearray(v)
        for r in range(nv): o = r * 32; a[o + 31] = a[o + 30]; a[o + 30] = 0
        levels.append(dict(vertices=nv, indices=len(i), still=st)); blob += bytes(a) + i.tobytes(); kits.append(k)
    k = kits[0]; P = np.array([list(p) for f in k.faces for p in f[0]]); lo, hi = P.min(0), P.max(0)
    if name.endswith("_ruin"): k.smokes = []   # a fallen work is dead: no mist, no night glow from its vents
    head = dict(name=name, min=[round(float(x), 3) for x in lo], max=[round(float(x), 3) for x in hi], levels=levels, parts=[],
                smokes=[[round(float(c), 3) for c in s] for s in k.smokes], lights=[[round(float(c), 3) for c in s] for s in k.lights],
                grown=True, spare="growth << 3 | optional (growth 0 frame .. 31 life; optional 0 always, 1-7 left out by the seed)",
                vents=[[round(float(c), 3) for c in s[:4]] for s in k.smokes], **(info or {}))
    js = json.dumps(head).encode(); js += b" " * (-len(js) % 4); folder = folder or kit.PLACES; os.makedirs(folder, exist_ok=True)
    open(os.path.join(folder, name + ".place"), "wb").write(b"DPL1" + struct.pack("<I", len(js)) + js + blob)
    print(f"{name}: {[x['indices'] // 3 for x in levels]} triangles, {hi[0] - lo[0]:.1f} x {hi[1] - lo[1]:.1f} x {hi[2] - lo[2]:.1f} m", flush=True)
    return kits


# ------------------------------------------------------------------------------------------------ noise without state

def wob(seed, *x):
    """Smooth-ish deterministic wobble in -1..1 from a seed and coordinates (sums of sines)."""
    s = 0.0
    for i, c in enumerate(x): s += math.sin(c * (1.7 + .37 * i) + seed * 12.9898 + i * 4.1) * .6 + math.sin(c * (3.9 + .61 * i) + seed * 78.233 + i) * .4
    return max(-1.0, min(1.0, s / max(1, len(x)) * 1.2))


def rnd(seed, i=0):
    return (math.sin(seed * 12.9898 + i * 78.233 + 1.3) * 43758.5453) % 1.0


# ------------------------------------------------------------------------------------------------ surfaces

def surface(k, P, nu, nv, layer, g=None, opt=0, wrap=True, out=None, wear=0.0, gf=None, uvf=None):
    """A grid surface P(u, v) -> point (u, v in 0..1), nu x nv quads, smooth normals. g(v) or gf(u, v): growth of each row.
    out: a point the surface faces away from, or "up". wrap: u closes on itself. uvf(u, v): its own texture map, in metres (else made here)."""
    pts = [[V(P(i / nu, j / nv)) for i in range(nu + 1)] for j in range(nv + 1)]
    def nrm(i, j):
        a = pts[j][(i + 1) % nu if wrap and i == nu else min(i + 1, nu)] - pts[j][(i - 1) % nu if wrap and i == 0 else max(i - 1, 0)]
        b = pts[min(j + 1, nv)][i] - pts[max(j - 1, 0)][i]; n = a.cross(b)
        if n.length < 1e-9: n = V((0, 1, 0))
        return n.normalized()
    ns = [[nrm(i, j) for i in range(nu + 1)] for j in range(nv + 1)]
    # v0.3.7 (F12): a closed surface (a dome, a lump) is mapped as a round one (kit.round_map): one width round, a whole number of the layer's
    # tiles, so the texture meets itself; v by the distance along the surface over each row's own radius, so the foot is not stretched, the top
    # not squeezed one way, and nothing is sheared. An open sheet keeps its old width; its v is the distance along it.
    rows = [sum((pts[j][i + 1] - pts[j][i]).length for i in range(nu)) for j in range(nv + 1)]
    steps = [sum((pts[j + 1][i] - pts[j][i]).length for i in range(nu + 1)) / (nu + 1) for j in range(nv)]
    pole = .1 * max(rows)   # a row this short closes on a point: the faces round it are mapped flat across the end
    mid_ = [sum(row[:nu], V((0, 0, 0))) / nu for row in pts]; ax_ = mid_[nv] - mid_[0]; ax_ = ax_.normalized() if ax_.length > 1e-6 else V((0, 1, 0))
    e1 = (V((1, 0, 0)) if abs(ax_.x) < .9 else V((0, 0, 1))).cross(ax_).normalized(); e2 = ax_.cross(e1)
    if wrap:   # round a closed row, u follows the row's own length (a flattened lump's rows are not circles)
        w_, lv = kit.round_map([x / (2 * math.pi) for x in rows], steps, layer); uu = []
        for j in range(nv + 1):
            acc = [0.0]
            for i in range(nu): acc.append(acc[-1] + (pts[j][i + 1] - pts[j][i]).length)
            uu.append([w_ * (x / acc[-1] if acc[-1] > 1e-6 else i / nu) for i, x in enumerate(acc)])
    else:
        lu = (rows[0] + rows[nv]) / 2 or 1.0; uu = [[lu * i / nu for i in range(nu + 1)]] * (nv + 1); lv = [0.0]
        for x in steps: lv.append(lv[-1] + x)
    for j in range(nv):
        for i in range(nu):
            q = [pts[j][i], pts[j][i + 1], pts[j + 1][i + 1], pts[j + 1][i]]; qn = [ns[j][i], ns[j][i + 1], ns[j + 1][i + 1], ns[j + 1][i]]; q0 = q
            fn = (q[1] - q[0]).cross(q[3] - q[0]) + (q[2] - q[1]).cross(q[2] - q[3])
            if fn.length < 1e-10:
                fn = (q[2] - q[0]).cross(q[3] - q[1])
                if fn.length < 1e-10: continue
            mid = sum(q, V((0, 0, 0))) / 4; want = V((0, 1, 0)) if out == "up" else (mid - V(out)) if out is not None else fn
            flip = fn.dot(want) < 0
            if flip: q, qn = q[::-1], qn[::-1]
            qn = [(-n if n.dot(want) < 0 else n) for n in qn]
            if uvf: uv = [uvf((i + e) / nu, (j + f) / nv) for e, f in ((0, 0), (1, 0), (1, 1), (0, 1))]
            elif wrap and (rows[j] < pole or rows[j + 1] < pole): uv = [(q_.dot(e1), -q_.dot(e2)) for q_ in q0]   # the ring round a pole: from its own end (no star)
            else: uv = [(uu[j + f][i + e], -lv[j + f]) for e, f in ((0, 0), (1, 0), (1, 1), (0, 1))]
            if flip: uv = uv[::-1]
            gg = gf((i + .5) / nu, (j + .5) / nv) if gf else g((j + .5) / nv) if g else k.g
            grow(k, gg, opt)
            if (q[0] - q[1]).length < 1e-5 or (q[2] - q[3]).length < 1e-5 or (q[1] - q[2]).length < 1e-5 or (q[3] - q[0]).length < 1e-5:
                keep = [x for x in range(4) if (q[x] - q[(x + 1) % 4]).length >= 1e-5]
                if len(keep) >= 3: k.face([q[x] for x in keep][:3], layer, wear, uv=[uv[x] for x in keep][:3], normals=[qn[x] for x in keep][:3])
            else: k.face(q, layer, wear, uv=uv, normals=qn)


def dome(k, c, rx, rz, h, layer, seed=1, lump=.12, n=20, rings=7, g0=.4, g1=.7, opt=0, power=1.0, base=0.0):
    """A low round grown mound: lumpy, sitting in the land (its foot goes base metres under)."""
    c = V(c); nu, nv = det(k, n, 6), det(k, rings, 2)
    def P(u, v):
        a = u * 2 * math.pi; e = 1 + lump * wob(seed, math.cos(a) * 2, math.sin(a) * 2, v * 2); t = v * math.pi / 2; r = math.cos(t) ** power
        return c + V((math.cos(a) * rx * r * e, -base + (h + base) * math.sin(t) * (1 + lump * .5 * wob(seed + 3, math.cos(a) * 2 * r, math.sin(a) * 2 * r, v)), math.sin(a) * rz * r * e))
    surface(k, P, nu, nv, layer, g=lambda v: g0 + (g1 - g0) * v, opt=opt, out=c - V((0, h, 0)))


def tube(k, a, b, r0, r1, layer="paste", seed=1, courses=9, n=10, g0=0.0, g1=.35, opt=0, lip=True, inner=1.2, bulge=.07):
    """A Mason's tube of packed paste from a (foot) to b (open mouth): laid in courses, each a slight swell, a rolled lip, dark inside."""
    a, b = V(a), V(b); ax = b - a; L = ax.length; w = ax.normalized(); u0 = (V((1, 0, 0)) if abs(w.x) < .9 else V((0, 0, 1))).cross(w).normalized(); u1 = w.cross(u0)
    nu, nv = det(k, n, 5), det(k, courses * 2, 2)
    def ring(r, t, ang): return a + w * (t * L) + (u0 * math.cos(ang) + u1 * math.sin(ang)) * r
    def P(u, v):
        ang = u * 2 * math.pi; sw = 1 + bulge * abs(math.sin(v * courses * math.pi)) * (1 if k.d == 0 else 0) + .05 * wob(seed, math.cos(ang) * 2, math.sin(ang) * 2, v * 3)
        return ring((r0 + (r1 - r0) * v) * sw, v, ang)
    _axis_surface(k, P, nu, nv, layer, a, w, L, lambda v: g0 + (g1 - g0) * v, opt, outward=True)
    if lip and k.d < 2:
        def Q(u, v):
            ang = u * 2 * math.pi; t = v * math.pi; r = r1 * (1 + bulge * .5) + .08 * math.sin(t) * max(r1, .3)
            return ring(r - (r1 * .16) * (1 - math.cos(t)) / 2, 1, ang) + w * (.06 * math.sin(t) * max(r1, .3))
        _axis_surface(k, Q, nu, 2, layer, a, w, L, lambda v: g1, opt, outward=True)
    if inner > 0 and k.d == 0:
        def R(u, v):
            ang = u * 2 * math.pi; return ring(r1 * .84, 1 - v * min(inner, L) / L, ang)
        _axis_surface(k, R, nu, 2, layer, a, w, L, lambda v: g1, opt, outward=False)


def _axis_surface(k, P, nu, nv, layer, a, w, L, g, opt, outward=True):
    """A surface round an axis: faces point away from (or toward) the axis at their own height."""
    pts = [[V(P(i / nu, j / nv)) for i in range(nu + 1)] for j in range(nv + 1)]
    def axis_at(p): t = (p - a).dot(w); return a + w * t
    # v0.3.7 (F37): mapped as a round surface (kit.round_map): one width round, whole tiles, for every face, so faces meet; v conformal
    rad = [max(.05, sum((p - axis_at(p)).length for p in row[:nu]) / nu) for row in pts]
    w_, vs = kit.round_map(rad, [sum((pts[j + 1][i] - pts[j][i]).length for i in range(nu)) / nu for j in range(nv)], layer); wide = [w_] * (nv + 1)
    for j in range(nv):
        for i in range(nu):
            q = [pts[j][i], pts[j][i + 1], pts[j + 1][i + 1], pts[j + 1][i]]; mid = sum(q, V((0, 0, 0))) / 4; out = (mid - axis_at(mid)); out = out if outward else -out
            fn = (q[1] - q[0]).cross(q[3] - q[0]) + (q[2] - q[1]).cross(q[2] - q[3])
            if fn.length < 1e-10: continue
            if fn.dot(out) < 0: q = q[::-1]
            ns = []
            for p in q:
                o = p - axis_at(p); o = o if outward else -o; ns.append(o.normalized() if o.length > 1e-6 else w)
            uv = []
            for p, (e, f) in zip(q, ((0, 0), (1, 0), (1, 1), (0, 1)) if fn.dot(out) >= 0 else ((0, 1), (1, 1), (1, 0), (0, 0))):
                uv.append(((i + e) / nu * wide[j + f], -vs[j + f]))
            grow(k, g((j + .5) / nv), opt); k.face(q, layer, 0.0, uv=uv, normals=ns)


def _perimeter(a, b):
    """An ellipse's perimeter (Ramanujan) from its half axes."""
    return math.pi * (3 * (a + b) - math.sqrt(max(0.0, (3 * a + b) * (a + 3 * b))))


def sweep(k, pts, r0, r1, layer, n=6, g0=0.0, g1=.3, opt=0, flat=1.0, seed=1, closed=False, normal_of=None, ends=0.0):
    """A tapering rib along a smooth path (copper ribs, roots, a lip of paste). flat < 1 squashes it sideways, flat > 1 widens it (a ribbon).
    v0.3.7: closed, the path is a loop (its last point back on its first): the rings meet, no cap, no seam (F11). normal_of(p), the up of the
    surface the rib lies on: its width lies along that surface, so a wide ribbon follows a slope instead of standing out from it (F28).
    The texture's width round the rib counts its flat side and is a whole number of tiles; paste is laid in courses along the path (F28).
    ends: over this many metres at each end an open rib narrows and sinks, so it does not stop square."""
    pts = [V(p) for p in pts]
    if closed and len(pts) > 3 and (pts[-1] - pts[0]).length < 1e-3: pts = pts[:-1]
    m0 = len(pts)
    if m0 > 2 and k.d < 2:   # Catmull-Rom smoothing
        sm = []; last = m0 if closed else m0 - 1
        for i in range(last):
            if closed: p0, p1, p2, p3 = pts[(i - 1) % m0], pts[i], pts[(i + 1) % m0], pts[(i + 2) % m0]
            else: p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, m0 - 1)]
            for s in range(3): t = s / 3; sm.append(.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
        if not closed: sm.append(pts[-1])
        pts = sm
    if closed: pts = pts + [pts[0]]
    m = len(pts); nu = det(k, n, 3); u_ = m - 1
    if closed: tang = [(pts[(i + 1) % u_] - pts[(i - 1) % u_]).normalized() for i in range(m)]
    else: tang = [(pts[min(i + 1, m - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(m)]
    up = V((0, 1, 0)) if abs(tang[0].y) < .9 else V((1, 0, 0)); side = tang[0].cross(up).normalized(); rings = []
    run_ = [0.0]
    for i in range(m - 1): run_.append(run_[-1] + (pts[i + 1] - pts[i]).length)
    def end_(i): return 1.0 if closed or ends <= 0 else .25 + .75 * min(1.0, min(run_[i], run_[-1] - run_[i]) / ends) ** .5
    for i, p in enumerate(pts):
        if normal_of is not None:
            sd = tang[i].cross(V(normal_of(p)))
            side = sd.normalized() if sd.length > 1e-6 else (side - tang[i] * side.dot(tang[i])).normalized()
        else: side = (side - tang[i] * side.dot(tang[i])).normalized()
        nrm = tang[i].cross(side); r = (r0 + (r1 - r0) * i / (m - 1)) * end_(i)
        rings.append([(p + side * math.cos(2 * math.pi * s / nu) * r * flat + nrm * math.sin(2 * math.pi * s / nu) * r, (side * math.cos(2 * math.pi * s / nu) * flat + nrm * math.sin(2 * math.pi * s / nu)).normalized()) for s in range(nu + 1)])
    if closed: rings[-1] = rings[0]
    rr = max(r0, r1, .02); circ = kit.wrap_len(_perimeter(rr * max(flat, 1e-3), rr), layer)
    runs = [0.0]
    for i in range(m - 1): runs.append(runs[-1] + (pts[i + 1] - pts[i]).length)
    if closed and runs[-1] > 1e-6: f_ = kit.wrap_len(runs[-1], layer) / runs[-1]; runs = [x * f_ for x in runs]
    along = layer == "paste" or layer == kit.L["paste"]
    def uv(s, i): return (runs[i], -s / nu * circ) if along else (s / nu * circ, -runs[i])
    for i in range(m - 1):
        grow(k, g0 + (g1 - g0) * (i + .5) / (m - 1), opt)
        for s in range(nu):
            (a, na), (b, nb), (c, nc), (d, nd) = rings[i][s], rings[i][s + 1], rings[i + 1][s + 1], rings[i + 1][s]
            k.face([a, d, c, b], layer, 0.0, uv=[uv(s, i), uv(s, i + 1), uv(s + 1, i + 1), uv(s + 1, i)], normals=[na, nd, nc, nb])
    if r1 > .02 and not closed:
        grow(k, g1, opt); c = pts[-1]; ring = rings[-1]
        for s in range(nu): k.face([ring[s][0], ring[s + 1][0], c], layer, 0.0)


def lying_on(k, i0, i1, step=.8):
    """The surface made by k.faces[i0:i1] (already laid), seen from above: on(x, z) -> (point, up) or None where nothing is under it. The up
    comes from the surface's heights a step to each side, so a rib laid along it turns smoothly from facet to facet (F28)."""
    from mathutils.bvhtree import BVHTree
    verts, polys = [], []
    for f in k.faces[i0:i1]: b = len(verts); verts += f[0]; polys.append(list(range(b, len(verts))))
    tree = BVHTree.FromPolygons(verts, polys)
    def y(x, z):
        h = tree.ray_cast(V((x, 500.0, z)), V((0, -1, 0)), 1000.0); return None if h[0] is None else h[0].y
    def on(x, z):
        c = y(x, z)
        if c is None: return None
        e = [y(x + step, z), y(x - step, z), y(x, z + step), y(x, z - step)]
        if any(v is None for v in e): return V((x, c, z)), V((0, 1, 0))
        return V((x, c, z)), V(((e[1] - e[0]) / (2 * step), 1, (e[3] - e[2]) / (2 * step))).normalized()
    return on


def path_on(k, on, pts, r0, r1, layer, sink, **kw):
    """A flat ribbon (sweep, flat > 1) laid along a surface: pts [(x, z)] in order; each centre sunk `sink` metres under the surface along its
    up, so the ribbon's edges go into it (no brim); runs broken where nothing is under the path (F28)."""
    run, ups = [], {}
    def lay():
        if len(run) > 2:
            sweep(k, list(run), r0, r1, layer, normal_of=lambda p: ups.get((round(p.x, 2), round(p.z, 2))) or near(p), ends=2.0, **kw)
    def near(p):   # a smoothed point between two laid ones: their ups blended by distance
        (a, na), (b, nb) = sorted(ups.items(), key=lambda kv: (kv[0][0] - p.x) ** 2 + (kv[0][1] - p.z) ** 2)[:2]
        da, db = math.hypot(a[0] - p.x, a[1] - p.z), math.hypot(b[0] - p.x, b[1] - p.z); return (na * db + nb * da).normalized() if da + db > 1e-9 else na
    for xz in pts + [None]:
        h = on(*xz) if xz is not None else None
        if h is None: lay(); run = []; continue
        p, n = h; c = p - n * sink; run.append(c); ups[(round(c.x, 2), round(c.z, 2))] = n


def blob(k, c, rx, ry, rz, layer, g=.9, opt=0, n=10, seed=1, lump=.08, yaw=0.0):
    """An egg or lump: pods, cells, stones, plugs. yaw in radians turns it about Y."""
    c = V(c); nu, nv = det(k, n, 5), det(k, max(3, n // 2), 2); cy, sy = math.cos(yaw), math.sin(yaw)
    def P(u, v):
        a = u * 2 * math.pi; t = (v - .5) * math.pi; e = 1 + lump * wob(seed, math.cos(a), math.sin(a), v * 2)
        x, z = math.cos(a) * math.cos(t) * rx * e, math.sin(a) * math.cos(t) * rz * e
        return c + V((x * cy + z * sy, math.sin(t) * ry, -x * sy + z * cy))
    # v0.3.7: a flat lump (a cake, a patch of turf pressed on a wall) takes its texture across its two wide sides, not round its thin edge
    thin = min(rx, ry, rz); uvf = None
    if thin < .5 * sorted((rx, ry, rz))[1]:
        def uvf(u, v):
            a = u * 2 * math.pi; t = (v - .5) * math.pi; e = 1 + lump * wob(seed, math.cos(a), math.sin(a), v * 2)
            x, y, z = math.cos(a) * math.cos(t) * rx * e, math.sin(t) * ry, math.sin(a) * math.cos(t) * rz * e
            return (x, -y) if thin == rz else (x, -z) if thin == ry else (z, -y)
    surface(k, P, nu, nv, layer, g=lambda v: g, opt=opt, out=c, uvf=uvf)


def plate(k, c, normal, w, l, layer="shell", bow=.12, g=.5, opt=0, n=4, yaw=None):
    """A curved shell plate: w wide, l long, bowed out by bow, lying on normal."""
    c, nn = V(c), V(normal).normalized(); s = (V((0, 1, 0)) if abs(nn.y) < .9 else V((1, 0, 0))).cross(nn).normalized(); t = nn.cross(s)
    if yaw is not None: s, t = s * math.cos(yaw) + t * math.sin(yaw), -s * math.sin(yaw) + t * math.cos(yaw)
    def P(u, v):
        x, y = (u - .5) * w, (v - .5) * l; r = (2 * u - 1) ** 2 + (2 * v - 1) ** 2; e = 1 - .25 * (abs(2 * v - 1) ** 3)
        return c + s * x * e + t * y + nn * bow * (1 - min(1, r))
    nu = det(k, n, 1); surface(k, P, nu, nu, layer, g=lambda v: g, opt=opt, wrap=False, out=c - nn * 5)


def terrace(k, c, r0, r1, a0, a1, y, layer="paste", g=.2, opt=0, n=16, lip=.25):
    """A curved flat step from radius r0 to r1 over the arc a0..a1 (radians) at height y, with its paste edge on the outer side, down to the ground."""
    c = V(c); nu = det(k, n, 3)
    def top(u, v): a = a0 + (a1 - a0) * u; r = r0 + (r1 - r0) * v; return c + V((math.cos(a) * r, y, math.sin(a) * r))
    surface(k, top, nu, 1, layer, g=lambda v: g, opt=opt, wrap=False, out="up")
    def edge(u, v): a = a0 + (a1 - a0) * u; return c + V((math.cos(a) * r1, (y + lip * .2) * v - .05 * (1 - v), math.sin(a) * r1))
    surface(k, edge, nu, 1, "paste", g=lambda v: g, opt=opt, wrap=False, out=c + V((0, y / 2, 0)))


# ------------------------------------------------------------------------------------------------ the rules' ground (the picture shares it)

def crater_rise(s, radius):
    """Earth.Crater's profile (Cratered.At without the noise): metres of rise at s = distance / radius."""
    deep = GROUND["deepPer"] * radius ** GROUND["deepPow"]; heap = deep * GROUND["rim"]
    if s < 1: s3 = s ** 3; return -deep * (1 - s3) + heap * s3 * s3
    if s < 2.6: return heap * math.exp(-(s - 1) * 3.1) * 1.1
    return 0.0


def mound_rise(s, height):
    """Earth.Mound's profile (Mounded.At without the noise)."""
    return height * (1 - s) * (1 + .35 * s) if s < 1 else 0.0


MOUTH_AHEAD = 5.2   # metres from a burrow's middle to its mouth: BattleSim.War.cs DigBurrow and Muster.cs (code, not data: see the report)


def burrow_ground(x, z):
    """The rules' heap round a burrow (BattleSim.Muster.cs HeapBurrow, numbers from hive.json burrowHeap), x aside, z ahead (+Z the mouth)."""
    h = HIVE["burrowHeap"]; y = 0.0
    for m in h["mounds"]: y += mound_rise(math.hypot(x - m["aside"], z - m["ahead"]) / m["r"], m["height"])
    y += crater_rise(math.hypot(x, z - MOUTH_AHEAD) / h["mouth"], h["mouth"]); y += crater_rise(math.hypot(x, z - (MOUTH_AHEAD - h["behind"])) / h["behindCrater"], h["behindCrater"])
    return y


def burrow_reach():
    """How far the heap reaches from the middle (the footprint check uses the same)."""
    return max(math.hypot(m["aside"], m["ahead"]) + m["r"] for m in HIVE["burrowHeap"]["mounds"])


def hole_ground(x, z, fallen=False):
    """The rules' crater under a bug hole: radius tunnel.hole when it opens, 1.6 times that when it falls in (HiveDig.cs)."""
    r = HIVE["tunnel"]["hole"] * (1.6 if fallen else 1.0); return crater_rise(math.hypot(x, z) / r, r)


# ------------------------------------------------------------------------------------------------ ground-following skins

def grid_faces(k, pts, pick, wrap=False, up=True, uvf=None):
    """Faces over a grid of points pts[j][i]; pick(i, j) -> None (no face) or (layer, growth, optional). Smooth normals from the
    faces round each point; faces turned to point up (up=True) or away from the grid's middle line."""
    nj, ni = len(pts) - 1, len(pts[0]) - 1; acc = [[V((0, 0, 0)) for _ in range(ni + 1)] for _ in range(nj + 1)]; quads = []
    for j in range(nj):
        for i in range(ni):
            ids = [(j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i)]; q = [pts[a][b] for a, b in ids]; n = (q[2] - q[0]).cross(q[3] - q[1])
            if n.length < 1e-10: continue
            if up and n.y < 0: ids, n = ids[::-1], -n
            quads.append((i, j, ids, n))
            for a, b in ids: acc[a][b] += n
    if wrap:
        for j in range(nj + 1): s = acc[j][0] + acc[j][ni]; acc[j][0] = acc[j][ni] = s
    for i, j, ids, n in quads:
        p = pick(i, j)
        if p is None: continue
        layer, g, opt = p; grow(k, g, opt); q = [pts[a][b] for a, b in ids]
        ns = [(acc[a][b].normalized() if acc[a][b].length > 1e-9 else n.normalized()) for a, b in ids]
        uv = [uvf(p_) for p_ in q] if uvf else [(p_.x, -p_.z) if abs(n.normalized().y) > .6 else (p_.x + p_.z, -p_.y) for p_ in q]
        k.face(q, layer, 0.0, uv=uv, normals=ns)


def field(k, h, x0, x1, z0, z1, cell, pick):
    """A skin over a height field h(x, z), cells about `cell` metres; pick(x, z, y) -> None or (layer, growth, optional)."""
    nx, nz = max(2, int(round((x1 - x0) / cell))), max(2, int(round((z1 - z0) / cell)))
    xs = [x0 + (x1 - x0) * i / nx for i in range(nx + 1)]; zs = [z0 + (z1 - z0) * j / nz for j in range(nz + 1)]
    pts = [[V((x, h(x, z), z)) for x in xs] for z in zs]
    def p(i, j): x, z = (xs[i] + xs[i + 1]) / 2, (zs[j] + zs[j + 1]) / 2; return pick(x, z, (pts[j][i].y + pts[j + 1][i + 1].y) / 2)
    grid_faces(k, pts, p)


def polar(k, h, r0, r1, nr, na, pick, c=(0, 0, 0), a0=0.0, a1=2 * math.pi):
    """A skin over h(r, a) in rings from r0 to r1 round c; pick(r, a, y, slope) -> None or (layer, growth, optional)."""
    c = V(c); full = abs(a1 - a0 - 2 * math.pi) < 1e-6
    rs = [r0 + (r1 - r0) * j / nr for j in range(nr + 1)]; As = [a0 + (a1 - a0) * i / na for i in range(na + 1)]
    pts = [[c + V((math.cos(a) * r, h(r, a), math.sin(a) * r)) for a in As] for r in rs]
    def p(i, j):
        r, a = (rs[j] + rs[j + 1]) / 2, (As[i] + As[i + 1]) / 2; y = sum(pts[jj][ii].y for jj, ii in ((j, i), (j, i + 1), (j + 1, i), (j + 1, i + 1))) / 4
        slope = abs(pts[j + 1][i].y - pts[j][i].y) / max(1e-6, rs[j + 1] - rs[j]); return pick(r, a, y, slope)
    grid_faces(k, pts, p, wrap=full)
