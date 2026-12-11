"""v0.1.2 (warrenart, the owner's Hive answer; GAME_BIBLE 8.21): the Hive built to scale and enterable, and its heart.

    blender -b --factory-startup --python tools/blender/bugworks/hive_inside.py -- build [hive] [heart] [--out DIR] [--rooms DIR]
    blender -b --factory-startup --python tools/blender/bugworks/hive_inside.py -- preview --pics DIR

build    hive.place (with hive.rooms.json, from the same run) and the heart in its four states: hive_heart, hive_heart_hurt,
         hive_heart_torn, hive_heart_dead. The Hive's own ruin (the war won) stays build_works.py's hive_ruin. Then the bug place
         checks and the rooms check.
preview  a working look: the Hive whole, and cut open above its ground floor with the heart in its chamber.

The owner: "The Hive is built to scale and enterable, with an interior heart: throw explosive charges on it or shoot it a lot. It is
guarded inside by elite Hive guards." The household mound at a hive city's scale (its war.json footprint, 40 m across): four gate throats
into gate rooms, a ring corridor round the heart's wall with rooms off it (nurseries, larders, stores, the elite guards' rooms), ramps in the
corridor up to a gallery round the chamber and a ring of sleepers' rooms under the mound's shell, and in the middle the great chamber,
open to the crown, ribbed, holding the heart (a piece of its own, drawn in its state, at the rooms file's heart point). The Great Comb rises
from the crown as before, lighter. Everything grown, packed and resin-set (A1); no flesh walls.
"""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(0, os.path.dirname(HERE))
import grown as gr  # noqa: E402
from grown import V, grow, det, dome, tube, sweep, blob, plate, wob, rnd, SIZE  # noqa: E402
import rooms as RM  # noqa: E402
import stacks as ST  # noqa: E402  (poly, dress, the eggs)
import build_works as BW  # noqa: E402  (the Great Comb, chimneys)
poly = ST.poly; TAU = 2 * math.pi; kit = gr.kit

HW, HD, H = SIZE["hive"]
R = HW * .875            # the mound's foot
HM = 14.0                # the mound's height
SHELL = .9               # its thickness
FLOOR, UP = .35, 4.9     # the ground floor and the upper floor stand here
CH = 8.0                 # the heart chamber's wall (middle radius)
COR = 11.6               # the corridor's outer wall
GAL = 10.6               # the wall between the gallery and the upper rooms
A0 = math.radians(45) - math.pi / 4   # quarters start here; gates at each quarter's middle (45 degrees on), as the old Hive's four gates
GATE_R = 1.7


def h_out(r, a=0.0):
    """The mound's outer face: a low dome, lumpy."""
    s = max(0.0, 1 - (r / R) ** 2); return HM * s ** .5 * (1 + .03 * wob(11, math.cos(a) * 2, math.sin(a) * 2, r * .2))


def h_in(r): s = max(0.0, 1 - (r / R) ** 2); return HM * s ** .5 - SHELL


def r_at(h):
    """Where the inside of the shell comes down to height h."""
    return R * math.sqrt(max(0.0, 1 - ((h + SHELL) / HM) ** 2))


def gates(): return [A0 + q * TAU / 4 + math.pi / 4 for q in range(4)]


def near_gate(x, y, z, pad=.2):
    """Inside one of the gate tubes (the mound's skin has a hole there)."""
    for a in gates():
        ax = V((math.cos(a), 0, math.sin(a))); p = V((x, y, z)); along = p.dot(ax)
        if along < R - 4.0: continue
        d = (p - ax * along - V((0, 1.65, 0))).length
        if d < GATE_R + pad: return True
    return False


def crown_edge(a):
    """Where the pale crown, worn by the Masons' feet, gives way to the turf: one lumpy patch with an irregular edge (radius at angle a)."""
    return R * (.42 + .1 * wob(5, math.cos(a) * 2, math.sin(a) * 2) + .035 * wob(6, math.cos(a) * 5, math.sin(a) * 5))


def _turf_map(r0, r1, steps=600):
    """The turf flanks' texture (F39), as a round surface (kit.round_map): u round the mound, one whole number of tiles; v down the slope,
    conformal, so the steep foot is not stretched down its slope as the old map from straight above was. r0..r1: where the turf lies."""
    def y(r): return HM * math.sqrt(max(0.0, 1 - (r / R) ** 2)) - (.5 if r > R else 0)
    rs = [r0 + (r1 - r0) * i / steps for i in range(steps + 1)]
    w, vs = kit.round_map(rs, [math.hypot(rs[i + 1] - rs[i], y(rs[i + 1]) - y(rs[i])) for i in range(steps)], "turf")
    def at(r):
        f = min(steps, max(0.0, (r - r0) / (r1 - r0) * steps)); i = min(steps - 1, int(f)); return vs[i] + (vs[i + 1] - vs[i]) * (f - i)
    return w, at


def _cut(q, f):
    """A facet q [(r, a)] cut where f (one value per corner) changes sign: the part where f < 0 and the part where f >= 0. Each crossing is
    worked from the edge's two ends in one fixed order, so the two facets on an edge cut it at the same point."""
    neg, pos = [], []
    for i in range(len(q)):
        p, c, fp, fc = q[i], q[(i + 1) % len(q)], f[i], f[(i + 1) % len(q)]
        (neg if fp < 0 else pos).append(p)
        if (fp < 0) != (fc < 0):
            (p1, f1), (p2, f2) = sorted(((p, fp), (c, fc))); t = f1 / (f1 - f2); x = (p1[0] + (p2[0] - p1[0]) * t, p1[1] + (p2[1] - p1[1]) * t)
            neg.append(x); pos.append(x)
    return neg, pos


def skin(k, inner=False):
    """The mound's shell, outside (turf low, paste where the crown is worn) or inside (dark shell), holed for the gates.
    v0.3.7: the worn crown is one patch whose edge runs through the facets, not round them (F14), with more rings where that edge lies; the
    paste crown is mapped from above, the turf flanks round and down the slope, so the steep foot is not stretched (F39)."""
    nr, na = det(k, 12, 6), det(k, 44, 18); r1 = R + .4 if not inner else r_at(-.2)
    rs = [r1 * (j / nr) ** .8 for j in range(nr + 1)]; As = [TAU * i / na for i in range(na + 1)]
    if not inner:   # rings between .28 and .6 of the foot split in two: the crown's edge lies there
        rs = [x for j in range(nr) for x in ((rs[j], (rs[j] + rs[j + 1]) / 2) if rs[j + 1] > R * .28 and rs[j] < R * .6 else (rs[j],))] + [rs[-1]]
    wide, down = _turf_map(R * .3, r1)
    def pt(r, a): y = h_in(r) if inner else h_out(r, a) - (.5 if r > R else 0); return V((math.cos(a) * r, y, math.sin(a) * r))
    def nrm(r, a):
        e = .2; d = ((h_in(r + e) - h_in(max(0, r - e))) if inner else (h_out(r + e, a) - h_out(max(0, r - e), a))) / (2 * e); n = V((-math.cos(a) * d, 1, -math.sin(a) * d)).normalized(); return -n if inner else n
    def above(p): return (p[0] * math.cos(p[1]), p[0] * math.sin(p[1]))
    def round_(p): return (p[1] / TAU * wide, -down(p[0]))
    def lay(k, q, layer, g, uvf):
        if len(q) < 3: return
        grow(k, g); poly(k, [pt(*p) for p in q], [nrm(*p) for p in q], layer, [uvf(p) for p in q], want=(0, -1, 0) if inner else (0, 1, 0))
    for j in range(len(rs) - 1):
        for i in range(na):
            q = [(rs[j], As[i]), (rs[j], As[i + 1]), (rs[j + 1], As[i + 1]), (rs[j + 1], As[i])]; c = sum((pt(*p) for p in q), V((0, 0, 0))) / 4
            if near_gate(c.x, c.y, c.z, .35): continue
            if inner: lay(k, q, "shell", .2, above); continue
            worn, turf = _cut(q, [p[0] - crown_edge(p[1]) for p in q])   # the crown worn pale where the Masons walk
            lay(k, worn, "paste", .55, above); lay(k, turf, "turf", .8, round_)


def disc(k, y, r0, r1, up, lay="paste", skip=None, na=None, g=.25):
    """A floor (up 1) or its underside (up -1), r0 to r1 (r1 a function of the angle or a number); skip(r, a) leaves a cell out."""
    na = na or det(k, 56, 16); nr = det(k, 6, 2); grow(k, g); R1 = r1 if callable(r1) else (lambda a: r1)
    for i in range(na):
        a, b = TAU * i / na, TAU * (i + 1) / na
        for j in range(nr):
            ra0, rb0 = r0 + (R1(a) - r0) * j / nr, r0 + (R1(b) - r0) * j / nr; ra1, rb1 = r0 + (R1(a) - r0) * (j + 1) / nr, r0 + (R1(b) - r0) * (j + 1) / nr
            if skip and skip((ra0 + ra1) / 2, (a + b) / 2): continue
            q = [V((math.cos(a) * ra0, y, math.sin(a) * ra0)), V((math.cos(b) * rb0, y, math.sin(b) * rb0)), V((math.cos(b) * rb1, y, math.sin(b) * rb1)), V((math.cos(a) * ra1, y, math.sin(a) * ra1))]
            if (q[0] - q[1]).length < 1e-6 and (q[2] - q[3]).length < 1e-6: continue
            poly(k, q if (q[0] - q[1]).length > 1e-6 else [q[0], q[2], q[3]], [V((0, up, 0))] * (4 if (q[0] - q[1]).length > 1e-6 else 3), lay, want=(0, up, 0))


class Ring:
    """A round wall (middle radius r, half thickness t) from y0 to y1 with oval throats (rx wide, ry tall from y0) at given angles."""

    def __init__(self, k, r, t, y0, y1, throats, rx=1.5, ry=1.6, top=None, lay="paste"):
        self.k, self.r, self.t, self.y0, self.y1, self.rx, self.ry, self.lay = k, r, t, y0, y1, rx, ry, lay; self.top = top
        cw = (2 * rx + .5) / 3; self.nc = max(12, int(round(TAU * r / cw))) if k.d == 0 else max(12, int(round(TAU * r / (cw * 2))))
        self.rows = [y0, y0 + ry + .03, y0 + 2 * ry + .08, y1]; self.th = set()
        for a in throats:
            if k.d == 0: self.th.add(int(round(((a % TAU) / TAU) * self.nc - 1.5)) % self.nc)
            else: self.th.add(int(round(((a % TAU) / TAU) * self.nc - .5)) % self.nc)
        self.span = 3 if k.d == 0 else 1

    def ang(self, c): return TAU * c / self.nc
    def taken(self, c): return any(((c - s) % self.nc) < self.span for s in self.th)
    def y1_at(self, a): return self.top(a) if self.top else self.y1

    def edge(self, s, r):
        rows = self.rows; mid = lambda c: (self.ang(c) + self.ang(c + 1)) / 2; cols = list(range(s, s + self.span)); per = []
        for c in cols: per += [(self.ang(c), rows[0]), (mid(c), rows[0])]
        per += [(self.ang(s + self.span), rows[0]), (self.ang(s + self.span), rows[1])]
        for c in reversed(cols): per += [(self.ang(c + 1), rows[2]), (mid(c), rows[2])]
        per += [(self.ang(s), rows[2]), (self.ang(s), rows[1])]
        ac = (self.ang(s) + self.ang(s + self.span)) / 2; yc = rows[1]; ring = []
        for a, y in per:
            th = math.atan2((y - yc) / self.ry, (a - ac) * r / self.rx); ring.append((ac + self.rx * math.cos(th) / r, yc + self.ry * math.sin(th)))
        return per, ring, ac, yc

    def build(self, g=.3):
        k = self.k
        for side in (1, -1):
            r = self.r + side * self.t; wu = kit.wrap_len(TAU * r, self.lay) / TAU   # v0.3.7: a whole number of tiles round (no seam)
            def p(a, y): return V((math.cos(a) * r, y, math.sin(a) * r))
            def n(a, y): return V((math.cos(a) * side, 0, math.sin(a) * side))
            grow(k, g)
            for c in range(self.nc):
                a0, a1 = self.ang(c), self.ang(c + 1); am = (a0 + a1) / 2; th = self.taken(c)
                rows = list(self.rows); rows[3] = None
                for j in range(3):
                    if th and j < 2: continue
                    ya, yb = rows[j], rows[j + 1]
                    if yb is None: q = [(a0, ya), (a1, ya), (a1, self.y1_at(a1)), (a0, self.y1_at(a0))]
                    else: q = [(a0, ya), (a1, ya), (a1, yb), (a0, yb)]
                    if th and j == 2: q = [q[0], (am, ya), q[1], q[2], q[3]]
                    if q[-1][1] <= q[0][1] + .01 and q[-2][1] <= q[1][1] + .01: continue
                    poly(k, [p(*x) for x in q], [n(*x) for x in q], self.lay, [(x[0] * wu, -x[1]) for x in q])
            for s in self.th:
                per, ring, ac, yc = self.edge(s, r); grow(k, g + .05)
                for i in range(len(per)):
                    q = [per[i], per[(i + 1) % len(per)], ring[(i + 1) % len(ring)], ring[i]]; poly(k, [p(*x) for x in q], [n(*x) for x in q], self.lay, [(x[0] * wu, -x[1]) for x in q])
        for s in self.th:   # the reveal, resin rimmed
            _, ia, ac, yc = self.edge(s, self.r + self.t); _, ib, _, _ = self.edge(s, self.r - self.t); grow(k, g + .1); mid = V((math.cos(ac) * self.r, yc, math.sin(ac) * self.r))
            for i in range(len(ia)):
                j = (i + 1) % len(ia); ro, ri = self.r + self.t, self.r - self.t
                q = [V((math.cos(ia[i][0]) * ro, ia[i][1], math.sin(ia[i][0]) * ro)), V((math.cos(ia[j][0]) * ro, ia[j][1], math.sin(ia[j][0]) * ro)), V((math.cos(ib[j][0]) * ri, ib[j][1], math.sin(ib[j][0]) * ri)), V((math.cos(ib[i][0]) * ri, ib[i][1], math.sin(ib[i][0]) * ri))]
                poly(k, q, [(mid - x).normalized() for x in q], "resin" if k.d == 0 else self.lay, want=sum((mid - x for x in q), V((0, 0, 0))))


def wall(k, a, r0, r1, y0, top, lay="paste", g=.3):
    """A radial wall between two rooms, from r0 out to r1, from y0 up to top(r)."""
    tg = V((-math.sin(a), 0, math.cos(a))); out = V((math.cos(a), 0, math.sin(a))); n = det(k, 4, 2); grow(k, g)
    for s in (1, -1):
        for j in range(n):
            ra, rb_ = r0 + (r1 - r0) * j / n, r0 + (r1 - r0) * (j + 1) / n; ta, tb = top(ra), top(rb_)
            if ta <= y0 and tb <= y0: continue
            q = [out * ra + tg * (.2 * s) + V((0, y0, 0)), out * rb_ + tg * (.2 * s) + V((0, y0, 0)), out * rb_ + tg * (.2 * s) + V((0, max(y0, tb), 0)), out * ra + tg * (.2 * s) + V((0, max(y0, ta), 0))]
            poly(k, q, [tg * s] * 4, lay, want=tg * s)


def sector(r0, r1, a0, a1):
    n = 3; return [(math.cos(a0 + (a1 - a0) * i / n) * r1, math.sin(a0 + (a1 - a0) * i / n) * r1) for i in range(n + 1)] + [(math.cos(a1 - (a1 - a0) * i / n) * r0, math.sin(a1 - (a1 - a0) * i / n) * r0) for i in range(n + 1)]


def ramp_arc(q): a = A0 + q * TAU / 4; return a + math.radians(8), a + math.radians(62)


def ramp_r(): return CH + .55, CH + 1.85


def in_ramp(r, a):
    r0, r1 = ramp_r()
    if not r0 - .15 <= r <= r1 + .15: return False
    for q in range(4):
        b0, b1 = ramp_arc(q)
        if (a - b0) % TAU <= (b1 - b0) + .02: return True
    return False


def hive_inside(k):
    """The Hive, whole and enterable."""
    M = RM.at(k); lo, up = M.floor(FLOOR), M.floor(UP)
    if k.d == 2: return far(k)
    i0 = len(k.faces); skin(k); k.outer_skin = (i0, len(k.faces)); skin(k, True)
    # floors: the ground floor (the chamber's floor packed dark), the upper floor with the chamber open in its middle and the ramps' wells
    disc(k, FLOOR, 0.0, lambda a: r_at(FLOOR) + .2, 1, "shell", g=.1)
    disc(k, UP, CH + .2, lambda a: r_at(UP) + .2, 1, "paste", skip=in_ramp, g=.35); disc(k, UP - .35, CH + .2, lambda a: r_at(UP - .35) + .2, -1, "shell", skip=in_ramp, g=.35)
    quarters = [A0 + q * TAU / 4 for q in range(4)]; heart_throats = [a + math.radians(78) for a in quarters]
    Ring(k, CH, .3, FLOOR, UP - .35, heart_throats, 1.6, 1.7).build(.25)
    if k.d == 0: Ring(k, CH, .2, UP, UP + 1.0, [], .3, .3).build(.4)   # the gallery's parapet over the chamber
    outer = [A0 + i * TAU / 12 for i in range(12)]; mids = [a + TAU / 24 for a in outer]
    Ring(k, COR, .3, FLOOR, UP - .35, mids, 1.5, 1.6).build(.3)
    upper = [A0 + i * TAU / 8 + TAU / 16 for i in range(8)]; umids = [a + TAU / 16 for a in upper]
    Ring(k, GAL, .3, UP, h_in(GAL), umids, 1.5, 1.6, top=lambda a: h_in(GAL - .3)).build(.45)
    for a in outer: wall(k, a, COR + .3, r_at(FLOOR) + .2, FLOOR, lambda r: min(UP - .35, h_in(r)), "shell", .3)
    for a in upper: wall(k, a, GAL + .3, r_at(UP) + .2, UP, lambda r: h_in(r), "paste", .45)
    # the ramps up the corridor
    r0, r1 = ramp_r()
    for q in range(4):
        b0, b1 = ramp_arc(q); n = det(k, 12, 5); grow(k, .3)
        at = lambda i, r, dy=0.0: V((math.cos(b0 + (b1 - b0) * i / n) * r, FLOOR + (UP - FLOOR) * i / n + dy, math.sin(b0 + (b1 - b0) * i / n) * r))
        for i in range(n):
            poly(k, [at(i, r0), at(i, r1), at(i + 1, r1), at(i + 1, r0)], [V((0, 1, 0))] * 4, "paste", want=(0, 1, 0))
            for rr in (r0, r1):
                o = V((math.cos(b0 + (b1 - b0) * i / n), 0, math.sin(b0 + (b1 - b0) * i / n))) * (1 if rr == r1 else -1); poly(k, [at(i, rr), at(i + 1, rr), V((at(i + 1, rr).x, FLOOR, at(i + 1, rr).z)), V((at(i, rr).x, FLOOR, at(i, rr).z))], [o] * 4, "shell", want=o)
    # the chamber's ribs up into the crown, and the resin cords that hold the heart
    if k.d == 0:
        for i in range(8):
            a = A0 + i * TAU / 8 + .2; pts = [(math.cos(a) * r, h_in(r) - .15, math.sin(a) * r) for r in (CH - .2, CH * .7, CH * .4, CH * .12)]
            sweep(k, [(math.cos(a) * (CH - .25), UP + 1.0, math.sin(a) * (CH - .25))] + pts, .32, .14, "copperrib" if i % 2 else "shell", n=5, g0=.5, g1=.6)
    # rooms, with what they were for drawn in them
    hall = []
    for q, a in enumerate(quarters):
        hall.append(M.room("hall", lo, (math.cos(a + TAU / 8) * (CH + 1.8), FLOOR, math.sin(a + TAU / 8) * (CH + 1.8)), sector(CH + .35, COR - .35, a, a + TAU / 4)))
        for f in (.2, .5, .8):
            b = a + TAU / 4 * f; M.slot(hall[-1], (math.cos(b) * (COR - 1.0), FLOOR, math.sin(b) * (COR - 1.0)), b + math.pi, "door")
    for q in range(4): M.door(hall[q], hall[(q + 1) % 4], (math.cos(quarters[(q + 1) % 4]) * (CH + 1.8), FLOOR, math.sin(quarters[(q + 1) % 4]) * (CH + 1.8)), 3.0, 4.0)
    heart = M.room("heart", lo, (0, FLOOR, 0), [(math.cos(TAU * i / 12) * (CH - .4), math.sin(TAU * i / 12) * (CH - .4)) for i in range(12)])
    for i in range(8): b = A0 + TAU * (i + .5) / 8; M.slot(heart, (math.cos(b) * (CH - 1.2), FLOOR, math.sin(b) * (CH - 1.2)), b + math.pi, "corner")
    for q, a in enumerate(heart_throats): M.door(hall[q], heart, (math.cos(a) * CH, FLOOR, math.sin(a) * CH), 3.2, 3.4, True)
    M.set_heart(heart, (0, FLOOR, 0), 3.4, 4.6, ["hive_heart", "hive_heart_hurt", "hive_heart_torn", "hive_heart_dead"])
    kinds = ["nursery", "guard", "larder", "store", "guard", "nursery", "larder", "guard", "store", "nursery", "guard", "store"]   # the gate rooms (1, 4, 7, 10) are the guards'
    for i, a in enumerate(outer):
        b = a + TAU / 12; am = (a + b) / 2; q = int(((am - A0) % TAU) // (TAU / 4)); kind = kinds[i]; rr = r_at(FLOOR + 2.4) - .4
        gate = any(abs(((am - g + math.pi) % TAU) - math.pi) < .05 for g in gates()); kind = "guard" if gate else kind
        ri = M.room(kind, lo, (math.cos(am) * (COR + rr) / 2, FLOOR, math.sin(am) * (COR + rr) / 2), sector(COR + .4, rr, a + .05, b - .05))
        M.door(ri, hall[q], (math.cos(am) * COR, FLOOR, math.sin(am) * COR), 3.0, 3.2, True)
        for s in (-1, 1): c = am + s * 1.0 / (COR + 1.0); M.slot(ri, (math.cos(c) * (COR + 1.0), FLOOR, math.sin(c) * (COR + 1.0)), c + math.pi, "door")
        for s in (a + 1.0 / rr, b - 1.0 / rr): M.slot(ri, (math.cos(s) * (rr - .8), FLOOR, math.sin(s) * (rr - .8)), s + math.pi, "corner")
        if gate: M.door(ri, -1, (math.cos(am) * (R - .3), FLOOR, math.sin(am) * (R - .3)), 3.2, 3.2, True)
        if kind == "nursery":
            for e, piece in enumerate(("warren_eggs", "warren_young", "warren_eggs", "warren_eggs")):
                c = a + (b - a) * (.2 + .2 * e); r_ = (COR + rr) / 2 + (.6 if e % 2 else -.4)
                M.egg(ri, (math.cos(c) * r_, FLOOR, math.sin(c) * r_), c + math.pi / 2, piece); M.slot(ri, (math.cos(c) * (r_ - .9), FLOOR, math.sin(c) * (r_ - .9)), c, "egg")
        ST.dress(k, _T, 0, kind, am, a, b, rr, COR)
    gal = []
    for q, a in enumerate(quarters):
        gal.append(M.room("gallery", up, (math.cos(a + TAU / 8) * (CH + 1.4), UP, math.sin(a + TAU / 8) * (CH + 1.4)), sector(CH + .25, GAL - .35, a, a + TAU / 4)))
        for f in (.15, .5, .85):
            b = a + TAU / 4 * f; M.slot(gal[-1], (math.cos(b) * (CH + .9), UP, math.sin(b) * (CH + .9)), b + math.pi, "corner")
        b0, b1 = ramp_arc(q); M.stair(hall[q], gal[q], [(math.cos(b0) * (CH + 1.2), FLOOR, math.sin(b0) * (CH + 1.2)), (math.cos((b0 + b1) / 2) * (CH + 1.2), (FLOOR + UP) / 2, math.sin((b0 + b1) / 2) * (CH + 1.2)), (math.cos(b1) * (CH + 1.2), UP, math.sin(b1) * (CH + 1.2))])
    for q in range(4): M.door(gal[q], gal[(q + 1) % 4], (math.cos(quarters[(q + 1) % 4]) * (CH + 1.4), UP, math.sin(quarters[(q + 1) % 4]) * (CH + 1.4)), 2.4, 3.0)
    for i, a in enumerate(upper):
        b = a + TAU / 8; am = (a + b) / 2; q = int(((am - A0) % TAU) // (TAU / 4)); rr = r_at(UP + 2.6) - .3; kind = "guard" if i % 4 == 0 else "rest"
        ri = M.room(kind, up, (math.cos(am) * (GAL + rr) / 2, UP, math.sin(am) * (GAL + rr) / 2), sector(GAL + .4, rr, a + .05, b - .05))
        M.door(ri, gal[q], (math.cos(am) * GAL, UP, math.sin(am) * GAL), 3.0, 3.2, True)
        for s in (-1, 1): c = am + s * 1.0 / (GAL + 1.0); M.slot(ri, (math.cos(c) * (GAL + 1.0), UP, math.sin(c) * (GAL + 1.0)), c + math.pi, "door")
        M.slot(ri, (math.cos(am) * (rr - .6), UP, math.sin(am) * (rr - .6)), am + math.pi, "corner")
        ST.dress(k, _TU, 0, kind, am, a, b, rr, GAL)
    for a in gates(): M.flag((math.cos(a) * (R + .3), 3.6, math.sin(a) * (R + .3)), (math.cos(a), math.sin(a)), "window")
    M.flag((0, H, 0), (0, 1), "top")
    outside(k)


class _Floor:
    """The look of a floor for stacks.dress (it reads only the floor's height and a seed)."""
    def __init__(self, y, seed): self.y, self.seed, self.n, self.fh = y, seed, 2, UP - FLOOR


_T, _TU = _Floor(FLOOR, 101), _Floor(UP, 131)
ST_fy = ST.fy
ST.fy = lambda t, f: t.y if isinstance(t, _Floor) else ST_fy(t, f)   # dress() asks fy(t, f) for the floor's height
ST_g = ST.g_of
ST.g_of = lambda t, f, extra=0.0: .5 + extra if isinstance(t, _Floor) else ST_g(t, f, extra)


def gate_tubes(k):
    """The four gates: paste tubes out through the mound's side, rimmed in resin, an earth plug beside each."""
    for i, a in enumerate(gates()):
        ca, sa = math.cos(a), math.sin(a); p0 = V((ca * (R - 4.0), 1.65, sa * (R - 4.0))); p1 = V((ca * (R + 1.0), 1.65, sa * (R + 1.0)))
        tube(k, p0, p1, GATE_R + .25, GATE_R + .35, "paste", seed=100 + i, courses=3, n=det(k, 14, 8), g0=.1, g1=.25, lip=True, inner=0)
        # the tube's own inside, packed dark, and its floor
        if k.d == 0:
            sweep(k, [(p1.x + math.cos(b) * (-sa) * (GATE_R + .5), 1.65 + math.sin(b) * (GATE_R + .5), p1.z + math.cos(b) * ca * (GATE_R + .5)) for b in [j * math.pi / 8 for j in range(9)]], .3, .3, "resin", n=6, g0=.5, g1=.55)
        px, pz = ca * (R + 1.0) - sa * 3.2, sa * (R + 1.0) + ca * 3.2; blob(k, (px, .6, pz), 1.0, .85, .55, "earth", g=.3, n=10, seed=110 + i, yaw=a)
        grow(k, .15); w = V((-sa, 0, ca)) * (GATE_R - .1)
        poly(k, [p0 - w + V((0, FLOOR - 1.65, 0)), p0 + w + V((0, FLOOR - 1.65, 0)), p1 + w + V((0, FLOOR - 1.65, 0)), p1 - w + V((0, FLOOR - 1.65, 0))], [V((0, 1, 0))] * 4, "shell", want=(0, 1, 0))


def outside(k):
    """The Great Comb on the crown, the Mason's path, the gates, the breathing chimneys, the nursery domes, the store, the Turning place and the
    Name wall round the foot (as the old Hive, GAME_BIBLE 8.11), at the new scale."""
    gate_tubes(k); top = HM - .8
    BW.comb(k, H - top, 3, s=1.6, seed=20, g_top=.62, at=(0, top - .6, 0), n=6, inner=0, course=3.2, rib_every=2)
    for i, a in enumerate((0.0, 1.5708, 3.1416, 4.7124)):
        if i % 2: continue
        BW.comb(k, (H - top) * .62, 3, s=1.15, seed=21 + i, g_top=.6, at=(math.cos(a + .78) * 4.6, h_out(4.6) - 1.2, math.sin(a + .78) * 4.6), tips=i % 2 == 0, n=6, inner=0, rib_every=3, course=3.4, ribs=i % 2 == 0)
    # the Mason's path winding up: a flat ribbon of packed paste lying along the mound's face, its edges sunk in it (v0.3.7, F28: no brim)
    n = det(k, 40, 14); pts = []
    for i in range(n + 1):
        t = i / n; a = t * TAU * 1.25 + .4; rr = R * (.95 - .65 * t); x, z = math.cos(a) * rr, math.sin(a) * rr
        pts.append(None if near_gate(x, h_out(rr, a) + .3, z, pad=.8) else (x, z))
    gr.path_on(k, gr.lying_on(k, *k.outer_skin), pts, .55, .45, "paste", .15, n=4, g0=.1, g1=.3, flat=2.2)
    for i in range(6):
        a = i * 1.047 + .4 + .4; rr = R * .55; y = h_out(rr, a); x, z = math.cos(a) * rr, math.sin(a) * rr
        tube(k, (x, y - .6, z), (x * 1.02, y + 1.8, z * 1.02), .7, .42, "paste", seed=120 + i, courses=2, n=det(k, 8, 6), g0=.6, g1=.8, inner=.6)
        if k.d == 0: k.smoke((x * 1.02, y + 1.8, z * 1.02), .4, .7)
    if k.d: return
    for q in range(4):
        a = A0 + q * TAU / 4 + .1; ca, sa = math.cos(a), math.sin(a)
        if q == 0:
            for j in range(4): b = a + j * .12; rr = R + .4; dome(k, (math.cos(b) * rr, 0, math.sin(b) * rr), 1.2, 1.2, 1.1, "paste", seed=130 + j, lump=.06, n=10, rings=3, g0=.5, g1=.75, base=.2)
        elif q == 1:
            for j in range(3):   # the store: slabs stacked by kind, each a low rounded cake (v0.3.7, F29: nothing square)
                b = a + j * .14; cx, cz = math.cos(b) * (R + .6), math.sin(b) * (R + .6)
                for s in range(3): blob(k, (cx, .14 + s * .27, cz), .8 - .06 * s, .15, .55 - .04 * s, ("shell", "paste", "shell")[j], g=.4, n=8, seed=150 + j * 3 + s, lump=.1, yaw=b + s * .1, opt=5 if s == 2 else 0)
        elif q == 2:
            c = V((ca * (R + .2), 0, sa * (R + .2)))
            for j in range(10):
                t = j / 10; b = t * TAU * 1.1; rr = 1.4 - 1.0 * t; p = c + V((math.cos(b) * rr, .08, math.sin(b) * rr)); ours = j % 3 == 1
                blob(k, p, (.28 if ours else .4), .16, (.9 if ours else 1.2), "paste" if ours else "shell", g=.5, n=6, seed=140 + j, yaw=-b)
        else:
            rr = R + .3; a0, a1 = a - .12, a + .12
            gr.surface(k, lambda u, v: (math.cos(a0 + (a1 - a0) * u) * (rr + .5 * (1 - v)), 1.4 * math.sin(v * math.pi / 2), math.sin(a0 + (a1 - a0) * u) * (rr + .5 * (1 - v))), 10, 3, "resin", g=lambda v: .78, wrap=False, out=(0, .8, 0))


def far(k):
    """The far level: the mound (turf flanks, its worn paste crown, as near), the gates as dark marks, the Great Comb as one paste spindle
    (v0.3.7, F30: the near levels' layers, so it does not change colour as the camera pulls back)."""
    grow(k, .5); prof = [(R + .3, -.4)] + [(R * s, h_out(R * s)) for s in (.9, .7, .42)]
    k.lathe(prof, (0, 0, 0), (0, 1, 0), "turf", 14)
    grow(k, .5); k.lathe([(R * .42, h_out(R * .42)), (R * .2, h_out(R * .2)), (0, HM)], (0, 0, 0), (0, 1, 0), "paste", 14)
    for a in gates():
        c = V((math.cos(a) * (R - .2), 1.65, math.sin(a) * (R - .2))); s = V((-math.sin(a), 0, math.cos(a))) * GATE_R
        poly(k, [c - s - V((0, 1.3, 0)), c + s - V((0, 1.3, 0)), c + s + V((0, 1.5, 0)), c - s + V((0, 1.5, 0))], [V((math.cos(a), 0, math.sin(a)))] * 4, "blackglass", want=(math.cos(a), 0, math.sin(a)))
    grow(k, .6); top = HM - .8; k.lathe([(0, 0), (5.5, 0), (4.4, (H - top) * .45), (2.9, (H - top) * .8), (1.0, (H - top) * .98), (0, H - top)], (0, top, 0), (0, 1, 0), "paste", 10)


# ------------------------------------------------------------------------------------------------ the heart

def heart(k, state=0):
    """The Hive's heart: a great lobed organ, pale shell plates over a sap-filled body, veined in copper, held by resin cords to the floor.
    state 0 whole, 1 hurt (plates cracked off, sap running), 2 torn (opened, sagging, plates on the floor), 3 dead (grey, fallen in)."""
    sag = (0, .05, .3, .6)[state]; body = "sap" if state < 3 else "paste"; n = det(k, 14, 8)
    lobes = [(0, 2.3, 0, 2.2, 2.3, 2.0), (1.3, 1.6, .6, 1.4, 1.5, 1.3), (-1.2, 1.7, -.7, 1.5, 1.6, 1.3), (.2, 3.6, -.3, 1.2, 1.1, 1.1)]
    for i, (x, y, z, rx, ry, rz) in enumerate(lobes):
        if state == 2 and i == 3: x, y, z = x + .9, y - 1.6, z + 1.2   # the top lobe torn off, slumped beside
        blob(k, (x * (1 + sag * .3), y * (1 - sag), z * (1 + sag * .3)), rx * (1 + sag * .25), ry * (1 - sag * .5), rz * (1 + sag * .25), body, g=.6, n=n, seed=200 + i, lump=.1 + .1 * (state >= 2))
    if state < 3: k.light((0, 2.2 * (1 - sag), 0), (1.6, 1.0, .5)[state], 9.0, .8)
    # the shell plates over it
    for i in range(det(k, 12, 6)):
        a = i * 2.39996; el = .2 + .5 * ((i * 37) % 10) / 10; nx, ny, nz = math.cos(a) * math.cos(el), math.sin(el), math.sin(a) * math.cos(el)
        if state == 1 and i % 3 == 0: continue
        if state >= 2 and i % 2 == 0:   # fallen off, lying round it
            plate(k, (math.cos(a) * 3.3, .15, math.sin(a) * 3.3), (.2, 1, .1), 1.3, 1.0, "shell", bow=.12, g=.7, n=2, yaw=a); continue
        c = V((nx * 2.4 * (1 + sag * .25), 2.3 * (1 - sag) + ny * 2.4 * (1 - sag * .5), nz * 2.2 * (1 + sag * .25))); plate(k, c, (nx, ny, nz), 1.4, 1.1, "shell" if state < 3 else "paste", bow=.16, g=.7, n=2)
    # veins and cords: copper veins over it, resin cords from its shoulders to the floor
    if k.d < 2:
        for i in range(6):
            a = i * TAU / 6 + .3; w = 1 - sag; pts = [(math.cos(a) * r * (1 + sag * .25), 2.3 * w + h * w, math.sin(a) * r * (1 + sag * .25)) for r, h in ((.7, 2.25), (1.85, 1.35), (2.3, 0), (2.05, -1.5))]
            sweep(k, pts, .08, .05, "copperrib", n=4, g0=.8, g1=.85)
            sweep(k, [(math.cos(a + .2) * 2.2, 1.0 * w, math.sin(a + .2) * 2.2), (math.cos(a + .25) * 2.8, .5, math.sin(a + .25) * 2.8), (math.cos(a + .3) * 3.3, .02, math.sin(a + .3) * 3.3)], .1, .16, "resin" if state < 3 else "shell", n=5, g0=.5, g1=.55)
    if state in (1, 2):   # sap running down and pooled
        for i in range(3 + 3 * (state == 2)):
            a = i * 1.7 + .4; blob(k, (math.cos(a) * 2.3, .05, math.sin(a) * 2.3), .9, .05, .7, "sap", g=.9, n=8, seed=240 + i, yaw=a)
            sweep(k, [(math.cos(a) * 1.8, 3.0 * (1 - sag), math.sin(a) * 1.8), (math.cos(a) * 2.2, 1.6, math.sin(a) * 2.2), (math.cos(a) * 2.3, .1, math.sin(a) * 2.3)], .08, .12, "sap", n=4, g0=.9, g1=.92)
    grow(k, .2); dome(k, (0, -.1, 0), 3.0, 3.0, .45, "paste", seed=7, lump=.08, n=det(k, 20, 10), rings=2, g0=.2, g1=.3)   # the warm bed it lies in


HEARTS = {"hive_heart": 0, "hive_heart_hurt": 1, "hive_heart_torn": 2, "hive_heart_dead": 3}


def write_hive(folder=None, rooms_folder=None):
    """hive.place and hive.rooms.json from one build (build_works.py calls this for the hive too); returns the rooms check's problems."""
    kits = gr.write("hive", hive_inside, {"ground": 0.0, "rooms": "hive.rooms.json"}, folder=folder); return RM.write("hive", kits[0], rooms_folder)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    opt = lambda key, d=None: argv[argv.index(key) + 1] if key in argv else d
    folder = os.path.abspath(opt("--out") or gr.kit.PLACES); rooms_folder = os.path.abspath(opt("--rooms") or RM.FOLDER); what = argv[0] if argv else "build"
    names = [a for a in argv if a in ("hive", "heart")] or ["hive", "heart"]
    if what == "build":
        bad = []
        if "hive" in names:
            bad += write_hive(folder, rooms_folder)
        if "heart" in names:
            for n, s in HEARTS.items(): gr.write(n, lambda k, s=s: heart(k, s), {"ground": 0.0}, folder=folder)
        ca = gr._load("check_assets", os.path.join(gr.BLENDER, "check_assets.py"))
        mine = (["hive"] if "hive" in names else []) + (list(HEARTS) if "heart" in names else [])
        bad += [p for p in ca.check_bug_places(folder) + ca.check_places(folder, only=mine) if any(p.startswith(n + ".place") or p.startswith(n + ":") for n in mine)]
        for p in bad: print("FAIL", p, flush=True)
        sys.stdout.flush(); os._exit(0 if not bad else 1)
    if what == "preview":
        import pictures as P_  # noqa: E402
        pics = opt("--pics"); os.makedirs(pics, exist_ok=True); P_.SAMPLES = int(opt("--samples", "8"))
        cam = P_.stage(res=(1400, 900), samples=P_.SAMPLES); mats = P_.materials(); BW.put(P_, "hive", folder, mats); P_.glb("soldier_rifle", (R + 3, 0, 4))
        P_.shoot(cam, (0, 8, 0), 30, 24, 70, (1400, 900)); P_.snap(os.path.join(pics, "preview_hive.png"))
        def cutb(k):
            hive_inside(k); k.faces = [f_ for f_ in k.faces if sum(p.y for p in f_[0]) / len(f_[0]) < UP + 1.2]
        gr.write("hive_cut", cutb, {"ground": 0.0}, folder=pics); cam = P_.stage(res=(1400, 1000), samples=P_.SAMPLES); mats = P_.materials(); BW.put(P_, "hive_cut", pics, mats); BW.put(P_, "hive_heart", folder, mats, at=(0, FLOOR, 0))
        for x in (-2, 2): P_.glb("soldier_rifle", (x + 9.5, FLOOR, 0))
        P_.shoot(cam, (0, 2, 0), 20, 60, 46, (1400, 1000)); P_.snap(os.path.join(pics, "cut_hive.png"))
        cam = P_.stage(res=(2400, 700), samples=P_.SAMPLES); mats = P_.materials()
        for i, n in enumerate(HEARTS): BW.put(P_, n, folder, mats, at=((i - 1.5) * 9, 0, 0))
        P_.glb("soldier_rifle", (-18, 0, 3)); P_.shoot(cam, (0, 2, 0), 10, 20, 42, (2400, 700)); P_.snap(os.path.join(pics, "hearts.png"))
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__": main()
