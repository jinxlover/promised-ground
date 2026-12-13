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
    put(B, name, Surf(f), "wax", [((0, .25, .42, .56, .75, 1), 10), ((.1, .42, .7, 1), 6)], share, 2.0)

def sac(B, name, c, r, share, level=.30, shrunk=0.0):
    c = A(*c); r = A(*r)
    def f(U, V):
        th = U * 2 * np.pi; ph = V * np.pi; d = np.stack([np.cos(ph), np.sin(ph) * np.cos(th), np.sin(ph) * np.sin(th)], -1); k = 1 - shrunk * (.30 + .30 * np.abs(noise(d * 2.2, 7)) + .16 * np.cos(th * 6 + ph * 3) ** 2); P = d * k[..., None] * r; return c + P, dict(t=V, u=U, fu=th * r[1], fv=V * 3 * r[0], level=P[..., 2] / r[2] + (.30 - level) if not shrunk else P[..., 2] * 0 + 1)
    put(B, name, Surf(f), "flesh", [(9, 10), (5, 6)], share, 1.6, sac=1.0, amber=.9)

def fin(B, name, ang, root_x, z0, length, span, spread, r0, share, curl=0.0):
    """One narrow fin: a thin blade on a short red root. spread 0 = folded flat along the stalk, pointing back to the foot; 1 = standing out square and swept."""
    o = A(0, np.sin(ang), np.cos(ang)); t = A(0, np.cos(ang), -np.sin(ang)); base = A(root_x, 0, z0) + o * r0
    d = unit(A(-1, 0, 0) * mix(1, .95, spread) + o * mix(.045, 1.0, spread)); wide = unit(mix(t, A(1, 0, 0), spread)); wide = unit(wide - d * np.dot(wide, d)); n = np.cross(d, wide)
    LL = mix(length, span, spread); bw = A(-1, 0, 0) * spread; pts = [base - d * .03, base + d * LL * .35 + n * curl * .2 + bw * .015, base + d * LL * .7 + n * curl * .6 + bw * .06, base + d * LL + n * curl + bw * .14]
    raw = loft(pts, curve([0, .08, .25, .6, .88, 1], A(.050, .062, .064, .050, .030, .006) * mix(.80, 1.25, spread)), curve([0, .2, .6, 1], A(.013, .0085, .0055, .003)), up=n, caps=(.04, .02), power=1.35)
    def f(U, V): P, a = raw.f(U, V); a["red"] = ss(.20, .04, V); a["tip"] = .55 * ss(.75, 1, V); return P, a
    put(B, name, Surf(f), "wax", [((0, .12, .35, .6, .85, 1), 7), ((0, .4, 1), 4)], share, 1.1)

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
    put(B, "stalk", shaft(prof, L, z, red=lambda V: .70 * ss(.12, .02, V)), "wax", [((0, .03, .08, .20, .34, .46, .62, .78, .88, .92, .95, .975, .992, 1), 15), ((0, .10, .5, .90, .97, 1), 7)]); sacs(B, z, level=-.15); nose_pits(B, z, prof=prof); s = None
    for i, an in enumerate(FINS): fin(B, f"fin_{i}", an, .50, z, .5, .36, 1.0, .090, s, curl=-.015); s = s or "fin_0"
    # the tail: a hollow throat with a wet dark lip, five petals standing open round it
    def throat(U, V): th = U * 2 * np.pi; s_ = curve([0, .25, .45, .7, 1], A(.086, .094, .076, .060, .0))(V); x = curve([0, .25, .45, .7, 1], A(.02, -.035, -.030, .10, .17))(V); return np.stack([x, np.sin(th) * s_, z + np.cos(th) * s_], -1), dict(t=V, u=U, fu=th * .08, fv=V * .3, red=.9 * ss(.1, .4, V), dry=ss(.60, .9, V))
    put(B, "throat", Surf(throat), "wax", [((0, .25, .45, .7, 1), 12), ((0, .35, 1), 6)], None, 1.2); s = None
    for i in range(5):
        an = 2 * np.pi * (i + .5) / 5; o = A(0, np.sin(an), np.cos(an)); b = A(.03, 0, z) + o * .084; raw = loft([b, b - A(.07, 0, 0) + o * .030, b - A(.135, 0, 0) + o * .085], curve([0, .4, 1], A(.040, .042, .008)), curve([0, .4, 1], A(.014, .010, .003)), up=o, caps=(.06, .03), power=1.5); nm = f"petal_{i}"
        put(B, nm, Surf(lambda U, V, raw=raw: (lambda r: (r[0], dict(r[1], red=.6 * ss(.7, .1, V) + .3, salt=.35 * ss(.4, 1, V))))(raw.f(U, V))), "wax", [((0, .4, .8, 1), 6), None], s, 1.0); s = s or nm
    return B

def spent(_):
    """Burst over the fire and lying where it fell: the foot end whole, the front split to the middle in six long peels curled back, all crusted white, on a patch of salt paste."""
    B = Plain("round_dart_spent"); B.up = 0.0; B.out = lambda P: P - A(.75, 0, 0); R0 = .092; LT = .86; zc = .105; rn = np.random.default_rng(77)
    prof = curve([0, .06, .16, .6, 1], A(.060, .082, .096, .090, .092))
    def tube(U, V):
        o = V <= .74; s = np.where(o, V / .74, 1 - (V - .74) / .26 * .45); th = (U - .5) * 2 * np.pi; rag = .045 * noise(np.stack([np.cos(th) * 1.8, np.sin(th) * 1.8, 0 * th], -1), 5) * ss(.6, 1, s); R = prof(s) * np.where(o, 1, .80); sg = .030 * np.sin(s * 2.6)
        return np.stack([s * LT + rag, np.sin(th) * R * 1.04, zc - sg + np.cos(th) * R * .97], -1), dict(t=s, u=U, fu=th * .095, fv=s * LT, red=np.clip(.55 * ss(.06, .0, s) + .55 * (1 - o * 1.0), 0, 1), salt=np.clip(.35 + .75 * ss(.4, 1, s), 0, 1), dry=(1 - o * 1.0) * ss(.80, 1, V))
    put(B, "stalk", Surf(tube), "wax", [((0, .05, .14, .35, .55, .68, .74, .80, 1), 13), ((0, .2, .55, .74, 1), 7)], None, 1.1); s = None
    for i in range(6):                                            # the peels
        an = 2 * np.pi * (i + .5) / 6; o = A(0, np.sin(an), np.cos(an)); b = A(LT - .03, 0, zc - .02) + o * R0 * .92; LP = rn.uniform(.66, .95); out = rn.uniform(.55, 1.0); g = lambda q: A(q[0], q[1], max(q[2], .022 + .012 * rn.random()))
        Rc = LP / rn.uniform(3.0, 4.2); pts = [g(b + (A(1, 0, 0) * np.sin(q) + o * (1 - np.cos(q)) * out) * Rc * (1 - .10 * q) - A(0, 0, .10) * (q / 3.6) ** 2) if q else b for q in np.linspace(0, 3.5, 7)]   # curled back on itself, lying where it meets the ground
        raw = loft(pts, curve([0, .3, .7, 1], A(.013, .012, .009, .004)), curve([0, .25, .6, .9, 1], A(.054, .070, .064, .042, .010)), up=np.cross(A(1, 0, 0), o), caps=(.03, .03), power=1.4); nm = f"peel_{i}"
        put(B, nm, Surf(lambda U, V, raw=raw: (lambda r: (r[0], dict(r[1], tip=.8 * ss(.80, 1, V), red=.45 * ss(.1, .4, U) * ss(.9, .6, U) * ss(.9, .5, V), salt=.95 * ss(.05, .5, V))))(raw.f(U, V))), "wax", [((0, .12, .26, .40, .54, .68, .82, 1), 7), ((0, .4, .75, 1), 4)], s, 1.0); s = s or nm
    for n, sg in (("l", 1), ("r", -1)): sac(B, "sac_" + n, (.44, sg * .070, zc - .02), (.22, .050, .060), None if sg > 0 else "sac_l", shrunk=1.0)
    s = None
    for i, an in enumerate((.9, 2.3, 5.4)): fin(B, f"fin_{i}", an, .80, zc - .015, .50, .26, (.20, .34, .12)[i], .088, s, curl=.06); s = s or "fin_0"
    def patch(U, V):                                              # the splash: a thin crust with arms, thickest by the split, going to nothing at its edge
        th = U * 2 * np.pi; q = np.stack([np.cos(th) * 1.5, np.sin(th) * 1.5, 0 * th], -1); far = .74 + .26 * noise(q, 3) + .22 * noise(q * 2.7, 9) + .07 * noise(q * 6.1, 10); d = V * far; x = 1.18 + np.cos(th) * d * 1.05; y = np.sin(th) * d * .88
        h = (.050 * (1 - V) ** .8 + .020 * (1 - V ** 3)) * (1 + .55 * noise(np.stack([x * 4, y * 4, 0 * x], -1), 4)) + .010 * np.exp(-((V - .86) / .07) ** 2); h = h * ss(1.0, .90, V) - .012 * ss(.93, 1, V); return np.stack([x, y, h], -1), dict(t=V, u=U, fu=th * .6, fv=V, thin=ss(.58, .96, V))
    put(B, "patch", Surf(patch, closed=True), "salt", [((0, .2, .42, .64, .82, .93, 1), 37), ((0, .45, .86, 1), 13)], None, .55); s = None
    for i in range(7):                                            # lumps of crust flung about
        a = rn.uniform(0, 6.28); d = rn.uniform(.35, 1.0); r = rn.uniform(.03, .07); nm = f"lump_{i}"; put(B, nm, lump((1.18 + np.cos(a) * d, np.sin(a) * d * .85, r * .35), (r * 1.3, r, r * .75), 30 + i), "salt", [(5, 6), None], s, .6); s = s or nm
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
        c = by[n]; r = atlas[n]; nv, nu = Q.shape[:2]; g = ao[n]; o = ndi.map_coordinates(g, np.meshgrid(np.linspace(0, g.shape[0] - 1, nv), np.linspace(0, g.shape[1] - 1, nu), indexing="ij"), order=1, mode="nearest"); lm = grid_mesh(c, 0); cv = stages.convexity(Q, NQ, 1.0)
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
