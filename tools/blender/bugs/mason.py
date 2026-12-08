"""Builder bug (Mason): raises the bug works from paste. Potter wasp and termite worker: two broad cupped trowels held forward, crusted with dried grey
paste; a swollen throat sac you can see into, full of grey-brown paste, under a short kneading jaw; a low body on four splayed legs (GAME_BIBLE 8.17)."""
from anatomy import *
import finish, worker
from worker import face, clips as worker_clips

def build():
    B = Bug("bug_mason", 1.0, ((1, .80), (1, .88), (1, 1))); g = B.rig; B.band = 1.55; dz = -.10      # lower than the other workers: it leans on walls
    line = CubicSpline([0, .22, .42, .60, .80, 1], [A(.55, 0, .66), A(.31, 0, .76), A(.04, 0, .79), A(-.22, 0, .75), A(-.52, 0, .64), A(-.80, 0, .46)], axis=0); X = lambda s: line(np.asarray(s)); B.line = X
    g.add("body", None, (.04, 0, .74 + dz)); g.add("abd_a", "body", (-.20, 0, .76 + dz)); g.add("abd_b", "abd_a", (-.48, 0, .68 + dz)); g.add("neck", "body", (.42, 0, .72 + dz)); g.add("head", "neck", (.53, 0, .69 + dz))
    def w(P):
        x = P[:, 0]; a = ss(-.02, -.30, x); b = ss(-.36, -.58, x); n = ss(.36, .50, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .25, .42, .58, .74, .88, 1], [.09, .16, .245, .26, .24, .19, .135, .03], [.07, .11, .155, .155, .135, .105, .08, .03], [.09, .15, .21, .24, .24, .205, .135, .03], w,
         slits=[(.52, .25, .032), (.60, .25, .036), (.68, .25, .036), (.76, .25, .032), (.84, .25, .026)])
    k = dict(thick=.024, keel_w=.16)                              # broad, low, plain plates with pale rims: no crest, little keel
    hood(B, "plate_1", "plate_1", "plate_1", X, .00, .300, [.18, .28, .335, .355], [.12, .19, .235, .255], keel=.06, flare=.050, dip=.020, chev=.050, lobe=.026, corner=.080, low=.60, phi=1.80, seed=43, ridges=.03, **k)
    hood(B, "plate_2", "plate_2", "plate_2", X, .255, .470, [.30, .33, .35, .356], [.20, .225, .245, .258], keel=.07, flare=.060, dip=.018, chev=.055, lobe=.028, corner=.074, low=.50, phi=1.70, seed=44, ridges=.03, **k)
    hood(B, "plate_3", "plate_3", "plate_3", X, .425, .630, [.29, .315, .33, .335], [.195, .22, .235, .245], keel=.07, flare=.060, dip=.016, chev=.055, lobe=.026, corner=.070, low=.46, phi=1.64, seed=45, ridges=.03, **k)
    hood(B, "plate_4", "plate_4", "plate_4", X, .585, .775, [.255, .28, .29, .295], [.175, .19, .205, .212], keel=.08, flare=.055, dip=.014, chev=.050, lobe=.024, corner=.064, low=.44, phi=1.60, seed=46, ridges=.03, **k)
    hood(B, "plate_5", "plate_5", "plate_5", X, .735, .900, [.20, .22, .228, .23], [.135, .148, .156, .16], keel=.09, flare=.045, dip=.012, chev=.050, lobe=.020, corner=.058, low=.44, phi=1.58, seed=47, ridges=.03, **k)
    hood(B, "tail_1", "abd_b", None, X, .860, .985, [.14, .15, .148], [.092, .10, .10], keel=.10, flare=.030, dip=.006, chev=.060, lobe=.016, corner=.048, low=.46, phi=1.62, seed=48, lods=[((0, .15, .35, .5, .59, .64, 1), 9), ((0, .4, .6, 1), 5), None], **k)
    for i, (s, pa) in enumerate(((.02, "body"), (.265, "body"), (.435, "abd_a"), (.595, "abd_a"), (.745, "abd_b"))): g.add(f"plate_{i + 1}", pa, X(s) + A(0, 0, .11))
    # four splayed legs, knees out wide and low, feet far apart: a stance for leaning on a slope
    leg(B, "leg_l1", [(.16, .18, .48 + dz + .10), (.23, .31, .44 + dz + .10), (.36, .60, .62), (.50, .82, .17), (.60, .91, .033)], (.068, .064, .044, .025), thorns=.6)
    leg(B, "leg_l2", [(-.14, .18, .48 + dz + .10), (-.21, .31, .44 + dz + .10), (-.42, .60, .64), (-.68, .82, .18), (-.82, .91, .033)], (.068, .068, .046, .025), thorns=.6)
    trowels(B, dz)
    face(B, dict(len=.13, r=.030, gap=.048, teeth=(.40, .62)), feel=.42)
    crop(B, dz)
    finish.gore(B); B.acts = dict(worker.ACTS); B.acts.pop("Lift"); B.finish = lambda atlas, size, root_: finish.write(B, atlas, size, root_, B.acts, 1.15, .62, {"load": "plate_3", "mouth": "head"}); return B

def trowels(B, dz):
    """The tools: a short strong two-joint arm, and on it a broad flat blade, cupped a little, its face crusted grey with paste."""
    n = "arm_l"; s0, s1, s2 = A(.36, .14, .52 + dz + .10), A(.48, .26, .48 + dz + .10), A(.68, .29, .58 + dz + .10)
    upr, f, up = upper(B, n, s0, s1, s2, .050, .044)
    for c in B.c:
        if c.name in ("arm_l_cox", "arm_l_upr", "arm_r_cox", "arm_r_upr"): c.attr["paste"] = .35          # splashed on the arm
    d = unit(A(.80, -.08, -.60)); q0 = s2 + d * .02; q1 = s2 + d * .40 + A(.02, .02, 0)
    line = lambda s: q0 + (q1 - q0) * np.asarray(s)[..., None] if np.ndim(s) else q0 + (q1 - q0) * s
    bl = plate(line, 0, 1, [.060, .150, .180, .160], [.030, .042, .046, .040], low=.25, phi=1.15, thick=.020, keel=.04, keel_w=.20, flare=.03, dip=.0, chev=.045, lobe=.010, corner=.0, ridges=.0, jag=.006, seed=61, round_=.8)
    def f(U, V, bl=bl): P, a = bl.f(U, V); return P, a
    s = Surf(f, False); s.lip = bl.lip; B.add(n + "_trowel", s, "plate", n + "_c", [((0, .06, .14, .24, .36, .48, .56, .60, .64, .78, .90, 1), 13), ((0, .25, .50, .60, .70, 1), 7), ((0, .33, .6, 1), 4)], both=True, part=n, dens=1.3, paste=.9, band=.9)
    B.add(n + "_wrist", ball(s2 + d * .01, (.050, .040, .040), frame(d)), "joint", n + "_c", [(5, 7), (4, 4), None], both=True, part=n)
    spikes(B, upr, n + "_b", n, (.04,), 2, .036, True, .30, .80, name=n + "_u", lean=.5)

def crop(B, dz):
    """The throat sac: a clear bag of paste hanging under the jaw, stretched round and full; the paste inside shows through."""
    B.add("crop", ball((.64, 0, .44 + dz + .06), (.150, .155, .140), frame((1, 0, -.35))), "flesh", "head", [(12, 14), (7, 8), (4, 5)], part="head", dens=1.1, sac=1.0)
    B.add("crop_neck", loft([A(.50, 0, .55 + dz + .08), A(.56, 0, .48 + dz + .08), A(.60, 0, .44 + dz + .08)], even(A(.06, .07, .08)), even(A(.05, .06, .07)), caps=(0, 0)), "flesh", "head", [((0, .5, 1), 6), None, None], part="head", sac=.6)

def clips(an, only):
    """The workers' moves on its splayed legs, and its own work: scoop, press, smooth."""
    worker_clips(an, (only or {"idle", "walk", "run", "strike", "strike_b", "flinch", "emerge", "die", "die_b"}) - {"work"} or {"none"})
    if not only or "work" in only: work(an)
    if not only or "climb" in only: import climb; climb.clip(an)   # v0.1.2 (rooms W4): up a wall to a window (climb.py)
    import kills; kills.clips(an, only)   # v0.1.2 (kills W3): its kill moves (kills.py)

def work(an):
    """About two seconds a loop, each trowel in turn: dips into the paste at the jaw, carries it out, presses it flat on the wall in front and smooths
    it sideways, while the other comes back. The head kneads and dips to each trowel; the sac pulses."""
    from anim import Pose, feelers, jaws, mouth, plates, key, TAU, A
    S = np.sin; T = 2.0; n = round(T * 30) + 1
    def f(t, u):
        P = Pose(an); w = lambda k, p=0.: S(TAU * (k * u + p)); lean = .5 + .5 * w(2, -.05)
        P.pos = P.pos + A(.05 + .03 * w(2, .1), .02 * w(1, .2), -.06 + .015 * w(2)); P.rot = A(.06 * w(1, .2), .10 + .04 * w(2, .15), .08 * w(1, .2))
        P.add("abd_a", (0, -.05 + .03 * w(2), -.05 * w(1, .1))); P.add("abd_b", (0, -.04 + .03 * w(2, .9), -.07 * w(1)))
        for sd, q, m in (("l", 0., 1), ("r", .5, -1)):
            v = (u + q) % 1
            dip = key(v, (0, 0), (.10, 1), (.22, .8), (.32, 0), (1, 0))                                 # to the jaw for a gob
            out = key(v, (0, 0), (.18, 0), (.34, 1), (.50, 1.05), (.66, .9), (.84, .2), (1, 0))          # carried out and pressed on
            wipe = key(v, (0, 0), (.48, 0), (.58, -1), (.70, 1), (.80, 0), (1, 0))                      # smoothed sideways
            P.add(f"arm_{sd}_a", (0, .10 * dip - .08 * out, m * (.18 * dip - .10 * out + .22 * wipe)))
            P.add(f"arm_{sd}_b", (0, .45 * dip - .55 * out, m * .10 * wipe)); P.add(f"arm_{sd}_c", (m * .25 * wipe, -.50 * dip + .35 * out, 0))
        side = key(u, (0, 1), (.08, 1), (.40, -1), (.58, -1), (.90, 1), (1, 1)) * .25
        P.add("neck", (0, .10 + .05 * lean, side * .5)); P.add("head", (.10 * side, .12 + .10 * w(4, .1), side)); jaws(P, .18 + .20 * max(0, w(4, .2)))
        plates(P, lambda i: .3 + w(2, .2 - .08 * i), .035); feelers(P, t, T, .7); mouth(P, t, T, 1.4); return P
    an.clip("work", n, f, True)
