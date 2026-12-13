"""Relief and colour of every material on a bug, one value per texel, from 3D noise and the piece's own coordinates.

relief(kind, P, at, S) -> (height in metres, masks)      before occlusion is measured
colour(kind, P, at, m, S, curve, ao) -> albedo (linear), roughness, shell mask
S = size of the bug against the Hurrier. Colours are linear. Shell is a neutral grey-brown so a look can tint it.
"""
import numpy as np
from kit import noise, fbm, ridged, cells, ss, mix, bump, F

def C(*v): return np.array(v, F)
SLATE, UMBER, SOOT, BONE, BONE2, EARTH, DUST = C(.058, .053, .055), C(.082, .054, .037), C(.017, .015, .015), C(.43, .34, .235), C(.20, .140, .090), C(.078, .050, .030), C(.165, .115, .072)
WINE, DEEP, PINK, FAT, VIOLET = C(.160, .012, .022), C(.030, .003, .008), C(.36, .070, .070), C(.50, .27, .17), C(.10, .016, .07)
HORN, HORN2 = C(.088, .058, .044), C(.034, .023, .020)
def A3(*v): return np.array(v, F)
def lerp(a, b, t): return a + (b - a) * t[..., None]
def st(P, x, y, z, s): return np.stack([P[..., 0] * x, P[..., 1] * y, P[..., 2] * z], -1).astype(F) / F(s)
def flow(at, along, round_, seed, s): return np.stack([at["fv"] * along / s, at["fu"] * round_ / s, np.full_like(at["fv"], seed * 7.7)], -1).astype(F)

PASTE, SACK = C(.30, .29, .27), C(.22, .185, .14)
SALVE = C(.33, .70, .03)                                       # v0.3.1: the Medbug's salve under clear skin (planet.json look.salve is its light)
EMBER, EMBER2 = C(.21, .070, .028), C(.12, .032, .014)              # v0.1.2 bugart: the Flame bug's resin belly                 # v0.1.2 bugart: the Builder bug's paste, dried grey, and its throat's fill
def paste(m, q, at, n):
    """Crusts of dried paste (attribute "paste": how much), thickest towards the far end and on the face it works with. Adds m["paste"], returns height."""
    k = at["paste"] * np.clip(ss(.10, .55, fbm(q * 13, 3, 91) + .40 * at.get("a", at.get("t", .5)) + .25 * at.get("under", 0) + .15 * n), 0, 1); m["paste"] = k
    return k * (.0030 + .0035 * ss(.2, .8, fbm(q * 42, 3, 92)))
def pasted(c, r, m, n2):
    k = m["paste"]; one = np.ones_like(k); g = PASTE * (1 + .30 * n2 - .25 * ss(.3, .9, k))[..., None]; return lerp(c, g * one[..., None], k * .95), mix(r, .88, k)

def sooted(c, r, how, q, at):
    """Black soot, thickest at the front and underneath (attribute "soot": how much)."""
    k = np.clip(how * ss(-.4, .5, fbm(q * 6, 3, 98) + .5 * (1 - np.asarray(at.get("a", at.get("t", .5)))) + .3 * np.asarray(at.get("under", 0))), 0, 1)
    return lerp(c, SOOT * .5 * np.ones_like(k)[..., None], k * .85), mix(r, .9, k)

# v0.3.10 (the Snuffer, GAME_BIBLE 8.55). Where the shell mask is 0 the game draws a bug's texture times this (crowd.frag: "raw wine red, not pink"), so what must be seen in its own
# colour there (salt, the clear bladders, green copper in the seams) is painted divided by it.
SOFT = C(.66, .50, .56)
def seen(*v): return np.minimum(C(*v) / SOFT, .97)
SALT, VERD, VERD2 = seen(.50, .49, .46), seen(.105, .200, .150), seen(.040, .075, .058)
AMBER, AMBER2, STRAW, STRAW2 = seen(.150, .060, .016), seen(.0060, .0026, .0015), seen(.40, .365, .260), seen(.085, .068, .036)      # thin edge, deep middle: brown resin, and pale greyish straw
WAX, WAX2, WAX3 = C(.56, .47, .345), C(.36, .255, .165), C(.16, .095, .062)
def verdigris(c, r, mask, at, deep, n, n2):
    """Copper in the shell showing green where it weathers: in the seams and grooves (deep 0..1), attribute "verd": how much. The mask goes with it, so the game leaves it green."""
    k = np.clip(np.asarray(at["verd"]) * ss(.30, .85, deep + .55 * n + .30 * n2), 0, 1); g = lerp(VERD2 * np.ones_like(k)[..., None], VERD * np.ones_like(k)[..., None], ss(-.35, .45, n2 + .5 * n)) * (1 + .25 * n2)[..., None]
    return lerp(c, g, k * .92), mix(r, .74, k), mask * (1 - k * .95)
def salt_crust(m, q, at, n):
    """Dried salt (attribute "salt", 0..1): specks at first, then streaks, then a crust that covers. Adds m["paste"], returns height."""
    f = .55 * fbm(q * 9, 4, 91) + .45 * fbm(q * 30, 3, 92) + .12 * n; sp = ss(.36, .12, cells(q * 34, 93)[0]) * .22; k = np.clip(ss(.52, .78, np.asarray(at["salt"]) * 1.02 + f + sp - .06), 0, 1); m["paste"] = k
    return k * (.0016 + .0032 * ss(.1, .8, fbm(q * 42, 3, 94) + .4))
def salted(c, r, mask, m, n2):
    """Dried wet salt: white crust (attribute "salt", laid as paste is)."""
    k = m["paste"]; g = SALT * (1 + .22 * n2 - .12 * ss(.3, .9, k))[..., None]; return lerp(c, g * np.ones_like(k)[..., None], k * .96), mix(r, .82, k), mask * (1 - k)

def relief(kind, P, at, S):
    P = P.astype(F); q = P / F(S); m = {}
    if kind == "plate":
        d = at["rim"] / S / at.get("band", 1.0); n = fbm(q * 9, 4, 1); n2 = fbm(q * 34, 3, 2)
        edge = ss(.034, .003, d + n * .030 + n2 * .010); m["edge"] = edge                                   # worn pale band, ragged
        f1, _ = cells(q * 30, 3); chip = ss(.50, .16, f1 + d * 14 + n2 * .3) * ss(.035, .0, d + n * .012); m["chip"] = chip       # bites out of the rim
        m['dent'] = fbm(flow(at, 5.5, 9, 7, S) + n[..., None] * .3, 2, 61)
        grow = np.sin(at["a"] * 46 + n * 5 + np.abs(at["u"] - .5) * 9) * ss(.95, .55, at["a"])                 # growth lines
        ribs = np.sin(at["fu"] / S * 135 + fbm(q * 6, 2, 9) * 4) * ss(.02, .30, at["a"]) * ss(.80, .45, at["a"]) * .5 + .5; m["ribs"] = ribs
        p1, _ = cells(q * 22, 7); sparse = ss(.15, .35, noise(q * 5, 8)); pit = ss(.30, .10, p1) * sparse; m["pit"] = pit
        s1 = ridged(flow(at, 1.6, 70, 1, S) + n[..., None] * .12, 1, 4); s2 = ridged(flow(at, 26, 6, 2, S) + n[..., None] * .10, 1, 5)
        scr = ss(.955, .995, s1) * ss(-.05, .35, noise(q * 7, 11)) + ss(.965, .995, s2) * ss(.05, .4, noise(q * 6, 12)); m["scr"] = np.clip(scr, 0, 1)
        ck = ridged(np.stack([at["fu"] * 13 / S + n * .9, at["fv"] * 4.5 / S + n2 * .25, np.zeros_like(d)], -1), 1, 21); crack = ss(.978, .998, ck) * ss(.10, .02, d + n * .05) * ss(-.1, .25, noise(q * 8, 23)); m["crack"] = crack
        mud = ss(.02, .42, fbm(q * 5.5, 4, 31) + ss(.45, .0, at["a"]) * .50 + ss(.55, 1., at["ab"]) * .38 - ss(.5, 1, at["a"]) * .22); m["mud"] = mud * (1 - edge * .6) * (1 - at["under"])
        crust = fbm(q * 48, 3, 33); m["crust"] = crust
        if "earth" in at: m["mud"] = np.maximum(m["mud"], at["earth"] * ss(.30, .75, (1 - ribs) * .7 + crust * .5 + n * .4) * (1 - edge * .5) * (1 - at["under"]))   # v0.3.3 (v033-pit): soil caked in the grooves (the Lych's lid)
        go = ridged(np.stack([at['fu'] * 3.1 / S + n * .5, at['fv'] * 1.3 / S + n2 * .1, np.full_like(d, 4.)], -1), 1, 71); gouge = ss(.972, .998, go) * ss(.10, .30, noise(q * 3.5, 72)); m['gouge'] = gouge
        h = -.0055 * gouge + .0030 * n + .0007 * n2 + .0007 * grow + .0011 * ribs + .0030 * ss(.0, .35, edge) - .0055 * chip + .0065 * m['dent'] - .0022 * pit - .0012 * m["scr"] - .0038 * crack + m["mud"] * (.0016 + .0022 * crust)
        rough_in = at["under"] * (.0035 * ridged(flow(at, 5, 26, 5, S), 2, 41)); h = h * (1 - .5 * at["under"]) + rough_in
        if "paste" in at: h = h + paste(m, q, at, n)
        if "salt" in at: h = h + salt_crust(m, q, at, n)
        return h * S, m
    if kind in ("horn", "head"):
        n = fbm(q * 14, 4, 1); n2 = fbm(q * 60, 3, 2)
        fib = fbm(flow(at, 5, 60, 3, S) + n[..., None] * .5, 3, 6); m["fib"] = fib
        p1, _ = cells(q * 34, 7); pit = ss(.28, .10, p1) * ss(.10, .35, noise(q * 9, 8)); m["pit"] = pit
        scr = ss(.95, .99, ridged(flow(at, 4, 60, 2, S) + n[..., None] * .15, 1, 5)) * ss(.05, .35, noise(q * 11, 12)); m["scr"] = scr
        mud = ss(.05, .45, fbm(q * 9, 4, 31) + (ss(.30, .0, P[..., 2] / S) * .75 if at.get("ground", True) else 0)); m["mud"] = mud; crust = fbm(q * 70, 3, 33); m["crust"] = crust
        wart = ss(.45, .12, cells(q * 46, 17)[0]) * ss(.0, .3, noise(q * 8, 18)); m["wart"] = wart
        k = 1.0 if kind == "horn" else 1.2
        sut = at.get('suture', 0); pz = paste(m, q, at, n) if "paste" in at else salt_crust(m, q, at, n) if "salt" in at else 0; return (pz - .0045 * sut + .0018 * n + .0005 * n2 + .0012 * fib - .0016 * pit - .0009 * scr + .0013 * wart + mud * (.0008 + .0013 * crust)) * S * k, m
    if kind == "bone":
        n = fbm(q * 20, 4, 1); fib = fbm(flow(at, 6, 75, 3, S) + n[..., None] * .4, 3, 6); m["fib"] = fib
        p1, _ = cells(q * 70, 7); pit = ss(.30, .1, p1) * ss(.0, .3, noise(q * 13, 8)); m["pit"] = pit
        scr = ss(.94, .99, ridged(flow(at, 5, 55, 2, S) + n[..., None] * .15, 1, 5)) * ss(-.1, .3, noise(q * 16, 12)); m["scr"] = scr
        return (.0014 * n + .0012 * fib - .0011 * pit - .0008 * scr) * S, m
    if kind == "flesh":
        w = fbm(q * 5, 3, 1); w2 = fbm(q * 12, 3, 5); side = at.get("belly", 0)
        L, R = at["fv"] / S, at["fu"] / S
        # bands of muscle: long bundles running back and down, split into strands
        a = np.stack([L * 5.0 + np.abs(R) * 5.5 + w * 1.3, R * 1.2 + w2 * .5, np.full_like(L, 3.)], -1); band = ridged(a, 2, 7); band = ss(.45, .98, band)
        s = np.stack([L * 34 + np.abs(R) * 37 + w * 8 + w2 * 3, R * 5 + w * 2, np.full_like(L, 9.)], -1); strand = ridged(s, 2, 8)
        fold = ridged(np.stack([L * 11 + w * 1.4, R * 1.5 + w2, np.full_like(L, 5.)], -1), 1, 15); fold = ss(.80, .99, fold)
        vein = ss(.94, .995, ridged(q * 16 + w2[..., None] * .8, 1, 19)); m.update(band=band, strand=strand, fold=fold, vein=vein)
        blob = ss(.6, .1, cells(q * 26 + w2[..., None], 23)[0]); m["blob"] = blob
        h = .013 * band + .0034 * strand - .010 * fold + .0018 * vein + .0022 * blob * (1 - band) + .003 * w2
        if "slit" in at:
            sl = at["slit"]; m["slit"] = sl; m["lip"] = at["lip"]; h = h * (1 - .75 * np.clip(sl + at["lip"], 0, 1)) + .011 * at["lip"] - .020 * sl
        if "sclerite" in at: k = at["sclerite"]; k = ss(.35, .6, k + w2 * .35); m["scl"] = k; h = mix(h, .009 + .0012 * fbm(q * 40, 3, 4), k)
        if "sac" in at: m["sac"] = np.full_like(w, at["sac"]); h = h * (1 - .8 * at["sac"]) + at["sac"] * .0015 * w2        # stretched thin and smooth
        return h * S, m
    if kind == "gore":
        w = fbm(q * 9, 4, 1); s = ridged(q * 22 + w[..., None] * 1.5, 3, 4); b = ss(.6, .12, cells(q * 19 + w[..., None] * .6, 9)[0]); m.update(strand=s, blob=b, w=w)
        return (.014 * w + .009 * s + .010 * b) * S, m
    if kind == "joint":
        w = fbm(q * 12, 3, 1); ring = np.sin(at["t"] * 44 + w * 4) * .5 + .5; m["ring"] = ring; m["w"] = w; s = ridged(flow(at, 8, 70, 4, S) + w[..., None], 2, 5); m["strand"] = s
        return (.0035 * ring + .0016 * s + .002 * w) * S, m
    if kind == "eye": return np.zeros(P.shape[:2], F), m
    if kind == "wax":                                          # v0.3.10: a Snuffer's stalk (dart.py): grown in rings, long fibres, a few pits; split edges ragged
        n = fbm(q * 7, 4, 101); n2 = fbm(q * 38, 3, 102); fib = fbm(flow(at, 3.0, 60, 4, S) + n[..., None] * .5, 4, 103); ring = np.sin(at["fv"] / S * 95 + n * 2.6) * .5 + .5; big = ss(.86, .99, np.sin(at["fv"] / S * 17.5 + n * .9) * .5 + .5)
        p1, _ = cells(q * 30, 104); pit = ss(.24, .08, p1) * ss(.05, .35, noise(q * 7, 105)); tip = np.clip(np.asarray(at.get("tip", 0)) * np.ones_like(n), 0, 1); red = np.clip(np.asarray(at.get("red", 0)) * np.ones_like(n), 0, 1)
        ck = ss(.962, .995, ridged(np.stack([at["fu"] * 16 / S + n * .6, at["fv"] * 2.2 / S + n2 * .2, np.full_like(n, 2.)], -1), 1, 106)) * ss(-.1, .3, noise(q * 5, 107)); m.update(n=n, n2=n2, fib=fib, ring=ring, big=big, pit=pit, crack=ck)
        h = .0016 * n + .0005 * n2 + .0011 * fib + .0009 * ring * (1 - tip) - .0034 * big * (1 - tip * .6) - .0016 * pit - .0020 * ck + .0022 * red * ridged(flow(at, 7, 60, 5, S), 2, 108) + .0016 * tip * n2
        if "salt" in at: h = h + salt_crust(m, q, at, n)
        return h * S, m
    if kind == "salt":                                         # v0.3.10: a patch of wet salt paste with spores in it, drying: crusts, curled plates, small pits
        n = fbm(q * 5, 4, 111); n2 = fbm(q * 26, 4, 112); f1, f2 = cells(q * 11 + n[..., None] * .5, 113); m.update(n=n, n2=n2, seam=ss(.09, .01, f2), cell=f1); return (.022 * n + .010 * n2 - .005 * m["seam"] * ss(-.1, .3, n)) * S * at.get("calm", 1), m
    if kind == "turf":                                         # v0.3.3 (v033-hill): the Hill bug's living mat (GAME_BIBLE 8.42): soft knobbly fungus, short curled fronds, caps, sods of earth
        n = fbm(q * 6, 4, 81); n2 = fbm(q * 24, 3, 82); c1, _ = cells(q * 14, 83); tuft = ss(.35, .05, c1); m.update(n=n, n2=n2, tuft=tuft)
        return (.016 * n + .005 * n2 + .009 * tuft * (1 - np.clip(np.asarray(at.get("cap", 0)), 0, 1))) * S, m
    raise KeyError(kind)

def colour(kind, P, at, m, S, cv, ao):
    """cv: how convex the fine surface is (-1 groove .. 1 ridge), ao 0..1."""
    q = P.astype(F) / F(S); one = np.ones(P.shape[:2], F); wear = np.clip(cv, 0, 1); pit_ = np.clip(-cv, 0, 1); occ = 1 - ao
    if kind == "plate":
        n = fbm(q * 4.2, 4, 51); n2 = fbm(q * 19, 4, 52); streak = fbm(flow(at, 2.0, 34, 5, S) + n[..., None], 4, 53); fine = fbm(flow(at, 8, 160, 5, S), 2, 54)
        c = lerp(SLATE * one[..., None], UMBER * one[..., None], ss(-.25, .35, n + streak * .35)); c = lerp(c, SOOT * one[..., None], ss(.02, .45, fbm(q * 7, 3, 55) + streak * .5) * .75)
        c = c * (1 + .55 * streak + .28 * fine + .22 * n2)[..., None]; c = lerp(c, SOOT * one[..., None], ss(.0, .7, 1 - m["ribs"]) * .30 * ss(.75, .4, at["a"]))
        bone = lerp(BONE2 * one[..., None], BONE * one[..., None], ss(-.3, .35, n2 + fine * .6)) * (1 + .25 * fine)[..., None]
        e = np.clip(ss(.10, .62, m["edge"]) * .97, 0, 1); c = lerp(c, HORN2 * one[..., None], ss(.0, .25, m["edge"]) * .55); c = lerp(c, bone, e)
        c = lerp(c, BONE2 * one[..., None], np.clip(m["scr"] * .65 + ss(.35, .9, wear) * .55, 0, 1) * (1 - e)); c = lerp(c, BONE * 1.1 * one[..., None], m["chip"] * .7)
        c = lerp(c, SOOT * .6 * one[..., None], np.clip(m["gouge"] * .8 + m["crack"] * .95 + m["pit"] * .75 + pit_ * .5, 0, 1))
        stain = ss(.1, .5, fbm(q * 13, 3, 57)) * e; c = lerp(c, HORN * one[..., None], stain * .55)
        mud = np.clip(m["mud"] * ss(-.45, .25, m["crust"] + m["mud"] * .6) + occ * .55 * (1 - at["under"]), 0, 1); dirt = lerp(EARTH * one[..., None], DUST * one[..., None], ss(-.2, .5, m["crust"] + n2 * .5) * .65)
        c = lerp(c, dirt, mud * .86); u = at["under"]
        inner = lerp(DEEP * 1.6 * one[..., None], C(.20, .075, .060) * one[..., None], ss(-.3, .5, fbm(flow(at, 4, 25, 5, S), 3, 41))); c = lerp(c, inner, ss(.3, .9, u) * ss(.02, .10, at["rim"] / S + n2 * .02))
        r = .44 + .10 * n2 + .13 * streak - .06 * wear; r = mix(r, .62, e); r = mix(r, .50, m["scr"]); r = mix(r, .93, mud); r = mix(r, .38, ss(.3, .9, u))
        if "paste" in m: c, r = pasted(c, r, m, n2)
        if "soot" in at: c, r = sooted(c, r, at["soot"], q, at)
        if "verd" in at or "salt" in at:                       # v0.3.10: the Snuffer's copper and salt
            mk = np.clip((1 - e * .80) * (1 - mud * .35) * (1 - ss(.3, .9, u) * ss(.02, .10, at["rim"] / S)), 0, 1)
            if "verd" in at: c, r, mk = verdigris(c, r, mk, at, (1 - m["ribs"]) * .22 * ss(.05, .3, at["a"]) + pit_ * .75 + m["crack"] * .5 + 1.05 * ss(.0, .10, m["edge"]) * ss(.42, .14, m["edge"]) + m["pit"] * .3 - u, n, n2)
            if "salt" in at: c, r, mk = salted(c, r, mk, m, n2)
            return c, r, mk
        return c, r, np.clip((1 - e * .80) * (1 - mud * .35) * (1 - ss(.3, .9, u) * ss(.02, .10, at["rim"] / S)), 0, 1)
    if kind in ("horn", "head"):
        n = fbm(q * 8, 4, 51); n2 = fbm(q * 40, 3, 52); red = at.get("red", .25)
        if kind == "head": c = lerp(SLATE * 1.05 * one[..., None], UMBER * 1.05 * one[..., None], ss(-.3, .35, n))
        else: c = lerp(HORN2 * one[..., None], HORN * one[..., None], ss(-.35, .4, n + m["fib"] * .5)); c = lerp(c, C(.085, .018, .016) * one[..., None], np.clip(red + n * .4, 0, 1) * one)
        c = c * (1 + .45 * m["fib"] + .25 * n2)[..., None]; tip = np.clip(at.get("pale", 0) * one + n * .25 * (at.get("pale", 0) > .02), 0, 1)
        c = lerp(c, lerp(BONE2 * one[..., None], BONE * one[..., None], ss(-.3, .3, n2)), tip); c = lerp(c, BONE2 * 1.15 * one[..., None], np.clip(ss(.25, .9, wear) * .75 + m["scr"] * .6 + m["wart"] * .18, 0, 1))
        c = lerp(c, SOOT * .5 * one[..., None], np.clip(m["pit"] * .7 + pit_ * .6 + at.get('suture', 0) * .8, 0, 1)); mud = np.clip(m["mud"] * ss(-.5, .2, m["crust"] + m["mud"] * .4) * .8 + occ * .45, 0, 1)
        c = lerp(c, lerp(EARTH * one[..., None], DUST * one[..., None], ss(-.2, .5, m["crust"]) * .6), mud * .85); r = mix(.46 + .1 * n2 + .12 * m["fib"], .93, mud); r = mix(r, .55, tip)
        if "paste" in m: c, r = pasted(c, r, m, n2)
        if "soot" in at: c, r = sooted(c, r, at["soot"], q, at)
        if "steel" in at:                                      # v0.1.6 (GAME_BIBLE 8.26): iron fed into a cutting edge: black-red, rust in the grooves, scraped bright where it cuts
            k = np.clip(at["steel"] * ss(-.5, .05, n + m["fib"] * .4 + at["steel"] * .5), 0, 1); iron = lerp(C(.050, .026, .022) * one[..., None], C(.16, .060, .030) * one[..., None], np.clip(pit_ * .8 + m["pit"] * .6 + occ * .5, 0, 1))
            c = lerp(c, iron * (1 + .35 * m["fib"])[..., None], k * .85); bright = k * np.clip(ss(.15, .7, wear) * .7 + m["scr"] * .8 + ss(.5, .95, at["steel"]) * .45, 0, 1) * (1 - mud * .7)
            c = lerp(c, C(.36, .345, .32) * (1 + .3 * n2)[..., None], bright); r = mix(r, .36, k); r = mix(r, .24, bright)
        if "verd" in at or "salt" in at or "dry" in at:        # v0.3.10: the Snuffer's copper, salt, and its dry dark heat pits (attribute "dry")
            mk = np.clip((1 - tip * .7) * (1 - mud * .3) * (1 - np.clip(red * .5, 0, 1)), 0, 1) * one
            if "verd" in at: c, r, mk = verdigris(c, r, mk, at, pit_ * .8 + m["pit"] * .5 + np.asarray(at.get("seam", 0)) * 1.1 + np.asarray(at.get("suture", 0)) * .5, n, n2)
            if "salt" in at: c, r, mk = salted(c, r, mk, m, n2)
            if "dry" in at: k = np.clip(np.asarray(at["dry"]), 0, 1); c = lerp(c, C(.004, .003, .004) * one[..., None], k * .98); r = mix(r, .97, k); mk = mk * (1 - k)
            return c, r, mk
        return c, r, np.clip((1 - tip * .7) * (1 - mud * .3) * (1 - np.clip(red * .5, 0, 1)), 0, 1)
    if kind == "bone":
        n = fbm(q * 11, 4, 51); t = np.clip(at.get("pale", at["t"]) + n * .20 + m["fib"] * .06, 0, 1); c = lerp(HORN2 * .8 * one[..., None], HORN * one[..., None], ss(.0, .45, t)); c = lerp(c, BONE2 * one[..., None], ss(.42, .8, t)); c = lerp(c, BONE * one[..., None], ss(.75, 1.05, t))
        c = c * (1 + .26 * m["fib"])[..., None]; c = lerp(c, HORN2 * one[..., None], np.clip(m["pit"] * .7 + m["scr"] * .5 + pit_ * .5, 0, 1)); c = lerp(c, BONE * one[..., None], ss(.3, .9, wear) * .5)
        st_ = at.get("steel", 0); c = lerp(c, C(.47, .46, .44) * (1 + .5 * m["fib"] - .5 * m["scr"])[..., None], np.clip(st_ * ss(-.45, .0, n + m["fib"] * .4 + st_ * .4), 0, 1) if np.ndim(st_) else np.zeros_like(one))
        blood = ss(.10, .45, fbm(flow(at, 9, 50, 8, S), 3, 58) + at.get("bloody", -.35)); c = lerp(c, C(.10, .012, .02) * one[..., None], blood * .6); c = lerp(c, EARTH * one[..., None], np.clip(occ * .7, 0, 1) * .8)
        return c, mix(mix(.33 + .10 * m["fib"], .24 + .25 * m["scr"], st_), .22, blood), .25 * (1 - t)
    if kind in ("flesh", "gore"):
        n = fbm(q * 8, 4, 51); s = m["strand"]; ridge = m.get("band", ss(-.3, .5, m.get("w", n)))
        c = lerp(DEEP * one[..., None], WINE * one[..., None], ss(.15, .75, ridge * .65 + s * .45)); c = lerp(c, PINK * one[..., None], ss(.72, 1.0, s) * ss(.35, .9, ridge) * .50 + wear * .30); c = lerp(c, FAT * one[..., None], ss(.30, .65, n + m["blob"] * .2) * .22)
        c = lerp(c, VIOLET * one[..., None], ss(.05, .5, fbm(q * 6, 3, 59)) * .45); c = lerp(c, DEEP * one[..., None], np.clip(pit_ * .9 + occ * .75, 0, 1))
        if "vein" in m: c = lerp(c, VIOLET * .6 * one[..., None], m["vein"] * .6); c = lerp(c, DEEP * .5 * one[..., None], m["fold"] * .75)
        r = .27 + .12 * n + .20 * (1 - s); mask = np.zeros_like(one)
        if "slit" in m: c = lerp(c, HORN * 1.5 * one[..., None], np.clip(m["lip"], 0, 1) * .85); c = lerp(c, DEEP * .25 * one[..., None], m["slit"]); r = mix(r, .45, np.clip(m["lip"], 0, 1))
        if "scl" in m:
            h = lerp(HORN2 * 1.1 * one[..., None], HORN * 1.15 * one[..., None], ss(-.3, .4, n)) * (1 + .4 * fbm(q * 45, 3, 4))[..., None]; h = lerp(h, EARTH * one[..., None], ss(-.1, .4, n) * .6); c = lerp(c, h, m["scl"]); r = mix(r, .62, m["scl"]); mask = m["scl"] * .7
        d = ss(.15, .5, fbm(q * 10, 4, 60)) * (.22 if kind == "flesh" else 0); c = lerp(c, EARTH * .8 * one[..., None], d); r = mix(r, .75, d)
        if "ember" in at:                                      # the Flame bug's belly: stretched thin over resin and heat, amber-red where it is thinnest
            k = at["ember"] * ss(-.2, .6, fbm(q * 5, 3, 96) + .4 * (m.get("band", ss(-.3, .5, n)) if "band" in m else 0)); hot = lerp(EMBER * one[..., None], EMBER2 * one[..., None], ss(-.3, .6, fbm(q * 14, 3, 97)))
            c = lerp(c, hot, k * .75); r = mix(r, .22, k)
        if "sac" in m:                                         # the Builder's throat: a thin wet skin, and the grey-brown paste inside showing through it
            k = m["sac"]; inside = lerp(SACK * one[..., None], PASTE * .55 * one[..., None], ss(-.3, .5, fbm(q * 7, 3, 93))) * (1 + .25 * fbm(q * 24, 3, 94))[..., None]
            if "salve" in at:                                  # v0.3.1: the Medbug's crop, spout lip and pads: neon green leaning yellow through clear skin, darker where it is deep
                sv = np.broadcast_to(np.asarray(at["salve"], F), one.shape); deep = ss(-.4, .6, fbm(q * 6, 3, 98)); salve = lerp(SALVE * .45 * one[..., None], SALVE * one[..., None], deep) * (1 + .18 * fbm(q * 20, 3, 99))[..., None]
                inside = lerp(inside, salve, sv)
            if "amber" in at:                                  # v0.3.10: the Snuffer's two liquids in clear skins (amber 1 dark, 0 pale straw), with a level: full below it, thin and bright above (attribute "level", -1 bottom .. 1 top)
                am = np.clip(np.asarray(at["amber"]) * one, 0, 1); core = np.clip(np.asarray(at.get("core", .5)) * one + .16 * fbm(q * 9, 3, 99), 0, 1); wr = fbm(q * 30, 3, 114)
                thin = lerp(STRAW * one[..., None], AMBER * one[..., None], am); deep = lerp(STRAW2 * one[..., None], AMBER2 * one[..., None], am); inside = lerp(thin, deep, ss(.08, .70, core)) * (1 + .30 * wr)[..., None]
                swirl = ss(.2, .7, ridged(q * A3(7, 7, 13) + wr[..., None] * .4, 2, 98)); inside = lerp(inside, thin, swirl * .22)      # slow streaks in it
                if "level" in at:                              # hanging: full below the level; above it only a slack skin, dull, with what ran down it; dregs at the bottom
                    lv = np.asarray(at["level"]) + .05 * fbm(q * 5, 2, 98); full = ss(.335, .265, lv); film = thin * .35 + seen(.062, .052, .038) * one[..., None]; film = lerp(film, seen(.030, .019, .013) * one[..., None], ss(.30, .90, core) * .80); film = lerp(film, thin, ss(.1, .6, fbm(q * 13, 3, 97)) * .5); inside = lerp(film, inside, full)
                    dregs = ss(-.15, -.65, lv + .25 * fbm(q * 8, 3, 96)); inside = lerp(inside, C(.030, .017, .012) * one[..., None], dregs * .75); inside = lerp(inside, np.minimum(thin * 1.5, .9), np.exp(-((lv - .30) / .028) ** 2) * .85); inside = lerp(inside, np.minimum(thin * 1.3, .9), ss(.12, .04, cells(q * 40, 117)[0]) * ss(.0, .25, lv) * ss(.33, .28, lv) * .5)
                vein = ss(.86, .965, ridged(q * 8 + wr[..., None] * .25, 2, 95)) * (.35 + .65 * np.asarray(at.get("neck", .4))); inside = lerp(inside, C(.085, .016, .020) * one[..., None], vein * .75); inside = lerp(inside, WINE * one[..., None], ss(.72, 1., np.asarray(at.get("neck", 0)) * one + .2 * wr) * .85)   # fine red vessels, thicker where it hangs on
                c = inside * (1 - .55 * occ)[..., None]; return c, np.clip(.27 + .16 * wr + .22 * vein, .12, .6), mask * 0
            veins = ss(.93, .99, ridged(q * 9, 2, 95)); inside = lerp(inside, VIOLET * .8 * one[..., None], veins * .6); c = lerp(c, inside, k * .9); r = mix(r, .16, k); mask = mix(mask, .35, k)
        return c, r, mask
    if kind == "joint":
        c = lerp(DEEP * one[..., None], WINE * .55 * one[..., None], ss(.2, 1, m["ring"] * .6 + m["strand"] * .4)); c = lerp(c, PINK * .6 * one[..., None], ss(.8, 1, m["strand"]) * .25 + wear * .15); c = lerp(c, DEEP * one[..., None], np.clip(pit_ + occ * .8, 0, 1)); return c, .33 + .2 * (1 - m["ring"]), np.zeros_like(one)
    if kind == "turf":                                         # v0.3.3 (v033-hill): planet.json look fungusMat, fungusFlesh, fungusCap (the living ground's own colours, greyed by its own soil; no green on this planet)
        MAT, FL, CAP = C(.15, .115, .19) * .62 + C(.05, .05, .05), C(.22, .14, .13) * .8, C(.24, .20, .30) * .85; n, n2 = m["n"], m["n2"]; cap = np.clip(at.get("cap", 0) * one, 0, 1); soil = np.clip(at.get("soil", 0) * one, 0, 1)
        flesh = np.clip(at.get("flesh", 0) * one + ss(.55, .95, n2) * .25, 0, 1); c = lerp(MAT * one[..., None], MAT * .62 * one[..., None], ss(-.3, .4, n)) * (1 + .35 * n2)[..., None]
        c = lerp(c, FL * one[..., None], flesh); c = lerp(c, CAP * (1 + .25 * n2)[..., None], cap); dirt = lerp(EARTH * one[..., None], DUST * one[..., None], ss(-.2, .5, n2) * .6)
        c = lerp(c, dirt, np.clip(soil * ss(-.2, .3, n + .3) + occ * .45 * (1 - cap) + ss(.25, .65, fbm(q * 9, 3, 84)) * .20 * (1 - cap), 0, 1)); c = lerp(c, DEEP * one[..., None], m["tuft"] * .22 * (1 - cap))
        return c, .80 - .28 * cap + .08 * n2 - .1 * flesh, np.zeros_like(one)
    if kind == "wax":                                          # v0.3.10: pale and dry as a candle, darker in the rings; the tip dark copper brown going green; wet red where it was grown and down the strips that turn the fins
        n, n2, fib = m["n"], m["n2"], m["fib"]; tip = np.clip(np.asarray(at.get("tip", 0)) * one + .22 * (n + .5 * n2) * (np.asarray(at.get("tip", 0)) > .02), 0, 1); red = np.clip(np.asarray(at.get("red", 0)) * one, 0, 1); red = np.clip(red + .35 * (n + fib * .6) * (red > .02), 0, 1)
        c = lerp(WAX2 * one[..., None], WAX * one[..., None], ss(-.42, .22, n + .55 * fib)) * (1 + .16 * fib + .10 * n2)[..., None]; c = lerp(c, WAX2 * one[..., None], (1 - m["ring"]) * .22); c = lerp(c, WAX3 * one[..., None], np.clip(m["big"] * .36 + m["pit"] * .7 + m["crack"] * .8 + pit_ * .45, 0, 1)); c = lerp(c, WAX * 1.12 * one[..., None], ss(.35, .9, wear) * .4)
        stain = ss(.12, .55, fbm(flow(at, 1.1, 14, 7, S) + n[..., None] * .4, 3, 109)); c = lerp(c, WAX3 * 1.3 * one[..., None], stain * .38 * (1 - tip))
        dark = lerp(HORN2 * .9 * one[..., None], C(.105, .062, .042) * one[..., None], ss(-.3, .4, n + .6 * fib)); gr = ss(.02, .55, pit_ * .8 + m["pit"] * .5 + .55 * n2 + .25 * n); dark = lerp(dark, VERD * SOFT * one[..., None], gr * .75); c = lerp(c, dark, tip)
        wet = lerp(DEEP * one[..., None], WINE * 1.15 * one[..., None], ss(-.2, .6, fib + .4 * n2)); wet = lerp(wet, PINK * .8 * one[..., None], ss(.4, .9, wear) * .4); c = lerp(c, wet, red * .95); r = .52 + .10 * n2 - .08 * fib; r = mix(r, .60, tip); r = mix(r, .25, red)
        if "amber" in at: k = np.clip(np.asarray(at["amber"]), 0, 1); c = lerp(c, AMBER * SOFT * .9 * one[..., None], k * .5); r = mix(r, .3, k)
        if "dry" in at: k = np.clip(np.asarray(at["dry"]), 0, 1); c = lerp(c, C(.006, .005, .006) * one[..., None], k * .96); r = mix(r, .97, k)
        if "salt" in at: k = m["paste"]; c = lerp(c, C(.60, .59, .555) * (1 + .22 * n2)[..., None], k * .95); r = mix(r, .80, k)
        return lerp(c, WAX3 * .4 * one[..., None], np.clip(occ * .45, 0, 1)), np.clip(r, .05, 1), np.zeros_like(one)
    if kind == "salt":
        n, n2 = m["n"], m["n2"]; c = lerp(C(.42, .40, .37) * one[..., None], C(.66, .65, .61) * one[..., None], ss(-.35, .3, n + .5 * n2)); c = lerp(c, C(.20, .165, .15) * one[..., None], m["seam"] * .22 * ss(-.1, .3, n) + pit_ * .5); spore = ss(.16, .05, cells(q * 44, 115)[0]) * ss(-.1, .3, noise(q * 6, 116)); c = lerp(c, C(.12, .075, .13) * one[..., None], spore * .85)
        thin = np.clip(np.asarray(at.get("thin", 0)) * one + .5 * n2 * (np.asarray(at.get("thin", 0)) > .02), 0, 1); wet = np.clip(np.asarray(at.get("wet", 0)) * one + .4 * n * (np.asarray(at.get("wet", 0)) > .02), 0, 1); c = lerp(c, c * C(.80, .79, .76), wet); c = lerp(c, C(.25, .225, .205) * one[..., None], thin * .80); return c, mix(mix(.80, .30, wet), .92, thin), np.zeros_like(one)
    if kind == "eye":
        d = at.get("pole", at["t"]); c = lerp(C(.006, .004, .005) * one[..., None], C(.05, .012, .010) * one[..., None], ss(.35, .9, np.abs(noise(q * 60, 3)))); return c, .07 * one, np.zeros_like(one)

# ---------------------------------------------------------------- night glow (v0.1.2 bugart)
# Faint pale dots, like glow-in-the-dark stars on a ceiling (B4 section 3). Never in the paint masks (B4 critic 4): a weight per vertex, written
# into the body file as the glTF attribute _GLOW (extras.py), four bytes: x how much this place glows, y the dots' spacing (0..1 = 0..0.4 m in the
# body's own size), z the share of places that carry a dot, w the kind's seed. crowd.frag draws the dots; the colour and the night are the game's.
# Each kind its own pattern: which parts glow, how close the dots, how many, and a stripe or ring of its own.
#   parts: main joint name prefix -> weight (first match wins, "" = anything); shell: weight kept on hard shell (1) or soft parts (soft);
#   top: only surfaces facing up glow (dots on the back, as one sees them from above); band: a stripe of its own (along/across/ring), or None.
GLOW = {
    "bug_hurrier":   dict(spacing=.045, share=.30, seed=.11, soft=.45, top=.25, parts=[("plate", 1.0), ("arm_", .75), ("head", .55), ("leg", .30), ("", .40)], band=("along", .10)),
    "bug_shoveller": dict(spacing=.060, share=.34, seed=.23, soft=.30, top=-.2, parts=[("arm_", 1.0), ("plate", .55), ("head", .45), ("leg", .25), ("", .30)], band=("rim", .0)),
    "bug_bier":      dict(spacing=.050, share=.24, seed=.37, soft=.35, top=.15, parts=[("plate", 1.0), ("head", .70), ("arm_", .50), ("leg", .35), ("", .35)], band=("across", .0)),
    "bug_beadle":    dict(spacing=.040, share=.46, seed=.41, soft=.40, top=-.2, parts=[("head", 1.0), ("feel", .9), ("plate", .45), ("leg", .25), ("", .30)], band=None),
    "bug_censer":    dict(spacing=.050, share=.30, seed=.53, soft=1.0, top=-.2, parts=[("abd", 1.0), ("plate", .50), ("head", .40), ("leg", .25), ("", .30)], band=None),
    "bug_porter":    dict(spacing=.042, share=.30, seed=.61, soft=.40, top=-.2, parts=[("basket", 1.0), ("plate", .45), ("head", .40), ("leg", .25), ("", .30)], band=None),
    "bug_biter":     dict(spacing=.040, share=.34, seed=.67, soft=.40, top=.10, parts=[("jaw", 1.0), ("head", .70), ("plate", .55), ("leg", .25), ("", .30)], band=("along", .08)),
    "bug_mason":     dict(spacing=.044, share=.32, seed=.73, soft=1.0, top=-.2, parts=[("arm_", .85), ("head", .70), ("plate", .40), ("leg", .25), ("", .45)], band=None),
    "bug_chrism":    dict(spacing=.040, share=.34, seed=.83, soft=.60, top=.10, parts=[("plate", 1.0), ("arm_", .60), ("head", .55), ("leg", .30), ("", .35)], band=("ring", .0)),
    "bug_mourner":   dict(spacing=.060, share=.30, seed=.89, soft=.70, top=-.3, parts=[("wing", .90), ("plate", .55), ("head", .45), ("leg", .20), ("", .30)], band=("rim", .0)),   # v0.3.3 (v033-bomber): the wing rims, out to the points
    "bug_taper":     dict(spacing=.048, share=.30, seed=.79, soft=.90, top=-.2, parts=[("abd", 1.0), ("plate", .50), ("head", .45), ("leg", .25), ("", .35)], band=("across", .0)),
    "bug_verger":    dict(spacing=.070, share=.20, seed=.95, soft=.20, top=.20, parts=[("plate", .80), ("head", .55), ("leg", .25), ("", .25)], band=("along", .12)),   # v0.3.3 (v033-hill): faint dots down its spine (the mat hides most)
    "bug_guard":     dict(spacing=.050, share=.22, seed=.89, soft=.30, top=-.2, parts=[("head", 1.0), ("arm_", .40), ("plate", .35), ("leg", .20), ("", .25)], band=("ring", .0)),
    "bug_snuffer":   dict(spacing=.055, share=.26, seed=.71, soft=.55, top=-.5, parts=[("stalk", 1.0), ("head", .55), ("plate", .30), ("leg", .20), ("", .20)], band=None),   # v0.3.10: its four stems (the stumps read as a row of four at night too); faint, as everybody's
    "bug_lych":      dict(spacing=.046, share=.20, seed=.97, soft=.50, top=-.6, parts=[("plate", 0.0), ("arm_", 1.0), ("head", .70), ("leg", .30), ("", .15)], band=("rim", .0)),   # v0.3.3 (v033-pit): never on its lid (the lid is the ground); its rakes and face
}
GLOW_SPACING_MOST = .4                       # metres the y byte stands for at 1 (crowd.frag)

def glow(kind, P, N, joint, shell, S):
    """Per vertex: (weight, spacing byte, share, seed), each 0..1. P, N: blender axes (+X forward, +Z up), body size S against the Hurrier;
    joint: main joint name per vertex; shell: 0 soft .. 1 hard shell (the texture's mask)."""
    g = GLOW[kind]; n = len(P); w = np.zeros(n, F)
    for i, j in enumerate(joint):
        for pre, v in g["parts"]:
            if j.startswith(pre): w[i] = v; break
    w = w * (g["soft"] + (1 - g["soft"]) * np.clip(shell, 0, 1)) * ss(g["top"] - .25, g["top"] + .15, N[:, 2])
    lo, hi = P.min(0), P.max(0); q = (P - lo) / np.maximum(hi - lo, 1e-6); band = g["band"]
    if band:                                                   # its own stripe: one more sign of which kind it is, seen close up at night
        how, at = band
        if how == "along": w = w * (.35 + .65 * np.exp(-((P[:, 1] / (S * .16)) ** 2)))                                   # down the spine
        elif how == "across": w = w * (.40 + .60 * (np.sin(q[:, 0] * np.pi * 9) * .5 + .5) ** 2)                           # in bands round the body
        elif how == "rim": w = w * (.45 + .55 * ss(.55, .85, np.abs(q[:, 1] - .5) * 2))                                     # to the outer edges
        elif how == "ring": c = P[:, 1:] - P[:, 1:].mean(0); r = np.linalg.norm(c, axis=1); w = w * (.30 + .70 * np.exp(-((r / max(r.max(), 1e-6) - .62) / .14) ** 2))   # a ring round the front
    w = w * (.85 + .3 * noise(P / S * 2.0, int(g["seed"] * 100)))   # never even
    sp = np.full(n, min(g["spacing"] * S / GLOW_SPACING_MOST, 1), F)
    return np.stack([np.clip(w, 0, 1), sp, np.full(n, g["share"], F), np.full(n, g["seed"], F)], 1).astype(F)
