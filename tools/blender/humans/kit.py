"""Modelling helpers for the places (build_bastion.py): a small mesh collector in the game's own space, the bake, and the .place file.

Space: metres, X right, Y up, Z out of the front (a place with yaw 0 faces +Z). Faces are counter-clockwise seen from outside.
Every face has a material layer (make_materials.py), an edge-wear value, and the moving part it belongs to.

.place file (src/Dirtside/Places/PlaceModel.cs): "DPL1", u32 length of the JSON, JSON, then per level its vertices (32 bytes: position f32 x3,
uv half x2, normal i8 x3 + 0, tangent i8 x3 + handedness, colour u8 x4 = own light, soot, openness, 1 - wear; layer, part, step, 0) and u32 indices, still triangles first.
"""
import json, math, os, struct, sys
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

V = Vector; ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..")); PLACES = os.path.join(ROOT, "assets", "places")
NAMES = ["concrete", "plate", "iron", "steel", "rust", "brass", "brick", "sheet", "timber", "burlap", "lumps", "orange", "bone", "belt", "grate", "glow", "fire", "earth",
         "turf", "paste", "shell", "copperrib", "resin", "sap", "blackglass", "plank", "plankwhite", "ballast"]; L = {n: i for i, n in enumerate(NAMES)}  # v0.1.1: the bug works (make_materials.py, layers.json); v0.3.10: the airstrip
STILL, SPIN, SWING, SLIDE, SCROLL, HEAP, STACK, RIDE, OPEN = range(9)


# v0.3.7 (F12, F37): each layer's texture tile comes only from layers.json (written by make_materials.py, which this never runs; plate 8 m and
# turf 4 m since the v0.3.7 materials track). Every tile must divide UV_SHIFT: a face's UVs move by whole multiples of it, which is only
# invisible when that is a whole number of tiles. A missing file or a tile that does not divide it stops the build rather than leaving seams.
UV_SHIFT = 24.0


def _tiles():
    with open(os.path.join(ROOT, "assets", "textures", "places", "layers.json"), encoding="utf-8") as f: t = {l["name"]: float(l["tile"]) for l in json.load(f)["layers"]}
    for name, tile in t.items():
        n = UV_SHIFT / tile
        assert tile > 0 and abs(n - round(n)) < 1e-6, f"layers.json: {name}'s tile {tile} m does not divide UV_SHIFT ({UV_SHIFT} m); seams would show. Change UV_SHIFT to a common multiple."
    return t


TILE = _tiles()


def tile_of(layer):
    return TILE.get(layer if isinstance(layer, str) else NAMES[layer], 2.0)


def wrap_len(length, layer):
    """The texture's length round a closed loop `length` metres long: a whole number of the layer's tiles, so it meets itself. A loop
    shorter than half a tile takes the nearest half, quarter or eighth of one (it cannot close a whole tile without squeezing it)."""
    t = tile_of(layer); n = round(length / t)
    if n >= 1: return n * t
    f = t / 2
    while f / 2 >= length and f > t / 8: f /= 2
    return f


def round_map(radii, steps, layer):
    """v0.3.7 (F12, F37): the texture on a round surface (a surface of revolution, a dome, a tube), given each ring's radius (n + 1) and the
    distance along the surface between rings (n). Conformal: the width round is one whole number of tiles for every ring (no seam, and no
    shear, which a width per ring would give on a cone or dome), and v grows by k * ds / r, so the texture is never stretched one way, only
    a little finer where the surface narrows. k is set by the area's mean radius. Returns (width, [v of each ring])."""
    num = den = 0.0
    for i, ds in enumerate(steps): rm = (radii[i] + radii[i + 1]) / 2; num += rm * rm * ds; den += rm * ds
    r_ref = num / den if den > 1e-9 else max(max(radii), 1e-3); w = wrap_len(2 * math.pi * r_ref, layer); k = w / (2 * math.pi); lo = k / 4; vs = [0.0]
    for i, ds in enumerate(steps):
        a, b = max(lo, radii[i]), max(lo, radii[i + 1]); vs.append(vs[-1] + k * ds * (math.log(b / a) / (b - a) if abs(b - a) > 1e-9 else 1 / a))
    return w, vs


def rot(axis, degrees): return Matrix.Rotation(math.radians(degrees), 4, axis)
def at(x, y, z): return Matrix.Translation((x, y, z))


class Kit:
    """One level of one kind. `d`: 0 near, 1 middle, 2 far (few boxes)."""

    def __init__(self, d):
        self.d = d; self.faces = []; self.parts = []; self.part = 0; self.step = 0; self.m = Matrix.Identity(4); self.smokes = []; self.lights = []; self.soot = 0.0; self.cell = (1.35, 4.0, 99.0)[d]

    # ------------------------------------------------------------------ state
    def moving(self, kind, pivot=(0, 0, 0), axis=(0, 1, 0), rate=1.0, amp=0.0):
        """The faces that follow belong to a new part; rate per second at Busy 1 (radians, cycles or metres), amp radians or metres."""
        self.parts.append(dict(type=kind, pivot=list(self.m @ V(pivot)), axis=list((self.m.to_3x3() @ V(axis)).normalized()), rate=rate, amp=amp)); self.part = len(self.parts); return self

    def still(self): self.part = 0; self.step = 0; return self
    def under(self, m): return _Under(self, m)
    def smoke(self, p, r, strength=1.0): self.smokes.append([*(self.m @ V(p)), r, strength])
    def light(self, p, strength, radius, always=0.35): self.lights.append([*(self.m @ V(p)), strength, radius, always])

    # ------------------------------------------------------------------ faces
    def face(self, pts, layer, wear=0.0, uv=None, normals=None, turn=False, split=True):
        pts = [V(p) for p in pts]
        if split and len(pts) == 4 and normals is None and uv is None and self.cell < 50:
            a = max((pts[1] - pts[0]).length, (pts[2] - pts[3]).length); b = max((pts[3] - pts[0]).length, (pts[2] - pts[1]).length); n, k = max(1, round(a / self.cell)), max(1, round(b / self.cell))
            if n * k > 1:
                g = [[pts[0].lerp(pts[1], i / n).lerp(pts[3].lerp(pts[2], i / n), j / k) for i in range(n + 1)] for j in range(k + 1)]
                for j in range(k):
                    for i in range(n): self.face([g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]], layer, wear, turn=turn, split=False)
                return
        if split and len(pts) == 3 and normals is None and uv is None and self.cell < 50 and max((pts[i] - pts[i - 1]).length for i in range(3)) > 1.9 * self.cell:
            a, b, c = pts; ab, bc, ca = (a + b) / 2, (b + c) / 2, (c + a) / 2
            for q in ((a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca)): self.face(q, layer, wear, turn=turn)
            return
        self.faces.append(([self.m @ p for p in pts], L[layer] if isinstance(layer, str) else layer, wear, uv, None if normals is None else [(self.m.to_3x3() @ V(n)).normalized() for n in normals], self.part, self.step, self.soot, turn))

    def box(self, c, size, layer, bevel=0.0, m=None, wear=0.85, turn=False, sides="xXyYzZ"):
        """Box round c; bevelled edges (worn) on the near level. sides: which faces to make (lower = negative)."""
        c = V(c); h = V(size) / 2; m = m or Matrix.Identity(4); b = bevel if self.d == 0 else 0.0; b = min(b, min(h) * .9); P = lambda x, y, z: m @ (c + V((x, y, z)))
        for ax, name in enumerate("xyz"):
            for s, key in ((-1, name), (1, name.upper())):
                if key not in sides: continue
                u, w = (ax + 1) % 3, (ax + 2) % 3; q = []
                for a, e in ((-1, -1), (1, -1), (1, 1), (-1, 1)): v = [0, 0, 0]; v[ax] = s * h[ax]; v[u] = a * (h[u] - b); v[w] = e * (h[w] - b); q.append(P(*v))
                self.face(q if s > 0 else q[::-1], layer, turn=turn)
        if b > 0:
            for ax in range(3):
                u, w = (ax + 1) % 3, (ax + 2) % 3
                for a in (-1, 1):
                    for e in (-1, 1):
                        if ("xyz"[u] if a < 0 else "XYZ"[u]) not in sides and ("xyz"[w] if e < 0 else "XYZ"[w]) not in sides: continue
                        q = []
                        for t, k in ((-1, 0), (1, 0), (1, 1), (-1, 1)): v = [0, 0, 0]; v[ax] = t * (h[ax] - b); v[u] = a * (h[u] - (0 if k == 0 else b)); v[w] = e * (h[w] - (b if k == 0 else 0)); q.append(V(v))
                        n = (q[1] - q[0]).cross(q[3] - q[0]); o = V((0, 0, 0)); o[u] = a; o[w] = e; q = q if n.dot(o) > 0 else q[::-1]; self.face([P(*v) for v in q], layer, wear, split=False)
            for a in (-1, 1):
                for e in (-1, 1):
                    for g in (-1, 1):
                        q = [V((a * h.x, e * (h.y - b), g * (h.z - b))), V((a * (h.x - b), e * h.y, g * (h.z - b))), V((a * (h.x - b), e * (h.y - b), g * h.z))]; n = (q[1] - q[0]).cross(q[2] - q[0]); self.face([P(*v) for v in (q if n.dot(V((a, e, g))) > 0 else q[::-1])], layer, wear)

    def bar(self, a, b, w, t, layer, bevel=0.0, up=(0, 1, 0), turn=False):
        """A straight beam from a to b, w wide, t thick."""
        a, b = V(a), V(b); d = b - a; y = d.normalized(); u = V(up); u = V((1, 0, 0)) if abs(u.dot(y)) > .95 else u; x = u.cross(y).normalized(); z = x.cross(y); m = Matrix((x, y, z)).transposed().to_4x4(); m.translation = (a + b) / 2; self.box((0, 0, 0), (w, d.length, t), layer, bevel, m, turn=turn)

    def lathe(self, profile, origin, axis, layer, n=16, wear=None, close=True, arc=None):
        """Surface of revolution: profile [(radius, along)] from start to end; corners over 40 degrees stay sharp."""
        n = max(5, n // (1, 2, 3)[self.d]); a = V(axis).normalized(); r0 = V((0, 0, 1)) if abs(a.z) < .9 else V((1, 0, 0)); u = r0.cross(a).normalized(); w = a.cross(u); o = V(origin); a0, a1 = arc or (0, 2 * math.pi)
        dirs = [u * math.cos(a0 + (a1 - a0) * k / n) + w * math.sin(a0 + (a1 - a0) * k / n) for k in range(n + 1)]
        # v0.3.7 (F37): one width round for the whole profile, conformal v (round_map): the rings of one piece meet, no shear on its cones
        # (flat rings, mapped from their own plane, take no part)
        wide, vs = round_map([p_[0] for p_ in profile], [0.0 if abs(profile[i + 1][1] - profile[i][1]) < 1e-4 else math.hypot(profile[i + 1][0] - profile[i][0], profile[i + 1][1] - profile[i][1]) for i in range(len(profile) - 1)], layer)
        sc = wide / (2 * math.pi)
        for i in range(len(profile) - 1):
            (r1, t1), (r2, t2) = profile[i], profile[i + 1]; dr, dt = r2 - r1, t2 - t1; ln = math.hypot(dr, dt)
            if ln < 1e-6: continue
            big = max(r1, r2); nn = lambda dr, dt: (dt, -dr)
            def side(j):  # neighbour segment's normal if the corner is soft
                if not 0 <= j < len(profile) - 1: return None
                (p, q), (s, t) = profile[j], profile[j + 1]; k = math.hypot(s - p, t - q); return ((t - q) / k, -(s - p) / k) if k > 1e-6 else None
            me = (dt / ln, -dr / ln); pr, nx = side(i - 1), side(i + 1); soft = lambda o_: ((me[0] + o_[0]) / 2, (me[1] + o_[1]) / 2) if o_ and me[0] * o_[0] + me[1] * o_[1] > .76 else me; n1, n2 = soft(pr), soft(nx)
            for k in range(n):
                d1, d2 = dirs[k], dirs[k + 1]; p = [o + a * t1 + d1 * r1, o + a * t1 + d2 * r1, o + a * t2 + d2 * r2, o + a * t2 + d1 * r2]; ns = [d1 * n1[0] + a * n1[1], d2 * n1[0] + a * n1[1], d2 * n2[0] + a * n2[1], d1 * n2[0] + a * n2[1]]
                if abs(dt) < 1e-4: uv = [((q - o).dot(u), (q - o).dot(w)) for q in p]
                else: th = [(a0 + (a1 - a0) * (k + e) / n) * sc for e in (0, 1, 1, 0)]; uv = [(th[0], -vs[i]), (th[1], -vs[i]), (th[2], -vs[i + 1]), (th[3], -vs[i + 1])]
                W_ = wear[i] if wear else 0.0
                if r1 < 1e-5: p, ns, uv = [p[0], p[2], p[3]], [ns[0], ns[2], ns[3]], [uv[0], uv[2], uv[3]]
                elif r2 < 1e-5: p, ns, uv = p[:3], ns[:3], uv[:3]
                self.face(p, layer, W_, uv=uv, normals=ns)

    def cyl(self, a, b, r, layer, n=12, r2=None, caps=True, bevel=0.0):
        a, b = V(a), V(b); ln = (b - a).length; r2 = r if r2 is None else r2; c = bevel if self.d == 0 else 0
        prof = ([(0, 0)] if caps else []) + ([(r - c, 0), (r, c), (r2, ln - c), (r2 - c, ln)] if c else [(r, 0), (r2, ln)]) + ([(0, ln)] if caps else []); w = [0.0] * (len(prof) - 1)
        if c: w[1 if caps else 0] = w[3 if caps else 2] = .85
        self.lathe(prof, a, b - a, layer, n, wear=w)

    def pipe(self, pts, r, layer="rust", n=12, bend=2.2, flanges=True, band="iron"):
        """A pipe through corner points with round bends and flanges at its ends and straights."""
        pts = [V(p) for p in pts]; n = max(5, n // (1, 2, 3)[self.d]); path = [pts[0]]; straight = []
        for i in range(1, len(pts) - 1):
            a, c, b = pts[i - 1], pts[i], pts[i + 1]; u, w = (a - c).normalized(), (b - c).normalized(); k = min(r * bend, (a - c).length * .45, (b - c).length * .45); steps = (5, 2, 1)[self.d]
            for j in range(steps + 1): t = j / steps; path.append((c + u * k).lerp(c, t).lerp(c.lerp(c + w * k, t), t))
        path.append(pts[-1]); tang = [(path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized() for i in range(len(path))]; nrm = (V((0, 1, 0)) if abs(tang[0].y) < .9 else V((1, 0, 0))).cross(tang[0]).normalized(); rings = []; run = 0; runs = []
        for i, p in enumerate(path):
            if i: ax = tang[i - 1].cross(tang[i]); nrm = Matrix.Rotation(tang[i - 1].angle(tang[i]), 3, ax.normalized()) @ nrm if ax.length > 1e-6 else nrm; run += (p - path[i - 1]).length
            bi = tang[i].cross(nrm); rings.append([nrm * math.cos(2 * math.pi * k / n) + bi * math.sin(2 * math.pi * k / n) for k in range(n + 1)]); runs.append(run)
        turns = wrap_len(2 * math.pi * r, layer)   # v0.3.7 (F37): whole tiles round
        for i in range(len(path) - 1):
            for k in range(n): q = (rings[i][k], rings[i][k + 1], rings[i + 1][k + 1], rings[i + 1][k]); self.face([path[i] + q[0] * r, path[i] + q[1] * r, path[i + 1] + q[2] * r, path[i + 1] + q[3] * r], layer, uv=[(turns * k / n, -runs[i]), (turns * (k + 1) / n, -runs[i]), (turns * (k + 1) / n, -runs[i + 1]), (turns * k / n, -runs[i + 1])], normals=q)
        if flanges and self.d < 2:
            for i in range(len(pts) - 1):
                a, b = pts[i], pts[i + 1]; d = (b - a); ln = d.length; d.normalize(); ends = [0.04 if i == 0 else r * bend + .03, ln - (0.04 if i == len(pts) - 2 else r * bend + .03)]
                if ln > 2.4 * r * bend + .8: ends.append(ln / 2)
                for t in ends:
                    if 0 <= t <= ln: self.cyl(a + d * (t - .045), a + d * (t + .045), r * 1.24, band, n, bevel=.012)

    def rivets(self, pts, normal, r=0.035, layer="iron"):
        """Chunky rivet heads: only on the near level."""
        if self.d: return
        n = V(normal).normalized(); u = (V((0, 1, 0)) if abs(n.y) < .9 else V((1, 0, 0))).cross(n).normalized(); w = n.cross(u)
        for p in pts:
            p = V(p); a = [u * math.cos(k * math.pi / 2.5) + w * math.sin(k * math.pi / 2.5) for k in range(5)]
            for k in range(5): e, f = a[k], a[(k + 1) % 5]; self.face([p + e * r, p + f * r, p + f * r * .55 + n * r * .62, p + e * r * .55 + n * r * .62], layer, .8, normals=[e + n * .4, f + n * .4, f * .5 + n, e * .5 + n], split=False)
            self.face([p + e * r * .55 + n * r * .62 for e in a], layer, .95, normals=[e * .3 + n for e in a])

    def line(self, a, b, step, skip=0.0):
        a, b = V(a), V(b); n = max(1, round((b - a).length / step)); return [a.lerp(b, (i + .5) / n) for i in range(n)]

    # ------------------------------------------------------------------ gothic
    @staticmethod
    def lancet(cx, w, sill, spring, apex, n=7):
        """Pointed arch outline, from the left foot up over the point to the right foot."""
        h = apex - spring; hw = w / 2; R = (hw * hw + h * h) / (2 * hw); top = math.asin(min(1, h / R)); left = [V((cx - hw + R - R * math.cos(top * i / n), spring + R * math.sin(top * i / n), 0)) for i in range(n + 1)]
        return [V((cx - hw, sill, 0))] + left + [V((2 * cx - p.x, p.y, 0)) for p in reversed(left[:-1])] + [V((cx + hw, sill, 0))]

    def arch_wall(self, frame, x0, x1, y0, y1, arches, layer, depth, reveal=None, back=None, rim=None, rim_w=.16, rim_out=.07, segs=None):
        """A flat wall in the frame's XY plane (z out) with pointed recesses: arches [(cx, w, sill, spring, apex)]. segs: points in each half of
        an arch's point (v0.1.2 warrenart: fewer for buildings with many open windows); none: by level."""
        n = (7, 3, 1)[self.d] if segs is None else max(1, min(segs, (7, 3, 1)[self.d])); old = self.m; self.m = self.m @ frame; arches = sorted(arches); edges = [x0] + [x for c, w, *_ in arches for x in (c - w / 2, c + w / 2)] + [x1]; q = lambda a, b, c, d: self.face([(a, c, 0), (b, c, 0), (b, d, 0), (a, d, 0)], layer)
        for i in range(0, len(edges), 2):
            if edges[i + 1] - edges[i] > 1e-4: q(edges[i], edges[i + 1], y0, y1)
        for k, (cx, w, sill, spring, apex) in enumerate(arches):
            if sill > y0 + 1e-4: q(cx - w / 2, cx + w / 2, y0, sill)
            o = self.lancet(cx, w, sill, spring, apex, n)
            for a, b in zip(o[1:-1], o[2:-1]): self.face([a, b, (b.x, y1, 0), (a.x, y1, 0)], layer)
            for a, b in zip(o, o[1:]):
                self.face([a, b, b + V((0, 0, -depth)), a + V((0, 0, -depth))], reveal or layer, split=(b - a).length > 1)
            self.face([o[0], o[0] + V((0, 0, -depth)), o[-1] + V((0, 0, -depth)), o[-1]], reveal or layer)
            bk = back[k] if isinstance(back, (list, tuple)) else back
            if bk:
                self.face([(cx - w / 2, sill, -depth), (cx + w / 2, sill, -depth), (cx + w / 2, spring, -depth), (cx - w / 2, spring, -depth)], bk)
                tops = o[1:-1]
                for a, b in zip(tops, tops[1:]):
                    self.face([(a.x, spring, -depth), (b.x, spring, -depth), b + V((0, 0, -depth)), a + V((0, 0, -depth))], bk)
            if rim and self.d < 2: self.arch_rim(o, rim_w, rim_out, rim)
        self.m = old

    def arch_rim(self, o, w, out, layer):
        """A raised band round an arch outline, on the wall's face."""
        c = sum(o, V((0, 0, 0))) / len(o); outer = []
        for i, p in enumerate(o):
            a, b = o[max(i - 1, 0)], o[min(i + 1, len(o) - 1)]; t = (b - a).normalized(); n = V((-t.y, t.x, 0)); outer.append(p + (n if n.dot(p - c) > 0 else -n) * w)
        z = V((0, 0, out))
        for i in range(len(o) - 1): a, b, e, f = o[i], o[i + 1], outer[i], outer[i + 1]; self.face([a + z, e + z, f + z, b + z][::-1], layer, .25, split=False); self.face([e, f, f + z, e + z][::-1] if False else [f, e, e + z, f + z][::-1], layer, .5, split=False); self.face([a, b, b + z, a + z][::-1], layer, .5, split=False)

    def lamp(self, p, s=1.0, strength=1.0):
        """A caged lantern: glass, iron cap and foot, light."""
        x, y, z = p; self.lathe([(0, 0), (.10 * s, 0), (.13 * s, .05 * s), (.13 * s, .30 * s), (.10 * s, .34 * s), (0, .34 * s)], (x, y, z), (0, 1, 0), "glow", 8)
        self.lathe([(.11 * s, .30 * s), (.21 * s, .32 * s), (.18 * s, .38 * s), (.06 * s, .50 * s), (0, .54 * s)], (x, y, z), (0, 1, 0), "iron", 8, wear=[0, .9, 0, 0]); self.cyl((x, y - .06 * s, z), (x, y + .02 * s, z), .15 * s, "iron", 8)
        if self.d == 0:
            for k in range(4): a = k * math.pi / 2 + .4; self.bar((x + .145 * s * math.cos(a), y, z + .145 * s * math.sin(a)), (x + .145 * s * math.cos(a), y + .33 * s, z + .145 * s * math.sin(a)), .018 * s, .018 * s, "iron")
        self.light((x, y + .17 * s, z), strength, 4.5 * s)

    def chain(self, a, b, sag=.4, size=.16, layer="iron"):
        if self.d > 1: return
        a, b = V(a), V(b); n = max(4, round((b - a).length / (size * .8))) if self.d == 0 else 6; P = lambda t: a.lerp(b, t) + V((0, -sag * 4 * t * (1 - t), 0))
        for i in range(n):
            p, q = P(i / n), P((i + 1.12) / n);
            if self.d: self.bar(p, q, size * .4, size * .4, layer); continue
            t = (q - p).normalized(); u = t.cross(V((0, 1, 0)) if abs(t.y) < .9 else V((1, 0, 0))).normalized(); w = t.cross(u); s = (u if i % 2 else w) * size * .28
            self.bar(p + s, q + s, size * .2, size * .2, layer); self.bar(p - s, q - s, size * .2, size * .2, layer); self.bar(p - s, p + s, size * .2, size * .2, layer)


class _Under:
    def __init__(self, k, m): self.k, self.m = k, m
    def __enter__(self): self.old = self.k.m; self.k.m = self.k.m @ self.m; return self.k
    def __exit__(self, *a): self.k.m = self.old


# ------------------------------------------------------------------------------------------------ bake and file

def _dirs(n, seed=3):
    r = np.random.default_rng(seed); z = r.random(n) ** .5; a = r.random(n) * 2 * np.pi; s = np.sqrt(1 - z * z); return np.stack([s * np.cos(a), s * np.sin(a), z], 1)


def arrays(k, blockers=None):
    """Vertex array (structured as in the file) and indices, still faces first. Bakes openness and own light on the near and middle level."""
    verts, tris, polys = [], [], []
    for f in k.faces:
        b = len(verts); verts += f[0]; polys.append(list(range(b, len(verts))))
    tree = blockers or (BVHTree.FromPolygons(verts, polys) if k.d < 2 else None); D = _dirs((28, 12, 0)[k.d]); rows = []; order = sorted(range(len(k.faces)), key=lambda i: k.faces[i][5] > 0); still = 0; idx = []; seen = {}
    half = np.float16; cache = {}
    for fi in order:
        pts, layer, wear, uv, normals, part, step, soot, turn = k.faces[fi]; n = V((0, 0, 0))
        for i in range(1, len(pts) - 1): n += (pts[i] - pts[0]).cross(pts[i + 1] - pts[0])
        if n.length < 1e-10: continue
        n.normalize(); ns = normals or [n] * len(pts)
        if uv is None:
            ax = max(range(3), key=lambda i: abs(n[i])); uv = [(p.x, p.z) if ax == 1 else ((-p.z if n.x > 0 else p.z), -p.y) if ax == 0 else ((p.x if n.z > 0 else -p.x), -p.y) for p in pts]
            if turn: uv = [(-v, u) for u, v in uv]
        # v0.3.7 (F37): UVs are written as half floats; keep them small (near 0). The face moves by whole multiples of UV_SHIFT (a whole number of
        # every layer's tiles), so the picture is the same and two faces meeting at a corner still agree there
        mid = lambda c: (min(t[c] for t in uv) + max(t[c] for t in uv)) / 2; su, sv = round(mid(0) / UV_SHIFT) * UV_SHIFT, round(mid(1) / UV_SHIFT) * UV_SHIFT
        if su or sv: uv = [(t[0] - su, t[1] - sv) for t in uv]
        # tangent along +u from the first good triangle
        T = None
        for i in range(1, len(pts) - 1):
            e1, e2 = pts[i] - pts[0], pts[i + 1] - pts[0]; du1, dv1 = uv[i][0] - uv[0][0], uv[i][1] - uv[0][1]; du2, dv2 = uv[i + 1][0] - uv[0][0], uv[i + 1][1] - uv[0][1]; det = du1 * dv2 - du2 * dv1
            if abs(det) > 1e-9: T = (e1 * dv2 - e2 * dv1) / det; B = (e2 * du1 - e1 * du2) / det; break
        if T is None: T, B = n.orthogonal(), V((0, 0, 0))
        ids, blind = [], []; soots = soot if isinstance(soot, (list, tuple)) else [soot] * len(pts)   # v0.3.10 (art-field): soot may be one number a corner
        for p, m, t, soot in zip(pts, ns, uv, soots):
            tg = (T - m * T.dot(m)); tg = tg.normalized() if tg.length > 1e-6 else m.orthogonal().normalized(); hand = 1 if m.cross(tg).dot(-B) >= 0 else -1; key = (tuple(round(c, 3) for c in p), tuple(round(c, 1) for c in m), part > 0)
            if tree is not None and key not in cache:
                mid = sum(pts, V((0, 0, 0))) / len(pts); u = m.orthogonal().normalized(); w = m.cross(u)
                for pull in (0, .2, .45, .75):  # a corner buried in a neighbour says nothing about the face: look from further in
                    o = p.lerp(mid, pull) + m * .02 + n * .01; op = 0
                    for q in D:
                        d = u * q[0] + w * q[1] + m * q[2]; hit = tree.ray_cast(o, d, 2.6)
                        if hit[0] is None: op += 1 if not (d.y < 0 and o.y / -d.y < 2.6) else .35
                        else: op += min(1, hit[3] / 2.6) ** 1.5
                    if op > .10 * len(D): break
                lit = 0
                for x, y, z, s, r, _ in k.lights:
                    v = V((x, y, z)) - o; dd = v.length
                    if dd < r * 1.6:
                        v /= max(dd, 1e-4); c = max(0, m.dot(v)) * .8 + .2
                        if dd > .45 and tree.ray_cast(o, v, dd - .42)[0] is not None: c *= .06
                        lit += s * c / (1 + (dd / (r * .28)) ** 2) * max(0, 1 - (dd / (r * 1.6)) ** 2)
                cache[key] = (op / len(D), min(1, lit))
                if pull: private = cache.pop(key)
            if tree is not None and key not in cache: op, lit = private
            else: op, lit = cache.get(key, (1.0, 0.0))
            blind.append(op)
            s8 = lambda c: int(round(max(-1, min(1, c)) * 127)); u8 = lambda c: int(round(max(0, min(1, c)) * 255))
            row = struct.pack("<3f2e4b4b4B4B", *p, t[0], t[1], s8(m.x), s8(m.y), s8(m.z), 0, s8(tg.x), s8(tg.y), s8(tg.z), hand * 127, u8(lit), u8(soot), u8(op), u8(1 - wear), layer, part, int(step * 255), 0)
            if row not in seen: seen[row] = len(rows); rows.append(row)
            ids.append(seen[row])
        for i in range(1, len(ids) - 1): idx += [ids[0], ids[i], ids[i + 1]]
        if part == 0: still = len(idx)
        if sum(blind) / len(blind) < .04: k.blind = getattr(k, "blind", 0) + sum((pts[i] - pts[0]).cross(pts[i + 1] - pts[0]).length / 2 for i in range(1, len(pts) - 1))  # hidden, or inside out
    return b"".join(rows), len(rows), np.array(idx, np.uint32), still


def write(name, build, info=None):
    """Builds the three levels of a kind and writes assets/places/<name>.place. Returns the near level's kit."""
    kits = []; blob = b""; levels = []
    for d in range(3):
        k = Kit(d); build(k); v, nv, i, st = arrays(k); levels.append(dict(vertices=nv, indices=len(i), still=st)); blob += v + i.tobytes(); kits.append(k)
    k = kits[0]; P = np.array([list(p) for f in k.faces for p in f[0]]); lo, hi = P.min(0), P.max(0)
    data = dict(name=name, min=[round(float(x), 3) for x in lo], max=[round(float(x), 3) for x in hi], levels=levels, parts=[{a: ([round(float(c), 4) for c in b] if isinstance(b, list) else b) for a, b in p.items()} for p in k.parts], smokes=[[round(float(c), 3) for c in s] for s in k.smokes], lights=[[round(float(c), 3) for c in s] for s in k.lights], **(info or {}))
    if any(len(x.parts) != len(k.parts) for x in kits): raise RuntimeError(f"{name}: the levels have different parts")
    js = json.dumps(data).encode(); js += b" " * (-len(js) % 4); os.makedirs(PLACES, exist_ok=True); open(os.path.join(PLACES, name + ".place"), "wb").write(b"DPL1" + struct.pack("<I", len(js)) + js + blob)
    print(f"{name}: blind {getattr(k, 'blind', 0):.0f} m2, {[x['indices'] // 3 for x in levels]} triangles, {hi[0] - lo[0]:.1f} x {hi[1] - lo[1]:.1f} x {hi[2] - lo[2]:.1f} m, {len(k.parts)} parts", flush=True); return kits
