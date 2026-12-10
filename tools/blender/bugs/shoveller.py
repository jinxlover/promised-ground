"""Shoveller: the moving shield. Weevil and mole cricket: a high dome of thick plates, a head sunk between two digging shields, short strong legs."""
from anatomy import *
import finish, heavy

def build():
    B = Bug("bug_shoveller", 2.0, ((1.35, 1.30), (1.45, 1.35), (1.15, 1.35))); g = B.rig; B.band = 1.85
    line = CubicSpline([0, .22, .42, .60, .80, 1], [A(1.22, 0, 1.22), A(.72, 0, 1.40), A(.14, 0, 1.43), A(-.42, 0, 1.33), A(-1.04, 0, 1.10), A(-1.68, 0, .82)], axis=0); X = lambda s: line(np.asarray(s))
    g.add("body", None, (.10, 0, 1.15)); g.add("abd_a", "body", (-.42, 0, 1.15)); g.add("abd_b", "abd_a", (-1.02, 0, 1.02)); g.add("neck", "body", (.92, 0, 1.18)); g.add("head", "neck", (1.16, 0, 1.14))
    def w(P):
        x = P[:, 0]; a = ss(-.05, -.66, x); b = ss(-.74, -1.24, x); n = ss(.82, 1.10, x); return {"body": (1 - a) * (1 - n), "abd_a": a * (1 - b), "abd_b": a * b, "neck": n}
    body(B, [X(s) for s in (0, .2, .4, .6, .8, .97)], [0, .10, .25, .42, .58, .74, .88, 1], [.20, .40, .74, .77, .68, .54, .37, .08], [.18, .34, .60, .62, .54, .41, .29, .07], [.24, .42, .68, .78, .74, .62, .40, .08], w,
         slits=[(.50, .25, .085), (.58, .25, .095), (.66, .25, .095), (.74, .25, .085), (.82, .25, .07)], lods=((19, 15), (9, 9), (4, 5)))
    k = dict(jag=.034, thick=.060, keel_w=.12, side_wave=.02)
    hood(B, "plate_1", "plate_1", "plate_1", X, .00, .320, [.50, .78, .95, 1.00], [.44, .68, .84, .90], keel=.11, flare=.11, dip=.07, chev=.20, lobe=.08, corner=.26, low=.62, phi=1.78, seed=13, ridges=.045, **k)
    hood(B, "plate_2", "plate_2", "plate_2", X, .275, .485, [.82, .92, .98, 1.00], [.72, .80, .88, .92], keel=.12, flare=.13, dip=.06, chev=.20, lobe=.08, corner=.22, low=.50, phi=1.66, seed=14, ridges=.05, **k)
    hood(B, "plate_3", "plate_3", "plate_3", X, .440, .640, [.80, .88, .93, .95], [.70, .78, .84, .87], keel=.13, flare=.13, dip=.06, chev=.20, lobe=.08, corner=.20, low=.45, phi=1.60, seed=15, ridges=.05, **k)
    hood(B, "plate_4", "plate_4", "plate_4", X, .595, .780, [.70, .78, .82, .83], [.62, .68, .72, .75], keel=.14, flare=.12, dip=.05, chev=.19, lobe=.07, corner=.19, low=.42, phi=1.58, seed=16, ridges=.05, **k)
    hood(B, "plate_5", "plate_5", "plate_5", X, .735, .895, [.56, .62, .65, .65], [.48, .53, .56, .58], keel=.16, flare=.11, dip=.04, chev=.18, lobe=.06, corner=.17, low=.42, phi=1.57, seed=17, ridges=.05, **k)
    hood(B, "tail_1", "abd_b", None, X, .855, .985, [.40, .44, .43], [.34, .37, .37], keel=.18, flare=.08, dip=.02, chev=.18, lobe=.05, corner=.14, low=.45, phi=1.62, seed=18, **k)
    hood(B, "tail_2", "abd_b", None, X, .950, 1.07, [.26, .26, .17], [.22, .21, .16], keel=.22, flare=.04, dip=.0, chev=.24, lobe=.03, corner=.11, low=.6, phi=1.9, seed=19, lods=[((0, .3, .5, .6, 1), 9), ((0, .6, 1), 5), ((0, .59, 1), 3)], **k)
    for i, (s, pa) in enumerate(((.02, "body"), (.285, "body"), (.45, "abd_a"), (.605, "abd_a"), (.745, "abd_b"))): g.add(f"plate_{i + 1}", pa, X(s) + A(0, 0, .42))
    leg(B, "leg_l1", [(.34, .55, .86), (.44, .88, .80), (.62, 1.34, 1.24), (.84, 1.68, .43), (1.02, 1.86, .075)], (.20, .185, .130, .078))
    leg(B, "leg_l2", [(-.46, .52, .86), (-.60, .85, .80), (-1.00, 1.32, 1.24), (-1.50, 1.66, .43), (-1.76, 1.84, .075)], (.20, .195, .135, .078))
    shield(B, (.92, .48, .98), (1.16, .82, .84), (1.46, .94, 1.14), [(1.56, 1.10, 1.50), (1.78, 1.00, 1.08), (1.92, .78, .58), (1.96, .42, .08)], (.86, .48, .16), .17, .15, .44, .060, 9, .20)
    head(B, [(1.08, 0, 1.18), (1.42, 0, 1.14), (1.68, 0, .92), (1.80, 0, .64)], curve([0, .12, .3, .5, .7, .88, 1], A(.27, .35, .365, .345, .28, .195, .125)), curve([0, .12, .3, .5, .7, .88, 1], A(.21, .285, .275, .24, .195, .14, .095)),
         [(.130, .62, .046), (.185, .51, .037), (.197, .68, .032)], dict(len=.54, r=.098, gap=.145), dict(len=1.05, r=.018, u=.075, v=.80, dirs=[(.65, .35, .75), (.80, .45, .0), (.6, .25, -.65)]), crest=.14)
    fl = B.by("flesh").surf; h0 = hairs(B, fl, "abd_b", None, [(.5 + x, v, s) for x, v, s in ((.30, .90, 1), (-.30, .91, .9), (.24, .95, 1.2), (-.24, .95, 1.1), (.38, .88, .7), (-.38, .89, .8), (.33, .93, .9), (-.33, .94, 1))], .26, .008, name="ha", lean=.6)
    hd = B.by("head").surf; hairs(B, hd, "head", "head", [(.5 + x, v, s) for x, v, s in ((.33, .75, 1), (-.33, .75, 1), (.36, .6, .8), (-.36, .6, .9), (.30, .9, .9), (-.30, .9, .8), (.38, .7, .9), (-.38, .7, .9))], .17, .006, name="hh", share=h0, lean=.35)
    finish.gore(B); B.finish = lambda atlas, size, root_: finish.write(B, atlas, size, root_, ACTS, 2.5, 1.6, {"load": "plate_3", "mouth": "head"}); return B

ACTS = {"Idle": dict(clip="idle"), "Walk": dict(clip="walk", speed=2.2), "Run": dict(clip="run", speed=4.2), "Strike": dict(clip="strike", others=["strike_b"]), "Flinch": dict(clip="flinch"), "Emerge": dict(clip="emerge"), "Work": dict(clip="work"), "Dead": dict(clip="die", hold=True, others=["die_b"]), "Charge": dict(clip="charge", speed=5.5), "Brace": dict(clip="brace", hold=True), "Skid": dict(clip="skid"), "Stumble": dict(clip="stumble", hold=True)}   # v0.3.1 (v031-melee): charge, brace, skid, stumble (melee.py)
def clips(an, only):
    heavy.clips(an, only, heavy.SHOVELLER)
    import melee; melee.big(an, only, heavy.SHOVELLER)   # v0.3.1 (v031-melee): charge, brace, skid, stumble (melee.py)
    import kills; kills.clips(an, only)   # v0.1.2 (kills W3): its kill moves (kills.py)
