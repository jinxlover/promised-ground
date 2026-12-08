"""Tracks that run (v0.1.2, vehiclelook; plan B12 2.8). A tracked model's links are drawn on two strips of its own
texture, one per side, and the game slides each strip along by how far that track has run (crowd.vert, the sidecar's
"track_uv"), so the links move round the wheels while the hull stands on its springs.

How it works:
- add_link() makes one link as a box of kind "t" and writes, on each of its corners, where the corner lies along the
  link (tl, -0.5..0.5, from its back edge to its front edge going round the loop), across it (tw, 0..1) and which
  track it is on (ts: 1 the left, 2 the right). A burnt Piece (a wreck) gets plain "s" links: wrecks never run.
- map_uvs() lays every "t" face on its side's strip: u across the track, v = v0 + period * (1.5 + tl), so every link
  shows the middle period of a strip that holds three; the game shifts v back by up to one period.
- paint() draws one link per period on both strips of the four maps (Diffuse, arm, paint, nor_gl): a dark iron plate,
  a raised grouser across its middle, dark gaps at its ends, dirt in the corners. The pattern repeats exactly with v,
  so a shift of a whole period looks the same.
- patch_kit() hooks both into vehicle_kit.make_model for the models built with it (the Plough, the howitzer tank).
- sidecar() is the "track_uv" block for the model's .vehicle.json.

Strips (u0, v0, u1, v1) sit in the kit's free corner above the swatches and below the cut strip.
"""
import math

import numpy as np
from mathutils import Vector

KIT_LEFT = (0.882, 0.722, 0.926, 0.938)
KIT_RIGHT = (0.934, 0.722, 0.978, 0.938)


def period_of(rect):
    """Three periods fit in a strip."""
    return (rect[3] - rect[1]) / 3.0


def add_link(p, centre, t, n, y_axis, step, width, thick, side, zone="iron"):
    """One link at centre: t along the loop (the way the track runs past the top going backwards, the bottom
    forwards), n out from the loop, y_axis across. side: +1 the model's left (Blender +Y), -1 its right."""
    from mathutils import Matrix
    c, t, n, y = Vector(centre), Vector(t).normalized(), Vector(n).normalized(), Vector(y_axis).normalized()
    m = Matrix((t, y, n)).transposed()
    kind = "s" if p.burnt else "t"
    faces = p.box(c, (step * 0.97, width, thick), zone, kind, m)   # one plate; its grouser is in the maps, so it runs with the strip
    if kind != "t":
        return faces
    bm = p.bm
    tl = bm.verts.layers.float.get("tl") or bm.verts.layers.float.new("tl")
    tw = bm.verts.layers.float.get("tw") or bm.verts.layers.float.new("tw")
    ts = bm.verts.layers.float.get("ts") or bm.verts.layers.float.new("ts")
    for f in faces:
        for v in f.verts:
            d = v.co - c
            v[tl] = max(-0.5, min(0.5, d.dot(t) / step))
            v[tw] = max(0.0, min(1.0, d.dot(y) / width + 0.5))
            v[ts] = 1.0 if side > 0 else 2.0
    return faces


def map_uvs(obj, left=KIT_LEFT, right=KIT_RIGHT):
    """Every "t" face onto its side's strip (see the module's note). Returns how many faces were laid."""
    mesh = obj.data
    names = [m.name.split(".", 1)[0] if m else "" for m in mesh.materials]
    if "t" not in names:
        return 0
    tl, tw, ts = (mesh.attributes.get(k) for k in ("tl", "tw", "ts"))
    if tl is None or tw is None or ts is None:
        raise ValueError(f"{obj.name}: track faces without their tl/tw/ts corners")
    uv = mesh.uv_layers.active.data
    laid = 0
    for poly in mesh.polygons:
        if names[poly.material_index] != "t":
            continue
        laid += 1
        for li in poly.loop_indices:
            vi = mesh.loops[li].vertex_index
            rect = left if ts.data[vi].value < 1.5 else right
            p = period_of(rect)
            uv[li].uv = (rect[0] + (rect[2] - rect[0]) * (0.06 + 0.88 * tw.data[vi].value), rect[1] + p * (1.5 + tl.data[vi].value))
    return laid


def _pixels(rect, tex):
    u0, v0, u1, v1 = rect
    xs = np.arange(int(math.floor(u0 * tex)), int(math.ceil(u1 * tex)))
    ys = np.arange(int(math.floor((1 - v1) * tex)), int(math.ceil((1 - v0) * tex)))
    yy, xx = [a.ravel() for a in np.meshgrid(ys, xs, indexing="ij")]
    return yy, xx, (xx + 0.5) / tex, 1 - (yy + 0.5) / tex


def paint(maps, tex, seed=7, left=KIT_LEFT, right=KIT_RIGHT, burnt=False):
    """Draws the link pattern on both strips. maps: {"Diffuse", "arm", "paint", "nor_gl"} -> (tex, tex, 4) uint8
    arrays, top row first (as vehicle_kit writes them)."""
    rng = np.random.default_rng(seed)
    grain = rng.random((tex, tex)).astype(np.float32)
    for rect in (left, right):
        yy, xx, u, v = _pixels(rect, tex)
        p = period_of(rect)
        a = ((v - rect[1]) / p) % 1.0                      # along one link, 0..1 (back edge to front edge)
        w = np.clip((u - rect[0]) / (rect[2] - rect[0]), 0, 1)   # across
        gap = (a < 0.07) | (a > 0.93)
        grouser = np.abs(a - 0.5) < 0.11
        edge = (w < 0.07) | (w > 0.93)
        tooth = (np.abs(w - 0.5) < 0.09) & (np.abs(a - 0.5) < 0.28)
        g = grain[yy, xx]
        base = np.array((48, 46, 43), np.float32) if not burnt else np.array((40, 30, 24), np.float32)
        col = base[None, :] * (0.85 + 0.3 * g[:, None])
        col[grouser] = col[grouser] * 1.35 + 8                # worn bright on the grouser's top
        col[tooth] = col[tooth] * 1.15
        col[edge] = col[edge] * 0.8
        dirt = np.clip(np.minimum(np.abs(a - 0.25), np.abs(a - 0.75)) < 0.1, 0, 1) * (g > 0.45)
        earth = np.array((92, 74, 52), np.float32)
        col = col * (1 - 0.55 * dirt[:, None]) + earth[None, :] * 0.55 * dirt[:, None]
        col[gap] = np.array((10, 10, 11), np.float32)
        n = len(yy)
        maps["Diffuse"][yy, xx] = np.concatenate([np.clip(col, 0, 255).astype(np.uint8), np.zeros((n, 1), np.uint8)], -1)
        rough = np.where(grouser, 0.5, 0.75) + 0.1 * dirt
        metal = np.where(grouser, 0.6, 0.4) * (1 - dirt)
        ao = np.where(gap, 120, np.where(edge, 200, 240))
        maps["arm"][yy, xx] = np.stack([ao, np.clip(rough * 255, 0, 255), np.clip(metal * 255, 0, 255), np.full(n, 255)], -1).astype(np.uint8)
        maps["paint"][yy, xx] = 0
        # The grouser's ridge and the gaps' grooves in the normal map (tangent space: x across u, y along v).
        slope = np.where(np.abs(a - 0.39) < 0.025, -0.6, np.where(np.abs(a - 0.61) < 0.025, 0.6, 0.0))
        slope = slope + np.where(np.abs(a - 0.07) < 0.02, 0.5, np.where(np.abs(a - 0.93) < 0.02, -0.5, 0.0))
        nz = np.sqrt(np.clip(1 - slope * slope, 0, 1))
        maps["nor_gl"][yy, xx] = np.stack([np.full(n, 128), 128 + slope * 127, 128 + nz * 127, np.full(n, 255)], -1).astype(np.uint8)


def patch_kit(vk, left=KIT_LEFT, right=KIT_RIGHT, seed=7):
    """Hooks map_uvs and paint into vehicle_kit's unwrap and paint_maps (used by make_model). Idempotent."""
    if getattr(vk, "_tracks_patched", False):
        return
    vk._tracks_patched = True
    unwrap, paint_maps, write = vk.unwrap, vk.paint_maps, vk.write_rgba

    def unwrap_tracks(obj, tex=vk.TEX):
        unwrap(obj, tex)
        n = map_uvs(obj, left, right)
        obj["track_faces"] = n
        if n:
            print(f"  {obj.name}: {n} track faces on the strips")

    def paint_tracks(obj, model, seed_, lift, tex=vk.TEX, soot=()):
        if not obj.get("track_faces", 0):
            return paint_maps(obj, model, seed_, lift, tex, soot)
        caught = {}
        vk.write_rgba = lambda path, img: caught.__setitem__(path, img)
        try:
            paint_maps(obj, model, seed_, lift, tex, soot)
        finally:
            vk.write_rgba = write
        import os
        maps = {os.path.splitext(os.path.basename(k))[0]: v for k, v in caught.items()}
        paint(maps, tex, seed + seed_, left, right)
        for path, img in caught.items():
            write(path, img)
        print(f"  {model}: track strips painted")

    vk.unwrap, vk.paint_maps = unwrap_tracks, paint_tracks


def sidecar(step, left=KIT_LEFT, right=KIT_RIGHT, note=""):
    """The .vehicle.json "track_uv" block: each side's strip (u0, v0, u1, v1, game UVs with v down as glTF has them),
    the period in v (one link) and the link's length in metres."""
    def flip(r):   # Blender's v up -> glTF's v down
        return [round(r[0], 5), round(1 - r[3], 5), round(r[2], 5), round(1 - r[1], 5)]
    return {"left": flip(left), "right": flip(right), "period_v": round(period_of(left), 6), "link": round(step, 4),
            "_": note or "The links of each track are drawn on its strip of the hull's texture (u0, v0, u1, v1 in the game's UVs, v down). The game slides a track's strip by period_v for every link (link m) the track runs: crowd.vert, CrowdVehicles.cs."}
