"""Hurrier: the swarm. Mantis and mole cricket: low wedge head, two long scythes, thin high-kneed legs, a lean abdomen."""
from anatomy import *
import finish

def build():
    B = Bug("bug_hurrier", 1.0); g = B.rig; B.band = 1.85
    line = CubicSpline([0, .22, .42, .58, .78, 1], [A(.66, 0, .87), A(.34, 0, 1.0), A(.04, 0, 1.01), A(-.22, 0, .955), A(-.56, 0, .955), A(-.98, 0, .83)], axis=0); X = lambda s: line(np.asarray(s))
    g.add("body", None, (.05, 0, .92)); g.add("abd_a", "body", (-.20, 0, .95)); g.add("abd_b", "abd_a", (-.55, 0, .91)); g.add("neck", "body", (.50, 0, .88)); g.add("head", "neck", (.64, 0, .84))
    def w(P):
        x = P[:, 0]; a = ss(-.02, -.30, x); b = ss(-.42, -.66, x); n = ss(.44, .60, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .28, .44, .58, .72, .86, 1], [.08, .13, .226, .188, .155, .165, .136, .03], [.06, .10, .170, .142, .112, .110, .092, .03], [.09, .15, .255, .215, .120, .215, .165, .03], w,
         slits=[(.63, .25, .036), (.70, .25, .042), (.77, .25, .042), (.84, .25, .036), (.90, .25, .028)])
    # five plates that come off, two tail plates that stay
    k = dict(thick=.022, keel_w=.13)
    hood(B, "plate_1", "plate_1", "plate_1", X, .015, .335, [.165, .255, .318, .342], [.135, .215, .262, .288], keel=.17, flare=.046, dip=.030, chev=.095, lobe=.030, corner=.110, low=.66, phi=1.80, seed=3, ridges=.06, **k)
    hood(B, "plate_2", "plate_2", "plate_2", X, .290, .505, [.255, .290, .312, .322], [.226, .246, .264, .278], keel=.20, flare=.060, dip=.022, chev=.100, lobe=.035, corner=.095, low=.50, phi=1.66, seed=4, ridges=.07, **k)
    hood(B, "plate_3", "plate_3", "plate_3", X, .455, .640, [.205, .235, .255, .262], [.182, .200, .216, .228], keel=.22, flare=.060, dip=.020, chev=.100, lobe=.032, corner=.085, low=.40, phi=1.56, seed=5, ridges=.07, **k)
    hood(B, "plate_4", "plate_4", "plate_4", X, .610, .790, [.175, .212, .232, .236], [.150, .172, .188, .195], keel=.23, flare=.055, dip=.018, chev=.095, lobe=.028, corner=.080, low=.38, phi=1.55, seed=6, ridges=.07, **k)
    hood(B, "plate_5", "plate_5", "plate_5", X, .755, .905, [.160, .182, .194, .197], [.126, .142, .152, .158], keel=.25, flare=.050, dip=.016, chev=.090, lobe=.025, corner=.072, low=.38, phi=1.54, seed=7, ridges=.07, **k)
    hood(B, "tail_1", "abd_b", None, X, .875, .992, [.118, .130, .128], [.095, .104, .104], keel=.28, flare=.038, dip=.008, chev=.090, lobe=.020, corner=.062, low=.4, phi=1.6, seed=8, lods=[((0, .15, .35, .5, .59, .64, 1), 9), ((0, .4, .6, 1), 5), None], **k)
    hood(B, "tail_2", "abd_b", None, X, .955, 1.07, [.080, .080, .052], [.064, .062, .048], keel=.30, flare=.016, dip=.0, chev=.120, lobe=.012, corner=.055, low=.6, phi=1.95, seed=9, lods=[((0, .3, .5, .6, 1), 7), ((0, .6, 1), 5), ((0, .59, 1), 3)], **k)
    for i, (s, pa) in enumerate(((.03, "body"), (.30, "body"), (.465, "abd_a"), (.62, "abd_a"), (.765, "abd_b"))): g.add(f"plate_{i + 1}", pa, X(s) + A(0, 0, .12))
    leg(B, "leg_l1", [(.20, .15, .79), (.28, .28, .71), (.45, .55, .99), (.60, .73, .27), (.72, .82, .035)], (.070, .064, .043, .025))
    leg(B, "leg_l2", [(-.10, .15, .79), (-.17, .28, .72), (-.40, .56, 1.04), (-.76, .74, .28), (-.92, .83, .035)], (.070, .070, .045, .025))
    sickle(B, (.43, .12, .78), (.54, .24, .69), (.80, .42, 1.02), [(-.055, 0, .030), (.08, .030, .070), (.27, .050, -.015), (.405, .025, -.25), (.420, -.03, -.55), (.300, -.085, -.88)], .058, .050, .038, .052, teeth=7)
    head(B, [(.60, 0, .89), (.77, 0, .865), (.895, 0, .755), (.955, 0, .605)], curve([0, .12, .3, .5, .7, .88, 1], A(.120, .160, .168, .160, .132, .092, .060)), curve([0, .12, .3, .5, .7, .88, 1], A(.095, .128, .125, .112, .092, .066, .045)),
         [(.135, .62, .0240), (.190, .51, .0190), (.200, .68, .0165)], dict(len=.265, r=.044, gap=.066), dict(len=.66, r=.0095, u=.075, v=.80, dirs=[(.65, .40, .70), (.80, .50, .0), (.6, .30, -.65)]))
    fl = B.c[0].surf; h0 = None
    h0 = hairs(B, fl, "abd_b", None, [(.5 + x, v, s) for x, v, s in ((.30, .93, 1), (-.30, .94, .9), (.22, .97, 1.2), (-.22, .97, 1.1), (.38, .90, .7), (-.38, .91, .8))], .13, .0045, name="ha", lean=.6)
    hairs(B, B.by("head").surf, "head", "head", [(.5 + x, v, s) for x, v, s in ((.33, .75, 1), (-.33, .75, 1), (.36, .6, .8), (-.36, .6, .9), (.30, .9, .9), (-.30, .9, .8))], .085, .0035, name="hh", share=h0, lean=.35)
    finish.gore(B); B.finish = lambda atlas, size, root_: finish.write(B, atlas, size, root_, ACTS, 1.35, .6, {"load": "plate_3", "mouth": "head"}); return B

# ---------------------------------------------------------------- movement
ACTS = {"Climb": dict(clip="climb"), "Idle": dict(clip="idle"), "Walk": dict(clip="walk", speed=1.6), "Run": dict(clip="run", speed=5.0), "Strike": dict(clip="strike_hook", others=["strike_chop", "strike_stab"]), "Flinch": dict(clip="flinch"),
        "Emerge": dict(clip="emerge"), "Work": dict(clip="work"), "Dead": dict(clip="die", hold=True, others=["die_b"]), "Ready": dict(clip="ready", hold=True)}   # v0.3.1 (v031-melee): the cocked scythes and three strikes of their own (melee.py)
def clips(an, only, run=5.0, low=1.0):
    from anim import Pose, feelers, jaws, mouth, plates, gait, check_planted, key, swing, TAU, LEGS, A, ss
    do = lambda n: not only or n in only; S = np.sin; z3 = np.zeros(3)
    def arms(P, a, b, c, side=None):
        for sd in ("l", "r"):
            if side in (None, sd): m = (lambda v: A(*v)) if sd == "l" else (lambda v: A(-v[0], v[1], -v[2])); P.add(f"arm_{sd}_a", m(a)); P.add(f"arm_{sd}_b", m(b)); P.add(f"arm_{sd}_c", m(c))
    if do("idle"):
        T = 4.0
        def f(t, u):
            P = Pose(an); w = lambda n, p=0.: S(TAU * (n * u + p)); P.pos = P.pos + A(.018 * w(1), .016 * w(1, .3), -.02 + .012 * w(2)); P.rot = A(.025 * w(1, .3), .02 * w(2, .1), .04 * w(1, .6))
            P.add("abd_a", (0, .045 * w(2, .2), .05 * w(1, .1))); P.add("abd_b", (0, .07 * w(2, .05), .06 * w(1, 0))); plates(P, lambda i: w(2, .25 - .07 * i), .035)
            look = key(u, (0, 0), (.10, 0), (.16, .34), (.38, .30), (.44, -.26), (.66, -.30), (.72, .05), (1, 0)); P.add("neck", (0, .03 * w(2), look * .4)); P.add("head", (.10 * look, -.06 + .05 * w(3), look * .75)); snap = max(0, w(6, .1)) ** 6 + max(0, w(1, .4)) ** 12 * 2
            jaws(P, .16 + .12 * w(2, .3) - .22 * snap); mouth(P, t, T); feelers(P, t, T); arms(P, (0, .03 * w(2, .4), .05 * w(1, .2)), (0, .07 * w(1, .15), 0), (0, .10 * w(2, .55), .03 * w(1))); arms(P, z3, (0, -.22 * max(0, w(1, .55)) ** 4, 0), (0, .30 * max(0, w(1, .52)) ** 4, 0), "l"); return P
        an.clip("idle", 121, f, True)
    def trot(name, speed, T, duty, lift, bob, pitch, lunge, ph):
        n = round(T * 30) + 1; T = (n - 1) / 30
        def f(t, u):
            P = Pose(an); w = lambda k, p=0.: S(TAU * (k * u + p)); gait(an, P, u, speed, T, duty, ph, lift, 1 + .03 * (speed > 3), shift=.02); run = speed > 3
            P.pos = P.pos + A(.012 * w(2, .1), .020 * w(1, .05), bob * w(2, .02) - (.15 * low if run else .04)); P.rot = A(.05 * w(1, .30), .03 * w(2, .30) + pitch, .055 * w(1, .05))
            P.add("abd_a", (0, .05 * w(2, .55) - pitch * .6, -.09 * w(1, -.02))); P.add("abd_b", (0, .09 * w(2, .42) - pitch * .5, -.13 * w(1, -.12))); plates(P, lambda i: .3 + w(2, .35 - .09 * i), .03 + .025 * run)
            P.add("neck", (0, -pitch * .5 - .03 * w(2, .3), -.04 * w(1, .05))); P.add("head", (0, -pitch * .5 - .10 * run + .05 * w(2, .55), -.03 * w(1))); jaws(P, .12 + .24 * run + .12 * w(2, .2)); mouth(P, t, T, .7); feelers(P, t, T, .7)
            if run: P.both("feel_l_a", (0, -.35, 0))
            for sd, q in (("l", .0), ("r", .5)): arms(P, (0, .05 * w(1, q), .04 * w(1, q + .2)), (0, lunge + .13 * w(1, q + .05), 0), (0, -lunge * .55 + .17 * w(1, q + .28), 0), sd)
            return P
        ft = an.clip(name, n, f, True); check_planted(an, ft, speed, duty, ph, n)
    if do("walk"): trot("walk", 1.6, .667, .60, .13 * low, .014, 0., .0, dict(leg_l1=.0, leg_r2=.10, leg_r1=.5, leg_l2=.60))
    if do("run"): trot("run", run, .40, .36, .24 * low, .035, .05, -.30, dict(leg_l1=.0, leg_r2=.06, leg_r1=.5, leg_l2=.56))
    if do("strike"):                                       # rears, both scythes up, drags them down and in, bites
        def f(t, u):
            P = Pose(an); x = key(t, (0, 0), (.20, -.16), (.30, -.18), (.40, .26), (.52, .20), (.83, 0)); h = key(t, (0, 0), (.24, .13), (.38, -.14), (.55, -.10), (.83, 0)); p = key(t, (0, 0), (.24, -.34), (.31, -.36), (.41, .20), (.55, .14), (.83, 0)); P.pos = P.pos + A(x, 0, h); P.rot = A(0, p, 0)
            up = key(t, (0, 0), (.20, 1), (.30, 1.08), (.40, -.55), (.55, -.50), (.83, 0)); cl = key(t, (0, 0), (.20, .55), (.31, .8), (.385, -.15), (.46, -.95), (.60, -.7), (.83, 0)); arms(P, (0, -.25 * up, .18 * up), (.0, -.85 * up, .22 * max(up, 0)), (0, -.85 * max(cl, 0) - cl * .55 * (cl < 0) * -1, .18 * min(cl, 0)))
            P.add("abd_a", (0, -p * .5, 0)); P.add("abd_b", (0, -p * .5 + .12 * S(t * 20) * ss(.4, .45, t) * ss(.7, .5, t), 0)); P.add("neck", (0, -p * .55, 0)); P.add("head", (0, -p * .3 - .25 * ss(.36, .44, t) * ss(.75, .55, t), 0)); jaws(P, key(t, (0, .1), (.3, .55), (.42, .6), (.49, -.22), (.58, .3), (.65, -.15), (.83, .1)))
            plates(P, lambda i: ss(0, .25, t - .02 * i) * ss(.7, .42, t), .16); feelers(P, t, .8333, .6); P.both("feel_l_a", (0, -.6 * ss(0, .2, t) * ss(.83, .6, t), 0)); mouth(P, t, .8333)
            lf = ss(.05, .20, t) * ss(.42, .34, t)                                    # forefeet come off the ground as it rears
            for n in LEGS[:2]: P.foot[n] = P.foot[n] + A(.16 * lf + .10 * ss(.3, .42, t) * ss(.83, .62, t), 0, .26 * lf); P.pitch[n] = -.6 * lf
            return P
        an.clip("strike", 26, f, False)
    if do("strike_b"):                                     # left then right, a fast one-two from a low stance
        def f(t, u):
            P = Pose(an); tw = key(t, (0, 0), (.13, .30), (.24, -.26), (.36, -.34), (.47, .26), (.60, .15), (.70, 0)); low = ss(0, .12, t) * ss(.70, .5, t); P.pos = P.pos + A(.10 * low + .05 * abs(tw), 0, -.12 * low); P.rot = A(.25 * tw, .05 * low, .8 * tw)
            for sd, t0 in (("l", .05), ("r", .28)):
                q = t - t0; up = key(q, (0, 0), (.09, 1), (.17, -.75), (.27, -.6), (.42, 0)); cl = key(q, (0, 0), (.10, 1), (.17, -.2), (.22, -1), (.42, 0)); arms(P, (0, -.2 * up, -.30 * min(up, 0)), (0, -.75 * up, .35 * up), (0, -.65 * cl if cl > 0 else -.45 * cl, .1 * cl), sd)
            P.add("abd_a", (0, 0, -.45 * tw)); P.add("abd_b", (0, .05, -.5 * tw)); P.add("neck", (0, -.05, -.4 * tw)); P.add("head", (0, -.1 * low, -.35 * tw)); jaws(P, .15 + .35 * low * S(t * 26)); plates(P, lambda i: low, .09); feelers(P, t, .7, .7); mouth(P, t, .7); return P
        an.clip("strike_b", 22, f, False)
    if do("flinch"):
        def f(t, u):
            P = Pose(an); k = key(t, (0, 0), (.07, 1), (.15, .8), (.43, 0)); sh = k * S(t * 62) * .35; P.pos = P.pos + A(-.17 * k, .05 * sh, -.10 * k); P.rot = A(.22 * k + .1 * sh, -.18 * k, .20 * k); P.add("abd_a", (0, .25 * k, .2 * k)); P.add("abd_b", (0, .35 * k, .2 * k + sh * .3)); P.add("neck", (0, -.1 * k, .2 * k)); P.add("head", (.3 * k, .25 * k, .35 * k)); jaws(P, .1 + .5 * k)
            plates(P, lambda i: k + sh, .22); arms(P, (0, 0, -.15 * k), (0, -.35 * k, -.2 * k), (0, .45 * k, 0)); feelers(P, t, .4333, .5); P.both("feel_l_a", (0, -.8 * k, 0)); P.foot["leg_l1"] = P.foot["leg_l1"] + A(-.06 * k, -.08 * k, .16 * k); return P
        an.clip("flinch", 14, f, False)
    if do("emerge"):                                       # scythes hook over the edge, then it heaves itself out and shakes the earth off
        def f(t, u):
            P = Pose(an); up = key(t, (0, 0), (.25, .08), (.55, .34), (.75, .42), (1.05, .86), (1.25, 1.04), (1.5, 1)); pt = key(t, (0, -1.05), (.5, -.95), (.95, -.55), (1.2, .12), (1.5, 0)); P.pos = P.pos * A(1, 1, 0) + A(-.30 * (1 - up), .03 * S(t * 21) * (1 - u), P.pos[2] - 1.62 * (1 - up)); P.rot = A(.12 * S(t * 13) * (1 - ss(1.1, 1.4, t)), pt, .1 * S(t * 9) * (1 - u))
            r = ss(0, .35, t) * ss(1.25, .85, t); pull = S(TAU * t / .5) * r; arms(P, (0, -.35 * r, .25 * r), (0, -.85 * r + .35 * pull, .1 * r), (0, -.55 * r - .25 * pull, 0)); P.add("abd_a", (0, -.25 * pt, 0)); P.add("abd_b", (0, -.2 * pt, 0)); P.add("neck", (0, -pt * .35, 0)); P.add("head", (0, -pt * .3, .12 * S(t * 11) * (1 - u))); jaws(P, .2 + .35 * max(0, S(t * 12)))
            sh = ss(1.2, 1.3, t) * ss(1.78, 1.55, t); P.rot = P.rot + A(.12 * sh * S(t * 48), 0, 0); plates(P, lambda i: r * .5 + sh * S(t * 55 + i), .16); feelers(P, t, 1.8333, .8); P.both("feel_l_a", (0, -.8 * (1 - ss(.6, 1.2, t)), 0)); mouth(P, t, 1.8333)
            for i, n in enumerate(LEGS):                                              # each foot in turn: folded under the body, then over the edge and down
                t0 = (.45, .60, .85, .98)[i]; k = ss(t0, t0 + .30, t); g = P.foot[n]; own = P.pos + rvm(P.rot) @ ((g - an.rig.pos[0]) * A(.62, .62, .80)); P.foot[n] = own * (1 - k) + g * k + A(0, 0, .30 * np.sin(np.pi * k)); P.pitch[n] = -.9 * (1 - k)
            return P
        an.clip("emerge", 56, f, False)
    if do("work"):                                         # digs: each scythe in turn reaches, bites in, rakes back; head down
        def f(t, u):
            P = Pose(an); w = lambda k, p=0.: S(TAU * (k * u + p)); P.pos = P.pos + A(.05 * w(2, .1), .03 * w(1, .2), -.14 + .02 * w(2)); P.rot = A(.07 * w(1, .2), .20 + .06 * w(2, .15), .10 * w(1, .2)); P.add("abd_a", (0, -.10 + .05 * w(2), -.08 * w(1, .1))); P.add("abd_b", (0, -.06 + .06 * w(2, .9), -.1 * w(1))); P.add("neck", (0, .1, 0)); P.add("head", (0, .08 + .07 * w(2, .3), .12 * w(1, .5)))
            for sd, q in (("l", 0.), ("r", .5)): v = (u + q) % 1; reach = key(v, (0, 0), (.22, 1), (.36, .9), (.50, -.1), (.75, -.75), (1, 0)); lift = key(v, (0, .5), (.2, 1), (.38, -.3), (.8, -.3), (1, .5)); arms(P, (0, 0, .12 * reach), (0, -.45 * lift, .10 * reach), (0, -.50 * reach - .15, 0), sd)
            jaws(P, .15 + .15 * w(4)); plates(P, lambda i: w(2, .2 - .08 * i), .04); feelers(P, t, 1.6, .8); mouth(P, t, 1.6); return P
        an.clip("work", 49, f, True)
    if do("die"):                                          # legs give way, it drops, rolls half over and the legs draw in
        def f(t, u):
            P = Pose(an); g = ss(.05, .55, t) ** 1.3; c = ss(.45, 1.35, t); tw = np.exp(-max(t - .7, 0) * 3.2) * S(t * 31) * ss(.3, .6, t); P.pos = P.pos + A(.12 * g, -.10 * c, -.66 * g); P.rot = A(-.34 * ss(.35, .8, t) + .05 * tw, .16 * S(min(t / .5, 1) * np.pi) + .03, -.22 * g)
            P.add("abd_a", (0, -.18 * c, .22 * c)); P.add("abd_b", (0, -.42 * c, .30 * c + .05 * tw)); P.add("neck", (0, -.25 * g, 0)); P.add("head", (.35 * c, -.30 * g + .06 * tw, .3 * c)); jaws(P, .1 + .5 * g - .12 * c + .06 * tw); plates(P, lambda i: g * (1 + .4 * S(i * 2.)), .13)
            arms(P, (0, -.35 * g, .1 * c), (0, -.30 * g + .05 * tw, .25 * c), (0, -.55 * g + .85 * c, .25 * c), "l"); arms(P, (0, -.10 * g, .1 * c), (0, .25 * g, .30 * c), (0, -.55 * g + .75 * c, .2 * c), "r"); P.both("feel_l_a", (0, .9 * g, .2 * c)); P.both("feel_l_b", (0, .5 * c, 0)); P.both("palp_l", (0, .3 * c, 0))
            for i, n in enumerate(LEGS):
                s = 1 if "_l" in n else -1; k = ss(.25 + .08 * i, .95 + .1 * i, t); r0 = P.foot[n]; P.foot[n] = A(r0[0] * (1 - .12 * k) + (.16, .05, -.02, -.14)[i] * k, r0[1] * (1 + .10 * g - (.42, .20, .30, .48)[i] * k), r0[2] + .03 * k + .05 * abs(tw) * (i in (0, 3)) + .10 * np.sin(np.pi * k)); P.pitch[n] = .5 * k
            return P
        an.clip("die", 52, f, False, ground=(.35, .62), only="body")
    if do("die_b"):                                        # knocked over on its back; the legs fold, and kick a few times more
        def f(t, u):
            P = Pose(an); r = ss(.0, .55, t); c = ss(.45, 1.1, t); fly = np.sin(np.pi * np.clip(t / .5, 0, 1)); k2 = np.exp(-max(t - .9, 0) * 1.8) * ss(.6, .8, t); P.pos = A(P.pos[0] - .55 * ss(0, .5, t), P.pos[1] + .25 * r, P.pos[2] * (1 - .60 * ss(.2, .55, t)) + .30 * fly); P.rot = A(2.98 * r + .06 * k2 * S(t * 17), -.25 * fly, .15 * r)
            P.add("abd_a", (0, .30 * fly - .25 * c, 0)); P.add("abd_b", (0, .30 * fly - .45 * c + .08 * k2 * S(t * 14), 0)); P.add("neck", (0, -.3 * fly, 0)); P.add("head", (0, -.2 * fly + .30 * c, .25 * c)); jaws(P, .1 + .5 * r - .2 * c + .1 * k2 * S(t * 25)); plates(P, lambda i: fly, .25)
            arms(P, (0, 0, 0), (0, -.45 * fly + .55 * c, -.25 * c), (0, .35 * fly + .85 * c + .1 * k2 * S(t * 19), -.35 * c)); P.both("feel_l_a", (0, -.5 * r, .4 * c)); P.both("feel_l_b", (0, -.3 * c, 0))
            for i, n in enumerate(LEGS): s = 1 if "_l" in n else -1; kick = k2 * S(t * 15 + i * 1.7) * .10; o = A((.42 if i < 2 else -.42) * (1 - .35 * c), s * (.66 * (1 - .60 * c) + .05 * (i % 2)), -.66 - .14 * c + (.00, .10, .07, -.05)[i] * c + kick); kk = ss(0, .22, t); P.foot[n] = P.foot[n] * (1 - kk) + (P.pos + rvm(P.rot) @ o) * kk; P.pitch[n] = 1.0 * c
            return P
        an.clip("die_b", 58, f, False, ground=(.40, .60))
    if do("climb"): import climb; climb.clip(an)   # v0.1.2 (rooms W4): up a wall to a window (climb.py)
    if an.B.name == "bug_hurrier": import melee; melee.small(an, only)   # v0.3.1 (v031-melee): ready and its own strikes (melee.py)
    if an.B.name == "bug_hurrier": import kills; kills.clips(an, only)   # v0.1.2 (kills W3): its kill moves (kills.py); the small workers have their own
def rvm(v):
    from anim import rv
    return rv(v)
