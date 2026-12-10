"""Hive guard: holds the Hive's heart. Door-head ant and termite soldier: a thick round plug of a head shield facing forward like a door, two short heavy
hooked forelimbs under it, a high armoured back on short stout legs. Bigger and darker than a Blade bug (GAME_BIBLE 8.17)."""
from anatomy import *
import finish, heavy

K = 2.0                                                            # against the Blade bug
def k(*v): return A(*v) * K

def build():
    B = Bug("bug_guard", K, ((1.25, 1.2), (1.3, 1.25), (1.15, 1.2))); g = B.rig; B.band = 1.7
    line = CubicSpline([0, .22, .42, .60, .80, 1], [k(.62, 0, .72), k(.34, 0, .87), k(.04, 0, .91), k(-.24, 0, .87), k(-.56, 0, .80), k(-.90, 0, .62)], axis=0); X = lambda s: line(np.asarray(s))
    g.add("body", None, k(.05, 0, .78)); g.add("abd_a", "body", k(-.20, 0, .81)); g.add("abd_b", "abd_a", k(-.55, 0, .76)); g.add("neck", "body", k(.46, 0, .72)); g.add("head", "neck", k(.58, 0, .68))
    def w(P):
        x = P[:, 0] / K; a = ss(-.02, -.30, x); b = ss(-.42, -.66, x); n = ss(.40, .56, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .28, .44, .58, .72, .86, 1], A(.10, .16, .25, .24, .22, .20, .15, .03) * K, A(.08, .13, .19, .18, .16, .14, .10, .03) * K, A(.10, .16, .26, .25, .21, .21, .16, .03) * K, w,
         slits=[(.60, .25, .036 * K), (.68, .25, .042 * K), (.76, .25, .042 * K), (.84, .25, .036 * K)], lods=((18, 15), (9, 9), (4, 5)))
    kk = dict(thick=.034 * K, keel_w=.14, jag=.016 * K)            # thick plates, iron-fed, a high keel down the back
    hood(B, "plate_1", "plate_1", "plate_1", X, .015, .330, A(.19, .29, .34, .36) * K, A(.17, .26, .31, .33) * K, keel=.26, flare=.060, dip=.030, chev=.10, lobe=.035, corner=.12, low=.70, phi=1.86, seed=71, ridges=.07, **kk)
    hood(B, "plate_2", "plate_2", "plate_2", X, .290, .505, A(.30, .33, .35, .36) * K, A(.27, .30, .32, .33) * K, keel=.28, flare=.070, dip=.024, chev=.11, lobe=.038, corner=.10, low=.58, phi=1.72, seed=72, ridges=.07, **kk)
    hood(B, "plate_3", "plate_3", "plate_3", X, .455, .640, A(.29, .31, .33, .335) * K, A(.25, .28, .30, .31) * K, keel=.30, flare=.070, dip=.022, chev=.11, lobe=.036, corner=.095, low=.50, phi=1.64, seed=73, ridges=.07, **kk)
    hood(B, "plate_4", "plate_4", "plate_4", X, .610, .790, A(.26, .28, .295, .30) * K, A(.22, .25, .265, .275) * K, keel=.30, flare=.065, dip=.020, chev=.10, lobe=.032, corner=.090, low=.48, phi=1.60, seed=74, ridges=.07, **kk)
    hood(B, "plate_5", "plate_5", "plate_5", X, .755, .905, A(.22, .24, .25, .25) * K, A(.18, .20, .21, .215) * K, keel=.30, flare=.055, dip=.018, chev=.10, lobe=.028, corner=.080, low=.46, phi=1.58, seed=75, ridges=.07, **kk)
    hood(B, "tail_1", "abd_b", None, X, .875, .992, A(.15, .16, .155) * K, A(.12, .13, .13) * K, keel=.30, flare=.040, dip=.008, chev=.10, lobe=.020, corner=.065, low=.46, phi=1.6, seed=76, lods=[((0, .15, .35, .5, .59, .64, 1), 9), ((0, .4, .6, 1), 5), None], **kk)
    for i, (s, pa) in enumerate(((.03, "body"), (.30, "body"), (.465, "abd_a"), (.62, "abd_a"), (.765, "abd_b"))): g.add(f"plate_{i + 1}", pa, X(s) + k(0, 0, .15))
    # short stout legs
    leg(B, "leg_l1", [k(.20, .17, .62), k(.28, .30, .56), k(.42, .54, .70), k(.54, .66, .24), k(.64, .74, .035)], A(.085, .080, .060, .034) * K, thorns=.7, pillar=.35)
    leg(B, "leg_l2", [k(-.12, .17, .62), k(-.20, .30, .56), k(-.40, .55, .72), k(-.68, .67, .25), k(-.82, .75, .035)], A(.085, .084, .062, .034) * K, thorns=.7, pillar=.35)
    # two short heavy hooks under the plug
    sickle(B, k(.44, .13, .58), k(.54, .24, .50), k(.70, .34, .62), [k(-.05, 0, .03), k(.07, .03, .06), k(.20, .04, -.03), k(.27, .02, -.17), k(.25, -.03, -.32), k(.15, -.08, -.40)], .070 * K, .062 * K, .060 * K, .074 * K, teeth=4, tooth=1.3, hook=.09 * K)
    head(B, [k(.56, 0, .74), k(.72, 0, .72), k(.84, 0, .62), k(.90, 0, .48)], curve([0, .12, .3, .5, .7, .88, 1], A(.13, .17, .18, .17, .14, .10, .065) * K), curve([0, .12, .3, .5, .7, .88, 1], A(.10, .14, .135, .12, .10, .07, .05) * K),
         [(.135, .62, .022 * K), (.190, .51, .018 * K)], dict(len=.20 * K, r=.040 * K, gap=.060 * K, teeth=(.40, .60)), dict(len=.30 * K, r=.010 * K, u=.075, v=.80, dirs=[(.65, .40, .70), (.80, .50, .0), (.6, .30, -.65)]), crest=.06)
    plug(B)
    finish.gore(B); B.looks = DARK; B.finish = lambda atlas, size, root_: finish.write(B, atlas, size, root_, ACTS, 2.55, 1.25, {"load": "plate_3", "mouth": "head"}); return B

def plug(B):
    """The door: a thick round shield grown from the brow, domed out, facing forward, with a worn pale rim. It is the shape of a Warren's throat."""
    c = k(.84, 0, .74); n_ = unit(A(1, 0, .10)); fr = frame(n_); R = .44 * K; T = .09 * K
    def f(U, V):
        th = U * 2 * np.pi; o = V <= .5; a = np.where(o, V * 2, (1 - V) * 2)                         # a: 0 middle .. 1 rim; front face then back face
        r = R * np.sin(np.clip(a, 0, 1) * np.pi / 2) ** .8 * (1 + .035 * np.sin(th * 7 + 1.3) * a ** 4); dome = np.where(o, T * .55 + .30 * R * (1 - a ** 2) ** 1.2, -T * .45 - .06 * R * (1 - a ** 2))
        boss = .05 * K * np.exp(-((a - .38) / .07) ** 2) * o                                                # a ring of growth where the dome meets the flat
        P = c + n_ * (dome + boss)[..., None] + fr[1] * (r * np.cos(th))[..., None] + fr[2] * (r * np.sin(th))[..., None]
        return P, dict(t=a, u=U, a=a, ab=np.full_like(a, .4), under=np.where(o, 0., 1.), rim=(1 - a) * R * 1.1, fu=th * R * np.maximum(a, .05), fv=a * R)
    B.add("plug", Surf(f), "plate", "head", [((0, .06, .14, .24, .34, .40, .46, .49, .50, .51, .60, .80, 1), 26), ((0, .2, .4, .48, .5, .52, .8, 1), 14), ((0, .35, .5, .65, 1), 8)], part="head", dens=1.2, band=1.6)
    s0 = None
    for i in range(10):                                              # studs round the face, where it grinds against the throat's walls
        a = i / 10 * 2 * np.pi + .3; p = c + n_ * (T * .55 + .05 * K) + (fr[1] * np.cos(a) + fr[2] * np.sin(a)) * R * .78; nm = f"stud{i}"
        B.add(nm, thorn(p, unit(n_ * .8 + (fr[1] * np.cos(a) + fr[2] * np.sin(a)) * .6), .07 * K, .035 * K), "bone", "head", [T0, None, None], part="head", share=s0, pale=.4); s0 = s0 or nm

DARK = {kk: ([v * .45 for v in a], b + .05, c, [v * .55 for v in d]) for kk, (a, b, c, d) in finish.LOOKS.items()}        # darker than any other bug, in every feed
ACTS = {"Idle": dict(clip="idle"), "Walk": dict(clip="walk", speed=1.8), "Run": dict(clip="run", speed=4.2), "Strike": dict(clip="strike", others=["strike_b"]), "Flinch": dict(clip="flinch"),
        "Emerge": dict(clip="emerge"), "Work": dict(clip="work"), "Dead": dict(clip="die", hold=True, others=["die_b"]), "Charge": dict(clip="charge", speed=5.0), "Brace": dict(clip="brace", hold=True), "Skid": dict(clip="skid"), "Stumble": dict(clip="stumble", hold=True)}   # v0.3.1 (v031-melee): charge, brace, skid, stumble (melee.py)
HOW = dict(ts=1.2, walk=(1.8, .80, .62, .11), run=(4.2, .50, .42, .14), bob=.028, kind="claw", roll=1.1)
def clips(an, only):
    heavy.clips(an, only, HOW)
    import melee; melee.big(an, only, HOW)   # v0.3.1 (v031-melee): charge, brace, skid, stumble (melee.py)
    import kills; kills.clips(an, only)   # v0.1.2 (kills W3): its kill moves (kills.py)
