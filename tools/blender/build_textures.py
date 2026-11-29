"""Tiling material textures the scenery uses: bark, burlap (sandbags) and rusty metal (tank traps, wire).

Run: blender -b --factory-startup --python tools/blender/build_textures.py
Writes assets/textures/<name>/{Diffuse.png (sRGB), nor_gl.png (OpenGL normal), arm.png (AO, roughness, metal)}.
Everything is made here from seeded noise (periodic, so every map tiles seamlessly); nothing is traced or copied.
Tile sizes (metres per repeat) must match MeshPass / the UVs the build scripts write: bark 0.3 m, burlap 0.4 m,
metal 0.5 m.
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import common  # noqa: E402

SIZE = 1024


def spectral(n, seed, beta=2.0, ax=1.0, ay=1.0, low=1.0):
    """Periodic fractal noise: white noise shaped by 1/f^beta in the frequency domain, normalised to 0..1.
    ax / ay stretch the pattern (a larger ay makes features shorter along y)."""
    rng = np.random.default_rng(seed)
    white = rng.standard_normal((n, n))
    fy = np.fft.fftfreq(n)[:, None] * n * ay
    fx = np.fft.fftfreq(n)[None, :] * n * ax
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1.0
    amp = 1.0 / np.power(np.maximum(f, low), beta / 2.0)
    amp[0, 0] = 0.0
    out = np.real(np.fft.ifft2(np.fft.fft2(white) * amp))
    out -= out.min()
    return out / max(out.max(), 1e-9)


def worley(n, count, seed, sx=1.0, sy=1.0):
    """Periodic cell noise: returns (F1, F2) distances in tile units, with x / y scaled by sx / sy."""
    rng = np.random.default_rng(seed)
    pts = rng.random((count, 2))
    ys, xs = np.mgrid[0:n, 0:n].astype(np.float32) / n
    f1 = np.full((n, n), 9.0, np.float32)
    f2 = np.full((n, n), 9.0, np.float32)
    for px, py in pts:
        dx = np.abs(xs - px)
        dy = np.abs(ys - py)
        dx = np.minimum(dx, 1.0 - dx) * sx
        dy = np.minimum(dy, 1.0 - dy) * sy
        d = np.sqrt(dx * dx + dy * dy)
        f2 = np.where(d < f1, f1, np.minimum(f2, d))
        f1 = np.minimum(f1, d)
    return f1, f2


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def blur(h, r):
    """Periodic box blur (twice, close to a Gaussian)."""
    out = h
    for _ in range(2):
        acc = np.zeros_like(out)
        for d in range(-r, r + 1):
            acc += np.roll(out, d, axis=0)
        out = acc / (2 * r + 1)
        acc = np.zeros_like(out)
        for d in range(-r, r + 1):
            acc += np.roll(out, d, axis=1)
        out = acc / (2 * r + 1)
    return out


def normal_map(h, strength):
    """OpenGL convention (green = +V). Rows run bottom to top, as Blender stores pixels."""
    du = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5 * strength
    dv = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 0.5 * strength
    n = np.stack([-du, -dv, np.ones_like(h)], axis=-1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * 0.5 + 0.5


def cavity(h, r, k):
    return np.clip(1.0 - (blur(h, r) - h) * k, 0.0, 1.0)


def save(name, kind, rgb, alpha=None):
    import bpy
    folder = os.path.join(common.TEXTURES, name)
    os.makedirs(folder, exist_ok=True)
    path = os.path.join(folder, kind + ".png")
    n = rgb.shape[0]
    img = bpy.data.images.new(f"{name}_{kind}", n, n, alpha=alpha is not None)
    img.colorspace_settings.name = "sRGB" if kind == "Diffuse" else "Non-Color"
    a = np.ones((n, n, 1)) if alpha is None else alpha[..., None]
    px = np.concatenate([np.clip(rgb, 0, 1), a], axis=-1).astype(np.float32)
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
    print("  wrote", path)


def mix(a, b, t):
    return a + (b - a) * t[..., None]


def bark():
    """Dark grey-brown bark: plates split by long vertical furrows, fine fibres, a few pale lichen spots.
    x runs round the branch, y along it. Tile 0.3 m."""
    n = SIZE
    # Furrows: zero crossings of noise that is long along y form a meandering, joined vertical network.
    a = spectral(n, 11, beta=2.4, ax=1.0, ay=5.0, low=3.0)
    b = spectral(n, 16, beta=2.0, ax=1.0, ay=3.0, low=6.0)
    ridge_a = 1.0 - np.abs(2.0 * a - 1.0)
    ridge_b = 1.0 - np.abs(2.0 * b - 1.0)
    crack = np.maximum(smoothstep(0.86, 0.985, ridge_a), 0.7 * smoothstep(0.9, 0.99, ridge_b))
    fibres = spectral(n, 12, beta=1.6, ax=1.0, ay=7.0)
    detail = spectral(n, 13, beta=2.2)
    broad = spectral(n, 14, beta=3.2)
    plate = (1.0 - ridge_a) * 0.5  # plates are highest between furrows
    h = 0.55 - 0.45 * crack + plate * 0.35 + 0.14 * (fibres - 0.5) + 0.1 * (detail - 0.5)
    h = np.clip(h, 0, 1)

    plate_col = np.array([0.33, 0.31, 0.28])
    dark_col = np.array([0.075, 0.062, 0.052])
    warm_col = np.array([0.30, 0.24, 0.19])
    lichen_col = np.array([0.52, 0.55, 0.47])
    col = mix(np.broadcast_to(plate_col, (n, n, 3)), np.broadcast_to(warm_col, (n, n, 3)), smoothstep(0.35, 0.75, broad))
    col = col * (0.8 + 0.4 * fibres[..., None]) * (0.85 + 0.3 * detail[..., None])
    col = mix(col, np.broadcast_to(dark_col, (n, n, 3)), np.clip(crack * 1.1, 0, 1))
    lichen = smoothstep(0.66, 0.74, spectral(n, 15, beta=2.6)) * (1.0 - crack) * smoothstep(0.4, 0.7, detail)
    col = mix(col, np.broadcast_to(lichen_col, (n, n, 3)), lichen * 0.8)
    ao = cavity(h, 6, 2.5) * (1.0 - 0.35 * crack)
    rough = np.clip(0.82 + 0.15 * crack - 0.08 * lichen + 0.05 * (detail - 0.5), 0, 1)
    save("bark", "Diffuse", col)
    save("bark", "nor_gl", normal_map(h, 7.0))
    save("bark", "arm", np.stack([ao, rough, np.zeros_like(h)], axis=-1))
    return col


def burlap():
    """Plain-weave jute sacking, faded and muddy. 64 threads per 0.4 m tile in each direction."""
    n = SIZE
    threads = 64
    ys, xs = np.mgrid[0:n, 0:n].astype(np.float64) / n
    X = xs * threads
    Y = ys * threads
    # Threads wander a little and vary in thickness (seeded per thread, periodic in the tile).
    rng = np.random.default_rng(21)
    warp_w = 0.36 + 0.1 * rng.random(threads)
    weft_w = 0.36 + 0.1 * rng.random(threads)
    wobble = (spectral(n, 22, beta=2.5, ax=6.0, ay=1.0) - 0.5) * 0.35
    X = X + wobble
    Y = Y + (spectral(n, 23, beta=2.5, ax=1.0, ay=6.0) - 0.5) * 0.35
    i = np.floor(X).astype(int) % threads
    j = np.floor(Y).astype(int) % threads
    fx = X - np.floor(X)
    fy = Y - np.floor(Y)
    pw = np.sqrt(np.clip(1 - ((fx - 0.5) / warp_w[i]) ** 2, 0, 1))
    pf = np.sqrt(np.clip(1 - ((fy - 0.5) / weft_w[j]) ** 2, 0, 1))
    # Over-under: each thread rises and dips along its length, opposite to its neighbours.
    warp = pw * (0.55 + 0.45 * np.cos(np.pi * (Y + i)))
    weft = pf * (0.55 + 0.45 * np.cos(np.pi * (X + j + 1)))
    weave = np.maximum(warp, weft)
    fibres = spectral(n, 24, beta=1.2)
    slub = spectral(n, 25, beta=2.0, ax=8.0, ay=1.0) * 0.5 + spectral(n, 26, beta=2.0, ax=1.0, ay=8.0) * 0.5
    h = np.clip(weave * (0.85 + 0.25 * slub) + 0.1 * (fibres - 0.5), 0, 1)
    gap = 1.0 - smoothstep(0.02, 0.25, weave)

    base = np.array([0.50, 0.41, 0.28])
    pale = np.array([0.62, 0.55, 0.42])
    mud = np.array([0.22, 0.17, 0.12])
    stain = spectral(n, 27, beta=3.0)
    col = mix(np.broadcast_to(base, (n, n, 3)), np.broadcast_to(pale, (n, n, 3)), smoothstep(0.45, 0.8, slub))
    col = col * (0.82 + 0.3 * fibres[..., None]) * (0.75 + 0.35 * h[..., None])
    col = mix(col, np.broadcast_to(mud, (n, n, 3)), smoothstep(0.5, 0.9, stain) * 0.45)
    col = col * (1.0 - 0.65 * gap[..., None])
    ao = np.clip(cavity(h, 2, 3.0) * (1 - 0.5 * gap), 0, 1)
    rough = np.clip(0.92 + 0.06 * gap, 0, 1)
    save("burlap", "Diffuse", col)
    save("burlap", "nor_gl", normal_map(h, 5.0))
    save("burlap", "arm", np.stack([ao, rough, np.zeros_like(h)], axis=-1))
    return col


def metal():
    """Weathered steel with rust: dark bare metal, orange and brown rust patches with pitting. Tile 0.5 m."""
    n = SIZE
    broad = spectral(n, 31, beta=3.0)
    mid = spectral(n, 32, beta=2.2)
    fine = spectral(n, 33, beta=1.3)
    f1, f2 = worley(n, 300, 34)
    pits = 1.0 - smoothstep(0.0, 0.012, f1)
    rust = smoothstep(0.42, 0.62, broad * 0.7 + mid * 0.3)
    heavy = smoothstep(0.62, 0.8, broad * 0.6 + fine * 0.4) * rust
    h = np.clip(0.5 + 0.25 * rust + 0.15 * heavy * fine - 0.3 * pits * rust + 0.04 * (fine - 0.5), 0, 1)

    steel = np.array([0.2, 0.2, 0.21])
    rust_col = np.array([0.29, 0.17, 0.10])
    dark_rust = np.array([0.14, 0.085, 0.06])
    streak = spectral(n, 35, beta=2.0, ax=1.0, ay=0.15)
    col = np.broadcast_to(steel, (n, n, 3)) * (0.85 + 0.3 * mid[..., None]) * (0.9 + 0.2 * streak[..., None])
    col = mix(col, np.broadcast_to(rust_col, (n, n, 3)) * (0.8 + 0.4 * fine[..., None]), rust)
    col = mix(col, np.broadcast_to(dark_rust, (n, n, 3)), np.clip(heavy * 0.8 + pits * rust * 0.6, 0, 1))
    ao = cavity(h, 3, 2.0)
    rough = np.clip(0.42 + 0.5 * rust + 0.05 * fine, 0, 1)
    metal_mask = np.clip(0.75 * (1.0 - rust), 0, 1)
    save("metal", "Diffuse", col)
    save("metal", "nor_gl", normal_map(h, 4.0))
    save("metal", "arm", np.stack([ao, rough, metal_mask], axis=-1))
    return col


if __name__ == "__main__":
    import bpy
    common.reset_scene()
    previews = [bark(), burlap(), metal()]
    # A side-by-side preview (each tiled 2 x 2 to show the seams are gone) for looking at.
    tiles = [np.concatenate([np.concatenate([p, p], 1)] * 2, 0) for p in previews]
    sheet = np.concatenate(tiles, axis=1)[::2, ::2]
    os.makedirs(common.PREVIEWS, exist_ok=True)
    h, w = sheet.shape[:2]
    img = bpy.data.images.new("textures_preview", w, h)
    img.pixels.foreach_set(np.concatenate([sheet, np.ones((h, w, 1))], -1).astype(np.float32).ravel())
    img.filepath_raw = os.path.join(common.PREVIEWS, "textures_tiled.png")
    img.file_format = "PNG"
    img.save()
    print("preview", img.filepath_raw)
