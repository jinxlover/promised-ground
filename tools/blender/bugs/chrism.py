"""Chrism (our men call it the Medbug): tends the hurt of its household. Matabele ant, phoretic mite and honeypot ant: a small flat bug, all grip, on four long legs with
hooked double claws that catch plate rims; under its rear plates, pushed apart, a stretched see-through crop of salve that glows neon green leaning yellow; two short working
limbs ending in soft pad brushes that smear the salve in; a short soft spout under a low wedge head, wet green at the lip (GAME_BIBLE 8.31).

Built at the workers' scale (as the Blade bug and the Basket bug) and written out at EXPORT of it, knee high: the model, its gore and its clips' root paths are scaled together,
so the workers' moves fit it unchanged."""
import json, os, struct
from anatomy import *
import finish

EXPORT = .562                                                     # its top (0.98 m at the workers' scale) -> 0.55 m: knee high (bodies.json bug_chrism height 0.55, radius 0.43)
SALVE = [.55, 1.0, .06]                                           # planet.json look.salve: the one neon thing they make

def build():
    B = Bug("bug_chrism", 1.0, ((1, .80), (1, .86), (1, 1))); g = B.rig; B.band = 1.5; B.export = EXPORT
    line = CubicSpline([0, .22, .42, .60, .80, 1], [A(.55, 0, .56), A(.31, 0, .62), A(.04, 0, .64), A(-.24, 0, .63), A(-.56, 0, .58), A(-.86, 0, .46)], axis=0); X = lambda s: line(np.asarray(s)); B.line = X
    g.add("body", None, (.04, 0, .58)); g.add("abd_a", "body", (-.20, 0, .60)); g.add("abd_b", "abd_a", (-.50, 0, .57)); g.add("neck", "body", (.42, 0, .55)); g.add("head", "neck", (.53, 0, .52))
    def w(P):
        x = P[:, 0]; a = ss(-.02, -.30, x); b = ss(-.36, -.58, x); n = ss(.36, .50, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    # low, flat and wide: nothing brushes it off a moving back
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .25, .42, .58, .74, .88, 1], [.09, .17, .27, .30, .30, .25, .16, .03], [.06, .085, .11, .11, .10, .085, .065, .03], [.07, .11, .15, .17, .17, .15, .10, .03], w,
         slits=[(.52, .25, .028), (.60, .25, .032), (.68, .25, .032), (.76, .25, .028)], sag=.08)
    crop(B, X, w)
    # the family's five back plates, small, pale-rimmed, lying close; the rear three are islands on the swollen crop
    k = dict(thick=.020, keel_w=.14)
    hood(B, "plate_1", "plate_1", "plate_1", X, .00, .300, [.17, .26, .31, .33], [.07, .11, .13, .14], keel=.05, flare=.045, dip=.016, chev=.050, lobe=.024, corner=.075, low=.55, phi=1.70, seed=91, ridges=.03, **k)
    hood(B, "plate_2", "plate_2", "plate_2", X, .255, .455, [.28, .31, .33, .34], [.10, .12, .13, .14], keel=.05, flare=.05, dip=.014, chev=.05, lobe=.024, corner=.07, low=.48, phi=1.62, seed=92, ridges=.03, **k)
    Xc = lambda s: X(s) + np.multiply.outer(np.exp(-((np.asarray(s) - .66) / .15) ** 2) * .14, A(0, 0, 1))      # the dome the crop lifts them on
    hood(B, "plate_3", "plate_3", "plate_3", Xc, .470, .585, [.17, .19, .20, .20], [.15, .17, .18, .18], keel=.04, flare=.04, dip=.01, chev=.05, lobe=.02, corner=.06, low=.22, phi=1.05, seed=93, ridges=.03, **k)
    hood(B, "plate_4", "plate_4", "plate_4", Xc, .625, .735, [.18, .19, .19, .18], [.18, .19, .19, .18], keel=.04, flare=.04, dip=.01, chev=.05, lobe=.02, corner=.06, low=.20, phi=.95, seed=94, ridges=.03, **k)
    hood(B, "plate_5", "plate_5", "plate_5", Xc, .775, .885, [.16, .15, .13, .11], [.15, .14, .12, .10], keel=.04, flare=.03, dip=.01, chev=.05, lobe=.02, corner=.05, low=.24, phi=1.0, seed=95, ridges=.03, **k)
    hood(B, "tail_1", "abd_b", None, X, .900, .990, [.11, .12, .11], [.06, .065, .06], keel=.06, flare=.02, dip=.005, chev=.05, lobe=.012, corner=.04, low=.5, phi=1.6, seed=96, lods=[((0, .15, .35, .5, .59, .64, 1), 9), ((0, .4, .6, 1), 5), None], **k)
    for i, (s, pa) in enumerate(((.02, "body"), (.255, "body"), (.47, "abd_a"), (.63, "abd_a"), (.78, "abd_b"))): g.add(f"plate_{i + 1}", pa, Xc(s) + A(0, 0, .08))
    # four walking legs, long for its size: knees high, feet far out, hooked double claws (the leg's own foot)
    leg(B, "leg_l1", [(.20, .17, .50), (.27, .30, .47), (.42, .60, .90), (.62, .86, .22), (.74, .95, .033)], (.052, .048, .033, .020), thorns=.35)
    leg(B, "leg_l2", [(-.16, .17, .50), (-.24, .30, .47), (-.46, .60, .92), (-.74, .86, .23), (-.90, .95, .033)], (.052, .050, .034, .020), thorns=.35)
    brushes(B)
    hd = head(B, [(.49, 0, .56), (.62, 0, .54), (.72, 0, .47), (.765, 0, .38)], curve([0, .12, .3, .5, .7, .88, 1], A(.110, .150, .158, .148, .120, .086, .056)), curve([0, .12, .3, .5, .7, .88, 1], A(.070, .092, .090, .080, .066, .050, .036)),
              [(.135, .60, .019), (.190, .50, .015), (.200, .67, .013)], dict(len=.09, r=.022, gap=.040, teeth=(.45, .62)), dict(len=.46, r=.0080, u=.075, v=.78, dirs=[(.65, .45, .55), (.80, .55, -.1), (.6, .30, -.7)]), cowl=.10, crest=.05)
    B.tip = spout(B)
    fl = B.by("flesh").surf; h0 = hairs(B, fl, "abd_b", None, [(.5 + x, v, s) for x, v, s in ((.30, .93, 1), (-.30, .94, .9), (.22, .97, 1.1), (-.22, .97, 1.0))], .09, .0038, name="ha", lean=.6)
    hairs(B, hd, "head", "head", [(.5 + x, v, s) for x, v, s in ((.33, .75, 1), (-.33, .75, 1), (.36, .6, .8), (-.36, .6, .9))], .06, .0030, name="hh", share=h0, lean=.35)
    finish.gore(B); B.glow = list(SALVE)                           # the salve's light shows through the soft places, most through the crop (its vertex colour, crowd.frag)
    def done(atlas, size, root_):
        finish.write(B, atlas, size, root_, ACTS, .55, .43, {"load": "plate_3", "mouth": "head"})
        p = os.path.join(root_, "assets", "models", B.name + ".body.json"); js = json.load(open(p)); h = B.rig.at("head"); d = (B.tip - h) * EXPORT; js["mouth"] = [round(float(d[0]), 4), round(float(d[2]), 4), round(float(-d[1]), 4)]   # the spout's lip, in the head's frame
        open(p, "w", newline="\n").write(json.dumps(js, indent=1))
    B.finish = done; return B

def crop(B, X, w):
    """Under the rear plates, pushed apart: a stretched see-through crop full of salve. Thin skin over neon green; it glows (vertex colour r: crowd.frag, the kind's glow)."""
    c = X(.66) + A(0, 0, .03)
    B.add("crop", ball(c, (.30, .25, .20), frame((1, 0, .05))), "flesh", w, [(14, 16), (8, 9), (4, 5)], dens=1.2, sac=1.0, salve=1.0, salveglow=1.0)
    B.add("crop_neck", loft([X(.47) + A(0, 0, .02), X(.53) + A(0, 0, .04), X(.58) + A(0, 0, .05)], even(A(.16, .20, .23)), even(A(.09, .12, .15)), caps=(0, 0)), "flesh", "abd_a", [((0, .5, 1), 7), None, None], sac=.6, salve=1.0, salveglow=.6)

def brushes(B):
    """The working limbs: short and soft, two joints, each ending in a round pad brush of fine bristles that smears the salve in after each gob."""
    n = "arm_l"; s0, s1, s2 = A(.34, .13, .48), A(.44, .23, .43), A(.60, .26, .47); upr, f, up = upper(B, n, s0, s1, s2, .034, .030)
    d = unit(A(.75, -.05, -.66)); q0 = s2 + d * .02; q1 = s2 + d * .17
    B.add(n + "_fore", loft([q0, (q0 + q1) / 2 + up * .006, q1], even(A(.026, .022, .018)), even(A(.028, .024, .020)), caps=(.08, .04)), "horn", n + "_c", [((0, .3, .7, 1), 7), ((0, .5, 1), 5), ((0, 1), 4)], both=True, part=n, red=.3)
    pad = ball(q1 + d * .035, (.050, .042, .030), frame(d, A(0, 0, 1))); B.add(n + "_pad", pad, "flesh", n + "_c", [(9, 10), (5, 6), (4, 4)], both=True, part=n, dens=1.2, sac=.35, salve=.7)
    hairs(B, pad, n + "_c", n, [(u, v, s) for u, v, s in ((.15, .55, 1), (.35, .62, .9), (.55, .58, 1.1), (.75, .63, .9), (.95, .56, 1), (.25, .75, .8), (.65, .78, .8), (.45, .45, .9))], .035, .0026, both=True, name=n + "_br", lean=.2)

def spout(B):
    """The short soft spout under the low head, forward and down; its lip is wet with salve."""
    pts = [A(.64, 0, .40), A(.71, 0, .355), A(.77, 0, .31), A(.80, 0, .29)]; base = loft(pts, even([1, 1]), even([1, 1]), up=(0, 1, 0), caps=(0, 0)); C = base.at; L = base.length; r = .030
    out = curve([0, .15, .40, .70, .88, 1], A(1.45, 1.20, 1.0, .92, 1.15, 1.05) * r); e_ = 1e-3
    def f(U, V):
        o = V <= .80; v = np.where(o, V / .80, 1 - (V - .80) / .20 * .45); th = U * 2 * np.pi; T = unit(C(np.minimum(v + e_, 1)) - C(np.maximum(v - e_, 0))); Sd = np.broadcast_to(A(0, 1, 0), T.shape); N = np.cross(Sd, T)
        e = out(v) * np.where(o, 1 + .06 * ss(.0, .5, (v * 5) % 1) * ss(1., .8, v), .74 - .2 * ss(1, .7, v)); P = C(np.clip(v, 0, 1)) + Sd * (np.cos(th) * e)[..., None] + N * (np.sin(th) * e)[..., None]; lip = ss(.62, .90, V)
        return P, dict(t=v, u=U, fu=th * r, fv=v * L, sac=lip * .85, salve=np.ones_like(V))
    B.add("spout", Surf(f), "flesh", "head", [((0, .05, .15, .30, .48, .66, .78, .80, .84, .92, 1), 10), ((0, .2, .5, .80, .84, 1), 6), ((0, .5, .80), 4)], part="head", dens=1.3)
    return pts[-1]

ACTS = {"Idle": dict(clip="idle"), "Walk": dict(clip="walk", speed=round(1.6 * EXPORT, 3)), "Run": dict(clip="run", speed=round(5.2 * EXPORT, 3)), "Flinch": dict(clip="flinch"), "Emerge": dict(clip="emerge"),
        "Board": dict(clip="mount"), "Ride": dict(clip="cling"), "Fire": dict(clip="spit"), "Dead": dict(clip="die", hold=True, others=["die_b"])}

def clips(an, only):
    """The workers' moves (the Blade bug's, on its own long legs), its own climb on, cling and spit; then every root path scaled to its size."""
    import hurrier
    names = {"idle", "walk", "run", "flinch", "emerge", "die", "die_b"}; mine = {"mount", "cling", "spit"}
    hurrier.clips(an, (only or names) & names or {"none"}, run=5.2, low=.62)
    from anim import Pose, feelers, jaws, mouth, plates, key, TAU, LEGS, A, ss
    S = np.sin; do = lambda n: not only or n in only
    def arms(P, a, b, c):
        for sd, m in (("l", 1), ("r", -1)): P.add(f"arm_{sd}_a", (a[0] * m, a[1], a[2] * m)); P.add(f"arm_{sd}_b", (b[0] * m, b[1], b[2] * m)); P.add(f"arm_{sd}_c", (c[0] * m, c[1], c[2] * m))
    if do("mount"):                                                # up a leg and onto a back: fore claws hook high, it heaves, the hind legs scramble after (0.8 s, the rules move it up)
        T = .8
        def f(t, u):
            P = Pose(an); up = key(u, (0, 0), (.25, .55), (.55, .85), (.80, .30), (1, 0)); heave = ss(.10, .55, u) * ss(1.0, .62, u); sh = S(t * 40) * .02 * heave
            P.pos = P.pos + A(.04 * heave, sh, -.04 * ss(.75, 1, u)); P.rot = A(sh * 2, -.35 * up, .04 * S(t * 23) * heave); P.add("abd_a", (0, .10 * up, 0)); P.add("abd_b", (0, .16 * up - .06 * ss(.8, 1, u), 0)); P.add("neck", (0, .12 * up, 0)); P.add("head", (0, .10 * up, .1 * S(t * 9)))
            for i, n in enumerate(LEGS):                                    # each foot in turn: reached up and forward, set, pulled down and back as the body comes over
                fore = i < 2; t0 = (.0, .08, .30, .40)[i]; k = ss(t0, t0 + .22, u); back = ss(t0 + .25, t0 + .55, u); r = P.foot[n]
                P.foot[n] = r + A((.30 if fore else .18) * k - (.22 if fore else .10) * back, -.10 * k * np.sign(r[1]), (.32 if fore else .20) * np.sin(np.pi * min(1, k + back * .8)) + (.10 if fore else .04) * k * (1 - back)); P.pitch[n] = -.7 * k * (1 - back)
            arms(P, (0, -.25 * up, .1 * up), (0, -.4 * up, 0), (0, .3 * up, 0)); plates(P, lambda i: heave * .5, .05); jaws(P, .1 + .2 * heave); feelers(P, t, T, .9); P.both("feel_l_a", (0, -.5 * up, 0)); mouth(P, t, T); return P
        an.clip("mount", 25, f, False)
    if do("cling"):                                                # flat on the back, claws hooked over the plate rims below it, feelers busy, brushes ready
        T = 3.0
        def f(t, u):
            P = Pose(an); w = lambda k, p=0.: S(TAU * (k * u + p)); P.pos = P.pos + A(.01 * w(1), .012 * w(1, .3), -.13 + .01 * w(2)); P.rot = A(.03 * w(1, .2), .04 + .02 * w(2, .1), .03 * w(1, .6))
            for i, n in enumerate(LEGS): r = P.foot[n]; P.foot[n] = A(r[0] * .82, r[1] * .78, -.16 + .012 * w(1, i * .25)); P.pitch[n] = .55
            P.add("abd_a", (0, -.04 + .02 * w(2, .2), .02 * w(1))); P.add("abd_b", (0, -.06 + .03 * w(2, .05), .03 * w(1))); plates(P, lambda i: w(2, .25 - .07 * i), .02)
            look = key(u, (0, 0), (.2, .25), (.45, .2), (.55, -.25), (.8, -.2), (1, 0)); P.add("neck", (0, .10, look * .3)); P.add("head", (0, .18 + .03 * w(3), look * .5))
            arms(P, (0, .04 * w(1, .4), .04), (0, -.10 + .06 * w(1, .15), 0), (0, .25 + .08 * w(2, .55), 0)); jaws(P, .12 + .08 * w(3, .3)); mouth(P, t, T, 1.2); feelers(P, t, T, 1.2); P.both("feel_l_a", (0, .25, 0)); return P
        an.clip("cling", 91, f, True)
    if do("spit"):                                                 # rears a little, the crop squeezes, the head drives down and a gob leaves the spout; the brushes smear it in
        T = .9
        def f(t, u):
            P = Pose(an); rear = key(u, (0, 0), (.22, 1), (.34, .9), (.48, -.6), (.70, -.4), (1, 0)); sq = ss(.20, .40, u) * ss(.75, .50, u); smear = ss(.50, .62, u) * ss(1, .85, u)
            P.pos = P.pos + A(-.03 * rear, 0, -.13 + .03 * max(rear, 0)); P.rot = A(.02 * S(t * 30) * smear, .04 - .16 * rear, 0)
            for i, n in enumerate(LEGS): r = P.foot[n]; P.foot[n] = A(r[0] * .82, r[1] * .78, -.16); P.pitch[n] = .55
            P.add("abd_a", (0, -.10 * sq + .06 * rear, 0)); P.add("abd_b", (0, -.16 * sq + .08 * rear, .03 * S(t * 25) * sq)); plates(P, lambda i: .6 * sq - .3 * rear * (i < 2), .08)
            P.add("neck", (0, .16 * rear * -1 + .20 * ss(.3, .45, u) * ss(.8, .6, u), 0)); P.add("head", (0, .30 * ss(.32, .46, u) * ss(.85, .62, u) - .1 * max(rear, 0), 0)); jaws(P, .35 * ss(.3, .44, u) * ss(.7, .55, u) + .08)
            for sd, m, q in (("l", 1, 0.), ("r", -1, .5)):
                v = S(TAU * (2 * u + q)) * smear; P.add(f"arm_{sd}_a", (0, -.15 * smear, m * (.18 * v))); P.add(f"arm_{sd}_b", (0, -.30 * smear + .10 * v, 0)); P.add(f"arm_{sd}_c", (0, .45 * smear, m * .15 * v))
            feelers(P, t, T, .8); P.both("feel_l_a", (0, -.6 * ss(.2, .4, u) * ss(.9, .7, u), 0)); mouth(P, t, T, 1.6); return P
        an.clip("spit", 28, f, False)
    for name in sorted(((only or names | mine) & (names | mine))):    # the root paths, written at the workers' scale, scaled to its size (rotations don't scale)
        scale_clip(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "assets", "anim", f"bug_chrism_{name}.wlanim"), EXPORT)

def scale_clip(path, s):
    """Scales the root's place in every frame of a .wlanim (Anim/AnimClip.cs: header, joint names, then per frame the root place and every joint's turn)."""
    if not os.path.exists(path): return
    data = bytearray(open(path, "rb").read()); _, joints, frames, _, _ = struct.unpack_from("<IIIfI", data, 4); at = 4 + 20
    for _ in range(joints): n = data[at]; at += 1 + n + 4
    for k in range(frames):
        x, y, z = struct.unpack_from("<3f", data, at); struct.pack_into("<3f", data, at, x * s, y * s, z * s); at += 12 + 16 * joints
    open(path, "wb").write(bytes(data))
