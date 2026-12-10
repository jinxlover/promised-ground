"""What comes with the body: torn-off pieces and meat lumps (<kind>.gore.glb) and the facts file (<kind>.body.json)."""
import json, os
from anatomy import *
PARTS = ["leg_l1", "leg_r1", "leg_l2", "leg_r2", "arm_l", "arm_r", "plate_1", "plate_2", "plate_3", "plate_4", "plate_5", "head"]
LOOKS = {"plain": ([.150, .098, .058], .62, 0, [.50, .42, .30]), "iron": ([.100, .052, .034], .50, .35, [.46, .41, .35]), "copper": ([.085, .095, .062], .52, .30, [.55, .36, .22]), "coal": ([.020, .019, .021], .55, 0, [.12, .11, .11]),
         "stone": ([.190, .185, .170], .90, 0, [.42, .41, .37]), "crude": ([.180, .090, .025], .30, 0, [.50, .32, .12]), "heavy": ([.045, .045, .050], .34, .30, [.34, .34, .36])}

def lump(c, r, seed, axes=None):
    """A torn lump: a ball pushed in and out, stretched, with ragged ends."""
    r = np.broadcast_to(np.array(r, float), 3); M = np.eye(3) if axes is None else np.array(axes, float); c = A(*c)
    def f(U, V):
        th = U * TAU; ph = V * np.pi; d = np.stack([np.cos(ph), np.sin(ph) * np.cos(th), np.sin(ph) * np.sin(th)], -1); k = 1 + .55 * noise(d * 1.5, seed) + .30 * noise(d * 3.4, seed + 3); k = np.maximum(k, .35)
        return c + (d * k[..., None] * r) @ M, dict(t=V, u=U, fu=U * 6.28 * r[1], fv=V * 3.14 * r[0])
    return Surf(f)
TAU = 2 * np.pi

def gore(B):
    """Flesh on the torn end of every part, and loose lumps. Not part of the body."""
    g = B.rig; isl = next(c.name for c in B.c if c.kind == "gore" and not c.share); k = dict(body=False, gore=True, share=isl)
    def end(part, p, d, r, n=3):
        d = unit(A(*d)); fr = frame(d); B.add(f"{part}_torn", lump(p + d * r * .15, (r * .75, r * 1.0, r * 1.0), len(part) + 3, fr), "gore", "body", [(7, 9)], part=part, **k); rn = np.random.default_rng(len(part) * 7 + ord(part[-1]))
        for i in range(n):
            a = TAU * (i + rn.random() * .6) / n; o = fr[1] * np.cos(a) + fr[2] * np.sin(a); L = r * rn.uniform(1.2, 2.6); s = p + o * r * .55
            B.add(f"{part}_string{i}", loft([s - d * r * .2, s + d * L * .5 + o * r * .15, s + d * L * .9 - A(0, 0, L * .35)], even(A(.34, .20, .16, .05) * r), even(A(.30, .16, .20, .05) * r), up=o, caps=(.05, .05)), "gore", "body", [((0, .3, .65, 1), 5)], part=part, **k)
    for n in ("leg_l1", "leg_r1", "leg_l2", "leg_r2", "arm_l", "arm_r"):
        p, q = g.at(n + "_a"), g.at(n + "_b"); e = unit(q - p); r = B.tear[n if n in B.tear else swap_lr(n)]; end(n, p - e * r * .35, -e, r)
    end("head", g.at("head") + A(.02, 0, 0) * B.S, (-1, 0, .1), B.tear["head"], 5)
    for i in range(5):
        pl = B.by(f"plate_{i + 1}").surf; P, _ = pl(np.linspace(.3, .7, 5)[None].repeat(3, 0), np.array([[.80], [.86], [.92]]).repeat(5, 1)); c = P.reshape(-1, 3).mean(0); w = np.ptp(P[..., 1]); B.add(f"plate_{i + 1}_meat", lump(c - A(0, 0, w * .20), (w * .36, w * .42, w * .10), i + 20), "gore", "body", [(6, 9)], part=f"plate_{i + 1}", **k)
    S = B.S ** .75; B.chunks = []
    for i, (r, s) in enumerate((((.12, .08, .07), 1), ((.085, .075, .055), 2), ((.16, .05, .045), 3), ((.07, .065, .05), 4), ((.10, .06, .08), 5))):
        n = f"chunk_{i + 1}"; B.add(n + "_m", lump((0, 0, 0), np.array(r) * S, s * 9), "gore", "body", [(8, 10)], part=n, **k); B.chunks.append(n)
        for j in range(2): a = j * 2.6 + i; B.add(f"{n}_s{j}", loft([(0, 0, 0), A(np.cos(a), np.sin(a), .2) * r[0] * S * .9, A(np.cos(a + .5), np.sin(a + .5), -.1) * r[0] * S * 1.9], even(A(.3, .22, .05) * r[1] * S), even(A(.3, .2, .05) * r[1] * S), caps=(0, .05)), "gore", "body", [((0, .5, 1), 5)], part=n, **k)
    # shards of shell: pieces of the second plate's surface, closed with their own thickness
    src = B.by("plate_2").surf
    for i, (u0, u1, v0, v1) in enumerate(((.18, .42, .28, .6), (.55, .85, .10, .42), (.40, .60, .36, .6))):
        n = f"chunk_{i + 6}"
        def f(U, V, u0=u0, u1=u1, v0=v0, v1=v1):
            on_ = V <= .5; w = np.where(on_, V * 2, (1 - V) * 2); jag = .16 * noise(np.stack([w * 3, U * 3, np.full_like(U, i)], -1), 5); uu = u0 + (u1 - u0) * np.clip(U + jag * (U - .5) * 2, 0, 1); vv = v0 + (v1 - v0) * np.clip(w + .2 * noise(np.stack([U * 4, np.full_like(U, i), w], -1), 9) * w, 0, 1); P, a = src(uu, vv); P2, _ = src(uu, 1 - vv * (.4 / .6)); return np.where(on_[..., None], P, P2), a
        ref, _ = src(np.array([[(u0 + u1) / 2]]), np.array([[(v0 + v1) / 2]])); c = ref[0, 0]; sh = Surf(lambda U, V, f=f, c=c: (lambda r: (r[0] - c, r[1]))(f(U, V)), False); sh.box = (u0, u1, v0, v1); B.add(n + "_shard", sh, "plate", "body", [((0, .25, .5, .75, 1), 5)], part=n, body=False, gore=True, share="plate_2"); B.c[-1].uvbox = sh.box; B.chunks.append(n)

def write(B, atlas, size, root_, acts, height, radius, sockets):
    names = [p for p in PARTS] + list(getattr(B, "extra", [])); g = B.rig; lods = []; nodes = []
    for p in names + B.chunks:
        o = A(0, 0, 0) if p.startswith("chunk") else g.at(p if p in g.names else p + "_a"); m = assemble(B.c, g, atlas, size, 0, lambda c, p=p: c.part == p and (c.gore or c.body), o); m["P"] = m["P"] * getattr(B, "export", 1.0); lods.append(m); nodes.append(p)   # v0.3.1: at the scale the model is written at
    write_glb(os.path.join(root_, "assets", "models", B.name + ".gore.glb"), lods, "own.body", None, nodes); kids = lambda p: [n for n in g.names if n == p or n.startswith(p + "_") or (p == "head" and n.startswith(("jaw_", "palp_", "feel_")))]
    for c in B.c:                                                # the promise the picture relies on: a part is whole joints
        if c.part in names and c.body: J, W = weights(c, grid_mesh(c, 0)["P"], g) if grid_mesh(c, 0) is not None else (None, None); assert J is None or {g.names[j] for j in np.unique(J[W > 0])} <= set(kids(c.part)), c.name
        if not c.part and c.body and (m := grid_mesh(c, 0)) is not None: J, W = weights(c, m["P"], g); assert not {g.names[j] for j in np.unique(J[W > 0])} & {x for p in names for x in kids(p)}, c.name
    # v0.1.2 bugart: only the parts the rules know go in the body file (data/battle/bodies.json bugParts); an extra piece (the Porter's basket) is torn off
    # in the gore file but never named as a part, so the game never warns that it doesn't know it
    js = dict(height=height, radius=radius, acts=acts, parts=[dict(name=p, kind="plate" if p.startswith("plate") else "limb" if p[:3] in ("leg", "arm") else "head" if p == "head" else "growth", joints=kids(p)) for p in names if p in PARTS or p in getattr(B, "known", ())],   # v0.3.3 (v033-bomber): parts the rules know beyond the twelve (the Mourner's wings, bits 12 and 13)
              sockets=sockets, looks={k: dict(shell=a, rough=b, metal=c, wear=d) for k, (a, b, c, d) in getattr(B, "looks", LOOKS).items()}, glow=getattr(B, "glow", [0, 0, 0]))
    open(os.path.join(root_, "assets", "models", B.name + ".body.json"), "w", newline="\n").write(json.dumps(js, indent=1).replace("\n   ", " ").replace("\n  ", " ") if False else json.dumps(js, indent=1)); print("gore pieces", {n: len(l["tri"]) for n, l in zip(nodes, lods)})
