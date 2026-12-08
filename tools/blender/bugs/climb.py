"""Climbing a wall (v0.1.2 rooms W4, plan B17 3.4; the owner: small bugs climb walls, so height matters). One loop, 'climb', for every bug small enough to climb.

The rules stand the bug at the foot of a wall, facing it, its middle radius + 0.3 m out (BattleSim StartClimb), and lift it up the wall as it goes (BodyView.Lift).
So the clip turns the whole walking body nose up about a point on the wall: its walking feet land on the wall and push down it (the ground that moved back under a walking
foot is the wall moving down under a climbing one), the scythes and feelers reach up, the belly a hand's width off the wall. Planted feet don't slide on the wall.
python anim.py <bug> climb  (the bug's own clips() calls clip(an)).
"""
import json, os
import numpy as np
from anim import Pose, gait, key, rv, TAU, LEGS, A, ss

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))

def radius(name):
    """The body's radius in the rules (data/battle/bodies.json): how far out from the wall it stands."""
    for k in json.load(open(os.path.join(ROOT, "data", "battle", "bodies.json"), encoding="utf-8"))["kinds"]:
        if k["name"] == name: return float(k["radius"])
    return .6

def rotvec(R):
    """The rotation vector of a turn matrix."""
    c = np.clip((np.trace(R) - 1) / 2, -1, 1); a = np.arccos(c)
    if a < 1e-7: return np.zeros(3)
    if np.pi - a < 1e-4:                                   # half a turn: the axis from the matrix's own column
        k = np.argmax(np.diag(R)); v = R[:, k] + np.eye(3)[k]; return v / np.linalg.norm(v) * a
    return np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]]) / (2 * np.sin(a)) * a

def clip(an, speed=.9, T=.80, duty=.62, lift=.11, close=.03, tries=3):
    S = np.sin; wall = radius(an.B.name) + .3; up = rv(A(0, -np.pi / 2, 0)); pivot = A(0, 0, wall)          # nose up about a point on the wall, the wall at x = wall
    ph = dict(leg_l1=.0, leg_r2=.10, leg_r1=.5, leg_l2=.60); n = round(T * 30) + 1; T = (n - 1) / 30
    def turn(p): return pivot + up @ (np.asarray(p, float) - pivot)
    def f(t, u):
        P = Pose(an); w = lambda k, p=0.: S(TAU * (k * u + p)); gait(an, P, u, speed, T, duty, ph, lift * an.S ** .5, 1.06, shift=.03)
        P.pos = P.pos + A(.010 * w(2, .1), .022 * w(1, .05), .012 * w(2, .02) + close)              # the belly a little off the wall, swaying as the legs pull
        sway = A(.05 * w(1, .30), .025 * w(2, .30), .06 * w(1, .05))
        for k in LEGS: P.foot[k] = turn(P.foot[k]); P.pitch[k] = 0
        P.pos = turn(P.pos); P.rot = rotvec(up @ rv(sway))
        P.add("abd_a", (0, .06 + .04 * w(2, .55), -.08 * w(1, -.02))); P.add("abd_b", (0, .10 + .05 * w(2, .42), -.10 * w(1, -.12)))          # the tail hangs a little off the wall
        P.add("neck", (0, -.10 - .03 * w(2, .3), -.04 * w(1, .05))); P.add("head", (0, -.14 + .04 * w(2, .55), .06 * w(1)))                   # head back, looking up the wall
        for sd, q in (("l", .0), ("r", .5)):                                                                                                     # scythes reach up and hook, in turn
            m = 1 if sd == "l" else -1; r = key((u + q) % 1, (0, 0), (.30, 1), (.55, .2), (1, 0)); P.add(f"arm_{sd}_a", A(0, -.30 * r, m * .10)); P.add(f"arm_{sd}_b", A(0, -.55 * r + .15, 0)); P.add(f"arm_{sd}_c", A(0, .45 * r - .1, 0))
        for sd in ("l", "r"): m = 1 if sd == "l" else -1; P.add(f"feel_{sd}_a", A(m * .08 * w(2, .2), -.35 + .12 * w(1, .1), m * .20)); P.add(f"jaw_{sd}", A(0, 0, .12 + .08 * w(2, .3)))
        return P
    feet = an.clip("climb", n, f, True)
    # planted feet hold to the wall: each slides at most a hair along it while down
    worst = 0
    for k, leg in enumerate(LEGS):
        u = (np.arange(n) / (n - 1) + ph[leg]) % 1
        for i in range(n - 1):
            if .06 < u[i] < duty - .06 and u[i + 1] < duty - .06 and u[i + 1] > u[i]: worst = max(worst, abs(feet[i + 1, k, 2] - feet[i, k, 2] + speed / 30), abs(feet[i + 1, k, 0] - feet[i, k, 0]))
    print(f"  planted feet slide on the wall {worst * 1000:.2f} mm a frame")
    if worst >= .003 * an.S and tries > 1: return clip(an, speed * .75, T, duty, lift * .8, close - .05, tries - 1)   # a long-legged bug: shorter steps, belly nearer the wall
    assert worst < .003 * an.S, worst
    return feet
