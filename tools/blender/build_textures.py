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


def paint():
    """Painted armour steel (task 6, the tank and the rifle): a bright neutral paint the material tint colours,
    faint mottling and brush/spray streaks, orange-peel, and small chips through to dark primer and bare steel,
    with a few scratches. 2048 px, tile 1.0 m (0.5 mm per pixel, so chips hold up at the closest zoom)."""
    n = 2048
    broad = spectral(n, 41, beta=3.2)
    mid = spectral(n, 42, beta=2.2)
    fine = spectral(n, 43, beta=1.1)
    streak = spectral(n, 44, beta=2.2, ax=1.0, ay=0.08)
    f1, f2 = worley(n, 900, 45)
    edge = f2 - f1
    # Chips: irregular flakes where cell noise and a clustering field agree (clustered, not evenly sprinkled).
    cluster = smoothstep(0.55, 0.8, spectral(n, 46, beta=2.6))
    chip_shape = smoothstep(0.009, 0.003, f1 + (mid - 0.5) * 0.012 + (fine - 0.5) * 0.006)
    chips = np.clip(chip_shape * (0.25 + cluster), 0, 1) * smoothstep(0.6, 0.85, fine * 0.4 + cluster * 0.8)
    bare = chips * smoothstep(0.5, 0.75, fine)  # the deepest chips show steel, the rest primer
    # Scratches: thin bright lines from a stretched noise's zero crossings, sparse.
    s1 = spectral(n, 47, beta=2.0, ax=0.12, ay=1.0)
    s2 = spectral(n, 48, beta=2.0, ax=1.0, ay=0.15)
    scratch = np.maximum(smoothstep(0.995, 1.0, 1 - np.abs(2 * s1 - 1)) * smoothstep(0.6, 0.75, broad),
                         smoothstep(0.996, 1.0, 1 - np.abs(2 * s2 - 1)) * smoothstep(0.55, 0.7, mid))
    peel = blur(spectral(n, 49, beta=0.6), 1)
    h = np.clip(0.7 - 0.25 * chips - 0.08 * scratch + 0.02 * (peel - 0.5) + 0.02 * (mid - 0.5), 0, 1)

    paint_col = np.array([0.80, 0.80, 0.78])
    primer = np.array([0.22, 0.2, 0.18])
    steel = np.array([0.36, 0.36, 0.37])
    tone = 0.92 + 0.1 * (broad[..., None] - 0.5) + 0.06 * (mid[..., None] - 0.5) + 0.05 * (streak[..., None] - 0.5)
    col = np.broadcast_to(paint_col, (n, n, 3)) * tone
    col = mix(col, np.broadcast_to(primer, (n, n, 3)), np.clip(chips * 0.9, 0, 1))
    col = mix(col, np.broadcast_to(steel, (n, n, 3)), np.clip(bare + scratch * 0.7, 0, 1))
    ao = np.clip(cavity(h, 2, 3.0), 0, 1)
    rough = np.clip(0.62 + 0.08 * (fine - 0.5) - 0.25 * bare - 0.15 * scratch + 0.06 * (streak - 0.5), 0, 1)
    metal_mask = np.clip(bare * 0.9 + scratch * 0.8, 0, 1)
    save("paint", "Diffuse", col)
    save("paint", "nor_gl", normal_map(h, 3.0))
    save("paint", "arm", np.stack([ao, rough, metal_mask], axis=-1))
    return col[::2, ::2]


def cloth():
    """Uniform cloth (task 6): ripstop weave (a heavier thread grid every ~6 mm over a fine plain weave) with a soft
    three-tone blotch pattern in brightness only, so the material tint gives each faction its colour and the cloth
    still reads as patterned up close. Faded, a little worn. 1024 px, tile 0.5 m."""
    n = SIZE
    ys, xs = np.mgrid[0:n, 0:n].astype(np.float64) / n
    fine_threads = 256  # 2 mm pitch: visible at the closest zoom as texture, mips average it out further away
    X = xs * fine_threads + (spectral(n, 51, beta=2.5) - 0.5) * 0.6
    Y = ys * fine_threads + (spectral(n, 52, beta=2.5) - 0.5) * 0.6
    weave = 0.5 + 0.25 * np.cos(2 * np.pi * X) * np.cos(np.pi * (np.floor(Y) % 2)) + 0.25 * np.cos(2 * np.pi * Y)
    rip = 80  # 6.25 mm ripstop grid
    gx = np.abs(((xs * rip) % 1.0) - 0.5)
    gy = np.abs(((ys * rip) % 1.0) - 0.5)
    grid = np.maximum(smoothstep(0.43, 0.49, gx), smoothstep(0.43, 0.49, gy))
    # Blotches: two thresholded noise fields, soft edged; brightness 0.82 / 1.0 / 1.14.
    a = spectral(n, 53, beta=3.0, low=3.0)
    b = spectral(n, 54, beta=3.0, low=3.0)
    dark = smoothstep(0.6, 0.66, a)
    light = smoothstep(0.62, 0.68, b) * (1 - dark)
    wear = spectral(n, 55, beta=2.4)
    fibres = spectral(n, 56, beta=1.0)
    h = np.clip(0.5 + 0.18 * (weave - 0.5) + 0.22 * grid + 0.08 * (fibres - 0.5), 0, 1)
    base = 0.86 * (1.0 - 0.16 * dark + 0.13 * light) * (0.94 + 0.08 * weave + 0.05 * grid)
    base = base * (0.95 + 0.1 * (wear - 0.5)) * (0.97 + 0.06 * fibres)
    col = np.stack([base, base * 0.995, base * 0.985], axis=-1)
    ao = np.clip(cavity(h, 1, 2.0), 0, 1)
    rough = np.clip(0.9 + 0.05 * (fibres - 0.5), 0, 1)
    save("cloth", "Diffuse", col)
    save("cloth", "nor_gl", normal_map(h, 2.5))
    save("cloth", "arm", np.stack([ao, rough, np.zeros_like(h)], axis=-1))
    return col


def skin():
    """Weathered skin for the face (task 6): fine pores, blotchy redness, a little stubble darkening. 512 px, tile
    0.15 m. The tint stays white; the colour is in the texture."""
    n = 512
    pores_f1, _ = worley(n, 2200, 61)
    pores = smoothstep(0.004, 0.0, pores_f1)
    red = spectral(n, 62, beta=2.6)
    mott = spectral(n, 63, beta=1.8)
    h = np.clip(0.6 - 0.25 * pores + 0.05 * (mott - 0.5), 0, 1)
    base = np.array([0.56, 0.44, 0.37])
    redder = np.array([0.58, 0.40, 0.34])
    col = mix(np.broadcast_to(base, (n, n, 3)), np.broadcast_to(redder, (n, n, 3)), smoothstep(0.45, 0.8, red) * 0.4)
    col = col * (0.93 + 0.1 * mott[..., None]) * (1 - 0.12 * pores[..., None])
    ao = np.clip(cavity(h, 1, 2.0), 0, 1)
    rough = np.clip(0.55 + 0.15 * pores + 0.1 * (mott - 0.5), 0, 1)
    save("skin", "Diffuse", col)
    save("skin", "nor_gl", normal_map(h, 1.5))
    save("skin", "arm", np.stack([ao, rough, np.zeros_like(h)], axis=-1))
    return np.repeat(np.repeat(col, 2, 0), 2, 1)


def leather():
    """Boots, gloves, straps and rubber parts (task 6): pebbled grain and creases, scuffs, in a bright neutral the
    tint darkens. 1024 px, tile 0.3 m."""
    n = SIZE
    f1, f2 = worley(n, 2600, 71)
    grain = smoothstep(0.0, 0.012, f2 - f1)
    crease = 1 - np.abs(2 * spectral(n, 72, beta=2.2, ax=1.0, ay=4.0) - 1)
    crease = smoothstep(0.93, 0.99, crease)
    scuff = smoothstep(0.62, 0.8, spectral(n, 73, beta=2.0)) * smoothstep(0.4, 0.7, spectral(n, 74, beta=1.2))
    mott = spectral(n, 75, beta=2.8)
    h = np.clip(0.55 + 0.12 * grain - 0.25 * crease - 0.05 * scuff, 0, 1)
    v = 0.72 * (0.9 + 0.12 * mott) * (0.92 + 0.1 * grain) * (1 - 0.3 * crease) * (1 + 0.35 * scuff)
    col = np.stack([v, v * 0.97, v * 0.93], axis=-1)
    ao = np.clip(cavity(h, 2, 3.0), 0, 1)
    rough = np.clip(0.62 + 0.15 * scuff + 0.1 * crease - 0.06 * grain, 0, 1)
    save("leather", "Diffuse", col)
    save("leather", "nor_gl", normal_map(h, 3.0))
    save("leather", "arm", np.stack([ao, rough, np.zeros_like(h)], axis=-1))
    return col


BUILDERS = {"bark": bark, "burlap": burlap, "metal": metal, "paint": paint, "cloth": cloth, "skin": skin,
            "leather": leather}


if __name__ == "__main__":
    import bpy
    common.reset_scene()
    args = common.script_args()
    only = args[args.index("--only") + 1].split(",") if "--only" in args else list(BUILDERS)
    previews = [BUILDERS[name]() for name in only]
    # A side-by-side preview (each tiled 2 x 2 to show the seams are gone) for looking at.
    tiles = [np.concatenate([np.concatenate([p, p], 1)] * 2, 0) for p in previews]
    sheet = np.concatenate(tiles, axis=1)[::2, ::2]
    os.makedirs(common.PREVIEWS, exist_ok=True)
    h, w = sheet.shape[:2]
    img = bpy.data.images.new("textures_preview", w, h)
    img.pixels.foreach_set(np.concatenate([sheet, np.ones((h, w, 1))], -1).astype(np.float32).ravel())
    img.filepath_raw = os.path.join(common.PREVIEWS, "textures_tiled.png" if len(only) == len(BUILDERS) or only == ["bark", "burlap", "metal"]
                                    else "textures_tiled_" + "_".join(only) + ".png")
    img.file_format = "PNG"
    img.save()
    print("preview", img.filepath_raw)
