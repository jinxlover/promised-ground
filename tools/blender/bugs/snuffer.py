"""Snuffer (our men call it the Rocket bug), v0.3.10 (GAME_BIBLE 8.55): it puts out fires it can't walk up to, and in war the hottest thing in its sky is our engine. Black fire
beetle (it feels a burning wood by its heat) and bombardier beetle (two liquids that go off as steam when they meet). Long and low: five wide flat plates, short splayed legs, a
low wedge head with six small dark eyes and under them eight dry dark heat pits in two rows. Across the back end four hollow stems of horn and muscle, hinged at the back, each
ending in a cup with pale grips round it, where a stalk grows (the dart: its own model, dart.py). Lying, the stalks rest in four pale forks on the second plate, tips forward over
the head; hunting, they stand up one by one like candles on a low altar, 5 m tall. Clear bladders at the stems' roots, dark amber and pale straw. Two short thick working limbs end in
broad blunt pads, white with salt: it presses salt and spores into the ash. Copper-fed: dark brown, green in the seams. Nothing glows.

    python tools/run.py --max 10 -- python tools/blender/bugs/build.py snuffer [--draft]      the model, its gore and its body file
    python tools/run.py --max 10 -- python tools/blender/bugs/anim.py snuffer [clip ...]      its clips (clips() below)
    python tools/run.py --max 10 -- python tools/blender/bugs/dart.py                         the dart: carried, growing, in flight, spent

Built at its own size, metres. 48 joints, the most there may be. The rest pose is the walking one: stems and stalks lying forward."""
import json, os
from anatomy import *
import finish, heavy

S_ = 1.8
YS = (.75, .25, -.25, -.75)                                       # the four stems across the back, 1 the bug's far left (+Y) .. 4 its far right
HX, STEM, BEND = -1.36, .90, .40                                  # where the stems are hinged (x), how long one is, how far along it bends (its second joint)
hz = lambda y: 1.86 - .125 * (abs(y) / .75) ** 2                  # the hinges' heights: they follow the back's low curve
CUP = .86                                                         # the dart's seat, along the stem
HOW = dict(ts=1.75, walk=(1.4, .933, .64, .095), run=(2.6, .667, .50, .115), bob=.026, kind="claw", roll=.95)   # heavy.py's gait numbers (bodies.json walk 1.4, run 2.6 m/s)
LOOK = dict(finish.LOOKS); LOOK["plain"] = LOOK["copper"] = ([.070, .032, .016], .50, .20, [.50, .37, .24])       # always copper-fed: dark brown shell; the green is in the texture (paint.py verdigris)

def build():
    B = Bug("bug_snuffer", S_, ((1.0, 1.10), (1.25, 1.20), (1.30, 1.40))); g = B.rig; B.band = 1.9; B.looks = LOOK; B.extra = [f"stalk_{i + 1}" for i in range(4)]
    line = CubicSpline([0, .20, .40, .60, .80, 1], [A(1.58, 0, 1.02), A(1.02, 0, 1.17), A(.32, 0, 1.26), A(-.50, 0, 1.26), A(-1.32, 0, 1.14), A(-2.10, 0, .88)], axis=0); X = lambda s: line(np.asarray(s)); B.line = X
    g.add("body", None, (.15, 0, 1.12)); g.add("abd_a", "body", (-.55, 0, 1.12)); g.add("abd_b", "abd_a", (-1.40, 0, 1.00)); g.add("neck", "body", (1.22, 0, 1.02)); g.add("head", "neck", (1.48, 0, .98))
    def w(P):
        x = P[:, 0]; a = ss(-.15, -.80, x); b = ss(-1.10, -1.70, x); n = ss(1.10, 1.40, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .25, .42, .58, .74, .88, 1], [.26, .48, .72, .80, .78, .70, .50, .12], [.16, .27, .34, .36, .36, .33, .25, .08], [.22, .38, .50, .56, .56, .50, .36, .08], w,
         slits=[(.40, .25, .085), (.48, .25, .095), (.56, .25, .100), (.64, .25, .095), (.72, .25, .085), (.80, .25, .070)], lods=((19, 17), ((0, .11, .22, .33, .44, .55, .66, .76, .85, 1), 9), (5, 6)), segs=10, sag=.10)
    ribs = lambda a, b: .020 * np.abs(np.sin(b * np.pi * 4.5)) ** 3 * ss(.08, .55, a) * (1 - .5 * np.abs(b))                # fine low ribs: copper-fed shell grows them
    k = dict(thick=.058, keel_w=.12, jag=.030, bumps=ribs, round_=.80); big = [((0, .12, .26, .40, .50, .565, .60, .64, .78, 1), 15), P1, P2]; v = lambda q, **o: dict(attr=dict(verd=q, **o))
    hood(B, "plate_1", "plate_1", "plate_1", X, .00, .285, [.46, .74, .92, .98], [.24, .34, .40, .42], keel=.05, flare=.06, dip=.035, chev=.13, lobe=.05, corner=.17, low=.62, phi=1.74, seed=301, lods=big, ridges=.04, **v(.95), **k)
    hood(B, "plate_2", "plate_2", "plate_2", X, .240, .445, [.90, 1.00, 1.04, 1.06], [.38, .41, .43, .44], keel=.04, flare=.055, dip=.03, chev=.12, lobe=.05, corner=.15, low=.54, phi=1.66, seed=302, lods=big, ridges=.04, **v(.95), **k)
    hood(B, "plate_3", "plate_3", "plate_3", X, .405, .615, [1.00, 1.05, 1.07, 1.07], [.41, .43, .44, .44], keel=.04, flare=.055, dip=.03, chev=.12, lobe=.05, corner=.15, low=.50, phi=1.62, seed=303, lods=big, ridges=.04, **v(.95), **k)
    hood(B, "plate_4", "plate_4", "plate_4", X, .575, .785, [1.00, 1.03, 1.03, 1.01], [.41, .42, .42, .41], keel=.03, flare=.05, dip=.03, chev=.10, lobe=.05, corner=.15, low=.48, phi=1.60, seed=304, lods=big, ridges=.04, **v(1.0, salt=.34), **k)
    hood(B, "plate_5", "plate_5", "plate_5", X, .745, .925, [.94, .93, .87, .78], [.38, .37, .35, .32], keel=.04, flare=.06, dip=.025, chev=.12, lobe=.05, corner=.14, low=.48, phi=1.60, seed=305, lods=big, ridges=.04, **v(1.0, salt=.52), **k)
    hood(B, "tail_1", "abd_b", None, X, .885, 1.00, [.66, .62, .52], [.27, .26, .23], keel=.10, flare=.05, dip=.015, chev=.13, lobe=.04, corner=.12, low=.5, phi=1.64, seed=306, lods=[((0, .15, .35, .5, .59, .64, 1), 11), ((0, .2, .42, .6, 1), 9), ((0, .6, 1), 5)], **v(.9, salt=.30), **k)
    hood(B, "tail_2", "abd_b", None, X, .960, 1.045, [.44, .38, .26], [.18, .16, .12], keel=.12, flare=.01, dip=.0, chev=.07, lobe=.02, corner=.03, low=.6, phi=1.9, seed=307, lods=[((0, .3, .5, .6, 1), 9), ((0, .35, .6, 1), 7), ((0, .59, 1), 3)], **v(.9), **k)
    for i, (s, pa) in enumerate(((.02, "body"), (.25, "body"), (.415, "body"), (.585, "abd_a"), (.755, "abd_b"))): g.add(f"plate_{i + 1}", pa, X(s) + A(0, 0, .26))
    # four short stout walking legs, splayed, with long heel spurs and claws: the anchors when it digs in
    leg(B, "leg_l1", [(.62, .50, .98), (.78, .78, .92), (1.02, 1.16, 1.10), (1.16, 1.30, .34), (1.30, 1.42, .060)], (.205, .190, .140, .088), thorns=.55, pillar=.62, tn=(2, 4))
    leg(B, "leg_l2", [(-.78, .50, .98), (-.98, .78, .92), (-1.28, 1.18, 1.12), (-1.54, 1.30, .34), (-1.72, 1.42, .060)], (.205, .195, .145, .088), thorns=.55, pillar=.62, tn=(2, 4))
    for nm in ("leg_l1", "leg_l2"): B.by(nm + "_fem").attr["verd"] = B.by(nm + "_tib").attr["verd"] = .8; B.by(nm.replace("_l", "_r") + "_fem").attr["verd"] = B.by(nm.replace("_l", "_r") + "_tib").attr["verd"] = .8
    for nm in ("leg_l1", "leg_l2", "leg_r1", "leg_r2"): c = B.by(nm + "_cox"); c.lods = [c.lods[0], ((.05, .5, 1), 6), ((.08, 1), 5)]                     # the hips stay in the far levels: no thigh starts in the air
    for nm in ("leg_l1", "leg_l2", "leg_r1", "leg_r2"):              # and far off a knee is closed and a foot is a foot, not an open tube and a splinter
        for q, l in (("_fem", ((.04, .90, 1), 4)), ("_tib", ((0, .10, .97), 4)), ("_tar", ((.06, .97), 4))): c = B.by(nm + q); c.lods = [*c.lods[:2], l]
    pads(B); face(B); bed(B)
    for i, y in enumerate(YS): stem(B, i, y)
    forks(B)
    fl = B.by("flesh").surf; h0 = hairs(B, fl, "abd_b", None, [(.5 + x, v_, s) for x, v_, s in ((.30, .92, 1), (-.30, .93, .9), (.24, .96, 1.2), (-.24, .96, 1.1), (.36, .89, .8), (-.36, .90, .8))], .26, .009, name="ha", lean=.6)
    hairs(B, B.by("head").surf, "head", "head", [(.5 + x, v_, s) for x, v_, s in ((.34, .72, 1), (-.34, .72, 1), (.37, .56, .8), (-.37, .56, .9), (.33, .88, .9), (-.33, .88, .8))], .15, .007, name="hh", share=h0, lean=.35)
    finish.gore(B); stem_gore(B)
    def done(atlas, size, root_):
        so = {"load": "plate_3", "mouth": "head"}; pts = {}
        for i, y in enumerate(YS):                                # where each dart sits, in its stem's last joint's frame (game axes); the dart model lies along +X at rest, as the stem does
            j = f"stalk_{i + 1}_b"; d = A(HX + CUP, y, hz(y)) - B.rig.at(j); so[f"dart_{i + 1}"] = j; pts[f"dart_{i + 1}"] = [round(float(d[0]), 4), round(float(d[2]), 4), round(float(-d[1]), 4)]
            j = f"stalk_{i + 1}_a"; so[f"root_{i + 1}"] = j; pts[f"root_{i + 1}"] = [0, 0, 0]                                         # its hinge, beside the bladders
            j = f"stalk_{i + 1}_b"; d = A(HX + .66, y, hz(y)) - B.rig.at(j); so[f"steam_{i + 1}"] = j; pts[f"steam_{i + 1}"] = [round(float(d[0]), 4), round(float(d[2]), 4), round(float(-d[1]), 4)]   # the slits, where the steam comes out
        finish.write(B, atlas, size, root_, ACTS, 1.8, 1.5, so); p = os.path.join(root_, "assets", "models", B.name + ".body.json"); js = json.load(open(p)); js.update(pts); open(p, "w", newline="\n").write(json.dumps(js, indent=1))
    B.finish = done; return B

# ---------------------------------------------------------------- the head
EYES = [(.112, .50, .040), (.165, .42, .033), (.182, .56, .029)]
PITS = [(.095, .690), (.195, .680), (.070, .815), (.170, .805)]   # half of the eight: (u from the top, v along); two rows under the eyes
def bowl(c, n, along, r, depth, attr=None):
    """A heat pit: a shallow dark bowl with a raised copper rim. v: 0 the skirt outside .. 1 the bottom."""
    n = unit(A(*n)); e1 = unit(A(*along) - n * np.dot(along, n)); e2 = np.cross(n, e1); rr = curve([0, .25, .42, .56, .75, 1], A(2.05, 1.48, 1.12, .88, .62, .0) * r); hh = curve([0, .25, .42, .56, .75, 1], A(-.45, .42, 1.0, .88, .26, .14) * depth)
    def f(U, V):
        th = U * 2 * np.pi; q = rr(V); P = c + e1 * (np.cos(th) * q)[..., None] * 1.18 + e2 * (np.sin(th) * q)[..., None] + n * hh(V)[..., None]
        return P, dict(t=V, u=U, fu=th * r, fv=V * r * 2.2, dry=ss(.52, .64, V), seam=.8 * ss(.30, .42, V) * ss(.62, .50, V), pale=.30 * np.exp(-((V - .43) / .05) ** 2))
    return Surf(f)

def face(B):
    hd = head(B, [(1.40, 0, 1.12), (1.74, 0, 1.08), (2.02, 0, .88), (2.14, 0, .62)], curve([0, .12, .3, .5, .7, .88, 1], A(.34, .43, .445, .425, .365, .260, .165)), curve([0, .12, .3, .5, .7, .88, 1], A(.215, .275, .270, .250, .215, .165, .115)), EYES,
              dict(len=.26, r=.060, gap=.125, curl=.65, teeth=(.45, .62)), None, lods=((0, .05, .12, .19, .30, .40, .48, .56, .64, .72, .80, .88, .95, 1), 19), low=((8, 11), (4, 5)), crest=.12, cowl=.16)
    B.by("head").attr["verd"] = .8; feelers(B, hd); p0 = None
    for i, (du, v_) in enumerate(PITS):
        p, nn, dv, _ = on(hd, .5 - du, v_); nm = f"pit_l{i}"; B.add(nm, bowl(p + nn * .004, nn, dv, (.046, .042, .042, .038)[i], .036), "head", "head", [((0, .25, .42, .56, .75, 1), 12), ((.1, .42, .66, 1), 7), None], both=True, part="head", share=p0, dens=1.5, ground=False, verd=1.0); p0 = p0 or nm

def feelers(B, hd):
    """Its own feelers (the shared ones, head(feel=), end in an open tube at the elbow when they are this thick): a low socket on the brow, a first piece that narrows to its elbow, a
    round knuckle there, and the long thin second piece starting inside the knuckle. The shared joint names, so every clip moves them."""
    r, Lf = .0155, .92; q, nn, _, _ = on(hd, .5 - .055, .60); d1, d2, d3 = [unit(A(*x)) for x in ((.42, .62, .80), (.52, .84, .10), (.30, .58, -.60))]; q0 = q + nn * .010; e1 = q0 + d1 * Lf * .40; e2 = e1 + d2 * Lf * .42; e3 = e2 + d3 * Lf * .36
    B.rig.add_lr("feel_l_a", "head", q0); B.rig.add_lr("feel_l_b", "feel_l_a", e1); k = dict(both=True, part="head", ground=False); kn = np.linspace(0, 1, 13); ring = np.array([1.06, .90, 1.0] * 4 + [1.0])
    B.add("feel_l_sock", ball(q - nn * .004, (.026, .040, .040), frame(nn)), "horn", "head", [(6, 10), (3, 6), None], red=.55, **k)
    B.add("feel_l_a", loft([q0 - d1 * .015, (q0 + e1) / 2 + A(0, 0, .030), e1], curve(kn, ring * np.linspace(1.55, .78, 13) * r), curve(kn, ring * np.linspace(1.55, .78, 13) * r), caps=(.02, .02)), "horn", "feel_l_a", [((0, .10, .35, .7, 1), 7), ((.02, 1), 4), None], red=.30, **k)
    B.add("feel_l_knee", ball(e1, (r * 1.45, r * 1.25, r * 1.25), frame(d1 + d2)), "joint", "feel_l_b", [(5, 7), None, None], dens=1.2, **k)
    B.add("feel_l_b", loft([e1 - d2 * r * .2, e1 + d2 * Lf * .2, e2, e3], curve(kn, ring * np.linspace(.80, .13, 13) * r), curve(kn, ring * np.linspace(.80, .13, 13) * r), caps=(.02, .02)), "horn", "feel_l_b", [((0, .10, .30, .50, .72, .98), 5), ((0, .5, .98), 4), None], red=.35, **k)

# ---------------------------------------------------------------- the working limbs
def pads(B):
    """Short thick forelimbs, each ending in one broad blunt pad with no claw and no edge, white with salt to above the wrist: they tread salt and spores into the ash."""
    n = "arm_l"; s0, s1, s2 = A(1.08, .42, .82), A(1.34, .66, .74), A(1.72, .72, .50); upr, f, up = upper(B, n, s0, s1, s2, .145, .125); k = dict(both=True, part=n); B.by(n + "_upr").attr["verd"] = B.by("arm_r_upr").attr["verd"] = .8
    for sd in "lr":                                               # the shoulder stays in the far levels too, and the upper arm's end is closed: nothing hangs in the air
        c = B.by(f"arm_{sd}_cox"); c.lods = [c.lods[0], ((.02, .35, .75, 1), 7), ((.08, 1), 6)]; c = B.by(f"arm_{sd}_upr"); c.lods = [c.lods[0], ((0, .08, .28, .72, .92, 1), 7), ((0, .12, .95), 5)]
    d = unit(A(.50, .03, -.86)); q1 = s2 + d * .26; lat = unit(np.cross(A(0, 0, 1), d)); fw = np.cross(lat, A(0, 0, 1)) * 1.0; fw = fw if fw[0] > 0 else -fw
    raw = loft([s2 - d * .05, s2 + d * .11 + up * .02, q1 - d * .030], even(A(.105, .104, .092, .098, .108, .088)), even(A(.112, .112, .098, .104, .114, .092)), caps=(.08, .16), keels=[(0, .16, .04)], power=1.8)
    B.add(n + "_fore", Surf(lambda U, V: (lambda r: (r[0], dict(r[1], salt=.34 + .52 * ss(.18, .70, V))))(raw.f(U, V))), "horn", n + "_c", [((0, .05, .25, .55, .80, .93, .98, 1), 10), ((.04, .5, .9, 1), 6), ((.06, .97), 4)], red=.3, **k)
    B.add(n + "_wrist", ball(q1 - d * .004, (.100, .090, .094), frame(d)), "joint", n + "_c", [(7, 11), (4, 6), (3, 5)], dens=1.1, **k)          # red joint flesh, sunk 5 cm into the cuff above and the pad below
    c = q1 + A(.055, 0, -.080); ax = np.stack([fw, lat, A(0, 0, 1)])
    def pad(U, V):                                               # like a tapir's foot: thick, three broad round lobes in front with folds between, worn flat below
        th = U * 2 * np.pi; ph = V * np.pi; x, y, z = np.cos(ph), np.sin(ph) * np.cos(th), np.sin(ph) * np.sin(th); sq = (np.abs(x) ** 3 + np.abs(y) ** 3 + np.abs(z) ** 2.2) ** (-1 / 2.8); low = np.where(z < 0, .55, 1.0); az = np.arctan2(y, x); side = np.sqrt(x * x + y * y)
        fold = np.exp(-((np.abs(az) - .42) / .13) ** 2) * ss(.35, .9, side); toe = 1 - .11 * fold + .05 * np.exp(-(az / .25) ** 2) * ss(.3, 1, side); up = 1 + .22 * ss(.95, .35, side) - .22 * fold * (z > 0)
        q = np.stack([x * sq * .225 * toe, y * sq * .228 * toe, z * sq * .098 * low * np.where(z > 0, up, 1)], -1); return c + q @ ax, dict(t=V, u=U, fu=U * 1.3, fv=V * .7, pale=.10 + .35 * ss(.3, -.4, z), suture=.35 * fold * (z > 0), salt=.56 + .36 * np.maximum(ss(.55, .95, side) * ss(.9, .4, z), ss(.1, -.5, z)) + .10 * ss(.2, .9, x) - .25 * fold * (z > 0))
    B.add(n + "_pad", Surf(pad), "horn", n + "_c", [(11, 18), (6, 9), (4, 6)], dens=1.2, **k)
    spikes(B, upr, n + "_b", n, (.05,), 3, .075, True, .30, .85, name=n + "_u", lean=.45)

# ---------------------------------------------------------------- the stems and what feeds them
def skin_ball(c, r, axes, fill=.2, seed=0):
    """A clear bladder hanging from its neck (the far end, V = 1): heavy below, slack and pleated above when it isn't full. Attributes for paint.py "amber": level (the liquid's surface
    is painted where it passes .30) and core (how much liquid one looks through from behind: 1 the middle .. 0 the edge)."""
    r = np.array(r, float); M = np.array(axes, float); c = A(*c); slack = ss(.45, -.35, fill)
    def f(U, V):
        th = U * 2 * np.pi; ph = V * np.pi; q = np.stack([np.cos(ph), np.sin(ph) * np.cos(th), np.sin(ph) * np.sin(th)], -1); up = q[..., 2]; neck = ss(.25, -1, q[..., 0])
        k = 1 - .30 * neck + .07 * noise(q * 1.7, 120 + seed) + (.018 + .030 * slack * ss(-.1, .6, up)) * np.cos(th * 9 + 1.2 * np.sin(ph * 3)) * ss(.1, .9, neck + .5 * slack) * np.sin(ph); w = q * k[..., None]
        w = w * np.stack([np.ones_like(up), 1 + .10 * ss(.2, -.6, up), np.where(up > 0, 1 - .26 * slack, 1.06)], -1); P = (w * r) @ M; return c + P, dict(t=V, u=U, fu=U * 6.28 * r[1], fv=V * 3.14 * r[0], level=up + (.30 - fill), core=np.sqrt(np.clip(1 - (q[..., 1] ** 2 + q[..., 2] ** 2) * .97, 0, 1)) * np.clip(1 + .0 * up, 0, 1), neck=neck)
    return Surf(f)

def bed(B):
    """Where the stems are rooted: a yoke of wet muscle lying across the back over the fourth plate, a swollen mound round each hinge, and behind it the clear bladders in four pairs,
    each held by one sinew. All of it rides the abdomen's first joint and is no breakable part."""
    ys = np.linspace(-1.0, 1.0, 9); pts = [A(HX + .02, y, hz(y * .95) - .145 - .10 * abs(y) ** 4) for y in ys]
    sw = lambda V: 1 + .30 * sum(np.exp(-(((V * 2 - 1) * 1.0 - y) / .135) ** 2) for y in YS)                              # it swells round each root
    raw = loft(pts, lambda V: .170 * sw(V) * (1 - .55 * ss(.80, 1, np.abs(V * 2 - 1))), lambda V: .135 * sw(V) * (1 - .35 * ss(.80, 1, np.abs(V * 2 - 1))), up=(0, 0, 1), caps=(.09, .09))
    B.add("yoke", raw, "flesh", "abd_a", [((0, .012, .035, .07) + tuple(np.linspace(.11, .89, 21)) + (.93, .965, .988, 1), 13), ((0, .02, .06, .13, .25, .38, .5, .62, .75, .87, .94, .98, 1), 8), ((0, .05, .5, .95, 1), 5)], dens=1.0)
    sp = tb = None; big = ((1.06, .90), (.92, 1.08), (1.02, .84), (.88, 1.02)); full = ((.42, .02), (-.02, .50), (.22, -.22), (.42, .02))             # no two alike: sizes, and how full (pairs 1 and 4 share their pictures)
    for i, y in enumerate(YS):
        for j, o in enumerate((.118, -.118)):
            g_ = big[i][j]; z = hz(y) - .035; c = A(HX - .305 - .02 * (g_ - 1), y + o, z - .025 - .02 * (i % 2)); r = A(.215, .112, .124) * g_; nm = f"bladder_{i}{j}"; ax = frame(A(-1, np.sign(o) * .10 + .06 * (-1) ** i, -.10 + .10 * ((i + j) % 2)))
            B.add(nm, skin_ball(c, r, ax, full[i][j], i * 2 + j if i < 3 else j), "flesh", "abd_a", [(11, 14), (5, 7), None], share=f"bladder_0{j}" if i == 3 else None, dens=1.4, sac=1.0, amber=1.0 if j == 0 else 0.0)
            B.add(f"far_{i}{j}", ball(c + A(.130, 0, .015), r * A(1.0, 1.02, 1.0), ax), "flesh", "abd_a", [None, None, (3, 5)], share=f"bladder_{i % 3}{j}", sac=1.0, amber=1.0 if j == 0 else 0.0); B.c[-1].lods = [None, None, ((0, .5, 1), 5)]   # far off: a stone of eight faces, sunk into the yoke
            def band(U, V, c=c, ax=ax, r=r, i=i, j=j):                                                                            # one thin crooked sinew round each, near its neck
                th = U * 2 * np.pi; x = r[0] * (-.34 + .10 * np.sin(th + i * 1.7 + j) + .05 * np.sin(th * 3 + i)); s = np.sqrt(np.maximum(1 - (x / r[0]) ** 2, .01)); b = .925 + .075 * np.sin(np.pi * V); w_ = (V - .5) * .017; return c + np.stack([x + w_, np.cos(th) * s * r[1] * b, np.sin(th) * s * r[2] * b], -1) @ ax, dict(t=V, u=U, fu=th * .12, fv=V * .05, pale=.45, bloody=-.2)
            sn = f"strap_{i}{j}"; B.add(sn, Surf(band), "bone", "abd_a", [((0, .5, 1), 12), None, None], share=sp, dens=.8); sp = sp or sn
            tn = f"duct_{i}{j}"; B.add(tn, loft([c - ax[0] * r[0] * .80, A(HX - .12, y + o * .95, z + .030), A(HX - .01, y + o * .45, z + .055)], even(A(.046, .030, .034)), even(A(.046, .030, .034)), caps=(.05, .05)), "joint", "abd_a", [((0, .25, .5, .75, 1), 7), None, None], share=tb, dens=.8); tb = tb or tn

STEM_R = curve([0, .10, .25, .45, .62, .76, .88, .95, 1], [.150, .176, .140, .112, .106, .120, .138, .152, .150])
def stem(B, i, y):
    """One hollow stem: a fat root of muscle and horn, ringed, narrowing to its bend, then a cup with a thick lip and five pale grips. Two joints: the hinge and the bend."""
    part = f"stalk_{i + 1}"; H = A(HX, y, hz(y)); a, b = part + "_a", part + "_b"; B.rig.add(a, "abd_a", H); B.rig.add(b, a, H + A(BEND, 0, 0)); sh = lambda n: None if i == 0 else f"stalk_1_{n}"; kw = dict(part=part, ground=False)
    wt = lambda P: (lambda t: {a: 1 - t, b: t})(ss(BEND - .10, BEND + .10, P[:, 0] - HX))
    def f(U, V):
        o = V <= .70; s = np.where(o, V / .70, 1 - (V - .70) / .30 * .30); x = -.06 + s * (STEM + .06); th = (U - .5) * 2 * np.pi; R = STEM_R(np.clip(s, 0, 1))                # outside to the lip, then back down inside the cup
        rings = .0075 * np.sin(s * 46) * ss(.10, .3, s) * ss(1, .85, s); slit = sum(np.exp(-((s - .735) / .050) ** 2 - ((np.abs(((U - .5 - q + .5) % 1) - .5)) / .022) ** 2) for q in (.25, -.25, .085, -.085, .40, -.40)); R = np.where(o, R + rings + .010 * np.exp(-((s - .735) / .075) ** 2) - .022 * slit * 1.0, R - .030 - .016 * ss(1, .80, s)); e = np.where(o, np.sqrt(np.clip(s / .05, .02, 1)), 1.0)
        inner = ss(.70, .735, V); P = H + np.stack([x, np.sin(th) * R * e, np.cos(th) * R * e], -1)
        return P, dict(t=s, u=U, fu=th * .13, fv=s * STEM, pale=np.clip(.34 * ss(.80, .97, s) * (1 - inner) + .10, 0, 1), red=np.clip(.85 * ss(.34, .04, s) + .9 * inner, 0, 1), suture=np.where(o, np.clip(slit, 0, 1) * 1.15, 0), seam=ss(.86, 1, np.sin(s * 46 + 3.6)) * .75 * (1 - inner), salt=np.clip(.62 * np.exp(-((s - .76) / .10) ** 2) + .46 * ss(.93, 1, s) + .14, 0, 1) * (1 - inner * .8), dry=inner * ss(.74, .90, V) * .6)
    B.add(f"{part}_stem", Surf(f), "horn", wt, [((0, .05, .12, .20, .28, .34, .42, .48, .54, .60, .66, .70, .72, .80, 1), 15), ((0, .10, .28, .42, .60, .70, .74, 1), 9), ((0, .10, .42, .70), 5)], share=sh("stem"), dens=1.35, verd=.75, **kw)
    B.add(f"{part}_floor", ball(H + A(STEM * .72, 0, 0), (.03, .105, .105)), "joint", b, [(4, 8), None, None], share=sh("floor"), dens=.7, **kw)     # the cup's wet bottom
    for q in range(5):                                            # five pale grips that hold the dart's foot
        th = 2 * np.pi * (q + .5) / 5; o = A(0, np.sin(th), np.cos(th)); p = H + A(STEM * .90, 0, 0) + o * .140; nm = f"{part}_grip{q}"; pts = [p - A(.05, 0, 0), p + A(.06, 0, 0) + o * .030, p + A(.145, 0, 0) + o * .012, p + A(.215, 0, 0) - o * .030]
        raw = loft(pts, curve([0, .2, .5, .8, 1], A(.034, .042, .038, .024, .006)), curve([0, .2, .5, .8, 1], A(.024, .028, .022, .014, .004)), up=o, caps=(.05, .03), power=1.7); B.add(nm, Surf(lambda U, V, raw=raw: (lambda r: (r[0], dict(r[1], pale=.35 + .6 * ss(.2, .9, V))))(raw.f(U, V))), "bone", b, [((0, .25, .5, .75, .97), 6), ((.02, .6, .97), 4), None], share=None if (i, q) == (0, 0) else "stalk_1_grip0", dens=1.2, bloody=-.6, **kw)
    for q, sg in enumerate((1, -1)):                              # two cords that pull it upright, from the mound to the bend
        nm = f"{part}_cord{q}"; p = [H + A(-.02, sg * .15, .03), H + A(.14, sg * .172, .05), H + A(.30, sg * .135, .045), H + A(.40, sg * .112, .02)]; B.add(nm, loft(p, even(A(.040, .034, .024, .018)), even(A(.044, .036, .026, .018)), caps=(.06, .05)), "joint", a, [((0, .3, .65, 1), 6), None, None], share=None if (i, q) == (0, 0) else "stalk_1_cord0", dens=.9, **kw)
    B.tear[part] = .12

def forks(B):
    """Four short pale forks on the second plate: a lying stalk rests in each."""
    s0 = None; top = B.by("plate_2").surf.top
    for i, y in enumerate(YS):
        z = hz(y) - .092; x = .86; b = float(min(np.linspace(-.8, .8, 161), key=lambda q: abs(top(np.array([[.50]]), np.array([[q]]), np.array([[0.]]))[0, 0, 1] - y))); g = top(np.array([[.50]]), np.array([[b]]), np.array([[0.]]))[0, 0]; x = g[0]
        for j, sg in enumerate((1, -1)):
            nm = f"fork_{i}{j}"; pts = [A(x, y + sg * .045, g[2] - .05), A(x, y + sg * .105, (g[2] + z) / 2 + .01), A(x + .01, y + sg * .128, z + .05), A(x + .015, y + sg * .098, z + .155)]
            raw = loft(pts, curve([0, .3, .7, 1], A(.052, .036, .028, .007)), curve([0, .3, .7, 1], A(.040, .030, .022, .006)), up=(1, 0, 0), caps=(.05, .03), power=1.7); B.add(nm, Surf(lambda U, V, raw=raw: (lambda r: (r[0], dict(r[1], pale=.3 + .6 * ss(.2, .8, V))))(raw.f(U, V))), "bone", "plate_2", [((0, .25, .5, .75, .97), 6), ((.05, .5, .97), 4), None], part="plate_2", share=s0, dens=1.0, bloody=-.6); s0 = s0 or nm

def stem_gore(B):
    """A stem's torn root, for the gore file: it comes off whole."""
    isl = next(c.name for c in B.c if c.kind == "gore" and not c.share); k = dict(body=False, gore=True, share=isl)
    for i, y in enumerate(YS):
        part = f"stalk_{i + 1}"; p = A(HX, y, hz(y)); B.add(f"{part}_torn", finish.lump(p - A(.03, 0, 0), (.12, .15, .15), 41 + i, frame(A(1, 0, 0))), "gore", "body", [(7, 9)], part=part, **k); rn = np.random.default_rng(51 + i)
        for q in range(3):
            a = 2 * np.pi * (q + rn.random() * .6) / 3; o = A(0, np.cos(a), np.sin(a)); L = rn.uniform(.18, .38); s = p + o * .07
            B.add(f"{part}_string{q}", loft([s + A(.03, 0, 0), s - A(L * .5, 0, 0) + o * .02, s - A(L * .9, 0, L * .35)], even(A(.045, .026, .020, .006)), even(A(.040, .020, .026, .006)), up=o, caps=(.05, .05)), "gore", "body", [((0, .3, .65, 1), 5)], part=part, **k)

# ---------------------------------------------------------------- movement
ACTS = {"Idle": dict(clip="idle"), "Walk": dict(clip="walk", speed=1.4), "Run": dict(clip="run", speed=2.6), "Strike": dict(clip="strike"), "Flinch": dict(clip="flinch"), "Emerge": dict(clip="emerge"),
        "Burrow": dict(clip="dig_in", hold=True), "Lift": dict(clip="rise", hold=True), "Aim": dict(clip="aim"), "Fire": dict(clip="launch_1", others=["launch_2", "launch_3", "launch_4"], hold=True),
        "SetDown": dict(clip="stand_down", hold=True), "Reload": dict(clip="reload"), "Work": dict(clip="work"), "Dead": dict(clip="die", hold=True, others=["die_b", "die_c"])}

def clips(an, only):
    import snuffer_moves; snuffer_moves.clips(an, only)
