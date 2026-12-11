"""v0.3.2 (v032-orbit, G01): what falls from the ship in orbit, and the bombing craft (GAME_BIBLE 8.35), drawn by Effects/FxRounds.cs on the rules' own paths.

    E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/war/build_orbit.py -- build
    E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/war/build_orbit.py -- render [--out DIR]
    ... -- build --only round_orbit_plug     only the models named (comma-separated), the rest left as they are

build   assets/models/<name>.glb (LOD0, LOD1) and each one's own set assets/textures/models/<name>/body/{Diffuse,nor_gl,arm}.png:
          round_orbit_shell   a long iron slug from the ship's gun deck: three shrunk hoops, four short fins, a blunt ground-down nose, one orange plate, the back half blackened,
                              its base hot from the air (it glows)
          round_flight_bomb   a stubby finned iron bomb with two hoops and a nose fuze, let go level from a bombing craft
          round_marker        the marker canister: a squat iron can, an orange band, a ring of vents at the back (the orange smoke trails from them)
          round_drop_crate    the ammunition drop falling base first (its shape is the place's: drop_shapes.py), the base glowing from the air
          round_kit_crate     the weapon drop falling base first
          round_orbit_plug    v0.3.5 (v035-orders, C12; GAME_BIBLE 8.51): the Plug's bore charge, 1.6 m and a quarter metre across: a hardened steel point cut with three spiral
                              flutes, a steel collar behind it, a plain black iron body with two hoops and one orange band at its waist, three short fins on a tail cone
          flight_craft        the bombing craft (working name "Flail"): the ship's blunt eight-sided hull made small (9 m), short swept fins, the engine pod on its back,
                              the belly bay open with its doors down and its insides worn bone, the belly heat-black, an orange block on the tail
render  review stills of all six on a grey ground (default E:/Dirtside-data/v032-prep/orbit-renders).

Frame (game, as the picture draws it): metres, the nose (the end that leads its flight) along +Z, Y up, origin at the middle, true size. A drop leads with its base, so its base is +Z.
Vertex colour (FxRounds' convention, shaders/round.frag): r 0, g 0 (nothing tinted), b cavity, a 1. The Diffuse alpha is the glow: 255 none, lower glows in the look's colour.
The turned rounds use build_rounds.py's lathe and painter; the drops and the craft are built of plain pieces mapped into a painted sheet of the ship's materials (one cell each).
Look (ART.md 3, GAME_BIBLE 8.5, 8.6): the ship's family, black iron, soot, a worn bone inside, one orange plate or block, rivets and hoops; heat-blackened where it met the air.
Never long, narrow and lidded: the drops are squat (the owner rejected drop coffins).
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE); sys.path.insert(0, os.path.dirname(HERE))
import common  # noqa: E402
import build_rounds as br  # noqa: E402
import drop_shapes as ds  # noqa: E402

SIZE = 512

# ------------------------------------------------------------------------------------------------ the turned rounds

br.LOOK.update({"soot": ((24, 24, 26), 0.78, 0.15), "hoop": ((78, 80, 84), 0.45, 0.8), "nose": ((102, 104, 108), 0.48, 0.85), "vent": ((14, 14, 15), 0.85, 0.3),
                "plate_orange": ((206, 96, 24), 0.55, 0.0)})


def hoop(pts, a, r, w=0.05, out=0.012):
    pts += [(r, a, "paint"), (r + out, a + 0.006, "hoop"), (r + out, a + w - 0.006, "hoop"), (r, a + w, "paint")]


def orbit_shell_outline():
    """The orbital shell, 1.6 m: a glowing base plug, the blackened back half with two hoops, the third hoop and the orange plate on the front half, a blunt ground-down nose."""
    R, L = 0.15, 1.6; z0 = -L / 2; pts = [(0.0, z0 + 0.012, "tracer"), (0.07, z0 + 0.012, "tracer"), (0.075, z0, "base"), (0.13, z0, "base"), (R, z0 + 0.035, "soot"), (R, z0 + 0.26, "soot")]
    pts += [(R + 0.012, z0 + 0.266, "hoop"), (R + 0.012, z0 + 0.314, "hoop"), (R, z0 + 0.32, "soot"), (R, z0 + 0.60, "soot"), (R + 0.012, z0 + 0.606, "hoop"), (R + 0.012, z0 + 0.654, "hoop"), (R, z0 + 0.66, "soot"),
            (R, z0 + 0.78, "paint"), (R, z0 + 0.92, "paint"), (R, z0 + 0.95, "band"), (R, z0 + 1.08, "band"), (R, z0 + 1.10, "paint")]
    hoop(pts, z0 + 1.14, R); pts.append((R, z0 + 1.30, "paint"))
    zo, zf, rf = z0 + 1.30, z0 + 1.58, 0.07
    for k in range(1, 7):
        s = k / 6; pts.append((rf + (R - rf) * (1 - s ** 1.6) ** 0.55, zo + (zf - zo) * s, "paint"))
    pts += [(rf - 0.004, zf + 0.008, "nose"), (0.05, z0 + L, "nose"), (0.0, z0 + L, "nose")]
    return pts


def flight_bomb_outline():
    """The flight bomb, 0.95 m: a tail cone where the fins sit, the fat body with two hoops, a rounded front and the nose fuze."""
    R = 0.11; z0 = -0.475; pts = [(0.0, z0, "base"), (0.045, z0, "base"), (0.05, z0 + 0.01, "paint"), (0.07, z0 + 0.12, "paint"), (0.10, z0 + 0.22, "paint"), (R, z0 + 0.28, "paint")]
    hoop(pts, z0 + 0.32, R); pts.append((R, z0 + 0.50, "paint")); hoop(pts, z0 + 0.55, R); pts += [(R, z0 + 0.66, "band"), (R, z0 + 0.70, "band"), (R, z0 + 0.72, "paint")]
    zo, zf, rf = z0 + 0.72, z0 + 0.90, 0.03
    for k in range(1, 6):
        s = k / 5; pts.append((rf + (R - rf) * (1 - s ** 1.8) ** 0.6, zo + (zf - zo) * s, "paint"))
    pts += [(0.028, z0 + 0.905, "fuze"), (0.02, z0 + 0.935, "fuze"), (0.0, z0 + 0.95, "fuze")]
    return pts


def marker_outline():
    """The marker canister, 0.42 m: a flat back with its ring of vents, the squat can, the orange band, a rounded front cap."""
    R = 0.12; z0 = -0.21; pts = [(0.0, z0, "base"), (0.09, z0, "base"), (R, z0 + 0.02, "vent"), (R, z0 + 0.075, "vent"), (R, z0 + 0.09, "paint")]
    hoop(pts, z0 + 0.10, R, 0.03, 0.008); pts += [(R, z0 + 0.15, "paint"), (R, z0 + 0.16, "band"), (R, z0 + 0.26, "band"), (R, z0 + 0.27, "paint"), (R, z0 + 0.33, "paint")]
    for k in range(1, 6):
        s = k / 5; pts.append((R * math.cos(s * math.pi / 2) ** 0.7, z0 + 0.33 + 0.08 * math.sin(s * math.pi / 2), "steel"))
    return pts


def orbit_plug_outline():
    """v0.3.5 (v035-orders, C12): the Plug's bore charge, 1.6 m: a flat base, a tail cone where the three fins sit, the plain black body with two hoops and the orange waist band,
    a steel collar, then the long hardened point (its three spiral flutes are cut by plug_bumps)."""
    R = 0.125; z0 = -0.8; pts = [(0.0, z0, "base"), (0.07, z0, "base"), (0.075, z0 + 0.01, "soot"), (0.10, z0 + 0.10, "soot"), (R, z0 + 0.20, "soot"), (R, z0 + 0.26, "paint")]
    hoop(pts, z0 + 0.30, R); pts += [(R, z0 + 0.62, "paint")]; hoop(pts, z0 + 0.64, R)
    pts += [(R, z0 + 0.74, "paint"), (R, z0 + 0.76, "band"), (R, z0 + 0.92, "band"), (R, z0 + 0.94, "paint"), (R, z0 + 1.08, "paint")]
    pts += [(R + 0.012, z0 + 1.086, "steel"), (R + 0.012, z0 + 1.14, "steel"), (R - 0.004, z0 + 1.15, "nose")]
    zo, zf = z0 + 1.15, z0 + 1.60
    for k in range(1, 19):
        s = k / 18; pts.append(((R - 0.004) * (1 - s) ** 1.1 if k < 18 else 0.0, zo + (zf - zo) * s, "nose"))
    return pts


def plug_bumps():
    """The three spiral flutes cut into the point (a share off the radius), six tenths of a turn over its length; nothing behind the collar."""
    zo, zf = -0.8 + 1.15, -0.8 + 1.60

    def bumps(a, z):
        if z <= zo + 0.01: return 0.0
        s = min(1.0, (z - zo) / (zf - zo)); c = math.cos(3 * (a - 1.2 * math.pi * s)); return -0.24 * (0.5 + 0.5 * c) ** 2 * min(1.0, s * 5)
    return bumps


BUMPS = {"round_orbit_plug": plug_bumps}


TURNED = {
    "round_orbit_shell": (orbit_shell_outline, "plate_orange", dict(n=4, root=0.15, tip=0.27, z_back=-0.79, z_front=-0.48, thick=0.014), (28, 12)),
    "round_flight_bomb": (flight_bomb_outline, "plate_orange", dict(n=4, root=0.05, tip=0.17, z_back=-0.475, z_front=-0.25, thick=0.010), (22, 10)),
    "round_marker": (marker_outline, "plate_orange", None, (22, 10)),
    "round_orbit_plug": (orbit_plug_outline, "plate_orange", dict(n=3, root=0.075, tip=0.23, z_back=-0.78, z_front=-0.58, thick=0.014), (36, 12)),   # v0.3.5 (v035-orders)
}


def build_turned(name, segments):
    outline, band, fin, _ = TURNED[name]; m = br.Mesh(); rows, total = br.lathe(m, outline(), segments, bumps=BUMPS[name]() if name in BUMPS else None)
    if fin: br.fins(m, **fin)
    return m, rows, total


def paint_turned(name, rows, band):
    """build_rounds' painter (pressed iron, chips, lot marks, the fins' strip), then the vents' holes: eight dark slots round the can."""
    alb, rough, metal, height, glow, ao = br.paint("bomb", rows, band); tags, _ = br.tag_rows(rows, SIZE)
    vent = np.where(tags == "vent")[0]
    if len(vent):
        u = np.linspace(0, 1, SIZE, endpoint=False); slot = (np.cos(2 * math.pi * 8 * u) > 0.55)
        for y in vent: height[y, slot] = -1.0; ao[y, slot] = 0.35; alb[y, slot] = (8, 8, 8)
    soot = np.where(tags == "soot")[0]
    if len(soot):   # the heat's streaks along the blackened half
        n = br.noise((SIZE, SIZE), 30, 21); alb[soot] = np.clip(alb[soot] * (0.8 + 0.35 * n[soot][..., None]), 0, 255)
    return alb, rough, metal, height, glow, ao


def write_turned(name, rows, band):
    alb, rough, metal, height, glow, ao = paint_turned(name, rows, band); folder = common.own_set_dir(name, "body")
    br.write_png(os.path.join(folder, "Diffuse.png"), np.dstack([alb, 255 * (1 - glow)]))
    br.write_png(os.path.join(folder, "nor_gl.png"), np.dstack([br.normal_map(height, 2.5), np.full(height.shape, 255.0)]))
    br.write_png(os.path.join(folder, "arm.png"), np.dstack([ao * 255, rough * 255, metal * 255, np.full(height.shape, 255.0)]))


# ------------------------------------------------------------------------------------------------ pieces, uniquely unwrapped and painted face by face

# layer: albedo, roughness, metal, glow (0 none .. 1), noise strength, how it is marked (in metres on the face, so rivets keep their spacing)
LAYERS = {
    "iron": ((40, 40, 43), 0.62, 0.35, 0.0, 0.18, "rivets"), "plate": ((52, 50, 48), 0.55, 0.45, 0.0, 0.16, "seams"), "orange": ((210, 96, 22), 0.55, 0.0, 0.0, 0.12, "chips"),
    "bone": ((196, 184, 160), 0.7, 0.0, 0.0, 0.12, "wear"), "brass": ((170, 128, 60), 0.4, 0.9, 0.0, 0.1, "rings"), "steel": ((120, 122, 126), 0.38, 0.85, 0.0, 0.1, "grain"),
    "sheet": ((112, 110, 100), 0.5, 0.6, 0.0, 0.12, "seams"), "hot": ((30, 26, 24), 0.8, 0.2, 0.55, 0.3, "streaks"), "soot": ((20, 20, 21), 0.85, 0.15, 0.0, 0.2, "streaks"),
    "rust": ((92, 60, 40), 0.75, 0.2, 0.0, 0.25, "chips"), "glass": ((24, 30, 34), 0.15, 0.3, 0.0, 0.05, "none"), "timber": ((96, 70, 46), 0.8, 0.0, 0.0, 0.2, "grain"),
}
PAD = 3   # pixels round each face's island


class Pieces:
    """Faces in the game frame (through `frame`: a 4x4 from the pieces' own space), kept until they are laid out on the map: every face its own island (an own set needs a
    unique unwrap), painted with its layer's look in metres."""

    def __init__(self, frame=Matrix.Identity(4)):
        self.faces = []; self.frame = frame

    def face(self, pts, layer, cavity=1.0):
        pts = [self.frame @ Vector(p) for p in pts]; n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
        if n.length < 1e-9: return
        self.faces.append((pts, layer if layer in LAYERS else "iron", cavity))

    def out(self, pts, layer, way, cavity=1.0):
        """A face turned to look along `way` (in the pieces' space)."""
        p = [Vector(q) for q in pts]; n = (p[1] - p[0]).cross(p[2] - p[0]); self.face(p if n.dot(Vector(way)) >= 0 else p[::-1], layer, cavity)

    def box(self, c, size, layer, yaw=0.0, m=None, cavity=1.0, sides="xXyYzZ"):
        c = Vector(c); h = Vector(size) / 2; t = (m or Matrix.Identity(4)) @ Matrix.Translation(c) @ Matrix.Rotation(math.radians(yaw), 4, "Y")
        for ax, name in enumerate("xyz"):
            for s, key in ((-1, name), (1, name.upper())):
                if key not in sides: continue
                u, w = (ax + 1) % 3, (ax + 2) % 3; q = []
                for a, e in ((-1, -1), (1, -1), (1, 1), (-1, 1)): v = [0, 0, 0]; v[ax] = s * h[ax]; v[u] = a * h[u]; v[w] = e * h[w]; q.append(t @ Vector(v))
                o = [0, 0, 0]; o[ax] = s; self.out(q, layer, t.to_3x3() @ Vector(o), cavity)

    def cyl(self, a, b, r, layer, n=10, r2=None, caps=True):
        a, b = Vector(a), Vector(b); d = b - a; z = d.normalized(); x = Vector((1, 0, 0)) if abs(z.x) < 0.9 else Vector((0, 1, 0)); x = (x - z * x.dot(z)).normalized(); y = z.cross(x); r2 = r if r2 is None else r2
        ring = lambda o, rr: [o + (x * math.cos(2 * math.pi * k / n) + y * math.sin(2 * math.pi * k / n)) * rr for k in range(n)]
        p, q = ring(a, r), ring(b, r2)
        for k in range(n): self.out([p[k], p[(k + 1) % n], q[(k + 1) % n], q[k]], layer, (p[k] + p[(k + 1) % n]) / 2 - a)
        if caps: self.out(p, layer, -z); self.out(q, layer, z)

    def prism(self, poly, y0, y1, layer, top_layer=None, bottom_layer=None):
        n = len(poly); mid = Vector((sum(x for x, _ in poly) / n, 0, sum(z for _, z in poly) / n))
        for i in range(n):
            (ax, az), (bx, bz) = poly[i], poly[(i + 1) % n]; self.out([(ax, y0, az), (bx, y0, bz), (bx, y1, bz), (ax, y1, az)], layer, Vector(((ax + bx) / 2, 0, (az + bz) / 2)) - mid)
        self.out([(x, y1, z) for x, z in poly], top_layer or layer, (0, 1, 0)); self.out([(x, y0, z) for x, z in poly], bottom_layer or layer, (0, -1, 0))

    def shape(self, pieces, far=False):
        for p in pieces:
            if p[0] == "box":
                _, c, s, layer, yaw = p
                if far and min(s) < .06 and max(s) < .6: continue
                self.box(c, s, layer, yaw)
            else:
                _, a, b, r, layer = p
                if far and r < .03: continue
                self.cyl(a, b, r, layer, 6 if far else 10)


def flat(pts):
    """A face's own flat frame: its points in metres along two axes in its plane, and their least corner."""
    n = (pts[1] - pts[0]).cross(pts[2] - pts[0]).normalized(); a = Vector((1, 0, 0)) if abs(n.x) < 0.9 else Vector((0, 1, 0)); u = n.cross(a).normalized(); w = n.cross(u)
    us = [p.dot(u) for p in pts]; ws = [p.dot(w) for p in pts]; return us, ws, min(us), min(ws), max(us) - min(us), max(ws) - min(ws)


def layout(faces, size):
    """Shelves, tallest first, at the largest scale (map units per metre) that fits them all: each face's island (u0, v0, scale)."""
    dims = [flat(f[0])[4:] for f in faces]; order = sorted(range(len(faces)), key=lambda i: -dims[i][1]); pad = PAD / size
    def pack(s):
        x = y = row = 0.0; at = [None] * len(faces)
        for i in order:
            w, h = dims[i][0] * s + 2 * pad, dims[i][1] * s + 2 * pad
            if x + w > 1: x = 0; y += row; row = 0
            if y + h > 1 or w > 1: return None
            at[i] = (x + pad, y + pad); x += w; row = max(row, h)
        return at
    lo, hi = 0.0, 4.0
    while pack(hi) is not None: hi *= 2
    for _ in range(30):
        mid = (lo + hi) / 2
        if pack(mid) is None: hi = mid
        else: lo = mid
    return pack(lo), lo


def to_mesh(faces, islands, s, lod0=None):
    """The faces into a mesh. LOD0: each on its own island. LOD1 (lod0 given as its faces, islands, scale): each on the island of LOD0's largest face of its layer, stretched."""
    m = br.Mesh(); big = {}
    if lod0 is not None:
        f0, i0, s0 = lod0
        for (pts, layer, _), at in zip(f0, i0):
            d = flat(pts); area = d[4] * d[5]
            if area > big.get(layer, (0,))[0]: big[layer] = (area, at, d[4] * s0, d[5] * s0)
    for k, (pts, layer, cavity) in enumerate(faces):
        us, ws, u0, w0, du, dw = flat(pts)
        if lod0 is None: (x, y), uvs = islands[k], [(islands[k][0] + (a - u0) * s, islands[k][1] + (b - w0) * s) for a, b in zip(us, ws)]
        else:
            _, (x, y), W, H = big.get(layer) or next(iter(big.values())); uvs = [(x + W * (a - u0) / max(1e-6, du), y + H * (b - w0) / max(1e-6, dw)) for a, b in zip(us, ws)]
        vs = [m.vert(tuple(p), (0.0, 0.0, cavity, 1.0)) for p in pts]
        if len(vs) <= 4: m.face(vs, uvs)
        else:
            for i in range(1, len(vs) - 1): m.face([vs[0], vs[i], vs[i + 1]], [uvs[0], uvs[i], uvs[i + 1]])   # a fan: the exporter's tangents want triangles and quads
    return m


def paint_faces(name, faces, islands, s, size):
    """Each face's island painted with its layer's look, laid out in metres on the face (rivets, seams, chips, heat streaks keep their size whatever the island)."""
    H = W = size; alb = np.zeros((H, W, 3)); rough = np.ones((H, W)) * 0.7; metal = np.zeros((H, W)); height = np.zeros((H, W)); glow = np.zeros((H, W)); ao = np.ones((H, W))
    n1 = br.noise((H, W), 8, 31); n2 = br.noise((H, W), 32, 32); n3 = br.noise((H, W), 4, 33); pad = PAD / size
    for (pts, layer, cavity), (x0, y0) in zip(faces, islands):
        us, ws, u0, w0, du, dw = flat(pts); px0, px1 = int((x0 - pad) * W), int(math.ceil((x0 + du * s + pad) * W)); vy0, vy1 = y0 - pad, y0 + dw * s + pad
        py0, py1 = int((1 - vy1) * H), int(math.ceil((1 - vy0) * H)); px0, py0 = max(0, px0), max(0, py0); px1, py1 = min(W, px1), min(H, py1)
        if px1 <= px0 or py1 <= py0: continue
        sl = (slice(py0, py1), slice(px0, px1)); xs = (np.arange(px0, px1) + 0.5) / W; ys = 1 - (np.arange(py0, py1) + 0.5) / H
        lu = ((xs - x0) / max(1e-6, s))[None, :] + 0 * ys[:, None]; lw = ((ys - y0) / max(1e-6, s))[:, None] + 0 * xs[None, :]; a, b = n1[sl], n2[sl]
        col, r, mt, gl, ns, mark = LAYERS[layer]; base = np.array(col, float) * (1 + ns * a)[..., None]; h = 0.1 * b; rr = r + 0.08 * b; g = np.zeros(a.shape)
        if mark == "rivets":
            riv = ((lu % .4) - .2) ** 2 + ((lw % .4) - .2) ** 2 < .022 ** 2; h = h + 0.7 * riv; base = np.where(riv[..., None], base * 1.5, base)
        elif mark == "seams":
            seam = (np.abs(lu % 1.2 - .6) > .585) | (np.abs(lw % .8 - .4) > .385); h = h - 0.6 * seam; base = np.where(seam[..., None], base * 0.5, base)
            riv = (np.abs(lu % 1.2 - .6) > .55) & (np.abs(lw % .2 - .1) < .02); h = h + 0.5 * riv
        elif mark == "chips":
            chip = (b * 0.6 + a * 0.4) > 0.45; base = np.where(chip[..., None], np.array((70, 68, 66.0)), base); h = h - 0.3 * chip
        elif mark == "wear":
            base = base * (1 - 0.35 * np.clip(0.5 - a, 0, 1)[..., None])
        elif mark == "rings":
            h = h + 0.3 * np.sin(lw * 2 * math.pi / .03)
        elif mark == "grain":
            h = h + 0.15 * np.sin(lu * 2 * math.pi / .01 + a * 4)
        elif mark == "streaks":
            st = np.clip(n3[sl] * 0.6 + 0.25 * np.sin(lu * 9 + a * 3), -1, 1); base = base * (0.8 + 0.35 * st[..., None]); g = gl * np.clip(0.55 + 0.6 * a, 0, 1)
        alb[sl] = base; rough[sl] = rr; metal[sl] = mt; height[sl] = h; glow[sl] = g; ao[sl] = cavity
    folder = common.own_set_dir(name, "body")
    br.write_png(os.path.join(folder, "Diffuse.png"), np.dstack([np.clip(alb, 0, 255), 255 * (1 - np.clip(glow, 0, 1))]))
    br.write_png(os.path.join(folder, "nor_gl.png"), np.dstack([br.normal_map(height, 2.0), np.full(height.shape, 255.0)]))
    br.write_png(os.path.join(folder, "arm.png"), np.dstack([ao * 255, np.clip(rough, 0.04, 1) * 255, np.clip(metal, 0, 1) * 255, np.full(height.shape, 255.0)]))


# ------------------------------------------------------------------------------------------------ the drops falling (base first: the place's foot is the model's +Z)

def falling(h):
    """Place space (x, y up, z front) to the falling model (base along +Z, centred): (x, z, -(y - h / 2))."""
    return Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, h / 2), (0, 0, 0, 1)))


def drop_crate_model(far):
    p = Pieces(falling(ds.DROP_H)); p.prism(ds.octagon(ds.DROP_HW, ds.DROP_HD, ds.CHAMFER), 0.03, ds.BASE_H, "hot", "iron", "hot"); p.shape(ds.drop_crate_falling()[1:], far)
    return p


def kit_crate_model(far):
    R = ds.KIT_R; p = Pieces(falling(ds.KIT_H)); p.prism(ds.octagon(R, R, R * (1 - math.tan(math.radians(22.5)))), 0.03, ds.BASE_H, "hot", "iron", "hot"); p.shape(ds.kit_crate_falling()[2:], far)
    return p


# ------------------------------------------------------------------------------------------------ the bombing craft

def hull_ring(z, w, h, y):
    """One eight-sided section of the hull at z: half-width w, half-height h, its middle at height y."""
    return [Vector(q) for q in ((w, y + h * 0.42, z), (w * 0.5, y + h, z), (-w * 0.5, y + h, z), (-w, y + h * 0.42, z), (-w, y - h * 0.42, z), (-w * 0.5, y - h, z), (w * 0.5, y - h, z), (w, y - h * 0.42, z))]


HULL = [(-4.5, 0.95, 0.70, 0.0), (-4.1, 1.15, 0.85, 0.0), (-3.0, 1.35, 0.95, 0.0), (-1.5, 1.42, 0.98, 0.0), (0.0, 1.40, 0.95, 0.0), (1.5, 1.25, 0.86, -0.02), (2.8, 1.0, 0.72, -0.05),
        (3.7, 0.74, 0.55, -0.08), (4.2, 0.48, 0.38, -0.1), (4.5, 0.22, 0.2, -0.12)]


def craft_model(far):
    p = Pieces(); rows = HULL[::3] + [HULL[-1]] if far else HULL; rings = [hull_ring(*r) for r in rows]
    for a, b in zip(rings, rings[1:]):
        for k in range(8):
            q = [a[k], a[(k + 1) % 8], b[(k + 1) % 8], b[k]]; under = (a[k].y + a[(k + 1) % 8].y) / 2 < -0.1
            mid = (a[k] + a[(k + 1) % 8]) / 2; way = mid - Vector((0, 0, mid.z)); p.out(q, "hot" if under else "iron", way)
    p.out(rings[0], "soot", (0, 0, -1)); p.out(rings[-1], "soot", (0, 0, 1))                                                   # the engine plate at the back, the nose cap
    for s in (-1, 1):                                                                                                      # short swept fins, a little down
        root = [(s * 1.3, -0.2, -0.6), (s * 1.3, -0.2, -3.2), (s * 3.0, -0.45, -3.9), (s * 3.0, -0.45, -2.9)]
        top = [(x, y + 0.12, z) for x, y, z in root]; bot = [(x, y - 0.0, z) for x, y, z in root]
        p.out(top, "plate", (0, 1, 0)); p.out(bot, "hot", (0, -1, 0))
        for i in range(4): j = (i + 1) % 4; p.out([bot[i], bot[j], top[j], top[i]], "iron", Vector(root[i]) + Vector(root[j]) - Vector((0, 0, -4.2)))
    p.cyl((0, 1.45, -4.3), (0, 1.45, -0.9), 0.46, "plate", 6 if far else 12)                                              # the engine pod on its back
    p.cyl((0, 1.45, -4.5), (0, 1.45, -4.3), 0.36, "soot", 6 if far else 12, r2=0.46)                                     # its blackened nozzle
    for z in (-3.6, -1.6): p.box((0, 1.05, z), (0.22, 0.5, 0.5), "iron")                                                 # pylons
    p.box((0, 2.15, -4.0), (0.12, 1.0, 0.9), "plate"); p.box((0, 2.5, -4.15), (0.16, 0.22, 0.34), "orange")              # the tail fin and its orange block
    p.box((0, -0.93, -0.6), (1.1, 0.06, 2.6), "bone", cavity=0.55, sides="y")                                           # the open bay, worn bone inside
    if not far:
        p.box((0, -0.88, -0.6), (0.12, 0.08, 2.4), "steel", cavity=0.6)                                                  # the bomb rail
        for s in (-1, 1): p.box((0, 0, 0), (0.06, 0.9, 2.6), "plate", m=Matrix.Translation((s * 0.62, -1.3, -0.6)) @ Matrix.Rotation(math.radians(s * 18), 4, "Z"))   # the doors, hanging open
        for z in (-3.0, -1.0, 1.0): p.box((0, 0.98, z), (1.9, 0.04, 0.05), "steel")                                    # hoops over its back
        p.box((0, 0, 0), (0.7, 0.14, 0.5), "glass", m=Matrix.Translation((0, 0.5, 3.45)) @ Matrix.Rotation(math.radians(-14), 4, "X"))                     # the pilot's slit, small and armoured
    return p


BUILT = {"round_drop_crate": drop_crate_model, "round_kit_crate": kit_crate_model, "flight_craft": craft_model}


# ------------------------------------------------------------------------------------------------ build and render

def build(only=None):
    for name, (outline, band, fin, (hi, lo)) in TURNED.items():
        if only and name not in only: continue
        common.reset_scene(); m0, rows, total = build_turned(name, hi); obj0 = br.finish(m0, "LOD0"); m1, _, _ = build_turned(name, lo); obj1 = br.finish(m1, "LOD1")
        write_turned(name, rows, band); common.export_glb([obj0, obj1], os.path.join(common.MODELS, name + ".glb"), max_tris=3000, lod1_max=1000)
        print(f"[orbit] {name}: LOD0 {common.triangle_count(obj0)} tris, LOD1 {common.triangle_count(obj1)}, outline {total:.3f} m")
    for name, make in BUILT.items():
        if only and name not in only: continue
        common.reset_scene(); size = 1024; near, far = make(False), make(True); islands, s = layout(near.faces, size)
        obj0 = br.finish(to_mesh(near.faces, islands, s), "LOD0", sharp_deg=30); obj1 = br.finish(to_mesh(far.faces, None, s, (near.faces, islands, s)), "LOD1", sharp_deg=30)
        paint_faces(name, near.faces, islands, s, size); common.export_glb([obj0, obj1], os.path.join(common.MODELS, name + ".glb"), max_tris=3000, lod1_max=1000)
        print(f"[orbit] {name}: LOD0 {common.triangle_count(obj0)} tris, LOD1 {common.triangle_count(obj1)}")


def render(out):
    common.reset_scene(); os.makedirs(out, exist_ok=True); sc = bpy.context.scene
    sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 32; sc.cycles.use_denoising = False; sc.render.resolution_x = 1400; sc.render.resolution_y = 800
    sc.render.threads_mode = "FIXED"; sc.render.threads = 8
    world = bpy.data.worlds.new("w"); world.use_nodes = True; world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.42, 0.44, 0.48, 1); world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.6; sc.world = world
    sun = bpy.data.lights.new("sun", "SUN"); sun.energy = 3.5; so = bpy.data.objects.new("sun", sun); so.rotation_euler = (math.radians(50), 0, math.radians(30)); sc.collection.objects.link(so)
    bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, 0)); ground = bpy.context.active_object; gm = bpy.data.materials.new("g"); gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.25, 0.24, 0.22, 1); ground.data.materials.append(gm)
    spots = {"round_orbit_plug": (-1.2, 3.0, 0.4), "round_orbit_shell": (-1.2, 2.2, 0.4), "round_flight_bomb": (-1.2, 1.4, 0.3), "round_marker": (-1.2, 0.8, 0.3), "round_drop_crate": (0.6, 1.6, 0.8), "round_kit_crate": (2.4, 1.6, 1.0), "flight_craft": (0.0, -4.0, 2.0)}
    for model, (x, y, z) in spots.items():
        before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(common.MODELS, model + ".glb"))
        for o in set(bpy.data.objects) - before:
            if o.type != "MESH": continue
            if o.name.startswith("LOD1"): bpy.data.objects.remove(o); continue
            o.data.materials.clear(); o.data.materials.append(br.material_for(model))
            o.matrix_world = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(90), 4, "Z") @ o.matrix_world
    cam = bpy.data.cameras.new("c"); co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co
    target = bpy.data.objects.new("t", None); sc.collection.objects.link(target); tt = co.constraints.new("TRACK_TO"); tt.target = target; tt.track_axis = "TRACK_NEGATIVE_Z"; tt.up_axis = "UP_Y"
    for name, at, look, lens in (("orbit_all", (9.0, -9.0, 7.0), (0.5, -0.5, 1.0), 40), ("orbit_small", (2.2, -1.2, 2.2), (0.3, 1.5, 0.6), 45), ("orbit_craft", (-7.0, -11.0, 3.0), (0.0, -4.0, 2.0), 45)):
        co.location = at; target.location = look; cam.lens = lens; sc.render.filepath = os.path.join(out, name + ".png"); bpy.ops.render.render(write_still=True)
    print("[orbit] renders in", out)


def main():
    args = common.script_args(); out = args[args.index("--out") + 1] if "--out" in args else r"E:\Dirtside-data\v032-prep\orbit-renders"
    only = set(args[args.index("--only") + 1].split(",")) if "--only" in args else None
    if "build" in args: build(only)
    if "render" in args: render(out)


if __name__ == "__main__":
    main()
