"""Turns a Mantaflow OpenVDB cache (from bake_blast.py) into a .wlvol voxel sequence the game ray-marches (task 7).
Runs inside Blender, which bundles pyopenvdb and numpy:

    blender -b --factory-startup --python tools/blender/export_wlvol.py -- <preset> [--out PATH]

Reads E:\\WinterLine-data\\volumes\\<preset>\\{meta.json,cache}; the noise (upres) cache is used when present.
Writes E:\\WinterLine-data\\volumes\\<preset>\\<name>.wlvol (the Mantaflow route stays on E:; the game's assets come
from procedural_volume.py, which shares write_checked below), stats.json and check.png (projections made from the
bytes, to confirm orientation). write_checked refuses to write (and removes old outputs) when a frame is empty or
more than EDGE_LIMIT of a frame's mass lies within EDGE_BAND voxels of the sides or top.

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
# Mantaflow results stay on E: (the game assets are made by procedural_volume.py, see build_volumes.py).
NAMES = {"proof": "proof", "mfblast": "mf_blast_ground", "mfsmoke": "mf_smoke_white"}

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


EDGE_BAND = 4  # voxels: the clipping check looks at this many layers next to the sides and the top


def stats_for(dens_bytes, dmax, voxel):
    """Per frame: mass (sum of density), occupied voxels, share of mass within EDGE_BAND voxels of the four sides or
    the top (the ground face y=0 may hold smoke), and the highest occupied height."""
    out = []
    b_ = EDGE_BAND
    for b in dens_bytes:
        a = b.astype(np.float64) / 255.0 * dmax
        mass = float(a.sum())
        inner = a[b_:-b_, :-b_, b_:-b_].sum()  # [Z, Y, X]: away from the X/Z sides and the top
        edge = mass - float(inner)
        out.append(dict(mass=round(mass, 2), occupied=int((b > 0).sum()), edge_share=round(edge / mass, 5) if mass else 0.0,
                        top_y_m=round(float(np.nonzero(b.any(axis=(0, 2)))[0].max() + 1) * voxel, 2) if b.any() else 0.0))
    return out


def check_image(dens_bytes, temp_bytes, path, frames_to_show):
    """Side (looking along -Z, ground at the bottom) and top (looking down Y) absorption projections of chosen frames,
    made from the bytes; burning voxels tint orange."""
    import bpy
    tiles = []
    for i in frames_to_show:
        d = dens_bytes[i].astype(np.float32) / 255.0
        t = temp_bytes[i].astype(np.float32) / 255.0
        side = 1.0 - np.exp(-d.sum(axis=0) * 0.15)          # [Y, X]
        top = 1.0 - np.exp(-d.sum(axis=1) * 0.15)           # [Z, X]

        def rgb(a, g):
            img = np.stack([0.9 - 0.8 * a + g, 0.92 - 0.82 * a + 0.55 * g, 0.95 - 0.85 * a + 0.1 * g], axis=-1)
            return np.clip(img, 0, 1)
        s = rgb(side, np.clip(t.max(axis=0), 0, 1))  # Blender images store the bottom row first: ground at bottom
        tp = rgb(top, np.clip(t.max(axis=1), 0, 1))
        h = max(s.shape[0], tp.shape[0])
        pad = lambda im: np.pad(im, ((0, h - im.shape[0]), (0, 0), (0, 0)), constant_values=1.0)
        tiles.append(np.concatenate([pad(s), np.ones((h, 4, 3)), pad(tp)], axis=1))
    gap = np.ones((tiles[0].shape[0], 8, 3))
    sheet = np.concatenate(sum(([t, gap] for t in tiles), [])[:-1], axis=1)
    h, w = sheet.shape[:2]
    rgba = np.concatenate([sheet, np.ones((h, w, 1))], axis=-1).astype(np.float32)
    img = bpy.data.images.new("check", w, h, alpha=True)
    img.pixels = rgba.ravel()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()


def remove_stale(out, root):
    """A failed build must not leave an older .wlvol or stats.json that looks like this run's result."""
    for p in (out, out + ".tmp", os.path.join(root, "stats.json"), os.path.join(root, "check.png")):
        if os.path.exists(p):
            os.remove(p)


def write_checked(out, root, dens, temp_k, fps, voxel, temperature_max, extra=None, density_max=None):
    """Quantises float frames ([Z, Y, X] arrays: density, kelvin), checks them (no empty frame, nothing within
    EDGE_BAND of the sides/top beyond EDGE_LIMIT), writes check.png and stats.json, and only then the .wlvol
    (through a temporary file). On a failed check the old outputs are removed and the script exits non-zero."""
    remove_stale(out, root)
    if density_max is None:
        nz = np.concatenate([d[d > 1e-4].ravel() for d in dens])
        density_max = float(np.percentile(nz, DENSITY_PERCENTILE)) if nz.size else 1.0
    clipped = int(sum(int((d > density_max).sum()) for d in dens))
    dens_b = [quantise(d, density_max) for d in dens]
    temp_b = [quantise(t, temperature_max) for t in temp_k]
    dz, dy, dx = dens_b[0].shape
    per_frame = stats_for(dens_b, density_max, voxel)
    empty = [i for i, s in enumerate(per_frame) if s["occupied"] == 0]
    stats = dict(out=out, bytes=40 + 2 * dx * dy * dz * len(dens_b), dims=[dx, dy, dz], frames=len(dens_b), fps=fps,
                 voxel_m=voxel, box_m=[round(s * voxel, 3) for s in (dx, dy, dz)], density_max=density_max,
                 density_clipped_voxels=clipped, temperature_max_k=temperature_max, empty_frames=empty,
                 edge_band_voxels=EDGE_BAND, max_edge_share=max(s["edge_share"] for s in per_frame),
                 burning_frames=sum(1 for t in temp_b if t.any()), **(extra or {}), per_frame=per_frame)
    n = len(dens_b)
    show = sorted({min(n - 1, int(n * f)) for f in (0.05, 0.2, 0.45, 0.7, 0.99)})
    check_image(dens_b, temp_b, os.path.join(root, "check.png"), show)
    with open(os.path.join(root, "stats.json"), "w") as fh:
        json.dump(stats, fh, indent=1)
    print(f"[export] {out}: density max {density_max:.3f}, clipped {clipped}, empty frames {empty}, max edge share "
          f"{stats['max_edge_share']}, check.png frames {show}", flush=True)
    print("[export] mass by frame", [s["mass"] for s in per_frame], flush=True)
    if empty or stats["max_edge_share"] > EDGE_LIMIT:
        os.remove(os.path.join(root, "stats.json"))
        sys.exit(f"[export] FAILED: empty frames {empty}, max edge share {stats['max_edge_share']} (limit {EDGE_LIMIT}); "
                 f"no .wlvol written")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    tmp = out + ".tmp"
    with open(tmp, "wb") as fh:
        fh.write(b"WLVL")
        fh.write(struct.pack("<5I4f", 1, dx, dy, dz, n, float(fps), float(voxel), density_max, temperature_max))
        for db, tb in zip(dens_b, temp_b):
            fh.write(np.stack([db, tb], axis=-1).tobytes())
    os.replace(tmp, out)
    print(f"[export] wrote {out} {os.path.getsize(out)} bytes", flush=True)
    return stats


def output_path(preset, args=()):
    if "--out" in args:
        return args[args.index("--out") + 1]
    root = os.path.join(VOLUMES, preset)
    return os.path.join(root, f"{NAMES[preset]}.wlvol")


def main():
    args = script_args()
    preset = args[0]
    root = os.path.join(VOLUMES, preset)
    out = output_path(preset, args)
    remove_stale(out, root)
    with open(os.path.join(root, "meta.json")) as fh:
        meta = json.load(fh)
    dens, temp, used_noise, k = load_frames(meta, os.path.join(root, "cache"))
    store = meta["store"]
    voxel = meta["size"][0] / store[0]
    if abs(meta["size"][2] / store[1] - voxel) > 1e-4 or abs(meta["size"][1] / store[2] - voxel) > 1e-4:
        raise RuntimeError(f"store {store} does not keep voxels cubic for domain {meta['size']}")
    write_checked(out, root, dens, [flame_to_kelvin(t) for t in temp], meta["fps"], voxel, FLAME_HOT_K,
                  extra=dict(used_noise=used_noise, downsample=k, source="mantaflow"))


if __name__ == "__main__":
    main()
