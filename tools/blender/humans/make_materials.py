"""The bastion's materials: one shared set of tiling layers for everything in assets/places (src/Dirtside/Places reads them).

    python tools/blender/humans/make_materials.py [--sheet FILE] [--heights] [layer ...]

Each layer is made from a height field and masks (numpy, seamless, 1024 px): assets/textures/places/<nn>_<name>.c.png = sRGB colour,
alpha roughness; <nn>_<name>.d.png = normal x, normal y (OpenGL), occlusion, metal; v0.3.8: <nn>_<name>.h.png = height (8 bit over the layer's
own depth). Tile size in metres is in LAYERS; tile, depth (m) and the close-up detail kind and strength go to layers.json.
"""
import json, os, sys
import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..")); TEX = os.path.join(ROOT, "assets", "textures"); OUT = os.path.join(TEX, "places"); N = 1024
Y, X = np.mgrid[0:N, 0:N] / N
LAYERS = []   # (name, tile metres, function)


def layer(name, tile):
    def wrap(f): LAYERS.append((name, tile, f)); return f
    return wrap


def noise(seed, beta=2.0, low=1, high=512, sx=1.0, sy=1.0):
    """Seamless fractal noise, 0..1 by rank-ish scaling; sx, sy > 1 stretch along x or y."""
    r = np.random.default_rng(seed); f = np.fft.fftfreq(N) * N; fx, fy = np.meshgrid(f * sx, f * sy); k = np.hypot(fx, fy); k[0, 0] = 1; a = np.where((k >= low) & (k <= high), k ** (-beta / 2 - .5), 0)
    n = np.fft.ifft2(np.fft.fft2(r.normal(size=(N, N))) * a).real; n = (n - n.mean()) / n.std(); return np.clip(.5 + n * .2, 0, 1)


def step(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(a, b, t): t = t[..., None] if np.ndim(a) == 3 or np.ndim(b) == 3 or np.ndim(a) == 1 else t; return a * (1 - t) + b * t
def rgb(*c): return np.array(c, float) / 255
def flat(c): return np.broadcast_to(c, (N, N, 3)).astype(float)


def blur(a, r):
    f = np.fft.fftfreq(N); g = np.exp(-2 * (np.pi * r) ** 2 * (f[:, None] ** 2 + f[None] ** 2)); return np.fft.ifft2(np.fft.fft2(a) * g).real


def cells(nx, ny, stagger=0.5):
    """Brick / plate layout: distance in cells-units to the nearest joint in metres-of-tile (0..), and a cell id noise."""
    row = np.floor(Y * ny); x = X * nx + (row % 2) * stagger; col = np.floor(x) % nx; fx = x - np.floor(x); fy = Y * ny - row; dx = np.minimum(fx, 1 - fx) / nx; dy = np.minimum(fy, 1 - fy) / ny; r = np.random.default_rng(nx * 91 + ny); ids = r.random((ny, nx)); return np.minimum(dx, dy), ids[row.astype(int), col.astype(int)], dx, dy


def stamp(points, r, f):
    """max over round stamps: f(d/r) at each (x, y) in 0..1, wrapped."""
    out = np.zeros((N, N)); R = int(np.ceil(r * N)) + 1
    for px, py in points:
        cx, cy = px * N, py * N; xs = np.arange(int(cx) - R, int(cx) + R + 1); ys = np.arange(int(cy) - R, int(cy) + R + 1); d = np.hypot(xs[None] + .5 - cx, ys[:, None] + .5 - cy) / (r * N); v = np.where(d < 1, f(np.minimum(d, 1)), 0); ix = np.ix_(ys % N, xs % N); out[ix] = np.maximum(out[ix], v)
    return out


def dome(d): return np.sqrt(np.maximum(0, 1 - d * d))


DEPTH = {}   # v0.3.8 (G22): each layer's relief depth in metres (the span of its height), written to layers.json as "depth"


def save_height(i, name, h):
    """v0.3.8 (places G22): <nn>_<name>.h.png, 8-bit height over the layer's own span (1 the highest point), the span in metres kept for layers.json.
    place.frag marches into it up close. A flat layer gets a flat map and depth 0."""
    lo, hi = float(h.min()), float(h.max()); span = hi - lo; DEPTH[name] = round(span, 5) if span > 1e-5 else 0.0
    v = (h - lo) / span if span > 1e-5 else np.zeros_like(h); os.makedirs(OUT, exist_ok=True)
    Image.fromarray((np.clip(v, 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, f"{i:02d}_{name}.h.png"), optimize=True)


def height_of_normals(n, tile):
    """v0.3.8 (G22): a photographed layer has a normal map but no height: integrate its slopes (seamless, in the frequency domain) back to metres.
    Same channels as save() writes: x = -dh/du, y = +dh/dv (rows). Slopes added up drift over long distances (the photo's tilt and the map's own
    error), so what is broader than about 15 cm is taken out: the march needs the grain of the surface, not a slow swell that slides the picture."""
    nx, ny = n[..., 0] * 2 - 1, n[..., 1] * 2 - 1; nz = np.sqrt(np.maximum(.05, 1 - nx * nx - ny * ny)); px = tile / N; gx, gy = -nx / nz, ny / nz
    f = np.fft.fftfreq(N) * 2 * np.pi / px; wx, wy = np.meshgrid(f, f); k2 = wx * wx + wy * wy; k2[0, 0] = 1
    H = (-1j * wx * np.fft.fft2(gx) - 1j * wy * np.fft.fft2(gy)) / k2; H[0, 0] = 0; h = np.fft.ifft2(H).real; return h - blur(h, .15 / px)


def save(i, name, tile, col, rough, metal, h, ao=None, relief=None, write=True):
    """h in metres. write=False: only the height (a layer kept as shipped, v0.3.8). relief: the height the march reads, when it is not all of h
    (a plate's dish is in its normal only: as relief it would slide the whole plate's picture about)."""
    save_height(i, name, h if relief is None else relief)
    if not write: return
    px = tile / N; gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * px); gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * px); inv = 1 / np.sqrt(1 + gx * gx + gy * gy)
    if ao is None: ao = np.clip(1 - np.maximum(0, blur(h, .012 / px) - h) * 55, .25, 1) * np.clip(1 - np.maximum(0, blur(h, .05 / px) - h) * 12, .5, 1)
    c = np.dstack([np.clip(col, 0, 1), np.clip(rough, .05, 1)]); d = np.dstack([-gx * inv * .5 + .5, gy * inv * .5 + .5, ao, np.clip(metal, 0, 1)]); os.makedirs(OUT, exist_ok=True)
    for k, a in (("c", c), ("d", d)): Image.fromarray((a * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, f"{i:02d}_{name}.{k}.png"), optimize=True)


@layer("concrete", 4.0)
def concrete(s):
    """Poured between boards: board lines, tie holes, pour lines, blow holes, spalls, weeping stains. v0.3.7 (F08): a cooler grey; its blotches one per tile."""
    n1, n2, n3 = noise(1, 2.2, 1), noise(2, 1.2, 20), noise(3, 2.0, 2, sx=.35); d, ids, dx, dy = cells(1, 16, 0); grain = noise(4, 1.5, 8, sy=3.0, sx=.12); r = np.random.default_rng(5)
    line = step(dy * 4, .010, .003); pour = step(np.abs(((Y * 4) % 2) - 1 + (noise(6, 2.4, 2, 24) - .5) * .06), .035, .01); hole = stamp([(x, y) for x in (.125, .375, .625, .875) for y in (.156, .406, .656, .906)], .008, lambda d: 1 - d ** 6)
    pits = stamp(r.random((420, 2)), .0022, lambda d: 1 - d * d); spall = step(noise(7, 2.6, 4), .76, .79)
    h = (ids - .5) * .009 - line * .005 + grain * .0035 + n2 * .0030 - pits * .004 - hole * .025 - spall * .010 * (0.6 + .8 * n2) - pour * .003
    base = mix(rgb(90, 89, 86), rgb(108, 106, 102), step(n1, .22, .78)); base = base * (.96 + .08 * ids[..., None]) * (.95 + .10 * grain[..., None]); base = mix(base, rgb(148, 145, 139), spall * .40); base = mix(base, rgb(62, 59, 56), np.clip(step(n3, .52, .95) * .5 + line * .45 + pits * .5 + hole * .9 + pour * .4, 0, 1)); base = mix(base, rgb(110, 66, 38), stamp([(x, y + .012 + .012 * k) for x in (.125, .625) for y in (.156, .656) for k in range(7)], .011, lambda d: 1 - d) * .5)
    return base, .86 - .12 * step(n3, .56, .78), n1 * 0, h


def plates(nx, ny, rivet_r, pitch, tile, seam=.010, inset=.055, stagger=0.0):
    d, ids, dx, dy = cells(nx, ny, stagger); pts = []
    for r in range(ny):
        for c in range(nx):
            ox = (c + (r % 2) * stagger) / nx; oy = r / ny; w, hh = 1 / nx, 1 / ny; i = inset / tile; kx, ky = max(2, round((w * tile - 2 * inset) / pitch)), max(2, round((hh * tile - 2 * inset) / pitch))
            for k in range(kx + 1): x = ox + i + (w - 2 * i) * k / kx; pts += [(x, oy + i), (x, oy + hh - i)]
            for k in range(1, ky): y = oy + i + (hh - 2 * i) * k / ky; pts += [(ox + i, y), (ox + w - i, y)]
    return d * tile, ids, stamp(pts, rivet_r / tile, dome), stamp(pts, rivet_r * 1.9 / tile, lambda d: 1 - d)


@layer("plate", 8.0)
def plate(s):
    """Riveted armour plate, 1 m by 2 m in straight rows, soot black-grey paint, worn, a little rust weeping under the rivets.
    v0.3.7 (F09, F08): an 8 m tile of 32 plates (was 4 m of 8, seen ~170 times on the ship); rows not offset (the half-plate stagger read as brickwork); each plate's own
    shade .1 (was .4: a checkerboard on the ship's ends); a faint rim (it read as mortar); about half the chips, less metal; soot paint, sRGB about 40-70, less rust.
    Every noise keeps its size in metres (frequencies doubled with the tile), except the blotches: one per tile, low contrast.
    v0.3.8 (places G12): each plate its own gloss (roughness .40-.62, not its own colour) and a 1-2 degree dish with a slight lean; a real 1.5 cm lap step
    where each plate lies over the one below; weld beads on some upright seams; chips on edges, rivets, the lap and handled places, rare mid-plate (they
    were scattered evenly like terrazzo); grime held in the seams by a millimetre cavity shade; dark oily gloss weeping below some rivets."""
    d, ids, riv, ring = plates(8, 4, .021, .165, 8.0); n1, n2, n3 = noise(11, 2.2, 1), noise(12, 1.6, 24), noise(13, 1.9, 6, sx=.15); seam = step(d, .011, .004); buckle = noise(14, 3.2, 4, 28)
    _, _, dx, dy = cells(8, 4, 0.0); row = np.floor(Y * 4); fy = Y * 4 - row; fx = X * 8 - np.floor(X * 8); key = lambda m: (np.sin(ids * m) * 43758.5453) % 1
    ux, uy = (fx - .5) * 1.0, (fy - .5) * 2.0                                                                # metres from the plate's middle (1 m by 2 m)
    dish = -(ux / .5) ** 2 * .0065 * (.6 + .7 * key(12.9)) - (uy / 1.0) ** 2 * .013 * (.6 + .7 * key(78.2))     # 1-2 degrees at its edges
    lean = (key(31.4) - .5) * .02 * ux + (key(47.7) - .5) * .02 * uy                                          # about half a degree either way
    lap = .015 * np.clip(fy * 1.08, 0, 1) * step(fy, 1.0, .992)                                                 # each plate lies over the next: a 1.5 cm step at its lower edge
    weld = (key(91.3) > .55) & (dx * 8 < .02); bead = np.exp(-(dx * 8 / .006) ** 2) * (.85 + .15 * np.sin(Y * 8 / .006)) * weld   # upright seams, a 4 mm bead
    groove = seam * (1 - weld)
    edge = step(d, .05, .012); lapedge = step(fy, .955, .99); handled = step(noise(15, 2.4, 3), .70, .78) * step(fy, .55, .85); rare = step(noise(16, 2.0, 6, 60), .86, .88) * step(n2, .66, .70)
    chip = np.clip(step(n2 * .45 + .55 * np.maximum.reduce([edge, ring * .95, lapedge * .9, handled * .85]), .74, .79) + rare, 0, 1) * (1 - weld)
    run = np.zeros((N, N)); oil = np.zeros((N, N)); n4 = noise(17, 1.9, 6, sx=.2)
    for k in range(1, 23): run = np.maximum(run, np.roll(ring, k, 0) * (1 - k / 23) * step(n3, .52, .70))
    for k in range(1, 36): oil = np.maximum(oil, np.roll(ring, k, 0) * (1 - k / 36) ** .7 * step(n4, .58, .74))
    h = riv * .0115 + lap + dish + lean + bead * .004 - groove * .010 + buckle * .004 + n2 * .0008 - chip * .0012
    px = 8.0 / N; cav = np.clip(1 - np.maximum(0, blur(h, .004 / px) - h) * 140, .30, 1) * np.clip(1 - np.maximum(0, blur(h, .02 / px) - h) * 30, .55, 1)
    base = mix(rgb(47, 46, 44), rgb(58, 56, 53), step(n1 * .9 + ids * .1, .2, .8)); rust = np.clip(step(n1 + seam * .3, .72, .92) * .3 + run * .5, 0, 1)
    base = mix(base, mix(rgb(82, 54, 37), rgb(108, 70, 46), step(n2, .4, .6)), rust * .6); base = mix(base, rgb(98, 96, 92), chip * (1 - rust * .6)); base = mix(base, rgb(22, 21, 20), groove * .85 + ring * .25 * (riv <= 0))
    base = mix(base, rgb(30, 27, 24), (1 - cav) * .6 + oil * .5); base = mix(base, rgb(66, 63, 58), bead * .5)
    gloss = .40 + .22 * key(63.1); rough = np.clip(gloss + .24 * rust - .12 * chip - .20 * oil + .12 * (1 - cav), .2, .95)
    return base, rough, chip * (1 - rust) * .6 + .12 + bead * .2, h, cav * np.clip(1 - np.maximum(0, blur(h, .05 / px) - h) * 12, .5, 1), h - dish - lean


@layer("iron", 2.0)
def iron(s):
    """Cast iron: sandy skin, soot black paint, bare where handled. v0.3.7 (F08): the paint soot black-grey (sRGB about 40-65, was 64-96), less rust, blotches one per tile."""
    n1, n2, n3 = noise(21, 2.2, 1), noise(22, 1.0, 40), noise(23, 1.7, 8); chip = step(n3, .70, .75); rust = step(n1 * .7 + n3 * .3, .62, .78); base = mix(rgb(42, 41, 40), rgb(60, 58, 55), step(n1, .3, .7)); base = mix(base, rgb(92, 64, 46), rust * .3); base = mix(base, rgb(118, 115, 110), chip * .75)
    return base, .58 + .22 * rust - .12 * chip, .2 + chip * .45 - rust * .15, n2 * .0024 + n1 * .002 - chip * .0008


@layer("steel", 2.0)
def steel(s):
    """Oiled working steel: turned and wiped bright, dark grease in the grain."""
    n1, n2, g = noise(31, 2.2, 2), noise(32, 1.6, 10), noise(33, 1.2, 6, sx=.05); grease = step(n1, .52, .72); base = mix(rgb(124, 121, 115), rgb(164, 160, 152), step(g, .3, .7)); base = mix(base, rgb(64, 54, 45), grease * .65); return base, .30 + .25 * grease + .12 * (1 - g), .95 - .6 * grease, g * .0009 + n2 * .0005


@layer("rust", 2.0)
def rust(s):
    """Boiler pipe and stack: burnt brown, flaking, tide marks round it every metre."""
    n1, n2, n3 = noise(41, 2.0, 2), noise(42, 1.5, 12), noise(43, 2.1, 5); flake = step(n3, .50, .54); band = step(np.abs(((Y * 2) % 1) - .5), .46, .485); base = mix(rgb(82, 57, 42), rgb(122, 80, 54), step(n1, .3, .7)); base = mix(base, rgb(78, 66, 57), flake * .65); base = mix(base, rgb(150, 108, 74), step(n2, .66, .76) * .5 * (1 - flake)); base = mix(base, rgb(42, 32, 27), band * .5); return base, .80 - .22 * flake, .10 + .25 * flake, flake * .0022 + n2 * .0014 - band * .003


@layer("brass", 1.0)
def brass(s):
    n1, n2, g = noise(51, 2.2, 2), noise(52, 1.6, 10), noise(53, 1.2, 10, sx=.08); t = step(n1 * .7 + n2 * .3, .46, .64); base = mix(rgb(166, 124, 64), rgb(198, 156, 88), g); base = mix(base, rgb(92, 66, 38), t * .7); base = mix(base, rgb(82, 112, 92), step(n2, .72, .80) * .5); return base, .28 + .32 * t, .98 - .4 * t, n2 * .0006


@layer("brick", 2.0)
def brick(s):
    """Fire brick, blackened, some glazed by heat."""
    d, ids, dx, dy = cells(8, 24, .5); dm = d * 2; n1, n2 = noise(61, 2.0, 3), noise(62, 1.4, 14); joint = step(dm + (n2 - .5) * .006, .009, .004); base = mix(rgb(86, 58, 45), rgb(122, 86, 66), ids); base = base * (.85 + .3 * n2[..., None]); base = mix(base, rgb(38, 32, 29), step(n1, .40, .74) * .75); base = mix(base, rgb(96, 88, 78), joint * .8); return base, .88 - .35 * (ids > .86) * (1 - joint), n1 * 0, -joint * .008 + (ids - .5) * .005 + n2 * .003


@layer("sheet", 2.0)
def sheet(s):
    """Corrugated iron: rolled waves, zinc gone to rust from the laps."""
    n1, n2, n3 = noise(71, 2.1, 2), noise(72, 1.5, 12), noise(73, 1.8, 3, sx=.2); w = np.cos(X * 2 * np.pi * 24); lap = step(np.abs(((Y * 2) % 1) - .02), .012, .004); rustm = step(n1 * .55 + n3 * .45 + lap * .2, .46, .62); base = mix(rgb(126, 124, 118), rgb(154, 151, 143), step(n2, .3, .7)); base = mix(base, mix(rgb(104, 60, 36), rgb(154, 92, 50), n2), rustm * .9); base = base * (.86 + .14 * (w[..., None] * .5 + .5)); return base, .48 + .36 * rustm, .65 * (1 - rustm) + .05, w * .0085 - lap * .004 + n2 * .0006


def tileable(maps, band=.12):
    """v0.3.7 (F40): makes a photographed set wrap. Along each axis, a band at each edge is cross-faded into the same set shifted along that axis by the offset where
    it best matches (one shift for every map of the set), so the last row meets the first; away from the edges the photo is untouched. Floats (h, w, c)."""
    out = list(maps)
    for axis in (1, 0):
        a = out[0].mean(-1); n = a.shape[axis]; b = max(2, int(n * band)); lo = a[::4, ::4]; m = lo.shape[axis]; j = np.r_[0:b // 4, m - b // 4:m]; ref = np.take(lo, j, axis)
        s = 4 * min(range(m // 4, 3 * m // 4), key=lambda s: np.abs(ref - np.take(np.roll(lo, s, axis), j, axis)).mean())
        t = np.arange(n); w = 1 - step(np.minimum(t, n - 1 - t) / b, 0, 1); w = w[None, :, None] if axis == 1 else w[:, None, None]
        out = [x * (1 - w) + np.roll(x, s, axis) * w for x in out]
    return out


def fit(a, size):
    """A tiling picture (h, w, c floats) resized to size, wrapping round its edges (a plain resize clamps them, which leaves a line at every tile)."""
    n = a.shape[0]; p = n // 16; q = p * size // n; big = np.pad(a, ((p, p), (p, p), (0, 0)), mode="wrap")
    return np.dstack([np.asarray(Image.fromarray(big[..., c].astype(np.float32)).resize((size + 2 * q, size + 2 * q), Image.LANCZOS)) for c in range(a.shape[2])])[q:q + size, q:q + size]


def photo(folder, tile_in, tile_out, tint=(1, 1, 1), rough=1.0, normal=1.0, sat=1.0, seam=True):
    """A photographed library set, made seamless (v0.3.7, F40), tiled to this layer's size. sat: how much of its colour is kept (1 all).
    seam=False skips the seamless pass for a set whose photo already wraps (it would only soften a band at every edge)."""
    def find(m):
        for e in (".png", ".jpg"):
            p = os.path.join(TEX, folder, m + e)
            if os.path.exists(p): return p
    k = max(1, round(tile_out / tile_in)); src = [np.asarray(Image.open(find(m)).convert("RGB"), float) / 255 for m in ("Diffuse", "nor_gl", "arm")]; src = tileable(src) if seam else src
    d, n, a = [np.clip(np.tile(fit(x, N // k), (k, k, 1)), 0, 1) for x in src]; l = (d @ np.array([.2126, .7152, .0722]))[..., None]; d = l + (d - l) * sat
    return d * np.array(tint), np.clip(a[..., 1] * rough, 0, 1), a[..., 2], n, a[..., 0]


@layer("timber", 2.0)
def timber(s): return photo("weathered_brown_planks", 2.0, 2.0, (1.0, .95, .9))
@layer("burlap", 1.0)
def burlap(s): return photo("burlap", 1.0, 1.0, (1.0, .93, .80))


@layer("lumps", 1.5)
def lumps(s):
    """Broken ore or coal, grey: the game tints it by what it is."""
    r = np.random.default_rng(81); h = np.zeros((N, N)); tone = np.zeros((N, N)); yy, xx = np.mgrid[0:N, 0:N]
    for size, count in ((.075, 190), (.045, 520), (.026, 900)):
        for _ in range(count):
            cx, cy = r.random(2) * N; R = size / 1.5 * N * r.uniform(.7, 1.2); a = r.uniform(0, 6.28); k = int(R * 1.5); xs = np.arange(int(cx) - k, int(cx) + k + 1); ys = np.arange(int(cy) - k, int(cy) + k + 1); u = (xs[None] - cx) / R; v = (ys[:, None] - cy) / R; top = np.full((len(ys), len(xs)), r.uniform(.5, .9))
            for q in range(6): b = a + q * 1.05 + r.uniform(-.25, .25); top = np.minimum(top, (r.uniform(.7, 1.05) - (u * np.cos(b) + v * np.sin(b))) * r.uniform(.7, 1.4))
            z = np.maximum(top, 0) * size * .75; ix = np.ix_(ys % N, xs % N); m = z > h[ix]; h[ix] = np.where(m, z, h[ix]); tone[ix] = np.where(m, r.random(), tone[ix])
    n2 = noise(82, 1.5, 10); base = flat(rgb(150, 150, 150)) * (.62 + .5 * tone[..., None]) * (.85 + .3 * n2[..., None]); return base * np.clip(.35 + h[..., None] * 18, 0, 1), .62 + .3 * n2, n2 * 0, h + n2 * .002


def paint(seed, a, b, stripes=None):
    n1, n2, n3 = noise(seed, 2.1, 2), noise(seed + 1, 1.6, 10), noise(seed + 2, 1.9, 4, sx=.2); base = mix(a, b, step(n1, .3, .7)); chip = step(n2 * .6 + n1 * .4, .665, .695); rustm = step(n2 * .6 + n1 * .4, .615, .69); base = mix(base, rgb(104, 60, 35), rustm * .8); base = mix(base, rgb(92, 86, 78), chip * .9); base = mix(base, rgb(58, 44, 34), step(n3, .58, .80) * .45); return base, .50 + .28 * rustm, chip * .5, n2 * .0006 - chip * .0012


@layer("orange", 2.0)
def orange(s): return paint(91, rgb(196, 84, 18), rgb(228, 108, 28))
@layer("bone", 2.0)
def bone(s): return paint(94, rgb(176, 166, 142), rgb(206, 196, 170))


@layer("belt", 1.0)
def belt(s):
    """Conveyor rubber: cleats across, dust in the corners. Runs along v."""
    n1, n2 = noise(101, 2.0, 3), noise(102, 1.4, 14); c = step(np.abs(((Y * 5) % 1) - .5), .40, .46); base = mix(rgb(44, 41, 38), rgb(66, 60, 53), n1); base = mix(base, rgb(116, 94, 68), (1 - c) * step(n2, .40, .66) * .65); return base, .80 - .2 * c, n1 * 0, c * .012 + n2 * .001


@layer("grate", 1.0)
def grate(s):
    """Walkway grating: bars with dark between."""
    a = step(np.abs(((X * 24) % 1) - .5), .24, .34); b = step(np.abs(((Y * 6) % 1) - .5), .40, .45); m = np.maximum(a, b); n2 = noise(112, 1.5, 12); base = mix(rgb(14, 12, 11), mix(rgb(84, 74, 64), rgb(128, 88, 58), n2), m); return base, .65 + .2 * n2, m * .35, m * .010


@layer("glow", 1.0)
def glow(s):
    """Leaded panes in amber and smoky glass. The game lights it; alpha of colour is how much each pane lets through."""
    d, ids, dx, dy = cells(4, 5, .5); dm = d; lead = step(dm, .016, .009); n1 = noise(121, 2.0, 3); pal = np.array([rgb(255, 196, 96), rgb(255, 156, 58), rgb(250, 214, 140), rgb(232, 112, 40), rgb(206, 190, 150)]); base = pal[(ids * 4.99).astype(int)] * (.72 + .5 * n1[..., None]); base = mix(base, rgb(22, 19, 17), lead); return base, 1 - lead, lead * .5, lead * .008 + n1 * .001


@layer("fire", 2.0)
def fire(s):
    """Coals and running iron: white-hot cracks between dark crust. The game makes it burn."""
    n1, n2, n3 = noise(131, 2.2, 3), noise(132, 2.0, 5), noise(133, 1.6, 12); v = np.abs(n1 - .5) * 2.2 + np.abs(n2 - .5) * 1.2; hot = step(v + (n3 - .5) * .3, .85, .05); base = mix(rgb(120, 26, 6), rgb(255, 122, 22), step(hot, .0, .55)); base = mix(base, rgb(255, 226, 150), step(hot, .55, 1)); return base, .15 + .85 * hot, n1 * 0, (1 - hot) * .02


@layer("earth", 2.0)
def earth(s): return photo("brown_mud_03", 2.0, 2.0, (.88, .90, .91), sat=.3, seam=False)   # v0.3.7 (F31): greyer and darker, toward dug tephra (ART.md: 0.30, 0.29, 0.27); was (.95, .90, .84), all its orange kept. The photo already wraps (edge jump 1.15/1.01), so no seamless pass


# ------------------------------------------------------------------------------------------------ v0.1.1: the bug works' layers (track bugart, plan A1 2.0)
# Grown, packed and resin-set: nothing square, nothing riveted, no iron. Copper only as it is in a body; its green only in the seams.

def swirl(seed, rings, warp=.06, fine=None):
    """Laid courses of paste: wavy bands, 0..1 across each course, and the course id (wrapped, v0.3.7 F07: the tile's top and bottom rows meet).
    warp: the slow swirl; fine: the small wobble (v0.3.7: its own amount, so thick courses swirl wide without ragged edges)."""
    fine = warp if fine is None else fine; w = (noise(seed, 2.4, 2, 24) - .5) * fine; v = (Y + w + (noise(seed + 1, 2.6, 1, 4) - .5) * warp) * rings; return v - np.floor(v), np.floor(v) % rings


def noise1(seed, beta=2.0, low=1, high=8):
    """v0.3.8: seamless 1-D noise along the tile (N samples), centred on 0, about unit spread."""
    r = np.random.default_rng(seed); f = np.abs(np.fft.fftfreq(N) * N); f[0] = 1; a = np.where((f >= low) & (f <= high), f ** (-beta / 2), 0)
    n = np.fft.ifft(np.fft.fft(r.normal(size=N)) * a).real; return (n - n.mean()) / max(n.std(), 1e-9)


def mounds(seed, count, rmin, rmax, hmin, hmax, tile, soft=.004, warp=.35):
    """v0.3.8 (turf): cushions (radius and height in metres) grown into one mat: their heights joined by a soft maximum (soft m), so they merge with
    soft clefts between rather than sitting as balls; their outlines wander (warp, a share of the radius). Height (m), which cushion is on top (0..1)
    and how far out from its middle (0..1) at each pixel. Wraps."""
    r = np.random.default_rng(seed); k = 1 / soft; acc = np.ones((N, N)); top = np.full((N, N), -1.0); who = np.zeros((N, N)); out = np.ones((N, N))
    wx, wy = (noise(seed + 1, 2.2, 8, 80) - .5) * 5, (noise(seed + 2, 2.2, 8, 80) - .5) * 5                       # in units of radius x warp below
    for _ in range(count):
        cx, cy = r.random(2) * N; R = r.uniform(rmin, rmax) / tile * N; hc = r.uniform(hmin, hmax); t = r.random(); kk = int(R * (1 + warp)) + 1
        xs = np.arange(int(cx) - kk, int(cx) + kk + 1); ys = np.arange(int(cy) - kk, int(cy) + kk + 1); ix = np.ix_(ys % N, xs % N)
        dd = np.hypot(xs[None] + .5 - cx + wx[ix] * warp * R, ys[:, None] + .5 - cy + wy[ix] * warp * R) / R
        z = np.where(dd < 1, hc * (.5 + .5 * np.cos(np.pi * np.minimum(dd, 1) ** 1.4)), -1); acc[ix] += np.exp(k * np.minimum(z, .2)) - (z < 0) * np.exp(-k)
        m = z > top[ix]; top[ix] = np.where(m, z, top[ix]); who[ix] = np.where(m, t, who[ix]); out[ix] = np.where(m, dd, out[ix])
    return np.log(np.maximum(acc, 1)) / k, who, out


@layer("turf", 4.0)
def turf(s):
    """Living fungus mat grown over a work: mauve-grey felt, fine fibres, a few pale cap buttons, darker where it is thick.
    v0.3.7 (F13): a 4 m tile (was 2 m); its darkest blotches one per tile and softer, its dark patches rounder and fainter (they repeated as a houndstooth).
    v0.3.8 (places G12): grown in cushions of 5-15 cm, 2-3 cm proud, each its own shade (mauve-grey, fleshy, lilac, plum, ash), paler on top and dark
    in the clefts between them; pores and fibres that show. The tile's own blotches stay one a tile and faint (place.frag breaks the 4 m grid)."""
    n1, n2, n3 = noise(141, 2.0, 1), noise(142, 1.2, 60), noise(143, 1.6, 8, sx=.7); r = np.random.default_rng(144); fib = noise(145, 1.0, 120, sy=4.0); fib2 = noise(146, 1.0, 140, sx=3.5)
    hm, who, out = mounds(147, 4200, .03, .075, .018, .028, 4.0, soft=.005, warp=.2)
    caps = stamp(r.random((1040, 2)), .003, dome); pores = stamp(np.random.default_rng(148).random((6000, 2)), .0011, lambda d: 1 - d * d)
    pal = np.array([rgb(93, 83, 99), rgb(112, 99, 116), rgb(118, 96, 106), rgb(76, 63, 84), rgb(102, 97, 103), rgb(124, 110, 128), rgb(86, 72, 88)])
    tone = pal[np.minimum((who * len(pal)).astype(int), len(pal) - 1)]; tone = mix(tone, pal[np.minimum((((who * 7.31) % 1) * len(pal)).astype(int), len(pal) - 1)], np.full((N, N), .35))
    tone = np.dstack([blur(tone[..., c], 1.3) for c in range(3)]); base = mix(tone, mix(rgb(93, 83, 99), rgb(109, 99, 113), step(n1, .2, .8)), np.full((N, N), .25)); base = base * (.80 + .16 * blur(1 - out * out, 1.3) + .08 * n2)[..., None]
    base = base * (.84 + .14 * fib[..., None] + .08 * fib2[..., None]); base = mix(base, rgb(58, 46, 66), step(n3, .62, .86) * .22); base = mix(base, rgb(44, 36, 50), pores * .55); base = mix(base, rgb(150, 136, 158), caps * .8)
    base = base * 1.08   # the same mean colour as v0.3.7's turf (the cushions' clefts darkened it)
    h = hm + n1 * .003 + caps * .006 + fib * .0012 + fib2 * .0008 + n2 * .001 - pores * .002
    return base, .90 - .05 * caps + .04 * pores - .03 * (1 - out), n1 * 0, h


@layer("paste", 2.0)
def paste(s):
    """Packed paste laid by Masons in thick, lumpy, swirling courses; dry: packed-earth grey-brown and matt, soft broken grooves between courses.
    The game wets new growth. v0.3.7 (F07): was 22 thin even courses (wood grain), the palest layer in the set (sRGB 160-196), and a seam every tile (ids now wrap).
    v0.3.8 (places G12, the owner: smoother bands, not pellets): nine courses of their own thickness (12-30 cm), each swelling and thinning along its
    length, some pinching out into the next, tilting a little; rounded, smoothed by hand (long smear marks along them), joints soft and damp-dark only
    in places, the colour step between courses small and wandering along each: no layer cake."""
    K = 9; r = np.random.default_rng(151); t = r.uniform(.12, .30, K); B0 = np.concatenate([[0], np.cumsum(t)[:-1]]) / t.sum(); gap = t / t.sum()
    amp = r.uniform(.15, .45, K) * np.minimum(gap, np.roll(gap, 1))
    wob = np.stack([noise1(1510 + k, 2.8, 1, 4) for k in range(K)], 1); Bx = np.sort(B0[None] + amp[None] * np.clip(wob, -2, 2) * .5, 1)                  # (x, K)
    E = np.concatenate([Bx[:, -2:] - 1, Bx, Bx[:, :2] + 1], 1); vv = (Y + (noise(152, 2.6, 1, 3) - .5) * .10 + (noise(1520, 2.4, 2, 12) - .5) * .02) % 1
    idx = (vv[..., None] >= E[None]).sum(-1); col = np.broadcast_to(np.arange(N)[None], (N, N)); lower = E[col, idx - 1]; upper = E[col, np.minimum(idx, E.shape[1] - 1)]
    thick = np.maximum(upper - lower, 1e-4) * 2.0; f = np.clip((vv - lower) / np.maximum(upper - lower, 1e-6), 0, 1); ids = (idx - 3) % K
    jd = np.minimum(f, 1 - f) * thick; bulge = 1 - np.exp(-(jd / (.035 + .04 * noise(153, 2.2, 1, 6))) ** 2); swell = .75 + .5 * noise(1530, 2.2, 1, 6); relief = np.clip(thick * .13, .012, .028) * swell
    n1, n2 = noise(154, 2.1, 1), noise(155, 1.3, 24); smear = noise(156, 1.6, 4, 90, sy=.18); lump = noise(157, 2.0, 6, 40); grit = noise(158, .9, 120)
    damp = np.exp(-(jd / .03) ** 2) * step(noise(159, 1.8, 2, 20), .40, .70); joint = np.exp(-(jd / .012) ** 2) * step(noise(160, 1.8, 3, 30), .35, .65)
    pits = stamp(np.random.default_rng(161).random((300, 2)), .0025, lambda d: 1 - d * d); course = blur((np.sin(ids * 12.9898) * 43758.5453) % 1, 5); drift = noise(162, 2.3, 1, 5)
    base = mix(rgb(116, 108, 97), rgb(132, 124, 112), step(n1 * .55 + course * .25 + drift * .20, .2, .8)); base = mix(base, rgb(122, 110, 100), step(blur((ids * 3.7 % 1), 5), .7, 1) * .3)
    base = base * (.94 + .06 * bulge + .08 * lump + .05 * smear)[..., None] * (.96 + .06 * n2[..., None]); base = mix(base, rgb(72, 64, 56), damp * .40 + joint * .15 + pits * .35)
    base = base * .95   # v0.3.7's mean: paste is not to be the palest layer again (F07)
    h = bulge * relief - joint * .002 + lump * .004 + smear * .0012 + grit * .0005 + n2 * .0008 - pits * .002
    return base, .86 + .05 * joint - .06 * damp + .03 * grit, n1 * 0, h


def scales(g, seed, jitter=.6, size=(.68, .86)):
    """v0.3.7 (F10): round grown plates laid like scales, g by g a tile on a jittered grid (wrapping), each a little larger than its cell so they overlap; the lower
    one lies over the upper (by its real place, so the wrap has no seam). Per pixel: distance from the top plate's middle over its radius (0..1), how far down
    it this point is (-1..1, its radius), and its id 0..1."""
    r = np.random.default_rng(seed); at = (np.mgrid[0:g, 0:g][::-1].transpose(1, 2, 0) + .5 + (r.random((g, g, 2)) - .5) * jitter) / g; rad = r.uniform(*size, (g, g)) / g; ids = r.random((g, g))
    best = np.full((N, N), -9.0); dist = np.ones((N, N)); down = np.zeros((N, N)); who = np.zeros((N, N))
    for j in range(g):
        for i in range(g):
            for oy in (-1, 0, 1):
                for ox in (-1, 0, 1):
                    cx, cy = at[j, i, 0] + ox, at[j, i, 1] + oy; dx, dy = (X - cx) / rad[j, i], (Y - cy) / rad[j, i]; d = np.hypot(dx, dy); on = (d < 1) & (cy > best)
                    best = np.where(on, cy, best); dist = np.where(on, d, dist); down = np.where(on, dy, down); who = np.where(on, ids[j, i], who)
    return dist, down, who


@layer("shell", 1.0)
def shell(s):
    """Shed and grown shell set like overlapping scales: round plates, dull grey horn, pale worn rims, a faint sheen. Nothing square.
    v0.3.7 (F10): bigger uneven round plates, about 4 to a metre on a jittered grid, each lying over the one above (was a regular 6 x 7 diamond lattice whose ids
    did not wrap: a seam every metre); a duller, greyer horn (was a saturated brown that went orange in the ember sun); its darkest blotches one per tile, softer."""
    d, down, ids = scales(4, 165); n1, n2 = noise(161, 2.0, 1), noise(162, 1.4, 20); lower = step(down, -.1, .5); rim = step(d, .80, .95) * lower; joint = step(d, .95, 1.0) * lower
    base = mix(rgb(86, 80, 72), rgb(102, 95, 86), step(ids * .7 + n1 * .3, .2, .8)); base = base * (.9 + .2 * (1 - d * d))[..., None]; base = mix(base, rgb(148, 141, 127), rim * .5); base = mix(base, rgb(46, 42, 37), joint * .7)
    return base, .40 + .2 * n2 - .1 * rim, n1 * 0, (down + 1) * .004 + np.sqrt(np.maximum(0, 1 - d * d)) * .004 + n2 * .0012 - joint * .002


@layer("copperrib", 1.0)
def copperrib(s):
    """Copper grown into a rib: dark brown, fine ribs along it, and green only down in the seams between them."""
    t = (X * 12 + (noise(171, 2.6, 1, 8) - .5) * .4) % 1; seam = step(np.minimum(t, 1 - t), .2, .07); n1, n2 = noise(172, 2.0, 2), noise(173, 1.3, 30)
    base = mix(rgb(70, 46, 30), rgb(104, 70, 44), step(n1, .3, .7)); base = mix(base, rgb(132, 92, 58), step(n2, .7, .8) * .4); base = mix(base, rgb(64, 150, 108), seam * .9)
    return base, .42 + .3 * seam, .75 - .5 * seam, np.sin(t * np.pi) * .004 - seam * .003 + n2 * .0006


@layer("resin", 1.0)
def resin(s):
    """Set resin: dark amber, glossy, with drawn streaks and caught bubbles. Light goes through its thin edges."""
    n1, n2, st = noise(181, 2.2, 2), noise(182, 1.4, 16), noise(183, 1.6, 4, sy=6.0); r = np.random.default_rng(184); bub = stamp(r.random((160, 2)), .004, lambda d: 1 - d)
    base = mix(rgb(96, 52, 16), rgb(150, 92, 30), step(n1 * .6 + st * .4, .3, .75)); base = mix(base, rgb(196, 140, 66), bub * .6)
    return base, .10 + .08 * n2, n1 * 0, st * .0016 + n2 * .0006 + bub * .0008


@layer("sap", 1.0)
def sap(s):
    """Amber sap in its pods: paler and warmer than resin, honey veins, wet."""
    n1, n2 = noise(191, 2.0, 2), noise(192, 1.2, 12); vein = step(np.abs(noise(193, 2.4, 2, 20) - .5), .03, .0)
    base = mix(rgb(176, 132, 56), rgb(214, 172, 92), step(n1, .3, .7)); base = mix(base, rgb(128, 86, 34), vein * .6)
    return base, .08 + .06 * n2, n1 * 0, n2 * .0012 - vein * .0012


@layer("blackglass", 2.0)
def blackglass(s):
    """Black-glass water: still, near black, a mirror with faint rings where it moves."""
    n1, n2 = noise(201, 2.0, 2), noise(202, 2.6, 4, 40); base = mix(rgb(10, 10, 13), rgb(22, 20, 26), n1)
    return base, .04 + .04 * n1, n1 * 0, n2 * .002


# ------------------------------------------------------------------------------------------------ v0.3.10: the airstrip (art-field, GAME_BIBLE 8.57; tools/blender/war/build_strip.py)
# Last in the list, so every number before them stays. The planks run along u (3 m long, 0.5 m wide, every second row moved half a plank), so a model's faces map in plain metres.

def plank_shape(seed=211):
    """The strip's iron plank, shared by the bare and the painted one so paint lies on the very same planks: two rolled ribs, a row of long slots between them and round holes
    outside them (stone and water come up through both), a lap along one side, a gap and two square spikes at each end. Returns everything in metres over the 6 m tile."""
    T = 6.0; u, v = X * T, Y * T; row = np.floor(v / .5).astype(int); fv = v - row * .5; off = (row % 2) * 1.5; pu = (u - off) % 3.0; col = np.floor(((u - off) % T) / 3.0).astype(int)
    r = np.random.default_rng(seed); ids = r.random((12, 2))[row, col]; ids2 = r.random((12, 2))[row, col]
    rib = sum(np.sqrt(np.clip(1 - ((fv - c) / .021) ** 2, 0, 1)) for c in (.135, .365)) * step(pu, .05, .13) * step(3.0 - pu, .05, .13)
    su = pu % .30 - .15; slot = np.maximum(np.abs(su) - .050, 0); slot = np.hypot(slot, fv - .25); slot = step(slot, .030, .024)            # 15 cm by 5 cm slots, every 30 cm
    hu = (pu - .15) % .30 - .15; hole = np.minimum(np.hypot(hu, fv - .065), np.hypot(hu, fv - .435)) + (np.minimum(pu, 3.0 - pu) < .15); lip = step(hole, .036, .030) * (1 - step(hole, .024, .019)); hole = step(hole, .021, .017)
    ends = np.minimum(pu, 3.0 - pu); gap = step(ends, .007, .003); side = np.minimum(fv, .5 - fv); lap = step(fv, .030, .022); seam = step(side, .005, .002)
    spike = np.maximum(*[step(np.maximum(np.abs(ends - .055), np.abs(fv - c)), .021, .017) for c in (.135, .365)]); ring = np.maximum(*[step(np.hypot(ends - .055, fv - c), .060, .022) for c in (.135, .365)])
    through = np.clip(np.maximum(slot, hole), 0, 1); return ids, ids2, rib, through, lip, gap, lap, seam, spike, ring, fv, pu, slot


def plank_height(ids, ids2, rib, through, lip, gap, lap, seam, spike, fv, pu, n2, slot):
    bow = (ids - .5) * .006 + (pu / 3.0 - .5) * (ids2 - .5) * .010                                    # each lies a little its own way
    edge = np.clip(blur(slot, 4.0) * 4 * (1 - slot), 0, 1)                                            # the slots' pressed lip
    return bow + rib * .016 + lip * .004 + edge * .003 + lap * .005 + spike * .011 * (1 - through) + n2 * .0007 - through * .026 - np.maximum(gap, seam) * .014


@layer("plank", 6.0)
def plank(s, paint=False):
    """The airstrip's iron planks: black mill scale and old oil, the ribs rubbed bright by wheels and boots, pale stone in the slots, spikes at the ends. paint: the same planks with
    thin white paint on them, gone from the ribs and round the holes (the bars at the ends, the centre line, the lane's line)."""
    ids, ids2, rib, through, lip, gap, lap, seam, spike, ring, fv, pu, slot = plank_shape(); n1, n2, n3, n4 = noise(212, 2.2, 1), noise(213, 1.5, 24), noise(214, 1.9, 5, sx=.22), noise(215, 1.8, 12)
    h = plank_height(ids, ids2, rib, through, lip, gap, lap, seam, spike, fv, pu, n2, slot); worn = np.clip(step(rib, .45, .9) * step(n1 * .35 + n4 * .65, .30, .50) + lip * step(n4, .5, .62) * .6 + spike * .7, 0, 1) * (1 - through)
    base = mix(rgb(46, 46, 46), rgb(72, 71, 69), np.clip(ids * .75 + n1 * .35, 0, 1)); base = base * (.90 + .2 * n2[..., None]); scuff = step(n3, .60, .74) * .55 * (1 - through); base = mix(base, rgb(98, 96, 92), scuff); base = mix(base, rgb(138, 135, 129), worn * .75)
    rust = np.clip(step(n4 * .6 + n1 * .4 + (gap + seam) * .25 + ring * .10, .60, .74), 0, 1) * (ids2 > .35); base = mix(base, rgb(84, 62, 48), rust * .42 * (1 - worn))
    oil = step(noise(216, 2.3, 3), .66, .80); base = mix(base, rgb(24, 23, 23), oil * .55)
    rough = .56 + .16 * rust - .20 * worn - .16 * oil + .10 * (n2 - .5); metal = .42 + .45 * worn - .2 * rust
    if paint:
        coat = 1 - np.clip(step(rib, .35, .85) * step(n4 * .7 + n2 * .3, .40, .54) + step(n2 * .5 + n4 * .3 + n1 * .2 + ring * .12 + (gap + seam) * .2, .60, .66), 0, 1); coat = coat * (1 - through)
        white = mix(rgb(172, 169, 159), rgb(200, 196, 186), n2); white = mix(white, rgb(120, 115, 106), step(n3, .50, .80) * .55 + oil * .35); base = mix(base, white, coat); rough = rough * (1 - coat) + .62 * coat; metal = metal * (1 - coat) + .02 * coat; h = h + coat * .0006
    base = mix(base, rgb(112, 110, 106) * (.55 + .6 * n2[..., None]), through * .8); base = mix(base, rgb(30, 30, 29), step(blur(through, 2.5), .25, .6) * (1 - step(blur(through, 5.0), .45, .95)) * .55)
    base = mix(base, rgb(16, 16, 16), np.maximum(gap, seam) * .85); rough = rough * (1 - through) + .92 * through; metal = metal * (1 - through) * (1 - np.maximum(gap, seam) * .8)
    return base, rough, metal, h, None, np.maximum(plank_height(ids * 0 + .5, ids2 * 0 + .5, rib, through, lip, gap, lap, seam, spike, fv, pu, n2, slot), -.024)


@layer("plankwhite", 6.0)
def plankwhite(s): return plank(s, paint=True)


@layer("ballast", 3.0)
def ballast(s):
    """Broken stone rolled flat: basalt and pale tephra lumps of 3 to 9 cm pressed into their own grit, tops all at one level, a few standing proud."""
    r = np.random.default_rng(221); h = np.zeros((N, N)); tone = np.full((N, N), .30); warm = np.zeros((N, N))
    for size, count in ((.030, 5200), (.052, 1700), (.085, 330)):
        for _ in range(count):
            cx, cy = r.random(2) * N; R = size / 3.0 * N * r.uniform(.6, 1.1); a = r.uniform(0, 6.28); k = int(R * 1.4) + 1; xs = np.arange(int(cx) - k, int(cx) + k + 1); ys = np.arange(int(cy) - k, int(cy) + k + 1); u = (xs[None] - cx) / R; v = (ys[:, None] - cy) / R; top = np.full((len(ys), len(xs)), 1.0)
            for q in range(6): b = a + q * 1.05 + r.uniform(-.3, .3); top = np.minimum(top, (r.uniform(.65, 1.0) - (u * np.cos(b) + v * np.sin(b))) * 2.6)
            z = np.clip(top, 0, 1) * size * .34 * r.uniform(.8, 1.1); z = np.minimum(z, .017 + r.uniform(0, .003) + (r.random() < .05) * .006) + (u * r.uniform(-1, 1) + v * r.uniform(-1, 1)) * .0012 * (z > 0); ix = np.ix_(ys % N, xs % N); m = z > h[ix]; h[ix] = np.where(m, z, h[ix]); tone[ix] = np.where(m, r.random(), tone[ix]); warm[ix] = np.where(m, r.random(), warm[ix])
    n1, n2, n3 = noise(222, 2.1, 1), noise(223, 1.3, 30), noise(224, 1.4, 60); grit = step(h + (n3 - .5) * .006, .0135, .006); h = h + grit * n3 * .004 + n2 * .0012
    base = mix(rgb(78, 77, 76), rgb(150, 147, 141), np.clip(tone, 0, 1) ** 1.3); base = mix(base, rgb(134, 124, 112), (warm > .82) * .5); base = mix(base, mix(rgb(84, 81, 77), rgb(112, 108, 102), n3), grit * .85); base = base * (.86 + .28 * n2[..., None]) * (.92 + .16 * n1[..., None])
    return base, .90 - .06 * tone, n1 * 0, h


# v0.3.8 (places G26): the close-up detail each layer wears (tools/textures/make_detail.py makes the kinds) and how strongly. None: no detail.
DETAIL = {"concrete": ("pores", .7), "plate": ("paint", .6), "iron": ("cast", .7), "steel": ("scratch", .5), "rust": ("cast", .6), "brass": ("scratch", .5),
          "brick": ("pores", .6), "sheet": ("paint", .4), "timber": ("grain", .6), "burlap": ("felt", .5), "lumps": ("soil", .5), "orange": ("paint", .6),
          "bone": ("paint", .6), "belt": ("grit", .4), "grate": ("cast", .5), "earth": ("soil", .7), "turf": ("felt", .7), "paste": ("grit", .6),
          "shell": ("scratch", .6), "copperrib": ("scratch", .5), "resin": ("scratch", .2),
          "plank": ("cast", .5), "plankwhite": ("paint", .5), "ballast": ("pores", .6)}


def main():
    """python make_materials.py [--sheet FILE] [--heights] [layer ...]: the named layers (all when none) are made anew; --heights also writes the height
    of every other layer (from the same recipe, its colour and normal pictures left as shipped). layers.json keeps the depths it had for layers not run."""
    args = sys.argv[1:]; sheet_path = args[args.index("--sheet") + 1] if "--sheet" in args else None; only = [a for a in args if not a.startswith("--") and a != sheet_path]; heights = "--heights" in args
    try: DEPTH.update({l["name"]: l["depth"] for l in json.load(open(os.path.join(OUT, "layers.json")))["layers"] if "depth" in l})
    except (OSError, ValueError, KeyError): pass
    for i, (name, tile, f) in enumerate(LAYERS):
        write = not only or name in only
        if not write and not heights: continue
        r = f(i)
        if len(r) == 5 and np.ndim(r[3]) == 3:   # photographed: the normal map is given; its height is its slopes added up (v0.3.8)
            col, rough, metal, n, ao = r; os.makedirs(OUT, exist_ok=True); save_height(i, name, height_of_normals(n, tile))
            if write:
                for k, a in (("c", np.dstack([np.clip(col, 0, 1), rough])), ("d", np.dstack([n[..., 0], n[..., 1], ao, metal]))): Image.fromarray((a * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, f"{i:02d}_{name}.{k}.png"), optimize=True)
        else: save(i, name, tile, *r, write=write)
        print(i, name, "made" if write else "height", DEPTH[name], flush=True)
    missing = [n for n, _, _ in LAYERS if n not in DEPTH]
    if missing: raise SystemExit(f"no height yet for {missing}: run with --heights")
    json.dump({"size": N, "layers": [{"name": n, "tile": t, "depth": DEPTH[n], "detail": DETAIL.get(n, (None, 0))[0], "detailStrength": DETAIL.get(n, (None, 0))[1]} for n, t, _ in LAYERS]},
              open(os.path.join(OUT, "layers.json"), "w"), indent=1)
    if sheet_path:
        S = 480; im = Image.new("RGB", (S * 4, S * ((len(LAYERS) + 3) // 4)))
        for i, (name, _, _) in enumerate(LAYERS):
            c = np.asarray(Image.open(os.path.join(OUT, f"{i:02d}_{name}.c.png")))[::2, ::2][:S, :S].astype(float) / 255; d = np.asarray(Image.open(os.path.join(OUT, f"{i:02d}_{name}.d.png")))[::2, ::2][:S, :S].astype(float) / 255
            nx, ny = d[..., 0] * 2 - 1, d[..., 1] * 2 - 1; nz = np.sqrt(np.maximum(0, 1 - nx * nx - ny * ny)); L = np.array([-.6, .5, .62]); L /= np.linalg.norm(L); lit = np.clip(nx * L[0] + ny * L[1] + nz * L[2], 0, 1) * 1.3 * d[..., 2] + .25; im.paste(Image.fromarray((np.clip(c[..., :3] * lit[..., None], 0, 1) * 255).astype(np.uint8)), ((i % 4) * S, (i // 4) * S))
        im.save(sheet_path)


if __name__ == "__main__": main()
