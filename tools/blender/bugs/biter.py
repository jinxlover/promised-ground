"""Biter: cuts ore from the face. Stag and longhorn beetle: two chisel jaws worn bright, longer than the head."""
from worker import *
clips_ = clips

def build():
    B = start("bug_biter", fine=((1, .93), (1, 1), (1, 1)))
    sickle(B, (.36, .14, .62), (.46, .26, .56), (.62, .40, .74), [(-.045, 0, .025), (.06, .02, .05), (.18, .025, -.03), (.25, .01, -.20), (.235, -.03, -.40), (.16, -.06, -.56)], .050, .042, .034, .046, teeth=4, tooth=1.5)
    face(B, dict(len=.20, r=.030, gap=.052)); chisels(B); B = done(B, 1.25, {"load": "head", "mouth": "head"}); B.acts = dict(ACTS, Work=dict(clip="cut"), Strike=dict(clip="strike_snip_leg", others=["strike_snip_arm", "strike_snap"]), Ready=dict(clip="ready", hold=True)); B.acts.pop("Lift"); return B   # v0.3.1 (v031-melee): its chisels cocked, and its own three strikes (melee.py)   # v0.1.2: its work in war is the wire

def chisels(B):
    """The tools: broad curved blades, horn at the root, bare polished edge at the end, on the jaw joints."""
    j = B.rig.at("jaw_l"); r = np.random.default_rng(4); jg = ndi.gaussian_filter1d(r.uniform(-1, 1, 60), .7)
    pts = [j + A(-.06, .005, .035), j + A(.07, .075, .035), j + A(.22, .105, -.02), j + A(.36, .070, -.10), j + A(.455, -.022, -.165)]
    kn = [0, .08, .22, .45, .70, .86, .95, 1]; thick = curve(kn, A(.8, 1.15, 1.0, .85, .70, .50, .26, .06) * .030); deep = curve(kn, A(.8, 1.15, .95, 1.0, 1.35, 1.65, 1.60, 1.25) * .046)
    def shape(U, V): x = .5 - np.abs(U - .5); y = np.abs(U - .5); return 1 + .10 * np.interp(V, np.linspace(0, 1, 60), jg) * np.exp(-(x / .12) ** 2) * ss(.2, .4, V) + .22 * np.exp(-(y / .06) ** 2) * ss(.1, .3, V) * ss(1., .6, V)
    raw = loft(pts, thick, deep, up=(0, 0, 1), caps=(.05, .02), power=1.35, shape=shape)
    def f(U, V): P, a = raw.f(U, V); a["steel"] = ss(.40, .78, V + .10 * np.cos((U - .5) * 12.566)); a["pale"] = .15 + .5 * V; return P, a
    s = Surf(f); B.add("chisel_l", s, "bone", "jaw_l", [((0, .05, .12, .24, .40, .56, .72, .86, .95, 1), 9), ((.02, .2, .5, .8, 1), 6), ((0, .5, 1), 4)], both=True, part="head", dens=1.5); t0 = None
    for i, v in enumerate((.30, .42, .55)):
        pa, _, dv, _ = on(s, .25, v); pb, _, _, _ = on(s, .75, v); p = pa if pa[1] < pb[1] else pb; nm = f"chisel_l_t{i}"; B.add(nm, thorn(p + A(0, .008, 0), unit(A(0, -1, 0) + dv * .5), .050 - .008 * i, .014, bend=dv * .5, up=(0, 0, 1)), "bone", "jaw_l", [T0, None, None], both=True, part="head", share=t0); t0 = t0 or nm

def clips(an, only):
    clips_(an, (only or {"idle", "walk", "run", "strike", "strike_b", "flinch", "emerge", "die", "die_b"}) - {"cut", "work"} or {"none"})
    if not only or "cut" in only: cut(an)
    if not only or "climb" in only: import climb; climb.clip(an)   # v0.1.2 (rooms W4): up a wall to a window (climb.py)
    import melee; melee.small(an, only)   # v0.3.1 (v031-melee): ready and its own strikes (melee.py)
    import kills; kills.clips(an, only)   # v0.1.2 (kills W3): its kill moves (kills.py)

def cut(an):
    """v0.1.2 bugart (B10 6): it works its chisels through a wire coil at its feet. Braced low and nose down, the scythes pin the coil, the chisels open
    wide, bite, grind sideways with a twist of the head and snap through; twice a loop. The Biter's Work in war."""
    from anim import Pose, feelers, jaws, mouth, plates, key, TAU, A
    S = np.sin; T = 1.6; n = round(T * 30) + 1
    def f(t, u):
        P = Pose(an); w = lambda k, p=0.: S(TAU * (k * u + p)); v = (u * 2) % 1
        open_ = key(v, (0, .05), (.22, .62), (.34, .66), (.44, -.18), (.62, -.12), (.74, -.20), (.86, .02), (1, .05))        # wide, bite, grind, let go
        grind = key(v, (0, 0), (.42, 0), (.50, .24), (.58, -.22), (.66, .20), (.74, -.10), (.86, 0), (1, 0)); snap = np.exp(-max(v - .44, 0) * 22) * S(max(v - .44, 0) * 80) * (v > .44)
        P.pos = P.pos + A(.05 + .02 * w(2, .1), .01 * w(1), -.11 + .012 * w(2, .3) - .02 * snap); P.rot = A(.05 * grind, .24 + .03 * w(2, .2) + .02 * snap, .04 * grind)
        P.add("abd_a", (0, -.08 + .03 * w(2), -.04 * grind)); P.add("abd_b", (0, -.05 + .04 * w(2, .4), -.06 * grind)); P.add("neck", (.10 * grind, .12, 0)); P.add("head", (.30 * grind, .20 + .06 * snap, .10 * grind))
        jaws(P, open_ + .03 * snap); plates(P, lambda i: .3 + snap * 2 + .4 * w(2, .1 * i), .04)
        for sd, m in (("l", 1), ("r", -1)): P.add(f"arm_{sd}_a", (0, .08, m * .10)); P.add(f"arm_{sd}_b", (0, -.42 + .04 * w(2, .2), m * .12)); P.add(f"arm_{sd}_c", (0, .55 + .05 * w(2, .45), 0))   # pinning the coil
        feelers(P, t, T, .5); P.both("feel_l_a", (0, -.55, 0)); mouth(P, t, T, .8); return P
    an.clip("cut", n, f, True)
