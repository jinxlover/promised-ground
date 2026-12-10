"""Verger (our men call it the Hill bug), v0.3.3 (v033-hill, GAME_BIBLE 8.42): it plants hillsides, and in war it fills our trenches. A low, wide hill of blue-black heavy-ore
plates on short thick splayed legs; on its back a mat of living fungus (the planet's own: mauve-grey, fleshy edges, short curled fronds, pale lilac caps, loose sods hanging
at the flanks) that it carries to lay down; in front a ploughshare: a V-shaped cutting edge at the ground sweeping up and back into two twisted mouldboards, polished pale
by the earth, that turn the soil out to both sides. Never a spade, never a scoop, nothing like the Tunnel bug's upright spade-shield (bier.py). Behind the head a ringed
collar of soft wine-red flesh: the joint, where the head swings to turn the soil; the mat stops short of it. Six small eyes above the boards, none forward. Nothing glows.

Built at the Tunnel bug's working scale (its kit, its legs and plates) and written out at EXPORT of it, 10 m to the top of the mat (bodies.json bug_verger height 10,
radius 7): the model, its gore and its clips' root paths are scaled together (as chrism.py). python tools/run.py --max 10 -- python tools/blender/bugs/build.py verger
python tools/run.py --max 10 -- python tools/blender/bugs/anim.py verger"""
import os
from anatomy import *
import finish, heavy
from bier import guard
from finish import lump, LOOKS

TOP = 6.28                                                        # the top of the mat at the working scale
EXPORT = 10.0 / TOP                                               # -> 10 m (bodies.json bug_verger height)
WALK, RUN = 1.0 / EXPORT, 1.8 / EXPORT                            # bodies.json walk 1.0, run 1.8 m/s, at the working scale
VERGER = dict(ts=3.0, walk=(WALK, 3.2, .74, .075), run=(RUN, 2.3, .62, .09), bob=.022, kind="claw", roll=.45)

def build():
    S = 6.0; B = Bug("bug_verger", S, ((1.85, 1.70), (1.70, 1.55), (1.65, 1.7))); g = B.rig; B.band = 1.35; B.export = EXPORT
    B.looks = dict(LOOKS, plain=ORE, heavy=ORE)                  # its shell is always plain (the rules): the plain look is its own blue-black heavy ore
    line = CubicSpline([0, .20, .40, .58, .78, 1], [A(3.90, 0, 2.70), A(2.50, 0, 3.10), A(.55, 0, 3.28), A(-1.35, 0, 3.05), A(-3.55, 0, 2.42), A(-5.60, 0, 1.70)], axis=0); X = lambda s: line(np.asarray(s))
    g.add("body", None, (.20, 0, 2.55)); g.add("abd_a", "body", (-1.50, 0, 2.60)); g.add("abd_b", "abd_a", (-3.50, 0, 2.20)); g.add("neck", "body", (2.95, 0, 2.55)); g.add("head", "neck", (3.85, 0, 2.30))
    def w(P):
        x = P[:, 0]; a = ss(-.45, -2.35, x); b = ss(-2.6, -4.3, x); n = ss(2.6, 3.55, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .25, .42, .58, .74, .88, 1], [.65, 1.28, 2.40, 2.80, 2.63, 2.13, 1.46, .27], [.40, .82, 1.42, 1.72, 1.56, 1.20, .84, .20], [.60, 1.00, 1.66, 1.90, 1.85, 1.57, 1.05, .21], w,
         slits=[(.46, .25, .26), (.53, .25, .30), (.60, .25, .31), (.67, .25, .30), (.74, .25, .26), (.81, .25, .21)], lods=((21, 17), (11, 10), (4, 5)), segs=11)
    ridged = lambda a, b: .16 * np.abs(np.sin(b * np.pi * 3.5)) ** 3 * ss(.08, .55, a) * (1 - .4 * np.abs(b))      # low ridges across the plates: earth slides off them
    k = dict(jag=.10, thick=.17, keel_w=.11, side_wave=.02, bumps=ridged)
    hood(B, "plate_1", "plate_1", "plate_1", X, .00, .255, [1.45, 2.20, 2.65, 2.85], [.95, 1.35, 1.62, 1.75], keel=.10, flare=.16, dip=.10, chev=.40, lobe=.16, corner=.50, low=.62, phi=1.74, seed=33, ridges=.04, **k)
    hood(B, "plate_2", "plate_2", "plate_2", X, .215, .430, [2.50, 2.95, 3.22, 3.32], [1.55, 1.85, 2.02, 2.10], keel=.08, flare=.15, dip=.09, chev=.40, lobe=.18, corner=.46, low=.52, phi=1.66, seed=34, ridges=.045, **k)
    hood(B, "plate_3", "plate_3", "plate_3", X, .390, .605, [2.92, 3.18, 3.34, 3.40], [1.82, 1.98, 2.10, 2.15], keel=.07, flare=.15, dip=.08, chev=.40, lobe=.18, corner=.44, low=.48, phi=1.62, seed=35, ridges=.045, **k)
    hood(B, "plate_4", "plate_4", "plate_4", X, .565, .765, [2.70, 2.92, 3.05, 3.08], [1.66, 1.80, 1.90, 1.95], keel=.08, flare=.14, dip=.08, chev=.40, lobe=.17, corner=.42, low=.45, phi=1.60, seed=36, ridges=.045, **k)
    hood(B, "plate_5", "plate_5", "plate_5", X, .725, .885, [2.20, 2.38, 2.45, 2.45], [1.32, 1.44, 1.50, 1.53], keel=.10, flare=.13, dip=.07, chev=.38, lobe=.15, corner=.40, low=.45, phi=1.58, seed=37, ridges=.045, **k)
    hood(B, "tail_1", "abd_b", None, X, .850, .980, [1.55, 1.68, 1.66], [.95, 1.02, 1.02], keel=.14, flare=.20, dip=.06, chev=.36, lobe=.12, corner=.34, low=.48, phi=1.62, seed=38, **k)
    hood(B, "tail_2", "abd_b", None, X, .950, 1.07, [1.00, 1.00, .66], [.58, .56, .43], keel=.16, flare=.09, dip=.0, chev=.50, lobe=.08, corner=.26, low=.6, phi=1.9, seed=39, lods=[((0, .3, .5, .6, 1), 9), ((0, .6, 1), 5), ((0, .59, 1), 3)], **k)
    for i, (s, pa) in enumerate(((.02, "body"), (.23, "body"), (.40, "body"), (.575, "abd_a"), (.735, "abd_b"))): g.add(f"plate_{i + 1}", pa, X(s) + A(0, 0, 1.2))
    # the living mat on plates 2 to 5 (each rides its plate: a plate shot off takes its turf with it); none on the first, so the joint behind the head lies bare
    for i, (pl, a0, a1, b0, T, nf) in enumerate((("plate_2", .14, .97, .80, .46, 7), ("plate_3", .05, .97, .82, .52, 8), ("plate_4", .05, .97, .80, .46, 7), ("plate_5", .06, .92, .74, .36, 5))):
        mat(B, pl, a0, a1, b0, T, nf, 50 + i, first=i == 0)
    # short thick legs, splayed wide: the weight spread on soft ground
    leg(B, "leg_l1", [(1.62, 1.75, 1.95), (2.10, 2.75, 2.00), (2.80, 3.75, 2.55), (3.10, 4.15, .90), (3.50, 4.40, .20)], (.84, .78, .60, .37), pillar=1.0, thorns=.45, tn=(3, 4))
    leg(B, "leg_l2", [(-1.88, 1.75, 1.90), (-2.40, 2.73, 1.95), (-3.25, 3.72, 2.50), (-3.95, 4.12, .90), (-4.45, 4.38, .20)], (.84, .80, .61, .37), pillar=1.0, thorns=.45, tn=(3, 4))
    for nm in ("leg_l1", "leg_l2"):                               # armour over the thigh and shin, as the Tunnel bug's
        for seg, jn, u, a, b, wd in (("_fem", "_b", .5, .34, .80, .95), ("_tib", "_c", .5, .10, .66, 1.05)):
            sf = B.by(nm + seg).surf; q0, n0, _, _ = on(sf, u, a); q1, n1, _, _ = on(sf, u, b); q2, n2, _, _ = on(sf, u, (a + b) / 2); R = .70 if seg == "_fem" else .56; ax = unit(q1 - q0)
            cd = lambda t, q0=q0, q1=q1, q2=q2, n2=n2: (q0 + (q1 - q0) * t[..., None] + n2 * (.12 * np.sin(np.pi * t))[..., None] - n2 * R * .70)
            B.add(nm + seg + "_guard", guard(cd, ax, n2, R * 1.02, R * wd, 1.15, .09), "plate", nm + jn, [((0, .2, .42, .54, .6, .68, 1), 9), ((0, .3, .6, 1), 5), None], both=True, part=nm, dens=.8)
    # two short digging arms under the head: a thick claw each, scraping the cut clean ahead of the share
    sickle(B, (2.70, 1.20, 1.45), (3.10, 1.65, 1.05), (3.60, 1.70, .75), [(-.18, 0, .12), (.26, .06, .02), (.58, .02, -.28), (.74, -.12, -.58)], .50, .42, .32, .44, teeth=4, tooth=.75, tv=(.30, .80), hook=.45)
    # the head: a low wedge behind the share, six small eyes high at the back corners, short feelers laid back over the boards
    head(B, [(3.45, 0, 2.50), (4.25, 0, 2.12), (4.90, 0, 1.62), (5.15, 0, 1.18)], curve([0, .12, .3, .5, .7, .88, 1], A(.85, 1.02, 1.00, .90, .74, .55, .34)), curve([0, .12, .3, .5, .7, .88, 1], A(.60, .74, .70, .60, .48, .36, .26)),
         EYES, dict(len=.50, r=.22, gap=.36), dict(len=1.7, r=.048, u=.20, v=.30, dirs=[(.2, .45, .85), (-.6, .55, .4), (-.8, .3, -.2)]), crest=.10, cowl=.18,
         lods=((0, .05, .12, .19, .30, .42, .50, .58, .66, .74, .84, .94, 1), 13), low=((7, 9), (4, 5)))
    share(B)
    collar(B)
    fl = B.by("flesh").surf; rn = np.random.default_rng(5); h0 = hairs(B, fl, "abd_b", None, [(.5 + x, v, rn.uniform(.6, 1.2)) for x in (.24, -.24, .30, -.30) for v in (.88, .92, .96)], .70, .018, name="ha", lean=.6)
    finish.gore(B); B.finish = lambda atlas, size, root_: finish.write(B, atlas, size, root_, ACTS, 10.0, 7.0, {"load": "plate_3", "mouth": "head"}); return B

# its own heavy ore, blue-black (GAME_BIBLE 8.42), the worn edges a paler blue-grey: shell (linear), roughness, metal, wear. The shared "heavy" look is a neutral dark grey.
ORE = ([.024, .031, .056], .32, .35, [.30, .35, .44])

EYES = [(.215, .30, .085), (.250, .36, .072), (.285, .28, .062)]    # high on the back corners of the head, above the boards: none look forward

def mat(B, pl, a0, a1, b0, T, nf, seed, first=False):
    """The fungus mat over one plate: a soft knobbly lens laid on the plate's top (sf.top), thickest in the middle, rolling down to it at the edges; fronds and caps on it,
    and two loose sods hanging over each flank. Everything is weighted to the plate (a part is whole joints)."""
    sf = B.by(pl).surf; top = sf.top; rn = np.random.default_rng(seed); nm = pl + "_mat"; tp = lambda a, b, off: top(np.array([[a]], float), np.array([[b]], float), np.array([[off]], float))[0, 0]
    def lens(U, V, lift=1.0):
        b = (U * 2 - 1) * b0; on_ = V <= .5; a = np.where(on_, V / .5, (1 - V) / .5); aa = a0 + (a1 - a0) * a
        edge = np.sin(np.pi * np.clip(a, 0, 1)) ** .55 * np.sqrt(np.maximum(1 - (np.abs(b) / b0) ** 2.6, 0))
        q = np.stack([aa * 5.0, b * 3.6, np.full_like(aa, seed * .37)], -1); lump_ = 1 + .65 * noise(q, seed) + .35 * noise(q * 2.4, seed + 1)
        h = T * edge * np.clip(lump_, .25, 2) * np.where(on_, 1.0, -.10) * lift
        P = top(aa, b, -h); return P, dict(t=a, u=U, fu=b * 3.2, fv=aa * 4.0, flesh=ss(.35, .05, edge) * .8 + np.where(on_, 0, .5), a=aa, b=b)
    s = Surf(lambda U, V: lens(U, V), closed=False)
    B.add(nm, s, "turf", pl, [((0, .04, .10, .18, .28, .38, .46, .5, .7, 1), 15), ((0, .12, .28, .42, .5, .75, 1), 7), ((0, .25, .5, 1), 4) if first else None], part=pl, dens=.9)
    f0 = c0 = None
    for i in range(nf):                                           # short fat curled fronds and pale caps, standing out of the mat
        a = rn.uniform(.15, .85); b = rn.uniform(-.65, .65) * b0; P, _ = lens(np.array([[(b / b0 + 1) / 2]]), np.array([[a * .5]])); p = P[0, 0]; up = unit(p - tp(a0 + (a1 - a0) * a, b, 0.0) + A(0, 0, .4))
        if i % 2 == 0:
            L = T * rn.uniform(.75, 1.1); d = unit(up + A(rn.uniform(-.5, .5), rn.uniform(-.5, .5), 0)); n_ = f"{pl}_frond{i}"
            B.add(n_, thorn(p - up * T * .25, d, L, L * .36, bend=A(rn.uniform(-1, 1), rn.uniform(-1, 1), -1.4), flat=1.4), "turf", pl, [((0, .2, .5, .8, 1), 6), None, None], part=pl, share=f0, flesh=.75, dens=.5); f0 = f0 or n_
        else:
            r = T * rn.uniform(.45, .75); n_ = f"{pl}_cap{i}"
            B.add(n_, ball(p + up * r * .25, (r * .55, r, r * .9), frame(up)), "turf", pl, [(5, 7), None, None], part=pl, share=c0, cap=1.0, dens=.5); c0 = c0 or n_
    s0 = None
    for side in (1, -1):                                          # loose sods hanging over the flanks: earth with the mat still on it
        for j, a in enumerate((.35, .70)):
            p = tp(a0 + (a1 - a0) * a, side * b0 * 1.02, -T * .2); r = T * rn.uniform(.9, 1.3); n_ = f"{pl}_sod{'l' if side > 0 else 'r'}{j}"
            B.add(n_, lump(p - A(0, 0, r * .8) + A(0, side * r * .25, 0), (r * 1.4, r * .55, r), seed + 7 * j + (side > 0), frame(A(1, 0, -.15))), "turf", pl, [(6, 8), (4, 5) if j == 0 else None, None], part=pl, share=s0, soil=.75, dens=.6); s0 = s0 or n_

def share(B):
    """The ploughshare (GAME_BIBLE 8.42): a V-shaped cutting edge at the ground, the point forward; each half sweeps up and back into a twisted mouldboard that turns the slice
    out to its side. A thin shell with its own thickness (front face, the top lip, back face), polished pale where the earth runs over it, iron fed into the edge. Part of the head."""
    XP, ZP, BACK, WIDE = 6.75, .25, 2.55, 2.60; TH = .18
    def edge(s): return A(XP, 0, ZP) + np.stack([-BACK * s, WIDE * s ** .9, .05 * s], -1)
    def face(s, h):
        tall = 1.15 + 1.85 * s ** .8; out = (.15 + 1.95 * s ** 1.3) * h ** 1.6 + .40 * ss(.72, 1, h) * s   # low at the point, rising to the wing; the twist: higher up, further out (the slice turns over), the lip rolled out
        hollow = .38 * np.sin(np.pi * h) * (.4 + .6 * s)                                          # the face is hollowed: the slice rides up it and curls over
        e = edge(s); return e + np.stack([-.85 * h - .40 * h * s - hollow, out, tall * h], -1)
    def f(U, V):
        s = U; on_ = V <= .5; h = np.where(on_, V / .5, (1 - V) / .5); P = face(s, h)
        e = 1e-3; ds = face(np.minimum(s + e, 1), h) - face(np.maximum(s - e, 0), h); dh = face(s, np.minimum(h + e, 1)) - face(s, np.maximum(h - e, 0)); n = unit(np.cross(ds, dh))
        n = np.where((n[..., :1] < 0), -n, n)                                                   # forward and out
        th = TH * ss(0, .18, h) * (1 - .3 * h) * ss(0, .04, s) * ss(1, .94, s); P = P - n * (np.where(on_, 0, 1) * th)[..., None]
        lip = ss(.14, 0, h); a = dict(t=h, u=U, fu=s * 3.4, fv=h * 1.9, pale=np.clip(.55 + .35 * np.where(on_, 1, .2) * ss(.05, .6, h) + .4 * lip, 0, 1), steel=np.clip(lip * 1.1, 0, 1), bloody=-.6)
        return P, a
    sh = Surf(f, closed=False)
    B.add("board_l", sh, "bone", "head", [((0, .05, .12, .20, .30, .40, .50, .60, .70, .80, .88, .95, 1), 11), ((0, .2, .5, .8, 1), 5), ((0, .5, 1), 3)], both=True, part="head", dens=1.3)
    # the point: a short keel where the two boards meet, cutting the earth before them
    B.add("share_point", loft([A(XP + .08, 0, ZP - .05), A(XP - .40, 0, ZP + .65), A(XP - .80, 0, ZP + 1.25)], curve([0, .5, 1], A(.12, .20, .24)), curve([0, .5, 1], A(.22, .38, .32)), up=(1, 0, .3), caps=(.08, .1)),
          "bone", "head", [((0, .2, .5, .8, 1), 6), None, None], part="head", pale=.9, steel=.5)

def collar(B):
    """The joint behind the head: a ringed collar of soft wine-red flesh between the boards and the first plate (where the head swings)."""
    B.add("collar", loft([A(2.85, 0, 2.55), A(3.20, 0, 2.52), A(3.55, 0, 2.45)], curve([0, .5, 1], A(1.55, 1.70, 1.45)), curve([0, .5, 1], A(1.15, 1.28, 1.05)), caps=(.15, .15), keels=[(0, .06, .04)]),
          "joint", "neck", [((0, .1, .25, .4, .5, .6, .75, .9, 1), 12), ((0, .5, 1), 6), None], dens=1.1)

ACTS = {"Idle": dict(clip="idle"), "Walk": dict(clip="walk", speed=round(WALK * EXPORT, 3)), "Run": dict(clip="run", speed=round(RUN * EXPORT, 3)), "Strike": dict(clip="strike", others=["strike_b"]),
        "Flinch": dict(clip="flinch"), "Emerge": dict(clip="emerge"), "Work": dict(clip="work", speed=round(WALK * EXPORT, 3)), "Dead": dict(clip="die", hold=True, others=["die_b"])}

def clips(an, only):
    """The big ones' movement (heavy.py, its own slow gait), then its own: the boards swung across (strike, strike_b) and the work: walking slowly with the boards low,
    the head swinging side to side, the mat heaving. Then every root path scaled to its size (rotations don't scale)."""
    names = {"idle", "walk", "run", "flinch", "emerge", "die", "die_b"}; mine = {"strike", "strike_b", "work"}
    heavy.clips(an, (only or names) & names or {"none"}, VERGER)
    if not only or "strike" in only: sweep(an, "strike", 1)
    if not only or "strike_b" in only: sweep(an, "strike_b", -1)
    if not only or "work" in only: work(an)
    from chrism import scale_clip
    for name in sorted(((only or names | mine) & (names | mine))): scale_clip(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "assets", "anim", f"bug_verger_{name}.wlanim"), EXPORT)

def sweep(an, name, side):
    """The boards swung across: the head and neck wind to one side, the body braces, and the share sweeps through to the other at the ground, then back."""
    from anim import Pose, feelers, jaws, mouth, plates, key, A, ss, LEGS
    S = an.S; T = 1.1 * VERGER["ts"]; n = round(T * 30) + 1
    def f(t, u):
        P = Pose(an); sw = side * key(u, (0, 0), (.30, -.55), (.40, -.60), (.58, .55), (.70, .50), (1, 0)); lo = key(u, (0, 0), (.30, .05), (.45, -.10), (.65, -.08), (1, 0))
        P.pos = P.pos + A(.03 * ss(.3, .55, u) * ss(1, .7, u), -.04 * sw, -.03 * abs(sw)) * S; P.rot = A(.04 * sw, .03 + lo * .5, .22 * sw)
        P.add("neck", (0, -lo * .8, .35 * sw)); P.add("head", (.10 * sw, -lo, .45 * sw)); P.add("abd_a", (0, 0, -.14 * sw)); P.add("abd_b", (0, 0, -.18 * sw))
        sh = np.exp(-max(u - .5, 0) * 8) * np.sin(t * 40) * ss(.45, .5, u); plates(P, lambda i: .3 * abs(sw) + sh * .6, .05); jaws(P, .1 + .2 * abs(sw)); feelers(P, t, T, .5); mouth(P, t, T)
        for sd in ("l", "r"): m = 1 if sd == "l" else -1; P.add(f"arm_{sd}_a", (0, -.10 * abs(sw), m * .08 * sw)); P.add(f"arm_{sd}_b", (0, .20 * abs(sw), 0)); P.add(f"arm_{sd}_c", (0, .25 * abs(sw), 0))
        for nm in LEGS[:2]: P.pitch[nm] = -.1 * abs(sw)
        return P
    an.clip(name, n, f, False)

def work(an):
    """Walking slowly along a line with the boards low: the head swings side to side to turn the soil, the mat heaves, the arms scrape. A walking clip at its walk."""
    from anim import Pose, feelers, jaws, mouth, plates, gait, check_planted, A, LEGS
    S = an.S; c = VERGER; speed, T, duty, lift = c["walk"]; n = round(T * 30) + 1; T = (n - 1) / 30; ph = dict(leg_l2=.0, leg_l1=.22, leg_r2=.5, leg_r1=.72)
    drop = lambda u, p: (lambda x: np.exp(-5 * x) * np.sin(min(x * 2.2, 1) * np.pi))(((u + p) % .5) / .5)
    def f(t, u):
        P = Pose(an); w = lambda k, p=0.: np.sin(2 * np.pi * (k * u + p)); gait(an, P, u, speed, T, duty, ph, lift * S); d = drop(u, .02) - .15
        P.pos = P.pos + A(.008 * w(2, .1), -.02 * w(1, .05), -c["bob"] * 2.4 * d - .05) * S; P.rot = A(-.03 * w(1, .05), .012 + .02 * d, .05 * w(1, .3))
        P.add("neck", (0, .03, .22 * w(1))); P.add("head", (.06 * w(1), .02, .30 * w(1, .05)))           # the share skimming the ground; the head swings one way and back each cycle
        P.add("abd_a", (0, -.04 * (drop(u, -.06) - .15), -.05 * w(1, -.04))); P.add("abd_b", (0, -.07 * (drop(u, -.12) - .15), -.07 * w(1, -.12))); plates(P, lambda i: .5 + 2.4 * drop(u, -.03 - .04 * i), .05)
        jaws(P, .1 + .06 * w(4)); mouth(P, t, T); feelers(P, t, T, .4)
        for sd, q in (("l", 0.), ("r", .5)):
            m = 1 if sd == "l" else -1; v = w(2, q); P.add(f"arm_{sd}_a", (0, .08 + .05 * v, m * .05 * v)); P.add(f"arm_{sd}_b", (0, .18 + .10 * v, 0)); P.add(f"arm_{sd}_c", (0, .22 - .12 * v, 0))
        return P
    ft = an.clip("work", n, f, True); check_planted(an, ft, speed, duty, ph, n)
