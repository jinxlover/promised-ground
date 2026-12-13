"""Builds one bug: python build.py hurrier [--size 2048] [--skip-ao] [--draft] [--count]. Writes assets/models/<name>.glb and its texture set.

Stages: geometry (numpy) -> occlusion (Blender, ao.py, processor) -> colour, normals, export.
"""
import importlib, json, os, subprocess, sys, time
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from kit import *
import paint
from PIL import Image
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..")); WORK = r"E:\Dirtside-data\blender\bugs"; BLENDER = r"E:\Blender\4.2\blender.exe"

def srgb(x): x = np.clip(x, 0, 1); return np.where(x < .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055)
def convexity(P, N, S):
    """-1 groove .. 1 ridge, from how the normal turns over two distances."""
    out = 0
    for sig, gain in ((1.2, .0040), (4.0, .0090)):
        p = np.stack([ndi.gaussian_filter(P[..., k], sig, mode="nearest") for k in range(3)], -1); n = unit(np.stack([ndi.gaussian_filter(N[..., k], sig, mode="nearest") for k in range(3)], -1)); c = 0
        for ax in (0, 1):
            dp, dn = np.gradient(p, axis=ax), np.gradient(n, axis=ax); c = c + (dp * dn).sum(-1) / np.maximum((dp * dp).sum(-1), 1e-10)
        out = out + np.tanh(c * gain * S)
    return np.clip(out * .7, -1, 1)

def counts(comps):
    for k in range(3):
        t = {c: len(m["tri"]) for c in comps if c.body and (m := grid_mesh(c, k)) is not None}; g = {}
        for c, v in t.items(): p = c.part or c.name; g[p] = g.get(p, 0) + v
        print(f"LOD{k}: {sum(t.values())} triangles", {p: v for p, v in sorted(g.items(), key=lambda x: -x[1])[:16]})

def occlusion(B, comps, fine, atlas, work, draft):
    ex = {}; names = []
    for c in comps:
        if not c.body or c.lods[0] is None: continue                          # v0.3.10: a piece only the far levels have (snuffer.py far_*) shades nothing
        src = fine[c.share or c.name]; st = 1 if draft else 2; st *= 2 if c.share else 1; nv, nu = src[0].shape[:2]; iv, iu = np.unique(np.r_[np.arange(0, nv, st), nv - 1]), np.unique(np.r_[np.arange(0, nu, st), nu - 1])
        U, V = island_grid(atlas[c.share or c.name]); ex[c.name] = (c.surf(U[np.ix_(iv, iu)], V[np.ix_(iv, iu)])[0] if c.share else src[0][np.ix_(iv, iu)]).astype(F); names.append([c.name, c.kind, bool(c.share), c.part or "", int(outward(c))])
    np.savez(os.path.join(work, "ao_in.npz"), **ex); json.dump(dict(names=names, S=B.S), open(os.path.join(work, "ao_in.json"), "w"))
    r = subprocess.run([sys.executable, os.path.join(ROOT, "tools", "run.py"), "--max", "10", "--", BLENDER, "-b", "--factory-startup", "--python-exit-code", "3", "--python", os.path.join(HERE, "ao.py"), "--", work], capture_output=True, text=True)
    print("\n".join(l for l in r.stdout.splitlines() if l.startswith(("AO", "run.py", "Error", "Trace"))));
    if r.returncode: print(r.stdout[-3000:], r.stderr[-2000:]); sys.exit("occlusion failed")

def main():
    a = sys.argv[1:]; kind = a[0]; size = int(a[a.index("--size") + 1]) if "--size" in a else 2048; draft = "--draft" in a; size //= 2 if draft else 1
    t0 = time.time(); B = importlib.import_module(kind).build(); rig, comps = B.rig, B.c; print(f"{len(comps)} pieces, {len(rig.names)} joints"); assert len(rig.names) <= 48
    by = {c.name: c for c in comps}; assert len(by) == len(comps), sorted(c.name for c in comps if sum(d.name == c.name for d in comps) > 1); counts(comps)
    if "--count" in a: return
    atlas = pack(comps, size); work = os.path.join(WORK, B.name); os.makedirs(work, exist_ok=True); fine = {}
    for c in comps:
        if c.share: continue
        U, V = island_grid(atlas[c.name]); P, at = c.surf(U, V); out = outward(c); N = normals(P, out, c.surf.closed); at.update(c.attr); DS = B.S ** .72; at["band"] = at.get("band", 1.64) * B.S / DS; h, m = paint.relief(c.kind, P, at, DS); Q = P + N * np.asarray(h)[..., None]
        if c.surf.closed: Q[:, -1] = Q[:, 0]
        fine[c.name] = (Q, normals(Q, out, c.surf.closed), at, m)
    print(f"fine surfaces {sum(f[0].shape[0] * f[0].shape[1] for f in fine.values()) / 1e6:.1f} M points, {time.time() - t0:.0f} s")
    aof = os.path.join(work, "ao_out.npz")
    if "--skip-ao" not in a: occlusion(B, comps, fine, atlas, work, draft)
    ao = np.load(aof) if os.path.exists(aof) else {}
    Dif = np.full((size, size, 4), .05, F); Nor = np.tile(np.array([.5, .5, 1], F), (size, size, 1)); Arm = np.tile(np.array([1, .6, 0], F), (size, size, 1))
    for n, (Q, NQ, at, m) in fine.items():
        c = by[n]; r = atlas[n]; nv, nu = Q.shape[:2]; o = np.ones((nv, nu), F); lm = grid_mesh(c, 0)
        if lm is None: continue
        if n in ao:
            g = ao[n]; o = ndi.map_coordinates(g, np.meshgrid(np.linspace(0, g.shape[0] - 1, nv), np.linspace(0, g.shape[1] - 1, nu), indexing="ij"), order=1, mode="nearest")
        cv = convexity(Q, NQ, B.S); alb, rough, mask = paint.colour(c.kind, Q, at, m, B.S ** .72, cv, o)
        place(Dif, np.concatenate([alb, np.asarray(mask)[..., None]], -1), r); place(Nor, tangent_map(c, lm, NQ, r) * .5 + .5, r)
        place(Arm, np.stack([np.clip(.18 + .82 * o * (1 - .35 * np.clip(-cv, 0, 1)), 0, 1), np.clip(rough, .05, 1), np.clip(np.asarray(at.get("steel", 0)) * .85 * o, 0, 1) * np.ones_like(o)], -1), r)
    d = os.path.join(ROOT, "assets", "textures", "models", B.name, "body"); os.makedirs(d, exist_ok=True); Dif[..., :3] = srgb(Dif[..., :3])
    for n, im in (("Diffuse", Dif), ("nor_gl", Nor), ("arm", Arm)): Image.fromarray((np.clip(im, 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(d, n + ".png"))
    lods = [assemble(comps, rig, atlas, size, k) for k in range(3)]; E = getattr(B, "export", 1.0); out_rig = rig                  # v0.3.1: a bug built at another scale is written at its own (chrism.py)
    if E != 1.0: out_rig = Rig(); out_rig.names, out_rig.parent, out_rig.pos = list(rig.names), list(rig.parent), [p * E for p in rig.pos]; lods = [dict(l, P=l["P"] * E) for l in lods]
    write_glb(os.path.join(ROOT, "assets", "models", B.name + ".glb"), lods, "own.body", out_rig)
    if hasattr(B, "finish"): B.finish(atlas, size, ROOT)
    import extras; extras.run(B.name)                                         # v0.1.2 bugart: the night glow dots and the kill sockets
    print("triangles", [len(l["tri"]) for l in lods], f"size {np.ptp(lods[0]['P'], axis=0).round(2)}  {time.time() - t0:.0f} s")
if __name__ == "__main__": main()                              # v0.3.10: dart.py bakes with the same stages
