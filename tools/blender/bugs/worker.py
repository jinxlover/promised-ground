"""What the small workers share: a short, high-backed body on four quick legs, the Hurrier's movement. biter.py and porter.py add the trade."""
from anatomy import *
import finish, hurrier

def start(name, basket=False, fine=None):
    B = Bug(name, 1.0, fine); g = B.rig; B.band = 1.55
    line = CubicSpline([0, .22, .42, .60, .80, 1], [A(.55, 0, .70), A(.31, 0, .82), A(.04, 0, .86), A(-.22, 0, .82), A(-.52, 0, .70), A(-.82, 0, .52)], axis=0); X = lambda s: line(np.asarray(s)); B.line = X
    g.add("body", None, (.04, 0, .74)); g.add("abd_a", "body", (-.20, 0, .76)); g.add("abd_b", "abd_a", (-.48, 0, .68)); g.add("neck", "body", (.42, 0, .72)); g.add("head", "neck", (.53, 0, .69))
    def w(P):
        x = P[:, 0]; a = ss(-.02, -.30, x); b = ss(-.36, -.58, x); n = ss(.36, .50, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .25, .42, .58, .74, .88, 1], [.08, .15, .225, .235, .212, .172, .125, .03], [.07, .115, .168, .168, .146, .114, .086, .03], [.09, .15, .22, .25, .25, .215, .14, .03], w,
         slits=[(.52, .25, .032), (.60, .25, .036), (.68, .25, .036), (.76, .25, .032), (.84, .25, .026)])
    k = dict(thick=.021, keel_w=.13); small = [((0, .15, .35, .5, .59, .64, 1), 9), ((0, .4, .6, 1), 5), None]
    hood(B, "plate_1", "plate_1", "plate_1", X, .00, .300, [.17, .26, .315, .335], [.145, .225, .275, .298], keel=.14, flare=.045, dip=.026, chev=.080, lobe=.030, corner=.090, low=.58, phi=1.76, seed=33, ridges=.06, **k)
    hood(B, "plate_2", "plate_2", "plate_2", X, .255, .470, [.275, .305, .325, .332], [.235, .265, .288, .302], keel=.16, flare=.055, dip=.022, chev=.085, lobe=.032, corner=.082, low=.48, phi=1.64, seed=34, ridges=.06, **k)
    if not basket:
        hood(B, "plate_3", "plate_3", "plate_3", X, .425, .630, [.268, .292, .308, .314], [.232, .258, .276, .288], keel=.17, flare=.055, dip=.020, chev=.085, lobe=.030, corner=.078, low=.44, phi=1.58, seed=35, ridges=.06, **k)
        hood(B, "plate_4", "plate_4", "plate_4", X, .585, .775, [.235, .260, .272, .276], [.205, .225, .240, .250], keel=.18, flare=.050, dip=.018, chev=.080, lobe=.028, corner=.072, low=.42, phi=1.56, seed=36, ridges=.06, **k)
    else:                                                         # the Porter's third plate is the basket's front wall; the fourth lies under the load
        hood(B, "plate_3", "plate_3", "plate_3", X, .425, .560, [.262, .285, .298, .302], [.225, .250, .268, .290], keel=.24, flare=.110, dip=.010, chev=.050, lobe=.045, corner=.090, low=.44, phi=1.58, seed=35, ridges=.06, **k)
        hood(B, "plate_4", "plate_4", "plate_4", X, .565, .775, [.235, .256, .262, .262], [.195, .205, .205, .205], keel=.05, flare=.012, dip=.016, chev=.060, lobe=.020, corner=.060, low=.42, phi=1.56, seed=36, **k)
    hood(B, "plate_5", "plate_5", "plate_5", X, .735, .900, [.185, .205, .212, .213], [.155, .170, .180, .186] if not basket else [.150, .155, .155, .155], keel=.20, flare=.045, dip=.014, chev=.075, lobe=.025, corner=.066, low=.42, phi=1.55, seed=37, ridges=.06, **k)
    hood(B, "tail_1", "abd_b", None, X, .860, .985, [.128, .140, .138], [.105, .115, .114], keel=.22, flare=.032, dip=.008, chev=.080, lobe=.018, corner=.055, low=.46, phi=1.62, seed=38, lods=small, **k)
    hood(B, "tail_2", "abd_b", None, X, .950, 1.06, [.082, .080, .054], [.066, .062, .048], keel=.26, flare=.014, dip=.0, chev=.090, lobe=.012, corner=.045, low=.6, phi=1.9, seed=39, lods=[((0, .3, .5, .6, 1), 7), ((0, .6, 1), 5), ((0, .59, 1), 3)], **k)
    for i, (s, pa) in enumerate(((.02, "body"), (.265, "body"), (.435, "abd_a"), (.595, "abd_a"), (.745, "abd_b"))): g.add(f"plate_{i + 1}", pa, X(s) + A(0, 0, .13))
    leg(B, "leg_l1", [(.16, .17, .58), (.22, .29, .54), (.34, .52, .84), (.47, .66, .22), (.58, .74, .033)], (.066, .062, .042, .024))
    leg(B, "leg_l2", [(-.14, .17, .58), (-.20, .29, .54), (-.40, .52, .86), (-.66, .66, .23), (-.80, .74, .033)], (.066, .066, .044, .024))
    return B

def face(B, jaw, feel=.50, hd=1.0):
    """The common head, with the jaws of the trade."""
    h = head(B, [(.49, 0, .72), (.645, 0, .69), (.755, 0, .585), (.805, 0, .455)], curve([0, .12, .3, .5, .7, .88, 1], A(.115, .155, .162, .152, .126, .090, .060) * hd), curve([0, .12, .3, .5, .7, .88, 1], A(.092, .125, .122, .108, .088, .064, .045) * hd),
             [(.135, .60, .0215), (.190, .50, .0170), (.200, .67, .0150)], jaw, dict(len=feel, r=.0088, u=.075, v=.78, dirs=[(.65, .45, .65), (.80, .50, -.1), (.6, .30, -.75)]))
    fl = B.by("flesh").surf; h0 = hairs(B, fl, "abd_b", None, [(.5 + x, v, s) for x, v, s in ((.30, .92, 1), (-.30, .93, .9), (.24, .96, 1.2), (-.24, .96, 1.1))], .11, .0042, name="ha", lean=.6)
    hairs(B, h, "head", "head", [(.5 + x, v, s) for x, v, s in ((.33, .75, 1), (-.33, .75, 1), (.36, .6, .8), (-.36, .6, .9))], .075, .0034, name="hh", share=h0, lean=.35); return h

ACTS = {"Climb": dict(clip="climb"), "Idle": dict(clip="idle"), "Walk": dict(clip="walk", speed=1.6), "Carry": dict(clip="walk", speed=1.6), "Run": dict(clip="run", speed=3.8), "Strike": dict(clip="strike", others=["strike_b"]), "Flinch": dict(clip="flinch"), "Emerge": dict(clip="emerge"),
        "Work": dict(clip="work"), "Lift": dict(clip="lift"), "Dead": dict(clip="die", hold=True, others=["die_b"])}
def done(B, height, sockets):
    finish.gore(B); porter = B.name == "bug_porter"; acts = {k: v for k, v in ACTS.items() if k != "Lift" or porter}; acts["Dead"] = dict(clip="die", hold=True) if porter else acts["Dead"]      # it cannot lie on its back: the basket
    B.acts = acts; B.finish = lambda atlas, size, root_: finish.write(B, atlas, size, root_, B.acts, height, .55, sockets); return B     # a trade may change B.acts after (the Biter's Work is its wire cut)

def clips(an, only):
    """The Hurrier's clips on shorter legs, and the trade's own work."""
    if (not only or "climb" in only) and an.B.name == "bug_porter": import climb; climb.clip(an)   # v0.1.2 (rooms W4): the Porter up a wall (the Biter and Builder bug call it themselves)
    from anim import Pose, feelers, jaws, mouth, plates, key, TAU, A, ss
    own = {"work", "lift"}; names = {"idle", "walk", "run", "strike", "strike_b", "flinch", "emerge", "die", "die_b"}; porter = an.B.name == "bug_porter"; names -= {"die_b"} if porter else set(); hurrier.clips(an, (only or names) & names or {"none"}, run=3.8, low=.82); S = np.sin
    if not only or "work" in only:
        if not porter:                                            # sets both chisels to the face, leans in, and levers a piece off
            def f(t, u):
                P = Pose(an); w = lambda k, p=0.: S(TAU * (k * u + p)); bite = key(u, (0, 0), (.18, 0), (.28, 1), (.46, 1), (.60, 0), (1, 0)); push = key(u, (0, 0), (.14, -.4), (.26, 1), (.44, .9), (.58, -.5), (.80, -.2), (1, 0)); twist = key(u, (0, 0), (.30, 0), (.42, .30), (.50, -.34), (.60, .1), (1, 0))
                P.pos = P.pos + A(.085 * push, .02 * twist, -.07 + .02 * push); P.rot = A(.22 * twist, .07 + .06 * push, .05 * twist); P.add("abd_a", (0, -.05 - .05 * push, -.10 * twist)); P.add("abd_b", (0, -.05 * push, -.10 * twist)); P.add("neck", (.2 * twist, -.10 + .05 * push, 0)); P.add("head", (.35 * twist, -.22 + .10 * push + .18 * max(0, -twist), .1 * twist)); jaws(P, .42 - .52 * bite + .03 * bite * S(t * 70))
                plates(P, lambda i: .3 + bite * .6 + .3 * w(2, -.06 * i), .05); P.both("arm_l_b", (0, -.12 + .10 * push, .05)); P.both("arm_l_c", (0, -.15 * push, 0)); feelers(P, t, 1.4, .6); P.both("feel_l_a", (0, -.5, 0)); mouth(P, t, 1.4); return P
            an.clip("work", 43, f, True)
        else:                                                     # packs the load down with the arms, shifting its weight
            def f(t, u):
                P = Pose(an); w = lambda k, p=0.: S(TAU * (k * u + p)); P.pos = P.pos + A(.02 * w(1), .04 * w(1, .2), -.05 + .025 * w(2)); P.rot = A(.08 * w(1, .2), .05 * w(2, .1), .10 * w(1)); P.add("abd_a", (.05 * w(2), .05 * w(2, .3), 0)); P.add("basket", (.05 * w(2, .1), .05 * w(2, .25), 0)); P.add("neck", (0, .06, .1 * w(1, .2))); P.add("head", (0, .08 + .06 * w(2), .25 * w(1, .2)))
                for s, q in (("l", 0.), ("r", .5)): v = key((u + q) % 1, (0, 0), (.25, 1), (.5, -.3), (.75, -.5), (1, 0)); m = 1 if s == "l" else -1; P.add(f"arm_{s}_b", (0, -.35 * v, m * .15 * v)); P.add(f"arm_{s}_c", (0, .30 * v, m * -.10))
                jaws(P, .2 + .15 * w(4)); plates(P, lambda i: w(2, .2 - .08 * i), .04); feelers(P, t, 1.6, .8); mouth(P, t, 1.6); return P
            an.clip("work", 49, f, True)
    if porter and (not only or "lift" in only):                    # kneels for the load, takes the weight, rises
        def f(t, u):
            P = Pose(an); k = ss(0, .28, u) * ss(1, .62, u); hit = np.exp(-max(u - .42, 0) * 14) * S(max(u - .42, 0) * 50) * (u > .42); P.pos = P.pos + A(-.02 * k, 0, -.30 * k - .03 * hit); P.rot = A(0, -.10 * k + .03 * hit, 0); P.add("abd_a", (0, -.10 * k - .06 * hit, 0)); P.add("basket", (0, .05 * hit, 0)); P.add("neck", (0, .08 * k, 0)); P.add("head", (0, .08 * k, .35 * S(u * 6.2832) * k)); jaws(P, .1 + .1 * k); plates(P, lambda i: k * .5 + hit, .07); feelers(P, t, 1.5, .8); mouth(P, t, 1.5); P.both("arm_l_b", (0, -.2 * k, .15 * k)); return P
        an.clip("lift", 46, f, False)
