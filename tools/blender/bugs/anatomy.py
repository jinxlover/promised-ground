"""The body parts every bug shares, with numbers for size and character. Each function adds components to a Bug."""
import numpy as np
from kit import *
from scipy import ndimage as ndi

class Bug:
    def __init__(s, name, S, fine=None):
        s.fine = fine; s.band = 2.05; s.name, s.S, s.rig, s.c, s.toes, s.tear = name, S, Rig(), [], {}, {}
    def by(s, n): return next(c for c in s.c if c.name == n)
    def add(s, name, surf, kind, w, lods, both=False, **k):
        if s.fine: lods = [None if l is None else (denser(l[0], s.fine[i][0]), max(4, round(((l[1] if np.isscalar(l[1]) else len(l[1])) - 1) * s.fine[i][1]) + 1)) for i, l in enumerate(lods)]
        if kind == "plate": k.setdefault("band", s.band)
        c = Comp(name, surf, kind, w, lods, **k); s.c.append(c)
        if both: s.c.append(c.mirrored(swap_lr))
        return c

def denser(rows, f):
    """More rows: splits the longest gaps, keeps every row there was."""
    r = list(np.linspace(0, 1, rows) if np.isscalar(rows) else rows); n = round((len(r) - 1) * f) + 1
    while len(r) < n: g = np.diff(r); i = int(np.argmax(g)); r.insert(i + 1, (r[i] + r[i + 1]) / 2)
    return tuple(r)

def on(surf, u, v, e=2e-3):
    """Point, outward normal, along-v and along-u directions of a surface."""
    u0 = min(u, 1 - e); v0 = min(v, 1 - e); P, _ = surf(np.array([[u0, u0 + e, u0]]), np.array([[v0, v0, v0 + e]])); a, b, c = P[0]
    du, dv = unit(b - a), unit(c - a); return a, unit(np.cross(du, dv)) * outdir(surf), dv, du

_od = {}
def outdir(surf):
    if id(surf) not in _od: _od[id(surf)] = (outward(Comp("x", surf, "", "", [])), surf)
    return _od[id(surf)][0]

T0, T1 = ((0.02, .34, .97), 4), ((0.02, .97), 4)        # a thorn in the game mesh
half = lambda pa, ch: (lambda Q: {pa: np.full(len(Q), .5), ch: np.full(len(Q), .5)})

def spikes(B, seg, w, part, rows, n, size, both, start=.15, end=.9, lean=.55, dens=.8, name="", share=None, kind="bone", lod1=False, rnd=.25, small=True):
    """Spikes along a limb segment, leaning towards its far end. rows: u positions round it."""
    r = np.random.default_rng(len(name) + n); k = 0
    for u in rows:
        for v in np.linspace(start, end, n):
            p, nn, dv, du = on(seg, u, v); s = size * (1 - rnd + 2 * rnd * r.random()) * (.75 + .5 * np.sin(np.pi * v)); d = unit(nn * (1 - lean) + dv * lean)
            nm = f"{name}s{k}"; B.add(nm, thorn(p, d, s, s * .17, bend=dv * .5, up=du), kind, w, [T1 if small else T0, T1 if lod1 else None, None], both=both, part=part, dens=dens, share=share)
            share = share or nm; k += 1
    return share

def root(B, name, p, q, r, w, both, lod=((0, .3, .7, 1), 7)):
    """Raw flesh on the body under a limb, seen when the limb is gone."""
    m = (p + q) / 2; rr = curve([0, .5, .85, 1], A(1.35, 1.15, 1.0, .7) * r); B.add(name, loft([p, m, q], rr, rr, caps=(0, .2)), "gore", w, [lod, None, None], both=both, dens=.7)

def leg(B, n, P, R, thorns=1.0, pillar=0.0, tn=(3, 5), parent="body"):
    """A walking leg. P = hip, end of the hip piece, knee, ankle, toe. R = radii of hip piece, thigh, shin, foot."""
    p0, p1, p2, p3, p4 = [A(*p) for p in P]; rc, rf, rt, ra = R; a, b, c, d = (n + x for x in ("_a", "_b", "_c", "_d")); rig = B.rig
    rig.add_lr(a, parent, p0); rig.add_lr(b, a, p1); rig.add_lr(c, b, p2); rig.add_lr(d, c, p3); B.toes[n] = p4; B.toes[swap_lr(n)] = p4 * A(1, -1, 1); k = dict(part=n, both=True); z = A(0, 0, 1); out = unit(A(0, p2[1] - p0[1], 0))
    e = unit(p1 - p0); cox = loft([p0 - e * rc * .6, (p0 + p1) / 2 + z * rc * .25, p1 + e * rc * .35], curve([0, .25, .6, .85, 1], A(.95, 1.15, 1.0, .85, .7) * rc), curve([0, .25, .6, .85, 1], A(1.1, 1.25, 1.0, .85, .7) * rc), caps=(.12, .12), keels=[(.12, .16, .05), (-.14, .14, .05)])
    B.add(n + "_cox", cox, "horn", a, [(5, 8), None, None], red=.5, **k)
    # thigh: muscle belly near the body, ridge on top, swollen knee with a collar
    f = unit(p2 - p1); side = unit(np.cross(f, z)); upn = np.cross(side, f); m = (p1 + p2) / 2 + upn * rf * (.55 - .2 * pillar)
    rr = A(.70, .95, 1.22, 1.06, .74, .62, .88, 1.22, 1.0); kn = [0, .10, .27, .48, .68, .80, .88, .95, 1]
    fem = loft([p1 - f * rf * .5, m, p2 + f * rf * .62], curve(kn, rr * rf * .82), curve(kn, rr * rf * 1.12), caps=(.05, .05), keels=[(0, .30, .035), (.20, .24, .045), (-.20, .24, .045), (.47, .16, .05)], power=1.7)
    B.add(n + "_fem", fem, "horn", b, [((0, .05, .16, .30, .48, .68, .80, .93, 1), 9), ((.02, .25, .75, .93), 5), ((.04, .94), 4)], red=.42, **k)
    # shin: elbow knob, thin waist, flared cuff over the foot
    g = unit(p3 - p2); sd = unit(np.cross(g, out + z * .3)); bow = np.cross(sd, g); m1, m2 = p2 + (p3 - p2) * .35 + bow * rt * .5, p2 + (p3 - p2) * .7 + bow * rt * .35
    kn = [0, .06, .16, .35, .62, .80, .90, .96, 1]; rr = mix(A(1.0, 1.35, 1.02, .70, .60, .66, 1.0, 1.28, .85), A(.95, 1.2, 1.1, 1.0, .98, 1.02, 1.22, 1.35, 1.0), pillar)
    tib = loft([p2 - g * rt * .4, m1, m2, p3 + g * rt * .5], curve(kn, rr * rt * .85), curve(kn, rr * rt * 1.1), up=out + z * .31, caps=(.05, .04), keels=[(0, .34, .04), (.25, .22, .05), (-.25, .22, .05), (.5, .24, .05)], power=1.65)
    B.add(n + "_tib", tib, "horn", c, [((0, .05, .14, .30, .55, .80, .93, 1), 8), ((.02, .12, .6, .96), 5), ((.05, .97), 4)], red=.12, **k)
    # foot: four knuckles, hooked claws, a heel spur
    h = unit(p4 - p3); nk = 4; kn = np.linspace(0, 1, nk * 3 + 1); rr = np.array([[.62, 1.0, 1.18][i % 3] for i in range(nk * 3 + 1)]) * np.linspace(1, .62, nk * 3 + 1) * ra; mid = (p3 + p4) / 2 + z * ra * (1.0 - .5 * pillar)
    tar = loft([p3 - h * ra * .3, mid, p4], curve(kn, rr), curve(kn, rr * .9), caps=(.05, .05), keels=[(0, .15, .07)])
    B.add(n + "_tar", tar, "horn", d, [((0, .06, .25, .33, .50, .58, .75, .94, 1), 6), ((.04, .5, .96), 4), ((.0, .97), 4)], red=.2, **k)
    fl = unit(h * A(1, 1, 0)); sdw = np.cross(z, fl); cl = None
    for i, s in enumerate((1, -1) if not pillar else (1, 0, -1)):
        L = ra * 4.6; q = p4 - h * ra * .5 + sdw * s * ra * .40; dd = unit(fl + sdw * s * .42 + z * .42); tipz = -z * ((q + dd * L * .95)[2] - ra * .06)
        cw = loft([q - dd * ra * .3, q + dd * L * .5 + z * ra * .55, q + dd * L * .95 + tipz], curve([0, .15, .5, 1], A(.60, .62, .42, .04) * ra), curve([0, .15, .5, 1], A(.75, .85, .55, .04) * ra), caps=(.05, .02))
        nm = f"{n}_claw{i}"; B.add(nm, cw, "bone", d, [((0, .08, .4, .97), 5), ((.02, .5, .97), 4), None], share=cl, **k); cl = cl or nm
    B.add(n + "_heel", thorn(p3 + (p4 - p3) * .18, unit(-fl * .6 - z * .65), ra * 2.6, ra * .5, bend=-z * .4, up=sdw), "bone", d, [T0, None, None], share=cl, **k)
    # wet red joints, weighted half and half
    for nm, pt, r, pa, ch, ax in (("j1", p1, rc * .80, a, b, e), ("j2", p2, rf * .78, b, c, f), ("j3", p3, rt * .74, c, d, g)):
        B.add(f"{n}_{nm}", ball(pt, (r * 1.15, r, r), frame(ax, out)), "joint", half(pa, ch), [(4, 7), None, None], share=f"{n}_j1" if nm != "j1" else None, **k)
    if thorns:
        s = spikes(B, tib, c, n, (.03,), tn[1], rt * 2.9 * thorns, True, .28, .90, name=n + "_t", lean=.5)
        spikes(B, tib, c, n, (.30,), 2, rt * 2.4 * thorns, True, .55, .86, name=n + "_o", lean=.6, share=s)
        if tn[0]: spikes(B, fem, b, n, (.12,), tn[0], rf * 1.5 * thorns, True, .30, .80, name=n + "_f", lean=.45, share=s)
        B.add(n + "_spur", thorn(p2 + upn * rf * .55 + f * rf * .1, unit(upn * .7 + f * .75), rf * 2.6 * thorns, rf * .46, bend=-upn * .35 + out * .1, up=side), "bone", b, [((0.02, .2, .5, .97), 5), T1, None], **k)
    B.tear[n] = rc
    root(B, n + "_root", p0 - e * rc * 1.5, p0 + e * rc * .42, rc * .95, parent, True)

def body(B, axis, knots, wide, top, bot, w, slits=(), lods=((17, 13), (9, 8), (4, 5)), scl=(.1, .95), segs=9, sag=.16):
    """The raw flesh body. axis: control points front to back; wide/top/bot radii at knots."""
    wd, tp, bt = curve(knots, wide), curve(knots, top), curve(knots, bot); base = loft(np.array(axis, float), wd, tp, caps=(0, 0)); C = base.at; L = base.length
    def f(U, V):
        e = 1e-3; T = unit(C(np.minimum(V + e, 1)) - C(np.maximum(V - e, 0))); Sd = unit(np.cross(T, A(0, 0, 1))); N = np.cross(Sd, T); th = (U - .5) * 2 * np.pi; c, s = np.cos(th), np.sin(th)
        x = np.clip(V / .05, 0, 1); cap = np.sqrt(np.maximum(1 - (1 - x) ** 2, 0)); x = np.clip((1 - V) / .04, 0, 1); cap = cap * np.sqrt(np.maximum(1 - (1 - x) ** 2, 0))
        seg = .97 + .045 * np.sqrt(np.abs(np.sin(V * np.pi * segs))); y = wd(V) * np.sign(s) * np.abs(s) ** .85 * cap * seg * (1 + sag * ss(.35, -.35, c) * ss(1.15, .4, -c)); z = np.where(c > 0, tp(V), bt(V)) * c * cap * seg
        P = C(V) + Sd * y[..., None] + N * z[..., None]; a = dict(t=V, u=U, fv=V * L, fu=(U - .5) * 2 * np.pi * wd(V)); sl = np.zeros_like(V); lip = np.zeros_like(V)
        for v0, ang, r in slits:
            for sg in (1, -1):
                dv = (V - v0) * L; du = (U - .5 - sg * ang) * np.pi * (wd(v0) + bt(v0)); q = np.sqrt((dv / (r * .30) - du / r * .5) ** 2 + (du / r) ** 2); sl = np.maximum(sl, ss(1.0, .62, q)); lip = np.maximum(lip, np.exp(-((q - 1.28) / .30) ** 2))
        a["slit"], a["lip"] = sl, lip; tile = (V * (segs + 2)) % 1; a["sclerite"] = ss(.34, .42, np.abs(U - .5)) * ss(.0, .08, tile) * ss(1., .86, tile) * ss(scl[0], scl[0] + .05, V) * ss(scl[1], scl[1] - .05, V)
        return P, a
    s = Surf(f); s.length = L; s.at = C; B.add("flesh", s, "flesh", w, list(lods)); return s

P0 = ((0, .12, .28, .42, .535, .60, .64, .78, 1), 13); P1 = ((.0, .25, .50, .6, .667, .833, 1), 7); P2 = ((0, .33, .595), 5)
def hood(B, n, joint, part, axis, s0, s1, W, H, lods=(P0, P1, P2), kind="plate", attr={}, **k):
    p = plate(axis, s0, s1, W, H, **k); B.add(n, p, kind, joint, list(lods), part=part, **attr); return p

def head(B, P, rs, ru, eyes, jaw, feel, lods=((0, .05, .12, .19, .30, .42, .50, .58, .66, .74, .84, .94, 1), 15), cowl=.16, crest=.10, grow=None, low=((7, 9), (4, 5))):
    """P: back, middle, snout. Wedge with brow ridges, six eyes, jaws, layered mouthparts, feelers.
    grow(U, V, P, attrs) -> (P, attrs): reshapes the head capsule itself (v0.1.6: the Tunnel bug's head shield, bier.py); eyes sit on the result. low: LOD1, LOD2."""
    P = [A(*p) for p in P]; L = sum(np.linalg.norm(P[i + 1] - P[i]) for i in range(len(P) - 1)); wr = float(rs(.5) + ru(.5)) / 2
    def shape(U, V):
        ab = np.abs(U - .5); k = 1 + crest * np.exp(-(ab / .028) ** 2) * ss(.05, .3, V) * ss(1., .75, V)
        k = k + .15 * np.exp(-((ab - .115 - .02 * V) / .032) ** 2) * ss(.12, .40, V) * ss(.88, .62, V)                                                  # brows over the eyes
        k = k + .12 * np.exp(-((ab - .27) / .05) ** 2) * ss(.25, .5, V) * ss(.95, .75, V) - .07 * np.exp(-((ab - .06) / .03) ** 2) * ss(.2, .5, V)       # cheek, furrow
        k = k + cowl * np.exp(-((V - .13) / .05) ** 2) * ss(.40, .25, ab) - .05 * np.exp(-((V - .25) / .04) ** 2)                                        # collar at the back
        for du, v0, r in eyes:
            q = np.sqrt(((ab - du) * 2 * np.pi * wr) ** 2 + ((V - v0) * L) ** 2) / r; k = k - .35 * r / wr * ss(1.5, .7, q) + .39 * r / wr * np.exp(-((q - 1.65) / .35) ** 2)
        return k * mix(1, .90, ss(.34, .38, ab))
    B.tear["head"] = float(rs(.12) + ru(.12)) * .42
    raw = loft(P, rs, ru, caps=(.04, .05), power=2.1, shape=shape)
    def marked(U, V):
        Q, a = raw.f(U, V); ab = np.abs(U - .5); a["pale"] = ss(.055, .02, np.abs(V - .115)) * ss(.42, .30, ab) * .9 + .35 * ss(.90, 1., V)
        a["suture"] = np.exp(-((ab - .035 - .05 * ss(.25, .7, V)) / .004) ** 2) * ss(.2, .28, V) * ss(.9, .8, V) + np.exp(-((V - .22 - .25 * (ab / .3) ** 2) / .006) ** 2) * ss(.40, .34, ab)
        return grow(U, V, Q, a) if grow else (Q, a)
    hd = Surf(marked); B.add("head", hd, "head", "head", [lods, *low], part="head", dens=1.5, ground=False)
    for i, (du, v0, r) in enumerate(eyes):
        p, nn, dv, _ = on(hd, .5 - du, v0); B.add(f"eye_l{i}", ball(p + nn * r * .10, (r, r, r * .85), frame(dv, nn)), "eye", "head", [(5, 8), (4, 5) if i == 0 else None, None], both=True, part="head", share="eye_l0" if i else None, dens=2.2)
    sn = P[-1]; fw = unit(P[-1] - P[-2]); dn = unit(A(0, 0, -1) + fw * fw[2]); lat = A(0, 1, 0); hh = float(ru(.95))
    J, r, gap, curl = jaw["len"], jaw["r"], jaw["gap"], jaw.get("curl", 1.0); jb = sn - fw * J * .30 + lat * gap + dn * hh * .35; B.rig.add_lr("jaw_l", "head", jb); kn = [0, .10, .25, .5, .75, 1]
    jw = loft([jb - fw * J * .12 - lat * gap * .2, jb + fw * J * .30 + lat * J * .30 * curl, jb + fw * J * .74 + lat * J * .16 * curl + dn * J * .16, jb + fw * J * .98 - lat * gap * .86 + dn * J * .34], curve(kn, A(1.1, 1.25, 1.0, .74, .48, .05) * r * .62), curve(kn, A(1.1, 1.35, 1.12, .9, .55, .05) * r), up=-dn, caps=(.06, .02), power=1.7, keels=[(0, .15, .05), (-.25, .18, .05)])
    B.add("jaw_l", jw, "bone", "jaw_l", [((0, .06, .16, .30, .45, .60, .75, .88, 1), 7), ((.03, .35, .7, .97), 4), None], both=True, part="head", dens=1.4); f0 = None
    for i, v in enumerate(jaw.get("teeth", (.34, .47, .60, .73))):
        pa, _, dv, _ = on(jw, .25, v); pb, _, _, _ = on(jw, .75, v); p = pa if pa[1] < pb[1] else pb; nm = f"jaw_l_t{i}"
        B.add(nm, thorn(p + lat * r * .15, unit(-lat + dv * .45), r * (1.5 - abs(v - .5)), r * .30, bend=dv * .6, up=dn), "bone", "jaw_l", [T0, T1 if i == 1 else None, None], both=True, part="head", share=f0); f0 = f0 or nm
    # layers of the mouth: lip plate, inner jaws, red throat, two short palps
    B.add("lip", loft([sn - fw * J * .22 - dn * hh * .25, sn + fw * J * .05, sn + fw * J * .16 + dn * J * .20], curve([0, .4, .8, 1], A(1.0, 1.1, .8, .45) * gap * .95), curve([0, .4, .8, 1], A(.8, .8, .5, .3) * hh * .5), caps=(.1, .06), keels=[(0, .3, .05), (.13, .2, .03), (-.13, .2, .03)]), "head", "head", [(4, 7), None, None], part="head", ground=False)
    B.add("throat", ball(sn - fw * J * .12 + dn * hh * .55, (J * .30, gap * 1.05, hh * .75), frame(fw)), "gore", "head", [(5, 8), (4, 5), None], part="head", dens=.9); m0 = None
    for i, (s, a) in enumerate(((.62, .55), (.42, .25))):
        b = sn - fw * J * .05 + lat * gap * a + dn * hh * (.55 + .28 * i); nm = f"maxl_l{i}"
        B.add(nm, loft([b, b + fw * J * .42 * s + lat * gap * .35 + dn * J * .12, b + fw * J * .54 * s - lat * gap * a * .7 + dn * J * .5 * s], curve([0, .3, 1], A(1, .9, .08) * r * .42), curve([0, .3, 1], A(1.1, 1., .08) * r * .5), caps=(.06, .03)), "bone", "head", [((.03, .5, .97), 4), None, None], both=True, part="head", share=m0); m0 = m0 or nm
    pb = sn - fw * J * .25 + lat * gap * .95 + dn * hh * .85; kn = np.linspace(0, 1, 10); B.rig.add_lr("palp_l", "head", pb); rr = curve(kn, np.array([1, .7, 1.1] * 3 + [.5]) * np.linspace(1, .6, 10) * r * .34)
    B.add("palp_l", loft([pb, pb + fw * J * .28 + lat * gap * .5 + dn * J * .20, pb + fw * J * .46 + dn * J * .56 + lat * gap * .1], rr, rr, caps=(.06, .06)), "horn", "palp_l", [(6, 5), None, None], both=True, part="head", red=.6, ground=False)
    if feel:
        q, nn, _, _ = on(hd, .5 - feel.get("u", .07), feel.get("v", .78)); Lf, r = feel["len"], feel["r"]; q = q - nn * r; d1, d2, d3 = [unit(A(*x)) for x in feel["dirs"]]; e1 = q + d1 * Lf * .45; e2 = e1 + d2 * Lf * .4; e3 = e2 + d3 * Lf * .35
        B.rig.add_lr("feel_l_a", "head", q); B.rig.add_lr("feel_l_b", "feel_l_a", e1); kn = np.linspace(0, 1, 13); k1 = np.array([1.1, .8, .95] * 4 + [1.0]); rr = curve(kn, k1 * np.linspace(1.2, .8, 13) * r)
        B.add("feel_l_a", loft([q, (q + e1) / 2 + A(0, 0, Lf * .03), e1 + d1 * (r * 2.5 + Lf * .012)], rr, rr, caps=(.03, .02)), "horn", "feel_l_a", [((0, .06, .35, .7, .98), 5), ((.02, .98), 4), None], both=True, part="head", red=.35, ground=False)
        rr = curve(kn, k1 * np.linspace(.85, .15, 13) * r); B.add("feel_l_b", loft([e1 - d2 * r, e1 + d2 * Lf * .2, e2, e3], rr, rr, caps=(.02, .02)), "horn", "feel_l_b", [((0, .18, .36, .54, .75, .98), 4), ((.02, .5, .98), 4), None], both=True, part="head", red=.35, ground=False)
    return hd

def hairs(B, surf, w, part, uv, size, r, both=False, name="h", share=None, kind="horn", lean=.5):
    """Bristles: single thin blades, LOD0 only."""
    for i, (u, v, s) in enumerate(uv):
        p, nn, dv, du = on(surf, u, v); d = unit(nn * (1 - lean) + dv * lean); L = size * s; nm = f"{name}{i}"; rr = curve([0, 1], A(1, .08) * r)
        B.add(nm, loft([p - d * r, p + d * L * .5 + nn * L * .06, p + d * L - A(0, 0, L * .12)], rr, rr, up=du, caps=(0, 0)), kind, w, [((0, 1), 4), None, None], both=both, part=part, share=share, dens=.4, red=.1, ground=False); share = share or nm
    return share

def upper(B, n, s0, s1, s2, rc, ru, kn_=True):
    """Shoulder and upper arm, shared by sickles and shields. Returns the arm surface and the directions along and up."""
    z = A(0, 0, 1); g = B.rig; g.add_lr(n + "_a", "body", s0); g.add_lr(n + "_b", n + "_a", s1); g.add_lr(n + "_c", n + "_b", s2); k = dict(both=True, part=n); e = unit(s1 - s0)
    B.add(n + "_cox", loft([s0 - e * rc * .6, (s0 + s1) / 2 + z * rc * .2, s1 + e * rc * .35], even(A(.95, 1.07, .95, .78) * rc), even(A(1.03, 1.2, 1.03, .78) * rc), caps=(.12, .12), keels=[(.1, .15, .05), (-.15, .15, .05)]), "horn", n + "_a", [(6, 9), None, None], red=.5, **k)
    f = unit(s2 - s1); sd = unit(np.cross(f, z)); up = np.cross(sd, f); kn = [0, .08, .26, .5, .72, .86, .94, 1]; rr = A(.65, .95, 1.25, 1.05, .78, .86, 1.15, .8)
    a = loft([s1 - f * ru * .6, (s1 + s2) / 2 + up * ru * .7, s2 + f * ru * .6], curve(kn, rr * .84 * ru), curve(kn, rr * 1.2 * ru), caps=(.05, .05), keels=[(0, .26, .04), (.22, .18, .05), (-.22, .18, .05)], power=1.7)
    B.add(n + "_upr", a, "horn", n + "_b", [((0, .05, .17, .33, .5, .72, .84, .94, 1), 9), ((.02, .25, .75, .95), 5), ((.04, .95), 4)], red=.35, **k)
    for nm, pt, r, pa, ch, ax in (("j1", s1, rc * .8, n + "_a", n + "_b", e), ("j2", s2, ru, n + "_b", n + "_c", f)): B.add(f"{n}_{nm}", ball(pt, (r * 1.15, r, r), frame(ax)), "joint", half(pa, ch), [(5, 7), None, None], **k)
    B.tear[n] = rc; root(B, n + "_root", s0 - e * rc * 1.4, s0 + e * rc * .35, rc * .95, "body", True); return a, f, up

def sickle(B, s0, s1, s2, bl, rc, ru, rs, rd, teeth=8, tooth=2.0, tv=(.22, .80), dens=1.3, hook=0.0):
    """A long curved blade folded down and forward: thick spine, thin toothed inner edge, pale worn tip. bl: points from the wrist s2."""
    n = "arm_l"; s0, s1, s2 = A(*s0), A(*s1), A(*s2); upr, f, up = upper(B, n, s0, s1, s2, rc, ru); k = dict(both=True, part=n); bl = [s2 + A(*p) for p in bl]
    kn = [0, .05, .14, .24, .38, .60, .82, 1]; side = curve(kn, A(.80, 1.25, .98, .72, .66, .54, .34, .04) * rs); deep = curve(kn, A(.80, 1.15, .84, .92, 1.10, .86, .52, .05) * rd)
    def edge(U, V): x = .5 - np.abs(U - .5); return 1 + .40 * np.exp(-(x / .05) ** 2) * ss(.12, .30, V) - .24 * np.exp(-((x - .30) / .07) ** 2) * ss(.15, .3, V) * ss(.95, .7, V) + .18 * np.exp(-((x - .5) / .05) ** 2)
    raw = loft(bl, side, deep, up=(.75, 0, .65), caps=(.04, .01), power=1.45, shape=edge)
    def withpale(U, V): P, a = raw.f(U, V); a["pale"] = np.clip(ss(.22, .95, V) * .85 + .28 * np.exp(-((.5 - np.abs(U - .5)) / .07) ** 2), 0, 1); return P, a
    bld = Surf(withpale); B.add(n + "_bld", bld, "bone", n + "_c", [((0, .045, .12, .20, .30, .42, .55, .68, .82, .92, 1), 9), ((.02, .12, .3, .5, .75, .99), 5), ((.03, .5, .99), 4)], dens=dens, **k); t0 = None
    for i, v in enumerate(np.linspace(*tv, teeth)):
        p, _, dv, du = on(bld, .0, v); d = unit(np.cross(dv, A(0, 1, 0))); d = d if d[0] < 0 else -d; s = rd * tooth * (1 - 1.1 * abs(v - .42)) * (1 if i % 2 else .60); nm = f"{n}_tooth{i}"
        B.add(nm, thorn(p - d * rd * .23, unit(d * .8 + dv * .62), s, s * .26, bend=dv * .6, flat=.5, up=dv), "bone", n + "_c", [T0, T1 if i % 3 == 1 else None, None], share=t0, **k); t0 = t0 or nm
    spikes(B, upr, n + "_b", n, (.04, .93), 4, ru * .9, True, .30, .85, name=n + "_u", lean=.4, share=t0)
    B.add(n + "_spur", thorn(on(bld, .5, .07)[0] - A(0, 0, .25) * ru, (-.35, .1, .9), ru * 2.2, ru * .4, bend=(.5, 0, 0), up=(0, 1, 0)), "bone", n + "_c", [((0.02, .2, .5, .97), 5), T1, None], **k)
    if hook:                                                      # a short thumb facing the blade
        p, _, dv, _ = on(bld, .0, .10); d = unit(np.cross(dv, A(0, 1, 0))); d = d if d[0] < 0 else -d
        B.add(n + "_thumb", loft([p, p + d * hook * .45 + dv * hook * .2, p + d * hook * .55 + dv * hook * .85], even(A(.30, .26, .16, .02) * hook), even(A(.34, .30, .18, .02) * hook), up=(0, 1, 0), caps=(.05, .02), power=1.6), "bone", n + "_c", [((0, .1, .3, .6, .98), 7), ((.02, .5, .98), 4), None], **k)
    return bld

def shield(B, s0, s1, s2, path, face, rc, ru, width, thick, teeth, tooth):
    """A digging shield: a broad curved slab of shell, horned at the top outer corner, ragged teeth along the inner lower edge."""
    n = "arm_l"; s0, s1, s2, face = A(*s0), A(*s1), A(*s2), unit(A(*face)); upr, f, up = upper(B, n, s0, s1, s2, rc, ru); k = dict(both=True, part=n); path = [A(*p) for p in path]; d = unit(path[-1] - path[0]); wd = unit(np.cross(face, d)); L = np.linalg.norm(path[-1] - path[0]); r = np.random.default_rng(8); jg = ndi.gaussian_filter1d(r.uniform(-1, 1, 90), .8)
    hw = curve([0, .05, .16, .34, .55, .76, .90, 1], A(.40, .78, .98, 1.02, .92, .66, .38, .04) * width); th = curve([0, .1, .4, .8, 1], A(.7, 1.05, 1.0, .75, .12) * thick)
    def shape(U, V):
        c = np.cos((U - .5) * 2 * np.pi); out, inn = np.clip(c, 0, 1) ** 3, np.clip(-c, 0, 1) ** 3; j = np.interp(V, np.linspace(0, 1, 90), jg)
        return 1 + out * (.52 * np.exp(-((V - .085) / .05) ** 2) - .10 * np.exp(-((V - .24) / .08) ** 2) + .05 * np.sin(V * 17) + .05 * j) + inn * (.10 * np.exp(-((V - .05) / .05) ** 2) - .30 * np.exp(-((V - .20) / .10) ** 2) + .16 * np.exp(-((V - .55) / .2) ** 2) - .05 * j)
    raw = loft(path, th, hw, up=wd, caps=(.035, .015), power=1.22, shape=shape); C = raw.at
    def bent(U, V):
        P, a = raw.f(U, V); Q = P - C(V); w = Q @ wd; nrm = Q @ face; x = w / width; ridge = .55 * thick * np.exp(-((x - .12 + .25 * (V - .5)) / .07) ** 2) * ss(.05, .2, V) * ss(1., .8, V) * (nrm > 0); lines = .16 * thick * np.sin((x * 2.2 + V * 5.5) * 5) * ss(.35, .8, np.abs(x)) * (nrm > 0)
        P = P + face * (-.34 * width * x ** 2 + ridge + lines - .05 * width * np.sin(V * np.pi))[..., None]
        a["rim"] = np.maximum((1 - np.abs(np.cos((U - .5) * 2 * np.pi)) ** .6) * hw(V) * 1.15, 0) * 1.0; a["rim"] = np.minimum(a["rim"], (1 - V) * L * .8 + .0); a["a"] = .25 + .4 * V; a["ab"] = np.full_like(V, .4) + .45 * ss(.5, 1, V); a["under"] = np.zeros_like(V); a["fu"] = w; a["fv"] = V * L; return P, a
    sh = Surf(bent); B.add(n + "_shield", sh, "plate", n + "_c", [((0, .03, .07, .11, .17, .26, .36, .48, .60, .72, .84, .93, 1), 15), ((0, .07, .18, .4, .65, .85, 1), 9), ((.0, .09, .5, 1), 5)], dens=1.1, **k); t0 = None
    for i, v in enumerate(np.linspace(.30, .93, teeth)):
        p, _, dv, _ = on(sh, .0, v); s = tooth * (.65 + .6 * np.sin(np.pi * (v - .2))) * (1 if i % 2 else .7); dd = unit(-wd + dv * .55); nm = f"{n}_tooth{i}"
        B.add(nm, thorn(p - dd * s * .2, dd, s, s * .24, bend=dv * .35, flat=.7, up=face), "bone", n + "_c", [T0, T1 if i % 2 else None, None], share=t0, **k); t0 = t0 or nm
    B.add(n + "_strut", loft([s2 - f * ru * .4, s2 + f * ru * .9 + up * ru * .1, C(.42) - face * (thick * .9 + width * .06)], even(A(1.0, 1.15, .9, .5) * ru), even(A(1.1, 1.2, .8, .5) * ru), caps=(.08, .05), power=1.7), "horn", n + "_c", [(6, 8), ((.02, .5, .97), 4), None], red=.4, **k)
    spikes(B, upr, n + "_b", n, (.04, .5), 4, ru * .8, True, .30, .85, name=n + "_u", lean=.4, share=t0); return sh
