"""The ground's own textures. Run: python tools/textures/build_ground.py   (numpy and Pillow, about a minute)
   python tools/textures/build_ground.py --planet [--out FOLDER]   only Build 5's planet (item 32): fungus, ashclods, tephra, ashmud
   python tools/textures/build_ground.py planks [...]   only the textures named (v0.3.7)

Writes assets/textures/ground/<name>_a.png (colour, alpha = height) and <name>_n.png (normal x and z, roughness, occlusion):
two fetches a material, and the height lets one material break through another with crisp, natural edges.
grass: thousands of blades drawn lying on each other, seen from above. clods, chalk: heaps of broken lumps. mud, planks: packed from
the photographic sets that were here already. noise.png: four tiling noises (soft, lumps, fine, cracks).
Everything tiles. One tile is 2.56 m (planks 2 m).
Build 5 (item 32, look-wire): the hellish planet's set for the same five slots (Ground/GroundPass.cs Planet): fungus (a living fungal mat of soft rounded
caps, folds and fleshy gaps) for grass, ashclods (broken black ash and basalt lumps) for clods, tephra (pale grey pumice and dug tephra) for chalk, ashmud (wet
black ash, from the mud set) for mud; planks stay. The colours are near grey on purpose: the planet's look (planet.json "look") tints them. Until the owner approves
the new look they live on the art branch, and the game keeps today's textures (GroundPass.TextureFiles).
"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, "..", "..", "assets", "textures"); OUT = os.path.join(ROOT, "ground"); N = 1024
PLANET = "--planet" in sys.argv
if "--out" in sys.argv: OUT = os.path.abspath(sys.argv[sys.argv.index("--out") + 1])
ONLY = [a for a in sys.argv[1:] if not a.startswith("--") and not ("--out" in sys.argv and a == sys.argv[sys.argv.index("--out") + 1])]
def want(name): return not ONLY or name in ONLY
os.makedirs(OUT, exist_ok=True)


def spectral(n, seed, beta, low=1.0, high=1e9):
    rng = np.random.default_rng(seed); f = np.hypot(np.fft.fftfreq(n)[:, None] * n, np.fft.fftfreq(n)[None, :] * n); f[0, 0] = 1
    amp = np.where((f >= low) & (f <= high), f ** (-beta / 2), 0); amp[0, 0] = 0
    out = np.real(np.fft.ifft2(np.fft.fft2(rng.standard_normal((n, n))) * amp)); lo, hi = np.percentile(out, (0.5, 99.5)); return np.clip((out - lo) / (hi - lo), 0, 1)


def blur(a, r):
    f2 = (np.fft.fftfreq(a.shape[0])[:, None] ** 2 + np.fft.fftfreq(a.shape[1])[None, :] ** 2); return np.real(np.fft.ifft2(np.fft.fft2(a) * np.exp(-2 * (np.pi * r) ** 2 * f2)))


def cells(n, count, seed):
    """Periodic cell noise: distance to the nearest and second nearest point, and which point (tile units)."""
    rng = np.random.default_rng(seed); g = int(np.ceil(np.sqrt(count))); jit = rng.random((g, g, 2)); ids = rng.random((g, g))
    ys, xs = np.mgrid[0:n, 0:n].astype(np.float32) / n * g; cx, cy = xs.astype(int), ys.astype(int)
    d1 = np.full((n, n), 9.0); d2 = d1.copy(); who = np.zeros((n, n))
    for oy in range(-2, 3):
        for ox in range(-2, 3):
            ix, iy = (cx + ox) % g, (cy + oy) % g; d = np.hypot(cx + ox + jit[iy, ix, 0] - xs, cy + oy + jit[iy, ix, 1] - ys)
            near = d < d1; d2 = np.where(near, d1, np.minimum(d2, d)); who = np.where(near, ids[iy, ix], who); d1 = np.where(near, d, d1)
    return d1, d2, who


def lin(c): c = np.asarray(c, float) / 255; return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
def srgb(c): c = np.clip(c, 0, 1); return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def save(name, albedo, height, rough, metres_deep, ao=None, normal=None, metres=2.56):
    """albedo linear; height 0..1, metres_deep from lowest to highest."""
    n = height.shape[0]
    if normal is None:
        k = metres_deep * n / metres / 2; gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * k; gz = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * k
        inv = 1 / np.sqrt(1 + gx * gx + gz * gz); normal = np.stack([-gx * inv, -gz * inv], -1)
    if ao is None:
        ao = np.ones_like(height)
        for r, w in ((4, 5.0), (14, 3.0)): ao *= np.clip(1 - w * metres_deep * 6 * np.maximum(blur(height, r) - height, 0), 0.25, 1)
    a = np.dstack([srgb(albedo), height]); b = np.dstack([normal * 0.5 + 0.5, rough, ao])
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(OUT, name + "_a.png"), optimize=True)
    Image.fromarray((np.clip(b, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(OUT, name + "_n.png"), optimize=True)
    print(name, "albedo", albedo.reshape(-1, 3).mean(0).round(3), "height", height.mean().round(2))


def grass():
    S = 2 * N; rng = np.random.default_rng(5); col = Image.new("RGB", (S, S), (46, 40, 30)); hgt = Image.new("L", (S, S), 10); dc, dh = ImageDraw.Draw(col), ImageDraw.Draw(hgt)
    lean = spectral(256, 8, 3.0, 1, 20); tone = spectral(256, 9, 2.6, 2, 40); count = 30000
    for i in range(count):
        t = i / count; x, y = rng.random(2) * S; u, v = int(x / S * 256), int(y / S * 256)
        a = lean[v, u] * 9 + rng.normal(0, 0.75); length = rng.uniform(70, 190) * (0.6 + 0.6 * t); w = rng.uniform(3.2, 6.5); bend = rng.normal(0, 0.5)
        r = rng.random(); k = tone[v, u] + rng.normal(0, 0.12)
        if r < 0.14 + 0.25 * k: c = np.array((168, 152, 108))          # last year's straw
        elif r < 0.75: c = np.array((112, 115, 68))                    # ash olive
        else: c = np.array((84, 94, 56))
        c = np.clip(c * rng.uniform(0.78, 1.18) * (0.42 + 0.62 * t), 0, 255); left, right = [], []; px, py, aa = x, y, a
        for s in range(6):
            f = s / 5; ww = w * (1 - f ** 1.6) + 0.4; nx, ny = -np.sin(aa), np.cos(aa); left.append((px + nx * ww / 2, py + ny * ww / 2)); right.append((px - nx * ww / 2, py - ny * ww / 2))
            px += np.cos(aa) * length / 5; py += np.sin(aa) * length / 5; aa += bend / 5
        poly = left + right[::-1]; half = left + [((p[0] + q[0]) / 2, (p[1] + q[1]) / 2) for p, q in zip(left, right)][::-1]; light = tuple(int(q) for q in np.clip(c * 1.16, 0, 255)); h = int(30 + 215 * t * rng.uniform(0.75, 1))
        xs = [p[0] for p in poly]; ys = [p[1] for p in poly]
        for ox in ((0, -S) if max(xs) > S else (0, S) if min(xs) < 0 else (0,)):
            for oy in ((0, -S) if max(ys) > S else (0, S) if min(ys) < 0 else (0,)):
                q = [(p[0] + ox, p[1] + oy) for p in poly]; dc.polygon(q, fill=tuple(int(z) for z in c)); dc.polygon([(p[0] + ox, p[1] + oy) for p in half], fill=light); dh.polygon(q, fill=h)
    down = lambda im: np.asarray(im, float).reshape(N, 2, N, 2, -1).mean((1, 3))
    al = lin(down(col)); h = down(hgt)[..., 0] / 255; h = blur(h, 0.6)
    # Bare patches show through where the mat is thin: the height falls there, so earth wins first.
    thin = spectral(N, 12, 2.4, 3, 60); h = np.clip(h * (0.55 + 0.6 * thin), 0, 1)
    save("grass", al, h, 0.72 + 0.16 * spectral(N, 13, 1.5, 8), 0.05)


def heap(name, seed, colours, dark, deep, pale_share, rough):
    """Broken lumps of several sizes lying on and between each other."""
    h = 0.10 * spectral(N, seed, 2.0, 4) + 0.05 * spectral(N, seed + 7, 3.0, 2); al = np.zeros((N, N, 3)); tone = spectral(N, seed + 1, 2.2, 3); warpx, warpy = spectral(N, seed + 2, 3.6, 8) - 0.5, spectral(N, seed + 3, 3.6, 8) - 0.5
    ys, xs = np.mgrid[0:N, 0:N]; al[:] = lin(dark)
    for k, (count, size) in enumerate(((9000, 0.07), (2600, 0.14), (600, 0.27), (130, 0.45))):
        d1, d2, who = cells(N, count, seed + 10 + k); m = 5 + 10 * k; sx, sy = (xs + warpx * m * 2).astype(int) % N, (ys + warpy * m * 2).astype(int) % N; d1, d2, who = d1[sy, sx], d2[sy, sx], who[sy, sx]
        radius = 0.25 + 0.33 * ((who * 37.7) % 1); here = ((who * 91.3) % 1) < (0.9, 0.7, 0.5, 0.3)[k]; edge = np.minimum(radius - d1, (d2 - d1) * 0.5)
        dome = np.clip(edge / radius * 2.2, 0, 1) ** 0.6 * (1 + 0.25 * (spectral(N, seed + 20 + k, 1.8, 10) - 0.5)); top = h * 0.35 + size * dome * (0.6 + 0.6 * who); on = here & (edge > 0) & (top > h)
        c = lin(colours[0]) * (1 - who[..., None]) + lin(colours[1]) * who[..., None]; pale = ((who * 17.1) % 1) < pale_share; c = np.where(pale[..., None], lin(colours[2]), c) * (0.72 + 0.5 * tone[..., None]) * (0.6 + 0.4 * np.clip(dome, 0, 1))[..., None]
        al = np.where(on[..., None], c, al); h = np.where(on, top, h)
    h = h + 0.05 * (spectral(N, seed + 5, 1.2, 20) - 0.5); h = np.clip((h - h.min()) / (np.percentile(h, 99.8) - h.min()), 0, 1)
    al *= (0.75 + 0.5 * spectral(N, seed + 6, 1.3, 10))[..., None]; save(name, al, h, rough + 0.1 * (tone - 0.5), deep)


def tileable(maps, band=0.12):
    """v0.3.7 (F40): makes a photographed set wrap. Along each axis, a band at each edge is cross-faded into the same set shifted along that axis by the offset
    where it best matches (one shift for every map of the set), so the last row meets the first; away from the edges the photo is untouched. Floats (h, w, c)."""
    out = list(maps)
    for axis in (1, 0):
        a = out[0].mean(-1); n = a.shape[axis]; b = max(2, int(n * band)); lo = a[::4, ::4]; m = lo.shape[axis]; j = np.r_[0:b // 4, m - b // 4:m]; ref = np.take(lo, j, axis)
        s = 4 * min(range(m // 4, 3 * m // 4), key=lambda s: np.abs(ref - np.take(np.roll(lo, s, axis), j, axis)).mean())
        t = np.arange(n); e = np.clip(np.minimum(t, n - 1 - t) / b, 0, 1); w = 1 - e * e * (3 - 2 * e); w = w[None, :, None] if axis == 1 else w[:, None, None]
        out = [x * (1 - w) + np.roll(x, s, axis) * w for x in out]
    return out


def fit(a, size):
    """A tiling picture (h, w, c floats) resized to size, wrapping round its edges (a plain resize clamps them, which leaves a line at every tile)."""
    n = a.shape[0]; p = n // 16; q = p * size // n; big = np.pad(a, ((p, p), (p, p), (0, 0)), mode="wrap")
    return np.dstack([np.asarray(Image.fromarray(big[..., c].astype(np.float32)).resize((size + 2 * q, size + 2 * q), Image.LANCZOS)) for c in range(a.shape[2])])[q:q + size, q:q + size]


def packed(name, folder, scale, tint, sat, size, metres, seamless=False):
    read = lambda f, mode: np.asarray(Image.open(os.path.join(ROOT, folder, f)).convert(mode).resize((N, N), Image.LANCZOS), float)
    if seamless:   # v0.3.7 (F40): the photo made to wrap first, then resized wrapping round (planks showed an edge every tile)
        files = ["Diffuse.jpg", "nor_gl.jpg", "arm.jpg"] + (["Displacement.jpg"] if os.path.exists(os.path.join(ROOT, folder, "Displacement.jpg")) else [])
        got = [fit(x, N) for x in tileable([np.asarray(Image.open(os.path.join(ROOT, folder, f)).convert("RGB"), float) for f in files])]
        read = lambda f, mode: np.clip(got[files.index(f)] if mode == "RGB" else got[files.index(f)] @ np.array([0.299, 0.587, 0.114]), 0, 255)
    al = lin(read("Diffuse.jpg", "RGB")); l = al @ np.array([0.2126, 0.7152, 0.0722]); al = (l[..., None] + (al - l[..., None]) * sat) * np.array(tint) * scale
    nm = read("nor_gl.jpg", "RGB") / 127.5 - 1; arm = read("arm.jpg", "RGB") / 255; f = os.path.join(ROOT, folder, "Displacement.jpg"); h = read("Displacement.jpg", "L") / 255 if os.path.exists(f) else 1 - np.abs(nm[..., 1])
    lo, hi = np.percentile(h, (0.5, 99.5)); h = np.clip((h - lo) / (hi - lo), 0, 1)
    save(name, al, h, arm[..., 1], 0.05, arm[..., 0], np.stack([nm[..., 0], -nm[..., 1]], -1), metres)


def fungus():
    """Build 5: the living fungal mat. Soft rounded caps of many sizes crowding each other, brain-like folds over them, fleshy gaps between; matte."""
    seed = 300; h = 0.08 * spectral(N, seed, 2.2, 3); tone = spectral(N, seed + 1, 2.0, 3); ys, xs = np.mgrid[0:N, 0:N]
    mat, flesh, cap = lin((160, 152, 162)), lin((170, 140, 134)), lin((215, 210, 220)); al = np.zeros((N, N, 3)); al[:] = flesh * 0.55
    warpx, warpy = spectral(N, seed + 2, 3.4, 6) - 0.5, spectral(N, seed + 3, 3.4, 6) - 0.5
    for k, (count, size) in enumerate(((7000, 0.06), (1800, 0.12), (420, 0.22), (90, 0.36))):
        d1, d2, who = cells(N, count, seed + 10 + k); m = 6 + 12 * k; sx, sy = (xs + warpx * m * 2).astype(int) % N, (ys + warpy * m * 2).astype(int) % N; d1, d2, who = d1[sy, sx], d2[sy, sx], who[sy, sx]
        radius = 0.35 + 0.3 * ((who * 37.7) % 1); here = ((who * 91.3) % 1) < (0.95, 0.8, 0.6, 0.4)[k]; edge = np.minimum(radius - d1, (d2 - d1) * 0.6)
        dome = np.clip(edge / radius * 1.6, 0, 1) ** 0.45; top = h * 0.3 + size * dome * (0.7 + 0.5 * who); on = here & (edge > 0) & (top > h)
        pale = ((who * 17.1) % 1) < (0.04, 0.08, 0.16, 0.25)[k]; c = mat * (0.8 + 0.4 * who[..., None]); c = np.where(pale[..., None], cap, c)
        c = c * (0.55 + 0.5 * np.clip(dome, 0, 1))[..., None] + flesh * (0.25 * (1 - np.clip(dome * 3, 0, 1)))[..., None]   # fleshy at the rims
        al = np.where(on[..., None], c, al); h = np.where(on, top, h)
    folds = np.abs(spectral(N, seed + 30, 2.8, 12, 90) - 0.5) * 2; h = h + 0.03 * (1 - folds) ** 3; al *= (0.8 + 0.25 * folds ** 0.5)[..., None]
    h = np.clip((h - h.min()) / (np.percentile(h, 99.8) - h.min()), 0, 1); al *= (0.85 + 0.3 * tone)[..., None]
    save("fungus", al, h, 0.82 + 0.1 * spectral(N, seed + 4, 1.5, 8), 0.07)


if PLANET:
    fungus()
    heap("ashclods", 400, ((70, 67, 66), (92, 88, 87), (128, 124, 122)), (46, 44, 44), 0.085, 0.06, 0.92)
    heap("tephra", 500, ((182, 178, 172), (208, 204, 198), (140, 136, 132)), (96, 94, 92), 0.075, 0.25, 0.95)
    packed("ashmud", "brown_mud_03", 1.35, (0.95, 0.93, 0.96), 0.15, N, 2.56)
    sys.exit(0)

if want("grass"): grass()
if want("clods"): heap("clods", 100, ((98, 80, 60), (116, 96, 72), (146, 134, 114)), (72, 57, 42), 0.085, 0.05, 0.9)
if want("chalk"): heap("chalk", 200, ((176, 168, 148), (204, 198, 182), (126, 106, 80)), (92, 76, 56), 0.075, 0.22, 0.9)
if want("mud"): packed("mud", "brown_mud_03", 0.95, (1.06, 0.93, 0.76), 1.0, N, 2.56)
if want("planks"): packed("planks", "weathered_brown_planks", 1.0, (1, 0.95, 0.86), 0.8, N, 2.0, seamless=True)
if want("noise"):
    d1, d2, _ = cells(512, 400, 77)
    noise = np.dstack([spectral(512, 1, 3.0, 2), spectral(512, 2, 2.2, 8), spectral(512, 3, 1.0, 24), np.clip((d2 - d1) * 1.6, 0, 1)])
    Image.fromarray((noise * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(OUT, "noise.png")); print("noise")
