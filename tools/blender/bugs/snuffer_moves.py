"""v0.3.10: the Snuffer's clips (snuffer.py). The shared heavy gait for walking, running, shoving, flinching and coming up; its own for what only it does:

dig_in      Burrow   4 feet splay and work down, the body sinks on to them, the pads press. Holds dug in, stalks lying           2.6 s
rise        Lift     dug in: the stalks stand up one by one, 1 to 4. Holds with all four up                                      2.8 s
aim         Aim      dug in, stalks up, each feeling about a little. A loop; its first frame is rise's last and launch's last    4.0 s
launch_1..4 Fire     that stem draws back, shivers, and lets go at LET seconds; the empty stem is thrown back and swings out      1.8 s
stand_down  SetDown  the stalks lie down one by one, the feet pull out. Ends at the standing pose                                2.8 s
reload      Reload   dug in, stems half up, the belly pumps in waves, the jaws take what a Basket bug holds out. A loop          3.0 s
work        Work     the job at home: pads tread salt and spores into the ash in turns, the face sweeps low for warmth, one
                     stem lifts and listens. A loop                                                                              4.8 s
die, die_b, die_c    down on its belly with the stems thrown crooked; over on its side; and the bladders boiling over (die_c)
Stems: a rotation about +Y of minus a quarter turn stands one up. UP_A at the hinge, UP_B at the bend.
What touches the ground is not posed but worked out (snuffer_ground.py): pads planted flat where the body leans on them and clear of the ground otherwise, the chin lying on it in death,
and the four dead stalks falling until something holds them."""
import numpy as np
from anim import Pose, feelers, jaws, mouth, plates, key, rv, LEGS, TAU, A, ss
import heavy
from snuffer_ground import Touch, Limp
from snuffer import HOW
UP_A, UP_B, LET = 1.14, .34, .80
N4 = (1, 2, 3, 4); S_ = np.sin
PAD = A(1.84, .80, -.012)                                         # where a planted pad's sole stands: a centimetre pressed in, as weight does
def clear(floor=.05): return {sd: dict(floor=floor) for sd in "lr"}

def lift(P, i, k, yaw=0.0, roll=0.0, bend=0.0):
    """Stem i stood up by k (0 lying .. 1 upright)."""
    P.add(f"stalk_{i}_a", (roll, -UP_A * k, yaw)); P.add(f"stalk_{i}_b", (0, -UP_B * k + bend, 0))

def dug(an, P, k=1.0, arms=True):
    """Dug in by k: the feet out and down in the earth, the body low on them, the pads flat in front."""
    P.pos = P.pos + A(-.04, 0, -.31) * k; P.rot = P.rot + A(0, -.015 * k, 0)
    for n in LEGS: s = 1 if "_l" in n else -1; r = an.rest[n][4]; P.foot[n] = P.foot[n] + A(.10 * np.sign(r[0]), s * .12, -.10) * k; P.pitch[n] = P.pitch[n] + .12 * k
    P.add("neck", (0, -.05 * k, 0)); P.add("head", (0, -.10 * k, 0))
    if arms:
        for sd in ("l", "r"): P.pad[sd] = dict(w=float(ss(.30, .92, k)), at=PAD * A(1, 1 if sd == "l" else -1, 1), yaw=.16, floor=.05)

def alive(P, t, T, amp=1.0):
    """What never stops: feelers, mouth, jaws, a slow breath through the plates."""
    w = lambda k, p=0.: S_(TAU * (k * t / T + p)); b = max(1, round(T / 2)); feelers(P, t, T, .7 * amp); mouth(P, t, T, .6 * amp); jaws(P, .08 + .03 * w(b)); plates(P, lambda i: .4 * w(b, .2 - .07 * i), .022); P.add("abd_a", (0, .010 * w(b, .1), 0)); P.add("abd_b", (0, .018 * w(b), 0))

def clips(an, only):
    do = lambda n: not only or n in only; raw = an.clip; state = {}
    def carried(name, frames, f, loops, **k):
        """The shared clips with the stems riding along: they knock a little in their forks; thrown about when it falls."""
        T = (frames - 1) / 30
        def g(t, u):
            P = f(t, u); P.pad = {} if name == "emerge" and u < .80 else clear(.0 if name in ("strike", "emerge") else .05)
            if loops:
                b = 2 if name in ("walk", "run") else 1; amp = {"walk": .020, "run": .038}.get(name, .006)
                for i in N4: q = S_(TAU * (b * u + .13 * i)); P.add(f"stalk_{i}_a", (0, -amp * (.6 + .4 * q), .25 * amp * S_(TAU * (u + .21 * i)))); P.add(f"stalk_{i}_b", (0, -amp * .5 * S_(TAU * (b * u + .13 * i - .12)), 0))
            elif name in ("die", "die_b"):
                hit = .46 if name == "die" else .48; end = float(ss(hit - .06, hit + .20, u)); P.limp = falls[name]; P.chin = float(ss(hit, hit + .25, u)); lie(P, name, end)
                if name == "die": P.rot = P.rot * A(.35, 1, 1)                                                                     # flatter than the shared clip: its shoulders are low and would go into the ground
                else: [(P.add(n + "_a", (-a_ * float(ss(.22, .48, u)), 0, 0)), P.foot.__setitem__(n, P.foot[n] + A(.0, -.10, z_) * float(ss(.22, .48, u)))) for n, a_, z_ in (("leg_r1", 1.35, .26), ("leg_r2", .85, .03))]                         # the two legs it lies on fold outward, not through the ground
            else:
                if name == "emerge": P.pos = P.pos - A(0, 0, .45 * (1 - ss(.02, .22, u)))                                                       # deeper at first: the lying stalks' tips reach over its head
                amp = .05 * np.sin(np.pi * u)
                for i in N4: P.add(f"stalk_{i}_a", (0, -amp * (1 + S_(t * 30 + i * 1.7)) * .5, .3 * amp * S_(t * 23 + i)))
            return P
        if name in ("die", "die_b"): falls[name].end = T + 1.1; return raw(name, frames + 33, lambda t, u: g(t, min(t / T, 1.)), loops, **k)           # a second more than the shared clip: the stalks are still falling
        return raw(name, frames, g, loops, **k)
    touch = Touch(an); an.after = touch.frame;
    D1 = 1.25; D2 = 1.43                                          # when the body strikes the ground (heavy.py: .46 of die, .48 of die_b)
    falls = dict(die=Limp(touch, .45, [(D1, 1, (.2, 2.6, 3.4)), (D1, 2, (0, .5, 1.6)), (D1, 3, (.4, .6, 1.4)), (D1, 4, (.1, -2.4, 3.0))]), die_b=Limp(touch, .50, [*((q, 1, (.8, -3.4, 1.4)) for q in (.80, 1.05, 1.30)), (D2, 3, (.3, -.3, 1.0))]))
    def lie(P, name, k):
        "The forelimbs of a dead one: splayed out beside the head, pads on the ground."
        c, s_ = np.cos(P.rot[2]), np.sin(P.rot[2]); R0 = rv(P.rot)
        for sd in "lr":
            m = 1 if sd == "l" else -1
            if name == "die_b" and sd == "l": P.pad[sd] = dict(floor=.0); continue                         # on its right side: the upper one hangs across, the lower one lies
            o = A(.50, .34 * m, 0) if name != "die_b" else A(.46, -.16, 0); q = P.pos + R0 @ (an.rig.at(f"arm_{sd}_a") - an.rig.pos[0]); P.pad[sd] = dict(w=k, at=A(q[0] + c * o[0] - s_ * o[1], q[1] + s_ * o[0] + c * o[1], -.006), yaw=P.rot[2] * m + .55, floor=.0, lay=1.0)
    an.clip = carried; names = {"idle", "walk", "run", "strike", "flinch", "emerge", "die", "die_b"}
    heavy.clips(an, (only or names) & names or {"none"}, HOW); an.clip = raw; say = lambda n: print(f"  {n}: pads short of their places by {max(touch.left.values(), default=0) * 1000:.0f} mm"); touch.left = {}

    if do("dig_in"):
        T = 2.6
        def f(t, u):
            P = Pose(an); k = ss(.05, .92, u); sh = S_(t * 34) * ss(.05, .2, u) * ss(1, .80, u); dug(an, P, k); alive(P, t, T); P.pos = P.pos + A(0, .010 * sh, .006 * S_(t * 27) * abs(sh)); P.rot = P.rot + A(.016 * sh, 0, .010 * S_(t * 21) * ss(.1, .3, u) * ss(1, .8, u))
            for j, n in enumerate(LEGS):                               # each foot lifts once, steps out, then screws itself down
                a_ = (.02, .16, .09, .23)[j]; up = np.sin(np.pi * np.clip((u - a_) / .24, 0, 1)) ** 1.5; wk = S_(TAU * 4.5 * u + j * 1.6) * ss(.40, .55, u) * ss(1, .85, u); P.foot[n] = P.foot[n] + A(.022 * wk, .018 * S_(TAU * 4.5 * u + j * 1.6 + 1.5) * abs(wk), .16 * up); P.pitch[n] = P.pitch[n] - .5 * up
            plates(P, lambda i: .5 * abs(sh), .05)
            for sd in ("l", "r"): P.pad[sd]["at"] = P.pad[sd]["at"] + A(0, 0, .09 * max(0, S_(TAU * 3 * u + (0 if sd == "l" else np.pi))) * ss(.25, .4, u) * ss(.95, .78, u))      # they pat the earth down in turns
            for i in N4: P.add(f"stalk_{i}_a", (0, -.025 * abs(S_(t * 34 + i)) * ss(.05, .2, u) * ss(1, .8, u), 0))
            return P
        an.clip("dig_in", round(T * 30) + 1, f, False)

    if do("rise"):
        T = 2.8
        def f(t, u):
            P = Pose(an); dug(an, P); alive(P, t, T, 1 - .5 * u); d = 0
            for i in N4:
                t0 = .12 + .48 * (i - 1); k = ss(t0, t0 + .62, t); v = max(t - t0 - .60, 0); over = .075 * np.exp(-v * 4.2) * S_(v * 13) * (v > 0); lift(P, i, k + over, bend=.22 * np.sin(np.pi * k) * (k < 1) + .05 * np.exp(-v * 4) * S_(v * 13 - 1) * (v > 0)); d += np.exp(-v * 6) * S_(min(v * 9, np.pi)) * (v > 0); P.rot = P.rot + A(.010 * (2.5 - i) * np.sin(np.pi * k), 0, 0)
            P.pos = P.pos + A(-.010 * d, 0, -.018 * d); plates(P, lambda i: d * (1 if i > 1 else .4), .05); P.add("abd_a", (0, .012 * d, 0)); return P
        an.clip("rise", round(T * 30) + 1, f, False)

    def ready(P, t, T, empty=None):
        for i in N4: lift(P, i, 1.0)
    if do("aim"):
        T = 4.0
        def f(t, u):                                                  # every sway is nought at its first frame: rise ends there and launches start and end there
            P = Pose(an); w = lambda k: S_(TAU * k * u); dug(an, P); ready(P, t, T); feelers(P, t, T, .7 * np.sin(np.pi * u) + .2); mouth(P, t, T, .6); P.pos = P.pos + A(0, .006 * w(1), .008 * w(2)); P.rot = P.rot + A(.006 * w(1), .006 * w(2), .020 * w(1))
            look = key(u, (0, 0), (.18, .20), (.40, .16), (.58, -.20), (.82, -.14), (1, 0)); P.add("neck", (0, .02 * w(2), look * .4)); P.add("head", (0, .03 * w(2), look * .6)); jaws(P, .08 + .04 * w(2)); plates(P, lambda i: .5 * w(2), .022); P.add("abd_a", (0, .010 * w(2), 0)); P.add("abd_b", (0, .016 * w(2), 0))
            for i, (a_, b_, c_) in zip(N4, ((1, 3, .9), (2, 1, -1.), (1, 2, -.8), (3, 1, 1.))): P.add(f"stalk_{i}_a", (.030 * c_ * w(a_), .028 * w(b_), 0)); P.add(f"stalk_{i}_b", (.030 * c_ * w(b_), .034 * w(a_) * c_, 0))
            return P
        an.clip("aim", round(T * 30) + 1, f, True)

    for who in N4:
        if not do(f"launch_{who}"): continue
        T = 1.8
        def f(t, u, who=who):
            P = Pose(an); dug(an, P); ready(P, t, T); feelers(P, t, T, .3); mouth(P, t, T, .5); s = (who - 2.5) / 1.5; draw = ss(.05, .55, t) * ss(LET + .02, LET - .02, t); v = max(t - LET, 0); kick = (t >= LET) * np.exp(-v * 5.0); ring = (t >= LET) * np.exp(-v * 3.6) * np.cos(v * 17); sh = S_(t * 70) * ss(.30, .75, t) * ss(LET + .05, LET, t)
            P.add(f"stalk_{who}_a", (.012 * sh, -.10 * draw - .34 * ring * ss(0, .05, v) + .014 * sh, 0)); P.add(f"stalk_{who}_b", (.018 * sh, .16 * draw - .26 * np.exp(-v * 3.2) * np.cos(v * 17 - .9) * ss(0, .06, v), 0))
            for i in N4:                                              # the others lean away from the steam
                if i != who: o = np.sign(i - who) / abs(i - who); P.add(f"stalk_{i}_a", (-.10 * o * (draw * .5 + kick) + .02 * S_(t * 40 + i) * kick, .02 * draw, 0))
            P.pos = P.pos + A(-.02 * draw + .02 * kick, 0, -.030 * draw - .090 * kick * ss(0, .04, v) + .012 * ring * ss(.1, .2, v)); P.rot = P.rot + A(-.018 * s * kick, -.020 * draw + .030 * kick, 0); P.add("head", (0, .10 * draw + .12 * kick, 0)); P.both("feel_l_a", (0, -.5 * (draw * .6 + kick), 0)); jaws(P, .08 + .30 * kick)
            plates(P, lambda i: draw * .6 + kick * (1 + .4 * S_(t * 50 + i)), .07); P.add("abd_a", (0, .03 * kick, 0)); P.add("abd_b", (0, .05 * draw + .05 * kick, 0)); P.rot = P.rot + A(.003 * sh, 0, 0); return P
        an.clip(f"launch_{who}", round(T * 30) + 1, f, False)

    if do("stand_down"):
        T = 2.8
        def f(t, u):
            P = Pose(an); k = 1 - ss(.60, .97, u); dug(an, P, k); alive(P, t, T)
            for i in N4:
                t0 = .05 + .26 * (4 - i); q = 1 - ss(t0, t0 + .85, t); v = max(t - t0 - .85, 0); lift(P, i, q + .05 * np.exp(-v * 7) * abs(S_(v * 14)) * (v > 0), bend=-.16 * np.sin(np.pi * q) * (q > 0))
            for j, n in enumerate(LEGS): a_ = (.62, .72, .67, .78)[j]; up = np.sin(np.pi * np.clip((u - a_) / .20, 0, 1)) ** 1.4; P.foot[n] = P.foot[n] + A(0, 0, .15 * up); P.pitch[n] = P.pitch[n] - .5 * up
            sh = S_(t * 33) * ss(.58, .66, u) * ss(.95, .80, u); P.rot = P.rot + A(.016 * sh, 0, 0); plates(P, lambda i: .5 * abs(sh), .05); return P
        an.clip("stand_down", round(T * 30) + 1, f, False)

    if do("reload"):
        T = 3.0
        def f(t, u):
            P = Pose(an); w = lambda k, p=0.: S_(TAU * (k * u + p)); dug(an, P, 1.0, arms=False); P.pad = clear(.05); P.chin = 0.; feelers(P, t, T, .8); pump = lambda p: max(0., w(2, p)) ** 2
            P.pos = P.pos + A(.02 + .012 * w(2, .1), .008 * w(1), .012 * w(2)); P.rot = P.rot + A(.008 * w(1, .2), .035 + .012 * w(2), .012 * w(1)); P.add("neck", (0, .16 + .03 * w(2, .3), .05 * w(1))); P.add("head", (.03 * w(1, .3), .14 + .08 * w(2, .45), .06 * w(1, .1)))   # the face down to what it is given
            P.both("jaw_l", (0, 0, .22 + .26 * w(4))); P.both("palp_l", (.2 * w(4, .2), .35 * w(4, .4), 0))
            plates(P, lambda i: 1.1 * pump(.35 - .11 * i), .055); P.add("abd_a", (0, .030 * pump(.10), 0)); P.add("abd_b", (0, .060 * pump(-.02), 0))                                                                                              # a wave runs back along it to the stems
            for i in N4: lift(P, i, .46 + .035 * pump(-.08) + .012 * w(1, .2 * i), bend=-.10 * pump(-.14) + .02 * w(2, .17 * i))
            for sd, p in (("l", 0.), ("r", .5)): m = 1 if sd == "l" else -1; v = w(2, p); P.add(f"arm_{sd}_a", (0, -.10 - .08 * v, -m * .16)); P.add(f"arm_{sd}_b", (0, -.34 - .18 * v, -m * .14)); P.add(f"arm_{sd}_c", (0, .10 - .20 * v, 0))
            return P
        an.clip("reload", round(T * 30) + 1, f, True)

    if do("work"):
        T = 4.8
        def f(t, u):
            P = Pose(an); P.chin = 0.; w = lambda k, p=0.: S_(TAU * (k * u + p)); P.pos = P.pos + A(.05 + .02 * w(2), .05 * w(1, .05), -.10 + .010 * w(4)); P.rot = A(.022 * w(1, .05), .060 + .012 * w(2, .1), .050 * w(1, .05)); feelers(P, t, T, .9); mouth(P, t, T); jaws(P, .08 + .05 * w(3))
            P.add("neck", (0, .10, .20 * w(1))); P.add("head", (.05 * w(1, .1), .12 + .05 * w(2, .2), .26 * w(1, -.04)))                                             # the eight pits carried low across the ground
            for sd, p in (("l", 0.), ("r", .5)):                                                                                        # lift, reach, set down flat, then the body leans over it and twists
                m = 1 if sd == "l" else -1; v = (2 * u + p) % 1; up = key(v, (0, 0), (.20, 1), (.34, .92), (.50, 0), (1, 0)); lean = ss(.50, .62, v) * ss(.98, .84, v); tw = lean * S_(TAU * 3 * v)
                P.add(f"arm_{sd}_a", (0, -.10 * up, m * .16 * up)); P.add(f"arm_{sd}_b", (0, -.42 * up, m * .10 * up)); P.pos = P.pos + A(.030 * lean, m * .035 * lean, -.030 * lean); P.rot = P.rot + A(-m * .045 * lean, .020 * lean, .022 * m * tw)
                P.pad[sd] = dict(w=1 - .96 * up, at=PAD * A(1, m, 0) + A(.03 - .05 * ss(.5, 1, v) + .05 * ss(.0, .3, v), -m * .04, -.008 - .014 * lean), yaw=.10 + .22 * tw, floor=.05 * ss(.05, .5, up))
            plates(P, lambda i: .4 + .5 * w(2, .2 - .08 * i), .03); P.add("abd_a", (0, -.02 + .015 * w(2), -.03 * w(1))); P.add("abd_b", (0, -.02 + .02 * w(2, .9), -.04 * w(1, -.06)))
            hear = key(u, (0, 0), (.22, .30), (.60, .34), (.85, 0), (1, 0))                                                          # one stem up a little way, feeling for the next fire
            for i in N4: lift(P, i, hear if i == 2 else .006 * (1 + w(2, .2 * i)), yaw=.16 * w(2) * hear * 2 if i == 2 else 0, bend=-.10 * hear * w(2, .1) if i == 2 else 0)
            return P
        an.clip("work", round(T * 30) + 1, f, True)

    if do("die_c"):                                                    # the bladders go: it arches, the stems thrash, steam takes its back; then down flat, and the four stalks topple whichever way they were thrown
        T = 3.8; low = an.rig.pos[0][2]; fall_ = Limp(touch, 1.36, [(1.38, 1, (2.0, 3.6, -.6)), (1.38, 2, (2.6, .9, 0)), (1.42, 3, (2.0, -1.5, 0)), (1.38, 4, (.3, -3.2, -.6))], carry=.2); fall_.end = T
        def f(t, u):
            u = t / 3.0; P = Pose(an); g_ = 1 - ss(.2, .5, u); dug(an, P, g_); P.pad = {sd: dict(d, w=float(ss(.06, .0, u)), at=PAD * A(1, 1 if sd == "l" else -1, 1)) for sd, d in P.pad.items()}; boil = ss(.03, .12, u) * ss(.52, .36, u); sh = S_(t * 47) * boil; fall = ss(.34, .54, u) ** 1.4; v = max(u - .54, 0); jolt = np.exp(-v * 13) * S_(v * 60) * (v > 0); end = ss(.50, .85, u); start = 1 - ss(.36, .58, u)
            P.pos = P.pos + A(.05 * boil + .10 * fall, .03 * sh, .20 * boil * (1 - fall) - low * .50 * fall + .012 * jolt); P.rot = P.rot + A(.05 * sh + .06 * fall, .20 * boil - .05 * fall, .05 * S_(t * 31) * boil + .06 * end); P.add("abd_a", (.04 * sh, .22 * boil - .06 * fall, .05 * sh)); P.add("abd_b", (0, .26 * boil + .10 * fall + .05 * jolt, .08 * S_(t * 39) * boil)); P.add("neck", (0, -.22 * boil + .10 * fall, 0)); P.add("head", (.10 * end, -.30 * boil + .16 * fall + .05 * jolt, .14 * end)); jaws(P, .08 + .55 * boil + .25 * fall)
            plates(P, lambda i: 2.0 * boil + .9 * fall + .6 * sh + jolt, .10); P.both("feel_l_a", (0, -.8 * boil + .6 * end, .2 * end)); P.limp = fall_; P.chin = float(ss(.54, .80, u))
            for i in N4: s = (i - 2.5) / 1.5; lift(P, i, 1 + .10 * S_(t * 41 + i * 2.1) * boil, roll=.22 * s * boil + .10 * S_(t * 37 + i) * boil, bend=-.15 * boil)
            for sd in ("l", "r"): m = 1 if sd == "l" else -1; P.add(f"arm_{sd}_a", (0, -.30 * boil - .10 * fall, m * .15 * end)); P.add(f"arm_{sd}_b", (0, -.50 * boil - .20 * fall, m * .25 * end)); P.add(f"arm_{sd}_c", (0, .35 * boil + .20 * end, 0))
            if u > .30: lie(P, "die_c", float(ss(.46, .74, u)))
            for j, n in enumerate(LEGS): s = 1 if "_l" in n else -1; k = ss((.36, .40, .44, .34)[j], .62, u); P.foot[n] = P.foot[n] + A((.16, .10, -.14, -.10)[j] * k, s * (.14, .20, .10, .18)[j] * k, .10 * np.sin(np.pi * k) + .06 * abs(S_(t * 24 + j * 1.4)) * boil); P.pitch[n] = P.pitch[n] + .25 * k
            return P
        an.clip("die_c", round(T * 30) + 1, f, False, ground=(1.62, 1.90), only="body")
    an.after = None; say("all")
