"""Taper (Flame bug): pours burning resin over a parapet. Honeypot ant and spitting spider: a heavy belly swollen with resin, carried high behind
short sturdy legs, amber-red skin showing where the plates are pushed apart; a short thick throat pipe under the head, its lip charred black; the
front plates soot-dark (GAME_BIBLE 8.17)."""
import json, os
from anatomy import *
import finish, heavy

S_ = 1.45
def k(*v): return A(*v) * S_

def build():
    B = Bug("bug_taper", S_, ((1.15, 1.12), (1.30, 1.22), (1.15, 1.2))); g = B.rig; B.band = 1.6
    line = CubicSpline([0, .22, .42, .60, .80, 1], [k(.52, 0, .54), k(.30, 0, .64), k(.02, 0, .74), k(-.28, 0, .84), k(-.62, 0, .86), k(-.92, 0, .66)], axis=0); X = lambda s: line(np.asarray(s))
    g.add("body", None, k(.04, 0, .62)); g.add("abd_a", "body", k(-.18, 0, .70)); g.add("abd_b", "abd_a", k(-.50, 0, .78)); g.add("neck", "body", k(.38, 0, .58)); g.add("head", "neck", k(.48, 0, .55))
    def w(P):
        x = P[:, 0] / S_; a = ss(-.02, -.30, x); b = ss(-.36, -.62, x); n = ss(.34, .48, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    # a narrow front, then the belly: round, high and heavy, the skin stretched shiny between the plates
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .25, .40, .55, .70, .85, 1], A(.08, .14, .19, .30, .38, .40, .30, .05) * S_, A(.07, .11, .15, .27, .36, .37, .27, .05) * S_, A(.08, .13, .18, .30, .40, .40, .28, .05) * S_, w,
         slits=[(.50, .25, .040 * S_), (.60, .25, .046 * S_), (.70, .25, .046 * S_), (.80, .25, .040 * S_)], lods=((18, 15), (9, 9), (4, 5)), segs=7, sag=.10)
    B.by("flesh").attr["ember"] = .9
    kk = dict(thick=.030 * S_, keel_w=.14, jag=.018 * S_)
    hood(B, "plate_1", "plate_1", "plate_1", X, .00, .270, A(.15, .22, .25, .26) * S_, A(.12, .18, .21, .22) * S_, keel=.12, flare=.05, dip=.03, chev=.09, lobe=.035, corner=.10, low=.62, phi=1.76, seed=81, ridges=.06, attr=dict(soot=.85), **kk)
    hood(B, "plate_2", "plate_2", "plate_2", X, .230, .400, A(.22, .25, .27, .28) * S_, A(.18, .21, .23, .24) * S_, keel=.13, flare=.06, dip=.03, chev=.10, lobe=.040, corner=.10, low=.50, phi=1.64, seed=82, ridges=.06, attr=dict(soot=.55), **kk)
    # on the belly the plates are islands, pushed apart by what is inside
    hood(B, "plate_3", "plate_3", "plate_3", X, .420, .555, A(.34, .38, .40, .40) * S_, A(.36, .39, .41, .42) * S_, keel=.10, flare=.05, dip=.02, chev=.08, lobe=.030, corner=.08, low=.20, phi=1.00, seed=83, ridges=.05, **kk)
    hood(B, "plate_4", "plate_4", "plate_4", X, .595, .725, A(.40, .42, .42, .41) * S_, A(.40, .42, .42, .42) * S_, keel=.10, flare=.05, dip=.02, chev=.08, lobe=.030, corner=.08, low=.20, phi=.95, seed=84, ridges=.05, **kk)
    hood(B, "plate_5", "plate_5", "plate_5", X, .765, .895, A(.37, .36, .33, .29) * S_, A(.37, .35, .32, .28) * S_, keel=.10, flare=.04, dip=.02, chev=.08, lobe=.028, corner=.07, low=.22, phi=1.00, seed=85, ridges=.05, **kk)
    for i, (s, pa) in enumerate(((.02, "body"), (.24, "body"), (.45, "abd_a"), (.62, "abd_b"), (.78, "abd_b"))): g.add(f"plate_{i + 1}", pa, X(s) + k(0, 0, .14))
    leg(B, "leg_l1", [k(.18, .15, .48), k(.25, .27, .43), k(.38, .46, .62), k(.50, .60, .20), k(.60, .68, .032)], A(.075, .072, .052, .030) * S_, thorns=.7, pillar=.3)
    leg(B, "leg_l2", [k(-.12, .17, .50), k(-.20, .30, .46), k(-.38, .52, .66), k(-.62, .64, .21), k(-.74, .71, .032)], A(.080, .078, .055, .030) * S_, thorns=.7, pillar=.3)
    sickle(B, k(.36, .12, .46), k(.44, .22, .40), k(.56, .30, .50), [k(-.04, 0, .02), k(.05, .02, .04), k(.14, .03, -.02), k(.18, .01, -.13), k(.16, -.02, -.24), k(.10, -.05, -.30)], .052 * S_, .046 * S_, .038 * S_, .046 * S_, teeth=4, tooth=1.3)
    head(B, [k(.46, 0, .60), k(.60, 0, .58), k(.70, 0, .48), k(.74, 0, .36)], curve([0, .12, .3, .5, .7, .88, 1], A(.12, .16, .17, .16, .13, .095, .06) * S_), curve([0, .12, .3, .5, .7, .88, 1], A(.095, .125, .12, .11, .09, .066, .045) * S_),
         [(.135, .60, .020 * S_), (.190, .50, .016 * S_), (.200, .67, .014 * S_)], dict(len=.16 * S_, r=.030 * S_, gap=.050 * S_, teeth=(.45, .62)), dict(len=.44 * S_, r=.008 * S_, u=.075, v=.78, dirs=[(.65, .45, .65), (.80, .50, -.1), (.6, .30, -.75)]))
    for c in B.c:
        if c.name == "head": c.attr["soot"] = .6
    B.tip = pipe(B)
    fl = B.by("flesh").surf; h0 = hairs(B, fl, "abd_b", None, [(.5 + x, v, s) for x, v, s in ((.30, .92, 1), (-.30, .93, .9), (.24, .96, 1.2), (-.24, .96, 1.1))], .12 * S_, .0045 * S_, name="ha", lean=.6)
    finish.gore(B); B.glow = [.55, .16, .03]                     # the heat inside shows through the soft places (crowd.frag), more when it pours
    def done(atlas, size, root_):
        finish.write(B, atlas, size, root_, ACTS, 1.7, 1.0, {"load": "plate_3", "mouth": "head"})
        p = os.path.join(root_, "assets", "models", B.name + ".body.json"); js = json.load(open(p)); h = B.rig.at("head"); d = B.tip - h; js["mouth"] = [round(float(d[0]), 4), round(float(d[2]), 4), round(float(-d[1]), 4)]   # the pipe's lip, in the head's frame
        open(p, "w", newline="\n").write(json.dumps(js, indent=1))
    B.finish = done; return B

def pipe(B):
    """The throat pipe: a short thick ribbed tube from under the jaw, forward and down, its lip flared and charred black, wet dark red inside."""
    pts = [k(.60, 0, .44), k(.70, 0, .38), k(.80, 0, .31), k(.86, 0, .27)]; base = loft(pts, even([1, 1]), even([1, 1]), up=(0, 1, 0), caps=(0, 0)); C = base.at; L = base.length; r = .050 * S_
    out = curve([0, .10, .30, .55, .80, .92, 1], A(1.55, 1.30, 1.05, .95, 1.0, 1.30, 1.22) * r); e_ = 1e-3
    def f(U, V):
        o = V <= .76; v = np.where(o, V / .76, 1 - (V - .76) / .24 * .45); th = U * 2 * np.pi; T = unit(C(np.minimum(v + e_, 1)) - C(np.maximum(v - e_, 0))); Sd = np.broadcast_to(A(0, 1, 0), T.shape); N = np.cross(Sd, T)
        e = out(v) * np.where(o, 1 + .10 * ss(.0, .5, (v * 6) % 1) * ss(1., .8, v), .76 - .2 * ss(1, .7, v)); P = C(np.clip(v, 0, 1)) + Sd * (np.cos(th) * e)[..., None] + N * (np.sin(th) * e)[..., None]; inner = ss(.76, .82, V)
        return P, dict(t=v, u=U, fu=th * r, fv=v * L, pale=.04 + 0 * v, suture=inner * .9, red=.15 + .5 * inner, soot=1.0, ground=False)
    B.add("pipe", Surf(f), "horn", "head", [((0, .05, .12, .25, .40, .55, .68, .74, .76, .80, .88, 1), 12), ((0, .15, .45, .74, .80, 1), 7), ((0, .4, .76), 5)], part="head", dens=1.3)
    return pts[-1]

ACTS = {"Climb": dict(clip="climb"), "Idle": dict(clip="idle"), "Walk": dict(clip="walk", speed=1.6), "Run": dict(clip="run", speed=3.4), "Strike": dict(clip="strike", others=["strike_b"]), "Fire": dict(clip="spray"), "Flinch": dict(clip="flinch"),
        "Emerge": dict(clip="emerge"), "Work": dict(clip="work"), "Dead": dict(clip="die", hold=True, others=["die_b"])}
HOW = dict(ts=1.2, walk=(1.6, .867, .64, .10), run=(3.4, .60, .44, .12), bob=.030, kind="claw", roll=1.2)
def clips(an, only):
    if not only or "climb" in only: import climb; climb.clip(an)   # v0.1.2 (rooms W4): up a wall to a window (climb.py)
    heavy.clips(an, (only or {"idle", "walk", "run", "strike", "strike_b", "flinch", "emerge", "work", "die", "die_b"}) - {"spray"} or {"none"}, HOW)
    if not only or "spray" in only:                                # rears back, the belly squeezes, then the head drives forward and down and it pumps the gout out in surges
        from anim import Pose, feelers, jaws, mouth, plates, key, A, ss
        T = 54 / 30
        def f(t, u):
            P = Pose(an); S = an.S; back = key(u, (0, 0), (.18, 1), (.26, 1.05), (.34, -.80), (.80, -.70), (1, 0)); go = ss(.30, .36, u) * ss(.92, .74, u); pump = go * (.5 + .5 * np.sin(t * 22)); sh = go * np.sin(t * 64)
            P.pos = P.pos + A(-.05 * back + .02 * pump, 0, -.05 * ss(0, .2, u) * ss(1, .8, u)) * S; P.rot = A(.015 * sh, .06 - .07 * back, 0)
            P.add("abd_a", (0, .10 * back - .05 * pump, .02 * sh)); P.add("abd_b", (0, .16 * back - .08 * pump, .02 * sh)); P.add("neck", (0, .16 * back + .10 * go, 0)); P.add("head", (0, .14 * back + .14 * go + .04 * pump, .02 * sh))
            plates(P, lambda i: -max(back, 0) * .6 + .5 * pump + .2 * sh, .10); jaws(P, .5 * go + .1 * pump); feelers(P, t, T, .6); mouth(P, t, T); P.both("feel_l_a", (0, -.6 * go, 0)); return P
        an.clip("spray", 55, f, False)
    import kills; kills.clips(an, only)   # v0.1.2 (kills W3): its kill moves (kills.py)
