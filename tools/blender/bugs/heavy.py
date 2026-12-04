"""Movement of the big ones: slow, with the weight dropping on every step. Lengths are in body sizes (S), times stretched by ts."""
import numpy as np
from anim import Pose, feelers, jaws, mouth, plates, gait, check_planted, key, rv, TAU, LEGS, A, ss
S_ = np.sin; Z = np.zeros(3)
SHOVELLER = dict(ts=1.30, walk=(2.2, .933, .62, .13), run=(4.2, .60, .44, .16), bob=.030, kind="shield", roll=1.05)
BIER = dict(ts=2.30, walk=(1.4, 2.40, .70, .085), run=(2.8, 1.60, .58, .10), bob=.028, kind="claw", roll=.62)

def clips(an, only, c):
    do = lambda n: not only or n in only; S, ts = an.S, c["ts"]; fr = lambda sec: int(round(sec * ts * 30)) + 1; shield = c["kind"] == "shield"
    def arms(P, a, b, d, side=None):
        for sd in ("l", "r"):
            if side in (None, sd): m = (lambda v: A(*v)) if sd == "l" else (lambda v: A(-v[0], v[1], -v[2])); P.add(f"arm_{sd}_a", m(a)); P.add(f"arm_{sd}_b", m(b)); P.add(f"arm_{sd}_c", m(d))
    move = lambda P, x=0, y=0, z=0: setattr(P, "pos", P.pos + A(x, y, z) * S)
    if do("idle"):
        n = fr(3.2); T = (n - 1) / 30
        def f(t, u):
            P = Pose(an); w = lambda k, p=0.: S_(TAU * (k * u + p)); move(P, .010 * w(1), .018 * w(1, .25), -.015 + .016 * w(2)); P.rot = A(.022 * w(1, .25), .012 * w(2, .1), .020 * w(1, .6)); P.add("abd_a", (0, .022 * w(2, .2), .022 * w(1, .1))); P.add("abd_b", (0, .034 * w(2, .08), .03 * w(1))); plates(P, lambda i: w(2, .25 - .07 * i) + .3, .026)
            look = key(u, (0, 0), (.12, 0), (.24, .26), (.44, .22), (.56, -.24), (.76, -.2), (.88, 0), (1, 0)); P.add("neck", (0, .02 * w(2), look * .4)); P.add("head", (.06 * look, -.03 + .04 * w(2, .4), look * .6)); chew = max(0, w(3, .1)) ** 4; jaws(P, .10 + .10 * w(2, .3) - .18 * chew); mouth(P, t, T); feelers(P, t, T, .8)
            arms(P, (0, .02 * w(2, .4), .03 * w(1, .2)), (0, .045 * w(1, .15), 0), (0, .05 * w(2, .55), .02 * w(1))); arms(P, Z, (0, -.12 * max(0, w(1, .55)) ** 4, .06 * max(0, w(1, .55)) ** 4), (0, .1 * max(0, w(1, .5)) ** 4, 0), "r")
            h = np.sin(np.pi * np.clip((u - .62) / .22, 0, 1)) ** 2; P.foot["leg_l1"] = P.foot["leg_l1"] + A(.02, .02, .07) * S * h; P.pitch["leg_l1"] = -.35 * h; return P
        an.clip("idle", n, f, True)
    def step(name, speed, T, duty, lift, run):
        n = round(T * 30) + 1; T = (n - 1) / 30; ph = dict(leg_l1=.0, leg_r2=.10, leg_r1=.5, leg_l2=.60) if run or shield else dict(leg_l2=.0, leg_l1=.22, leg_r2=.5, leg_r1=.72)      # the Bier always has three feet down when it walks
        drop = lambda u, p: (lambda x: np.exp(-5 * x) * S_(min(x * 2.2, 1) * np.pi))(((u + p) % .5) / .5)      # falls on to the foot, then rises slowly
        def f(t, u):
            P = Pose(an); w = lambda k, p=0.: S_(TAU * (k * u + p)); gait(an, P, u, speed, T, duty, ph, lift * S); b = c["bob"] * (1.35 if run else 1); d = drop(u, .02) - .15; move(P, .010 * w(2, .1), -.030 * w(1, .05), -b * 2.4 * d - (.05 if run else .02)); P.rot = A(-.038 * w(1, .05), .030 * d + (.06 if run else .015), .030 * w(1, .05))
            P.add("abd_a", (0, -.045 * (drop(u, -.06) - .15), -.045 * w(1, -.04))); P.add("abd_b", (0, -.085 * (drop(u, -.12) - .15), -.06 * w(1, -.12))); plates(P, lambda i: .35 + 2. * drop(u, -.03 - .035 * i), .035 + .02 * run); P.add("neck", (0, -.04 * run - .02 * d, -.025 * w(1, .05))); P.add("head", (0, -.04 * run + .08 * (drop(u, -.07) - .15), -.02 * w(1))); jaws(P, .08 + .16 * run + .08 * w(2, .2)); mouth(P, t, T, .6); feelers(P, t, T, .6)
            for sd, q in (("l", .0), ("r", .5)):
                if shield: arms(P, (0, .03 * w(1, q), .02 * w(1, q)), (0, .06 * w(1, q + .05) - .05 * run, -.07 * run), (0, .05 * w(1, q + .2) + .04 * run, -.10 * run), sd)         # running, the shields close in front
                else: arms(P, (0, .03 * w(1, q), .03 * w(1, q + .2)), (0, .09 * w(1, q + .05) - .12 * run, 0), (0, .10 * w(1, q + .25), 0), sd)
            return P
        ft = an.clip(name, n, f, True); check_planted(an, ft, speed, duty, ph, n)
    if do("walk"): step("walk", *c["walk"], False)
    if do("run"): step("run", *c["run"], True)
    if do("strike"):
        T = .85 * ts
        def f(t, u):                                      # up on the hind legs, then the whole weight comes down behind the arms
            P = Pose(an); p = key(u, (0, 0), (.30, -.24), (.40, -.26), (.52, .13), (.66, .08), (1, 0)); move(P, key(u, (0, 0), (.30, -.10), (.40, -.11), (.52, .17), (.66, .13), (1, 0)), 0, key(u, (0, 0), (.30, .06), (.40, .07), (.52, -.11), (.66, -.07), (1, 0))); P.rot = A(0, p, 0)
            up = key(u, (0, 0), (.28, 1), (.40, 1.06), (.51, -.55 + .20 * shield), (.66, -.42 + .15 * shield), (1, 0)); hit = ss(.44, .51, u) * ss(.95, .6, u)
            if shield: arms(P, (0, -.20 * up, .10 * max(up, 0)), (0, -.62 * up, .24 * max(up, 0) - .16 * hit), (0, -.50 * max(up, 0) + .22 * hit, -.10 * hit))
            else: arms(P, (0, -.22 * up, .25 * max(up, 0)), (0, -.70 * up, .35 * max(up, 0) - .10 * hit), (0, -.35 * max(up, 0) + .35 * hit, -.25 * hit))
            P.add("abd_a", (0, -p * .45, 0)); P.add("abd_b", (0, -p * .5, 0)); P.add("neck", (0, -p * .5, 0)); P.add("head", (0, -p * .35 - .12 * hit, 0)); jaws(P, key(u, (0, .08), (.35, .45), (.50, .5), (.58, -.18), (.7, .2), (1, .08))); shake = hit * S_(t * 60) * np.exp(-max(u - .51, 0) * 9); plates(P, lambda i: max(up, 0) * .8 + shake, .13); P.rot = P.rot + A(.02 * shake, 0, 0); feelers(P, t, T, .6); mouth(P, t, T); lf = ss(.06, .28, u) * ss(.53, .44, u)
            for n in LEGS[:2]: P.foot[n] = P.foot[n] + A(.05 * lf + .05 * ss(.40, .52, u) * ss(1, .72, u), 0, .17 * lf) * S; P.pitch[n] = -.4 * lf
            return P
        an.clip("strike", fr(.85), f, False)
    if do("strike_b"):
        T = .75 * ts
        def f(t, u):                                      # a flat sweep of one arm with the body turning behind it
            P = Pose(an); tw = key(u, (0, 0), (.28, .24), (.36, .26), (.52, -.26), (.66, -.22), (1, 0)); lo = ss(0, .3, u) * ss(1, .7, u); move(P, .05 * lo, -.05 * tw, -.07 * lo); P.rot = A(.12 * tw, .04 * lo, tw); P.add("abd_a", (0, 0, -.35 * tw)); P.add("abd_b", (0, 0, -.45 * tw)); P.add("neck", (0, 0, -.3 * tw)); P.add("head", (.1 * tw, -.06 * lo, -.35 * tw)); q = key(u, (0, 0), (.26, 1), (.36, 1.05), (.50, -.85), (.64, -.7), (1, 0))
            if shield: arms(P, (0, -.15 * lo, .22 * q), (0, -.32 * lo, .40 * q), (0, .20 * lo - .12 * q, .20 * q), "l"); arms(P, (0, 0, 0), (0, .08 * lo, -.10 * lo), (0, 0, -.08 * lo), "r")
            else: arms(P, (0, -.15 * lo, .30 * q), (0, -.35 * max(q, 0), .55 * q), (0, .25 * lo, .40 * q), "l"); arms(P, (0, 0, .1 * lo), (0, -.25 * lo, .15 * lo), (0, .15 * lo, 0), "r")
            jaws(P, .1 + .3 * lo * max(0, S_(t * 14))); plates(P, lambda i: lo * .6, .08); feelers(P, t, T, .6); mouth(P, t, T); return P
        an.clip("strike_b", fr(.75), f, False)
    if do("flinch"):
        T = .5 * ts
        def f(t, u):
            P = Pose(an); k = key(u, (0, 0), (.16, 1), (.32, .75), (1, 0)); sh = k * S_(t * 45) * .3; move(P, -.06 * k, .02 * sh, -.05 * k); P.rot = A(.09 * k + .04 * sh, -.05 * k, .07 * k); P.add("abd_a", (0, .09 * k, .06 * k)); P.add("abd_b", (0, .13 * k + .05 * sh, .07 * k)); P.add("neck", (0, .04 * k, .08 * k)); P.add("head", (.12 * k, .14 * k, .16 * k)); jaws(P, .1 + .35 * k); plates(P, lambda i: k + sh, .13); feelers(P, t, T, .5); P.both("feel_l_a", (0, -.6 * k, 0))
            arms(P, (0, 0, -.06 * k), (0, -.12 * k, -.12 * k), (0, .08 * k, -.14 * k)); return P
        an.clip("flinch", fr(.5), f, False)
    if do("emerge"):
        T = 1.75 * ts; top = float(an.V[:, 2].max()) / S * 1.10
        def f(t, u):                                      # the ground lifts, the arms break through and lever the back out
            P = Pose(an); up = key(u, (0, .03), (.10, .20), (.26, .33), (.42, .38), (.62, .84), (.72, 1.03), (.82, .99), (1, 1)); pt = key(u, (0, -.50), (.35, -.46), (.58, -.26), (.72, .07), (.86, 0)); P.pos = P.pos * A(1, 1, 0) + A(-.14 * S * (1 - up), .012 * S * S_(t * 11) * (1 - u), P.pos[2] - top * S * (1 - up)); P.rot = A(.05 * S_(t * 7) * (1 - ss(.6, .8, u)), pt, .05 * S_(t * 5) * (1 - u)); r = ss(0, .2, u) * ss(.80, .52, u); pull = S_(TAU * u * 3.2) * r
            arms(P, (0, -.30 * r, .16 * r), (0, -.60 * r + .22 * pull, .2 * r), (0, -.45 * r - .15 * pull, 0)); P.add("abd_a", (0, -.25 * pt, 0)); P.add("abd_b", (0, -.25 * pt, 0)); P.add("neck", (0, -pt * .35, 0)); P.add("head", (0, -pt * .35, .07 * S_(t * 7) * (1 - u))); jaws(P, .15 + .25 * max(0, S_(t * 8))); sh = ss(.74, .78, u) * ss(1., .86, u); P.rot = P.rot + A(.045 * sh * S_(t * 30), 0, 0); plates(P, lambda i: r * .6 + sh * S_(t * 38 + i), .11); feelers(P, t, T, .8); P.both("feel_l_a", (0, -.7 * (1 - ss(.35, .7, u)), 0)); mouth(P, t, T)
            for i, n in enumerate(LEGS): t0 = (.30, .38, .50, .57)[i]; k = ss(t0, t0 + .15, u); g = P.foot[n]; own = P.pos + rv(P.rot) @ ((g - an.rig.pos[0]) * A(.70, .74, .85)); P.foot[n] = own * (1 - k) + g * k + A(0, 0, .12 * S * np.sin(np.pi * k)); P.pitch[n] = -.6 * (1 - k)
            return P
        an.clip("emerge", fr(1.75), f, False)
    if do("work"):
        n = fr(1.9); T = (n - 1) / 30
        def f(t, u):                                      # one arm after the other goes in low and throws the earth out and back
            P = Pose(an); w = lambda k, p=0.: S_(TAU * (k * u + p)); move(P, .025 * w(2, .1), .020 * w(1, .2), -.06 + .012 * w(2)); P.rot = A(.035 * w(1, .2), .08 + .025 * w(2, .15), .06 * w(1, .2)); P.add("abd_a", (0, -.04 + .02 * w(2), -.04 * w(1, .1))); P.add("abd_b", (0, -.03 + .03 * w(2, .9), -.05 * w(1))); P.add("neck", (0, .03, 0)); P.add("head", (0, .03 + .04 * w(2, .3), .10 * w(1, .5)))
            for sd, q in (("l", 0.), ("r", .5)):
                v = (u + q) % 1; dig = key(v, (0, 0), (.20, -.25), (.40, 1), (.52, .8), (.68, -.55), (.82, -.5), (1, 0)); out = key(v, (0, 0), (.45, 0), (.66, 1), (.82, .8), (1, 0))
                if shield: arms(P, (0, .12 * dig, .12 * out), (0, .24 * dig, .34 * out), (0, .26 * dig, .18 * out), sd)
                else: arms(P, (0, .12 * dig, .14 * out), (0, .24 * dig, .30 * out), (0, .24 * dig - .1 * out, 0), sd)
            jaws(P, .12 + .1 * w(4)); plates(P, lambda i: .4 + w(2, .2 - .08 * i), .03); feelers(P, t, T, .7); mouth(P, t, T); return P
        an.clip("work", n, f, True)
    low = an.rig.pos[0][2] / S; D = 1.55
    if do("die"):
        T = D * ts
        def f(t, u):                                      # the forelegs go first, the head ploughs in, then the rest follows
            P = Pose(an); a = ss(.04, .30, u) ** 1.2; b = ss(.20, .46, u) ** 1.3; end = ss(.46, .85, u); jolt = np.exp(-max(u - .46, 0) * 16) * S_((u - .46) * 60) * (u > .46); move(P, .10 * a, -.03 * b, -low * .52 * (.45 * a + .55 * b) + .012 * jolt); P.rot = A(-.11 * b + .02 * jolt, .24 * a - .17 * b, -.06 * b); P.add("abd_a", (0, -.10 * a + .07 * b + .03 * jolt, .06 * end)); P.add("abd_b", (0, -.08 * a + .12 * b + .05 * jolt, .10 * end)); P.add("neck", (0, -.10 * b, 0)); P.add("head", (.12 * end, -.16 * b + .05 * jolt, .16 * end)); jaws(P, .1 + .35 * a - .10 * end); plates(P, lambda i: b * (.8 + .4 * S_(i * 2.)) + jolt, .085)
            arms(P, (0, -.18 * b, .10 * b), (0, -.25 * b, .28 * end), (0, -.12 * b, .12 * end)); P.both("feel_l_a", (0, .7 * a, .2 * end)); P.both("feel_l_b", (0, .4 * end, 0)); P.both("palp_l", (0, .3 * b, 0))
            for i, n in enumerate(LEGS): s = 1 if "_l" in n else -1; k = (a if i < 2 else b); P.foot[n] = P.foot[n] + A((.06, .10, -.10, -.04)[i] * k, s * (.10, .05, .08, .12)[i] * k, .05 * np.sin(np.pi * k)) * S; P.pitch[n] = .25 * k
            return P
        an.clip("die", fr(D), f, False, ground=(.50 * T, .62 * T), only="body")
    if do("die_b"):
        T = (D + .15) * ts; R = c["roll"]
        def f(t, u):                                      # staggers, one side gives way, goes over on its flank; the upper legs draw in
            P = Pose(an); st = ss(0, .10, u) * ss(.34, .20, u) * S_(u * 40); a = ss(.16, .48, u) ** 1.7; end = ss(.48, .95, u); jolt = np.exp(-max(u - .48, 0) * 14) * S_((u - .48) * 55) * (u > .48); move(P, -.03 * st, -.22 * a + .03 * st, -low * .50 * a); P.rot = A(R * a + .05 * st + .05 * jolt, .03 * a + .04 * st, .12 * a); P.add("abd_a", (0, .04 * a, -.12 * end + .03 * jolt)); P.add("abd_b", (0, .05 * a, -.18 * end + .05 * jolt)); P.add("neck", (.1 * a, 0, -.1 * a)); P.add("head", (.15 * a, .08 * end + .04 * jolt, -.18 * end)); jaws(P, .1 + .35 * a - .08 * end); plates(P, lambda i: a * .8 + jolt, .09)
            arms(P, (0, -.1 * a, 0), (0, -.15 * a, -.16 * end), (0, .10 * a, -.22 * end), "l"); arms(P, (0, -.2 * a, .05 * a), (0, -.3 * a, .30 * a), (0, 0, .10 * a), "r"); P.both("feel_l_a", (0, .4 * a, .3 * end)); P.both("feel_l_b", (0, .4 * end, 0))
            for i, n in enumerate(LEGS):
                s = 1 if "_l" in n else -1; r0 = P.foot[n]
                if s > 0: o = (r0 - an.rig.pos[0]) * A(1 - .25 * end, 1 - .28 * end, 1) + A(0, 0, .08 * S * end + .03 * S * jolt); k = ss(.18 + .03 * i, .40, u); P.foot[n] = r0 * (1 - k) + (P.pos + rv(P.rot) @ o) * k; P.pitch[n] = .6 * k
                else: P.foot[n] = r0 + A((.10, .10, -.06, -.06)[i], -.22, .0) * S * a + A(0, 0, .05 * S * np.sin(np.pi * a))
            return P
        an.clip("die_b", fr(D + .15), f, False, ground=(.50 * T, .62 * T), only="body")
