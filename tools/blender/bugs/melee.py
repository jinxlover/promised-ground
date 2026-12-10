"""v0.3.1 (v031-melee, E:/Dirtside-data/v031-prep/07-bug-melee.md D.1): the charge's and the cocked strike's clips, made to the numbers in data/battle/kills.json.

    python anim.py bier brace charge skid stumble      (and shoveller, guard)
    python anim.py hurrier ready strike_hook strike_chop strike_stab
    python anim.py biter ready strike_snip_leg strike_snip_arm strike_snap

Big bugs (heavy.py's bodies): brace (stops, drops its head, digs its forefeet in, goes still: the cue; as long as charge.windUp), charge (a straight run at charge.speed, head
low, shields or claws forward like a plough), skid (braced legs, the body slewing round, the feet sliding as the rules slide it: the one clip whose feet may slide), stumble (stopped
hard: the head drops, the forelegs buckle and catch it; as long as charge.stumble). Small bugs: ready (the weapon cocked: wound.cock long, held), and their own strikes.
Brief, heavy, serious: no spin, no bounce.
"""
import json, os
import numpy as np
from anim import Pose, feelers, jaws, mouth, plates, gait, check_planted, key, rv, TAU, LEGS, A, ss

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
S_ = np.sin; Z = np.zeros(3)
KILLS = json.load(open(os.path.join(ROOT, "data", "battle", "kills.json"), encoding="utf-8"))["kills"]


def charge_of(kind):
    for c in KILLS["charge"]["by"]:
        if c["name"] == kind: return c
    raise KeyError(f"kills.json charge.by has no {kind}")


def wound_of(kind):
    for c in KILLS["wound"]["by"]:
        if c["name"] == kind: return c
    raise KeyError(f"kills.json wound.by has no {kind}")


def _arms(P, a, b, c, side=None):
    for sd in ("l", "r"):
        if side in (None, sd): m = (lambda v: A(*v)) if sd == "l" else (lambda v: A(-v[0], v[1], -v[2])); P.add(f"arm_{sd}_a", m(a)); P.add(f"arm_{sd}_b", m(b)); P.add(f"arm_{sd}_c", m(c))


def big(an, only, how, run_charge=True):
    """brace, charge (unless the kind keeps its own: the Tunnel bug), skid, stumble. how: heavy.py's numbers for the kind (kind: shield or claw, bob)."""
    do = lambda n: not only or n in only; S = an.S; c = charge_of(an.B.name); shield = how["kind"] == "shield"; low = an.rig.pos[0][2] / S
    if do("brace"):
        T = max(.3, float(c["windUp"])); n = int(round(T * 30)) + 1; T = (n - 1) / 30
        def f(t, u):                                      # head down, forefeet forward and in, the body sinks back onto its hind legs and goes still; the plates close flat
            P = Pose(an); k = ss(0, .45, u); still = ss(.45, 1, u); tr = S_(t * 31) * .5 * k * (1 - still)
            P.pos = P.pos + A(-.06 * k, 0, -.07 * k * low) * S; P.rot = A(.01 * tr, .16 * k, 0)
            P.add("abd_a", (0, -.10 * k, 0)); P.add("abd_b", (0, -.12 * k, 0)); P.add("neck", (0, .22 * k, 0)); P.add("head", (0, .20 * k, 0)); jaws(P, .05 + .05 * (1 - k)); mouth(P, t, T, .2 * (1 - k))
            plates(P, lambda i: -.4 * k + tr, .06); feelers(P, t, T, .3 * (1 - k)); P.both("feel_l_a", (0, -.9 * k, 0))
            if shield: _arms(P, (0, .12 * k, -.10 * k), (0, .30 * k, -.18 * k), (0, .25 * k, -.12 * k))   # the shields drop together like a plough's blade
            else: _arms(P, (0, .10 * k, .12 * k), (0, -.20 * k, .10 * k), (0, .30 * k, 0))
            for nm in LEGS[:2]: P.foot[nm] = P.foot[nm] + A(.06 * k, 0, 0) * S; P.pitch[nm] = .3 * k   # forefeet dug in ahead
            for nm in LEGS[2:]: P.foot[nm] = P.foot[nm] + A(-.04 * k, 0, 0) * S
            return P
        an.clip("brace", n, f, False)
    if do("charge") and run_charge:
        speed = float(c["speed"]); T = how["run"][1] * how["run"][0] / speed; duty = how["run"][2]; lift = how["run"][3] * 1.1; n = round(T * 30) + 1; T = (n - 1) / 30   # the run's stride, faster
        ph = dict(leg_l1=.0, leg_r2=.10, leg_r1=.5, leg_l2=.60); drop = lambda u, p: (lambda x: np.exp(-5 * x) * S_(min(x * 2.2, 1) * np.pi))(((u + p) % .5) / .5)
        def f(t, u):                                      # head low, everything forward; the weight slams down on every stride
            P = Pose(an); w = lambda k, p=0.: S_(TAU * (k * u + p)); gait(an, P, u, speed, T, duty, ph, lift * S); d = drop(u, .02) - .15
            P.pos = P.pos + A(.015 * w(2, .1), -.025 * w(1, .05), -how["bob"] * 3.0 * d - .05) * S; P.rot = A(-.03 * w(1, .05), .14 + .04 * d, .02 * w(1, .05))
            P.add("abd_a", (0, -.12 - .05 * d, -.04 * w(1, -.04))); P.add("abd_b", (0, -.14 - .08 * (drop(u, -.12) - .15), -.05 * w(1, -.12))); plates(P, lambda i: .4 + 2.0 * drop(u, -.03 - .035 * i), .05)
            P.add("neck", (0, .18, 0)); P.add("head", (0, .14 + .04 * d, -.02 * w(1))); jaws(P, .06); mouth(P, t, T, .4); feelers(P, t, T, .3); P.both("feel_l_a", (0, -.9, 0))
            if shield: _arms(P, (0, .14, -.12), (0, .32 + .04 * w(2), -.20), (0, .26, -.14))
            else: _arms(P, (0, .08, .10), (0, -.30 + .05 * w(1), .12), (0, .40, 0))
            return P
        ft = an.clip("charge", n, f, True); check_planted(an, ft, speed, duty, ph, n)
    if do("skid"):
        T = 1.0; n = 31
        def f(t, u):                                      # legs braced wide and pushed against the slide; the body leans out of the turn and slews; plates shudder
            P = Pose(an); w = lambda k, p=0.: S_(TAU * (k * u + p)); sh = w(6) * .5 + w(4, .3) * .5
            P.pos = P.pos + A(-.03, .02 * w(1), -.05 * low + .01 * sh) * S; P.rot = A(.10 + .02 * sh, -.06, .05 * w(1))
            P.add("abd_a", (0, .05, .16 + .03 * w(1))); P.add("abd_b", (0, .08, .22 + .04 * w(1, .1))); P.add("neck", (0, .08, -.18)); P.add("head", (.1, .06, -.22)); jaws(P, .2 + .1 * sh); mouth(P, t, T, .5)
            plates(P, lambda i: .5 + sh * 1.5, .06); feelers(P, t, T, .5); P.both("feel_l_a", (0, -.5, 0))
            _arms(P, (0, -.05, .25), (0, .15, .20), (0, .20, 0), "l"); _arms(P, (0, .10, -.10), (0, .25, -.15), (0, .15, 0), "r")
            for i, nm in enumerate(LEGS):
                s = 1 if "_l" in nm else -1; P.foot[nm] = P.foot[nm] + A((.08, .08, -.06, -.06)[i], s * .10 + .03 * sh, 0) * S + A(-.02 * w(2, i * .2), 0, 0) * S; P.pitch[nm] = .15
            return P
        an.clip("skid", n, f, True)                       # its feet slide: the rules slide the body (plan 07 E.7); no planted check
    if do("stumble"):
        T = max(.4, float(c["stumble"])); n = int(round(T * 30)) + 1; T = (n - 1) / 30
        def f(t, u):                                      # the blow comes back through it: head snaps down, forelegs buckle and catch, it shakes it off
            P = Pose(an); hit = key(u, (0, 0), (.06, 1), (.25, .85), (.55, .4), (1, 0)); jolt = np.exp(-u * 12) * S_(u * 60); shake = S_(t * 19) * ss(.45, .6, u) * ss(1, .8, u)
            P.pos = P.pos + A(-.10 * hit + .02 * jolt, .02 * shake, -.12 * hit * low) * S; P.rot = A(.03 * jolt + .06 * shake, .28 * hit, .04 * shake)
            P.add("abd_a", (0, -.15 * hit, 0)); P.add("abd_b", (0, -.20 * hit + .05 * jolt, 0)); P.add("neck", (0, .30 * hit, .08 * shake)); P.add("head", (.15 * shake, .30 * hit, .12 * shake)); jaws(P, .1 + .4 * hit); mouth(P, t, T)
            plates(P, lambda i: hit * 1.2 + jolt, .10); feelers(P, t, T, .8); P.both("feel_l_a", (0, .6 * hit, 0))
            _arms(P, (0, .2 * hit, -.1 * hit), (0, .35 * hit, -.15 * hit), (0, .2 * hit, 0))
            for i, nm in enumerate(LEGS[:2]): P.foot[nm] = P.foot[nm] + A(-.06 * hit, 0, 0) * S; P.pitch[nm] = .4 * hit
            return P
        an.clip("stumble", n, f, False)


def small(an, only):
    """ready and the kind's three strikes: the Blade bug's scythes hook, chop and stab; the Biter's chisels snip low at a leg, scissor an arm, snap a rifle."""
    do = lambda n: not only or n in only; S = an.S; name = an.B.name; wk = wound_of(name); biter = name == "bug_biter"
    if do("ready"):
        T = max(.1, float(wk["cock"])); n = max(2, int(round(T * 30)) + 1); T = (n - 1) / 30
        def f(t, u):                                      # the weapon drawn back and up, the body coiled low behind it: held
            P = Pose(an); k = ss(0, 1, u); P.pos = P.pos + A(-.08 * k, 0, -.05 * k) * S; P.rot = A(0, (-.10 if not biter else .06) * k, 0)
            P.add("abd_a", (0, .06 * k, 0)); P.add("abd_b", (0, .08 * k, 0)); P.add("neck", (0, (-.10 if not biter else .20) * k, 0)); P.add("head", (0, (-.08 if not biter else .18) * k, 0))
            jaws(P, (.65 if biter else .25) * k + .1); mouth(P, t, T, .3); plates(P, lambda i: .5 * k, .08); feelers(P, t, T, .4); P.both("feel_l_a", (0, -.7 * k, 0))
            if biter: _arms(P, (0, -.10 * k, .08 * k), (0, -.30 * k, .10 * k), (0, .30 * k, 0))
            else: _arms(P, (0, -.30 * k, .20 * k), (0, -.95 * k, .25 * k), (0, -.80 * k, 0))   # scythes high and folded back, cocked
            for nm in LEGS[2:]: P.foot[nm] = P.foot[nm] + A(-.03 * k, 0, 0) * S
            return P
        an.clip("ready", n, f, False)
    if biter: strikes = (("strike_snip_leg", .7, "low"), ("strike_snip_arm", .7, "mid"), ("strike_snap", .8, "snap"))
    else: strikes = (("strike_hook", .8, "hook"), ("strike_chop", .75, "chop"), ("strike_stab", .6, "stab"))
    for clip, L, way in strikes:
        if not do(clip): continue
        n = int(round(L * 30)) + 1; L = (n - 1) / 30
        def f(t, u, way=way, L=L):
            P = Pose(an); hit = key(u, (0, 0), (.12, -.3), (.30, 1), (.45, .9), (1, 0)); rip = key(u, (0, 0), (.30, 0), (.42, 1), (.62, .6), (1, 0)); jolt = np.exp(-max(u - .3, 0) * 14) * S_(max(u - .3, 0) * 70) * (u > .3)
            lunge = {"hook": .14, "chop": .10, "stab": .22, "low": .12, "mid": .10, "snap": .08}[way]; dip = {"low": .10, "snap": .04}.get(way, 0)
            P.pos = P.pos + A(lunge * hit - .08 * rip * (way == "hook"), .02 * jolt, -dip * hit - .02 * hit) * S; P.rot = A(.04 * jolt, (.10 if way in ("chop", "low") else .02) * hit, (.25 * rip if way == "hook" else .15 * rip if way == "mid" else 0))
            P.add("abd_a", (0, -.05 * hit, -.1 * rip * (way == "hook"))); P.add("abd_b", (0, -.06 * hit + .04 * jolt, -.12 * rip * (way == "hook"))); plates(P, lambda i: hit * .8 + jolt, .1); feelers(P, t, L, .6); mouth(P, t, L)
            if biter:
                bite = key(u, (0, .6), (.25, .7), (.33, -.25), (.55, -.2), (1, .1)); grind = .2 * S_(t * 40) * ss(.33, .4, u) * ss(.8, .6, u) * (way == "snap")
                P.add("neck", (0, (.30 if way == "low" else .10) * hit, .2 * rip * (way == "mid"))); P.add("head", (grind, (.30 if way == "low" else .12) * hit, .15 * rip * (way == "mid") + grind)); jaws(P, bite)
                _arms(P, (0, .08 * hit, 0), (0, .15 * hit, .05 * hit), (0, .1 * hit, 0))
            else:
                P.add("neck", (0, -.05 * hit, 0)); P.add("head", (0, -.08 * hit, .1 * rip * (way == "hook"))); jaws(P, .2 + .3 * rip)
                if way == "hook": _arms(P, (0, -.2 * (1 - hit) + .3 * hit, .3 * hit - .4 * rip), (0, -.6 * (1 - hit) + .5 * hit, .3 * hit - .6 * rip), (0, -.6 * hit - .3 * rip, 0), "l"); _arms(P, (0, .1 * hit, 0), (0, .2 * hit, 0), (0, .1, 0), "r")
                elif way == "chop": _arms(P, (0, -.30 * (1 - hit) + .45 * hit, .15), (0, -.9 * (1 - hit) + .7 * hit, .15), (0, -.7 * (1 - hit) + .3 * hit - .2 * rip, 0))
                else: _arms(P, (0, .25 * hit, .05), (0, .55 * hit - .2 * (1 - hit), .05), (0, .65 * hit, 0), "r"); _arms(P, (0, .1 * hit, 0), (0, .15 * hit, 0), (0, .1, 0), "l")
            for nm in LEGS[:2]: P.foot[nm] = P.foot[nm] + A(.06 * hit, 0, .05 * ss(.1, .3, u) * ss(.6, .4, u)) * S
            return P
        an.clip(clip, n, f, False)
