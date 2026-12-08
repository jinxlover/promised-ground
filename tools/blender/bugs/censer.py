"""Censer: sprays hardening acid. Bombardier beetle and stink bug: low squat front, a swollen belly, and a bony spout that rises from the tail and bends forward over the back."""
from anatomy import *
import finish, heavy

def spout(B, pts, r, joint):
    """The trade's tool: a ribbed horn pipe along a curve, flared and hollow at the mouth, crusted pale where the acid has dried."""
    pts = [A(*p) for p in pts]; base = loft(pts, even([1, 1]), even([1, 1]), up=(.3, 1, 0), caps=(0, 0)); C = base.at; L = base.length; out = curve([0, .06, .18, .40, .62, .80, .90, .96, 1], A(2.1, 1.85, 1.25, 1.0, .86, .80, .98, 1.22, 1.16) * r); e_ = 1e-3; rn = np.random.default_rng(3); jg = ndi.gaussian_filter1d(rn.uniform(-1, 1, 24), .6, mode="wrap")
    def f(U, V):
        o = V <= .74; v = np.where(o, V / .74, 1 - (V - .74) / .26 * .40); th = U * TAU_; T = unit(C(np.minimum(v + e_, 1)) - C(np.maximum(v - e_, 0))); S = np.broadcast_to(A(0, 1, 0), T.shape); N = np.cross(S, T); e = out(v); seg = (v * 11) % 1
        e = np.where(o, e * (1 + .13 * ss(.0, .5, seg) * ss(1., .86, seg) * ss(1., .9, v) + .07 * np.sin(th * 5) * ss(.9, .2, v)), e * (.78 - .20 * ss(1, .7, v))); top = .035 * np.interp(U, np.linspace(0, 1, 24, endpoint=False), jg, period=1) * ss(.8, 1, v)
        P = C(np.clip(v, 0, 1)) + S * (np.cos(th) * e)[..., None] + N * (np.sin(th) * e)[..., None] + T * (top * L * .35)[..., None]; inner = ss(.74, .80, V); return P, dict(t=v, u=U, fu=th * r, fv=v * L, pale=np.clip(ss(.62, .98, v) * .9 * (1 - inner) + .04, 0, 1), suture=inner * .9, red=.18 + .5 * inner, ground=False)
    B.add("spout", Surf(f), "horn", joint, [((0, .03, .07, .13, .22, .32, .43, .54, .63, .69, .73, .75, .78, .86, 1), 12), ((0, .10, .30, .55, .73, .80, 1), 7), ((0, .35, .74), 5)], dens=1.2)
TAU_ = 2 * np.pi

def build():
    B = Bug("bug_censer", 1.4, ((1.15, 1.12), (1.30, 1.22), (1.15, 1.2))); g = B.rig; B.band = 1.6
    line = CubicSpline([0, .22, .42, .60, .80, 1], [A(.80, 0, .82), A(.46, 0, .98), A(.06, 0, 1.08), A(-.36, 0, 1.12), A(-.84, 0, 1.00), A(-1.26, 0, .74)], axis=0); X = lambda s: line(np.asarray(s))
    g.add("body", None, (.06, 0, .92)); g.add("abd_a", "body", (-.26, 0, .96)); g.add("abd_b", "abd_a", (-.66, 0, .94)); g.add("neck", "body", (.60, 0, .82)); g.add("head", "neck", (.76, 0, .78))
    def w(P):
        x = P[:, 0]; a = ss(-.02, -.42, x); b = ss(-.48, -.80, x); n = ss(.52, .72, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .25, .42, .58, .74, .88, 1], [.11, .21, .31, .345, .42, .46, .34, .06], [.10, .16, .23, .26, .30, .30, .22, .06], [.12, .21, .30, .36, .50, .56, .40, .06], w,
         slits=[(.46, .25, .046), (.54, .25, .054), (.62, .25, .056), (.70, .25, .054), (.78, .25, .046)], lods=((18, 15), (9, 9), (4, 5)), segs=10, sag=.22)
    k = dict(thick=.034, keel_w=.13, jag=.020)
    hood(B, "plate_1", "plate_1", "plate_1", X, .00, .290, [.25, .38, .455, .48], [.21, .32, .39, .42], keel=.13, flare=.065, dip=.038, chev=.11, lobe=.045, corner=.13, low=.58, phi=1.76, seed=53, ridges=.06, **k)
    hood(B, "plate_2", "plate_2", "plate_2", X, .250, .450, [.40, .45, .48, .495], [.34, .385, .41, .43], keel=.15, flare=.080, dip=.032, chev=.12, lobe=.046, corner=.12, low=.48, phi=1.62, seed=54, ridges=.06, **k)
    hood(B, "plate_3", "plate_3", "plate_3", X, .410, .600, [.42, .48, .515, .53], [.345, .39, .415, .43], keel=.16, flare=.085, dip=.030, chev=.12, lobe=.046, corner=.12, low=.36, phi=1.46, seed=55, ridges=.06, **k)
    hood(B, "plate_4", "plate_4", "plate_4", X, .560, .735, [.45, .50, .525, .53], [.345, .375, .39, .40], keel=.16, flare=.080, dip=.028, chev=.115, lobe=.042, corner=.11, low=.28, phi=1.34, seed=56, ridges=.06, **k)
    hood(B, "plate_5", "plate_5", "plate_5", X, .700, .850, [.44, .46, .465, .46], [.315, .33, .335, .335], keel=.16, flare=.070, dip=.024, chev=.10, lobe=.038, corner=.10, low=.26, phi=1.28, seed=57, ridges=.06, **k)
    hood(B, "tail_1", "abd_b", None, X, .875, .990, [.27, .29, .28], [.20, .215, .215], keel=.10, flare=.045, dip=.010, chev=.10, lobe=.026, corner=.08, low=.4, phi=1.55, seed=58, lods=[((0, .15, .35, .5, .59, .64, 1), 9), ((0, .4, .6, 1), 5), None], **k)
    for i, (s, pa) in enumerate(((.02, "body"), (.26, "body"), (.42, "abd_a"), (.57, "abd_a"), (.71, "abd_b"))): g.add(f"plate_{i + 1}", pa, X(s) + A(0, 0, .18))
    # the still: two pairs of bulging glands on the flanks of the belly, and the spout over the back
    s0 = None
    for i, (x, y, z, r) in enumerate(((-.50, .40, .80, .185), (-.82, .38, .74, .205), (-1.06, .22, .70, .15))):
        nm = f"gland_l{i}"; B.add(nm, finish.lump((x, y, z), (r * 1.05, r * .85, r), 31 + i), "flesh", "abd_a" if i == 0 else "abd_b", [(8, 10), (5, 6), (4, 4) if i == 1 else None], both=True, share=s0, dens=.9); s0 = s0 or nm
    spout(B, [(-1.02, 0, .98), (-1.34, 0, 1.22), (-1.34, 0, 1.62), (-.98, 0, 1.86), (-.52, 0, 1.90)], .092, "abd_b")
    for i, (a0, b0) in enumerate((((-.86, .30, .96), (-1.28, .07, 1.28)), ((-1.02, .24, .88), (-1.40, .05, 1.48)))):            # ducts from the glands up into it
        a, b = A(*a0), A(*b0); nm = f"duct_l{i}"; B.add(nm, loft([a, (a + b) / 2 + A(-.16, .10, .06), b], even(A(1.3, .9, .8, .9) * .040), even(A(1.3, .9, .8, .9) * .044), caps=(0, 0), keels=[(0, .2, .06)]), "joint", "abd_b", [((0, .2, .4, .6, .8, 1), 6), ((0, .5, 1), 4), None], both=True, share="duct_l0" if i else None)
    leg(B, "leg_l1", [(.24, .28, .76), (.33, .46, .70), (.52, .80, 1.06), (.70, 1.00, .30), (.84, 1.11, .046)], (.105, .100, .068, .038), thorns=.9)
    leg(B, "leg_l2", [(-.26, .28, .76), (-.36, .46, .70), (-.66, .84, 1.08), (-1.04, 1.03, .31), (-1.22, 1.13, .046)], (.105, .106, .071, .038), thorns=.9)
    sickle(B, (.50, .22, .74), (.64, .40, .64), (.90, .56, .88), [(-.055, 0, .030), (.08, .03, .06), (.22, .035, -.03), (.28, .01, -.24), (.25, -.04, -.46), (.15, -.08, -.64)], .078, .066, .050, .066, teeth=5, tooth=1.5)
    head(B, [(.70, 0, .84), (.92, 0, .80), (1.07, 0, .66), (1.14, 0, .48)], curve([0, .12, .3, .5, .7, .88, 1], A(.165, .225, .236, .222, .182, .130, .086)), curve([0, .12, .3, .5, .7, .88, 1], A(.130, .176, .172, .152, .124, .090, .064)),
         [(.135, .60, .031), (.190, .50, .025), (.200, .67, .022)], dict(len=.30, r=.054, gap=.085), dict(len=.62, r=.012, u=.075, v=.78, dirs=[(.65, .45, .65), (.80, .50, -.1), (.6, .30, -.75)]))
    fl = B.by("flesh").surf; h0 = hairs(B, fl, "abd_b", None, [(.5 + x, v, s) for x, v, s in ((.30, .92, 1), (-.30, .93, .9), (.24, .96, 1.2), (-.24, .96, 1.1))], .17, .006, name="ha", lean=.6)
    hairs(B, B.by("head").surf, "head", "head", [(.5 + x, v, s) for x, v, s in ((.33, .75, 1), (-.33, .75, 1), (.36, .6, .8), (-.36, .6, .9))], .11, .0048, name="hh", share=h0, lean=.35)
    finish.gore(B); B.finish = lambda atlas, size, root_: finish.write(B, atlas, size, root_, ACTS, 1.9, 1.0, {"load": "plate_3", "mouth": "abd_b"}); return B

ACTS = {"Climb": dict(clip="climb"), "Idle": dict(clip="idle"), "Walk": dict(clip="walk", speed=1.5), "Run": dict(clip="run", speed=3.3), "Strike": dict(clip="strike", others=["strike_b"]), "Fire": dict(clip="spray"), "Flinch": dict(clip="flinch"), "Emerge": dict(clip="emerge"), "Work": dict(clip="work"), "Dead": dict(clip="die", hold=True, others=["die_b"])}
HOW = dict(ts=1.15, walk=(1.5, .867, .64, .10), run=(3.3, .60, .44, .13), bob=.026, kind="claw", roll=1.25)
def clips(an, only):
    if not only or "climb" in only: import climb; climb.clip(an)   # v0.1.2 (rooms W4): up a wall to a window (climb.py)
    heavy.clips(an, (only or {"idle", "walk", "run", "strike", "strike_b", "flinch", "emerge", "work", "die", "die_b"}) - {"spray"} or {"none"}, HOW)
    if not only or "spray" in only:                                # braces low, the belly swells back, then the whole tail whips forward and shudders as it empties
        from anim import Pose, feelers, jaws, mouth, plates, key, A, ss
        T = 45 / 30
        def f(t, u):
            P = Pose(an); S = an.S; back = key(u, (0, 0), (.22, 1), (.30, 1.05), (.38, -.85), (.70, -.75), (1, 0)); go = ss(.34, .40, u) * ss(.88, .66, u); sh = go * np.sin(t * 70); P.pos = P.pos + A(-.05 * back, 0, -.07 * ss(0, .2, u) * ss(1, .75, u)) * S; P.rot = A(.02 * sh, .05 - .05 * back - .05, 0)
            P.add("abd_a", (0, -.16 * back, .02 * sh)); P.add("abd_b", (0, -.26 * back + .03 * sh, .02 * sh)); P.add("neck", (0, .10 * back, 0)); P.add("head", (0, .10 * back, 0)); plates(P, lambda i: max(back, 0) + .6 * sh, .12); jaws(P, .1 + .3 * go); feelers(P, t, T, .6); mouth(P, t, T); P.both("feel_l_a", (0, -.5 * go, 0)); return P
        an.clip("spray", 46, f, False)
    import kills; kills.clips(an, only)   # v0.1.2 (kills W3): its kill moves (kills.py)
