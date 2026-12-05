"""Porter: carries everything. Leafcutter ant and pill bug: a basket of curved back-spines laced with gristle."""
from worker import *
clips_ = clips

def build():
    B = start("bug_porter", True, ((1, .78), (1, .86), (1, 1))); g = B.rig; g.add("basket", "abd_a", (-.28, 0, .98)); B.extra = ["basket"]
    sickle(B, (.36, .14, .62), (.46, .26, .56), (.63, .38, .72), [(-.040, 0, .022), (.05, .02, .045), (.15, .025, -.02), (.20, .01, -.16), (.175, -.03, -.32), (.10, -.06, -.44)], .048, .040, .030, .038, teeth=3, tooth=1.4)
    face(B, dict(len=.20, r=.034, gap=.056)); basket(B); return done(B, 1.35, {"load": "basket", "mouth": "head"})

def basket(B):
    """Seven ribs a side: rooted low on the flank, out, up, and hooked in over the load. Two laced bands tie them."""
    X = B.line; k = dict(part="basket", both=True); ribs = []; n = 5; r0 = None; cols = []
    for i in range(n):
        q = i / (n - 1); s = .455 + .36 * q; c = X(s); H = (.52, .60, .54, .46, .36)[i]; out = (.10, .15, .16, .13, .08)[i]; lean = A(-.02 - .16 * q, 0, 0); w = (.262, .262, .250, .225, .185)[i]
        pts = [c + A(0, w * .88, -.03), c + A(0, w + out * .55, .12) + lean * .2, c + A(0, w + out, H * .50) + lean * .6, c + A(0, w + out * .70, H * .82) + lean, c + A(0, w * .62 + out * .1, H * 1.08) + lean * 1.5]
        rr = A(1.35, 1.0, .85, .62, .06) * .035; rb = loft(pts, curve([0, .2, .5, .8, 1], rr * .85), curve([0, .2, .5, .8, 1], rr * 1.15), up=(1, 0, .05), caps=(.03, .01), power=1.8, keels=[(.25, .22, .05), (-.25, .22, .05)])
        def f(U, V, rb=rb): P, a = rb.f(U, V); a["pale"] = np.clip(ss(.25, 1, V) * .75, 0, 1); return P, a
        nm = f"rib_l{i}"; B.add(nm, Surf(f), "bone", "basket", [((0, .08, .22, .40, .58, .74, .88, .99), 6), ((.02, .35, .7, .99), 4), ((.0, .5, 1), 4) if i in (1, 3) else None], share=r0, **k); r0 = r0 or nm; cols.append(rb.at)
    v0 = None
    for j, v in enumerate((.13, .30, .47)):                        # gristle between the ribs, sagging, thick at the knots
        for i in range(n - 1):
            a, b = cols[i](np.array(v)), cols[i + 1](np.array(v + .02 * (j - 1))); m = (a + b) / 2 - A(0, .012, .020 + .010 * j); nm = f"lace_l{j}{i}"; B.add(nm, loft([a, m, b], curve([0, .2, .5, .8, 1], A(1.5, .9, .62, .9, 1.5) * .024), curve([0, .2, .5, .8, 1], A(1.9, 1.0, .7, 1.0, 1.9) * .024), up=(0, 1, .2), caps=(0, 0)), "flesh" if j == 0 else "joint", "basket", [((0, .25, .5, .75, 1), 5), ((0, .5, 1), 4) if j != 1 else None, None], share=v0 if j else None, **k)
            if j and v0 is None: v0 = nm
    for i in range(n - 1):                                         # slanting ties
        a, b = cols[i](np.array(.13)), cols[i + 1](np.array(.45)); nm = f"tie_l{i}"; B.add(nm, loft([a, (a + b) / 2 - A(0, .01, .01), b], even(A(1.4, .7, 1.4) * .021), even(A(1.6, .8, 1.6) * .021), up=(0, 1, .2), caps=(0, 0)), "joint", "basket", [((0, .5, 1), 4), None, None], share=v0, **k)

def clips(an, only): clips_(an, only)
