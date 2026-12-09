"""v0.1.6 (shells, plan item 11): the artillery rounds seen in the air (GAME_BIBLE 8.26), drawn by Effects/FxRounds.cs on the rules' own arc.

    E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/war/build_rounds.py -- build
    E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/war/build_rounds.py -- render [--out DIR]

build   assets/models/round_<kind>.glb (LOD0, LOD1) and each one's own set assets/textures/models/round_<kind>/body/{Diffuse,nor_gl,arm}.png:
          round_shell, round_shell_smoke   the Drum's 155 mm shell (orange band: a burst; pale grey band: smoke), a tracer pellet in the base
          round_bomb, round_bomb_smoke     the Pestle's 81 mm bomb, its tail tube, eight fins and charge rings, the same bands and tracer
          round_pod                        the Glue bug's grown pod: an amber gall, veined, a hard dimpled nose, a crown of dry resin threads at the back
render  review stills of all five on a grey ground (default E:/Dirtside-data/v016-prep/shells).

Frame (game, as the picture draws it): metres, the nose along +Z, Y up, origin at the round's middle of mass, true size.
Vertex colour (FxRounds' own convention, shaders/round.frag): r 0, g the skin a pod's contents tint (1) or not (0), b cavity, a 1.
The Diffuse alpha is the glow: 255 none, lower glows (the tracer's face, the pod's veins and skin); round.frag lights it in the look's colour.
UV: the turned body is unwrapped round (u) and along (v) its outline, in the top 80 % of the map; fins and threads lie in the bottom strip.
"""
import math
import os
import struct
import sys
import zlib

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import common  # noqa: E402

SIZE = 512
BODY_V = 0.80          # the turned body's share of the map (top), the rest is the strip for fins and threads
TO_BLENDER = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))   # game (x, y, z) -> Blender (x, -z, y); the exporter turns it back


# ------------------------------------------------------------------------------------------------ outlines (radius, z) from the tail's middle to the nose tip, each point's tag

def shell_outline():
    """The 155 mm Drum shell, 0.70 m: the tracer's face in a shallow pocket, the flat base, a short boat tail, the copper driving band, the body, the shoulder band,
    a blunt ogive and the steel nose fuze."""
    R, L = 0.0775, 0.70; z0 = -L / 2
    pts = [(0.0, z0 + 0.006, "tracer"), (0.013, z0 + 0.006, "tracer"), (0.0135, z0 + 0.0, "base"), (0.060, z0, "base"), (0.0715, z0 + 0.006, "paint"),
           (0.0762, z0 + 0.055, "paint"), (0.0762, z0 + 0.080, "copper"), (0.0792, z0 + 0.084, "copper"), (0.0792, z0 + 0.112, "copper"), (0.0762, z0 + 0.116, "paint"),
           (R, z0 + 0.13, "paint"), (R, z0 + 0.21, "groove"), (R - 0.0015, z0 + 0.215, "groove"), (R, z0 + 0.22, "paint"), (R, z0 + 0.30, "paint"), (R, z0 + 0.38, "band"), (R, z0 + 0.42, "paint")]
    zo, zf, rf = z0 + 0.42, z0 + 0.615, 0.024                       # the ogive from the shoulder to the fuze's seat
    for k in range(1, 9):
        s = k / 8; pts.append((rf + (R - rf) * (1 - s ** 1.7) ** 0.62, zo + (zf - zo) * s, "paint"))
    pts += [(rf - 0.001, zf + 0.002, "fuze"), (rf - 0.003, zf + 0.008, "fuze"), (rf - 0.002, zf + 0.012, "fuze"), (0.019, z0 + 0.665, "fuze"), (0.013, z0 + 0.688, "fuze"),
            (0.006, z0 + 0.697, "fuze"), (0.0, z0 + 0.70, "fuze")]
    return pts


def bomb_outline():
    """The 81 mm Pestle bomb, 0.48 m: the tracer at the tail tube's end, the tube with four charge rings, the teardrop body with its sealing ring, the shoulder band,
    the fuze."""
    R = 0.0405; z0 = -0.24; tr = 0.0095
    pts = [(0.0, z0 + 0.003, "tracer"), (0.006, z0 + 0.003, "tracer"), (0.0065, z0, "steel"), (tr, z0, "steel"), (tr, z0 + 0.075, "steel")]
    for k in range(4):                                               # the charge rings: horseshoes of propellant slid on the tube
        a = z0 + 0.085 + k * 0.022
        pts += [(tr, a, "steel"), (0.020, a + 0.002, "charge"), (0.021, a + 0.010, "charge"), (0.020, a + 0.018, "charge"), (tr, a + 0.020, "steel")]
    pts += [(tr, z0 + 0.19, "steel"), (0.016, z0 + 0.205, "paint"), (0.028, z0 + 0.225, "paint"), (0.036, z0 + 0.25, "paint"), (R, z0 + 0.285, "paint"),
            (R, z0 + 0.300, "groove"), (R - 0.0012, z0 + 0.303, "groove"), (R, z0 + 0.306, "paint"), (R, z0 + 0.325, "band"), (R, z0 + 0.345, "paint")]
    zo, zf, rf = z0 + 0.345, z0 + 0.43, 0.0165
    for k in range(1, 7):
        s = k / 6; pts.append((rf + (R - rf) * (1 - s ** 1.8) ** 0.6, zo + (zf - zo) * s, "paint"))
    pts += [(rf - 0.001, zf + 0.003, "fuze"), (0.014, z0 + 0.462, "fuze"), (0.008, z0 + 0.476, "fuze"), (0.0, z0 + 0.48, "fuze")]
    return pts


def pod_outline():
    """The Glue bug's pod, 0.34 m: a short stalk where it broke from the gland, the swelling gall, the hard dark nose cap with its dimple."""
    z0 = -0.17
    pts = [(0.0, z0, "stalk"), (0.010, z0 + 0.002, "stalk"), (0.013, z0 + 0.012, "stalk"), (0.024, z0 + 0.030, "skin")]
    for k in range(1, 11):                                           # the gall: fattest a little behind its middle, as a seed
        s = k / 11; z = z0 + 0.030 + (0.285 - 0.030) * s; pts.append((0.024 + 0.054 * math.sin(math.pi * s ** 0.8) ** 0.9, z, "skin"))
    pts += [(0.040, z0 + 0.292, "nose"), (0.036, z0 + 0.310, "nose"), (0.027, z0 + 0.326, "nose"), (0.016, z0 + 0.335, "nose"), (0.010, z0 + 0.334, "dimple"), (0.0, z0 + 0.330, "dimple")]
    return pts


# ------------------------------------------------------------------------------------------------ geometry

class Mesh:
    """Triangles with per-corner UV and per-vertex colour, built straight into bmesh."""

    def __init__(self):
        self.bm = bmesh.new(); self.uv = self.bm.loops.layers.uv.new("UVMap"); self.col = self.bm.verts.layers.float_color.new("Col")

    def vert(self, p, col):
        v = self.bm.verts.new(Vector(p)); v[self.col] = col; return v

    def face(self, vs, uvs):
        try:
            f = self.bm.faces.new(vs)
        except ValueError:
            return None
        for loop, uv in zip(f.loops, uvs):
            loop[self.uv].uv = uv
        return f


def lathe(m, pts, segments, bumps=None, skin=0.0):
    """Turns an outline round the Z axis. u goes round, v along the outline (its length), into the top BODY_V of the map. bumps(angle, z): a share added to the radius
    (the pod's veins and its lopsided swelling). Returns each ring's v (for the painter)."""
    lens = [0.0]
    for a, b in zip(pts, pts[1:]):
        lens.append(lens[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    total = lens[-1]; vs = [1 - BODY_V * (l / total) for l in lens]   # texture rows from the top: the tail at the top
    rings = []
    for (r, z, tag), v in zip(pts, vs):
        ring = []
        for k in range(segments + 1):
            a = 2 * math.pi * (k % segments) / segments; rr = r * (1 + (bumps(a, z) if bumps and r > 0 else 0))
            ring.append(m.vert((rr * math.cos(a), rr * math.sin(a), z), (0.0, skin if tag == "skin" else 0.0, 1.0, 1.0)) if k < segments else ring[0])
        rings.append(ring)
    for i in range(len(rings) - 1):
        a, b = rings[i], rings[i + 1]
        for k in range(segments):
            u0, u1 = k / segments, (k + 1) / segments
            quad = [a[k], a[k + 1], b[k + 1], b[k]]; uvs = [(u0, vs[i]), (u1, vs[i]), (u1, vs[i + 1]), (u0, vs[i + 1])]
            if a[k] is a[k + 1] or pts[i][0] == 0:            # a fan at the tail's middle
                m.face([a[k], b[k + 1], b[k]], [uvs[0], uvs[2], uvs[3]])
            elif pts[i + 1][0] == 0:                          # a fan at the nose
                m.face([a[k], a[k + 1], b[k]], [uvs[0], uvs[1], uvs[3]])
            else:
                m.face(quad, uvs)
    return [(v, tag) for (r, z, tag), v in zip(pts, vs)], total


def slab(m, corners, uv_rect, col):
    """A thin box from its eight corners (four of the root face, then four of the tip face, in order), mapped into uv_rect (u0, v0, u1, v1)."""
    u0, v0, u1, v1 = uv_rect; vs = [m.vert(c, col) for c in corners]
    # The two broad sides take most of the rect, the four narrow faces a thin column each, so no two faces share texels.
    faces = [(0, 4, 5, 1), (2, 6, 7, 3), (0, 1, 2, 3), (7, 6, 5, 4), (1, 5, 6, 2), (3, 7, 4, 0)]; widths = [0.4, 0.4, 0.05, 0.05, 0.05, 0.05]; a = u0
    for f, w in zip(faces, widths):
        b = a + (u1 - u0) * w; m.face([vs[i] for i in f], [(a, v0), (b, v0), (b, v1), (a, v1)]); a = b


def fins(m, n=8, root=0.0098, tip=0.040, z_back=-0.24, z_front=-0.19, thick=0.0018):
    """The bomb's fins: flat plates on the tail tube, swept a little back at the tip, canted 3 degrees so it turns slowly."""
    for k in range(n):
        a = 2 * math.pi * k / n; c, s = math.cos(a), math.sin(a); side = Vector((-s, c, 0)); out = Vector((c, s, 0)); cant = math.radians(3)
        def p(r, z, w):
            twist = side * (w * thick / 2 + (z - z_back) * math.tan(cant) * (r / tip)); return tuple(out * r + twist + Vector((0, 0, z)))
        corners = [p(root, z_back, -1), p(root, z_front, -1), p(root, z_front, 1), p(root, z_back, 1),
                   p(tip, z_back - 0.004, -1), p(tip, z_front - 0.022, -1), p(tip, z_front - 0.022, 1), p(tip, z_back - 0.004, 1)]
        corners = [corners[0], corners[1], corners[2], corners[3], corners[4], corners[5], corners[6], corners[7]]
        slab(m, corners, (0.02 + 0.12 * k, 0.03, 0.12 + 0.12 * k, 0.17), (0.0, 0.0, 0.85, 1.0))


def threads(m, n=12, z_root=-0.163, length=0.13, seed=7):
    """The pod's crown: dry resin threads, the clog-strings of the Glue bug's nozzles, fanned back and out from the stalk, thin, tapering and a little bent."""
    rng = np.random.default_rng(seed)
    for k in range(n):
        a = 2 * math.pi * (k + rng.uniform(-0.25, 0.25)) / n; out = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-math.sin(a), math.cos(a), 0))
        spread = math.radians(rng.uniform(24, 36)); L = length * rng.uniform(0.8, 1.1); r0 = 0.011
        way = (Vector((0, 0, -1)) * math.cos(spread) + out * math.sin(spread)).normalized(); bend = out * L * 0.08
        segs = 3; prev = None
        for j in range(segs + 1):
            t = j / segs; c = out * r0 + Vector((0, 0, z_root)) + way * L * t + bend * t * t; w = 0.0030 * (1 - 0.75 * t); h = 0.0012 * (1 - 0.6 * t)
            ring = [c + side * w + way.cross(side) * h, c - side * w + way.cross(side) * h, c - side * w - way.cross(side) * h, c + side * w - way.cross(side) * h]
            if prev is not None:
                slab(m, [tuple(q) for q in prev] + [tuple(q) for q in ring], (0.02 + 0.08 * k, 0.03 + 0.045 * (j - 1), 0.08 + 0.08 * k, 0.03 + 0.045 * j), (0.0, 0.0, 0.8, 1.0))
            prev = ring


def finish(m, name, sharp_deg=35):
    """The bmesh into an object: faces smooth, edges sharper than sharp_deg kept hard, own material, in the Blender frame."""
    bm = m.bm; bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for e in bm.edges:
        e.smooth = not (len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(sharp_deg))
    mesh = bpy.data.meshes.new(name); bm.to_mesh(mesh); bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    mesh.materials.append(common.own_material("body"))
    obj = bpy.data.objects.new(name, mesh); bpy.context.scene.collection.objects.link(obj); obj.matrix_world = TO_BLENDER
    col = mesh.color_attributes.get("Col")
    if col is not None:                                                                  # the exporter writes the render colour, not the active one
        mesh.color_attributes.active_color = col
        mesh.color_attributes.render_color_index = list(mesh.color_attributes).index(col)
    return obj


def pod_bumps(seed=3):
    rng = np.random.default_rng(seed); phase = rng.uniform(0, 2 * math.pi, 3)
    def f(a, z):
        veins = 0.045 * max(0.0, math.cos(7 * a)) ** 6                                    # seven raised veins (the texture paints the same seven)
        lop = 0.05 * math.sin(a + phase[0]) * math.sin(math.pi * (z + 0.17) / 0.34)      # lopsided, as grown things are
        knot = 0.02 * math.sin(3 * a + phase[1] + z * 20)
        return veins + lop + knot
    return f


def build_model(kind, segments):
    m = Mesh()
    if kind == "shell":
        rows, total = lathe(m, shell_outline(), segments)
    elif kind == "bomb":
        rows, total = lathe(m, bomb_outline(), segments); fins(m)
    else:
        rows, total = lathe(m, pod_outline(), segments, bumps=pod_bumps(), skin=1.0); threads(m, n=12 if segments > 12 else 8)
    return m, rows, total


# ------------------------------------------------------------------------------------------------ textures (painted here, row 0 at the top: v of the map)

def noise(shape, scale, seed, wrap_u=True):
    """Smooth value noise tiling round u, octaves summed, -1..1."""
    rng = np.random.default_rng(seed); h, w = shape; out = np.zeros(shape)
    amp, total = 1.0, 0.0
    for o in range(4):
        cells = max(2, int(scale * 2 ** o)); grid = rng.uniform(-1, 1, (cells + 1, cells + 1)); grid[:, -1] = grid[:, 0]
        ys = np.linspace(0, cells, h, endpoint=False); xs = np.linspace(0, cells, w, endpoint=False)
        y0 = ys.astype(int); x0 = xs.astype(int); fy = ys - y0; fx = xs - x0; fy = fy * fy * (3 - 2 * fy); fx = fx * fx * (3 - 2 * fx)
        a = grid[y0][:, x0]; b = grid[y0][:, x0 + 1]; c = grid[y0 + 1][:, x0]; d = grid[y0 + 1][:, x0 + 1]
        out += amp * ((a * (1 - fx) + b * fx) * (1 - fy[:, None]) + (c * (1 - fx) + d * fx) * fy[:, None]); total += amp; amp *= 0.5
    return out / total


def tag_rows(rows, H):
    """For every row of the body's part of the map, the tag of the outline piece it lies on, and how far along that piece (0..1)."""
    tags = np.full(H, "", dtype="<U10"); along = np.zeros(H)
    vs = [v for v, _ in rows]
    for y in range(H):
        v = 1 - (y + 0.5) / H       # Blender's v (the exporter flips it: row y of the PNG is glTF v = y / H)
        if v < 1 - BODY_V - 1e-6 or v > 1:
            tags[y] = ""; continue
        for i in range(len(vs) - 1):
            if vs[i] >= v >= vs[i + 1]:
                tags[y] = rows[i][1]; along[y] = (vs[i] - v) / max(1e-9, vs[i] - vs[i + 1]); break
        else:
            tags[y] = rows[-1][1]
    return tags, along


# Looks: albedo (sRGB 0..255), roughness, metal
LOOK = {
    "paint": ((30, 31, 33), 0.62, 0.0), "base": ((40, 40, 42), 0.55, 0.6), "copper": ((160, 92, 58), 0.38, 1.0), "groove": ((24, 25, 27), 0.7, 0.0),
    "band_he": ((196, 84, 26), 0.55, 0.0), "band_smoke": ((172, 172, 166), 0.6, 0.0), "fuze": ((128, 130, 134), 0.42, 0.9), "steel": ((92, 94, 98), 0.5, 0.85),
    "charge": ((150, 128, 84), 0.85, 0.0), "tracer": ((255, 190, 120), 0.9, 0.0), "fin": ((34, 35, 37), 0.6, 0.0),
    "skin": ((118, 62, 16), 0.38, 0.0), "nose": ((52, 34, 20), 0.45, 0.0), "dimple": ((40, 26, 16), 0.5, 0.0), "stalk": ((120, 84, 40), 0.6, 0.0), "thread": ((176, 146, 96), 0.85, 0.0),
}


def paint(kind, rows, band):
    """Diffuse (alpha: glow), roughness, metal and a height for the normal map, the whole map."""
    H = W = SIZE; tags, along = tag_rows(rows, H)
    alb = np.zeros((H, W, 3)); rough = np.zeros((H, W)); metal = np.zeros((H, W)); height = np.zeros((H, W)); glow = np.zeros((H, W)); ao = np.ones((H, W))
    n1 = noise((H, W), 6, 11); n2 = noise((H, W), 24, 12); n3 = noise((H, W), 60, 13)
    for y in range(H):
        t = tags[y]
        if t == "":
            continue
        name = band if t == "band" else t
        c, r, mt = LOOK.get(name, LOOK["paint"]); alb[y] = c; rough[y] = r; metal[y] = mt
        if t == "groove":
            height[y] = -1.0; ao[y] = 0.55
        if t in ("copper",):
            height[y] = 0.4 * np.sin(along[y] * math.pi * 6)    # the band's turned rings
        if t == "tracer":
            glow[y] = 1.0
        if t == "skin":
            glow[y] = 0.18
        if t == "charge":
            height[y] = 0.3
    if kind != "pod":
        # Pressed iron under thin paint: mottled, chipped to bare metal where it was handled, a little dirt.
        paint_rows = np.isin(tags, ["paint", "band", "groove", "base"])[:, None] & np.ones((1, W), bool)
        chips = (n3 * 0.6 + n2 * 0.4) > 0.52
        bare = np.array([150, 150, 152]) / 1.0
        alb = np.where(paint_rows[..., None], alb * (1 + 0.10 * n1[..., None]), alb)
        alb = np.where((paint_rows & chips)[..., None], bare * 0.55 + alb * 0.45, alb)
        metal = np.where(paint_rows & chips, 0.8, metal); rough = np.where(paint_rows & chips, 0.42, rough)
        height = np.where(paint_rows & chips, height - 0.35, height)
        rough = np.clip(rough + 0.08 * n2, 0.05, 1)
        # Two stencilled lot marks on the body: short pale bars, half a turn apart (no words).
        body = np.where(tags == "paint")[0]
        if len(body):
            y0 = body[0] + int(len(body) * 0.45)
            for u0 in (0.18, 0.68):
                x0 = int(u0 * W)
                for j in range(3):
                    alb[y0 + j * 9: y0 + j * 9 + 5, x0: x0 + 34 - j * 8] = (150, 146, 132)
    else:
        # Grown resin: amber with darker growth bands, pale veins (the ribs) that glow, a waxy sheen; the nose cap hard and dark, flecked.
        skin_rows = (tags == "skin")[:, None] & np.ones((1, W), bool)
        u = np.linspace(0, 1, W, endpoint=False)[None, :]; v = np.linspace(0, 1, H, endpoint=False)[:, None]
        veins = np.clip(np.cos(2 * math.pi * 7 * u) + 0 * v, 0, 1) ** 6
        rings = 0.5 + 0.5 * np.sin(v * 90 + n1 * 3)
        base = np.array(LOOK["skin"][0]) * (0.75 + 0.35 * rings[..., None] + 0.12 * n2[..., None]); skin = base * (1 - 0.6 * veins[..., None]) + np.array([196, 128, 48]) * 0.6 * veins[..., None]
        alb = np.where(skin_rows[..., None], skin, alb)
        glow = np.where(skin_rows, 0.12 + 0.55 * veins + 0.06 * n1, glow)
        height = np.where(skin_rows, 0.8 * veins + 0.15 * rings + 0.06 * n3, height)
        rough = np.where(skin_rows, 0.40 + 0.10 * n2 + 0.15 * veins, rough)
        nose_rows = np.isin(tags, ["nose", "dimple"])[:, None] & np.ones((1, W), bool)
        alb = np.where(nose_rows[..., None], alb * (0.85 + 0.3 * (n3 > 0.4)[..., None]), alb)
        height = np.where(nose_rows, 0.5 * n3, height)
    # The strip: fins (iron, painted, chipped at the edges) or threads (dry, fibrous).
    strip = slice(int(H * BODY_V) + 1, H)
    if kind == "bomb":
        c, r, mt = LOOK["fin"]; alb[strip] = np.array(c) * (1 + 0.1 * n1[strip][..., None]); rough[strip] = r; metal[strip] = mt; height[strip] = 0.2 * n2[strip]
    elif kind == "pod":
        c, r, mt = LOOK["thread"]; fib = 0.5 + 0.5 * np.sin(np.linspace(0, 1, W)[None, :] * 900 + n2[strip] * 4)
        alb[strip] = np.array(c) * (0.7 + 0.4 * fib[..., None]); rough[strip] = r; metal[strip] = 0; height[strip] = 0.4 * fib
    else:
        alb[strip] = LOOK["paint"][0]; rough[strip] = 0.6
    return np.clip(alb, 0, 255), np.clip(rough, 0.04, 1), np.clip(metal, 0, 1), height, np.clip(glow, 0, 1), ao


def normal_map(height, strength):
    dx = np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1); dy = np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)
    n = np.dstack([-dx * strength, dy * strength, np.ones_like(height)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
    return (n * 0.5 + 0.5) * 255


def write_png(path, rgba):
    """An 8-bit RGBA PNG from an (h, w, 4) array of 0..255."""
    os.makedirs(os.path.dirname(path), exist_ok=True); h, w, _ = rgba.shape; data = np.clip(np.round(rgba), 0, 255).astype(np.uint8)
    raw = b"".join(b"\0" + data[y].tobytes() for y in range(h))
    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body) & 0xFFFFFFFF)
    with open(path, "wb") as fh:
        fh.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def write_set(model, kind, rows, band):
    alb, rough, metal, height, glow, ao = paint(kind, rows, band)
    folder = common.own_set_dir(model, "body")
    write_png(os.path.join(folder, "Diffuse.png"), np.dstack([alb, 255 * (1 - glow)]))
    write_png(os.path.join(folder, "nor_gl.png"), np.dstack([normal_map(height, 2.5), np.full(height.shape, 255.0)]))
    write_png(os.path.join(folder, "arm.png"), np.dstack([ao * 255, rough * 255, metal * 255, np.full(height.shape, 255.0)]))
    return folder


# ------------------------------------------------------------------------------------------------ build and render

MODELS = {"round_shell": ("shell", "band_he"), "round_shell_smoke": ("shell", "band_smoke"), "round_bomb": ("bomb", "band_he"), "round_bomb_smoke": ("bomb", "band_smoke"), "round_pod": ("pod", None)}
SEGMENTS = {"shell": (28, 10), "bomb": (24, 10), "pod": (22, 10)}


def build():
    for model, (kind, band) in MODELS.items():
        common.reset_scene(); hi, lo = SEGMENTS[kind]
        m0, rows, total = build_model(kind, hi); obj0 = finish(m0, "LOD0")
        m1, _, _ = build_model(kind, lo); obj1 = finish(m1, "LOD1")
        write_set(model, kind, rows, band)
        path = os.path.join(common.MODELS, model + ".glb"); common.export_glb([obj0, obj1], path, max_tris=3000, lod1_max=1000)
        print(f"[rounds] {model}: LOD0 {common.triangle_count(obj0)} tris, LOD1 {common.triangle_count(obj1)}, outline {total:.3f} m")


def material_for(model):
    folder = common.own_set_dir(model, "body"); mat = bpy.data.materials.new(model); mat.use_nodes = True; nt = mat.node_tree; bsdf = nt.nodes["Principled BSDF"]
    def img(name, colour):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(folder, name + ".png")); t.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"; return t
    d, n, a = img("Diffuse", True), img("nor_gl", False), img("arm", False)
    nt.links.new(d.outputs["Color"], bsdf.inputs["Base Color"])
    sep = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(a.outputs["Color"], sep.inputs["Color"])
    nt.links.new(sep.outputs["Green"], bsdf.inputs["Roughness"]); nt.links.new(sep.outputs["Blue"], bsdf.inputs["Metallic"])
    nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(n.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1.0; nt.links.new(d.outputs["Alpha"], inv.inputs[1])
    glow = nt.nodes.new("ShaderNodeMath"); glow.operation = "MULTIPLY"; glow.inputs[1].default_value = 6.0 if "pod" not in model else 1.5; nt.links.new(inv.outputs[0], glow.inputs[0])
    bsdf.inputs["Emission Color"].default_value = (1.0, 0.42, 0.12, 1) if "pod" not in model else (1.0, 0.72, 0.30, 1); nt.links.new(glow.outputs[0], bsdf.inputs["Emission Strength"])
    return mat


def render(out):
    common.reset_scene(); os.makedirs(out, exist_ok=True); sc = bpy.context.scene
    sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 48; sc.cycles.use_denoising = False; sc.render.resolution_x = 1400; sc.render.resolution_y = 700
    sc.render.threads_mode = "FIXED"; sc.render.threads = 8
    world = bpy.data.worlds.new("w"); world.use_nodes = True; world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.42, 0.44, 0.48, 1); world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.6; sc.world = world
    sun = bpy.data.lights.new("sun", "SUN"); sun.energy = 3.5; so = bpy.data.objects.new("sun", sun); so.rotation_euler = (math.radians(50), 0, math.radians(30)); sc.collection.objects.link(so)
    bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, -0.12)); ground = bpy.context.active_object; gm = bpy.data.materials.new("g"); gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.25, 0.24, 0.22, 1); ground.data.materials.append(gm)
    ys = {"round_shell": 0.50, "round_shell_smoke": 0.28, "round_bomb": 0.08, "round_bomb_smoke": -0.08, "round_pod": -0.28}
    for model, y in ys.items():
        before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(common.MODELS, model + ".glb"))
        for o in set(bpy.data.objects) - before:
            if o.type != "MESH":
                continue
            if o.name.startswith("LOD1"):
                bpy.data.objects.remove(o); continue
            o.data.materials.clear(); o.data.materials.append(material_for(model))
            # Nose to the right (+X) and a little up, as in flight (the import has it along -Y).
            o.matrix_world = Matrix.Translation((0, y, 0.10)) @ Matrix.Rotation(math.radians(-10), 4, "Y") @ Matrix.Rotation(math.radians(90), 4, "Z") @ o.matrix_world
    cam = bpy.data.cameras.new("c"); cam.lens = 60; co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co
    target = bpy.data.objects.new("t", None); sc.collection.objects.link(target); tt = co.constraints.new("TRACK_TO"); tt.target = target; tt.track_axis = "TRACK_NEGATIVE_Z"; tt.up_axis = "UP_Y"
    for name, at, look, lens in (("rounds_side", (0.0, -2.3, 1.1), (0.0, 0.1, 0.05), 60), ("rounds_tail", (-1.1, -0.9, 0.45), (0.0, 0.0, 0.08), 55), ("rounds_nose", (1.0, -0.8, 0.35), (0.05, 0.0, 0.1), 55)):
        co.location = at; target.location = look; cam.lens = lens
        sc.render.filepath = os.path.join(out, name + ".png"); bpy.ops.render.render(write_still=True)
    print("[rounds] renders in", out)


def main():
    args = common.script_args(); out = args[args.index("--out") + 1] if "--out" in args else r"E:\Dirtside-data\v016-prep\shells"
    if "build" in args:
        build()
    if "render" in args:
        render(out)


if __name__ == "__main__":
    main()
