"""v0.3.10 (GAME_BIBLE 8.55): the Snuffer's dart (a missile to our men, a stalk to the bugs), a grown thing that flies to the hottest place: a dry pit on each side of its blunt dark
tip, a red strip of muscle from each down to the fins, two clear sacs by the tail. Four models, each with its own texture set, through the bugs' own stages (build.py).

    python tools/run.py --max 10 -- python tools/blender/bugs/dart.py [held_dart|held_dart_bud|round_dart|round_dart_spent] [--draft]

held_dart          carried: fins flat, tail shut. Origin at its foot, lying along +X, as a stem lies at rest: a prop on the Snuffer's "dart_1".."dart_4" sockets with no turn. 2.2 m
held_dart_bud      growing: a blunt wet bud, the same frame. 0.90 m (it and the dart push up out of the hollow stem: docs/reports/v0310-art-bug.md says how far at each share)
round_dart         in flight: fins spread, tail petals open, sacs half empty. The rounds' frame (FxRounds): nose along +Z, Y up, origin at its middle
round_dart_spent   split open in long peels, hollow, lying in a patch of white salt crust. Origin on the ground, Y up
Two levels of detail each (held things and rounds have two). Vertex colour 0, 0, 1, 1 and the Diffuse alpha all 1: no glow (round.frag), no painted shell."""
import os, sys, json
import numpy as np
from anatomy import *
import paint, build as stages
from finish import lump
from PIL import Image
ROOT = stages.ROOT; UPZ = 3.0                                    # modelled 3 m up, so that the ground of the occlusion stage doesn't shade it (the spent one lies on it)
L = 2.20

class Plain(Bug):
    def __init__(s, name): super().__init__(name, 1.0); s.rig.add("body", None, (0, 0, 0)); s.up = UPZ; s.size = 1024
def put(B, name, surf, kind, lods, share=None, dens=1.0, **k): return B.add(name, surf, kind, "body", lods, share=share, dens=dens, **k)

def shaft(prof, length, z0, amp=.006, tip=.90, tipw=.05, red=None, stripw=.050, strip=1.0, amber=None, x0=0.0, bend=0.0):
    """The stalk itself, turned round +X with a little wander. prof: radius over 0..1."""
    def f(U, V):
        th = (U - .5) * 2 * np.pi; R = prof(V); side = np.minimum(np.abs(((U - .25 + .5) % 1) - .5), np.abs(((U - .75 + .5) % 1) - .5))
        st = strip * np.exp(-(side / stripw) ** 4) * ss(.04, .10, V) * ss(tip + .035, tip - .015, V); lob = 1 + .018 * np.cos(th * 3 + 2.0 + V * 2.2) + .012 * np.cos(th * 5 + V * 4)
        R = R * lob + .0045 * st; x = x0 + V * length; wob = np.stack([0 * V, amp * np.sin(V * 5.1 + .6), amp * np.cos(V * 4.3)], -1) * np.sin(np.pi * np.clip(V * 1.05, 0, 1))[..., None]
        P = np.stack([x, np.sin(th) * R, z0 + np.cos(th) * R + bend * np.sin(np.pi * V)], -1) + wob
        a = dict(t=V, u=U, fu=th * .095, fv=V * length, tip=ss(tip - tipw, tip + tipw * .6, V + .012 * np.sin(th * 3) + .008 * np.sin(th * 7 + 1)), red=np.clip((red(V) if red else 0 * V) + st * .95, 0, 1))
        if amber: a["amber"] = amber(U, V)
        return P, a
    return Surf(f)

def pit(B, name, p, n, share, r=.031):
    """A heat pit at the tip: the Snuffer's own bowl, smaller."""
    n = unit(A(*n)); e1 = unit(A(1, 0, 0) - n * n[0]); e2 = np.cross(n, e1); rr = curve([0, .25, .42, .56, .75, 1], A(1.95, 1.48, 1.14, .88, .60, 0) * r); hh = curve([0, .25, .42, .56, .75, 1], A(-.016, .009, .021, .018, .0115, .0105))
    def f(U, V): th = U * 2 * np.pi; return p + e1 * (np.cos(th) * rr(V))[..., None] * 1.25 + e2 * (np.sin(th) * rr(V))[..., None] + n * hh(V)[..., None], dict(t=V, u=U, fu=th * r, fv=V * r * 2, tip=1.0, dry=ss(.52, .63, V))
    put(B, name, Surf(f), "wax", [((0, .25, .42, .56, .75, 1), 9), ((.1, .42, .7, 1), 6)], share, 2.0)

def sac(B, name, c, r, share, shrunk=0.0, lods=((9, 10), (5, 6))):
    """A clear sac of dark resin half sunk in the stalk. No liquid line: the stalk lies, stands and flies, so a line would be wrong in two of the three (paint.py "amber", "core")."""
    c = A(*c); r = A(*r); sg = np.sign(c[1]) or 1.0
    def f(U, V):
        th = U * 2 * np.pi; ph = V * np.pi; d = np.stack([np.cos(ph), np.sin(ph) * np.cos(th), np.sin(ph) * np.sin(th)], -1); k = 1 - shrunk * (.30 + .30 * np.abs(noise(d * 2.2, 7)) + .16 * np.cos(th * 6 + ph * 3) ** 2) + (1 - shrunk) * .06 * noise(d * 2.4, 12); P = d * k[..., None] * r
        return c + P, dict(t=V, u=U, fu=th * r[1], fv=V * 3 * r[0], core=np.clip(.60 * np.sqrt(np.clip(1 - d[..., 0] ** 2 - d[..., 2] ** 2, 0, 1)) - .5 * shrunk, 0, 1), neck=.25 + .75 * ss(.55, 1, np.abs(d[..., 0])))
    put(B, name, Surf(f), "flesh", list(lods), share, 1.6, sac=1.0, amber=.95)

def fin(B, name, ang, root_x, z0, length, span, spread, r0, share, curl=0.0, lods=(((0, .12, .35, .6, .85, 1), 7), ((0, .4, 1), 4))):
    """One narrow fin: a thin blade on a short red root. spread 0 = folded flat along the stalk, pointing back to the foot; 1 = standing out square and swept."""
    o = A(0, np.sin(ang), np.cos(ang)); t = A(0, np.cos(ang), -np.sin(ang)); base = A(root_x, 0, z0) + o * r0
    d = unit(A(-1, 0, 0) * mix(1, .95, spread) + o * mix(.045, 1.0, spread)); wide = unit(mix(t, A(1, 0, 0), spread)); wide = unit(wide - d * np.dot(wide, d)); n = np.cross(d, wide)
    LL = mix(length, span, spread); bw = A(-1, 0, 0) * spread; pts = [base - d * .03, base + d * LL * .35 + n * curl * .2 + bw * .015, base + d * LL * .7 + n * curl * .6 + bw * .06, base + d * LL + n * curl + bw * .14]
    raw = loft(pts, curve([0, .08, .25, .6, .88, 1], A(.050, .062, .064, .050, .030, .006) * mix(.80, 1.25, spread)), curve([0, .2, .6, 1], A(.013, .0085, .0055, .003)), up=n, caps=(.04, .02), power=1.35)
    def f(U, V): P, a = raw.f(U, V); a["red"] = ss(.20, .04, V); a["tip"] = .55 * ss(.75, 1, V); return P, a
    put(B, name, Surf(f), "wax", list(lods), share, 1.1)

PROF = curve([0, .015, .04, .11, .20, .33, .43, .55, .72, .84, .90, .945, .975, .992, 1], A(.070, .094, .104, .102, .101, .098, .092, .089, .091, .096, .098, .088, .064, .036, .0))
def nose_pits(B, z0, length=L, prof=PROF, x0=0.0):
    s = None
    for k, sg in (("l", 1), ("r", -1)):
        v = .942; R = float(prof(v)); slope = float(prof(v + .01) - prof(v - .01)) / (.02 * length); pit(B, "pit_" + k, A(x0 + v * length, sg * (R - .006), z0), A(-slope, sg, 0), s); s = s or "pit_l"
def sacs(B, z0, **k):
    s = None
    for n, sg in (("l", 1), ("r", -1)): sac(B, "sac_" + n, (.46, sg * .064, z0), (.245, .062, .070), s, **k); s = s or "sac_l"
FINS = [np.pi * q for q in (.25, .75, 1.25, 1.75)]

def held(_):
    B = Plain("held_dart"); z = B.up; B.out = lambda P: P - A(0, 0, B.up)
    put(B, "stalk", shaft(PROF, L, z, red=lambda V: .75 * ss(.085, .02, V)), "wax", [((0, .02, .05, .09, .20, .34, .46, .62, .78, .88, .92, .95, .975, .992, 1), 15), ((0, .09, .5, .90, .97, 1), 7)], dens=1.0); sacs(B, z); nose_pits(B, z); s = None
    for i, an in enumerate(FINS): fin(B, f"fin_{i}", an, .86, z, .58, .30, 0.0, .094, s); s = s or "fin_0"
    return B

def bud(_):
    """The bud: blunt and fat, sheath leaves closing over a pale tip, wet dark red at the foot."""
    B = Plain("held_dart_bud"); z = B.up; B.size = 512; B.out = lambda P: P - A(0, 0, B.up); LB = .90; prof = curve([0, .06, .2, .5, .75, .88, .95, 1], A(.045, .066, .075, .078, .080, .066, .042, .0))
    put(B, "stalk", shaft(prof, LB, z, red=lambda V: .95 * ss(.95, .35, V), tip=.97, tipw=.03, strip=0, amp=.004), "wax", [((0, .04, .15, .4, .65, .82, .92, .97, 1), 12), ((0, .15, .75, .93, 1), 7)]); s = None
    for i in range(5):                                            # sheath leaves, pressed on, their tips turned out a little
        an = 2 * np.pi * i / 5 + .3; o = A(0, np.sin(an), np.cos(an)); t = A(0, np.cos(an), -np.sin(an)); base = A(.30, 0, z) + o * .070; nm = f"leaf_{i}"
        raw = loft([base, base + A(.22, 0, 0) + o * .016, base + A(.43, 0, 0) + o * .010, base + A(.56, 0, 0) + o * .020], curve([0, .3, .7, 1], A(.050, .052, .040, .006)), curve([0, .3, .7, 1], A(.016, .013, .009, .003)), up=o, caps=(.06, .03), power=1.5)
        put(B, nm, Surf(lambda U, V, raw=raw: (lambda r: (r[0], dict(r[1], red=.92 * ss(1.1, .35, V))))(raw.f(U, V))), "wax", [((0, .2, .5, .8, 1), 7), ((0, .5, 1), 4)], s, 1.0); s = s or nm
    return B

def flying(_):
    B = Plain("round_dart"); z = B.up; mid = L * .47
    B.out = lambda P: (lambda q: np.stack([q[..., 1], -q[..., 0], q[..., 2]], -1))(P - A(mid, 0, B.up))                 # the nose to -Y in Blender, which is +Z in the game
    prof = curve([0, .03, .07, .11, .20, .33, .43, .55, .72, .84, .90, .945, .975, .992, 1], A(.088, .080, .088, .096, .097, .095, .090, .088, .090, .096, .097, .086, .062, .034, .0))
    put(B, "stalk", shaft(prof, L, z, red=lambda V: .70 * ss(.12, .02, V)), "wax", [((0, .04, .10, .24, .44, .68, .86, .92, .955, .983, 1), 14), ((0, .10, .5, .90, .97, 1), 7)]); sacs(B, z); nose_pits(B, z, prof=prof); s = None
    for i, an in enumerate(FINS): fin(B, f"fin_{i}", an, .50, z, .5, .36, 1.0, .090, s, curl=-.015); s = s or "fin_0"
    # the tail: a hollow throat with a wet dark lip, five petals standing open round it
    def throat(U, V): th = U * 2 * np.pi; s_ = curve([0, .25, .45, .7, 1], A(.086, .094, .076, .060, .0))(V); x = curve([0, .25, .45, .7, 1], A(.02, -.035, -.030, .10, .17))(V); return np.stack([x, np.sin(th) * s_, z + np.cos(th) * s_], -1), dict(t=V, u=U, fu=th * .08, fv=V * .3, red=.9 * ss(.1, .4, V), dry=ss(.60, .9, V))
    put(B, "throat", Surf(throat), "wax", [((0, .25, .45, .7, 1), 10), ((0, .35, 1), 5)], None, 1.2); s = None
    for i in range(5):
        an = 2 * np.pi * (i + .5) / 5; o = A(0, np.sin(an), np.cos(an)); b = A(.03, 0, z) + o * .084; raw = loft([b, b - A(.07, 0, 0) + o * .030, b - A(.135, 0, 0) + o * .085], curve([0, .4, 1], A(.040, .042, .008)), curve([0, .4, 1], A(.014, .010, .003)), up=o, caps=(.06, .03), power=1.5); nm = f"petal_{i}"
        put(B, nm, Surf(lambda U, V, raw=raw: (lambda r: (r[0], dict(r[1], red=.6 * ss(.7, .1, V) + .3, salt=.35 * ss(.4, 1, V))))(raw.f(U, V))), "wax", [((0, .4, .8, 1), 6), None], s, 1.0); s = s or nm
    return B

def spent(_):
    """Burst over the fire and lying where it fell: the foot end whole, the front split to the middle and fanned open like a seed pod, its six long peels lying out round the dark hollow
    inside, and over it all the wet salt paste it was grown to carry: a thick wet middle, round runs, splashes and crumbs. The last soft whitening round it is the game's ground mark."""
    B = Plain("round_dart_spent"); B.up = 0.0; B.out = lambda P: P - A(.75, 0, 0); R0 = .096; LT = .84; zc = .104; rn = np.random.default_rng(78)
    prof = curve([0, .06, .16, .6, .86, 1], A(.060, .082, .096, .091, .098, .112))
    def tube(U, V):
        o = V <= .70; s = np.where(o, V / .70, 1 - (V - .70) / .30 * .62); th = (U - .5) * 2 * np.pi; rag = .035 * np.cos(th * 6) * ss(.75, 1, s); R = prof(s) * np.where(o, 1, .86 - .10 * ss(.7, .4, s)); sg = .030 * np.sin(s * 2.6)
        return np.stack([s * LT + rag, np.sin(th) * R * 1.04, zc - sg + np.cos(th) * R * .97], -1), dict(t=s, u=U, fu=th * .095, fv=s * LT, red=np.clip(.55 * ss(.06, .0, s) + .80 * (1 - o * 1.0), 0, 1), salt=np.clip(.30 + .55 * ss(.5, 1, s) * np.where(o, 1, .4), 0, 1), dry=(1 - o * 1.0) * ss(.82, 1, V))
    put(B, "stalk", Surf(tube), "wax", [((0, .05, .14, .40, .62, .70, .78, 1), 12), ((0, .2, .70, .80), 7)], None, 1.1); s = None
    for i, (an, LP, fan, hump) in enumerate(((.10, 1.04, .26, .22), (1.05, 1.00, .66, .13), (2.05, .86, 1.10, .03), (3.20, .72, .10, .0), (4.15, .94, 1.00, .04), (5.25, 1.08, .56, .16))):   # the peels: 0 is the one on top. Broad ribbons, hollow side in, their dark tips curled
        o = A(0, np.sin(an), np.cos(an)); b = A(LT - .035, 0, zc) + o * R0 * .93; side = A(0, np.sign(o[1]) if abs(o[1]) > .2 else (.25 if i else -.25), 0); run = unit(A(np.cos(fan), 0, 0) + side * np.sin(fan)); g0 = .026 + .003 * i; q = np.linspace(0, 1, 9); d = LP * .80 * q
        z = mix(b[2], g0, ss(0, .62 if hump > .1 else .34, q)) + hump * np.sin(np.pi * np.clip(q / .85, 0, 1)) ** 1.2 * (1 - .35 * q); pts = [b + run * x + o * A(0, 1, 0) * .05 * np.sin(np.pi * min(x / .4, 1)) for x in d]; pts = [A(p[0], p[1], z_) for p, z_ in zip(pts, z)]; e = pts[-1]; rc = LP * .085   # then a round curl, up and a little back
        pts += [e + run * rc * np.sin(a) * 1.15 + A(0, 0, rc * (1 - np.cos(a))) for a in (.55, 1.1, 1.65, 2.2)]; pts = np.array(pts); dd = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]; C = CubicSpline(dd / dd[-1], pts, axis=0); S0 = np.cross(o, A(1, 0, 0)); fl = np.cross(A(0, 0, 1), run); fl = fl * (1 if fl @ S0 >= 0 or abs(o[2]) > .9 and i == 0 else 1); fl = fl * np.sign(fl @ S0 + 1e-9); way = np.sign(np.cross(unit(C(.02) - C(0.)), S0) @ o)
        def rib(U, V, C=C, S0=S0, fl=fl, way=way, i=i, L_=dd[-1]):                                                             # a ribbon with a cupped section: the outer skin u 0 .. 0.5, the wet inside 0.5 .. 1
            T = unit(C(np.minimum(V + 2e-3, 1)) - C(np.maximum(V - 2e-3, 0))); k = ss(.02, .38, V)[..., None]; S_ = S0 * (1 - k) + fl * k; S_ = unit(S_ - T * (S_ * T).sum(-1, keepdims=True)); N = np.cross(T, S_) * way
            w = curve([0, .10, .30, .55, .76, .90, 1], A(.052, .072, .092, .084, .056, .028, .004))(V); inn = U > .5; x = np.where(inn, (1 - U) * 4 - 1, U * 4 - 1); cup = .034 * ss(.8, .1, V) + .010; th_ = .013 * np.sqrt(np.clip(1 - np.abs(x) ** 4, 0, 1)); P = C(V) + S_ * (w * x)[..., None] - N * (cup * x * x + np.where(inn, th_, 0))[..., None]; P[..., 2] = np.maximum(P[..., 2], .008)
            return P, dict(t=V, u=U, fv=V * L_, fu=x * w, red=np.where(inn, .50, 0) * ss(.95, .70, V) * ss(1.0, .6, np.abs(x)), tip=.9 * ss(.86, .98, V), salt=np.where(inn, .36 + .26 * ss(.1, .6, V), .30 + .40 * ss(.05, .6, V)))
        nm = f"peel_{i}"; put(B, nm, Surf(rib), "wax", [((0, .09, .28, .52, .72, .83, .92, 1), (0, .125, .375, .5, 1)), ((0, .48, 1), (0, .25, .5, 1))], s, 1.0); s = s or nm
    sac(B, "sac_l", (.44, .070, zc - .02), (.22, .050, .060), None, 1.0, ((5, 7), (3, 5))); sac(B, "sac_r", (.44, -.070, zc - .02), (.22, .050, .060), "sac_l", 1.0, ((5, 7), (3, 5)))
    s = None
    for i, an in enumerate((.9, 2.3, 5.4)): fin(B, f"fin_{i}", an, .74, zc - .015, .50, .26, (.20, .34, .12)[i], .088, s, curl=.06, lods=(((0, .3, .7, 1), 5), ((0, .4, 1), 4))); s = s or "fin_0"
    def patch(U, V):
        """Thick wet paste by the split. Its edge is a low rounded bead with no corner in it."""
        th = U * 2 * np.pi; far = .50 * (1 + .20 * np.cos(th - .1) + .09 * np.sin(th * 2 + 1.1) + .07 * np.sin(th * 3 + .4)); d = V * far; x = 1.14 + np.cos(th) * d * 1.06; y = np.sin(th) * d * .92; q = np.stack([x * 3.4, y * 3.4, 0 * x], -1)
        h = .058 * ss(.95, .0, V) * (1 + .8 * noise(q, 4)) + .018 * np.sqrt(np.clip(1 - V ** 5, 0, 1)) * (1 + .5 * noise(q * 1.9, 6)) - .006 * ss(.95, 1, V)
        return np.stack([x, y, h], -1), dict(t=V, u=U, fu=th * .55, fv=V * .55, wet=ss(.75, .25, V), thin=.8 * ss(.86, 1.0, V))
    put(B, "patch", Surf(patch, closed=True), "salt", [((0, .45, .82, 1), 25), ((0, .70, 1), 11)], None, .75); s = None
    # what ran and what was thrown: (which way, how far its middle is, half length, half width). The first four are tongues that still hang on to the middle, the others lie clear
    for i, (a, d, l, w) in enumerate(((.12, .62, .34, .120), (.85, .46, .28, .100), (5.60, .50, .31, .110), (4.60, .40, .24, .095), (.50, 1.04, .085, .070), (2.05, .74, .070, .055), (5.10, .88, .080, .060), (6.02, 1.16, .065, .052))):
        def drop(U, V, a=a, d=d, l=l, w=w, i=i):
            th = U * 2 * np.pi; c, n = np.cos(th), np.sin(th); fat = 1 - .22 * c * (l > .15) + .06 * np.sin(th * 3 + i); p = np.sign(c) * np.abs(c) ** .8 * l * V; t = np.sign(n) * np.abs(n) ** .9 * w * fat * V; x = 1.14 + np.cos(a) * (d + p) - np.sin(a) * t; y = (np.sin(a) * (d + p) + np.cos(a) * t) * .92
            return np.stack([x, y, .022 * np.sqrt(np.clip(1 - V ** 3, 0, 1)) - .004 * ss(.9, 1, V) - .030 * (l > .15) * ss(.1, -.9, c * V)], -1), dict(t=V, u=U, fu=th * w, fv=V * w, wet=.35 * ss(.8, .2, V), thin=.8 * ss(.80, 1, V))
        nm = f"drop_{i}"; put(B, nm, Surf(drop), "salt", [((0, .66, 1), 11 if i < 4 else 8), ((0, 1), 7) if i < 3 else None], s, 1.0); s = s or nm
    s = None
    for i in range(4):                                            # crumbs of crust
        a = rn.uniform(0, 6.28); d = rn.uniform(.50, .95); r = rn.uniform(.016, .034); nm = f"lump_{i}"; put(B, nm, lump((1.12 + np.cos(a) * d, np.sin(a) * d * .85, r * .35), (r * 1.3, r, r * .75), 30 + i), "salt", [(4, 5), None], s, .9, calm=.15); s = s or nm
    return B

MODELS = {"held_dart": (held, 1.1, .12), "held_dart_bud": (bud, .5, .12), "round_dart": (flying, None, None), "round_dart_spent": (spent, None, None)}

def make(name, draft):
    fn, h, r_ = MODELS[name]; B = fn(None); B.S = 1.0; comps = B.c; by = {c.name: c for c in comps}; size = B.size // (2 if draft else 1); stages.counts(comps); atlas = pack(comps, size); work = os.path.join(stages.WORK, name); os.makedirs(work, exist_ok=True); fine = {}
    for c in comps:
        if c.share: continue
        U, V = island_grid(atlas[c.name]); P, at = c.surf(U, V); out = outward(c); N = normals(P, out, c.surf.closed); at.update(c.attr); hh, m = paint.relief(c.kind, P, at, 1.0); Q = P + N * np.asarray(hh)[..., None]
        if c.surf.closed: Q[:, -1] = Q[:, 0]
        fine[c.name] = (Q, normals(Q, out, c.surf.closed), at, m)
    stages.occlusion(B, comps, fine, atlas, work, draft); ao = np.load(os.path.join(work, "ao_out.npz"))
    Dif = np.full((size, size, 3), .2, F); Nor = np.tile(np.array([.5, .5, 1], F), (size, size, 1)); Arm = np.tile(np.array([1, .6, 0], F), (size, size, 1))
    for n, (Q, NQ, at, m) in fine.items():
        c = by[n]; r = atlas[n]; nv, nu = Q.shape[:2]; g = ao[n]; o = ndi.map_coordinates(g, np.meshgrid(np.linspace(0, g.shape[0] - 1, nv), np.linspace(0, g.shape[1] - 1, nu), indexing="ij"), order=1, mode="nearest"); o = .45 + .55 * o if c.name.startswith(("peel", "lump")) else o; lm = grid_mesh(c, 0); cv = stages.convexity(Q, NQ, 1.0)
        alb, rough, _ = paint.colour(c.kind, Q, at, m, 1.0, cv, o)
        if c.kind == "flesh": alb = alb * paint.SOFT                                  # the clear skins are painted for a bug's body (paint.py SOFT); a prop's colour is drawn as it is
        place(Dif, alb, r); place(Nor, tangent_map(c, lm, NQ, r) * .5 + .5, r); place(Arm, np.stack([np.clip(.18 + .82 * o * (1 - .35 * np.clip(-cv, 0, 1)), 0, 1), np.clip(rough, .05, 1) * np.ones_like(o), np.zeros_like(o)], -1), r)
    d = os.path.join(ROOT, "assets", "textures", "models", name, "body"); os.makedirs(d, exist_ok=True); Dif = np.concatenate([stages.srgb(Dif), np.ones((size, size, 1), F)], -1)
    for n, im in (("Diffuse", Dif), ("nor_gl", Nor), ("arm", Arm)): Image.fromarray((np.clip(im, 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(d, n + ".png"))
    lods = [assemble(comps, B.rig, atlas, size, k) for k in range(2)]; turn = B.out(np.eye(3) + A(0, 0, 0)) - B.out(np.zeros((3, 3)))        # rows: where +X, +Y, +Z go
    lods = [dict(l, P=B.out(l["P"]), N=l["N"] @ turn, T=np.c_[l["T"][:, :3] @ turn, l["T"][:, 3]]) for l in lods]; write_glb(os.path.join(ROOT, "assets", "models", name + ".glb"), lods, "own.body")
    if h: json.dump({"_": f"Written by tools/blender/bugs/dart.py (v0.3.10). A Snuffer's dart, {'carried' if name == 'held_dart' else 'growing'}: origin at its foot, along +X.", "height": h, "radius": r_, "acts": {}, "looks": {}, "glow": [0, 0, 0]}, open(os.path.join(ROOT, "assets", "models", name + ".body.json"), "w", encoding="utf-8", newline="\n"), indent=1)
    P = yup(lods[0]["P"]); print(name, "triangles", [len(l["tri"]) for l in lods], "from", P.min(0).round(3), "to", P.max(0).round(3), flush=True)

if __name__ == "__main__":
    a = sys.argv[1:]
    for n in ([x for x in a if x in MODELS] or MODELS): make(n, "--draft" in a)
