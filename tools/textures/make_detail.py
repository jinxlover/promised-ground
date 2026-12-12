"""v0.3.8 (places G26): close-up detail for the places' layers, one small seamless picture a kind. Run: python tools/textures/make_detail.py
(numpy and Pillow, a few seconds).

Writes assets/textures/places/detail_<nn>_<name>.png (512 x 512): r, g the normal's x and y (the same way round as the layers' .d.png:
x = -dh/du, y = +dh/dv), b the roughness it adds (0.5 none, 0 is 0.25 smoother, 1 is 0.25 rougher), a 255. And detail.json: the kinds in order with
the metres one picture covers. layers.json (tools/blender/humans/make_materials.py) names each layer's kind and strength. place.frag lays the kind over a
layer where a pixel is under look.walls.detailNear (1 cm), so paint, cast iron, felt and paste stop going soft in first person and close up.
"""
import json, os
import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, "..", "..", "assets", "textures", "places"); N = 512
KINDS = []   # (name, tile metres, function)


def kind(name, tile):
    def wrap(f): KINDS.append((name, tile, f)); return f
    return wrap


def noise(seed, beta=2.0, low=1, high=256, sx=1.0, sy=1.0):
    """Seamless fractal noise centred on 0, unit spread. sx < 1 lets finer detail through across x (streaks run along y); sy < 1 the other way."""
    r = np.random.default_rng(seed); f = np.fft.fftfreq(N) * N; fx, fy = np.meshgrid(f * sx, f * sy); k = np.hypot(fx, fy); k[0, 0] = 1
    a = np.where((k >= low) & (k <= high), k ** (-beta / 2 - .5), 0); n = np.fft.ifft2(np.fft.fft2(r.normal(size=(N, N))) * a).real; return (n - n.mean()) / max(n.std(), 1e-12)


def blur(a, r):
    f = np.fft.fftfreq(N); g = np.exp(-2 * (np.pi * r) ** 2 * (f[:, None] ** 2 + f[None] ** 2)); return np.fft.ifft2(np.fft.fft2(a) * g).real


def bumps(seed, count, rmin, rmax, hmin, hmax, tile, pit=False):
    """Round grains (or pits) of radius rmin..rmax m and height hmin..hmax m, the highest kept where they touch. Wraps."""
    r = np.random.default_rng(seed); out = np.zeros((N, N))
    for _ in range(count):
        cx, cy = r.random(2) * N; R = max(r.uniform(rmin, rmax) / tile * N, .6); h = r.uniform(hmin, hmax); k = int(R) + 2
        xs = np.arange(int(cx) - k, int(cx) + k + 1); ys = np.arange(int(cy) - k, int(cy) + k + 1); d = np.hypot(xs[None] + .5 - cx, ys[:, None] + .5 - cy) / R
        v = np.where(d < 1, h * np.sqrt(np.maximum(0, 1 - d * d)), 0); ix = np.ix_(ys % N, xs % N); out[ix] = np.maximum(out[ix], v)
    return -out if pit else out


def strokes(seed, count, lmin, lmax, tile, bend=.4, dirs=None, width=1):
    """Thin lines (fibres, scratches) of length lmin..lmax m, drawn on a canvas three tiles wide and folded back, so they cross the edges whole.
    dirs: preferred angles (radians) to pick from with a little spread; None: any way. Returns 0..1 coverage."""
    r = np.random.default_rng(seed); im = Image.new("F", (3 * N, 3 * N), 0); dr = ImageDraw.Draw(im)
    for _ in range(count):
        x, y = (r.random(2) + 1) * N; a = r.uniform(0, np.pi) if dirs is None else r.choice(dirs) + r.normal(0, .12); L = r.uniform(lmin, lmax) / tile * N; s = r.uniform(.4, 1.0); pts = [(x, y)]
        for _ in range(4): a += r.normal(0, bend * .5); x += np.cos(a) * L / 4; y += np.sin(a) * L / 4; pts.append((x, y))
        dr.line(pts, fill=s, width=width)
    a = np.asarray(im); return np.clip(sum(a[j * N:(j + 1) * N, i * N:(i + 1) * N] for j in range(3) for i in range(3)), 0, 1)


@kind("paint", 0.3)
def paint():
    """Paint over iron: orange-peel ripple, pin pits, a few fine scuffs."""
    peel = noise(1, 2.6, 14, 70) * 1e-4; pits = bumps(2, 260, .0004, .001, 1e-4, 2e-4, .3, pit=True); scuff = strokes(3, 40, .01, .05, .3, .2)
    return peel + pits - blur(scuff, .7) * 2e-5, -pits / 2e-4 * .4 + scuff * .3


@kind("cast", 0.3)
def cast():
    """Cast iron's sand skin: a fine even grit with the odd larger grain."""
    sand = noise(11, .8, 40, 256) * 6e-5; grains = bumps(12, 1400, .0003, .0008, 4e-5, 1.2e-4, .3)
    return sand + grains, noise(13, 1.6, 24, 120) * .08


@kind("felt", 0.25)
def felt():
    """Matted fibres every way, a little fluff between (turf, burlap)."""
    f = blur(strokes(21, 2600, .003, .012, .25, .9), .6); fine = noise(22, 1.0, 60, 256) * 4e-5
    return f * 3e-4 + fine, f * .2 - .05


@kind("scratch", 0.4)
def scratch():
    """Micro-scratches in a few directions, dull lines on a polished skin (steel, brass, shell, copper)."""
    s = blur(strokes(31, 420, .02, .15, .4, .05, dirs=[.3, 1.9, 2.6]), .5)
    return -s * 6e-5 + noise(32, 1.6, 20, 200) * 6e-6, s * .45 - .05


@kind("soil", 0.3)
def soil():
    """Loose grains and crumbs (earth, ore heaps)."""
    g = bumps(41, 2600, .0003, .0016, 1e-4, 6e-4, .3); fine = noise(42, 1.0, 50, 256) * 5e-5
    return g + fine, noise(43, 1.6, 24, 120) * .1


@kind("grain", 0.4)
def grain():
    """Timber grain: long fibres and open pores along u."""
    long = noise(51, 1.4, 6, 200, sy=.08) * 8e-5; pores = blur(strokes(52, 500, .004, .02, .4, .02, dirs=[0.0]), .4)
    return long - pores * 1.5e-4, pores * .3


@kind("pores", 0.4)
def pores():
    """Concrete and brick: blow holes and pores in a sandy face."""
    holes = bumps(61, 1100, .0003, .002, 2e-4, 8e-4, .4, pit=True); sand = noise(62, .9, 40, 256) * 5e-5
    return holes + sand, -holes / 8e-4 * .3 + noise(63, 1.6, 24, 120) * .06


@kind("grit", 0.3)
def grit():
    """Packed paste: sand grains with the odd pebble pressed in."""
    sand = bumps(71, 2400, .0002, .0008, 6e-5, 2.5e-4, .3); peb = bumps(72, 50, .002, .004, 5e-4, 1e-3, .3); fine = noise(73, 1.2, 30, 256) * 3e-5
    return np.maximum(sand, peb) + fine, noise(74, 1.6, 24, 120) * .08 - peb / 1e-3 * .1


def save(i, name, tile, h, rough):
    px = tile / N; gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * px); gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * px); inv = 1 / np.sqrt(1 + gx * gx + gy * gy)
    a = np.dstack([-gx * inv * .5 + .5, gy * inv * .5 + .5, np.clip(.5 + np.clip(rough, -.25, .25) * 2, 0, 1), np.ones((N, N))]); os.makedirs(OUT, exist_ok=True)
    Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, f"detail_{i:02d}_{name}.png"), optimize=True)
    n = np.hypot(a[..., 0] - .5, a[..., 1] - .5) * 2; print(i, name, f"tile {tile} m, normal tilt p50 {np.degrees(np.arcsin(np.percentile(n, 50))):.1f} p95 {np.degrees(np.arcsin(min(np.percentile(n, 95), 1))):.1f} degrees", flush=True)


def main():
    for i, (name, tile, f) in enumerate(KINDS): h, rough = f(); save(i, name, tile, h, rough)
    json.dump({"size": N, "kinds": [{"name": n, "tile": t} for n, t, _ in KINDS]}, open(os.path.join(OUT, "detail.json"), "w"), indent=1)


if __name__ == "__main__": main()
