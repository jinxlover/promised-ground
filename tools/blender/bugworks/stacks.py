"""v0.1.2 (warrenart, plan B17 1.1-1.3 and 1.7, GAME_BIBLE 8.21): the Warrens, the bugs' storeyed buildings, their ruins, and the pieces
drawn in and on them: egg combs, young, and our flag.

    blender -b --factory-startup --python tools/blender/bugworks/stacks.py -- build [name ...] [--out DIR] [--rooms DIR]
    blender -b --factory-startup --python tools/blender/bugworks/stacks.py -- preview [name ...] --pics DIR

build    writes <name>.place (three levels) into DIR (default this repo's assets/places) and, for every Warren, its rooms file
         <name>.rooms.json into assets/places/rooms (tools/blender/rooms.py), from the same run, so the model and the rules agree.
         Then the place checks of tools/blender/check_assets.py and the rooms check. Names: the Warrens (warren_low, warren_low_2, mid,
         tall, each with its _ruin), the pieces (warren_eggs, warren_young and their _broken, our_flag); none: all of them.
preview  a working look: one Warren and its ruin, a soldier beside them, and the same cut open (not for the owner: he sees them in game).

The owner (board q76, q87): a WARREN is clearly storeyed but round and bug-made: each floor a thick bulging band with its own row of round
air holes, each band narrower than the one below, a spiral ramp inside, old dark crusted floors low and pale new ones high, A1's materials
only (turf, paste, shell, copper rib, resin, sap, black glass), never flat walls or square windows. Two of each size, never alike; their
ruins with the top floors fallen in and turf over them. Inside every floor: a hall round the ramp shaft and a ring of small round rooms off
it through throats; the ground floor's guard rooms hold the throats to the outside. The eggs and young of the bottom rooms are pieces of their
own (whole and broken), placed by the rooms file; so is our flag.

Sizes: the outside from data/battle/war.json (halfWide, height); the floors, rings and crowns from data/battle/stacks.json "looks" (art,
read only here: a change needs this script run again). Front is +Z, yaw 0. Growth order (grown.py): the lowest band is the frame, the
crown and the turf the life.
"""
import json, math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.dirname(HERE))
import grown as gr  # noqa: E402
from grown import V, grow, det, dome, tube, sweep, blob, plate, wob, rnd, SIZE  # noqa: E402
import rooms as RM  # noqa: E402  (tools/blender/rooms.py)

LOOKS = json.load(open(os.path.join(gr.ROOT, "data", "battle", "stacks.json"), encoding="utf-8"))["looks"]
FOOT, SLAB = .35, .35          # the ground floor stands on a foot this high; every floor slab is this thick
PILLAR, RAMP_IN, RAMP_OUT, SHAFT = .45, .5, 1.75, 1.8   # the ramp round its paste pillar, in the open shaft through every floor
CORE, CORE_T = 2.7, .15        # the hall's wall (middle radius, half thickness)
TAU = 2 * math.pi


class T:
    """One template: its looks row, read into fields."""
    def __init__(self, name, ruin=False):
        base = name[:-5] if name.endswith("_ruin") else name; L = LOOKS[base]; self.name = name; self.base = base; self.ruin = ruin
        self.n = int(L["floors"]); self.fh = L["floorHeight"]; self.foot = L["foot"]; self.taper = L["taper"]; self.bulge = L["bulge"]; self.wall = L["wall"]
        self.crown = L["crown"]; self.seed = int(L["seed"]); self.lobes = int(L["lobes"]); self.throats = int(L["throats"]); self.holes = int(L["holes"])
        self.rings = [int(x) for x in L["rings"].split(",")]; self.keep = int(L["ruinKeep"]); self.turn = L["turn"]
        self.floors = self.keep if ruin else self.n


def fy(t, f): return FOOT + f * t.fh
def band(t, f): return (-.4 if f == 0 else fy(t, f) - SLAB), fy(t, f + 1) - SLAB
def rb(t, f): return t.foot * (1 - t.taper * f)


def R(t, f, a, y, side):
    """Radius of band f's outer (side 1) or inner (side -1) face at angle a, height y: a bulging band, lumpy outside."""
    lo, hi = band(t, f); s = min(1.0, max(0.0, (y - lo) / (hi - lo))); r = rb(t, f) * (1 + t.bulge * math.sin(math.pi * s) ** .7)
    if side > 0:   # lumpy, and packed in cells about two metres across: bug-made, never a turned wall
        cells = max(8, int(round(TAU * rb(t, f) / 2.2)))
        return r * (1 + .032 * wob(t.seed * 7 + f, math.cos(a) * 2.3, math.sin(a) * 2.3, y * .5) + .02 * math.sin(cells * a + 1.7 * f + t.seed) * math.sin(math.pi * s) ** .5)
    return r - t.wall


def P(t, f, a, y, side, r=None):
    r = R(t, f, a, y, side) if r is None else r; return V((math.cos(a) * r, y, math.sin(a) * r))


def N(t, f, a, y, side):
    e = .06; d = (R(t, f, a, y + e, side) - R(t, f, a, y - e, side)) / (2 * e); n = V((math.cos(a), -d, math.sin(a))).normalized(); return n if side > 0 else -n


def poly(k, pts, nrm, layer, uv=None, want=None):
    """A face of any number of corners, turned to face `want` (else its normals' way), with smooth normals and uv in metres."""
    pts = [V(p) for p in pts]; fn = V((0, 0, 0))
    for i in range(1, len(pts) - 1): fn += (pts[i] - pts[0]).cross(pts[i + 1] - pts[0])
    if fn.length < 1e-7: return
    w = V(want) if want is not None else sum(nrm, V((0, 0, 0)))
    nrm = [V(n) for n in nrm]
    if uv is None:
        ax = max(range(3), key=lambda i: abs(fn[i])); uv = [(p.x, p.z) if ax == 1 else (p.z, -p.y) if ax == 0 else (p.x, -p.y) for p in pts]
    if fn.dot(w) < 0: pts, nrm, uv = pts[::-1], nrm[::-1], uv[::-1]
    k.face(pts, layer, 0.0, uv=list(uv), normals=nrm)


def layer_of(t, f, inner=False):
    """Old floors low are dark and crusted (shell), new ones high pale (paste); the insides are dark shell."""
    if inner: return "shell"
    return "shell" if f < max(1, t.n * .4) else "paste"


def g_of(t, f, extra=0.0): return min(.95, .05 + .55 * f / max(1, t.n - 1) + extra)


# ------------------------------------------------------------------------------------------------ a band with holes

class Band:
    """One storey's outer wall: a grid round the axis, columns in angle, rows in height; some cells are air holes, some throats."""

    def __init__(self, k, t, f, a0):
        self.k, self.t, self.f = k, t, f; lo, hi = band(t, f); y = fy(t, f); self.lo, self.hi = lo, hi
        self.rref = rb(t, f) * 1.04; self.nc = max(12, int(round(TAU * self.rref / (1.25 if k.d == 0 else 3.6)))); self.a0 = a0
        self.rows = [lo, y + .05, y + .9, y + 1.45, y + 2.0, y + 2.95]
        up = hi - (y + 2.95); m = max(1, int(round(up / (.8 if k.d == 0 else 3.0))))
        self.rows += [y + 2.95 + up * (i + 1) / m for i in range(m)]
        self.cells = {}   # column -> ("hole", r) or ("throat", first column) for the throat's columns

    def ang(self, c): return self.a0 + TAU * c / self.nc
    def mid(self, c): return self.a0 + TAU * (c + .5) / self.nc

    def col_at(self, a): return int(math.floor(((a - self.a0) % TAU) / TAU * self.nc)) % self.nc

    def hole(self, c, r): self.cells[c % self.nc] = ("hole", r)

    def throat(self, c):
        for i in range(3): self.cells[(c + i) % self.nc] = ("throat", c % self.nc)

    def free(self, c, span=1):
        return all((c + i) % self.nc not in self.cells for i in range(-1, span + 1))

    def maps(self, side, layer):
        """v0.3.7 (F38): the texture round the band (its angle times its radius, the full turn a whole number of tiles) and up it (the distance
        along the bulging wall from the band's foot, not the height, so the bulge's foot is not stretched)."""
        t, f = self.t, self.f; r = self.rref if side > 0 else self.rref - t.wall; self.wu = gr.kit.wrap_len(TAU * r, layer) / TAU
        n = 64; ys = [self.lo + (self.hi - self.lo) * i / n for i in range(n + 1)]
        def r0(y): s = min(1.0, max(0.0, (y - self.lo) / (self.hi - self.lo))); return rb(t, f) * (1 + t.bulge * math.sin(math.pi * s) ** .7)
        acc = [0.0]
        for i in range(n): acc.append(acc[-1] + math.hypot(ys[i + 1] - ys[i], r0(ys[i + 1]) - r0(ys[i])))
        def up(y):
            q = (y - self.lo) / (self.hi - self.lo) * n
            if q <= 0: return q / n * (self.hi - self.lo)
            if q >= n: return acc[-1] + (q - n) / n * (self.hi - self.lo)
            i = int(q); return acc[i] + (acc[i + 1] - acc[i]) * (q - i)
        self.up = up

    def uv(self, a, y): return (a * self.wu, -self.up(y))

    def build(self, side, layer, g):
        k, t, f, rows = self.k, self.t, self.f, self.rows; self.maps(side, layer)
        def pt(a, y): return P(t, f, a, y, side)
        def nm(a, y): return N(t, f, a, y, side)
        uv = self.uv
        for c in range(self.nc):
            a0, a1, am = self.ang(c), self.ang(c + 1), self.mid(c); cell = self.cells.get(c)
            for j in range(len(rows) - 1):
                if cell and cell[0] == "throat" and 1 <= j <= 4: continue
                if cell and cell[0] == "hole" and j in (2, 3): continue
                y0, y1 = rows[j], rows[j + 1]; q = [(a0, y0), (a1, y0), (a1, y1), (a0, y1)]
                if cell and ((cell[0] == "hole" and j == 1) or (cell[0] == "throat" and j == 0)): q = [(a0, y0), (a1, y0), (a1, y1), (am, y1), (a0, y1)]
                if cell and ((cell[0] == "hole" and j == 4) or (cell[0] == "throat" and j == 5)): q = [(a0, y0), (am, y0), (a1, y0), (a1, y1), (a0, y1)]
                grow(k, g + .02 * j / len(rows)); poly(k, [pt(*p) for p in q], [nm(*p) for p in q], layer, [uv(*p) for p in q])   # v0.3.7 (F14): turf grows on it as lumps (lichen), never whole cells
        for c, cell in self.cells.items():
            if cell[0] == "hole": self.patch(side, [c], 2, 4, self.rows[3], cell[1], cell[1], layer, g)
            elif cell[1] == c: self.patch(side, [c, c + 1, c + 2], 1, 5, fy(t, f) + 1.45, 1.3, 1.4, layer, g)

    def perimeter(self, cols, j0, j1):
        """The cell's edge as grid points (angle, height), counter-clockwise: bottom left to right with each column's middle, up the right
        side, top right to left, down the left side."""
        r = self.rows; out = []
        for c in cols: out += [(self.ang(c), r[j0]), (self.mid(c), r[j0])]
        out.append((self.ang(cols[-1] + 1), r[j0])); out += [(self.ang(cols[-1] + 1), r[j]) for j in range(j0 + 1, j1)]
        for c in reversed(cols): out += [(self.ang(c + 1), r[j1]), (self.mid(c), r[j1])]
        out.append((self.ang(cols[0]), r[j1])); out += [(self.ang(cols[0]), r[j]) for j in range(j1 - 1, j0, -1)]
        return out

    def circle(self, cols, yc, rx, ry):
        """The opening's middle (angle, height) and its points under each perimeter point."""
        ac = (self.ang(cols[0]) + self.ang(cols[-1] + 1)) / 2; per = self.perimeter(cols, *self.span(cols)); out = []
        for a, y in per:
            th = math.atan2((y - yc) / ry, (a - ac) * self.rref / rx); out.append((ac + rx * math.cos(th) / self.rref, yc + ry * math.sin(th)))
        return ac, per, out

    def span(self, cols): return (2, 4) if self.cells[cols[0] % self.nc][0] == "hole" else (1, 5)

    def patch(self, side, cols, j0, j1, yc, rx, ry, layer, g):
        k, t, f = self.k, self.t, self.f; ac, per, ring = self.circle(cols, yc, rx, ry)
        grow(k, g + .05)
        for i in range(len(per)):
            a, b = per[i], per[(i + 1) % len(per)]; c, d = ring[(i + 1) % len(ring)], ring[i]; q = [a, b, c, d]
            poly(k, [P(t, f, *p, side) for p in q], [N(t, f, *p, side) for p in q], layer, [self.uv(*p) for p in q])
        if side < 0: return
        # the reveal through the wall's thickness, and a resin rim on the outside
        mid = V((math.cos(ac) * (R(t, f, ac, yc, 1) + R(t, f, ac, yc, -1)) / 2, yc, math.sin(ac) * (R(t, f, ac, yc, 1) + R(t, f, ac, yc, -1)) / 2))
        grow(k, g + .08)
        for i in range(len(ring)):
            a, b = ring[i], ring[(i + 1) % len(ring)]; q = [P(t, f, *a, 1), P(t, f, *b, 1), P(t, f, *b, -1), P(t, f, *a, -1)]
            n = [(V((math.cos(p[0]) * 0, 0, 0)) + mid - P(t, f, *p, 1)).normalized() for p in (a, b, b, a)]
            poly(k, q, n, "shell" if side > 0 and f < 2 else layer, [(i * .3, 0), ((i + 1) * .3, 0), ((i + 1) * .3, -t.wall), (i * .3, -t.wall)], want=sum((mid - x for x in q), V((0, 0, 0))))
        if k.d == 2: return
        grow(k, min(.95, g + .25), 0)   # the resin rim: a smooth round lip over the opening's edge, a little uneven
        m = det(k, 14, 8); lip = .1 if rx < 1 else .16; rings = []
        for sc, off in ((.9, .02), (1.12, lip), (1.38 if rx < 1 else 1.25, .0)):
            rings.append([])
            for i in range(m):
                th = TAU * i / m; e = 1 + .06 * math.sin(3 * th + f + ac * 5); p = (ac + rx * sc * e * math.cos(th) / self.rref, yc + ry * sc * e * math.sin(th))
                rings[-1].append((P(t, f, *p, 1) + N(t, f, *p, 1) * off, N(t, f, *p, 1)))
        for A, B in ((rings[0], rings[1]), (rings[1], rings[2])):
            for i in range(m):
                j = (i + 1) % m; poly(k, [A[i][0], A[j][0], B[j][0], B[i][0]], [A[i][1], A[j][1], B[j][1], B[i][1]], "resin", want=A[i][1])


# ------------------------------------------------------------------------------------------------ inside: floors, the hall's wall, partitions, the ramp

def slab(k, t, f, top_only=False):
    """Floor f: its top where the room stands; under it the ceiling of the floor below; the ramp's shaft open through it (not the ground floor)."""
    na = 40 if k.d == 0 else 12; y = fy(t, f); r0 = 0.0 if f == 0 else SHAFT; g = g_of(t, f, -.03); lay = "shell" if f < 2 else "paste"
    def ring(y_, ff, side_y):
        out = []
        for i in range(na + 1):
            a = TAU * i / na; ro = R(t, ff, a, y_, -1) + .12; out.append([V((math.cos(a) * r, y_, math.sin(a) * r)) for r in ((r0, (r0 + ro) / 2, ro) if r0 > 0 else (max(.01, ro * .35), ro * .7, ro))])
        return out
    grow(k, g)
    for y_, ff, up in ((y, f, 1),) + (() if f == 0 or top_only else ((y - SLAB, f - 1, -1),)):
        g_ = ring(y_, ff, up)
        for i in range(na):
            for j in range(2):
                q = [g_[i][j], g_[i + 1][j], g_[i + 1][j + 1], g_[i][j + 1]]; poly(k, q, [V((0, up, 0))] * 4, lay, want=(0, up, 0))
        if f == 0 and up > 0:   # the ground floor's middle, under the ramp
            c = V((0, y, 0));
            for i in range(na): poly(k, [c, g_[i][0], g_[i + 1][0]], [V((0, 1, 0))] * 3, lay, want=(0, 1, 0))
    if f > 0 and k.d < 2:   # the shaft's edge
        for i in range(na):
            a, b = TAU * i / na, TAU * (i + 1) / na; q = [V((math.cos(a) * SHAFT, y, math.sin(a) * SHAFT)), V((math.cos(b) * SHAFT, y, math.sin(b) * SHAFT)), V((math.cos(b) * SHAFT, y - SLAB, math.sin(b) * SHAFT)), V((math.cos(a) * SHAFT, y - SLAB, math.sin(a) * SHAFT))]
            poly(k, q, [-V((math.cos(x), 0, math.sin(x))) for x in (a, b, b, a)], lay, want=-V((math.cos(a), 0, math.sin(a))))


def ceiling(k, t, f):
    """The top floor's ceiling under the crown (living Warrens only)."""
    na = det(k, 36, 10); y = fy(t, f + 1) - SLAB; c = V((0, y, 0)); grow(k, g_of(t, f, .05))
    for i in range(na):
        a, b = TAU * i / na, TAU * (i + 1) / na; ra, rb_ = R(t, f, a, y, -1) + .1, R(t, f, b, y, -1) + .1
        poly(k, [c, V((math.cos(a) * ra, y, math.sin(a) * ra)), V((math.cos(b) * rb_, y, math.sin(b) * rb_))], [V((0, -1, 0))] * 3, "shell", want=(0, -1, 0))


class Core:
    """The hall's round wall on one floor, with a throat into each ring room."""

    def __init__(self, k, t, f, a0):
        self.k, self.t, self.f = k, t, f; y = fy(t, f); self.top = fy(t, f + 1) - SLAB
        self.nc = max(12 if k.d == 0 else 9, int(round(TAU * CORE / (.85 if k.d == 0 else 1.9)))); self.a0 = a0; self.rows = [y, y + 1.45, y + 2.95, self.top]; self.throats = set()

    def ang(self, c): return self.a0 + TAU * c / self.nc
    def col_at(self, a): return int(round(((a - self.a0) % TAU) / TAU * self.nc - 1.5)) % self.nc
    def add(self, c): self.throats.add(c % self.nc)
    def taken(self, c): return any(((c - s) % self.nc) < 3 for s in self.throats)

    def build(self):
        k, t, f = self.k, self.t, self.f; g = g_of(t, f, .02); lay = "paste"
        for side, r in ((1, CORE + CORE_T), (-1, CORE - CORE_T)):
            wu = gr.kit.wrap_len(TAU * r, lay) / TAU   # v0.3.7: a whole number of tiles round (no seam)
            def p(a, y): return V((math.cos(a) * r, y, math.sin(a) * r))
            def n(a, y): return V((math.cos(a) * side, 0, math.sin(a) * side))
            grow(k, g)
            for c in range(self.nc):
                a0, a1, am = self.ang(c), self.ang(c + 1), (self.ang(c) + self.ang(c + 1)) / 2; th = self.taken(c)
                for j in range(3):
                    if th and j < 2: continue
                    q = [(a0, self.rows[j]), (a1, self.rows[j]), (a1, self.rows[j + 1]), (a0, self.rows[j + 1])]
                    if th and j == 2: q = [(a0, self.rows[2]), (am, self.rows[2]), (a1, self.rows[2]), (a1, self.rows[3]), (a0, self.rows[3])]
                    poly(k, [p(*x) for x in q], [n(*x) for x in q], lay, [(x[0] * wu, -x[1]) for x in q])
            for s in self.throats:
                per, ring = self.edge(s, r); grow(k, g + .04)
                for i in range(len(per)):
                    q = [per[i], per[(i + 1) % len(per)], ring[(i + 1) % len(ring)], ring[i]]; poly(k, [p(*x) for x in q], [n(*x) for x in q], lay, [(x[0] * wu, -x[1]) for x in q])
        for s in self.throats:   # the reveal, rimmed in resin on the room side
            pa, ia = self.edge(s, CORE + CORE_T); pb, ib = self.edge(s, CORE - CORE_T); ac = self.ang(s) + 1.5 * TAU / self.nc; yc = self.rows[1]; grow(k, g + .1)
            for i in range(len(ia)):
                j = (i + 1) % len(ia); A, B = ia[i], ia[j]
                q = [V((math.cos(A[0]) * (CORE + CORE_T), A[1], math.sin(A[0]) * (CORE + CORE_T))), V((math.cos(B[0]) * (CORE + CORE_T), B[1], math.sin(B[0]) * (CORE + CORE_T))),
                     V((math.cos(B[0]) * (CORE - CORE_T), B[1], math.sin(B[0]) * (CORE - CORE_T))), V((math.cos(A[0]) * (CORE - CORE_T), A[1], math.sin(A[0]) * (CORE - CORE_T)))]
                mid = V((math.cos(ac) * CORE, yc, math.sin(ac) * CORE)); poly(k, q, [(mid - x).normalized() for x in q], "resin" if k.d == 0 else lay, want=sum((mid - x for x in q), V((0, 0, 0))))

    def edge(self, s, r):
        """The throat cell's edge (angle, height), counter-clockwise, and the oval opening's points under it."""
        rows = self.rows; mid = lambda c: (self.ang(c) + self.ang(c + 1)) / 2; per = []
        for c in (s, s + 1, s + 2): per += [(self.ang(c), rows[0]), (mid(c), rows[0])]
        per += [(self.ang(s + 3), rows[0]), (self.ang(s + 3), rows[1])]
        for c in (s + 2, s + 1, s): per += [(self.ang(c + 1), rows[2]), (mid(c), rows[2])]
        per += [(self.ang(s), rows[2]), (self.ang(s), rows[1])]
        ac = (self.ang(s) + self.ang(s + 3)) / 2; yc = rows[1]; rx, ry = 1.05, 1.42; ring = []
        for a, y in per:
            th = math.atan2((y - yc) / ry, (a - ac) * r / rx); ring.append((ac + rx * math.cos(th) / r, yc + ry * math.sin(th)))
        return per, ring


def partition(k, t, f, a):
    """A wall between two ring rooms, from the hall's wall out into the outer wall."""
    y0, y1 = fy(t, f), fy(t, f + 1) - SLAB; tg = V((-math.sin(a), 0, math.cos(a))); out = V((math.cos(a), 0, math.sin(a))); g = g_of(t, f, .01); rows = [y0, (y0 + y1) / 2, y1]; grow(k, g)
    for s in (1, -1):
        for j in range(2):
            ya, yb = rows[j], rows[j + 1]; ra, rbb = R(t, f, a, ya, -1) + .08, R(t, f, a, yb, -1) + .08; r0 = CORE + CORE_T - .02
            q = [out * r0 + tg * (.15 * s) + V((0, ya, 0)), out * ra + tg * (.15 * s) + V((0, ya, 0)), out * rbb + tg * (.15 * s) + V((0, yb, 0)), out * r0 + tg * (.15 * s) + V((0, yb, 0))]
            poly(k, q, [tg * s] * 4, "paste" if f >= 2 else "shell", want=tg * s)


def ramp(k, t, floors):
    """The spiral ramp up the shaft, one turn a floor, round a pillar of paste; one helix from the ground floor to the top."""
    if floors < 2: return
    n = (18 if k.d == 0 else 6) * (floors - 1); y0 = fy(t, 0); a0 = t.turn; g = g_of(t, 0, .02)
    tube(k, (0, 0, 0), (0, fy(t, floors) - SLAB, 0), PILLAR, PILLAR * .9, "paste", seed=t.seed, courses=max(3, floors * 3), n=det(k, 10, 6), g0=g, g1=g_of(t, floors - 1), lip=False, inner=0)
    def at(i, r, dy=0.0): s = i / n * (floors - 1); a = a0 + TAU * s; return V((math.cos(a) * r, y0 + t.fh * s + dy, math.sin(a) * r))
    for i in range(n):
        grow(k, g + .5 * i / n)
        poly(k, [at(i, RAMP_IN), at(i, RAMP_OUT), at(i + 1, RAMP_OUT), at(i + 1, RAMP_IN)], [V((0, 1, 0))] * 4, "paste", want=(0, 1, 0))
        poly(k, [at(i, RAMP_IN, -.3), at(i, RAMP_OUT, -.3), at(i + 1, RAMP_OUT, -.3), at(i + 1, RAMP_IN, -.3)], [V((0, -1, 0))] * 4, "shell", want=(0, -1, 0))
        o = at(i, RAMP_OUT) - V((0, at(i, RAMP_OUT).y, 0)); poly(k, [at(i, RAMP_OUT), at(i + 1, RAMP_OUT), at(i + 1, RAMP_OUT, -.3), at(i, RAMP_OUT, -.3)], [o.normalized()] * 4, "paste", want=o)
    if k.d == 0:   # a resin lip along the ramp's open edge
        sweep(k, [at(i, RAMP_OUT - .05, .08) for i in range(0, n + 1, 2)], .07, .07, "resin", n=4, g0=g + .3, g1=g + .5)


# ------------------------------------------------------------------------------------------------ the rooms and what is in them

def room_kinds(t, f, n):
    """What each ring room on floor f is for (B17 1.3): the ground floor guards its throats, keeps the eggs and young and the larder;
    the next floor the stores; above, the sleepers."""
    if f == 0: return (["guard"] * t.throats + ["nursery", "nursery", "larder", "store", "nursery"])[:n]
    if f == 1 and t.n > 2: return (["larder", "store", "rest", "store", "rest"])[:n]
    if f == t.n - 1 and t.n >= 5: return (["rest", "guard", "rest", "rest"])[:n]
    return ["rest"] * n


def dress(k, t, f, kind, am, a_lo, a_hi, rin, r0=None):
    """What the room was for, drawn in it (near level only): sealed pots, stacked slabs, sleeping hollows, the nursery's warm floor."""
    if k.d: return
    y = fy(t, f); g = g_of(t, f, .3); r = ((r0 or CORE) + rin) / 2 + .3; P_ = lambda a, rr, dy=0.0: (math.cos(a) * rr, y + dy, math.sin(a) * rr)
    if kind == "larder":
        for i in range(3): a = a_lo + (a_hi - a_lo) * (i + 1) / 4; blob(k, P_(a, rin - .45, .45), .38, .5, .38, "resin" if i % 2 else "paste", g=g, n=8, seed=t.seed + i, yaw=a)
    elif kind == "store":
        for i in range(3): a = a_lo + (a_hi - a_lo) * (.3 + .2 * i); blob(k, P_(a, rin - .7, .1 + .17 * i), .6, .09, .4, "shell", g=g, n=6, seed=t.seed + 60 + i, lump=.08, yaw=a)   # v0.3.7: stacked slabs, rounded (nothing square)
    elif kind == "rest":
        for i in range(2): a = a_lo + (a_hi - a_lo) * (.3 + .4 * i); blob(k, P_(a, r, .02), .75, .14, .55, "paste", g=g, n=8, seed=t.seed + 9 + i, yaw=a)
    elif kind == "nursery":
        grow(k, g); c = V(P_(am, r, .03)); na = 10
        for i in range(na): a, b = TAU * i / na, TAU * (i + 1) / na; poly(k, [c, c + V((math.cos(a) * .9, 0, math.sin(a) * .9)), c + V((math.cos(b) * .9, 0, math.sin(b) * .9))], [V((0, 1, 0))] * 3, "sap", want=(0, 1, 0))
    elif kind == "guard":
        a = a_lo + (a_hi - a_lo) * .25; blob(k, P_(a, rin - .6, .25), .9, .3, .45, "shell", g=g, n=8, seed=t.seed + 21, yaw=a)


def sector(t, f, a_lo, a_hi, rin):
    """A ring room's outline (x, z) round its arc, from the hall's wall to the outer wall."""
    r0 = CORE + CORE_T + .1; r1 = rin - .1; n = 3
    return [(math.cos(a_lo + (a_hi - a_lo) * i / n) * r1, math.sin(a_lo + (a_hi - a_lo) * i / n) * r1) for i in range(n + 1)] + \
           [(math.cos(a_hi - (a_hi - a_lo) * i / n) * r0, math.sin(a_hi - (a_hi - a_lo) * i / n) * r0) for i in range(n + 1)]


# ------------------------------------------------------------------------------------------------ the Warren

def warren(k, t):
    M = RM.at(k); n = t.floors; living = not t.ruin
    if k.d == 2: return far(k, t)
    for f in range(t.n): M.floor(fy(t, f)) if f < n else None
    halls = []; bands = []; flags_done = False
    for f in range(n):
        y = fy(t, f); nr = t.rings[f]; a_start = t.turn + .7 + .9 * rnd(t.seed, f); bnd = Band(k, t, f, a_start + .05); core = Core(k, t, f, a_start - .3)
        # the hall round the ramp, then the ring rooms
        hall = M.room("hall", f, (0, y, 0), [(math.cos(TAU * i / 8) * (CORE - CORE_T - .1), math.sin(TAU * i / 8) * (CORE - CORE_T - .1)) for i in range(8)]); halls.append(hall)
        for i in range(3):
            a = t.turn + TAU * (i + .5) / 3 + .4; M.slot(hall, (math.cos(a) * 2.2, y, math.sin(a) * 2.2), a + math.pi / 2, "door")
        if f > 0: M.stair(halls[f - 1], hall, [(math.cos(t.turn) * 1.1, fy(t, f - 1), math.sin(t.turn) * 1.1), (math.cos(t.turn + math.pi) * 1.1, y - t.fh / 2, math.sin(t.turn + math.pi) * 1.1), (math.cos(t.turn) * 1.1, y, math.sin(t.turn) * 1.1)])
        kinds = room_kinds(t, f, nr); fallen = fallen_rooms(t, f, nr)
        bounds = [a_start + TAU * i / nr + (.12 * wob(t.seed + f, i) if i else 0) for i in range(nr)] + [a_start + TAU]
        for i in range(nr):
            a_lo, a_hi = bounds[i], bounds[i + 1]; am = (a_lo + a_hi) / 2; rin = min(R(t, f, a, y + 1.5, -1) for a in (a_lo, am, a_hi))
            if f < n: partition(k, t, f, a_lo)
            cc = core.col_at(am)
            for _ in range(core.nc):
                if not (core.taken(cc) or core.taken(cc + 1) or core.taken(cc + 2)): break
                cc += 1
            if i in fallen:   # a ruin's fallen room: rubble fills it, the throat is choked
                heap(k, t, f, am, (CORE + rin) / 2, a_hi - a_lo); core.add(cc); continue
            core.add(cc); kind = kinds[i]; ac = core.ang(cc) + 1.5 * TAU / core.nc
            ri = M.room(kind if living or kind != "nursery" else "rest", f, ((math.cos(am) * (CORE + rin) / 2), y, math.sin(am) * (CORE + rin) / 2), sector(t, f, a_lo, a_hi, rin))
            M.door(ri, hall, (math.cos(ac) * CORE, y, math.sin(ac) * CORE), 2.1, 2.8, True)
            for s in (-1, 1):   # cover either side of the throat, inside the room
                a = ac + s * .75 / (CORE + .9); M.slot(ri, (math.cos(a) * (CORE + .9), y, math.sin(a) * (CORE + .9)), a + math.pi, "door")
            for s in (a_lo + .55 / rin, a_hi - .55 / rin):   # the far corners
                M.slot(ri, (math.cos(s) * (rin - .6), y, math.sin(s) * (rin - .6)), s + math.pi, "corner")
            # the way out of a guard room on the ground floor
            if f == 0 and kind == "guard":
                c = bnd.col_at(am) - 1
                bnd.throat(c); a_out = bnd.mid(c + 1); ro = (R(t, 0, a_out, y + 1.4, 1) + R(t, 0, a_out, y + 1.4, -1)) / 2
                M.door(ri, -1, (math.cos(a_out) * ro, y, math.sin(a_out) * ro), 2.6, 2.8, True)
            # air holes along its arc, never on a partition
            want = t.holes + (1 if (i + f + t.seed) % 3 == 0 and a_hi - a_lo > 1.2 else 0); placed = 0; c0, c1 = bnd.col_at(a_lo) + 1, bnd.col_at(a_hi) - 1
            span = (c1 - c0) % bnd.nc
            for q in range(want):
                if span < 1: break
                c = (c0 + int(round(span * (q + .5) / want))) % bnd.nc
                if not bnd.free(c): c = (c + 1) % bnd.nc
                if not bnd.free(c) or (c - c0) % bnd.nc > span: continue
                rh = .4 + .09 * rnd(t.seed + f, c); bnd.hole(c, rh); placed += 1; a = bnd.mid(c); yc = bnd.rows[3]
                rw = (R(t, f, a, yc, 1) + R(t, f, a, yc, -1)) / 2; ro_ = R(t, f, a, y, -1)
                M.window(ri, (math.cos(a) * rw, yc, math.sin(a) * rw), (math.cos(a), math.sin(a)), yc - rh - y, 55, stand=(math.cos(a) * (ro_ - .7), y, math.sin(a) * (ro_ - .7)))
                if f == n - 1 and len(M.flags) < 3 and q == 0 and i % 2 == 0: M.flag((math.cos(a) * rw, yc - rh, math.sin(a) * rw), (math.cos(a), math.sin(a)), "window")
            if placed == 0: M.slot(ri, ((math.cos(am) * (rin - .7)), y, math.sin(am) * (rin - .7)), am + math.pi, "corner")
            if living and kind == "nursery" and f == 0:   # eggs and young (pieces of their own, B17 q81)
                for e, piece in enumerate(("warren_eggs", "warren_young", "warren_eggs")):
                    a = a_lo + (a_hi - a_lo) * (.25 + .25 * e); rr = (CORE + rin) / 2 + (.5 if e != 1 else -.2)
                    M.egg(ri, (math.cos(a) * rr, y, math.sin(a) * rr), a + math.pi / 2, piece); M.slot(ri, (math.cos(a) * (rr - .9), y, math.sin(a) * (rr - .9)), a, "egg")
            dress(k, t, f, kind, am, a_lo, a_hi, rin)
        bands.append(bnd); core.build(); slab(k, t, f)
        if living or f < n - 1: pass
        bnd.build(1, layer_of(t, f), g_of(t, f)); bnd.build(-1, layer_of(t, f, True), g_of(t, f))
        if f + 1 < n: ledge(k, t, f)
    lichen(k, t, bands)   # v0.3.7 (F14): the turf on the old low bands, as soft lumps
    ramp(k, t, n)
    if living:
        ceiling(k, t, n - 1); ledge(k, t, n - 1, crown=True); crown(k, t)
        M.flag((0, fy(t, n) - SLAB + t.crown + .2, 0), (0, 1), "top")
    else:
        rim(k, t, n); M.flag((0, fy(t, n) - SLAB + .4, rb(t, n) * .9), (0, 1), "top")
    foot(k, t)


def fallen_rooms(t, f, nr):
    """A ruin loses some rooms to the fall: the top kept floor most, one more low down on a tall one."""
    if not t.ruin: return set()
    if f == t.floors - 1: return {1, nr - 1} if nr >= 4 and t.floors > 1 else {1}
    if f == 0 and t.n >= 5: return {nr - 1}
    return set()


def heap(k, t, f, am, rr, arc):
    """Fallen shell and paste filling a room of a ruin, turf growing on it."""
    y = fy(t, f); g = g_of(t, f, .2)
    for i in range(det(k, 7, 3)):
        a = am + arc * (rnd(t.seed + f, i) - .5) * .7; r = rr + 1.2 * (rnd(t.seed, i + 9) - .5)
        blob(k, (math.cos(a) * r, y + .3 + .6 * rnd(f, i), math.sin(a) * r), .9, .55, .7, "shell" if i % 3 else "paste", g=g, n=7, seed=t.seed + i, yaw=a)
    blob(k, (math.cos(am) * rr, y + 1.0, math.sin(am) * rr), 1.3, .55, 1.1, "turf", g=.9, n=8, seed=t.seed + 40, yaw=am)


def ledge(k, t, f, crown=False):
    """The shelf where a band meets the one above: a band's outer face steps in; it reads as a storey from far off."""
    y = band(t, f)[1]; na = 48 if k.d == 0 else 12; g = g_of(t, f, .1); lay = layer_of(t, f)
    r_top = lambda a: R(t, f, a, y, 1) + .06
    r_in = (lambda a: rb(t, f) * .55) if crown else (lambda a: R(t, f + 1, a, y, 1) - .1)
    grow(k, g)
    for i in range(na):
        a, b = TAU * i / na, TAU * (i + 1) / na; yy = y + .02
        q = [V((math.cos(a) * r_in(a), yy + .08, math.sin(a) * r_in(a))), V((math.cos(b) * r_in(b), yy + .08, math.sin(b) * r_in(b))), V((math.cos(b) * r_top(b), yy, math.sin(b) * r_top(b))), V((math.cos(a) * r_top(a), yy, math.sin(a) * r_top(a)))]
        poly(k, q, [V((0, 1, 0))] * 4, lay, want=(0, 1, 0))
        if k.d == 0:   # a rolled lip on the band's top edge
            q2 = [V((math.cos(a) * r_top(a), yy, math.sin(a) * r_top(a))), V((math.cos(b) * r_top(b), yy, math.sin(b) * r_top(b))), V((math.cos(b) * (r_top(b) + .08), yy - .22, math.sin(b) * (r_top(b) + .08))), V((math.cos(a) * (r_top(a) + .08), yy - .22, math.sin(a) * (r_top(a) + .08)))]
            poly(k, q2, [V((math.cos(x), .5, math.sin(x))) for x in (a, b, b, a)], lay, want=V((math.cos(a), .4, math.sin(a))))


def crown(k, t):
    """The newest work on top: a pale dome (two lobes on some), breathing chimneys with their mist and the faint night glow."""
    f = t.n - 1; y = fy(t, t.n) - SLAB; r = rb(t, f) * .96; g0 = .78
    dome(k, (0, y - .1, 0), r, r * .97, t.crown, "paste", seed=t.seed + 3, lump=.06, n=det(k, 30, 10), rings=det(k, 6, 3), g0=g0, g1=.9)
    if t.lobes > 1:
        for i in range(t.lobes - 1):
            a = t.turn + 2.2 * (i + 1); c = (math.cos(a) * r * .45, y + t.crown * .45, math.sin(a) * r * .45); dome(k, c, r * .42, r * .4, t.crown * .62, "paste", seed=t.seed + 30 + i, lump=.07, n=det(k, 16, 8), rings=det(k, 4, 2), g0=.85, g1=.92)
    for i in range(2 + (t.lobes > 1)):
        a = t.turn + 1.1 + 2.3 * i; rr = r * (.3 + .25 * (i % 2)); hy = y + t.crown * math.sqrt(max(0, 1 - (rr / r) ** 2)) - .3; hgt = .9 + .5 * rnd(t.seed, i)
        tube(k, (math.cos(a) * rr, hy, math.sin(a) * rr), (math.cos(a) * rr * 1.05, hy + hgt, math.sin(a) * rr * 1.05), .42, .28, "paste", seed=t.seed + 50 + i, courses=2, n=det(k, 9, 6), g0=.86, g1=.95, inner=.4)
        if k.d == 0: k.smoke((math.cos(a) * rr * 1.05, hy + hgt, math.sin(a) * rr * 1.05), .3, .5)
    if k.d == 0:   # faint copper only where a Psybug rests: a single rib up the crown on the tall ones
        if t.n >= 5: sweep(k, [(math.cos(t.turn) * r * (1 - s * .7), y + t.crown * math.sin(s * math.pi / 2) * .98, math.sin(t.turn) * r * (1 - s * .7)) for s in (0, .35, .7, .95)], .08, .04, "copperrib", n=4, g0=.9, g1=.95, opt=2)


def rim(k, t, n):
    """A ruin's broken top: the lowest part of the fallen band still standing, ragged, turf over the breaks."""
    f = n; lo = band(t, n - 1)[1]; na = det(k, 40, 14); g = .7
    hts = [lo + .15 + 1.9 * max(0, wob(t.seed * 3, math.cos(TAU * i / na) * 1.7, math.sin(TAU * i / na) * 1.7)) ** 1.4 + (.5 if (i * 7 + t.seed) % 5 == 0 else 0) for i in range(na)]
    def r_(a, side): return R(t, n - 1, a, lo, side)
    grow(k, g)
    for i in range(na):
        j = (i + 1) % na; a, b = TAU * i / na, TAU * (i + 1) / na
        for side in (1, -1):
            q = [V((math.cos(a) * r_(a, side), lo, math.sin(a) * r_(a, side))), V((math.cos(b) * r_(b, side), lo, math.sin(b) * r_(b, side))), V((math.cos(b) * r_(b, side), hts[j], math.sin(b) * r_(b, side))), V((math.cos(a) * r_(a, side), hts[i], math.sin(a) * r_(a, side)))]
            poly(k, q, [V((math.cos(x) * side, 0, math.sin(x) * side)) for x in (a, b, b, a)], layer_of(t, n - 1) if side > 0 else "shell", want=V((math.cos(a) * side, 0, math.sin(a) * side)))
        q = [V((math.cos(a) * r_(a, 1), hts[i], math.sin(a) * r_(a, 1))), V((math.cos(b) * r_(b, 1), hts[j], math.sin(b) * r_(b, 1))), V((math.cos(b) * r_(b, -1), hts[j], math.sin(b) * r_(b, -1))), V((math.cos(a) * r_(a, -1), hts[i], math.sin(a) * r_(a, -1)))]
        grow(k, .95 if (i // 3) % 2 == 0 else g); poly(k, q, [V((0, 1, 0))] * 4, "turf" if (i // 3) % 2 == 0 else "shell", want=(0, 1, 0)); grow(k, g)
    for i in range(det(k, 9, 4)):   # fallen lumps of the band round its foot and on the rim
        a = TAU * (i + .3) / 9 + t.turn; r = rb(t, 0) * (1.0 + .05 * rnd(t.seed, i))
        blob(k, (math.cos(a) * r, .1, math.sin(a) * r), .7, .45, .55, "shell" if i % 3 else "paste", g=.6, n=det(k, 8, 5), seed=t.seed + 70 + i, yaw=a)
    plate(k, (math.cos(t.turn + 2) * (CORE + 1.4), fy(t, n - 1) + 1.0, math.sin(t.turn + 2) * (CORE + 1.4)), (.4, 1, .2), 2.6, 1.8, "shell", bow=.06, g=.75, n=2)


def foot(k, t):
    """Turf and fungus climbing the foot: it has stood here a long time."""
    r0 = rb(t, 0)
    for i in range(det(k, 10, 5)):
        a = TAU * i / 10 + .3 * rnd(t.seed, i); r = r0 * (.98 + .03 * rnd(t.seed, i + 3))
        blob(k, (math.cos(a) * r, -.05, math.sin(a) * r), .6 + .3 * rnd(t.seed, i + 5), .3 + .2 * rnd(t.seed, i + 7), .45, "turf", g=.92, n=7, seed=t.seed + i, yaw=a + math.pi / 2, opt=(i % 3) + 1 if i % 2 else 0)


def lichen(k, t, bands=None):
    """Dark lichen and turf patches on the old low bands (never over a hole or a throat: v0.3.7)."""
    if k.d: return
    for i in range(10):
        f = 0 if i < 7 or t.floors < 2 else 1; a = t.turn + TAU * rnd(t.seed + 5, i); y = fy(t, f) + .3 + 3.2 * rnd(t.seed + 6, i)
        if abs(y - (fy(t, f) + 1.45)) < .7: y += 1.1
        if bands and f < len(bands):
            b = bands[f]; c = b.col_at(a)
            if any((c + d) % b.nc in b.cells for d in (-1, 0, 1)): continue
        y = min(y, band(t, f)[1] - .3); r = R(t, f, a, y, 1); n = N(t, f, a, y, 1)
        blob(k, V((math.cos(a) * r, y, math.sin(a) * r)) + n * .02, .55 + .4 * rnd(t.seed, i), .4, .12, "turf", g=.96, n=6, seed=t.seed + 80 + i, yaw=-a + math.pi / 2, opt=(i % 2) + 1)


def far(k, t):
    """The far level: the bands as one lathe each with their ledges, the rows of holes as dark marks, the crown."""
    n = t.floors
    for f in range(n):
        lo, hi = band(t, f); prof = [(R(t, f, 0, lo + (hi - lo) * s, 1) * .99, lo + (hi - lo) * s) for s in (0, .5, 1)]
        grow(k, g_of(t, f)); k.lathe([(r, y) for r, y in prof], (0, 0, 0), (0, 1, 0), layer_of(t, f), 10)
        m = t.rings[f] * t.holes; y = fy(t, f) + 1.45
        for i in range(m):
            a = t.turn + TAU * (i + .5) / m; r = R(t, f, a, y, 1) * 1.0 + .06; c = V((math.cos(a) * r, y, math.sin(a) * r)); s = V((-math.sin(a), 0, math.cos(a))) * .5
            poly(k, [c - s - V((0, .45, 0)), c + s - V((0, .45, 0)), c + s + V((0, .45, 0)), c - s + V((0, .45, 0))], [V((math.cos(a), 0, math.sin(a)))] * 4, "blackglass", want=(math.cos(a), 0, math.sin(a)))
    top = fy(t, n) - SLAB
    if not t.ruin: grow(k, .85); k.lathe([(rb(t, n - 1) * .96, 0), (rb(t, n - 1) * .6, t.crown * .8), (0, t.crown)], (0, top - .1, 0), (0, 1, 0), "paste", 10)


# ------------------------------------------------------------------------------------------------ the pieces: eggs, young, our flag

def eggs(k, broken=False):
    """An egg comb: a cupped paste cradle, a cluster of pale eggs set in resin, faintly lit. Broken: split shells, spilled sap."""
    grow(k, .3); dome(k, (0, -.05, 0), .75, .65, .28, "paste", seed=3, lump=.08, n=det(k, 14, 6), rings=det(k, 3, 2), g0=.3, g1=.4)
    spots = [(0, 0)] + [(math.cos(i * TAU / 6) * .36, math.sin(i * TAU / 6) * .32) for i in range(6)]
    for i, (x, z) in enumerate(spots):
        if broken:
            blob(k, (x, .26, z), .13, .06, .15, "sap", g=.8, n=6, seed=i, yaw=i)
            if i % 2 == 0: plate(k, (x + .1, .3, z), (.6, 1, .1), .2, .16, "resin", bow=.05, g=.8, n=1)
        else: blob(k, (x, .38, z), .14, .22, .14, "paste" if i % 3 else "sap", g=.8, n=det(k, 8, 5), seed=i, yaw=i)   # pale, one or two glistening
    if broken:
        na = det(k, 10, 5); c = V((.1, .02, .1))
        for i in range(na): a, b = TAU * i / na, TAU * (i + 1) / na; poly(k, [c, c + V((math.cos(a) * 1.0, 0, math.sin(a) * .8)), c + V((math.cos(b) * 1.0, 0, math.sin(b) * .8))], [V((0, 1, 0))] * 3, "sap", want=(0, 1, 0))
    else: k.light((0, .5, 0), .2, 1.6, .4)


def young(k, broken=False):
    """Three small pale grubs curled in a paste hollow. Broken: burst and flattened in their sap."""
    grow(k, .3); dome(k, (0, -.05, 0), .7, .6, .2, "paste", seed=5, lump=.07, n=det(k, 12, 6), rings=det(k, 3, 2), g0=.3, g1=.4)
    for i in range(3):
        a = i * TAU / 3 + .4; cx, cz = math.cos(a) * .28, math.sin(a) * .28
        if broken:
            blob(k, (cx, .17, cz), .32, .05, .14, "paste", g=.8, n=6, seed=10 + i, yaw=a); blob(k, (cx * 1.4, .15, cz * 1.4), .22, .03, .2, "sap", g=.85, n=6, seed=20 + i, yaw=a)
        else:
            pts = [(cx + math.cos(a + s * 2.4) * .2, .25 + .02 * s, cz + math.sin(a + s * 2.4) * .2) for s in (0, .25, .5, .75, 1.0)]
            sweep(k, pts, .11, .06, "paste", n=det(k, 6, 4), g0=.75, g1=.8)
            blob(k, pts[0], .1, .09, .1, "sap", g=.85, n=6, seed=30 + i)


def our_flag(k):
    """Our flag: a long strip of the army's paint, black with a white band and an orange edge, hung from a short iron rod wedged in a hole.
    The rod runs out along +Z from the wall (the hole) and the strip hangs from its end; the top is at y 0."""
    k.cyl((0, 0, -.25), (0, 0, .75), .03, "iron", det(k, 6, 4)); k.cyl((0, 0, .75), (0, -.08, .78), .04, "iron", 4)
    n = det(k, 8, 3); w = .32; L = 2.6
    for i in range(n):
        y0, y1 = -L * i / n, -L * (i + 1) / n; s0, s1 = .05 * math.sin(i * 1.3), .05 * math.sin((i + 1) * 1.3); z = .72
        for x0, x1, lay in ((-w / 2, -w / 2 + .05, "orange"), (-w / 2 + .05, -.05, "belt"), (-.05, .05, "bone"), (.05, w / 2 - .05, "belt"), (w / 2 - .05, w / 2, "orange")):
            q = [V((x0, y0, z + s0)), V((x1, y0, z + s0)), V((x1, y1, z + s1)), V((x0, y1, z + s1))]
            k.face(q, lay, 0.0, uv=[(x0, y0), (x1, y0), (x1, y1), (x0, y1)], normals=[V((0, 0, 1))] * 4)
            k.face(q[::-1], lay, 0.0, uv=[(x0, y1), (x1, y1), (x1, y0), (x0, y0)][::-1], normals=[V((0, 0, -1))] * 4)
    k.box((0, -L - .02, .72 + .05 * math.sin(n * 1.3)), (w + .02, .05, .03), "iron", 0)   # a weight bar at its foot


# ------------------------------------------------------------------------------------------------ writing and checking

WARRENS = [b + v for b in ("warren_low", "warren_mid", "warren_tall") for v in ("", "_2")]
PIECES = {"warren_eggs": lambda k: eggs(k), "warren_eggs_broken": lambda k: eggs(k, True), "warren_young": lambda k: young(k), "warren_young_broken": lambda k: young(k, True)}
OURS = {"our_flag": our_flag}
ALL = [w for b in WARRENS for w in (b, b + "_ruin")] + list(PIECES) + list(OURS)


def kind_of(name):
    """The war.json kind a file draws: warren_low_2 -> warren_low, warren_low_2_ruin -> warren_low_ruin."""
    return name.replace("_2", "")


def write(name, folder, rooms_folder):
    bad = []
    if name in OURS:
        hk = gr.kit; old = hk.PLACES; hk.PLACES = folder; hk.write(name, OURS[name]); hk.PLACES = old; return bad
    if name in PIECES: gr.write(name, PIECES[name], {"ground": 0.0}, folder=folder); return bad
    t = T(name[:-5] if name.endswith("_ruin") else name, ruin=name.endswith("_ruin")); t.name = name
    kits = gr.write(name, lambda k: warren(k, t), {"ground": 0.0, "rooms": name + ".rooms.json", "kind": kind_of(name)}, folder=folder)
    return RM.write(name, kits[0], rooms_folder)


def check(names, folder):
    ca = gr._load("check_assets", os.path.join(gr.BLENDER, "check_assets.py"))
    bad = ca.check_bug_places(folder) + ca.check_places(folder, only=[n for n in names if ca.place_budget(n)])
    return [p for p in bad if any(n in p for n in names)]


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    opt = lambda key, d=None: argv[argv.index(key) + 1] if key in argv else d
    folder = os.path.abspath(opt("--out") or gr.kit.PLACES); rooms_folder = os.path.abspath(opt("--rooms") or RM.FOLDER); what = argv[0] if argv else "build"
    names = [a for a in argv if a in ALL] or ALL
    if what == "build":
        bad = []
        for n in names: bad += write(n, folder, rooms_folder)
        bad += check(names, folder)
        for p in bad: print("FAIL", p, flush=True)
        sys.stdout.flush(); os._exit(0 if not bad else 1)
    if what == "preview":
        import pictures as P_  # noqa: E402 (needs bpy)
        import build_works as bw  # noqa: E402
        pics = opt("--pics"); os.makedirs(pics, exist_ok=True); P_.SAMPLES = int(opt("--samples", "8"))
        for n in names:
            head = P_.placed(folder, n)[0]; lo, hi = V(head["min"]), V(head["max"]); w = max(hi.x - lo.x, hi.z - lo.z) + 4
            cam = P_.stage(res=(1400, 800), samples=P_.SAMPLES); mats = P_.materials(); bw.put(P_, n, folder, mats, at=(-w / 2, 0, 0))
            if os.path.exists(os.path.join(folder, n + "_ruin.place")): bw.put(P_, n + "_ruin", folder, mats, at=(w / 2, 0, 0))
            P_.glb("soldier_rifle", (0, 0, w / 3)); P_.shoot(cam, (0, (hi.y - lo.y) * .4, 0), 30, 22, 2 * w + 4, (1400, 800)); P_.snap(os.path.join(pics, f"preview_{n}.png"))
            if n in WARRENS:   # the same cut open above its first floor, as the cutaway will show it
                t = T(n); cut = fy(t, 1) + 1.0 if t.n > 1 else 3.0
                def cutb(k, t=t, cut=cut):
                    warren(k, t); k.faces = [f_ for f_ in k.faces if sum(p.y for p in f_[0]) / len(f_[0]) < cut]
                gr.write(n + "_cut", cutb, {"ground": 0.0}, folder=pics); cam = P_.stage(res=(1400, 900), samples=P_.SAMPLES); mats = P_.materials(); bw.put(P_, n + "_cut", pics, mats)
                for x in (-1.5, 1.5): P_.glb("soldier_rifle", (x + 4, fy(t, 1), 0))
                P_.shoot(cam, (0, fy(t, 1), 0), 20, 55, w + 6, (1400, 900)); P_.snap(os.path.join(pics, f"cut_{n}.png"))
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__": main()
