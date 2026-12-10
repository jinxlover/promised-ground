"""Beadle: carries agreements and alarm. Mantis and whip scorpion: forebody held high, a tall comb of blades fanned over the neck, feelers longer than the body."""
from anatomy import *
import finish, heavy

def comb(B, base, part="plate_1", n=9):
    """The trade's tool: a fan of flat blades growing out of the neck shield, joined at the foot by webbed horn. Others turn to face it."""
    r = np.random.default_rng(5); t0 = None; feet = []; mids = []
    for i in range(n):
        q = i / (n - 1) * 2 - 1; aq = abs(q); p, nn, _, _ = on(base, .5 + .335 * q, .46 + .05 * (1 - aq)); nn = nn if nn[2] > -.1 else -nn
        L = (1.12 - .50 * aq ** 1.6) * (1 if i % 2 == 0 else .84); d = unit(A(-.42 - .12 * aq, q * .98, 1.0 - .28 * aq)); side = unit(np.cross(d, A(1, 0, 0))); back = unit(np.cross(side, d)); w = .058 * (1.15 - .35 * aq)
        pts = [p - nn * .05, p + d * L * .30 + A(.05, 0, .02), p + d * L * .66 + A(.02, 0, 0), p + d * L + A(-.12, 0, -.02)]; kn = [0, .07, .20, .45, .70, .88, 1]
        bl = loft(pts, curve(kn, A(1.45, 1.25, .82, .78, .98, .72, .05) * w), curve(kn, A(1.1, .9, .50, .36, .30, .20, .03) * w), up=back, caps=(.04, .01), power=1.45, keels=[(0, .55, .05), (.5, .35, .05)])
        def f(U, V, bl=bl): P, a = bl.f(U, V); a["pale"] = np.clip(.10 + ss(.45, 1., V) * .85 + .22 * np.exp(-((np.abs(U - .5) - .25) / .05) ** 2) * ss(.2, .5, V), 0, 1); return P, a
        mid = i == n // 2; nm = f"comb_{i}"; B.add(nm, Surf(f), "bone", part, [((0, .06, .16, .30, .46, .62, .78, .90, .99), 7), ((.02, .25, .7, .99), 4), ((.0, .7, 1), 4) if i % 4 == 0 else None], part=part, share=t0, dens=1.3); t0 = t0 or nm
        feet.append(bl.at(np.array(.05))); mids.append(bl.at(np.array(.34)))
    w0 = None
    for i in range(n - 1):                                         # webs of horn between neighbours: one low and thick, one thin and torn higher up
        for j, (P_, r_, kd) in enumerate(((feet, .062, "horn"), (mids, .020, "joint"))):
            a, b = P_[i], P_[i + 1]; m = (a + b) / 2 + A(0, 0, -.020 if j else .03); nm = f"web{j}_{i}"; B.add(nm, loft([a, m, b], even(A(1.1, .85, 1.1) * r_), even(A(1.6, 1.25, 1.6) * r_), up=(-.4, 0, 1), caps=(0, 0)), kd, part, [((0, .5, 1), 5), ((0, 1), 4) if not j else None, None], part=part, share=w0 if j == 0 else (f"web1_0" if i else None), red=.25, ground=False); w0 = w0 or nm

def build():
    B = Bug("bug_beadle", 1.5, ((1.15, 1.12), (1.30, 1.22), (1.1, 1.2))); g = B.rig; B.band = 1.7
    line = CubicSpline([0, .22, .42, .58, .78, 1], [A(1.02, 0, 1.80), A(.64, 0, 1.76), A(.20, 0, 1.50), A(-.20, 0, 1.27), A(-.76, 0, 1.20), A(-1.46, 0, 1.06)], axis=0); X = lambda s: line(np.asarray(s))
    g.add("body", None, (.12, 0, 1.28)); g.add("abd_a", "body", (-.28, 0, 1.24)); g.add("abd_b", "abd_a", (-.80, 0, 1.16)); g.add("neck", "body", (.80, 0, 1.70)); g.add("head", "neck", (.98, 0, 1.72))
    def w(P):
        x = P[:, 0]; a = ss(-.02, -.44, x); b = ss(-.60, -.96, x); n = ss(.72, .94, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .28, .44, .58, .72, .86, 1], [.10, .17, .29, .26, .22, .245, .20, .04], [.08, .14, .23, .20, .16, .165, .135, .04], [.11, .19, .33, .30, .18, .31, .24, .04], w,
         slits=[(.63, .25, .052), (.70, .25, .060), (.77, .25, .060), (.84, .25, .052), (.90, .25, .040)], lods=((18, 14), (9, 9), (4, 5)))
    k = dict(thick=.034, keel_w=.13, jag=.018)
    hood(B, "plate_1", "plate_1", "plate_1", X, .015, .345, [.22, .35, .45, .50], [.19, .30, .39, .44], keel=.16, flare=.090, dip=.040, chev=.13, lobe=.055, corner=.17, low=.62, phi=1.78, seed=43, ridges=.06, **k)
    hood(B, "plate_2", "plate_2", "plate_2", X, .295, .510, [.37, .42, .45, .465], [.33, .36, .385, .40], keel=.19, flare=.085, dip=.032, chev=.145, lobe=.050, corner=.14, low=.48, phi=1.66, seed=44, ridges=.07, **k)
    hood(B, "plate_3", "plate_3", "plate_3", X, .460, .645, [.30, .345, .375, .385], [.27, .30, .32, .335], keel=.21, flare=.085, dip=.028, chev=.145, lobe=.046, corner=.125, low=.40, phi=1.57, seed=45, ridges=.07, **k)
    hood(B, "plate_4", "plate_4", "plate_4", X, .612, .790, [.26, .315, .345, .35], [.225, .255, .28, .29], keel=.22, flare=.080, dip=.026, chev=.14, lobe=.040, corner=.115, low=.38, phi=1.55, seed=46, ridges=.07, **k)
    hood(B, "plate_5", "plate_5", "plate_5", X, .755, .905, [.24, .27, .29, .295], [.19, .212, .228, .236], keel=.24, flare=.072, dip=.022, chev=.13, lobe=.036, corner=.105, low=.38, phi=1.54, seed=47, ridges=.07, **k)
    hood(B, "tail_1", "abd_b", None, X, .875, .992, [.175, .195, .19], [.14, .155, .155], keel=.27, flare=.055, dip=.012, chev=.13, lobe=.030, corner=.09, low=.4, phi=1.6, seed=48, lods=[((0, .15, .35, .5, .59, .64, 1), 9), ((0, .4, .6, 1), 5), None], **k)
    hood(B, "tail_2", "abd_b", None, X, .955, 1.07, [.12, .12, .078], [.096, .092, .072], keel=.30, flare=.024, dip=.0, chev=.18, lobe=.018, corner=.08, low=.6, phi=1.95, seed=49, lods=[((0, .3, .5, .6, 1), 7), ((0, .6, 1), 5), ((0, .59, 1), 3)], **k)
    for i, (s, pa) in enumerate(((.03, "body"), (.305, "body"), (.47, "abd_a"), (.62, "abd_a"), (.765, "abd_b"))): g.add(f"plate_{i + 1}", pa, X(s) + A(0, 0, .18))
    comb(B, B.by("plate_1").surf)
    leg(B, "leg_l1", [(.30, .22, 1.14), (.42, .42, 1.05), (.70, .86, 1.50), (.94, 1.12, .42), (1.12, 1.26, .054)], (.105, .096, .065, .038), thorns=1.05)
    leg(B, "leg_l2", [(-.16, .22, 1.10), (-.26, .42, 1.03), (-.64, .88, 1.54), (-1.18, 1.14, .42), (-1.42, 1.26, .054)], (.105, .104, .068, .038), thorns=1.05)
    sickle(B, (.72, .19, 1.46), (.88, .38, 1.32), (1.28, .60, 1.70), [(-.08, 0, .045), (.10, .04, .075), (.36, .06, -.03), (.52, .02, -.36), (.50, -.05, -.74), (.34, -.12, -1.12)], .088, .078, .056, .084, teeth=8, tooth=1.9)
    head(B, [(.92, 0, 1.80), (1.17, 0, 1.79), (1.36, 0, 1.62), (1.45, 0, 1.40)], curve([0, .12, .3, .5, .7, .88, 1], A(.170, .225, .235, .222, .180, .125, .082)), curve([0, .12, .3, .5, .7, .88, 1], A(.135, .180, .176, .156, .126, .090, .062)),
         [(.135, .62, .033), (.190, .51, .027), (.200, .68, .023)], dict(len=.37, r=.062, gap=.092), dict(len=2.15, r=.0185, u=.085, v=.66, dirs=[(.42, .42, .95), (.30, .75, .42), (-.25, .60, -.30)]), crest=.14)
    fl = B.by("flesh").surf; h0 = hairs(B, fl, "abd_b", None, [(.5 + x, v, s) for x, v, s in ((.30, .93, 1), (-.30, .94, .9), (.22, .97, 1.2), (-.22, .97, 1.1), (.38, .90, .7), (-.38, .91, .8))], .19, .0062, name="ha", lean=.6)
    hairs(B, B.by("head").surf, "head", "head", [(.5 + x, v, s) for x, v, s in ((.33, .75, 1), (-.33, .75, 1), (.36, .6, .8), (-.36, .6, .9), (.30, .9, .9), (-.30, .9, .8))], .12, .005, name="hh", share=h0, lean=.35)
    finish.gore(B); B.finish = lambda atlas, size, root_: finish.write(B, atlas, size, root_, ACTS, 2.6, .9, {"load": "plate_3", "mouth": "head"}); return B

ACTS = {"Idle": dict(clip="idle"), "Walk": dict(clip="walk", speed=1.8), "Run": dict(clip="run", speed=4.4), "Strike": dict(clip="strike", others=["strike_b"]), "Flinch": dict(clip="flinch"), "Emerge": dict(clip="emerge"), "Work": dict(clip="work"), "Dead": dict(clip="die", hold=True, others=["die_b"]),
        "Summon": dict(clip="summon")}   # v0.3.2 (v032-bugs, G05): summoning its colony
HOW = dict(ts=1.12, walk=(1.8, .80, .62, .13), run=(4.4, .533, .40, .17), bob=.026, kind="claw", roll=1.30)
def clips(an, only):
    heavy.clips(an, only, HOW)
    import kills; kills.clips(an, only)   # v0.1.2 (kills W3): its kill moves (kills.py)
    if not only or "summon" in only: summon(an)

def summon(an):
    """v0.3.2 (v032-bugs, G05): the summons. It rears up on its hind pair and holds there in the open: the comb over its neck fans out and stands tall, both feelers go straight
    up and spread, quivering fast, the sickles open wide and the front feet come off the ground; the abdomen pulses twice a loop. Nothing glows (ART.md): only the shape says it.
    A loop of 2.4 s in whole beats, so it holds for as long as the summons lasts."""
    from anim import Pose, feelers, jaws, mouth, plates, TAU, LEGS, A
    S = an.S; n = 73; T = (n - 1) / 30; sn = np.sin
    def arms(P, a, b, c):
        for sd, m in (("l", 1), ("r", -1)): P.add(f"arm_{sd}_a", (a[0] * m, a[1], a[2] * m)); P.add(f"arm_{sd}_b", (b[0] * m, b[1], b[2] * m)); P.add(f"arm_{sd}_c", (c[0] * m, c[1], c[2] * m))
    def f(t, u):
        P = Pose(an); w = lambda k, p=0.: sn(TAU * (k * u + p)); shiver = .004 * w(24) + .003 * w(31, .4)
        P.pos = P.pos + A(-.10 + .008 * w(1), .006 * w(1, .3), .10 + .012 * w(2) + shiver) * S; P.rot = A(.018 * w(1, .2) + shiver * 2, -.26 + .016 * w(2, .1), .010 * w(1, .7))
        P.add("abd_a", (0, .10 + .045 * w(2), .02 * w(1))); P.add("abd_b", (0, .12 + .06 * w(2, .08), .03 * w(1, .1)))            # the abdomen down and pulsing behind the reared forebody
        plates(P, lambda i: (.8 + .25 * w(2, .25 - .08 * i)) * (1 if i else 0), .10); P.add("plate_1", (0, .46 + .03 * w(2) + .015 * w(13), 0))   # the comb stands tall and trembles; the others lift in a slow wave
        P.add("neck", (0, .06 + .02 * w(2, .3), .03 * w(1, .5))); P.add("head", (.02 * w(1), -.06 + .02 * w(2, .6), .04 * w(1, .2))); jaws(P, .22 + .05 * w(4)); mouth(P, t, T, .5)
        feelers(P, t, T, .5); P.both("feel_l_a", (0, -.15, .10)); P.both("feel_l_b", (.80, -.20, 0))                                     # straight up and spread (at rest they arch out and droop)
        for sd, m, ph in (("l", 1, 0.), ("r", -1, .37)):                                                                                   # and quivering fast, each its own way
            P.add(f"feel_{sd}_a", (m * .05 * w(18, ph), .06 * w(15, ph), m * .05 * w(21, ph))); P.add(f"feel_{sd}_b", (0, .12 * w(22, ph + .2), m * .10 * w(19, ph)))
        sway = .05 * w(1, .15); arms(P, (0, -.26 + sway, .42), (0, -.58 + sway, .48), (0, .40 - sway, .05))                                # the sickles held open wide
        for k, leg in enumerate(LEGS[:2]):
            side = 1 if "_l" in leg else -1; P.foot[leg] = P.foot[leg] + A(.08, side * .12, .24 + .015 * w(2, .3 + .5 * k)) * S; P.pitch[leg] = -.55
        return P
    an.clip("summon", n, f, True)
