"""Mourner (our men call it the Bomber bug): brings the dead home from where nobody can walk; in war it drops one stone on whatever has been shooting (GAME_BIBLE 8.43).
A body like a large dog under two long, narrow, straight wings about 6 m across. Each wing is one jointed shell spar along its front edge, three pale-rimmed segments like a long
leg, with thick dark hide stretched behind it to a straight back edge and a point: one spar, no fingers, no scallops, no feathers, no tail. Under the belly the four walking legs
curve in and meet like the ribs of a basket (the cradle) when it flies; the two working limbs are short hooks over it. The family's low wedge head with six small dark eyes,
five smooth back plates lying flat, breathing slits along the flank. Built at its own size (metres) with the wings spread: the bind pose is the fly pose (the ragdoll fits it).

    python build.py mourner [--draft]        the model, its gore and its body file
    python anim.py mourner [clip ...]        its clips (clips() below)
"""
import json, os
from anatomy import *
import finish

SPAN = 2.95                                                       # m from the middle to a wing tip: 5.9 m across
SHOULDER, WRIST, MID, TIP = A(.14, .16, .86), A(.12, 1.10, .94), A(.04, 2.05, .98), A(-.08, SPAN, .99)   # the spar's joints, left wing (+Y)
TE_ROOT, TE_TIP = A(-.42, .20, .80), TIP                          # the straight back edge, from the root (a 0.56 m chord) to the point                          # the straight back edge, from the root to the point
WINGS = ["wing_l", "wing_r"]
CRADLE = A(.00, 0, .40)                                           # where the stone rides between the curled legs (world, built pose)

def build():
    B = Bug("bug_mourner", 1.25, ((1, .80), (1, .86), (1, 1))); g = B.rig; B.band = 1.7; B.extra = list(WINGS); B.known = list(WINGS)
    line = CubicSpline([0, .22, .42, .60, .80, 1], [A(.56, 0, .66), A(.32, 0, .72), A(.04, 0, .74), A(-.24, 0, .72), A(-.48, 0, .67), A(-.70, 0, .58)], axis=0); X = lambda s: line(np.asarray(s)); B.line = X
    g.add("body", None, (.04, 0, .70)); g.add("abd_a", "body", (-.22, 0, .72)); g.add("abd_b", "abd_a", (-.50, 0, .67)); g.add("neck", "body", (.40, 0, .68)); g.add("head", "neck", (.52, 0, .65))
    def w(P):
        x = P[:, 0]; a = ss(-.02, -.30, x); b = ss(-.38, -.60, x); n = ss(.36, .50, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    # a deep chest for the wings' muscle, a lean belly over the cradle
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .25, .42, .58, .74, .88, 1], [.09, .17, .23, .23, .21, .17, .12, .03], [.07, .12, .16, .16, .14, .11, .08, .03], [.08, .14, .17, .16, .13, .11, .08, .03], w,
         slits=[(.50, .25, .026), (.58, .25, .030), (.66, .25, .030), (.74, .25, .026)], sag=.06)
    # the family's five back plates, smooth and lying flat (nothing to catch the air)
    k = dict(thick=.018, keel_w=.14)
    hood(B, "plate_1", "plate_1", "plate_1", X, .02, .300, [.18, .25, .28, .29], [.10, .14, .17, .18], keel=.03, flare=.02, dip=.010, chev=.040, lobe=.020, corner=.055, low=.50, phi=1.65, seed=101, ridges=.015, **k)
    hood(B, "plate_2", "plate_2", "plate_2", X, .255, .460, [.28, .29, .29, .28], [.17, .18, .18, .18], keel=.03, flare=.02, dip=.010, chev=.040, lobe=.020, corner=.055, low=.46, phi=1.62, seed=102, ridges=.015, **k)
    hood(B, "plate_3", "plate_3", "plate_3", X, .425, .610, [.27, .27, .26, .25], [.17, .18, .18, .17], keel=.03, flare=.02, dip=.010, chev=.040, lobe=.020, corner=.050, low=.42, phi=1.58, seed=103, ridges=.015, **k)
    hood(B, "plate_4", "plate_4", "plate_4", X, .575, .760, [.24, .23, .22, .20], [.15, .16, .15, .14], keel=.03, flare=.02, dip=.010, chev=.040, lobe=.018, corner=.048, low=.40, phi=1.56, seed=104, ridges=.015, **k)
    hood(B, "plate_5", "plate_5", "plate_5", X, .725, .900, [.19, .17, .15, .12], [.13, .12, .11, .09], keel=.03, flare=.02, dip=.010, chev=.040, lobe=.016, corner=.045, low=.40, phi=1.56, seed=105, ridges=.015, **k)
    hood(B, "tail_1", "abd_b", None, X, .880, .990, [.11, .11, .09], [.06, .06, .05], keel=.04, flare=.01, dip=.005, chev=.04, lobe=.010, corner=.035, low=.5, phi=1.6, seed=106, lods=[((0, .15, .35, .5, .59, .64, 1), 9), ((0, .4, .6, 1), 5), None], **k)
    for i, (s, pa) in enumerate(((.02, "body"), (.255, "body"), (.43, "abd_a"), (.58, "abd_a"), (.73, "abd_b"))): g.add(f"plate_{i + 1}", pa, X(s) + A(0, 0, .14))
    # four walking legs, long and bowed: on the ground they stand it up; in the air they curl in under the belly and meet (the cradle)
    leg(B, "leg_l1", [(.22, .13, .60), (.28, .23, .58), (.40, .44, .82), (.50, .47, .24), (.57, .41, .033)], (.048, .044, .031, .019), thorns=.22, tn=(2, 3))
    leg(B, "leg_l2", [(-.22, .13, .60), (-.28, .23, .59), (-.44, .46, .84), (-.60, .47, .24), (-.68, .41, .033)], (.048, .046, .032, .019), thorns=.22, tn=(2, 3))
    hooks(B)
    hd = head(B, [(.50, 0, .69), (.62, 0, .67), (.71, 0, .61), (.76, 0, .53)], curve([0, .12, .3, .5, .7, .88, 1], A(.100, .130, .138, .130, .108, .078, .050)), curve([0, .12, .3, .5, .7, .88, 1], A(.066, .084, .082, .074, .062, .046, .032)),
              [(.135, .60, .017), (.190, .50, .014), (.200, .67, .012)], dict(len=.10, r=.022, gap=.040, teeth=(.45, .62)), dict(len=.40, r=.0072, u=.075, v=.78, dirs=[(.65, .45, .55), (.80, .55, -.1), (.6, .30, -.7)]), cowl=.09, crest=.04)
    fl = B.by("flesh").surf; h0 = hairs(B, fl, "abd_b", None, [(.5 + x, v, s) for x, v, s in ((.30, .93, 1), (-.30, .94, .9), (.22, .97, 1.1), (-.22, .97, 1.0))], .08, .0036, name="ha", lean=.6)
    hairs(B, hd, "head", "head", [(.5 + x, v, s) for x, v, s in ((.33, .75, 1), (-.33, .75, 1), (.36, .6, .8), (-.36, .6, .9))], .055, .0028, name="hh", share=h0, lean=.35)
    wing(B)
    finish.gore(B); wing_gore(B)
    def done(atlas, size, root_):
        finish.write(B, atlas, size, root_, ACTS, .8, 1.5, {"load": "body", "mouth": "head", "cradle": "body"})
        p = os.path.join(root_, "assets", "models", B.name + ".body.json"); js = json.load(open(p)); d = CRADLE - B.rig.at("body"); js["cradle"] = [round(float(d[0]), 4), round(float(d[2]), 4), round(float(-d[1]), 4)]   # the stone, in the body's frame (game axes)
        open(p, "w", newline="\n").write(json.dumps(js, indent=1))
    B.finish = done; return B

def hooks(B):
    """The working limbs: short, two joints, each ending in one smooth hook curled back over the cradle (it steadies a stone or a man's shoulders; it never fights)."""
    n = "arm_l"; s0, s1, s2 = A(.34, .11, .56), A(.41, .18, .49), A(.47, .18, .37); upr, f, up = upper(B, n, s0, s1, s2, .030, .026)
    pts = [s2 + A(.0, 0, .02), s2 + A(.04, -.01, -.08), s2 + A(.00, -.04, -.17), s2 + A(-.08, -.06, -.19), s2 + A(-.13, -.06, -.15)]; kn = [0, .2, .5, .8, 1]
    raw = loft(pts, curve(kn, A(.024, .022, .018, .012, .003)), curve(kn, A(.026, .025, .021, .014, .003)), up=(0, 1, 0), caps=(.06, .02), power=1.7)
    def pale(U, V): P, a = raw.f(U, V); a["pale"] = np.clip(ss(.45, 1, V) * .85, 0, 1); return P, a
    B.add(n + "_hook", Surf(pale), "bone", n + "_c", [((0, .08, .25, .45, .65, .82, .95, 1), 7), ((.02, .4, .8, .98), 5), ((.04, .96), 4)], both=True, part=n, dens=1.2)

def spar_pts():
    """The leading edge: shoulder, wrist, the mid joint, the point (left wing)."""
    return [SHOULDER, WRIST, MID, TIP]

def le_at(y):
    """The spar's place at a distance y out along the span (piecewise straight between its joints, as the segments are)."""
    p = spar_pts(); ys = [q[1] for q in p]; return A(np.interp(y, ys, [q[0] for q in p]), y, np.interp(y, ys, [q[2] for q in p]))

def wing(B):
    """One spar of three pale-rimmed segments (like a long leg), and the thick dark hide behind it to a straight back edge and a point. Weighted to its own three joints only
    (a part is whole joints: docs/BODIES.md), so the whole wing comes off as one piece."""
    g = B.rig; g.add_lr("wing_l_a", "body", SHOULDER); g.add_lr("wing_l_b", "wing_l_a", WRIST); g.add_lr("wing_l_c", "wing_l_b", MID); k = dict(both=True, part="wing_l")
    segs = (("wing_l_a", SHOULDER, WRIST, .050, .056), ("wing_l_b", WRIST, MID, .040, .044), ("wing_l_c", MID, TIP, .030, .032)); s0 = None
    for i, (j, p, q, rs, ru) in enumerate(segs):
        d = unit(q - p); L = np.linalg.norm(q - p); last = i == 2; kn = [0, .06, .2, .5, .8, .94, 1]
        side = A(1.30, 1.18, .92, .84, .90, 1.16, 1.25) if not last else A(1.30, 1.15, .90, .70, .45, .20, .06); pts = [p - d * rs * .4, p + d * L * .5 + A(0, 0, .012), q + d * (0 if last else rs * .3)]
        raw = loft(pts, curve(kn, side * rs), curve(kn, side * ru), up=(-.15, 0, 1), caps=(.04, .015 if last else .04), power=1.75, keels=[(0, .18, .05), (.25, .12, .05)])
        def pale(U, V, raw=raw, last=last): P, a = raw.f(U, V); a["pale"] = np.clip(ss(.80, .97, V) * (0 if last else .9) + ss(.12, .02, V) * .7 + (ss(.55, 1, V) * .6 if last else 0), 0, 1); return P, a   # pale rims at each knuckle
        nm = f"spar_l{i}"; B.add(nm, Surf(pale), "bone", j, [((0, .03, .08, .2, .35, .5, .65, .8, .92, .97, 1), 9), ((0, .1, .5, .9, 1), 6), ((0, .5, 1), 4)], dens=1.1, **k)
    for nm, pt, r, pa, ch, ax in (("wing_l_j1", WRIST, .052, "wing_l_a", "wing_l_b", unit(WRIST - SHOULDER)), ("wing_l_j2", MID, .042, "wing_l_b", "wing_l_c", unit(MID - WRIST))):
        B.add(nm, ball(pt, (r * 1.2, r, r * .9), frame(ax)), "joint", half(pa, ch), [(5, 7), None, None], share="wing_l_j1" if nm != "wing_l_j1" else None, **k)
    # the hide: a thick leathery skin from the spar back to a straight back edge, rounded at both edges, a little cambered; fine ribs run along it (the paint's grain)
    ys = A(.20, .45, .80, 1.10, 1.45, 1.80, 2.05, 2.40, 2.70, SPAN - .03); kn = (ys - ys[0]) / (ys[-1] - ys[0])
    le = np.stack([le_at(y) for y in ys]) - A(.018, 0, .004); te = np.stack([TE_ROOT + (TE_TIP - TE_ROOT) * ((y - TE_ROOT[1]) / (TE_TIP[1] - TE_ROOT[1])) for y in ys]) - A(0, 0, .03) * (1 - kn)[:, None]
    mid = (le + te) / 2; half_ = np.maximum(np.abs(le[:, 0] - te[:, 0]) / 2, .012); thick = A(.034, .030, .026, .022, .019, .016, .014, .011, .008, .004)
    raw = loft(list(mid), curve(kn, half_), curve(kn, thick), up=(0, 0, 1), caps=(.02, .03), power=1.55, shape=lambda U, V: 1 + .10 * np.exp(-((V - .5) / .5) ** 2) * np.cos((U - .5) * 2 * np.pi).clip(0, 1))
    def hide(U, V): P, a = raw.f(U, V); a["red"] = .06 + .10 * ss(.15, .0, V); return P, a        # dark leather, a little redder by the root
    def wt(P):
        y = np.abs(P[:, 1]); b = ss(.80, 1.40, y); c = ss(1.75, 2.35, y); return {"wing_l_a": 1 - b, "wing_l_b": b * (1 - c), "wing_l_c": b * c}
    B.add("hide_l", Surf(hide), "horn", wt, [((0, .04, .10, .18, .26, .34, .42, .50, .58, .66, .74, .82, .90, .96, 1), 15), ((0, .12, .30, .50, .70, .88, 1), 7), ((0, .45, 1), 5)], dens=.9, **k)
    # raw flesh at the root under the hide, hidden until the wing goes
    root(B, "wing_l_root", SHOULDER + A(-.02, -.07, -.07), SHOULDER + A(-.02, .05, -.04), .05, "body", True); B.tear["wing_l"] = .07

def wing_gore(B):
    """The wing's torn end (a ragged lump of flesh at the root, strings of it) for the gore file: the whole wing with its torn root comes off as one piece."""
    isl = next(c.name for c in B.c if c.kind == "gore" and not c.share); k = dict(body=False, gore=True, share=isl)
    for part, sgn in (("wing_l", 1), ("wing_r", -1)):
        p = SHOULDER * A(1, sgn, 1); d = unit(A(0, sgn, .1)); r = B.tear["wing_l"]; fr = frame(d); B.add(f"{part}_torn", finish.lump(p - d * r * .3, (r * .75, r * 1.1, r * .9), 17 + sgn, fr), "gore", "body", [(7, 9)], part=part, **k)
        rn = np.random.default_rng(31 + sgn)
        for i in range(3):
            a = 2 * np.pi * (i + rn.random() * .6) / 3; o = fr[1] * np.cos(a) + fr[2] * np.sin(a); L = r * rn.uniform(1.4, 2.8); s = p + o * r * .5
            B.add(f"{part}_string{i}", loft([s + d * r * .2, s - d * L * .5 + o * r * .15, s - d * L * .9 - A(0, 0, L * .35)], even(A(.34, .20, .16, .05) * r), even(A(.30, .16, .20, .05) * r), up=o, caps=(.05, .05)), "gore", "body", [((0, .3, .65, 1), 5)], part=part, **k)

# ---------------------------------------------------------------- movement
ACTS = {"Idle": dict(clip="idle"), "Walk": dict(clip="walk", speed=.9), "Run": dict(clip="run", speed=4.0), "Fly": dict(clip="fly"), "Carry": dict(clip="carry"), "Land": dict(clip="land", hold=True),
        "Throw": dict(clip="drop", hold=True), "Fall": dict(clip="fall"), "Lift": dict(clip="lift", hold=True), "Flinch": dict(clip="flinch"), "Emerge": dict(clip="walk"), "Dead": dict(clip="die", hold=True, others=["die_b"])}

# Wing poses, as each segment's span (out along the spar) and chord (from the spar back to the hide's edge) in the world; turned into the joints' turns (rotation vectors,
# +X forward, +Y left, +Z up) by turns(). The right wing mirrors the left (Pose.both).
def frame_of(span, chord):
    """The turn that takes the rest wing (span +Y, chord -X) to this span and chord (chord made square to span)."""
    s = unit(A(*span)); c = A(*chord); c = unit(c - s * np.dot(c, s)); x = -c; return np.stack([x, s, np.cross(x, s)], 1)

def turns(frames, parent=np.eye(3)):
    from scipy.spatial.transform import Rotation
    out = []; up = parent
    for span, chord in frames: W = frame_of(span, chord); out.append(Rotation.from_matrix(up.T @ W).as_rotvec()); up = W
    return tuple(out)

# Folded (perched, walking): a Z along the flank, the hide standing up and in from each spar to meet over the spine like a hood (the inner segment back, the middle forward,
# the outer back again, the three layers a little apart). It walks into a burrow like this.
FOLD = turns((((-1, .12, -.05), (0, -.50, .87)), ((1, .06, -.06), (0, -.42, .91)), ((-1, .05, -.04), (0, -.34, .94))))
# Half open: the take-off run and the landing (out and back, the outer half bent down).
HALF = turns((((.05, 1, .15), (-1, 0, .05)), ((-.35, 1, -.05), (-1, -.3, 0)), ((-.6, 1, -.35), (-1, -.5, -.2))))
# Open on the ground (dead): straight out and down, the points on the earth.
LAID = turns((((.0, 1, -.22), (-1, 0, -.05)), ((-.05, 1, -.28), (-1, 0, -.05)), ((-.1, 1, -.25), (-1, 0, -.05))))

# The cradle: each free leg's turns (hip piece, thigh, shin, foot) that bring its knee down beside the belly, the shin in under it and the foot hooked in at the middle, so the four
# feet meet under the stone. Fitted once to these points (left side, metres) by cradle_fit.
CRADLE_AT = {"leg_l1": (A(.30, .30, .44), A(.18, .13, .28), A(.08, .04, .31)), "leg_l2": (A(-.32, .30, .46), A(-.20, .13, .28), A(-.09, .04, .31))}
_cradle = {}

def cradle_fit(an, leg):
    """Turns of the leg's four joints (12 numbers) that put its knee, ankle and toe nearest the cradle's points (least squares, from rest)."""
    if leg in _cradle: return _cradle[leg]
    from scipy.optimize import minimize
    from anim import Pose
    g = an.rig; want = CRADLE_AT[leg]; rest = an.rest[leg]
    def place(v):
        P = Pose(an); P.free = {leg: True}
        for k, j in enumerate("abcd"): P.add(f"{leg}_{j}", v[k * 3:k * 3 + 3])
        L, R, X = an.solve(P); d = g.i(leg + "_d"); return X[g.i(leg + "_c")], X[d], X[d] + R[d] @ (rest[4] - rest[3])
    def cost(v): k, a, t = place(v); return float(np.sum((k - want[0]) ** 2) + np.sum((a - want[1]) ** 2) * 2 + np.sum((t - want[2]) ** 2) * 2 + .002 * np.sum(v ** 2))
    best = None
    for seed in range(6):
        x0 = np.random.default_rng(seed).normal(0, .4, 12) if seed else np.zeros(12); r = minimize(cost, x0, method="Powell", options=dict(maxiter=20000, xtol=1e-4, ftol=1e-8))
        if best is None or r.fun < best.fun: best = r
    k, a, t = place(best.x); print(f"cradle {leg}: knee {np.round(k, 2)} ankle {np.round(a, 2)} toe {np.round(t, 2)} (cost {best.fun:.4f})")
    _cradle[leg] = [best.x[i * 3:i * 3 + 3] for i in range(4)]; return _cradle[leg]

def cradle_pose(P, legs, an, k=1.0, open_=0.0):
    """The legs free and curled into the cradle (k: how far; open_: opened again towards standing, the stone let go)."""
    P.free = {n: True for n in legs}
    for n in legs:
        src = cradle_fit(an, "leg_l1" if n[-1] == "1" else "leg_l2"); m = (lambda v: v) if "_l" in n else (lambda v: A(-v[0], v[1], -v[2]))
        for j, v in zip("abcd", src): P.add(f"{n}_{j}", m(v * k * (1 - open_)))

def clips(an, only):
    from anim import Pose, feelers, jaws, mouth, plates, gait, check_planted, key, TAU, LEGS, A as A_, ss as ss_
    do = lambda n: not only or n in only; S = np.sin; Z = np.zeros(3)
    def wings(P, a, b, c, amp=1.0):
        P.both("wing_l_a", a * amp); P.both("wing_l_b", b * amp); P.both("wing_l_c", c * amp)
    def blend(p, q, t): return tuple(x + (y - x) * t for x, y in zip(p, q))
    def flap(P, phase, amp, lag=.18, high=0.0):
        """One beat: the inner wing swings about its long axis-less hinge (+X turn lifts the tip), the outer follows a little late and further."""
        a = S(TAU * phase); b = S(TAU * (phase - lag)); c = S(TAU * (phase - lag * 2))
        P.both("wing_l_a", A(.42 * a * amp + high, 0, .04 * a * amp)); P.both("wing_l_b", A(.22 * b * amp, 0, -.03 * b * amp)); P.both("wing_l_c", A(.16 * c * amp, .04 * c * amp, 0))
    def cradle(P, k=1.0, open_=0.0): cradle_pose(P, LEGS, an, k, open_)
    def hooks_(P, a=0.0, b=0.0, c=0.0):
        for sd, m in (("l", 1), ("r", -1)): P.add(f"arm_{sd}_a", A(0, a, 0)); P.add(f"arm_{sd}_b", A(0, b, 0)); P.add(f"arm_{sd}_c", A(0, c, 0))
    def head_(P, t, T, look=0.0, amp=1.0):
        P.add("neck", (0, .04 * amp * S(TAU * t / T), look * .3)); P.add("head", (0, -.05 + .03 * amp * S(TAU * 2 * t / T), look * .5)); jaws(P, .06); mouth(P, t, T, .6); feelers(P, t, T, .7); P.both("feel_l_a", (0, -.35, 0))
    if do("idle"):                                                 # perched, wings folded along the flanks, breathing, looking about
        T = 4.0
        def f(t, u):
            P = Pose(an); w = lambda n, p=0.: S(TAU * (n * u + p)); P.pos = P.pos + A(.0, .006 * w(1), -.03 + .01 * w(2)); P.rot = A(.015 * w(1, .2), .02 * w(2), .02 * w(1, .6))
            wings(P, *FOLD); P.both("wing_l_a", A(.015 * w(1, .1), 0, 0)); P.both("wing_l_c", A(.02 * w(2, .3), 0, 0))   # the folded wings breathe with it
            P.add("abd_a", (0, .03 * w(2, .2), .02 * w(1))); P.add("abd_b", (0, .05 * w(2, .05), .03 * w(1))); plates(P, lambda i: w(2, .25 - .07 * i), .02)
            look = key(u, (0, 0), (.15, .3), (.40, .28), (.50, -.3), (.80, -.25), (1, 0)); head_(P, t, T, look); hooks_(P, .05 * w(1), -.1, .1); return P
        an.clip("idle", 121, f, True)
    def trot(name, speed, T, duty, lift, bob, flapping):
        n = round(T * 30) + 1; T = (n - 1) / 30; ph = dict(leg_l1=.0, leg_r2=.06, leg_r1=.5, leg_l2=.56)
        def f(t, u):
            P = Pose(an); w = lambda k, p=0.: S(TAU * (k * u + p)); gait(an, P, u, speed, T, duty, ph, lift, 1.0, shift=.02)
            P.pos = P.pos + A(.01 * w(2, .1), .03 * w(1, .05), bob * w(2, .02) - .03); P.rot = A(.09 * w(1, .3), .03 * w(2, .3), .05 * w(1, .05))   # a waddle: it rolls side to side
            if flapping: wings(P, *HALF); flap(P, (2 * u) % 1, .8)                                                       # the take-off run: half open and beating
            else: wings(P, *FOLD); P.both("wing_l_a", A(.06 * w(1), 0, .04 * w(2)))
            P.add("abd_a", (0, .03 * w(2, .55), -.05 * w(1))); P.add("abd_b", (0, .05 * w(2, .42), -.07 * w(1, -.1))); plates(P, lambda i: .2 + w(2, .35 - .09 * i), .02)
            head_(P, t, T, .1 * w(1)); hooks_(P, .05, -.15, .2); return P
        ft = an.clip(name, n, f, True); check_planted(an, ft, speed, duty, ph, n)
    if do("walk"): trot("walk", .9, 1.0, .64, .10, .02, False)
    if do("run"): trot("run", 4.0, .5, .40, .20, .04, True)
    def flying(name, T, beats, amp, open_, glide):
        n = round(T * 30) + 1
        def f(t, u):
            P = Pose(an); cradle(P, 1.0, open_); hooks_(P, -.15, -.35, .55)
            beat = min(u / max(1e-6, 1 - glide), 1) if glide else u; on = 1 - ss(.85, 1.0, beat) if glide else 1.0
            flap(P, (beat * beats) % 1, amp * on, high=.0); g = ss(.0, .15, u) if glide else 0
            dip = S(TAU * beats * beat) * .05 * amp * on; P.pos = P.pos + A(0, 0, -dip); P.rot = A(.02 * S(TAU * u), -.04 + .03 * dip, 0)
            P.add("abd_a", (0, .04 - .02 * S(TAU * beats * beat), 0)); P.add("abd_b", (0, .08, 0)); plates(P, lambda i: 0, 0); head_(P, t, T, .15 * S(TAU * u), .5); return P
        an.clip(name, n, f, True)
    if do("fly"): flying("fly", 4.0, 3, 1.0, 0, .5)                # three slow beats, then a long glide
    if do("carry"): flying("carry", 2.0, 2, 1.25, 0, 0)            # with a load: heavier beats, no glide
    if do("land"):                                                 # wings back and up to brake, legs thrown forward, then down and folding
        T = 1.2
        def f(t, u):
            P = Pose(an); brake = ss(0, .35, u) * ss(1.0, .70, u); fold = ss(.70, 1.0, u)
            wings(P, *blend(blend((A(.55, -.10, .45), A(.1, 0, .2), A(.1, 0, -.2)), HALF, ss(.5, .8, u)), FOLD, fold))
            P.add("abd_a", (0, -.10 * brake, 0)); P.add("abd_b", (0, -.15 * brake, 0)); P.rot = A(0, -.25 * brake, 0); P.pos = P.pos + A(-.04 * brake, 0, -.05 * ss(.4, .7, u) * ss(1, .8, u))
            for i, n in enumerate(LEGS):                                  # thrown forward, then set down where they stand
                r = P.foot[n]; up_ = 1 - ss(.35, .65, u); P.foot[n] = r + A((.22 if i < 2 else .12) * up_, 0, .30 * up_); P.pitch[n] = -.8 * up_
            head_(P, t, T, 0, .3); hooks_(P, -.1 * brake, -.3 * brake, .3); return P
        an.clip("land", 37, f, False)
    if do("drop"):                                                 # the cradle opens, the stone falls away, a jolt up as the weight goes
        T = .8
        def f(t, u):
            P = Pose(an); op = ss(.05, .30, u) * ss(1.0, .55, u); jolt = ss(.20, .35, u) * ss(.9, .45, u); cradle(P, 1.0, op); hooks_(P, -.15 + .4 * op, -.35 + .5 * op, .55 - .6 * op)
            flap(P, .25, .6 * jolt); P.pos = P.pos + A(0, 0, .10 * jolt); P.rot = A(0, -.10 * jolt, 0); P.add("abd_b", (0, .10 + .08 * op, 0)); head_(P, t, T, 0, .4); return P
        an.clip("drop", 25, f, False)
    if do("fall"):                                                 # a wing gone: it spirals, the whole wing limp, the other beating out of time
        T = 1.5
        def f(t, u):
            P = Pose(an); P.rot = A(.55 + .15 * S(TAU * u), .20 * S(TAU * 2 * u), 0); cradle(P, .6, .4); hooks_(P, -.3, -.5, .3)
            P.add("wing_l_a", A(-.70, .10, .15)); P.add("wing_l_b", A(-.30, 0, 0)); P.add("wing_l_c", A(-.20, 0, 0))                                    # limp, trailing up the fall
            a = S(TAU * 3 * u); P.add("wing_r_a", A(.55 * a, 0, -.05 * a)); P.add("wing_r_b", A(.30 * S(TAU * (3 * u - .3)), 0, 0)); P.add("wing_r_c", A(.25 * S(TAU * (3 * u - .5)), 0, 0))
            P.add("abd_b", (0, .25 * S(TAU * 2 * u), .2 * S(TAU * u))); head_(P, t, T, .4 * S(TAU * u), 1.4); return P
        an.clip("fall", 46, f, True)
    if do("lift"):                                                 # crouched over the body, the hooks reach down and the cradle closes on it
        T = 2.0
        def f(t, u):
            P = Pose(an); c = ss(.05, .60, u); P.pos = P.pos + A(0, 0, -.16 * c); P.rot = A(0, .06 * c, 0); wings(P, *blend(FOLD, HALF, ss(.4, 1, u)))
            hooks_(P, -.25 * c, -.45 * c, .70 * c); P.add("abd_a", (0, .06 * c, 0)); P.add("abd_b", (0, .10 * c, 0)); head_(P, t, T, 0, .5)
            for n in LEGS: r = P.foot[n]; P.foot[n] = A(r[0] * (1 - .12 * c), r[1] * (1 - .25 * c), r[2])
            return P
        an.clip("lift", 61, f, False)
    if do("flinch"):
        def f(t, u):
            P = Pose(an); k = key(t, (0, 0), (.07, 1), (.15, .8), (.45, 0)); sh = k * S(t * 62) * .3; P.pos = P.pos + A(-.10 * k, .04 * sh, -.06 * k); P.rot = A(.18 * k + .1 * sh, -.12 * k, .15 * k)
            wings(P, *blend(FOLD, HALF, .5 * k)); P.add("abd_a", (0, .2 * k, .15 * k)); P.add("abd_b", (0, .25 * k, .15 * k)); plates(P, lambda i: k + sh, .12); hooks_(P, 0, -.3 * k, .4 * k)
            feelers(P, t, .4333, .5); P.both("feel_l_a", (0, -.8 * k, 0)); return P
        an.clip("flinch", 14, f, False)
    if do("die"):                                                  # the legs give, it drops on its belly and the wings fall open across the ground
        T = 1.6
        def f(t, u):
            P = Pose(an); g = ss(.05, .45, u) ** 1.2; o = ss(.20, .80, u); tw = np.exp(-max(t - .8, 0) * 3) * S(t * 29) * ss(.2, .5, u)
            P.pos = P.pos + A(.05 * g, 0, -.40 * g); P.rot = A(.10 * tw, -.08 * g, .05 * tw)
            wings(P, *blend(FOLD, LAID, o))                                                 # open, the tips down on the earth
            P.add("abd_a", (0, -.12 * g, .10 * o)); P.add("abd_b", (0, -.25 * g, .15 * o)); P.add("neck", (0, .2 * g, 0)); P.add("head", (.25 * o, .2 * g + .05 * tw, .2 * o)); jaws(P, .1 + .35 * g)
            hooks_(P, -.2 * g, .3 * o, .6 * o); P.both("feel_l_a", (0, .8 * g, .2 * o))
            for i, n in enumerate(LEGS): r = P.foot[n]; k = ss(.15 + .06 * i, .9, u); P.foot[n] = A(r[0], r[1] * (1 + .25 * g), r[2]); P.curl[n] = .5 * k
            return P
        an.clip("die", 49, f, False, ground=(.30, .55))
    if do("die_b"):                                                # thrown on its side: one wing under it, the other up across the sky, the legs drawn in
        T = 1.8
        def f(t, u):
            P = Pose(an); r = ss(0, .5, u); c = ss(.4, 1, u); P.pos = P.pos + A(-.2 * r, .15 * r, -.45 * r); P.rot = A(1.10 * r, 0, .3 * r)
            wings(P, *blend(FOLD, (Z, Z, Z), r)); P.add("wing_l_a", A(.6 * c, 0, 0)); P.add("wing_r_a", A(-.3 * c, 0, 0)); cradle(P, .8 * c, 0)
            P.add("abd_b", (0, -.3 * c, .2 * c)); P.add("head", (0, .3 * c, .3 * c)); hooks_(P, -.3, .4 * c, .7 * c); return P
        an.clip("die_b", 55, f, False, ground=(.40, .60))
