"""v0.1.2 (kills W3, B7 2.5 A): every fighting bug's kill moves, keyed like its strikes, made to the times in data/battle/kills.json so the rules and the
picture always agree: the grab, the kill beat (saveWindow), the tears, the throw and the end. Writes assets/anim/<kind>_kill_<move>.wlanim.

    python anim.py <kind> kills            every kill move of that kind (and nothing else)
    python anim.py <kind> kill_<move> ...  only those

One shape language for every move: rear (wind up), grip (the arms or jaws close on him), hold (he is held; the body braces, it trembles with his weight), the kill
beat (a yank back with a snap of the arms: the tear), the throw (a sweep the way kills.json throws him), recover. Each move adds what makes it its own (STYLE):
jaw (the head dives into a trench and lifts), lift (held high), shake, stamp (a foreleg comes down), pin (one arm holds him down), tug (backing off), spit, press
(the trowels press and smooth), swat (one wide sweep), crush (the head shield comes down), wrap (arms close round him), plough (head low, a sideways heave), halves
(the arms pull apart). Legs stay planted except where a foreleg is the move. Brief, heavy, serious: no spin, no bounce.
"""
import json, os
import numpy as np
from anim import Pose, feelers, jaws, mouth, plates, LEGS, A, ss
from anim import key as _key

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
S_ = np.sin


def key(t, *ks):
    """anim.key through points whose times rise (a point that would come at or before the last is left out: short moves squeeze the beats together)."""
    kept = [ks[0]]
    for k in ks[1:]:
        if k[0] > kept[-1][0] + 1e-3: kept.append(k)
    return _key(t, *kept) if len(kept) > 1 else kept[0][1]

# What makes each move its own, beyond rear / grip / hold / kill / throw. Numbers are shapes (radians, body sizes), not rules.
STYLE = {
    "blade_shears": dict(cut=1.0), "blade_lip": dict(jaw=.6, crush=.5), "blade_jaws": dict(jaw=1.0, lift=.4), "blade_tug": dict(tug=1.0), "blade_pin": dict(pin=1.0, cut=.6),
    "shield_throw": dict(scoop=1.0), "shield_rim": dict(crush=1.0, rear=1.4), "shield_dig": dict(jaw=.5, scoop=.8),
    "tunnel_furrow": dict(plough=1.0), "tunnel_tear": dict(lift=.8, halves=1.0), "tunnel_stamp": dict(stamp=1.0), "tunnel_shake": dict(jaw=1.0, lift=1.0, shake=1.0),
    "psy_snatch": dict(lift=1.0, bite=1.0), "psy_spread": dict(lift=.7, halves=.8), "psy_lift": dict(jaw=.6, lift=1.0, bite=1.0), "psy_hold": dict(pin=1.0, cut=.5),
    "glue_pull": dict(spit=1.0, tug=.6, bite=.8), "glue_seal": dict(spit=1.4), "glue_twist": dict(pin=.6, tug=.8, twist=1.0), "glue_drag": dict(jaw=1.0, tug=.8, spit=.5),
    "flame_embrace": dict(wrap=1.0, spit=.6), "flame_jaws": dict(jaw=1.0, lift=.5, spit=.8),
    "mason_swat": dict(swat=1.0), "mason_plaster": dict(press=1.0), "mason_scoop": dict(jaw=.4, scoop=1.0),
    "biter_snip": dict(cut=1.0, bite=.8), "biter_hock": dict(pin=.6, bite=1.0), "biter_drag": dict(jaw=1.0, tug=1.0),
    # v0.3.1 (v031-melee, plan 07 A.7, B.4): the big bugs' mauls (grip, lift, a bite and a jerk, shakes, the killing bite, the toss) and the small bugs' packs
    "tunnel_maul": dict(jaw=.8, lift=1.0, shake=1.0, halves=.8, bite=.8), "tunnel_rend": dict(pin=1.0, bite=1.0, shake=.6), "shield_maul": dict(pin=.8, crush=.6, scoop=1.0, bite=.6),
    "guard_maul": dict(jaw=.6, lift=.7, bite=1.0, halves=.8, shake=.6), "blade_pack": dict(tug=1.0, halves=.8, cut=.6), "biter_pair": dict(tug=.8, halves=1.0, bite=.8),
    "guard_crush": dict(crush=1.2, wrap=.5), "guard_toss": dict(scoop=1.0, rear=1.2), "guard_jaws": dict(jaw=1.0, lift=.6, bite=.8), "guard_gore": dict(pin=.8, crush=.7),
    # v0.3.3 (v033-pit): the Lych's pit moves: the lid hatches up at the front (its plates are hinged at their back edges), the rakes reach out and down and hook, it holds him
    # trembling at the rim, a hard yank down at the kill beat, and the lid comes down over the hole at the end. pit_drag hauls back as it does.
    "pit_sink": dict(pit=1.0, bite=.4), "pit_drag": dict(pit=1.0, tug=.7),
}


def moves(kind):
    d = json.load(open(os.path.join(ROOT, "data", "battle", "kills.json"), encoding="utf-8"))["kills"]["moves"]
    return [m for m in d if m.get("bug") == kind]


def clips(an, only):
    """Every kill move of this kind that `only` asks for (empty: all; "kills": all)."""
    for m in moves(an.B.name):
        name = "kill_" + m["name"]
        if only and name not in only and "kills" not in only: continue
        make(an, name, m, STYLE.get(m["name"], {}))


def make(an, name, m, st, amp=1.0):
    S = an.S; L = float(m["length"]); K = float(m.get("saveWindow", .5)); n = int(round(L * 30)) + 1; L = (n - 1) / 30
    g = min(max(.12, K * .35), .45)                                     # the grip
    T = float(m.get("throwAt", 0)) if m.get("throwSpeed", 0) else -1   # the throw, or none
    way = float(m.get("throwWay", 0)); side = np.sin(np.radians(way)); back = -np.cos(np.radians(way))   # side + to its right; back + behind it
    tears = [float(m[k]) for k in ("tearAt", "tear2At") if m.get(k.replace("At", ""))] + [float(b["at"]) for b in m.get("bites", [])]   # v0.3.1: a maul's bites jerk like tears
    end = max([K, T] + tears) + .05; rest = min(L - .02, end + max(.25, (L - end) * .6))   # by now it is back at rest
    v = lambda k: float(st.get(k, 0))
    def arms(P, a, b, c, sd=None):
        for s in ("l", "r"):
            if sd in (None, s): mm = (lambda x: A(*x)) if s == "l" else (lambda x: A(-x[0], x[1], -x[2])); P.add(f"arm_{s}_a", mm(a)); P.add(f"arm_{s}_b", mm(b)); P.add(f"arm_{s}_c", mm(c))
    def f(t, u):
        P = Pose(an); out = ss(rest, L, t); live = 1 - out
        rear = key(t, (0, 0), (g * .6, 1), (g, .3), (K, .2), (K + .08, 0)) * (1 + .4 * v("rear")) * live
        grip = ss(g * .5, g, t) * (1 - ss(max(K, T if T > 0 else K) + .05, rest, t))
        hold = ss(g, g + .1, t) * (1 - ss(K, K + .15, t))
        yank = key(t, (0, 0), (K - .04, 0), (K + .03, 1), (K + .22, .25), (K + .45, 0)) if K > 0 else 0
        tr = sum(key(t, (0, 0), (a - .03, 0), (a + .02, 1), (a + .2, .2), (a + .4, 0)) for a in tears)
        thr = key(t, (0, 0), (T - .18, -.4), (T, 1), (T + .25, .3), (T + .5, 0)) if T > 0 else 0
        trem = S_(t * 23) * .5 + S_(t * 37) * .5
        # The body: rears, lunges onto him, braces back while he struggles, yanks at the beat, heaves at the throw.
        x = -.08 * rear + .14 * grip - .05 * hold - .14 * yank - .25 * v("tug") * ss(g, K + .2, t) * live + .1 * thr * (1 - back) - .06 * thr * back
        z = .05 * rear - .04 * grip + .02 * trem * hold - .03 * yank + .06 * v("lift") * hold
        pitch = -.26 * rear + .10 * grip - .10 * hold - .12 * yank - .35 * v("lift") * (hold + .6 * grip) * live - .30 * thr * back * (.5 + v("scoop")) + .18 * thr * (1 - back) * v("plough")
        roll = .03 * trem * hold + .15 * yank * (1 if side >= 0 else -1) + .12 * v("shake") * S_(t * 19) * hold
        yaw = .45 * thr * side + .25 * v("twist") * S_(t * 9) * hold + .3 * v("swat") * key(t, (0, 0), (K - .2, .6), (K + .05, -.7), (K + .4, 0)) * (1 if side >= 0 else -1)
        pit = v("pit"); hatch = pit * key(t, (0, 0), (g * .5, .8), (g, 1), (K, 1), (K + .25, .8), (rest, .25), (L, 0)); sink = pit * key(t, (0, 0), (g, .4), (K - .05, .5), (K + .08, 1), (rest, .7), (L, .55))   # v0.3.3 (v033-pit)
        z = z - .20 * sink - .06 * pit * yank; pitch = pitch + .16 * pit * yank - .42 * hatch       # half in its hole; down hard at the beat; the whole lid tips up at the front, hinged at its back
        x *= amp; z *= amp; P.pos = P.pos + A(x * S, .02 * trem * hold * S, z * S); P.rot = A(roll, pitch, yaw)
        P.add("abd_a", (0, -pitch * .45, -yaw * .4)); P.add("abd_b", (0, -pitch * .5 + .05 * trem * hold, -yaw * .5))
        # The head: dives for him with the jaws (a trench), bites, crushes down with its shield, spits.
        dive = v("jaw") * (key(t, (0, 0), (g * .7, .1), (g, 1), (g + .15, .9), (K, .2), (K + .3, 0)) - .5 * v("lift") * hold) * live
        crush = v("crush") * key(t, (0, 0), (K - .25, -.4), (K, 1), (K + .3, .6), (rest, 0))
        spit = v("spit") * key(t, (0, 0), (g * .5, .6), (g, 1), (g + .2, .3), (K, .4), (K + .2, 0))
        bite = (v("bite") + .4 * v("jaw")) * key(t, (0, 0), (K - .12, .7), (K, -.3), (K + .2, .2), (rest, 0))
        P.add("neck", (0, .45 * dive + .4 * crush - pitch * .45 + .15 * spit, .2 * v("plough") * thr * side)); P.add("head", (0, .40 * dive + .35 * crush - pitch * .3 + .2 * spit, .2 * yaw))
        jaws(P, .12 + .55 * spit + .5 * dive * (1 - ss(g, g + .06, t)) - .3 * grip * (v("jaw") + v("bite")) + .6 * max(bite, 0) - .4 * max(-bite, 0))
        # The arms: up as it rears, closed on him, pulled in while he is held, snapped apart at the tear, swept with the throw.
        up = rear * (1 + v("scoop") * .2) + .6 * v("lift") * hold - .5 * v("press") * key(t, (0, 0), (g, 1), (K, .8), (K + .4, 0)) - .4 * v("pin") * hold - .55 * pit * (grip + .5 * yank)   # v0.3.3: the rakes out and down
        close = grip * (1 + .3 * v("wrap")) - .6 * yank * (1 + v("halves")) - .8 * tr * v("cut")
        spread = .35 * v("halves") * (yank + tr) + .25 * v("wrap") * grip * -1
        sweep = .7 * thr * side + .9 * v("swat") * key(t, (0, 0), (K - .25, .8), (K, -1), (K + .3, -.4), (rest, 0))
        heave = -.8 * thr * back * (v("scoop") + .4)                     # over its back
        arms(P, (0, -.25 * up + .15 * heave, .12 * up + .25 * spread), (0, -.75 * up + .25 * close + .5 * heave, .2 * close + .3 * spread), (0, -.6 * close - .3 * up + .15 * v("press") * S_(t * 14) * hold, .15 * close), "l")
        arms(P, (0, -.25 * up + .15 * heave, .12 * up + .25 * spread - .5 * sweep), (0, -.75 * up + .25 * close + .5 * heave - .4 * abs(sweep), .2 * close + .3 * spread - .4 * sweep), (0, -.6 * close - .3 * up, .15 * close), "r")
        plates(P, lambda i: .5 * rear + .8 * yank + .6 * abs(thr) + .2 * trem * hold - hatch * (1.5 - .3 * i) * (1 + .1 * trem * hold), .12); feelers(P, t, L, .5); P.both("feel_l_a", (0, -.5 * (grip + rear), 0)); mouth(P, t, L)   # v0.3.3: the front plates lift a little more than the body tips (about 35 degrees at the front edge in all)
        # The feet: the forefeet lift as it rears; a stamp lifts one high and drives it down on the beat; a pin plants one forward.
        lf = (rear * .8 + .5 * v("lift") * hold) * amp
        for nm in LEGS[:2]: P.foot[nm] = P.foot[nm] + A(.10 * lf, 0, .18 * lf) * S; P.pitch[nm] = -.5 * lf
        if v("stamp"):
            k = key(t, (0, 0), (K - .35, 1), (K - .05, 1.05), (K, 0), (rest, 0)); P.foot["leg_l1"] = P.foot["leg_l1"] + A(.12 * k, -.05 * k, .55 * k) * S; P.pitch["leg_l1"] = -.9 * k
        if v("pin"):
            k = ss(g * .5, g, t) * (1 - ss(K + .2, rest, t)); P.foot["leg_r1"] = P.foot["leg_r1"] + A(.18 * k, .05 * k, 0) * S
        return P
    an.clip(name, n, f, False)
    if an.reach > 1.0 and amp > .4: print(f"  {name}: a leg reached {an.reach:.3f}, again a little smaller"); make(an, name, m, st, amp * .8)   # planted feet never stretch past the leg
