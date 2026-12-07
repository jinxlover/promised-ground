"""Bier (Tunnel bug): drives tunnels for a whole household. Giant burying beetle, tortoise and mole cricket: a hill of slabs on four pillar legs, bony
chimneys, hooked claws; v0.1.2 (GAME_BIBLE 8.17): a broad wedge blade grown from the head shield, its edge iron-fed and scraped bright, two cheek
plates behind it that turn the earth aside, back plates ridged and shut (it carries no riders now)."""
from anatomy import *
import finish, heavy

def vent(B, n, base, dirn, length, r, joint, part, share=None):
    """A bony chimney: ribbed, flared, hollow, dark red inside, growing out of a swollen collar."""
    base, d = A(*base), unit(A(*dirn)); side = unit(np.cross(d, A(1, 0, 0))); L = length; k = dict(both=True, part=part)
    kn = [0, .07, .16, .35, .60, .80, .91, .965, 1]; out = curve(kn, A(1.75, 1.60, 1.12, .94, .86, .90, 1.02, 1.12, 1.02) * r); rr = np.random.default_rng(len(n)); jg = ndi.gaussian_filter1d(rr.uniform(-1, 1, 24), .6, mode="wrap")
    C = lambda v: base + d * (v * L)[..., None] + A(-1, 0, 0) * (v ** 2 * L * .16)[..., None]
    def f(U, V):                                                  # v 0 .. .7 outside, .7 .. 1 back down the inside
        o = V <= .70; v = np.where(o, V / .70, 1 - (V - .70) / .30 * .55); th = U * 2 * np.pi; e = out(v); rib = 1 + .20 * np.abs(np.sin(th * 3.5 + .5 * np.sin(v * 7))) ** 2 * ss(1.1, .2, v) + .014 * np.sin(v * 38 + 2 * np.sin(th)) * ss(.15, .3, v) * ss(1, .85, v); e = np.where(o, e * rib, e * (.80 - .18 * ss(1, .55, v))); top = .07 * np.interp(U, np.linspace(0, 1, 24, endpoint=False), jg, period=1) * ss(.7, 1, v); v2 = v + top - .02
        P = C(v2) + side * (np.cos(th) * e)[..., None] + np.cross(d, side) * (np.sin(th) * e)[..., None]; inner = ss(.70, .78, V)
        return P, dict(t=v, u=U, fu=th * r, fv=v * L, pale=np.clip(ss(.80, 1.0, v) * .85 * (1 - inner) + .04, 0, 1), suture=inner * .9, red=.10 + .5 * inner, ground=False)
    B.add(n, Surf(f), "horn", joint, [((0, .04, .09, .16, .28, .42, .56, .64, .68, .70, .73, .82, 1), 14), ((0, .10, .35, .62, .70, .78, 1), 8), ((0, .35, .70), 5)], share=share, dens=.9, **k)

def build():
    S = 4.6; B = Bug("bug_bier", S, ((1.85, 1.70), (1.70, 1.55), (1.65, 1.7))); g = B.rig; B.band = 1.35
    line = CubicSpline([0, .20, .40, .58, .78, 1], [A(3.05, 0, 2.95), A(1.95, 0, 3.45), A(.45, 0, 3.62), A(-1.05, 0, 3.35), A(-2.75, 0, 2.65), A(-4.35, 0, 1.85)], axis=0); X = lambda s: line(np.asarray(s))
    g.add("body", None, (.15, 0, 2.75)); g.add("abd_a", "body", (-1.15, 0, 2.80)); g.add("abd_b", "abd_a", (-2.70, 0, 2.40)); g.add("neck", "body", (2.25, 0, 2.80)); g.add("head", "neck", (2.95, 0, 2.70))
    def w(P):
        x = P[:, 0]; a = ss(-.35, -1.8, x); b = ss(-2.0, -3.3, x); n = ss(2.0, 2.75, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .25, .42, .58, .74, .88, 1], [.5, .95, 1.78, 2.08, 1.95, 1.58, 1.08, .2], [.4, .82, 1.42, 1.72, 1.56, 1.20, .84, .2], [.6, 1.05, 1.75, 2.0, 1.95, 1.65, 1.1, .22], w,
         slits=[(.46, .25, .20), (.53, .25, .23), (.60, .25, .24), (.67, .25, .23), (.74, .25, .20), (.81, .25, .16)], lods=((21, 17), (11, 10), (4, 5)), segs=11)
    ridged = lambda a, b: .20 * np.abs(np.sin(b * np.pi * 3.5)) ** 3 * ss(.08, .55, a) * (1 - .4 * np.abs(b))      # v0.1.2: ridges across every plate, to brace against a tunnel's roof
    k = dict(jag=.105, thick=.15, keel_w=.11, side_wave=.02, bumps=ridged)
    hood(B, "plate_1", "plate_1", "plate_1", X, .00, .255, [1.15, 1.70, 2.05, 2.18], [1.0, 1.45, 1.78, 1.92], keel=.13, flare=.16, dip=.10, chev=.46, lobe=.16, corner=.50, low=.62, phi=1.74, seed=23, ridges=.045, **k)
    hood(B, "plate_2", "plate_2", "plate_2", X, .215, .430, [1.90, 2.25, 2.46, 2.54], [1.66, 1.98, 2.18, 2.28], keel=.12, flare=.15, dip=.09, chev=.46, lobe=.18, corner=.46, low=.52, phi=1.66, seed=24, ridges=.05, **k)
    hood(B, "plate_3", "plate_3", "plate_3", X, .390, .605, [2.22, 2.42, 2.54, 2.58], [1.98, 2.15, 2.28, 2.34], keel=.11, flare=.15, dip=.08, chev=.46, lobe=.18, corner=.44, low=.48, phi=1.62, seed=25, ridges=.05, **k)
    hood(B, "plate_4", "plate_4", "plate_4", X, .565, .765, [2.04, 2.22, 2.32, 2.34], [1.80, 1.96, 2.06, 2.12], keel=.12, flare=.14, dip=.08, chev=.44, lobe=.17, corner=.42, low=.45, phi=1.60, seed=26, ridges=.05, **k)
    hood(B, "plate_5", "plate_5", "plate_5", X, .725, .885, [1.66, 1.80, 1.86, 1.86], [1.42, 1.55, 1.62, 1.66], keel=.14, flare=.13, dip=.07, chev=.42, lobe=.15, corner=.40, low=.45, phi=1.58, seed=27, ridges=.05, **k)
    hood(B, "tail_1", "abd_b", None, X, .850, .980, [1.18, 1.28, 1.26], [1.0, 1.08, 1.08], keel=.17, flare=.20, dip=.06, chev=.40, lobe=.12, corner=.34, low=.48, phi=1.62, seed=28, **k)
    hood(B, "tail_2", "abd_b", None, X, .950, 1.07, [.76, .76, .50], [.62, .60, .46], keel=.20, flare=.09, dip=.0, chev=.56, lobe=.08, corner=.26, low=.6, phi=1.9, seed=29, lods=[((0, .3, .5, .6, 1), 9), ((0, .6, 1), 5), ((0, .59, 1), 3)], **k)
    for i, (s, pa) in enumerate(((.02, "body"), (.23, "body"), (.40, "body"), (.575, "abd_a"), (.735, "abd_b"))): g.add(f"plate_{i + 1}", pa, X(s) + A(0, 0, 1.2))
    # chimneys stand on the second and third plates and go with them
    for i, (pl, u, v, L, r, dr) in enumerate((("plate_2", .315, .30, 1.45, .265, (.02, .50, .95)), ("plate_3", .330, .26, 1.75, .285, (-.22, .42, .95)))):
        p, nn, _, _ = on(B.by(pl).surf, 1 - u, v); p = p if p[1] > 0 else p * A(1, -1, 1); vent(B, f"vent_l{i + 1}", p - A(0, .05, .22), dr, L, r, pl, pl, None if not i else "vent_l1")
        B.c[-1].part = B.c[-2].part = pl; B.c[-1].w = B.c[-2].w = pl
    leg(B, "leg_l1", [(1.25, 1.35, 2.10), (1.62, 2.20, 2.15), (2.15, 3.05, 2.75), (2.40, 3.48, .92), (2.72, 3.72, .20)], (.62, .58, .44, .275), pillar=1.0, thorns=.62, tn=(4, 6))
    leg(B, "leg_l2", [(-1.45, 1.35, 2.05), (-1.85, 2.18, 2.10), (-2.50, 3.02, 2.70), (-3.05, 3.45, .92), (-3.42, 3.68, .20)], (.62, .60, .45, .275), pillar=1.0, thorns=.62, tn=(4, 6))
    for nm in ("leg_l1", "leg_l2"):                               # armour over the thigh and shin
        for seg, jn, u, a, b, wd in (("_fem", "_b", .5, .34, .80, .95), ("_tib", "_c", .5, .10, .66, 1.05)):
            sf = B.by(nm + seg).surf; q0, n0, _, _ = on(sf, u, a); q1, n1, _, _ = on(sf, u, b); q2, n2, _, _ = on(sf, u, (a + b) / 2); R = .52 if seg == "_fem" else .42; ax = unit(q1 - q0)
            cd = lambda t, q0=q0, q1=q1, q2=q2, n2=n2: (q0 + (q1 - q0) * t[..., None] + n2 * (.10 * np.sin(np.pi * t))[..., None] - n2 * R * .70)
            B.add(nm + seg + "_guard", guard(cd, ax, n2, R * 1.02, R * wd * 1.0, 1.15, .075), "plate", nm + jn, [((0, .2, .42, .54, .6, .68, 1), 9), ((0, .3, .6, 1), 5), None], both=True, part=nm, dens=.8)
    sickle(B, (2.15, 1.05, 2.05), (2.70, 1.72, 1.72), (3.75, 2.15, 2.62), [(-.22, 0, .14), (.32, .08, .28), (1.02, .06, -.06), (1.46, -.10, -.85), (1.42, -.36, -1.65), (1.00, -.62, -2.35)], .42, .34, .24, .40, teeth=7, tooth=1.25, tv=(.26, .74), hook=.85)
    head(B, [(2.72, 0, 2.82), (3.55, 0, 2.72), (4.18, 0, 2.18), (4.48, 0, 1.50)], curve([0, .12, .3, .5, .7, .88, 1], A(.70, .90, .93, .87, .70, .48, .31)), curve([0, .12, .3, .5, .7, .88, 1], A(.54, .72, .70, .60, .48, .35, .24)),
         [(.130, .62, .105), (.185, .52, .085), (.197, .70, .074)], dict(len=.60, r=.22, gap=.32), dict(len=2.2, r=.042, u=.075, v=.80, dirs=[(.65, .35, .65), (.80, .45, -.1), (.6, .25, -.75)]), crest=.16)
    fl = B.by("flesh").surf; rn = np.random.default_rng(3); h0 = hairs(B, fl, "abd_b", None, [(.5 + x, v, rn.uniform(.6, 1.2)) for x in (.24, -.24, .30, -.30, .36, -.36) for v in (.88, .91, .94, .97)], .60, .014, name="ha", lean=.6)
    hairs(B, B.by("head").surf, "head", "head", [(.5 + x, v, rn.uniform(.6, 1.1)) for x in (.30, -.30, .34, -.34, .38, -.38) for v in (.55, .68, .80, .92)], .38, .011, name="hh", share=h0, lean=.35)
    plough(B)
    finish.gore(B); B.finish = lambda atlas, size, root_: finish.write(B, atlas, size, root_, ACTS, 6.3, 4.5, {"load": "plate_3", "mouth": "head", "smoke_1": "plate_2", "smoke_2": "plate_3"}); return B

def plough(B):
    """The wedge: two curved mouldboards grown from the head shield, meeting in a point low in front; the cutting edge iron-fed and scraped bright,
    the rest horn, black-red. Behind it on each side a cheek plate turns the earth aside into the tunnel's walls."""
    E0, E1 = A(5.55, 0, .40), A(4.45, 2.05, .62); T0, T1 = A(4.70, 0, 2.55), A(3.75, 1.95, 2.45); TH = .18
    def f(U, V):
        o = V <= .5; a = np.where(o, V * 2, (1 - V) * 2); u = U                                 # u from the middle out, a from the edge up; front face, then the back
        bot = E0 + (E1 - E0) * u[..., None]; top = T0 + (T1 - T0) * u[..., None]; P = bot + (top - bot) * a[..., None]
        nrm = unit(np.cross(top - bot, E1 - E0)); nrm = np.where((nrm[..., :1] > 0), nrm, -nrm)          # facing forward
        cup = -.38 * np.sin(np.pi * a) * (1 - .3 * u) + .14 * ss(.85, 1, a)                                       # hollow like a mouldboard, the top curling over
        edge = 1 - .55 * ss(.25, 0, a) * (1 - o)                                                                   # thin at the cutting edge
        P = P + nrm * (cup + np.where(o, 0, -TH * edge))[..., None]
        return P, dict(t=a, u=U, fu=u * 1.6, fv=a * 2.0, pale=.04 + .08 * u, steel=ss(.16, .02, a) * np.where(o, 1., .6), bloody=-.6, ground=False)
    B.add("plough_l", Surf(f, False), "bone", "head", [((0, .03, .08, .18, .32, .48, .5, .52, .62, .8, .95, 1), 9), ((0, .12, .35, .5, .65, .9, 1), 5), ((0, .3, .5, .7, 1), 3)], both=True, part="head", dens=.9)
    for i, (x0, x1) in enumerate(((3.85, 3.05),)):                    # the cheeks: shells standing out from the sides of the head, behind the wedge's corners
        q0, q1 = A(x0, 1.55, 1.55), A(x1, 1.75, 2.0); ax = unit(q1 - q0); nn = unit(A(.15, 1, .35)); R = .62
        cd = lambda t, q0=q0, q1=q1, nn=nn, R=R: q0 + (q1 - q0) * t[..., None] - nn * R * .72
        B.add("cheek_l", guard(cd, ax, nn, R, R * .95, 1.25, .09), "plate", "head", [((0, .2, .42, .54, .6, .68, 1), 9), ((0, .3, .6, 1), 5), None], both=True, part="head", dens=.8)

def guard(cd, ax, nn, r, hw, phi, thick):
    """A small shell over a limb."""
    side = np.cross(ax, nn); LIP = .6
    def f(U, V):
        b = U * 2 - 1; o = V <= LIP; a = np.where(o, V / LIP, (1 - V) / (1 - LIP)); t = np.where(o, 0., 1.); q = np.clip((1 - a) / .08, 0, 1); roll = np.sqrt(np.maximum(1 - (1 - q) ** 2, 0)); th = thick * ss(-.001, .10, a) * np.sqrt(np.maximum(1 - np.abs(b) ** 12, 0)); fi = b * phi * (.72 + .34 * a - .12 * np.cos(a * 7)); R = r * (.92 + .20 * ss(.3, 1, a) + .06 * np.exp(-np.abs(b) / .10)) - th * (.5 - .5 * roll) - t * th * roll; p = np.clip(a + .16 * np.exp(-np.abs(b) / .22) * ss(.4, 1, a), 0, 1.3)
        P = cd(p) + nn * (np.cos(fi) * R)[..., None] + side * (np.sin(fi) * R * hw / r)[..., None]; L = .9
        return P, dict(t=a, u=U, a=a, ab=np.abs(b), under=t, rim=np.minimum((1 - a) * L, (1 - np.abs(b)) * phi * r), fu=fi * r, fv=a * L)
    return Surf(f, False)

ACTS = {"Idle": dict(clip="idle"), "Walk": dict(clip="walk", speed=1.4), "Run": dict(clip="run", speed=2.8), "Strike": dict(clip="strike", others=["strike_b"]), "Flinch": dict(clip="flinch"), "Emerge": dict(clip="emerge"), "Work": dict(clip="work"), "Dead": dict(clip="die", hold=True, others=["die_b"]),
        "Burrow": dict(clip="burrow", hold=True), "Charge": dict(clip="charge", speed=3.2)}
def clips(an, only):
    heavy.clips(an, (only or {"idle", "walk", "run", "strike", "strike_b", "flinch", "emerge", "work", "die", "die_b"}) - {"burrow", "charge"} or {"none"}, heavy.BIER)
    if not only or "burrow" in only: burrow(an)
    if not only or "charge" in only: charge(an)
    import kills; kills.clips(an, only)   # v0.1.2 (kills W3): its kill moves (kills.py)

def burrow(an):
    """v0.1.2: it dives in head first. The wedge drops and bites, the forelegs rake, the hind legs shove; the front goes under, the back tips up and
    follows, the last plates sink with a shudder. It ends below the ground (the rules say it is gone)."""
    from anim import Pose, feelers, jaws, mouth, plates, key, rv, LEGS, A, ss
    S = an.S; top = float(an.V[:, 2].max()) / S; T = 3.6; n = round(T * 30) + 1
    def f(t, u):
        P = Pose(an); dig = ss(.05, .30, u); go = ss(.22, .92, u) ** 1.3; tip = key(u, (0, 0), (.18, .10), (.40, .42), (.62, .55), (.80, .35), (1, .20)); sh = np.sin(t * 40) * ss(.15, .3, u) * ss(1, .8, u)
        P.pos = P.pos + A(.42 * go + .02 * sh, .01 * sh, -(top * 1.18) * go - .06 * dig) * S; P.rot = A(.02 * sh, tip, .03 * sh)
        P.add("neck", (0, .20 * dig, 0)); P.add("head", (0, .22 * dig + .04 * sh, 0)); P.add("abd_a", (0, -.08 * tip, 0)); P.add("abd_b", (0, -.14 * tip, 0)); jaws(P, .1 + .2 * dig); plates(P, lambda i: .2 + sh * (1.2 - .15 * i), .06); feelers(P, t, T, .5); P.both("feel_l_a", (0, -.9 * dig, 0)); mouth(P, t, T)
        for sd in ("l", "r"):
            m = 1 if sd == "l" else -1; rk = np.sin(np.pi * 2 * ((u * 4) % 1)) * dig * (1 - go)
            P.add(f"arm_{sd}_a", (0, .20 * dig, 0)); P.add(f"arm_{sd}_b", (0, -.30 * dig + .25 * rk, m * .1 * rk)); P.add(f"arm_{sd}_c", (0, .40 * dig - .2 * rk, 0))
        for i, nm in enumerate(LEGS):                                   # the feet go under with the body, the hind ones last, kicking
            k = ss((.30, .34, .55, .60)[i], (.80, .82, .95, .97)[i], u); g = P.foot[nm]; own = P.pos + rv(P.rot) @ ((g - an.rig.pos[0]) * A(.85, .80, .9)); kick = np.sin(np.pi * k) * (.18 if i > 1 else .08) * S
            P.foot[nm] = g * (1 - k) + own * k + A(-kick, 0, kick * .4); P.pitch[nm] = .5 * k
        return P
    an.clip("burrow", n, f, False)

def charge(an):
    """v0.1.2: head down, the wedge forward, at a heavy run: it ploughs through what is in front of it. Long strides, the body low at the front."""
    from anim import Pose, feelers, jaws, mouth, plates, gait, check_planted, A
    S = an.S; c = heavy.BIER; speed = 3.2; T = 1.40; duty = .55; lift = .11; n = round(T * 30) + 1; T = (n - 1) / 30; ph = dict(leg_l1=.0, leg_r2=.10, leg_r1=.5, leg_l2=.60)
    drop = lambda u, p: (lambda x: np.exp(-5 * x) * np.sin(min(x * 2.2, 1) * np.pi))(((u + p) % .5) / .5)
    def f(t, u):
        P = Pose(an); w = lambda k, p=0.: np.sin(2 * np.pi * (k * u + p)); gait(an, P, u, speed, T, duty, ph, lift * S); d = drop(u, .02) - .15
        P.pos = P.pos + A(.012 * w(2, .1), -.025 * w(1, .05), -c["bob"] * 3.2 * d - .07) * S; P.rot = A(-.035 * w(1, .05), .14 + .035 * d, .025 * w(1, .05))
        P.add("abd_a", (0, -.10 - .05 * d, -.04 * w(1, -.04))); P.add("abd_b", (0, -.12 - .09 * (drop(u, -.12) - .15), -.05 * w(1, -.12))); plates(P, lambda i: .5 + 2.2 * drop(u, -.03 - .035 * i), .05)
        P.add("neck", (0, .14, 0)); P.add("head", (0, .16 + .04 * d, -.02 * w(1))); jaws(P, .05); mouth(P, t, T, .5); feelers(P, t, T, .4); P.both("feel_l_a", (0, -.8, 0))
        for sd, q in (("l", .0), ("r", .5)): m = 1 if sd == "l" else -1; P.add(f"arm_{sd}_a", (0, -.05, m * .10)); P.add(f"arm_{sd}_b", (0, -.25 + .06 * w(1, q), m * .12)); P.add(f"arm_{sd}_c", (0, .30 + .06 * w(1, q + .2), 0))   # tucked back behind the wedge
        return P
    ft = an.clip("charge", n, f, True); check_planted(an, ft, speed, duty, ph, n)
