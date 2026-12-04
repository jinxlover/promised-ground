"""Bier: carries the young and the fighters on its back. Giant burying beetle and tortoise: a hill of slabs on four pillar legs, bony chimneys, hooked claws."""
from anatomy import *
import finish, heavy

def vent(B, n, base, dirn, length, r, joint, part, share=None):
    """A bony chimney: ribbed, flared, hollow, dark red inside, growing out of a swollen collar."""
    base, d = A(*base), unit(A(*dirn)); side = unit(np.cross(d, A(1, 0, 0))); L = length; k = dict(both=True, part=part)
    kn = [0, .07, .16, .35, .60, .80, .91, .965, 1]; out = curve(kn, A(1.75, 1.60, 1.12, .94, .86, .90, 1.02, 1.12, 1.02) * r); rr = np.random.default_rng(len(n)); jg = ndi.gaussian_filter1d(rr.uniform(-1, 1, 24), .6, mode="wrap")
    C = lambda v: base + d * (v * L)[..., None] + A(-1, 0, 0) * (v ** 2 * L * .16)[..., None]
    def f(U, V):                                                  # v 0 .. .7 outside, .7 .. 1 back down the inside
        o = V <= .70; v = np.where(o, V / .70, 1 - (V - .70) / .30 * .55); th = U * 2 * np.pi; e = out(v); rib = 1 + .10 * np.abs(np.sin(th * 3.5 + .4 * np.sin(v * 9))) ** 3 * ss(.04, .2, v) + .035 * np.sin(v * 46) * ss(.15, .3, v) * ss(1, .85, v); e = np.where(o, e * rib, e * (.80 - .18 * ss(1, .55, v))); top = .07 * np.interp(U, np.linspace(0, 1, 24, endpoint=False), jg, period=1) * ss(.7, 1, v); v2 = v + top - .02
        P = C(v2) + side * (np.cos(th) * e)[..., None] + np.cross(d, side) * (np.sin(th) * e)[..., None]; inner = ss(.70, .78, V)
        return P, dict(t=v, u=U, fu=th * r, fv=v * L, pale=np.clip(ss(.62, 1.0, v) * .95 * (1 - inner) + .10, 0, 1), suture=inner * .9, red=.10 + .5 * inner, ground=False)
    B.add(n, Surf(f), "horn", joint, [((0, .04, .09, .16, .28, .42, .56, .64, .68, .70, .73, .82, 1), 14), ((0, .10, .35, .62, .70, .78, 1), 8), ((0, .35, .70), 5)], share=share, dens=.9, **k)

def rider(B, n, p, up, yaw, s, joint, part, share):
    """A half-grown Hurrier clinging to the shell: drawn in to a few shapes."""
    p, up = A(*p), unit(A(*up)); a = unit(np.cross(up, A(np.sin(yaw), np.cos(yaw), 0))); b = np.cross(up, a); W = lambda x, y, z: p + (a * x + b * y + up * z) * s; k = dict(part=part, dens=.8); first = share is None; sh = (lambda q: None) if first else (lambda q: f"{share}_{q}")
    B.add(f"{n}_body", loft([W(-.95, 0, .30), W(-.4, 0, .42), W(.15, 0, .45), W(.55, 0, .36)], curve([0, .3, .55, .68, 1], A(.06, .20, .17, .26, .14) * s), curve([0, .3, .55, .68, 1], A(.06, .17, .14, .22, .12) * s), up=up, caps=(.05, .06), keels=[(0, .2, .05)], shape=lambda U, V: 1 + .12 * ((V * 7) % 1)), "horn", joint, [((0, .06, .13, .15, .27, .29, .42, .44, .56, .58, .70, .72, .85, 1), 8), ((0, .2, .5, .7, 1), 5), None], share=sh("body"), red=.1, pale=.12, ground=False, **k)
    B.add(f"{n}_head", loft([W(.48, 0, .36), W(.70, 0, .34), W(.92, 0, .16)], even(A(.11, .16, .13, .05) * s), even(A(.09, .12, .09, .04) * s), up=up, caps=(.06, .06)), "head", joint, [(5, 7), (4, 4), None], share=sh("head"), ground=False, **k); ls = None
    for i, (x, rx, sg) in enumerate(((.25, .75, 1), (.25, .75, -1), (-.05, -.15, 1), (-.05, -.15, -1), (-.2, -.85, 1), (-.2, -.85, -1))):
        nm = f"{n}_leg{i}"; q = None if first and ls is None else (ls if first else f"{share}_leg0"); B.add(nm, loft([W(x, sg * .14, .34), W((x + rx) / 2, sg * .52, .62), W(rx, sg * .80, -.04)], even(A(.065, .05, .05, .035, .008) * s), even(A(.075, .06, .055, .04, .008) * s), up=up + a * .1, caps=(.04, .02)), "horn", joint, [((0, .2, .42, .52, .7, .98), 5), ((.02, .48, .98), 4), None], share=q, red=.3, ground=False, **k); ls = ls or nm
    for i, sg in enumerate((1, -1)):
        nm = f"{n}_arm{i}"; B.add(nm, loft([W(.45, sg * .14, .30), W(.75, sg * .42, .58), W(1.20, sg * .42, .42), W(1.45, sg * .28, -.05)], curve([0, .4, .7, 1], A(.06, .05, .035, .006) * s), curve([0, .4, .7, 1], A(.07, .06, .07, .006) * s), up=up + a * .1, caps=(.04, .02)), "bone", joint, [((0, .2, .38, .48, .7, .98), 5), ((.02, .4, .98), 4), None], share=f"{n}_arm0" if i and first else sh("arm0"), **k)

def build():
    S = 4.6; B = Bug("bug_bier", S, ((1.85, 1.70), (1.70, 1.55), (1.8, 1.7))); g = B.rig; B.band = .36
    line = CubicSpline([0, .20, .40, .58, .78, 1], [A(3.05, 0, 2.95), A(1.95, 0, 3.45), A(.45, 0, 3.62), A(-1.05, 0, 3.35), A(-2.75, 0, 2.65), A(-4.35, 0, 1.85)], axis=0); X = lambda s: line(np.asarray(s))
    g.add("body", None, (.15, 0, 2.75)); g.add("abd_a", "body", (-1.15, 0, 2.80)); g.add("abd_b", "abd_a", (-2.70, 0, 2.40)); g.add("neck", "body", (2.25, 0, 2.80)); g.add("head", "neck", (2.95, 0, 2.70))
    def w(P):
        x = P[:, 0]; a = ss(-.35, -1.8, x); b = ss(-2.0, -3.3, x); n = ss(2.0, 2.75, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .25, .42, .58, .74, .88, 1], [.5, .9, 1.65, 2.0, 1.98, 1.72, 1.15, .2], [.4, .75, 1.25, 1.45, 1.45, 1.25, .85, .2], [.6, 1.05, 1.75, 2.0, 1.95, 1.65, 1.1, .22], w,
         slits=[(.46, .25, .20), (.53, .25, .23), (.60, .25, .24), (.67, .25, .23), (.74, .25, .20), (.81, .25, .16)], lods=((21, 17), (11, 10), (4, 5)), segs=11)
    k = dict(thick=.15, keel_w=.11, side_wave=.02)
    hood(B, "plate_1", "plate_1", "plate_1", X, .00, .255, [1.15, 1.70, 2.05, 2.18], [1.0, 1.45, 1.78, 1.92], keel=.13, flare=.26, dip=.16, chev=.46, lobe=.16, corner=.50, low=.62, phi=1.74, seed=23, ridges=.045, **k)
    hood(B, "plate_2", "plate_2", "plate_2", X, .215, .430, [1.90, 2.25, 2.46, 2.54], [1.66, 1.98, 2.18, 2.28], keel=.12, flare=.28, dip=.15, chev=.46, lobe=.18, corner=.46, low=.52, phi=1.66, seed=24, ridges=.05, **k)
    hood(B, "plate_3", "plate_3", "plate_3", X, .390, .605, [2.22, 2.42, 2.54, 2.58], [1.98, 2.15, 2.28, 2.34], keel=.11, flare=.28, dip=.14, chev=.46, lobe=.18, corner=.44, low=.48, phi=1.62, seed=25, ridges=.05, **k)
    hood(B, "plate_4", "plate_4", "plate_4", X, .565, .765, [2.04, 2.22, 2.32, 2.34], [1.80, 1.96, 2.06, 2.12], keel=.12, flare=.27, dip=.13, chev=.44, lobe=.17, corner=.42, low=.45, phi=1.60, seed=26, ridges=.05, **k)
    hood(B, "plate_5", "plate_5", "plate_5", X, .725, .885, [1.66, 1.80, 1.86, 1.86], [1.42, 1.55, 1.62, 1.66], keel=.14, flare=.25, dip=.11, chev=.42, lobe=.15, corner=.40, low=.45, phi=1.58, seed=27, ridges=.05, **k)
    hood(B, "tail_1", "abd_b", None, X, .850, .980, [1.18, 1.28, 1.26], [1.0, 1.08, 1.08], keel=.17, flare=.20, dip=.06, chev=.40, lobe=.12, corner=.34, low=.48, phi=1.62, seed=28, **k)
    hood(B, "tail_2", "abd_b", None, X, .950, 1.07, [.76, .76, .50], [.62, .60, .46], keel=.20, flare=.09, dip=.0, chev=.56, lobe=.08, corner=.26, low=.6, phi=1.9, seed=29, lods=[((0, .3, .5, .6, 1), 9), ((0, .6, 1), 5), ((0, .59, 1), 3)], **k)
    for i, (s, pa) in enumerate(((.02, "body"), (.23, "body"), (.40, "body"), (.575, "abd_a"), (.735, "abd_b"))): g.add(f"plate_{i + 1}", pa, X(s) + A(0, 0, 1.2))
    # chimneys stand on the second and third plates and go with them
    for i, (pl, u, v, L, r, dr) in enumerate((("plate_2", .315, .30, 1.45, .265, (.02, .50, .95)), ("plate_3", .330, .26, 1.75, .285, (-.22, .42, .95)))):
        p, nn, _, _ = on(B.by(pl).surf, 1 - u, v); p = p if p[1] > 0 else p * A(1, -1, 1); vent(B, f"vent_l{i + 1}", p - A(0, .05, .22), dr, L, r, pl, pl, None if not i else "vent_l1")
        B.c[-1].part = B.c[-2].part = pl; B.c[-1].w = B.c[-2].w = pl
    sh = None
    for i, (pl, u, v, yaw, s) in enumerate((("plate_2", .60, .44, 2.3, .62), ("plate_3", .24, .40, .4, .58), ("plate_4", .66, .34, 1.2, .64), ("plate_4", .30, .36, 3.6, .56), ("plate_5", .56, .30, 5.2, .55), ("plate_1", .76, .42, 4.1, .58))):
        p, nn, _, _ = on(B.by(pl).surf, u, v); nn = nn if nn[2] > -.2 else -nn; rider(B, f"rider{i}", p - nn * .03, nn, yaw, s, pl, pl, sh); sh = sh or "rider0"
    leg(B, "leg_l1", [(1.25, 1.35, 2.10), (1.62, 2.20, 2.15), (2.15, 3.05, 2.75), (2.40, 3.48, .92), (2.72, 3.72, .20)], (.62, .58, .44, .275), pillar=1.0, thorns=.62, tn=(4, 6))
    leg(B, "leg_l2", [(-1.45, 1.35, 2.05), (-1.85, 2.18, 2.10), (-2.50, 3.02, 2.70), (-3.05, 3.45, .92), (-3.42, 3.68, .20)], (.62, .60, .45, .275), pillar=1.0, thorns=.62, tn=(4, 6))
    for nm in ("leg_l1", "leg_l2"):                               # armour over the thigh and shin
        for seg, jn, u, a, b, wd in (("_fem", "_b", .5, .34, .80, .95), ("_tib", "_c", .5, .10, .66, 1.05)):
            sf = B.by(nm + seg).surf; q0, n0, _, _ = on(sf, u, a); q1, n1, _, _ = on(sf, u, b); q2, n2, _, _ = on(sf, u, (a + b) / 2); R = .52 if seg == "_fem" else .42; ax = unit(q1 - q0)
            cd = lambda t, q0=q0, q1=q1, q2=q2, n2=n2: (q0 + (q1 - q0) * t[..., None] + n2 * (.10 * np.sin(np.pi * t))[..., None] - n2 * R * .70)
            B.add(nm + seg + "_guard", guard(cd, ax, n2, R * 1.02, R * wd * 1.0, 1.15, .075), "plate", nm + jn, [((0, .2, .42, .54, .6, .68, 1), 9), ((0, .3, .6, 1), 5), None], both=True, part=nm, dens=.8)
    sickle(B, (2.15, 1.05, 2.05), (2.70, 1.72, 1.72), (3.75, 2.15, 2.62), [(-.22, 0, .14), (.32, .08, .28), (1.02, .06, -.06), (1.42, -.12, -.85), (1.30, -.42, -1.65), (.72, -.75, -2.25)], .42, .34, .24, .40, teeth=7, tooth=1.25, tv=(.26, .74), hook=.85)
    head(B, [(2.72, 0, 2.82), (3.55, 0, 2.72), (4.18, 0, 2.18), (4.48, 0, 1.50)], curve([0, .12, .3, .5, .7, .88, 1], A(.70, .90, .93, .87, .70, .48, .31)), curve([0, .12, .3, .5, .7, .88, 1], A(.54, .72, .70, .60, .48, .35, .24)),
         [(.130, .62, .105), (.185, .52, .085), (.197, .70, .074)], dict(len=1.30, r=.25, gap=.36), dict(len=2.2, r=.042, u=.075, v=.80, dirs=[(.65, .35, .65), (.80, .45, -.1), (.6, .25, -.75)]), crest=.16)
    fl = B.by("flesh").surf; rn = np.random.default_rng(3); h0 = hairs(B, fl, "abd_b", None, [(.5 + x, v, rn.uniform(.6, 1.2)) for x in (.24, -.24, .30, -.30, .36, -.36) for v in (.88, .91, .94, .97)], .60, .014, name="ha", lean=.6)
    hairs(B, B.by("head").surf, "head", "head", [(.5 + x, v, rn.uniform(.6, 1.1)) for x in (.30, -.30, .34, -.34, .38, -.38) for v in (.55, .68, .80, .92)], .38, .011, name="hh", share=h0, lean=.35)
    finish.gore(B); B.finish = lambda atlas, size, root_: finish.write(B, atlas, size, root_, ACTS, 6.3, 4.5, {"load": "plate_3", "mouth": "head", "rider_1": "plate_2", "rider_2": "plate_3", "rider_3": "plate_4", "rider_4": "plate_5", "smoke_1": "plate_2", "smoke_2": "plate_3"}); return B

def guard(cd, ax, nn, r, hw, phi, thick):
    """A small shell over a limb."""
    side = np.cross(ax, nn); LIP = .6
    def f(U, V):
        b = U * 2 - 1; o = V <= LIP; a = np.where(o, V / LIP, (1 - V) / (1 - LIP)); t = np.where(o, 0., 1.); q = np.clip((1 - a) / .08, 0, 1); roll = np.sqrt(np.maximum(1 - (1 - q) ** 2, 0)); th = thick * ss(-.001, .10, a) * np.sqrt(np.maximum(1 - np.abs(b) ** 12, 0)); fi = b * phi * (.72 + .34 * a - .12 * np.cos(a * 7)); R = r * (.92 + .20 * ss(.3, 1, a) + .06 * np.exp(-np.abs(b) / .10)) - th * (.5 - .5 * roll) - t * th * roll; p = np.clip(a + .16 * np.exp(-np.abs(b) / .22) * ss(.4, 1, a), 0, 1.3)
        P = cd(p) + nn * (np.cos(fi) * R)[..., None] + side * (np.sin(fi) * R * hw / r)[..., None]; L = .9
        return P, dict(t=a, u=U, a=a, ab=np.abs(b), under=t, rim=np.minimum((1 - a) * L, (1 - np.abs(b)) * phi * r), fu=fi * r, fv=a * L)
    return Surf(f, False)

ACTS = {"Idle": dict(clip="idle"), "Walk": dict(clip="walk", speed=1.4), "Run": dict(clip="run", speed=2.8), "Strike": dict(clip="strike", others=["strike_b"]), "Flinch": dict(clip="flinch"), "Emerge": dict(clip="emerge"), "Work": dict(clip="work"), "Dead": dict(clip="die", hold=True, others=["die_b"])}
def clips(an, only): heavy.clips(an, only, heavy.BIER)
