"""Shared helpers for Build 5's vehicles: the truck and the Sower (build_truck.py) and the Plough (build_plough.py).

Copied out of build_ox.py (the approved Ox, which stays untouched) and generalised: more zones (the tarp in the scheme's
coat with cloth roughness and a woven normal map, wood, glass, sacks, rockets, and the burnt zones of a wreck), soot
patches for the damaged models, marker empties for the truck's named parts, a grey shape-round scene, seated stand-in
men, and round-numbered render folders that never overwrite (OWNER_LOOP.md).

Where files go: by default into this checkout's assets/. Set DIRTSIDE_ASSETS_ROOT to another checkout (the art
worktree, E:/Dirtside-data/wt/b5-vehicle-models-art) and every model, sidecar and texture goes there instead, so the
unapproved art never lands in a code branch.

Axes: Blender metres, X the front, Y the vehicle's left, Z up. The game gets X front, Y up, Z its right (game()).
"""
import json
import math
import os
import random
import struct
import sys
import zlib

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import common  # noqa: E402

_ROOT = os.environ.get("DIRTSIDE_ASSETS_ROOT")
if _ROOT:
    common.PROJECT = os.path.abspath(_ROOT)
    common.ASSETS = os.path.join(common.PROJECT, "assets")
    common.MODELS = os.path.join(common.ASSETS, "models")
    common.TEXTURES = os.path.join(common.ASSETS, "textures")
print(f"vehicle_kit: writing assets under {common.ASSETS}")

PREP = r"E:\Dirtside-data\build5-prep"
DRAFTS = os.path.join(common.WORK, "previews", "b5")   # round 0: working drafts, never shown as a round
TEX = 1024           # map size of every painted set (the crowd's paint masks are one texture array: one size)
PACK = 0.865          # the own unwrap fills the left of the square up to here
CUT_RECT = (0.905, 0.945, 0.975, 0.985)   # the cut-edge strip: dark, a pale line across the middle

# ---- Zones ------------------------------------------------------------------------------------------------------
# name: (paint.png channel or None, painted, Registry Issue sRGB for renders, unpainted albedo sRGB, roughness, metal)
ZONES = {
    "plates": (None, True, "302E2B", None, 0.62, 0.0),
    "coat": (0, True, "4A4845", None, 0.70, 0.0),
    "tarp": (0, True, "4A4845", None, 0.90, 0.0),     # cloth in the scheme's coat: rough, woven, never chips (fades)
    "panel": (1, True, "CEC7BC", None, 0.55, 0.0),
    "accent": (2, True, "E87C2F", None, 0.55, 0.0),
    "band": (3, True, "CEC7BC", None, 0.60, 0.0),
    "iron": (None, False, "4E4C48", (78, 76, 72), 0.68, 0.55),
    "rubber": (None, False, "1E1D1C", (32, 31, 30), 0.92, 0.0),
    "pale": (None, False, "D6CEBC", (214, 206, 188), 0.45, 0.25),
    "dark": (None, False, "0A0A0B", (12, 12, 13), 0.35, 0.0),
    "wood": (None, False, "5C4A34", (92, 74, 52), 0.85, 0.0),
    "glass": (None, False, "283034", (40, 48, 52), 0.12, 0.0),
    "sack": (None, False, "6E6048", (110, 96, 72), 0.95, 0.0),
    "rocket": (None, False, "3A3936", (58, 57, 54), 0.55, 0.35),
    "char": (None, False, "161413", (22, 20, 19), 0.95, 0.05),    # burnt: black, rust in patches (paint_maps)
    "rust": (None, False, "543A2A", (84, 58, 42), 0.90, 0.20),
    "ash": (None, False, "4A4744", (74, 71, 68), 0.95, 0.0),
    "cut": (None, False, "3A3835", (58, 56, 53), 0.60, 0.30),      # kind c only: a plate's cut edge, pale line in CUT_RECT
}
SWATCHED = [z for z in ZONES if z != "cut"]   # every zone has a swatch square (kinds s and d)
BURNT = {"plates": "char", "coat": "char", "tarp": "char", "panel": "ash", "accent": "char", "band": "ash", "iron": "rust",
         "rubber": "char", "pale": "ash", "glass": "dark", "wood": "char", "sack": "char", "rocket": "char"}


def lin(hexstr):
    v = int(hexstr, 16)
    return tuple(((c / 255) / 12.92 if c / 255 <= 0.04045 else ((c / 255 + 0.055) / 1.055) ** 2.4) for c in (v >> 16 & 255, v >> 8 & 255, v & 255))


def swatch_uv(zone):
    """Centre of a zone's swatch square in the right-hand columns."""
    j = SWATCHED.index(zone)
    return (0.905 if j % 2 == 0 else 0.955), 0.04 + 0.072 * (j // 2)


SWATCH_HALF = 0.021


def game(v):
    """Blender (X front, Y left, Z up) to the game's model axes (X front, Y up, Z right)."""
    return [round(v[0], 4), round(v[2], 4), round(-v[1], 4)]


# ---- Geometry ---------------------------------------------------------------------------------------------------
class Piece:
    """One exported piece (from build_ox.py). Faces carry a material per zone and kind: z (own unwrap), s (shares a
    small swatch of its zone: wheels, rails, slats), d (detail: swatch, and left out of LOD1: bolts, welds, hinges,
    teeth) and c (a plate's cut edge). burnt: every zone is swapped for its burnt zone (a wreck: no paint at all)."""

    def __init__(self, name, burnt=False):
        self.name, self.bm, self.keys, self.burnt = name, bmesh.new(), [], burnt

    def mat(self, zone, kind):
        if self.burnt:
            zone = BURNT.get(zone, zone)
        key = f"{kind}.{zone}"
        if key not in self.keys:
            self.keys.append(key)
        return self.keys.index(key)

    def solid(self, cos, faces, zone, kind="z", bevel=0.0):
        vs = [self.bm.verts.new(Vector(c)) for c in cos]
        fs = [self.bm.faces.new([vs[i] for i in f]) for f in faces]
        mi = self.mat(zone, kind)
        for f in fs:
            f.material_index = mi
        bmesh.ops.recalc_face_normals(self.bm, faces=fs)
        if bevel > 0:
            edges = list({e for f in fs for e in f.edges})
            r = bmesh.ops.bevel(self.bm, geom=edges, offset=bevel, offset_type="OFFSET", segments=1, profile=0.5,
                                affect="EDGES", clamp_overlap=True)
            for f in r["faces"]:
                f.material_index = mi
        return fs

    def prism(self, low, high, zone, kind="z", bevel=0.0):
        """Two loops of the same count (bottom, top): caps and side quads."""
        n = len(low)
        faces = [list(range(n)), list(range(n, 2 * n))] + [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
        return self.solid(list(low) + list(high), faces, zone, kind, bevel)

    def box(self, centre, size, zone, kind="z", rot=None, bevel=0.0, cut=False):
        c, (sx, sy, sz) = Vector(centre), size
        m = rot or Matrix.Identity(3)
        low = [c + m @ Vector((x * sx / 2, y * sy / 2, -sz / 2)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        high = [c + m @ Vector((x * sx / 2, y * sy / 2, sz / 2)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        fs = self.prism(low, high, zone, kind, bevel)
        if cut:
            k = min(range(3), key=lambda i: size[i])
            self.mark_cut(fs, m @ Vector([1.0 if i == k else 0.0 for i in range(3)]))
        return fs

    def span(self, a, b, thick, zone, kind="s", up=(0, 0, 1)):
        """A square bar from a to b (struts, rams, legs)."""
        a, b = Vector(a), Vector(b)
        t = (b - a).normalized()
        u = Vector(up)
        if abs(t.dot(u.normalized())) > 0.95:
            u = Vector((1, 0, 0)) if abs(t.x) < 0.9 else Vector((0, 1, 0))
        side = t.cross(u).normalized()
        n = side.cross(t)
        m = Matrix((t, side, n)).transposed()
        return self.box((a + b) / 2, ((b - a).length, thick, thick), zone, kind, m)

    def mark_cut(self, fs, normal):
        n = Vector(normal).normalized()
        mi = self.mat("cut", "c")
        for f in fs:
            if f.is_valid:
                f.normal_update()
                if abs(f.normal.dot(n)) < 0.25:
                    f.material_index = mi

    def weld(self, a, b, normal, zone="plates", width=0.024, step=0.07):
        a, b, n = Vector(a), Vector(b), Vector(normal).normalized()
        length = (b - a).length
        t = (b - a) / length
        count = max(1, int(length / step))
        for k in range(count):
            c = a + t * (length * (k + 0.5) / count)
            turn = Matrix.Rotation(0.35 if k % 2 else -0.35, 3, n)
            tt = turn @ t
            m = Matrix((tt, n.cross(tt), n)).transposed()
            self.box(c + n * 0.005, (length / count * 1.1, width * (0.8 + 0.3 * (k % 2)), 0.014), zone, "d", m)

    def line(self, a, b, normal, width=0.012):
        """A panel line: a thin dark strip lying on the plate."""
        a, b, n = Vector(a), Vector(b), Vector(normal).normalized()
        t = (b - a).normalized()
        m = Matrix((t, n.cross(t), n)).transposed()
        self.box((a + b) / 2 + n * 0.002, ((b - a).length, width, 0.004), "dark", "d", m)

    def tube(self, pts, r, zone, kind="s", seg=6):
        pts = [Vector(p) for p in pts]
        tangents = [(pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(len(pts))]
        a = tangents[0].orthogonal().normalized()
        cos = []
        for p, t in zip(pts, tangents):
            a = (a - t * a.dot(t)).normalized()
            b = t.cross(a)
            cos += [p + (a * math.cos(2 * math.pi * k / seg) + b * math.sin(2 * math.pi * k / seg)) * r for k in range(seg)]
        faces = [[i * seg + k, i * seg + (k + 1) % seg, (i + 1) * seg + (k + 1) % seg, (i + 1) * seg + k]
                 for i in range(len(pts) - 1) for k in range(seg)]
        faces += [list(range(seg))[::-1], [(len(pts) - 1) * seg + k for k in range(seg)]]
        return self.solid(cos, faces, zone, kind)

    def hinge(self, centre, axis, length, r=0.028):
        self.cyl(centre, axis, r, length, "iron", "d", seg=8)

    def side_prism(self, profile, y0, y1, zone, kind="z", bevel=0.0):
        """A side profile [(x, z)] pushed from y0 to y1."""
        return self.prism([(x, y0, z) for x, z in profile], [(x, y1, z) for x, z in profile], zone, kind, bevel)

    def slab(self, top, thick, zone, kind="z", bevel=0.0, up=None, cut=None):
        top = [Vector(p) for p in top]
        n = (top[1] - top[0]).cross(top[3] - top[0]).normalized()
        if (up is not None and n.dot(Vector(up)) < 0) or (up is None and n.z < 0):
            n = -n
        fs = self.prism([p - n * thick for p in top], top, zone, kind, bevel)
        if cut or (cut is None and zone == "plates"):
            self.mark_cut(fs, n)
        return fs

    def cyl(self, centre, axis, r, length, zone, kind="s", seg=16):
        c = Vector(centre)
        ax = {"x": Vector((1, 0, 0)), "y": Vector((0, 1, 0)), "z": Vector((0, 0, 1))}[axis] if isinstance(axis, str) else Vector(axis).normalized()
        a = ax.orthogonal().normalized()
        b = ax.cross(a)
        ring = [a * math.cos(2 * math.pi * k / seg) * r + b * math.sin(2 * math.pi * k / seg) * r for k in range(seg)]
        return self.prism([c - ax * length / 2 + p for p in ring], [c + ax * length / 2 + p for p in ring], zone, kind)

    def ring(self, centre, axis, r_out, r_in, length, zone, kind="s", seg=20, flat_below=None):
        """A tube wall (a tyre): outer and inner skins and two annular faces. flat_below: squash the outer skin's
        points under this height (a flat tyre on the ground)."""
        c = Vector(centre)
        ax = {"x": Vector((1, 0, 0)), "y": Vector((0, 1, 0)), "z": Vector((0, 0, 1))}[axis] if isinstance(axis, str) else Vector(axis).normalized()
        a = Vector((1, 0, 0)) if abs(ax.x) < 0.9 else Vector((0, 0, 1))
        a = (a - ax * a.dot(ax)).normalized()
        b = ax.cross(a)
        cos = []
        for side in (-0.5, 0.5):
            for r in (r_out, r_in):
                for k in range(seg):
                    p = c + ax * length * side + (a * math.cos(2 * math.pi * k / seg) + b * math.sin(2 * math.pi * k / seg)) * r
                    if flat_below is not None and r == r_out and p.z < flat_below:
                        p.z = flat_below + (p.z - flat_below) * 0.15
                    cos.append(p)
        o0, i0, o1, i1 = 0, seg, 2 * seg, 3 * seg
        faces = []
        for k in range(seg):
            k1 = (k + 1) % seg
            faces += [[o0 + k, o0 + k1, o1 + k1, o1 + k], [i0 + k1, i0 + k, i1 + k, i1 + k1],
                      [o0 + k1, o0 + k, i0 + k, i0 + k1], [o1 + k, o1 + k1, i1 + k1, i1 + k]]
        return self.solid(cos, faces, zone, kind)

    def bolt(self, at, normal, zone="plates", size=0.05):
        n = Vector(normal).normalized()
        a = n.orthogonal().normalized()
        m = Matrix((a, n.cross(a), n)).transposed()
        self.box(Vector(at) + n * 0.01, (size, size, 0.02), zone, "d", m)

    def hole(self, at, normal, r=0.09, seed=0):
        """A shot hole: a dark disc lying on the plate, a ragged lip of bare iron round it."""
        n = Vector(normal).normalized()
        a = n.orthogonal().normalized()
        b = n.cross(a)
        rng = random.Random(seed)
        seg = 9
        inner = [Vector(at) + n * 0.006 + (a * math.cos(2 * math.pi * k / seg) + b * math.sin(2 * math.pi * k / seg)) * r * rng.uniform(0.6, 1.0) for k in range(seg)]
        self.prism([p - n * 0.004 for p in inner], inner, "dark", "d")
        for k in range(5):
            t = 2 * math.pi * (k + rng.random()) / 5
            p = Vector(at) + (a * math.cos(t) + b * math.sin(t)) * r * 1.15
            m = Matrix(((a * math.cos(t) + b * math.sin(t)), n.cross(a * math.cos(t) + b * math.sin(t)), n)).transposed()
            self.box(p + n * 0.01, (r * 0.5, r * 0.35, 0.012), "iron", "d", m)

    def sheet(self, grid, thick, zone, keep=None):
        """A cloth sheet from a grid of points (rows x cols, outward normals by the order: rows along the length, cols
        across): an outer and an inner skin `thick` apart and a hem round every edge, as one closed shell per piece.
        keep(i, j): False leaves the cell (i, j) out (a tear)."""
        rows, cols = len(grid), len(grid[0])
        mi = self.mat(zone, "z")
        out = [[self.bm.verts.new(Vector(grid[i][j])) for j in range(cols)] for i in range(rows)]
        # inner skin: along each point's normal (from the neighbours), inward
        inn = []
        for i in range(rows):
            row = []
            for j in range(cols):
                p = Vector(grid[i][j])
                di = Vector(grid[min(i + 1, rows - 1)][j]) - Vector(grid[max(i - 1, 0)][j])
                dj = Vector(grid[i][min(j + 1, cols - 1)]) - Vector(grid[i][max(j - 1, 0)])
                n = di.cross(dj)
                n = n.normalized() if n.length > 1e-9 else Vector((0, 0, 1))
                row.append(self.bm.verts.new(p - n * thick))
            inn.append(row)
        made = []
        live = [[keep is None or keep(i, j) for j in range(cols - 1)] for i in range(rows - 1)]

        def face(vs):
            try:
                f = self.bm.faces.new(vs)
            except ValueError:
                return
            f.material_index = mi
            made.append(f)
        for i in range(rows - 1):
            for j in range(cols - 1):
                if not live[i][j]:
                    continue
                face([out[i][j], out[i + 1][j], out[i + 1][j + 1], out[i][j + 1]])
                face([inn[i][j], inn[i][j + 1], inn[i + 1][j + 1], inn[i + 1][j]])
                # hems: on every side of a live cell whose neighbour is missing or off the sheet
                for (di, dj), (a0, a1) in (((-1, 0), ((i, j), (i, j + 1))), ((1, 0), ((i + 1, j + 1), (i + 1, j))),
                                           ((0, -1), ((i + 1, j), (i, j))), ((0, 1), ((i, j + 1), (i + 1, j + 1)))):
                    ni, nj = i + di, j + dj
                    if 0 <= ni < rows - 1 and 0 <= nj < cols - 1 and live[ni][nj]:
                        continue
                    face([out[a0[0]][a0[1]], out[a1[0]][a1[1]], inn[a1[0]][a1[1]], inn[a0[0]][a0[1]]])
        loose = [v for row in out + inn for v in row if not v.link_faces]
        bmesh.ops.delete(self.bm, geom=loose, context="VERTS")
        made = [f for f in made if f.is_valid]
        bmesh.ops.recalc_face_normals(self.bm, faces=made)
        return made

    def finish(self):
        bmesh.ops.triangulate(self.bm, faces=[f for f in self.bm.faces if len(f.verts) > 4])
        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        for key in self.keys:
            mesh.materials.append(bpy.data.materials.get(key) or bpy.data.materials.new(key))
        for p in mesh.polygons:
            p.use_smooth = False
        mesh.validate()
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def join(objs, name):
    """One object from several (materials merge by name)."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    out = bpy.context.view_layer.objects.active
    out.name = name
    out.data.name = name
    return out


def place(obj, matrix):
    """Bakes a transform into the mesh (a posed piece joined into a wreck)."""
    obj.data.transform(matrix)
    obj.data.update()
    return obj


def shift(obj, offset):
    return place(obj, Matrix.Translation(Vector(offset)))


# ---- Textures ---------------------------------------------------------------------------------------------------
def unwrap(obj, tex=TEX):
    """z faces: Smart UV Project, packed into the left PACK of the square. s and d faces: a small swatch of their zone
    in the right-hand columns. c faces (cut edges): across the cut strip, so the pale line runs along the edge."""
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    unique = {i for i, m in enumerate(mesh.materials) if m.name.startswith("z.")}
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    for poly in mesh.polygons:
        poly.select = poly.material_index in unique
    for e in mesh.edges:
        e.select = False
    for v in mesh.vertices:
        v.select = False
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.context.tool_settings.mesh_select_mode = (False, False, True)
    margin = 8 / tex
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=margin, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, margin_method="FRACTION", margin=margin)
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = mesh.uv_layers.active.data
    cu0, cv0, cu1, cv1 = CUT_RECT
    for poly in mesh.polygons:
        kind, zone = mesh.materials[poly.material_index].name.split(".", 1)
        if kind == "z":
            for li in poly.loop_indices:
                uv[li].uv = uv[li].uv * PACK
        elif kind == "c":
            cos = [mesh.vertices[i].co for i in poly.vertices]
            edges = [(cos[(i + 1) % len(cos)] - cos[i]) for i in range(len(cos))]
            short = min(edges, key=lambda e: e.length)
            long_ = max(edges, key=lambda e: e.length)
            across_dir = short.normalized() if short.length > 1e-6 else Vector((0, 0, 1))
            along_dir = long_.normalized()
            a = [c.dot(across_dir) for c in cos]
            lo, hi = min(a), max(a)
            for li in poly.loop_indices:
                co = mesh.vertices[mesh.loops[li].vertex_index].co
                f = (co.dot(across_dir) - lo) / max(hi - lo, 1e-6)
                g = co.dot(along_dir)
                uv[li].uv = ((cu0 + cu1) / 2 + (cu1 - cu0) * 0.4 * math.sin(g * 1.7), cv0 + (cv1 - cv0) * (0.06 + 0.88 * f))
        else:
            cu, cv = swatch_uv(zone)
            n = poly.normal
            for li in poly.loop_indices:
                co = mesh.vertices[mesh.loops[li].vertex_index].co
                a, b = common.box_uv(co, n, 1.0)
                uv[li].uv = (cu + 0.016 * math.sin(a * 2.1 + b), cv + 0.016 * math.sin(b * 1.7 - a))


def noise(size, seed):
    rng = np.random.default_rng(seed)
    out = np.zeros((size, size), np.float32)
    amp, total = 1.0, 0.0
    for cells in (8, 32, 128, 512):
        cells = min(cells, size)
        g = rng.random((cells + 1, cells + 1)).astype(np.float32)
        t = np.linspace(0, cells, size, endpoint=False)
        i = t.astype(int)
        f = t - i
        f = f * f * (3 - 2 * f)
        a = g[i][:, i] * (1 - f)[None, :] + g[i][:, i + 1] * f[None, :]
        b = g[i + 1][:, i] * (1 - f)[None, :] + g[i + 1][:, i + 1] * f[None, :]
        out += amp * (a * (1 - f)[:, None] + b * f[:, None])
        total += amp
        amp *= 0.55
    return out / total


def stretch(a):
    lo, hi = np.percentile(a, 2), np.percentile(a, 98)
    return np.clip((a - lo) / max(hi - lo, 1e-6), 0, 1).astype(np.float32)


def write_rgba(path, img):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    h, w, _ = img.shape
    raw = b"".join(b"\0" + img[r].tobytes() for r in range(h))

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    with open(path, "wb") as fh:
        fh.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b""))


def rect_pixels(rect, tex):
    u0, v0, u1, v1 = rect
    xs = np.arange(int(math.floor(u0 * tex)), int(math.ceil(u1 * tex)))
    ys = np.arange(int(math.floor((1 - v1) * tex)), int(math.ceil((1 - v0) * tex)))
    yy, xx = [a.ravel() for a in np.meshgrid(ys, xs, indexing="ij")]
    return yy, xx, (xx + 0.5) / tex, 1 - (yy + 0.5) / tex


def paint_maps(obj, model, seed, lift, tex=TEX, soot=()):
    """Diffuse (neutral grey where painted, alpha 1; real colour, alpha 0, where not), arm (AO, roughness, metal, chip
    order in alpha), paint (R coat, G panel, B accent, A band), nor_gl (flat, but woven on the tarp). Chips come first
    low down and on edges; dust lightens low down; the tarp never chips. soot: [(centre (Blender, model frame), radius)]
    patches of soot and blistered paint (the damaged models). A wreck's char is black with rust in patches."""
    mesh = obj.data
    mesh.calc_loop_triangles()
    uv = mesh.uv_layers.active.data
    W = H = tex
    grain, chip, dust_n = noise(tex, seed), stretch(noise(tex, seed + 1)), noise(tex, seed + 2)
    rust_n = stretch(noise(tex, seed + 3))
    diffuse = np.zeros((H, W, 4), np.uint8)
    arm = np.zeros((H, W, 4), np.uint8)
    paint = np.zeros((H, W, 4), np.uint8)
    normal = np.zeros((H, W, 4), np.uint8)
    normal[:] = (128, 128, 255, 255)
    filled = np.zeros((H, W), bool)
    rng = random.Random(seed)
    tone = {}
    thin = {}
    for poly in mesh.polygons:
        vs = [mesh.vertices[i].co for i in poly.vertices]
        longest = max((vs[i] - vs[(i + 1) % len(vs)]).length for i in range(len(vs)))
        thin[poly.index] = 1.0 if longest > 0 and poly.area / longest < 0.03 else 0.0
    DUST = np.array((150, 132, 106), np.float32)
    spots = [(np.array(c, np.float32), r) for c, r in soot]

    def sooty(xyz):
        if xyz is None or not spots:
            return 0.0
        s = np.zeros(len(xyz), np.float32)
        for c, r in spots:
            d = np.linalg.norm(xyz - c[None, :], axis=1)
            s = np.maximum(s, np.clip(1.0 - d / r, 0, 1) ** 0.8)
        return s

    def put(yy, xx, zone, face, swatch, h=None, edge=0.0, xyz=None):
        ch, painted, _, albedo, rough, metal = ZONES[zone]
        g = grain[yy, xx]
        n = len(yy)
        dust = np.zeros(n, np.float32) if h is None else np.clip(1.0 - h / 1.05, 0, 1) ** 1.5 * (0.45 + 0.55 * dust_n[yy, xx])
        s = sooty(xyz) * (0.55 + 0.45 * chip[yy, xx]) if xyz is not None else np.zeros(n, np.float32)
        if painted:
            grey = np.clip((128 + face + (g - 0.5) * 30 + dust * 30) * (1 - 0.75 * s), 20, 190).astype(np.uint8)
            diffuse[yy, xx] = np.stack([grey, grey, grey, np.full(n, 255, np.uint8)], -1)
            if zone == "tarp":
                order = np.ones(n)   # cloth fades, it doesn't chip
            elif swatch:
                order = np.full(n, 0.65)
            else:
                low = np.zeros(n) if h is None else np.clip(1.0 - h / 1.25, 0, 1)
                order = np.clip(0.28 + chip[yy, xx] * 0.72 - 0.30 * low - 0.22 * edge - 0.08 * s, 0, 1)
            arm[yy, xx] = np.stack([np.full(n, 245), np.full(n, round(rough * 255)), np.zeros(n), order * 255], -1).astype(np.uint8)
            if zone == "tarp":   # the weave: a fine over-under ripple in the normal map
                ph_u, ph_v = xx * (2 * math.pi / 3.0), yy * (2 * math.pi / 3.0)
                nx = 0.22 * np.sin(ph_u) * (np.sin(ph_v) > 0)
                ny = 0.22 * np.sin(ph_v) * (np.sin(ph_u) <= 0)
                nz = np.sqrt(np.clip(1 - nx * nx - ny * ny, 0, 1))
                normal[yy, xx] = np.stack([128 + nx * 127, 128 + ny * 127, 128 + nz * 127, np.full(n, 255)], -1).astype(np.uint8)
        else:
            col = np.array(albedo, np.float32)[None, :] * (0.9 + 0.2 * g[:, None])
            if zone == "char":   # burnt black, rust and ash in patches
                r = rust_n[yy, xx][:, None]
                col = col * (1 - np.clip((r - 0.55) * 3, 0, 1)) + np.array(ZONES["rust"][3], np.float32)[None, :] * np.clip((r - 0.55) * 3, 0, 1)
                col = col + np.array((40, 38, 36), np.float32)[None, :] * np.clip((0.25 - r) * 3, 0, 1)
            col = col * (1 - 0.4 * dust[:, None]) + DUST[None, :] * 0.4 * dust[:, None]
            col = col * (1 - 0.7 * s[:, None])
            diffuse[yy, xx] = np.concatenate([np.clip(col, 0, 255).astype(np.uint8), np.zeros((n, 1), np.uint8)], -1)
            arm[yy, xx] = np.stack([np.full(n, 235), np.full(n, round(rough * 255)), np.full(n, round(metal * 255)), np.full(n, 255)], -1).astype(np.uint8)
        pv = np.zeros((n, 4), np.uint8)
        if ch is not None:
            pv[:, ch] = 255
        paint[yy, xx] = pv
        filled[yy, xx] = True

    def put_rgb(yy, xx, rgb, rough, metal):
        n = len(yy)
        diffuse[yy, xx] = np.concatenate([np.clip(rgb, 0, 255).astype(np.uint8), np.zeros((n, 1), np.uint8)], -1)
        arm[yy, xx] = np.stack([np.full(n, 235), np.clip(rough * 255, 0, 255), np.clip(metal * 255, 0, 255), np.full(n, 255)], -1).astype(np.uint8)
        paint[yy, xx] = 0
        filled[yy, xx] = True

    kinds = {m.name.split(".", 1)[0] for m in mesh.materials}
    for zone in {m.name.split(".", 1)[1] for m in mesh.materials if m.name[0] in "sd"}:
        cu, cv = swatch_uv(zone)
        xs = np.arange(int((cu - SWATCH_HALF) * W), int((cu + SWATCH_HALF) * W))
        ys = np.arange(int((1 - cv - SWATCH_HALF) * H), int((1 - cv + SWATCH_HALF) * H))
        yy, xx = [a.ravel() for a in np.meshgrid(ys, xs, indexing="ij")]
        put(yy, xx, zone, 0.0, True)
    if "c" in kinds:
        yy, xx, u, v = rect_pixels(CUT_RECT, tex)
        f = (v - CUT_RECT[1]) / (CUT_RECT[3] - CUT_RECT[1])
        pale = np.clip(np.clip(1 - np.abs(f - 0.5) / 0.14, 0, 1) * 3, 0, 1)
        rgb = np.array((58, 56, 53), np.float32)[None, :] * (1 - pale[:, None]) + np.array((218, 208, 186), np.float32)[None, :] * pale[:, None]
        put_rgb(yy, xx, rgb * (0.92 + 0.16 * grain[yy, xx][:, None]), 0.6 - 0.15 * pale, 0.3 - 0.25 * pale)
    for tri in mesh.loop_triangles:
        kind, zone = mesh.materials[tri.material_index].name.split(".", 1)
        if kind != "z":
            continue
        pts = np.array([(uv[li].uv[0] * W - 0.5, (1 - uv[li].uv[1]) * H - 0.5) for li in tri.loops])
        cos = np.array([tuple(mesh.vertices[vi].co) for vi in tri.vertices], np.float32)
        x0, y0 = np.floor(pts.min(0)).astype(int)
        x1, y1 = np.ceil(pts.max(0)).astype(int)
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, W - 1), min(y1, H - 1)
        if x1 < x0 or y1 < y0:
            continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        (ax, ay), (bx, by), (cx, cy) = pts
        d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(d) < 1e-12:
            continue
        l1 = ((by - cy) * (xs - cx) + (cx - bx) * (ys - cy)) / d
        l2 = ((cy - ay) * (xs - cx) + (ax - cx) * (ys - cy)) / d
        inside = (l1 >= -0.02) & (l2 >= -0.02) & (1 - l1 - l2 >= -0.02)
        if not inside.any():
            continue
        a1, a2 = l1[inside], l2[inside]
        xyz = a1[:, None] * cos[0][None, :] + a2[:, None] * cos[1][None, :] + (1 - a1 - a2)[:, None] * cos[2][None, :]
        h = xyz[:, 2] + lift
        put(ys[inside], xs[inside], zone, tone.setdefault(tri.polygon_index, rng.uniform(-6, 6)), False, h, thin[tri.polygon_index], xyz)
    for _ in range(6):
        grow = ~filled
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            src = np.roll(np.roll(filled, dy, 0), dx, 1) & grow
            for img in (diffuse, arm, paint, normal):
                img[src] = np.roll(np.roll(img, dy, 0), dx, 1)[src]
            filled |= src
            grow = ~filled
    empty = ~filled
    diffuse[empty] = (128, 128, 128, 0)
    arm[empty] = (255, 200, 0, 255)
    folder = common.own_set_dir(model, "body")
    write_rgba(os.path.join(folder, "Diffuse.png"), diffuse)
    write_rgba(os.path.join(folder, "arm.png"), arm)
    write_rgba(os.path.join(folder, "paint.png"), paint)
    write_rgba(os.path.join(folder, "nor_gl.png"), normal)
    print(f"  {model}: maps written to {folder} ({filled.mean() * 100:.0f}% of the square used)")


def vertex_masks(obj, dirt_from):
    """COLOR_0: r snow allowance (none), g dirt (low down), b cavity, a edge wear (on the thin edge faces only)."""
    mesh = obj.data
    col = mesh.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
    for v in mesh.vertices:
        z = v.co.z + dirt_from
        col.data[v.index].color = (0.0, max(0.0, min(1.0, 1.0 - z / 1.3)) * 0.8, 1.0, 1.0)
    mesh.color_attributes.active_color = col
    common.bake_cavity(obj, rays=8, distance=0.5)
    common.edge_wear(obj, amount=0.7)
    vals = [tuple(col.data[i].color) for i in range(len(mesh.vertices))]
    mesh.color_attributes.remove(col)
    col = mesh.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    for poly in mesh.polygons:
        vs = [mesh.vertices[i].co for i in poly.vertices]
        longest = max((vs[i] - vs[(i + 1) % len(vs)]).length for i in range(len(vs)))
        worn = longest >= 0.12 and poly.area / longest <= 0.05
        for li in poly.loop_indices:
            r, g, b, a = vals[mesh.loops[li].vertex_index]
            col.data[li].color = (r, g, b, a if worn else 1.0)
    mesh.color_attributes.active_color = col


def keep_faces(obj, keep, name):
    out = obj.copy()
    out.data = obj.data.copy()
    out.name = name
    bpy.context.scene.collection.objects.link(out)
    bm = bmesh.new()
    bm.from_mesh(out.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not keep(out.data.materials[f.material_index].name)], context="FACES")
    bm.to_mesh(out.data)
    bm.free()
    return out


def lod1(obj, cap):
    """The far level: no detail faces, then thinned to its cap."""
    far = keep_faces(obj, lambda n: not n.startswith("d."), obj.name + "_far")
    tris = common.triangle_count(far)
    if tris > cap * 0.98:
        mod = far.modifiers.new("thin", "DECIMATE")
        mod.ratio = cap * 0.92 / tris
        bpy.ops.object.select_all(action="DESELECT")
        far.select_set(True)
        bpy.context.view_layer.objects.active = far
        bpy.ops.object.modifier_apply(modifier="thin")
    return far


# v0.3.7 (F33): a hull or wreck seen from far off (a few dozen pixels across) is drawn from a third level this small. The crowd picks it by its
# triangle count (CrowdPass: sqrt(triangles / detail) pixels), so it only shows where the second level's detail can't be seen anyway.
LOD2_CAP = 500


def lod2(far, cap=LOD2_CAP):
    """v0.3.7 (F33): the farthest level: the far level (no detail faces) thinned to about `cap` triangles: the silhouette, the wheels or tracks
    as lumps, the paint and its orange plate on the same texture. None when the far level is already small (wheels, guns): it is enough."""
    tris = common.triangle_count(far)
    if tris <= cap * 2:
        return None
    out = far.copy()
    out.data = far.data.copy()
    out.name = far.name + "2"
    bpy.context.scene.collection.objects.link(out)
    mod = out.modifiers.new("thin", "DECIMATE")
    mod.ratio = cap * 0.92 / tris
    bpy.ops.object.select_all(action="DESELECT")
    out.select_set(True)
    bpy.context.view_layer.objects.active = out
    bpy.ops.object.modifier_apply(modifier="thin")
    # The thinning moves the vertices it keeps to where they best stand for the ones it took away, and on a corner that can be outside the shape
    # (up to 0.4 m on the Thatch, 0.7 m under the Ox's wreck). The far level never reaches past the level it was thinned from: each vertex is held
    # inside its bounds, so the silhouette and the culling sphere stay those of the real model.
    lo = Vector((min(v.co.x for v in far.data.vertices), min(v.co.y for v in far.data.vertices), min(v.co.z for v in far.data.vertices)))
    hi = Vector((max(v.co.x for v in far.data.vertices), max(v.co.y for v in far.data.vertices), max(v.co.z for v in far.data.vertices)))
    for v in out.data.vertices:
        v.co = Vector((min(max(v.co.x, lo.x), hi.x), min(max(v.co.y, lo.y), hi.y), min(max(v.co.z, lo.z), hi.z)))
    out.data.update()
    return out


def to_own(obj):
    mat = common.own_material("body")
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.material_index = 0


def make_model(obj, name, seed, lift, cap, budget, markers=None, tex=TEX, soot=()):
    """Unwrap, paint, mask, LOD1 and export one model to assets/models/<name>.glb (LOD0, LOD1 and, for the truck
    family, empty marker nodes for its named parts under LOD0: {part: Blender position}). Returns (LOD0 tris, LOD1)."""
    print(f"{name}: {common.triangle_count(obj)} triangles at LOD0")
    obj.name = name + "_work"
    unwrap(obj, tex)
    paint_maps(obj, name, seed, lift, tex, soot)
    vertex_masks(obj, lift)
    far = lod1(obj, cap)
    far2 = lod2(far)   # v0.3.7 (F33)
    levels = (obj, far) + ((far2,) if far2 else ())
    for o in levels:
        to_own(o)
        common.triangulate_ngons(o)
    obj.name, far.name = "LOD0", "LOD1"
    if far2:
        far2.name = "LOD2"
    path = os.path.join(common.MODELS, name + ".glb")
    near_t, far_t = common.triangle_count(obj), common.triangle_count(far)
    if near_t > budget[0] or far_t > budget[1]:
        raise ValueError(f"{path}: over budget ({near_t} / {far_t}, budget {budget})")
    empties = []
    for part, at in (markers or {}).items():
        e = bpy.data.objects.new(part, None)
        bpy.context.scene.collection.objects.link(e)
        e.parent = obj
        e.location = Vector(at)
        empties.append(e)
    common.check_own_uvs([obj, far], path)
    common.texel_density([obj], name)
    bpy.ops.object.select_all(action="DESELECT")
    for o in list(levels) + empties:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obj
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=path, export_format="GLB", use_selection=True, export_apply=True, export_yup=True,
        export_normals=True, export_texcoords=True, export_tangents=True, export_materials="EXPORT",
        export_image_format="NONE", export_vertex_color="ACTIVE", export_all_vertex_colors=False,
        export_animations=False, export_skins=False, export_morph=False, export_cameras=False, export_lights=False,
        export_extras=False)
    print(f"  {os.path.basename(path)} LOD0: {near_t}, LOD1: {far_t}{f', LOD2: {common.triangle_count(far2)}' if far2 else ''} triangles; markers {list((markers or {}).keys())}")
    for e in empties:
        bpy.data.objects.remove(e)
    if far2:
        bpy.data.objects.remove(far2)
    obj.name, far.name = name, name + "_far"
    far.hide_render = True
    return near_t, far_t


def write_body(name, height, radius, number=None, painted=True, note=""):
    """<name>.body.json in the crowd format: paint zones "machine" (R coat, G panel, B accent, A band; none plates;
    the accent coloured on both sides). A wreck is never repainted: no paint block."""
    data = {"_": note or f"Written by tools/blender (vehicle_kit). Faces +X, origin on the ground under the middle.",
            "height": height, "radius": radius, "acts": {}, "looks": {}, "glow": [0, 0, 0]}
    if painted:
        data["paint"] = {"zones": "machine", "bare": [0.20, 0.20, 0.21], "rim": [0.42, 0.40, 0.38], "number": number or [0, 0, 0, 0]}
    common.write_json(name + ".body.json", data)


# ---- Render -----------------------------------------------------------------------------------------------------
def plain(name, rgb, rough=0.9):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = lin(rgb) + (1.0,)
    b.inputs["Roughness"].default_value = rough
    return m


def textured(model, colour_attr, scheme=None):
    """A preview of what crowd.frag does with the piece's own maps (from build_ox.py): neutral grey Diffuse times the
    scheme's colours through the paint masks, chips, iron and rubber as they are, dirt and worn edges on top.
    scheme: {zone: sRGB hex}, Registry Issue by default."""
    colours = {z: ZONES[z][2] for z in ("plates", "coat", "panel", "accent", "band")}
    colours.update(scheme or {})
    folder = common.own_set_dir(model, "body")
    m = bpy.data.materials.new("show_" + model)
    m.use_nodes = True
    nt = m.node_tree
    N, L = nt.nodes, nt.links.new
    bsdf = N.get("Principled BSDF")

    def img(name, colour):
        t = N.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(os.path.join(folder, name + ".png"), check_existing=True)
        t.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"
        t.image.alpha_mode = "CHANNEL_PACKED"
        return t

    def rgb(hexstr=None, value=None):
        node = N.new("ShaderNodeRGB")
        node.outputs[0].default_value = (lin(hexstr) if hexstr else value) + (1.0,)
        return node.outputs[0]

    def mix(a, b, f):
        node = N.new("ShaderNodeMix")
        node.data_type = "RGBA"
        if isinstance(f, float):
            node.inputs[0].default_value = f
        else:
            L(f, node.inputs[0])
        L(a, node.inputs[6])
        L(b, node.inputs[7])
        return node.outputs[2]

    def math_node(op, a, b):
        node = N.new("ShaderNodeMath")
        node.operation = op
        for i, x in enumerate((a, b)):
            if isinstance(x, float):
                node.inputs[i].default_value = x
            else:
                L(x, node.inputs[i])
        return node.outputs[0]

    def ramp(value, lo, hi):
        node = N.new("ShaderNodeMapRange")
        node.interpolation_type = "SMOOTHSTEP"
        L(value, node.inputs["Value"])
        node.inputs["From Min"].default_value, node.inputs["From Max"].default_value = lo, hi
        node.inputs["To Min"].default_value, node.inputs["To Max"].default_value = 1.0, 0.0
        return node.outputs[0]

    D, A, P = img("Diffuse", True), img("arm", False), img("paint", False)
    NM = img("nor_gl", False)
    sp = N.new("ShaderNodeSeparateColor")
    L(P.outputs["Color"], sp.inputs["Color"])
    col = rgb(colours["plates"])
    for zone, src in (("coat", sp.outputs[0]), ("panel", sp.outputs[1]), ("accent", sp.outputs[2]), ("band", P.outputs["Alpha"])):
        col = mix(col, rgb(colours[zone]), src)
    sd = N.new("ShaderNodeSeparateColor")
    L(D.outputs["Color"], sd.inputs["Color"])
    tone = math_node("DIVIDE", sd.outputs[1], 0.2159)
    sc = N.new("ShaderNodeVectorMath")
    sc.operation = "SCALE"
    L(col, sc.inputs[0])
    L(tone, sc.inputs["Scale"])
    w = 0.3 * (0.45 + 1.1 * 0.5)
    under = mix(rgb(value=(0.20, 0.20, 0.21)), rgb(value=(0.42, 0.40, 0.38)), ramp(A.outputs["Alpha"], w * 0.25, w * 0.6))
    coated = mix(sc.outputs[0], under, ramp(A.outputs["Alpha"], w - 0.04, w + 0.04))
    albedo = mix(D.outputs["Color"], coated, D.outputs["Alpha"])
    vc = N.new("ShaderNodeVertexColor")
    vc.layer_name = colour_attr
    sv = N.new("ShaderNodeSeparateColor")
    L(vc.outputs["Color"], sv.inputs["Color"])
    albedo = mix(albedo, rgb(value=(0.16, 0.13, 0.095)), math_node("MULTIPLY", sv.outputs[1], 0.45))
    albedo = mix(albedo, rgb(value=(0.25, 0.245, 0.215)), math_node("MULTIPLY", math_node("SUBTRACT", 1.0, vc.outputs["Alpha"]), 0.6))
    L(albedo, bsdf.inputs["Base Color"])
    sa = N.new("ShaderNodeSeparateColor")
    L(A.outputs["Color"], sa.inputs["Color"])
    L(sa.outputs[1], bsdf.inputs["Roughness"])
    L(sa.outputs[2], bsdf.inputs["Metallic"])
    nmap = N.new("ShaderNodeNormalMap")
    L(NM.outputs["Color"], nmap.inputs["Color"])
    L(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    return m


def import_model(name, scheme=None, models=None):
    """The exported .glb, LOD0 shown, LOD1 hidden, marker empties dropped, the own maps on it. Returns LOD0, its
    origin at the model's (re-parented to nothing, so it can be placed and turned freely)."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(models or common.MODELS, name + ".glb"))
    new = [o for o in bpy.data.objects if o not in before]
    root = None
    for o in new:
        if o.type != "MESH":
            continue
        if o.name.startswith("LOD1"):
            o.hide_render = True
            o.hide_viewport = True
            continue
        if o.name.startswith("LOD0"):
            root = o
        attr = o.data.color_attributes[0].name if o.data.color_attributes else "Col"
        o.data.materials.clear()
        o.data.materials.append(textured(name, attr, scheme))
    for o in new:
        if o.type == "EMPTY":
            bpy.data.objects.remove(o)
    root.rotation_mode = "XYZ"
    root.name = name
    return root


def scene_setup(grey=True, size=400, samples=32):
    """Cycles on the processor. grey: the shape round's neutral grey ground and sky (Q2: later rounds use the approved
    planet look)."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.cycles.denoiser = "OPENIMAGEDENOISE"
    sc.cycles.max_bounces = 4
    sc.render.film_transparent = False
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    world = bpy.data.worlds.new("sky")
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = lin("A3A5A6" if grey else "9AA3A8") + (1.0,)
    bg.inputs["Strength"].default_value = 1.4
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 4.2
    sun.data.angle = math.radians(3)
    sun.rotation_euler = (math.radians(50), 0, math.radians(-35))
    sc.collection.objects.link(sun)
    ground = bpy.data.meshes.new("ground")
    ground.from_pydata([(-size, -size, 0), (size, -size, 0), (size, size, 0), (-size, size, 0)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new("ground", ground)
    ground.materials.append(plain("ground", "77777A" if grey else "5E5446", 0.95))
    sc.collection.objects.link(g)
    return sc


def stand_in_man(at, seated=False, facing=0.0, colour="6B6A62"):
    """A plain 1.85 m figure for scale (the soldier's height, soldier_rifle.body.json). seated: on a bench whose seat
    top is at `at`'s height, knees forward toward `facing` (radians about Z, 0 = +X)."""
    sc = bpy.context.scene
    mesh = bpy.data.meshes.new("man")
    bm = bmesh.new()
    if seated:   # hips on the seat, thighs forward, shins down, back straight, helmet
        parts = (((0.0, 0, 0.32), (0.32, 0.46, 0.64)), ((0.0, 0, 0.78), (0.26, 0.26, 0.24)), ((0.25, 0, 0.07), (0.46, 0.38, 0.14)),
                 ((0.46, 0, -0.22), (0.14, 0.34, 0.45)), ((0.0, 0, 0.92), (0.3, 0.3, 0.06)))
    else:
        parts = (((0, 0, 0.45), (0.25, 0.35, 0.9)), ((0, 0, 1.25), (0.3, 0.5, 0.7)), ((0, 0, 1.7), (0.24, 0.24, 0.22)), ((0, 0, 1.83), (0.3, 0.3, 0.05)))
    for c, s in parts:
        r = bmesh.ops.create_cube(bm, size=1.0)
        for v in r["verts"]:
            v.co = Vector((v.co.x * s[0] + c[0], v.co.y * s[1] + c[1], v.co.z * s[2] + c[2]))
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(bpy.data.materials.get("man_" + colour) or plain("man_" + colour, colour))
    obj = bpy.data.objects.new("man", mesh)
    obj.location = at
    obj.rotation_euler = (0, 0, facing)
    sc.collection.objects.link(obj)
    return obj


def cut_above(obj, z, x_max=1e9):
    """A render-only cut (the model itself has none): removes the faces of `obj` whose middles are above z and behind
    x_max (the tarp's roof and the bows' tops), so a top view shows who sits under them."""
    import bmesh as _bm
    bm = _bm.new()
    bm.from_mesh(obj.data)
    _bm.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z > z and f.calc_center_median().x < x_max], context="FACES")
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def camera(name, loc, target, lens=50.0, ortho=None):
    cam = bpy.data.objects.new(name, bpy.data.cameras.new(name))
    cam.location = loc
    d = Vector(target) - Vector(loc)
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    if ortho:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = ortho
    else:
        cam.data.lens = lens
    cam.data.clip_end = 2000
    bpy.context.scene.collection.objects.link(cam)
    return cam


def rts_camera(name, focus, width=115.0, aspect=16 / 9, toward=(11.5, -9.5)):
    """The game's normal battle view (PlayApp: LineWidth 115 m across; PlayCamera.PitchFor: 46 degrees down;
    OrbitCamera: 18 degrees tall)."""
    pitch = 42 + math.log(width / 70) / math.log(1100 / 70) * 22
    fov = math.radians(18)
    dist = width / 2 / (math.tan(fov / 2) * aspect)
    h = Vector((toward[0], toward[1], 0)).normalized()
    loc = Vector(focus) + h * dist * math.cos(math.radians(pitch)) + Vector((0, 0, dist * math.sin(math.radians(pitch))))
    cam = camera(name, loc, focus)
    cam.data.sensor_fit = "VERTICAL"
    cam.data.sensor_height = 24.0
    cam.data.lens = 12.0 / math.tan(fov / 2)
    print(f"  rts camera: {dist:.0f} m away, {pitch:.1f} degrees down")
    return cam


def zoom_crop(src, dst, box, scale):
    """A nearest-neighbour blow-up of part of a render (what the game's pixels hold, only bigger)."""
    im = bpy.data.images.load(src, check_existing=False)
    w, h = im.size
    px = np.array(im.pixels[:], np.float32).reshape(h, w, 4)[::-1]
    x0, y0, x1, y1 = box
    part = px[y0:y1, x0:x1]
    part = np.repeat(np.repeat(part, scale, 0), scale, 1)
    srgb = np.where(part[..., :3] <= 0.0031308, part[..., :3] * 12.92, 1.055 * np.power(np.clip(part[..., :3], 0, 1), 1 / 2.4) - 0.055) \
        if im.colorspace_settings.name != "sRGB" else part[..., :3]
    out = np.concatenate([srgb, np.ones(part.shape[:2] + (1,), np.float32)], -1)
    write_rgba(dst, np.clip(out * 255 + 0.5, 0, 255).astype(np.uint8))
    bpy.data.images.remove(im)


class Shots:
    """Renders into a round-numbered folder prefix, never over an earlier file (OWNER_LOOP.md: rounds are never
    overwritten)."""

    def __init__(self, folder, prefix, round_no=1):
        """round 0: a working draft into E:/Dirtside-data/blender/previews/b5 (overwritten freely, never shown as a round)."""
        self.draft = round_no == 0
        self.folder, self.prefix, self.made = (DRAFTS if self.draft else folder), prefix, []
        os.makedirs(self.folder, exist_ok=True)

    def path(self, name):
        p = os.path.join(self.folder, self.prefix + name + ".png")
        if os.path.exists(p) and not self.draft:
            raise FileExistsError(f"{p} exists: rounds are never overwritten (OWNER_LOOP.md); use the next round number")
        return p

    def shoot(self, sc, cam, name, size):
        sc.render.resolution_x, sc.render.resolution_y = size
        sc.camera = cam
        sc.render.filepath = self.path(name)
        bpy.ops.render.render(write_still=True)
        print("  rendered", sc.render.filepath)
        self.made.append(sc.render.filepath)
        return sc.render.filepath

    def zoom(self, src, name, box, scale):
        dst = self.path(name)
        zoom_crop(src, dst, box, scale)
        self.made.append(dst)
        return dst


OWNER_LOOP = """# {title}: the owner's approval loop

Rules (copied from the Ox's loop, E:/Dirtside-data/build4-prep/tank-renders/OWNER_LOOP.md):
- Every round is numbered (`{stem}_r1_`, `{stem}_r2_`, ...). A round's files are never overwritten; the scripts refuse to.
- **Only the owner approves.** Agents never call anything approved. The lead shows the owner and writes the owner's
  words and the date under each round.
- Later rounds follow the owner's words only. Round 1 is a shape round on neutral grey ground plus game-camera shots
  (Q2); once the planet look sheet is approved, later rounds are lit with its sky and ash.
- The models are made in Blender by us (`{script}`); exported files live on the art branch `art/b5-vehicles`
  (worktree `E:/Dirtside-data/wt/b5-vehicle-models-art`) and reach the game only after the owner's yes.

"""


def owner_loop(folder, title, stem, script, round_no, lines):
    """Starts OWNER_LOOP.md if missing and adds this round's list (once). Drafts (round 0) add nothing."""
    if round_no == 0:
        return
    path = os.path.join(folder, "OWNER_LOOP.md")
    os.makedirs(folder, exist_ok=True)
    text = open(path, encoding="utf-8").read() if os.path.exists(path) else OWNER_LOOP.format(title=title, stem=stem, script=script)
    head = f"## Round {round_no}: {lines[0]}"
    if head not in text:
        text += "\n" + head + "\n" + "\n".join(lines[1:]) + "\n\n**The owner's words:** (the lead writes them here)\n"
        with open(path, "w", encoding="utf-8") as fh:
            fh.write(text)
    print("  owner loop:", path)
