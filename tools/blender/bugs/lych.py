"""Lych (our men call it the Pit bug): lies under worn ground and takes the one who carries (GAME_BIBLE 8.41). Tortoise beetle, mole cricket and antlion larva: its five back
plates grown wide, flat and overlapping into one low oval lid whose rim comes down almost to the ground, soil caked in the grooves and a few root threads over it; when it lies
flush the lid is the ground. Under the lid's front a low wedge head with six small dark eyes and short stubby toothed jaws (it digs, it doesn't cut). Two short thick working
limbs, each ending in a rake of five long curved tines with gaps between them (never a blade, never a spade). Four short thick walking legs splayed flat out sideways, so it
lies low. Not a trapdoor spider (no spider body, no silk door: the lid is its own plates) and not a sand worm.

The lid's plates are hinged at their back edges (each plate's joint sits at its rear), so its kill moves lift the front edge like a hatch (kills.py STYLE "pit").
python tools/blender/bugs/build.py lych; python tools/blender/bugs/anim.py lych"""
from anatomy import *
import finish, heavy

LYCH = dict(ts=1.40, walk=(1.2, .80, .62, .05), run=(2.0, .56, .52, .07), bob=.022, kind="claw", roll=.95)   # heavy.py's gait numbers: slow and low (bodies.json bug_lych walk 1.2, run 2.0)
EARTH = .75                                                       # how much soil the lid's grooves hold (paint.py plate "earth")

def build():
    B = Bug("bug_lych", 1.3, ((1.25, 1.15), (1.2, 1.1), (1, 1))); g = B.rig; B.band = 1.0
    line = CubicSpline([0, .22, .42, .60, .80, 1], [A(1.10, 0, .47), A(.66, 0, .52), A(.12, 0, .54), A(-.40, 0, .53), A(-.92, 0, .49), A(-1.36, 0, .41)], axis=0); X = lambda s: line(np.asarray(s))
    g.add("body", None, (.06, 0, .50)); g.add("abd_a", "body", (-.38, 0, .50)); g.add("abd_b", "abd_a", (-.90, 0, .45)); g.add("neck", "body", (.70, 0, .45)); g.add("head", "neck", (.88, 0, .41))
    def w(P):
        x = P[:, 0]; a = ss(-.05, -.55, x); b = ss(-.62, -1.10, x); n = ss(.60, .86, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    # the flesh under the lid: wide and low, breathing slits along the flank under the rim
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .25, .42, .58, .74, .88, 1], [.18, .38, .58, .64, .60, .50, .34, .08], [.08, .15, .19, .21, .20, .17, .12, .04], [.11, .17, .21, .22, .21, .18, .13, .04], w,
         slits=[(.42, .26, .055), (.50, .26, .062), (.58, .26, .065), (.66, .26, .062), (.74, .26, .055), (.82, .26, .045)], lods=((17, 15), (9, 9), (4, 5)), sag=.05)
    # the lid: the five family plates, flat, wide and overlapping, the rims low at the sides; soil in the grooves (attribute earth), worn pale rims as concentric ridges
    ring = lambda a, b: .022 * np.abs(np.sin(a * np.pi * 5.0 + .6 * b * b)) ** 4 * ss(.10, .55, a)        # growth ridges across each plate: the old rims of its moults
    k = dict(jag=.022, thick=.045, keel_w=.30, side_wave=.012, round_=1.40, bumps=ring, attr=dict(earth=EARTH))
    hood(B, "plate_1", "plate_1", "plate_1", X, .00, .320, [.50, .94, 1.18, 1.28], [.26, .34, .38, .40], keel=.02, flare=.02, dip=.01, chev=.04, lobe=.03, corner=.05, low=.50, phi=1.62, seed=181, ridges=.015, **k)
    hood(B, "plate_2", "plate_2", "plate_2", X, .240, .500, [1.22, 1.30, 1.34, 1.36], [.38, .40, .41, .41], keel=.02, flare=.02, dip=.01, chev=.04, lobe=.03, corner=.05, low=.50, phi=1.62, seed=182, ridges=.015, **k)
    hood(B, "plate_3", "plate_3", "plate_3", X, .420, .680, [1.33, 1.36, 1.36, 1.34], [.40, .41, .41, .40], keel=.02, flare=.02, dip=.01, chev=.04, lobe=.03, corner=.05, low=.50, phi=1.62, seed=183, ridges=.015, **k)
    hood(B, "plate_4", "plate_4", "plate_4", X, .600, .840, [1.31, 1.27, 1.20, 1.10], [.39, .37, .35, .33], keel=.02, flare=.02, dip=.01, chev=.04, lobe=.03, corner=.05, low=.50, phi=1.62, seed=184, ridges=.015, **k)
    hood(B, "plate_5", "plate_5", "plate_5", X, .760, .990, [1.08, .92, .72, .44], [.32, .28, .23, .15], keel=.02, flare=.02, dip=.01, chev=.05, lobe=.03, corner=.04, low=.50, phi=1.62, seed=185, ridges=.015, **k)
    for i, (s, pa) in enumerate(((.32, "body"), (.50, "body"), (.68, "abd_a"), (.84, "abd_a"), (.99, "abd_b"))): g.add(f"plate_{i + 1}", pa, X(s) + A(0, 0, .30))   # hinged at the back edge
    # four short thick walking legs splayed flat sideways, feet out past the lid's rim
    leg(B, "leg_l1", [(.32, .28, .36), (.38, .48, .34), (.50, .90, .55), (.66, 1.28, .12), (.80, 1.42, .030)], (.115, .105, .080, .052), thorns=.35, tn=(2, 4))
    leg(B, "leg_l2", [(-.52, .28, .36), (-.62, .48, .34), (-.84, .90, .55), (-1.10, 1.26, .12), (-1.26, 1.38, .030)], (.115, .108, .082, .052), thorns=.35, tn=(2, 4))
    rake(B)
    head(B, [(.78, 0, .45), (.98, 0, .42), (1.13, 0, .34), (1.19, 0, .25)], curve([0, .12, .3, .5, .7, .88, 1], A(.20, .26, .27, .25, .20, .14, .09)), curve([0, .12, .3, .5, .7, .88, 1], A(.11, .14, .135, .12, .10, .075, .05)),
         [(.110, .58, .024), (.150, .50, .019), (.160, .66, .016)], dict(len=.13, r=.046, gap=.090, curl=.30, teeth=(.45, .60, .75)), dict(len=.42, r=.011, u=.070, v=.80, dirs=[(.65, .55, .30), (.85, .50, -.15), (.6, .35, -.55)]), cowl=.08, crest=.04)
    # root threads over the lid, and bristles at the hind end
    rn = np.random.default_rng(41); r0 = None
    for i, pl in enumerate(("plate_2", "plate_3", "plate_3", "plate_4", "plate_2", "plate_4")):
        r0 = hairs(B, B.by(pl).surf, pl, pl, [(rn.uniform(.18, .82), rn.uniform(.20, .50), rn.uniform(.8, 1.3))], .34, .007, name=f"root{i}_", share=r0, kind="horn", lean=.97)
    fl = B.by("flesh").surf; hairs(B, fl, "abd_b", None, [(.5 + x, v, s) for x, v, s in ((.30, .92, 1), (-.30, .93, .9), (.24, .96, 1.1), (-.24, .96, 1.0))], .12, .005, name="ha", lean=.6)
    finish.gore(B)
    B.finish = lambda atlas, size, root_: finish.write(B, atlas, size, root_, ACTS, 1.2, 1.2, {"load": "plate_3", "mouth": "head"}); return B

def rake(B):
    """The working limbs: short and thick, each ending in a knuckle bar with a rake of five long curved tines, gaps between them: it combs the earth out from under itself, and holds."""
    n = "arm_l"; s0, s1, s2 = A(.52, .26, .35), A(.72, .44, .31), A(.97, .52, .26); upr, f, up = upper(B, n, s0, s1, s2, .085, .078)
    d = unit(A(.82, .10, -.52)); q0 = s2 + d * .03; q1 = s2 + d * .24; k = dict(both=True, part=n)
    B.add(n + "_fore", loft([q0, (q0 + q1) / 2 + up * .015, q1], even(A(.068, .062, .056)), even(A(.072, .066, .058)), caps=(.08, .04), keels=[(0, .2, .04)]), "horn", n + "_c", [((0, .3, .7, 1), 8), ((0, .5, 1), 5), ((0, 1), 4)], red=.3, **k)
    lat = unit(np.cross(A(0, 0, 1), d)); dn = unit(np.cross(d, lat)) * -1
    B.add(n + "_bar", ball(q1 + d * .035, (.055, .150, .045), frame(d, A(0, 0, 1))), "horn", n + "_c", [(7, 10), (4, 6), None], red=.25, **k)
    t0 = None
    for i in range(5):                                            # long, curved down and back: a rake, with gaps a hand wide between the tines
        o = (i - 2) * .068; b = q1 + d * .06 + lat * o; L = .30 - .025 * abs(i - 2)
        pts = [b - d * .02, b + d * L * .40 + dn * L * .08, b + d * L * .72 + dn * L * .42, b + d * L * .62 + dn * L * .78]
        nm = f"{n}_tine{i}"; B.add(nm, loft(pts, curve([0, .15, .5, .85, 1], A(1.0, .90, .62, .30, .05) * .024), curve([0, .15, .5, .85, 1], A(1.1, 1.0, .70, .34, .05) * .030), up=lat, caps=(.05, .02), power=1.6),
                               "bone", n + "_c", [((0, .1, .3, .55, .8, .97), 6), ((.02, .5, .97), 4), None], share=t0, **k); t0 = t0 or nm
    spikes(B, upr, n + "_b", n, (.05,), 3, .05, True, .30, .85, name=n + "_u", lean=.45)

ACTS = {"Idle": dict(clip="idle"), "Walk": dict(clip="walk", speed=1.2), "Run": dict(clip="run", speed=2.0), "Strike": dict(clip="strike"), "Flinch": dict(clip="flinch"), "Emerge": dict(clip="emerge"),
        "Burrow": dict(clip="burrow", hold=True), "Dead": dict(clip="die", hold=True, others=["die_b"])}

def clips(an, only):
    names = {"idle", "walk", "run", "strike", "flinch", "emerge", "die", "die_b"}
    heavy.clips(an, (only or names) & names or {"none"}, LYCH)
    if not only or "burrow" in only: burrow(an)
    import kills; kills.clips(an, only)   # its pit moves (kills.py STYLE "pit")

def burrow(an):
    """It digs in backwards: the rakes comb the earth out from under its front, the legs splay and work, it settles down and back until the lid's rim is in the ground and the lid
    lies flush, with a last shudder of the plates. It ends with the lid at the ground (the rules say it is gone)."""
    from anim import Pose, feelers, jaws, mouth, plates, key, rv, LEGS, A, ss
    S = an.S; T = 3.0; n = round(T * 30) + 1; down = float(an.rig.pos[0][2]) * .92
    def f(t, u):
        P = Pose(an); dig = ss(.02, .18, u) * ss(1., .85, u); go = ss(.12, .90, u) ** 1.2; sh = np.sin(t * 36) * ss(.10, .25, u) * ss(1, .82, u) + .6 * np.sin(t * 52) * ss(.86, .92, u) * ss(1, .95, u)
        P.pos = P.pos + A(-.18 * go + .01 * sh, .006 * sh, -down * go); P.rot = A(.015 * sh, -.06 * dig + .04 * go, .01 * sh)
        P.add("neck", (0, .10 * dig - .12 * go, 0)); P.add("head", (0, .12 * dig - .10 * go, 0)); P.add("abd_a", (0, .04 * go, 0)); P.add("abd_b", (0, .06 * go, 0)); jaws(P, .08 + .12 * dig)
        plates(P, lambda i: .15 * sh * (1.2 - .15 * i) - .05 * go, .06); feelers(P, t, T, .5 * (1 - go)); P.both("feel_l_a", (0, -.9 * go, 0)); mouth(P, t, T, .5)
        for sd in ("l", "r"):
            m = 1 if sd == "l" else -1; rk = np.sin(np.pi * 2 * ((u * 5) % 1)) * dig * (1 - .6 * go)
            P.add(f"arm_{sd}_a", (0, .18 * dig - .10 * go, m * .06 * rk)); P.add(f"arm_{sd}_b", (0, -.20 * dig + .30 * rk, 0)); P.add(f"arm_{sd}_c", (0, .35 * dig - .25 * rk + .2 * go, 0))
        for i, nm in enumerate(LEGS):                                  # the feet splay out and work down, then lie flat with the body
            k = ss((.15, .20, .30, .35)[i], (.75, .78, .88, .90)[i], u); g = P.foot[nm]; flat = P.pos + rv(P.rot) @ ((g - an.rig.pos[0]) * A(1.0, 1.08, 1.0)); w_ = np.sin(np.pi * 2 * ((u * 3 + i * .25) % 1)) * dig * (1 - k) * .04 * S
            P.foot[nm] = g * (1 - k) + flat * k + A(0, 0, max(w_, 0)); P.pitch[nm] = .3 * k
        return P
    an.clip("burrow", n, f, False)
