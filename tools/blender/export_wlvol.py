"""Turns a Mantaflow OpenVDB cache (from bake_blast.py) into a .wlvol voxel sequence the game ray-marches (task 7).
Runs inside Blender, which bundles pyopenvdb and numpy:

    blender -b --factory-startup --python tools/blender/export_wlvol.py -- <preset> [--out PATH]

Reads E:\\WinterLine-data\\volumes\\<preset>\\{meta.json,cache}; the noise (upres) cache is used when present.
Writes the .wlvol (assets/volumes/<name>.wlvol, or volumes\\proof\\proof.wlvol for the proof), stats.json next to the
cache and check.png (projections made from the written bytes, to confirm orientation).

.wlvol, little-endian: "WLVL", u32 version 1, u32 dimX, dimY, dimZ, u32 frameCount, f32 fps, f32 voxelMetres,
f32 densityMax, f32 temperatureMax, then per frame dimX*dimY*dimZ byte pairs (density, temperature), X fastest, then
Y (up), then Z.

Channel meaning (linear, byte b in 0..255):
- density = b / 255 * densityMax, in Mantaflow density units (an inflow emits 1.0). densityMax is the 99.95th
  percentile of the non-zero voxels over all frames; higher values are clipped (stats.json says how many).
- temperature = b / 255 * temperatureMax, in kelvin. 0 = not burning. Made from Mantaflow's flame grid (0..1):
  flame below FLAME_FLOOR -> 0, else FLAME_COLD_K + flame * (FLAME_HOT_K - FLAME_COLD_K). temperatureMax = FLAME_HOT_K.
Axes: game X = Blender x, game Y (up) = Blender z, game Z = -Blender y (the glTF convention the meshes use).
The box is dimX*voxel by dimY*voxel by dimZ*voxel metres; its bottom face is the ground and its pivot is the centre
of that bottom face (where the blast starts). The first voxel layer (Y index 0) is the ground boundary, usually empty.
"""
import json
import os
import struct
import sys

import numpy as np
import pyopenvdb as vdb

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.abspath(os.path.join(HERE, "..", ".."))
VOLUMES = r"E:\WinterLine-data\volumes"
NAMES = {"proof": None, "blast": "blast_ground", "smoke": "smoke_white"}

FLAME_FLOOR = 0.02
FLAME_COLD_K = 800.0
FLAME_HOT_K = 2600.0
DENSITY_PERCENTILE = 99.95
EDGE_LIMIT = 0.01  # share of a frame's mass allowed in the outer voxel layer of the sides and top


def script_args():
    argv = sys.argv
    return argv[argv.index("--") + 1:] if "--" in argv else []


def source_dims(meta):
    size = meta["size"]
    longest = max(size)
    base = [int(round(meta["res"] * s / longest)) for s in size]
    return base, max(1, meta["noise"] or 1)


def read_grid(path, name, dims, optional=False):
    """Dense float32 array [x, y, z] in Blender index space (index 0 = the domain's min corner). A missing grid is
    an error unless optional (then zeros)."""
    arr = np.zeros(dims, dtype=np.float32)
    try:
        g = vdb.read(path, name)
    except (KeyError, LookupError, ValueError, RuntimeError) as e:
        if optional:
            return arr
        raise RuntimeError(f"{path} has no grid {name!r} ({e})") from e
    lo, hi = g.evalActiveVoxelBoundingBox()
    if g.activeVoxelCount() and (min(lo) < 0 or any(h >= d for h, d in zip(hi, dims))):
        raise RuntimeError(f"{path}:{name} active voxels {lo}..{hi} fall outside the domain {dims}")
    g.copyToArray(arr, ijk=(0, 0, 0))
    return arr


def to_game(a):
    """Blender [x, y, z] -> array [Z, Y, X] in C order (so X is fastest), game Y = z up, game Z = -y."""
    return np.ascontiguousarray(a.transpose(1, 2, 0)[::-1])


def downsample(a, k):
    if k == 1:
        return a
    z, y, x = a.shape
    return a.reshape(z // k, k, y // k, k, x // k, k).mean(axis=(1, 3, 5))


def frame_files(cache, frames):
    data = os.path.join(cache, "data")
    noise = os.path.join(cache, "noise")
    for f in range(1, frames + 1):
        d = os.path.join(data, f"fluid_data_{f:04d}.vdb")
        n = os.path.join(noise, f"fluid_noise_{f:04d}.vdb")
        yield f, d, (n if os.path.exists(n) else None)


def load_frames(meta, cache):
    base, up = source_dims(meta)
    store = meta["store"]  # game X, Y, Z
    dens, temp = [], []
    used_noise = None
    for f, dpath, npath in frame_files(cache, meta["frames"]):
        if not os.path.exists(dpath):
            raise RuntimeError(f"missing cache frame {dpath}")
        if npath:
            dims = [b * up for b in base]
            d = read_grid(npath, "density_noise", dims)  # the upres cache names its grids *_noise
            fl = read_grid(npath, "flame_noise", dims, optional=True)
            used_noise = True
        else:
            dims = base
            d = read_grid(dpath, "density", dims)
            fl = read_grid(dpath, "flame", dims, optional=True)
            used_noise = False
        gd, gf = to_game(d), to_game(fl)
        k = gd.shape[2] // store[0]
        if (gd.shape[2], gd.shape[1], gd.shape[0]) != (store[0] * k, store[1] * k, store[2] * k):
            raise RuntimeError(f"source {gd.shape[::-1]} is not a whole multiple of the store size {store}")
        dens.append(downsample(gd, k).astype(np.float32))
        temp.append(downsample(gf, k).astype(np.float32))
        print(f"[export] frame {f} max density {dens[-1].max():.3f} flame {temp[-1].max():.3f}", flush=True)
    return dens, temp, used_noise, k


def flame_to_kelvin(fl):
    return np.where(fl < FLAME_FLOOR, 0.0, FLAME_COLD_K + np.clip(fl, 0, 1) * (FLAME_HOT_K - FLAME_COLD_K))


def quantise(a, top):
    return np.clip(np.rint(a / top * 255.0), 0, 255).astype(np.uint8)


def stats_for(dens_bytes, dmax, voxel):
    """Per frame: mass (sum of density), occupied voxels, share of mass in the outer layer of the sides and top."""
    out = []
    for b in dens_bytes:
        a = b.astype(np.float64) / 255.0 * dmax
        mass = float(a.sum())
        # Outer layer of the four sides and the top (the ground layer y=0 may hold smoke); edges counted once each face.
        edge = float(a[0].sum() + a[-1].sum() + a[:, :, 0].sum() + a[:, :, -1].sum() + a[:, -1, :].sum())
        out.append(dict(mass=round(mass, 2), occupied=int((b > 0).sum()), edge_share=round(edge / mass, 5) if mass else 0.0,
                        top_y_m=round(float(np.nonzero(b.any(axis=(0, 2)))[0].max() + 1) * voxel, 2) if b.any() else 0.0))
    return out


def check_image(dens_bytes, temp_bytes, path, frames_to_show):
    """Side (looking along -Z) and top (looking down Y) absorption projections of chosen frames, from the bytes."""
    import bpy
    tiles = []
    for i in frames_to_show:
        d = dens_bytes[i].astype(np.float32) / 255.0
        t = temp_bytes[i].astype(np.float32) / 255.0
        side = 1.0 - np.exp(-d.sum(axis=0) * 0.15)          # [Y, X]
        top = 1.0 - np.exp(-d.sum(axis=1) * 0.15)           # [Z, X]
        glow_side = np.clip(t.max(axis=0), 0, 1)
        glow_top = np.clip(t.max(axis=1), 0, 1)

        def rgb(a, g, flip_rows):
            img = np.stack([0.9 - 0.8 * a + g, 0.92 - 0.82 * a + 0.55 * g, 0.95 - 0.85 * a + 0.1 * g], axis=-1)
            return np.clip(img[::-1] if flip_rows else img, 0, 1)
        # Blender images store the bottom row first: side view row 0 = ground (Y=0) is already bottom.
        s = rgb(side, glow_side, False)
        # Top view: show game -Z (Blender +y, "north") at the top of the picture.
        tp = rgb(top, glow_top, False)
        tile = np.concatenate([s, np.ones((s.shape[0], 4, 3)), np.pad(tp, ((0, s.shape[0] - tp.shape[0]), (0, 0), (0, 0)), constant_values=1.0)], axis=1)
        tiles.append(tile)
    gap = np.ones((tiles[0].shape[0], 8, 3))
    sheet = np.concatenate(sum(([t, gap] for t in tiles), [])[:-1], axis=1)
    h, w = sheet.shape[:2]
    rgba = np.concatenate([sheet, np.ones((h, w, 1))], axis=-1).astype(np.float32)
    img = bpy.data.images.new("check", w, h, alpha=True)
    img.pixels = rgba.ravel()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()


def main():
    args = script_args()
    preset = args[0]
    root = os.path.join(VOLUMES, preset)
    with open(os.path.join(root, "meta.json")) as fh:
        meta = json.load(fh)
    if "--out" in args:
        out = args[args.index("--out") + 1]
    elif NAMES[preset]:
        out = os.path.join(PROJECT, "assets", "volumes", NAMES[preset] + ".wlvol")
    else:
        out = os.path.join(root, f"{preset}.wlvol")
    dens, temp, used_noise, k = load_frames(meta, os.path.join(root, "cache"))
    store = meta["store"]
    voxel = meta["size"][0] / store[0]
    if abs(meta["size"][2] / store[1] - voxel) > 1e-4 or abs(meta["size"][1] / store[2] - voxel) > 1e-4:
        raise RuntimeError(f"store {store} does not keep voxels cubic for domain {meta['size']}")

    nz = np.concatenate([d[d > 1e-4].ravel() for d in dens])
    dmax = float(np.percentile(nz, DENSITY_PERCENTILE)) if nz.size else 1.0
    clipped = int(sum(int((d > dmax).sum()) for d in dens))
    dens_b = [quantise(d, dmax) for d in dens]
    temp_b = [quantise(flame_to_kelvin(t), FLAME_HOT_K) for t in temp]

    os.makedirs(os.path.dirname(out), exist_ok=True)
    tmp = out + ".tmp"
    with open(tmp, "wb") as fh:
        fh.write(b"WLVL")
        fh.write(struct.pack("<5I4f", 1, store[0], store[1], store[2], len(dens), float(meta["fps"]), float(voxel),
                             dmax, FLAME_HOT_K))
        for db, tb in zip(dens_b, temp_b):
            fh.write(np.stack([db, tb], axis=-1).tobytes())
    os.replace(tmp, out)

    per_frame = stats_for(dens_b, dmax, voxel)
    empty = [i for i, s in enumerate(per_frame) if s["occupied"] == 0]
    stats = dict(out=out, bytes=os.path.getsize(out), dims=store, frames=len(dens), fps=meta["fps"], voxel_m=voxel,
                 box_m=[round(s * voxel, 3) for s in store], density_max=dmax, density_clipped_voxels=clipped,
                 temperature_max_k=FLAME_HOT_K, used_noise=used_noise, downsample=k, empty_frames=empty,
                 max_edge_share=max(s["edge_share"] for s in per_frame), burning_frames=sum(1 for t in temp_b if t.any()),
                 per_frame=per_frame)
    with open(os.path.join(root, "stats.json"), "w") as fh:
        json.dump(stats, fh, indent=1)
    n = len(dens_b)
    show = sorted({min(n - 1, int(n * f)) for f in (0.05, 0.2, 0.45, 0.7, 0.99)})
    check_image(dens_b, temp_b, os.path.join(root, "check.png"), show)
    print(f"[export] {out} {stats['bytes']} bytes, density max {dmax:.3f}, clipped {clipped}, empty frames {empty}, "
          f"max edge share {stats['max_edge_share']}, frames shown in check.png {show}", flush=True)
    masses = [s["mass"] for s in per_frame]
    print("[export] mass by frame", masses, flush=True)
    if empty or stats["max_edge_share"] > EDGE_LIMIT:
        sys.exit(f"[export] FAILED: empty frames {empty}, max edge share {stats['max_edge_share']} (limit {EDGE_LIMIT})")


if __name__ == "__main__":
    main()
