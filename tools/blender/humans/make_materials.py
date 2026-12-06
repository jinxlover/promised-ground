"""The bastion's materials: one shared set of tiling layers for everything in assets/places (src/Dirtside/Places reads them).

    python tools/blender/humans/make_materials.py [--sheet FILE] [layer ...]

Each layer is made from a height field and masks (numpy, seamless, 1024 px): assets/textures/places/<nn>_<name>.c.png = sRGB colour,
alpha roughness; <nn>_<name>.d.png = normal x, normal y (OpenGL), occlusion, metal. Tile size in metres is in LAYERS (and goes to layers.json).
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


def save(i, name, tile, col, rough, metal, h, ao=None):
    """h in metres."""
    px = tile / N; gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * px); gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * px); inv = 1 / np.sqrt(1 + gx * gx + gy * gy)
    if ao is None: ao = np.clip(1 - np.maximum(0, blur(h, .012 / px) - h) * 55, .25, 1) * np.clip(1 - np.maximum(0, blur(h, .05 / px) - h) * 12, .5, 1)
    c = np.dstack([np.clip(col, 0, 1), np.clip(rough, .05, 1)]); d = np.dstack([-gx * inv * .5 + .5, gy * inv * .5 + .5, ao, np.clip(metal, 0, 1)]); os.makedirs(OUT, exist_ok=True)
    for k, a in (("c", c), ("d", d)): Image.fromarray((a * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, f"{i:02d}_{name}.{k}.png"), optimize=True)


@layer("concrete", 4.0)
def concrete(s):
    """Poured between boards: board lines, tie holes, pour lines, blow holes, spalls, weeping stains."""
    n1, n2, n3 = noise(1, 2.2, 2), noise(2, 1.2, 20), noise(3, 2.0, 2, sx=.35); d, ids, dx, dy = cells(1, 16, 0); grain = noise(4, 1.5, 8, sy=3.0, sx=.12); r = np.random.default_rng(5)
    line = step(dy * 4, .010, .003); pour = step(np.abs(((Y * 4) % 2) - 1 + (noise(6, 2.4, 2, 24) - .5) * .06), .035, .01); hole = stamp([(x, y) for x in (.125, .375, .625, .875) for y in (.156, .406, .656, .906)], .008, lambda d: 1 - d ** 6)
    pits = stamp(r.random((420, 2)), .0022, lambda d: 1 - d * d); spall = step(noise(7, 2.6, 4), .76, .79)
    h = (ids - .5) * .009 - line * .005 + grain * .0035 + n2 * .0030 - pits * .004 - hole * .025 - spall * .010 * (0.6 + .8 * n2) - pour * .003
    base = mix(rgb(92, 87, 79), rgb(117, 110, 100), step(n1, .22, .78)); base = base * (.96 + .08 * ids[..., None]) * (.95 + .10 * grain[..., None]); base = mix(base, rgb(160, 150, 134), spall * .40); base = mix(base, rgb(70, 60, 50), np.clip(step(n3, .52, .95) * .5 + line * .45 + pits * .5 + hole * .9 + pour * .4, 0, 1)); base = mix(base, rgb(110, 66, 38), stamp([(x, y + .012 + .012 * k) for x in (.125, .625) for y in (.156, .656) for k in range(7)], .011, lambda d: 1 - d) * .5)
    return base, .86 - .12 * step(n3, .56, .78), n1 * 0, h


def plates(nx, ny, rivet_r, pitch, tile, seam=.010, inset=.055, stagger=0.0):
    d, ids, dx, dy = cells(nx, ny, stagger); pts = []
    for r in range(ny):
        for c in range(nx):
            ox = (c + (r % 2) * stagger) / nx; oy = r / ny; w, hh = 1 / nx, 1 / ny; i = inset / tile; kx, ky = max(2, round((w * tile - 2 * inset) / pitch)), max(2, round((hh * tile - 2 * inset) / pitch))
            for k in range(kx + 1): x = ox + i + (w - 2 * i) * k / kx; pts += [(x, oy + i), (x, oy + hh - i)]
            for k in range(1, ky): y = oy + i + (hh - 2 * i) * k / ky; pts += [(ox + i, y), (ox + w - i, y)]
    return d * tile, ids, stamp(pts, rivet_r / tile, dome), stamp(pts, rivet_r * 1.9 / tile, lambda d: 1 - d)


@layer("plate", 4.0)
def plate(s):
    """Riveted armour plate, 1 m by 2 m, old dark paint, worn, weeping rust under the rivets."""
    d, ids, riv, ring = plates(4, 2, .021, .165, 4.0, stagger=.5); n1, n2, n3 = noise(11, 2.2, 3), noise(12, 1.6, 12), noise(13, 1.9, 3, sx=.15); seam = step(d, .011, .004); lap = step(d, .10, .094); buckle = noise(14, 3.2, 2, 14)
    chip = step(n2 + .25 * seam + .30 * (riv > .55) * n1, .70, .76); run = np.zeros((N, N))
    for k in range(1, 46): run = np.maximum(run, np.roll(ring, k, 0) * (1 - k / 46) * step(n3, .42, .62))
    h = riv * .0115 + lap * .004 - seam * .010 + buckle * .012 + n2 * .0008 - chip * .0012; base = mix(rgb(74, 69, 63), rgb(112, 104, 93), step(n1 * .6 + ids * .4, .28, .72)); rust = np.clip(step(n1 + seam * .3, .58, .82) * .75 + run * .85, 0, 1)
    base = mix(base, mix(rgb(96, 56, 33), rgb(136, 80, 44), step(n2, .4, .6)), rust * .72); base = mix(base, rgb(142, 135, 124), chip * (1 - rust * .6)); base = mix(base, rgb(32, 26, 22), seam * .85 + ring * .35 * (riv <= 0)); return base, .52 + .30 * rust - .14 * chip, chip * (1 - rust) * .85 + .15, h


@layer("iron", 2.0)
def iron(s):
    """Cast iron: sandy skin, soot black paint, bare where handled."""
    n1, n2, n3 = noise(21, 2.2, 2), noise(22, 1.0, 40), noise(23, 1.7, 8); chip = step(n3, .70, .75); rust = step(n1 * .7 + n3 * .3, .56, .72); base = mix(rgb(64, 60, 56), rgb(96, 90, 82), step(n1, .3, .7)); base = mix(base, rgb(100, 66, 46), rust * .5); base = mix(base, rgb(138, 131, 120), chip * .8)
    return base, .55 + .25 * rust - .12 * chip, .25 + chip * .5 - rust * .2, n2 * .0024 + n1 * .002 - chip * .0008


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


def photo(folder, tile_in, tile_out, tint=(1, 1, 1), rough=1.0, normal=1.0):
    """A photographed library set, tiled to this layer's size."""
    def find(m):
        for e in (".png", ".jpg"):
            p = os.path.join(TEX, folder, m + e)
            if os.path.exists(p): return p
    k = max(1, round(tile_out / tile_in)); out = []
    for m in ("Diffuse", "nor_gl", "arm"): im = Image.open(find(m)).convert("RGB").resize((N // k, N // k), Image.LANCZOS); out.append(np.tile(np.asarray(im, float) / 255, (k, k, 1)))
    d, n, a = out; return d * np.array(tint), np.clip(a[..., 1] * rough, 0, 1), a[..., 2], n, a[..., 0]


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
def earth(s): return photo("brown_mud_03", 2.0, 2.0, (.95, .90, .84))


# ------------------------------------------------------------------------------------------------ v0.1.1: the bug works' layers (track bugart, plan A1 2.0)
# Grown, packed and resin-set: nothing square, nothing riveted, no iron. Copper only as it is in a body; its green only in the seams.

def swirl(seed, rings, warp=.06):
    """Thin laid courses of paste: wavy bands with a slight warp, 0..1 across each course, and the course id."""
    w = (noise(seed, 2.4, 2, 24) - .5) * warp; v = (Y + w + .5 * (noise(seed + 1, 2.6, 1, 6) - .5) * warp) * rings; return v - np.floor(v), np.floor(v)


@layer("turf", 2.0)
def turf(s):
    """Living fungus mat grown over a work: mauve-grey felt, fine fibres, a few pale cap buttons, darker where it is thick."""
    n1, n2, n3 = noise(141, 2.0, 2), noise(142, 1.2, 30), noise(143, 1.6, 8, sx=.4); r = np.random.default_rng(144); caps = stamp(r.random((260, 2)), .006, dome); fib = noise(145, 1.0, 60, sy=4.0)
    base = mix(rgb(86, 76, 92), rgb(118, 108, 122), step(n1, .3, .72)); base = base * (.86 + .22 * fib[..., None]); base = mix(base, rgb(58, 46, 66), step(n3, .55, .8) * .55); base = mix(base, rgb(150, 136, 158), caps * .8)
    return base, .92 - .05 * caps, n1 * 0, n2 * .004 + n1 * .006 + caps * .006 + fib * .0015


@layer("paste", 2.0)
def paste(s):
    """Packed paste laid by Masons in thin swirling courses; dry: pale and matt, the grooves between courses darker. The game wets new growth."""
    f, ids = swirl(151, 22); n1, n2 = noise(152, 2.1, 2), noise(153, 1.3, 24); groove = step(np.minimum(f, 1 - f), .09, .02); r = np.random.default_rng(155); pits = stamp(r.random((300, 2)), .0025, lambda d: 1 - d * d); course = (np.sin(ids * 12.9898) * 43758.5453) % 1
    base = mix(rgb(160, 154, 140), rgb(196, 190, 174), step(n1 * .7 + course * .3, .3, .7)); base = base * (.94 + .1 * n2[..., None]); base = mix(base, rgb(98, 90, 80), groove * .6 + pits * .4)
    return base, .88 + .06 * groove, n1 * 0, np.sin(f * np.pi) * .006 - groove * .004 + n2 * .0012 - pits * .002


@layer("shell", 1.0)
def shell(s):
    """Shed and grown shell set like overlapping scales: round plates, horn brown, pale worn rims, a faint sheen. Nothing square."""
    u, v = X * 6 + (noise(163, 2.6, 1, 6) - .5) * .5, Y * 7 + (noise(164, 2.6, 1, 6) - .5) * .5; dA = np.hypot(u - np.floor(u) - .5, v - np.round(v)); dB = np.hypot(u - np.round(u), v - np.floor(v) - .5)
    d = np.minimum(dA, dB); edge = np.abs(dA - dB); ids = np.where(dA < dB, np.sin(np.floor(u) * 12.99 + np.round(v) * 78.23), np.sin(np.round(u) * 39.34 + np.floor(v) * 11.13)) * 43758.5 % 1
    n1, n2 = noise(161, 2.0, 3), noise(162, 1.4, 20); rim = step(edge, .10, .02); joint = step(edge, .025, .0)
    base = mix(rgb(96, 68, 44), rgb(132, 96, 62), step(ids * .6 + n1 * .4, .25, .75)); base = mix(base, rgb(196, 176, 142), rim * .7); base = mix(base, rgb(56, 40, 28), joint * .8)
    return base, .38 + .2 * n2 - .1 * rim, n1 * 0, (.5 - d) * .02 + n2 * .0012 - joint * .004


@layer("copperrib", 1.0)
def copperrib(s):
    """Copper grown into a rib: dark brown, fine ribs along it, and green only down in the seams between them."""
    t = (X * 18 + (noise(171, 2.6, 1, 8) - .5) * .4) % 1; seam = step(np.minimum(t, 1 - t), .12, .03); n1, n2 = noise(172, 2.0, 2), noise(173, 1.3, 30)
    base = mix(rgb(70, 46, 30), rgb(104, 70, 44), step(n1, .3, .7)); base = mix(base, rgb(132, 92, 58), step(n2, .7, .8) * .4); base = mix(base, rgb(58, 132, 98), seam * .85)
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


def main():
    args = sys.argv[1:]; sheet_path = args[args.index("--sheet") + 1] if "--sheet" in args else None; only = [a for a in args if not a.startswith("--") and a != sheet_path]
    for i, (name, tile, f) in enumerate(LAYERS):
        if only and name not in only: continue
        r = f(i)
        if len(r) == 5:   # photographed: the normal map is given
            col, rough, metal, n, ao = r; os.makedirs(OUT, exist_ok=True)
            for k, a in (("c", np.dstack([np.clip(col, 0, 1), rough])), ("d", np.dstack([n[..., 0], n[..., 1], ao, metal]))): Image.fromarray((a * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, f"{i:02d}_{name}.{k}.png"), optimize=True)
        else: save(i, name, tile, *r)
        print(i, name, flush=True)
    json.dump({"size": N, "layers": [{"name": n, "tile": t} for n, t, _ in LAYERS]}, open(os.path.join(OUT, "layers.json"), "w"), indent=1)
    if sheet_path:
        S = 480; im = Image.new("RGB", (S * 4, S * 5))
        for i, (name, _, _) in enumerate(LAYERS):
            c = np.asarray(Image.open(os.path.join(OUT, f"{i:02d}_{name}.c.png")))[::2, ::2][:S, :S].astype(float) / 255; d = np.asarray(Image.open(os.path.join(OUT, f"{i:02d}_{name}.d.png")))[::2, ::2][:S, :S].astype(float) / 255
            nx, ny = d[..., 0] * 2 - 1, d[..., 1] * 2 - 1; nz = np.sqrt(np.maximum(0, 1 - nx * nx - ny * ny)); L = np.array([-.6, .5, .62]); L /= np.linalg.norm(L); lit = np.clip(nx * L[0] + ny * L[1] + nz * L[2], 0, 1) * 1.3 * d[..., 2] + .25; im.paste(Image.fromarray((np.clip(c[..., :3] * lit[..., None], 0, 1) * 255).astype(np.uint8)), ((i % 4) * S, (i // 4) * S))
        im.save(sheet_path)


if __name__ == "__main__": main()
