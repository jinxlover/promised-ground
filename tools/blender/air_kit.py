"""Shared helpers for the aircraft (v0.3.10): build_air.py builds the Sparrow, the Billygoat and the Lifter Mach 1 with them.

It stands on vehicle_kit.Piece (the same axes: Blender metres, X the front, Y the craft's left, Z up; the game gets X front, Y up, Z right) and adds:
- lofts, wings, turned shapes, rings, boolean cuts with a lined inside (wells, bays, cabins, windows), bevelled edges and area-weighted normals;
- one picture atlas a craft: every moving piece is unwrapped together with the hull and wears the hull's own set ("own.body" on the hull, "own.body@<craft>_hull" on a
  piece: MeshPass.OwnSetFolder), so a whole craft is one texture set;
- a painter that works in metres on the model: plate seams, rivets along every plate's edge, dents, worn edges and leading edges, oil drawn back along the airflow, soot
  from the engines, baked corner shade; Diffuse, nor_gl and arm at 2048, paint at 1024 (the crowd's paint masks are one array of 1024);
- three levels of detail a piece, and the show material for our own renders (what crowd.frag does with the maps, in Registry Issue colours).

The maps' meaning is crowd.frag's: Diffuse rgb is neutral grey (sRGB 128 = as the paint) where alpha is 1 (painted), real colour where alpha is 0; arm = corner shade,
roughness, metal, chip order; paint = coat, panel, accent, band (none: plates).
"""
import math
import os
import re
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import common  # noqa: E402
import vehicle_kit as vk  # noqa: E402

game = vk.game
TEX = 2048
KEEP = 0.945          # the unwrap fills the square up to here; the swatches stand in the strip to the right

# name: (paint channel or None, painted, albedo sRGB when not painted, roughness, metal)
ZONES = {
    "plates": (None, True, None, 0.50, 0.0), "coat": (0, True, None, 0.62, 0.0), "panel": (1, True, None, 0.50, 0.0), "accent": (2, True, None, 0.50, 0.0),
    "band": (3, True, None, 0.52, 0.0),
    "iron": (None, False, (66, 65, 64), 0.50, 0.75), "steel": (None, False, (142, 141, 138), 0.30, 0.95), "hot": (None, False, (74, 60, 52), 0.55, 0.80),
    "rubber": (None, False, (30, 29, 28), 0.88, 0.0), "glass": (None, False, (22, 28, 30), 0.06, 0.0), "dark": (None, False, (11, 11, 12), 0.60, 0.1),
    "bone": (None, False, (150, 143, 124), 0.62, 0.0), "canvas": (None, False, (98, 88, 68), 0.94, 0.0), "wood": (None, False, (104, 80, 54), 0.80, 0.0),
    "rope": (None, False, (138, 116, 82), 0.95, 0.0), "brass": (None, False, (170, 134, 62), 0.36, 0.90), "ember": (None, False, (236, 108, 30), 0.80, 0.0),
    "white": (None, False, (206, 200, 186), 0.60, 0.0), "orange": (None, False, (226, 118, 44), 0.55, 0.0), "tar": (None, False, (26, 24, 22), 0.30, 0.0),
    "olive": (None, False, (84, 82, 60), 0.55, 0.1), "ash": (None, False, (92, 88, 82), 0.95, 0.0),
    "black": (None, False, (50, 48, 46), 0.50, 0.0),     # black paint no scheme changes: the bombs
}
NAMES = list(ZONES)
SCHEME = {"plates": "302E2B", "coat": "4A4845", "panel": "CEC7BC", "accent": "E87C2F", "band": "CEC7BC"}
UNDER, PALE = np.array((0.20, 0.20, 0.21), np.float32), np.array((0.42, 0.40, 0.38), np.float32)   # crowd.frag: bare, rim
GROUPS = [None]       # plate layouts (seams and rivets): index 0 is none


def group(**how):
    """A plate layout for the painter: kind "hull" (xs: seams across, zs: seams along the sides, ys: along the top and bottom), "wing" (ys across the span, xs along it), "ring"
    (at: centre, n: seams round, zs: hoops, height from the centre) or "spin" (at, about X: n seams round, xs hoops)."""
    GROUPS.append(how)
    return len(GROUPS) - 1


AXES = {"x": Vector((1, 0, 0)), "y": Vector((0, 1, 0)), "z": Vector((0, 0, 1))}


# ---- Shapes -----------------------------------------------------------------------------------------------------
class Part(vk.Piece):
    def __init__(self, name, grp=0):
        super().__init__(name)
        self.uv = self.bm.loops.layers.uv.new("UVMap")          # only what lays out its own picture (a fan's ring) writes here; the rest is unwrapped later
        self.rolled = self.bm.faces.layers.int.new("strip")
        self.layer = self.bm.faces.layers.int.new("grp")
        self.now = grp

    def group(self, grp):
        """Faces made from here on belong to another plate layout."""
        self._tag()
        self.now = grp
        return self

    def _tag(self):
        for f in self.bm.faces:
            if f[self.layer] == 0:
                f[self.layer] = self.now + 1

    def mark_cut(self, fs, normal):
        pass   # the painter wears the edges

    def skin(self, rings, mats, kind="z", caps=(None, None), closed=False):
        """Rings of vertices (a list may repeat one vertex: a point), joined one to the next; mats(i, k) the zone of each face."""
        made = []
        n = len(rings[0])
        for i in range(len(rings) if closed else len(rings) - 1):
            j = (i + 1) % len(rings)
            for k in range(n):
                u = []
                for v in (rings[i][k], rings[i][(k + 1) % n], rings[j][(k + 1) % n], rings[j][k]):
                    if not any(v is w or (v.co - w.co).length < 1e-6 for w in u):
                        u.append(v)
                if len(u) < 3:
                    continue
                f = self.bm.faces.new(u)
                f.material_index = self.mat(mats(i, k), kind)
                made.append(f)
        for r, zone in zip((rings[0], rings[-1]), caps):
            if zone:
                f = self.bm.faces.new(r)
                f.material_index = self.mat(zone, kind)
                made.append(f)
        bmesh.ops.recalc_face_normals(self.bm, faces=made)
        return made

    def loft(self, rings, zone, kind="z", caps=True, zones=None):
        """Rings of points. zones(i, k): the zone of strip k between ring i and i + 1 (None: the usual)."""
        vs = [[self.bm.verts.new(Vector(c)) for c in r] for r in rings]
        return self.skin(vs, lambda i, k: (zones and zones(i, k)) or zone, kind, (zone, zone) if caps else (None, None))

    def lathe(self, at, axis, outline, seg=24, kind="z", a0=0.0, closed=False):
        """outline: [(r, a, zone)] along the axis from at; each point's zone is the strip that follows it. closed: the last joins the first (a ring)."""
        c = Vector(at)
        ax = AXES[axis] if isinstance(axis, str) else Vector(axis).normalized()
        a = Vector((0, 0, 1)) if abs(ax.z) < 0.9 else Vector((1, 0, 0))
        a = (a - ax * a.dot(ax)).normalized()
        b = ax.cross(a)
        rings = []
        for r, s, _ in outline:
            if r < 1e-5:
                rings.append([self.bm.verts.new(c + ax * s)] * seg)
            else:
                rings.append([self.bm.verts.new(c + ax * s + (a * math.cos(a0 + 2 * math.pi * k / seg) + b * math.sin(a0 + 2 * math.pi * k / seg)) * r) for k in range(seg)])
        return self.skin(rings, lambda i, k: outline[i][2], kind, closed=closed)

    def arc_plate(self, at, axis, r, a0, a1, s0, s1, thick, zone, kind="z", seg=8, up=(0, 0, 1)):
        """A bent plate lying on a round: from angle a0 to a1 (degrees from up) about the axis, from s0 to s1 along it."""
        c, ax, u = Vector(at), Vector(axis).normalized(), Vector(up).normalized()
        b = ax.cross(u)
        rings = []
        for k in range(seg + 1):
            t = math.radians(a0 + (a1 - a0) * k / seg)
            d = u * math.cos(t) + b * math.sin(t)
            rings.append([c + ax * s0 + d * r, c + ax * s1 + d * r, c + ax * s1 + d * (r + thick), c + ax * s0 + d * (r + thick)])
        return self.loft(rings, zone, kind)

    def rod(self, a, b, r, zone="iron", kind="s", seg=8, r2=None):
        """A round bar from a to b."""
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        x = d.orthogonal().normalized()
        y = d.cross(x)
        r2 = r if r2 is None else r2
        return self.loft([[p + (x * math.cos(2 * math.pi * k / seg) + y * math.sin(2 * math.pi * k / seg)) * q for k in range(seg)] for p, q in ((a, r), (b, r2))], zone, kind)

    def strip(self, a, b, normal, thick, width, zone, kind="z"):
        """A flat strip from a to b, width across, lying on the plate with this normal."""
        a, b, n = Vector(a), Vector(b), Vector(normal).normalized()
        t = (b - a).normalized()
        n = (n - t * n.dot(t)).normalized()
        m = Matrix((t, n.cross(t), n)).transposed()
        return self.box((a + b) / 2 + n * thick / 2, ((b - a).length, width, thick), zone, kind, m)

    def bolts(self, a, b, normal, n, zone="iron", r=0.016, high=0.012):
        """A row of round bolt heads."""
        a, b, nn = Vector(a), Vector(b), Vector(normal).normalized()
        for k in range(n):
            p = a + (b - a) * ((k + 0.5) / n)
            self.rod(p - nn * 0.004, p + nn * high, r, zone, "d", 6, r * 0.75)

    def finish(self):
        self._tag()
        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        for key in self.keys:
            mesh.materials.append(bpy.data.materials.get(key) or bpy.data.materials.new(key))
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def eight(x, w, zb, zt, cb, ct, y=0.0, lean=1.0):
    """An eight-sided section across X: half width w, bottom zb, top zt, the corners cut by cb below and ct above (lean: how far in for each down)."""
    p = [(w, zb + cb), (w, zt - ct), (w - ct * lean, zt), (-w + ct * lean, zt), (-w, zt - ct), (-w, zb + cb), (-w + cb * lean, zb), (w - cb * lean, zb)]
    return [(x, y + a, b) for a, b in p]


def apply_mod(obj, kind, name="m", **how):
    m = obj.modifiers.new(name, kind)
    for k, v in how.items():
        setattr(m, k, v)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=m.name)
    return obj


def cut(obj, cutters):
    """Cuts solids out of a closed shell; the new inside faces keep the cutter's zone and layout. cutters: Parts."""
    obj = obj.finish() if isinstance(obj, Part) else obj
    for c in cutters:
        o = c.finish()
        apply_mod(obj, "BOOLEAN", object=o, operation="DIFFERENCE", solver="EXACT", material_mode="TRANSFER")
        bpy.data.objects.remove(o)
    bm = bmesh.new()   # small faces with holes in them are cut into triangles now: after the chamfer they can no longer be cut rightly
    bm.from_mesh(obj.data)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 6 and f.calc_area() < 0.15], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    bm.to_mesh(obj.data)
    bm.free()
    return outward(obj)


def outward(obj):
    """Every face of a closed shell looks out."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    return obj


def half(obj):
    """Keeps the left half of a shell that is the same on both sides: the right is its twin."""
    obj = obj.finish() if isinstance(obj, Part) else obj
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-5, plane_co=(0, 0, 0), plane_no=(0, 1, 0), clear_inner=True)
    bm.to_mesh(obj.data)
    bm.free()
    return twin(obj)


def edges(obj, width=0.012, angle=28.0, segments=1):
    """Every hard edge of a shell gets a small chamfer: what catches the light."""
    obj = obj.finish() if isinstance(obj, Part) else obj
    return outward(apply_mod(obj, "BEVEL", width=width, segments=segments, limit_method="ANGLE", angle_limit=math.radians(angle), use_clamp_overlap=True, loop_slide=True))


def join(objs, name):
    objs = [o.finish() if isinstance(o, Part) else o for o in objs]
    if len(objs) > 1:
        return vk.join(objs, name)
    objs[0].name = objs[0].data.name = name
    return objs[0]


def move(obj, m):
    obj.data.transform(m)
    if m.determinant() < 0:
        obj.data.flip_normals()
    obj.data.update()
    return obj


def copy_of(obj, name, m=None):
    o = obj.copy()
    o.data = obj.data.copy()
    o.name = name
    bpy.context.scene.collection.objects.link(o)
    return move(o, m) if m is not None else o


def mirrored(obj, name):
    """A copy on the other side (Y turned over)."""
    return copy_of(obj, name, Matrix.Scale(-1, 4, (0, 1, 0)))


def tris(obj):
    return common.triangle_count(obj)


DIRS = [Vector(v).normalized() for v in ((0.3, 0.2, 1), (-0.8, 0.3, 0.6), (0.5, -0.9, 0.4), (0.9, 0.5, 0.3), (-0.3, -0.6, 0.8), (0.1, 0.95, 0.25), (-0.95, -0.2, 0.2))]


def cull_hidden(obj):
    """Takes out faces buried inside other solids of the same piece, or lying flat against another plate: nobody sees them, and they cost triangles and picture."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.normal_update()
    tree = BVHTree.FromBMesh(bm)
    gone, keep = [], bm.faces.layers.int.get("skin")
    for f in bm.faces:
        n = f.normal
        if n.length < 0.5 or keep and f[keep]:   # "skin": what is under plates that the far level leaves out
            continue
        a = n.orthogonal().normalized()
        b = n.cross(a)
        mid = f.calc_center_median()
        if max(abs((v.co - mid).dot(n)) for v in f.verts) > 0.002:
            continue   # a bent face: its middle isn't on its skin
        inside = True
        for p in [mid] + [mid.lerp(v.co, 0.9) for v in f.verts]:
            hits = 0
            for d in DIRS[:5]:
                w = a * d.x + b * d.y + n * d.z
                h = tree.ray_cast(p + n * 0.0015, w, 60)
                if h[0] is not None and (h[1].dot(w) > 0 or h[3] < 0.10):
                    hits += 1
            if hits < 4:
                inside = False
                break
        if inside:
            gone.append(f)
    k = len(gone)
    bmesh.ops.delete(bm, geom=gone, context="FACES")
    bm.to_mesh(obj.data)
    bm.free()
    return k


# ---- Numbers made of noise --------------------------------------------------------------------------------------
_RNG = np.random.default_rng(77)
_PERM = _RNG.permutation(512).astype(np.int32)
_VAL = _RNG.random(512).astype(np.float32)


def vnoise(p):
    i = np.floor(p).astype(np.int32)
    f = (p - i).astype(np.float32)
    f = f * f * (3 - 2 * f)
    x, y, z = i[:, 0], i[:, 1], i[:, 2]
    out = np.zeros(len(p), np.float32)
    for dx in (0, 1):
        wx = f[:, 0] if dx else 1 - f[:, 0]
        hx = _PERM[(x + dx) & 511]
        for dy in (0, 1):
            wy = wx * (f[:, 1] if dy else 1 - f[:, 1])
            hy = _PERM[(hx + y + dy) & 511]
            for dz in (0, 1):
                out += wy * (f[:, 2] if dz else 1 - f[:, 2]) * _VAL[_PERM[(hy + z + dz) & 511]]
    return out


def fbm(p, octaves=4, gain=0.55):
    out, amp, total = np.zeros(len(p), np.float32), 1.0, 0.0
    for k in range(octaves):
        out += amp * vnoise(p * (2.03 ** k) + 17.3 * k)
        total += amp
        amp *= gain
    return out / total


def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def to_srgb(x):
    x = np.clip(x, 0, 1)
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(x, 1 / 2.4) - 0.055)


def to_lin(x):
    return np.where(x <= 0.04045, x / 12.92, ((x + 0.055) / 1.055) ** 2.4)


def rgb(r, g, b):
    return to_lin(np.array((r, g, b), np.float32) / 255).astype(np.float32)


# ---- The atlas --------------------------------------------------------------------------------------------------
def swatch_box(zone):
    """u0, v0, u1, v1 of a zone's swatch, in the strip on the right."""
    j = NAMES.index(zone)
    h = 1.0 / len(NAMES)
    return KEEP + 0.008, j * h + 0.004, 0.998, (j + 1) * h - 0.004


LESS = {"bone": 0.60, "dark": 0.45, "glass": 0.6, "ember": 2.2}   # what is seen little gets a smaller share of the picture


def shrink_islands(obj, less=None, share=None):
    """Islands of the insides are made smaller before the packing; each face keeps its share in the attribute "fine" for the painter. share(piece, middle, normal, zone): a
    craft's own say in how much of the picture a face gets (1: as the rest)."""
    less = dict(LESS, **(less or {}))
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.faces.ensure_lookup_table()
    uv = bm.loops.layers.uv.active
    fine = bm.faces.layers.float.new("fine")
    pid = bm.faces.layers.int.get("piece")
    bm.normal_update()
    names = [m.name.split(".", 1) for m in mesh.materials]
    seen = set()
    for f in bm.faces:
        f[fine] = 1.0
    for f in bm.faces:
        if f.index in seen or names[f.material_index][0] != "z":
            continue
        stack, island = [f], []
        seen.add(f.index)
        while stack:
            g = stack.pop()
            island.append(g)
            for lp in g.loops:
                o = lp.link_loop_radial_next
                h = o.face
                if h.index in seen or names[h.material_index][0] != "z":
                    continue
                if (lp[uv].uv - o.link_loop_next[uv].uv).length < 1e-5 and (lp.link_loop_next[uv].uv - o[uv].uv).length < 1e-5:
                    seen.add(h.index)
                    stack.append(h)
        area = sum(g.calc_area() for g in island)
        k = sum(g.calc_area() * less.get(names[g.material_index][1], 1.0) * (share(g[pid] if pid else 0, g.calc_center_median(), g.normal, names[g.material_index][1]) if share else 1.0)
                for g in island) / area if area > 1e-7 else 1.0
        if abs(k - 1) > 0.02:
            pts = [lp[uv].uv.copy() for g in island for lp in g.loops]
            c = sum(pts, Vector((0, 0))) / len(pts)
            for g in island:
                for lp in g.loops:
                    lp[uv].uv = c + (lp[uv].uv - c) * k
        for g in island:
            g[fine] = k
    bm.to_mesh(mesh)
    bm.free()


def small_to_swatch(obj, least=0.07):
    """Solids of less than this much skin (m2) of one unpainted stuff share its swatch: they would take more margin than picture."""
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.faces.ensure_lookup_table()
    keys = [m.name for m in mesh.materials]
    seen = set()
    for f in bm.faces:
        if f.index in seen:
            continue
        stack, solid = [f], []
        seen.add(f.index)
        while stack:
            g = stack.pop()
            solid.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen:
                        seen.add(h.index)
                        stack.append(h)
        if sum(g.calc_area() for g in solid) > least:
            continue
        for g in solid:
            kind, zone = keys[g.material_index].split(".", 1)
            if kind == "z" and not ZONES[zone][1] and zone not in ("glass", "ember"):
                want = "s." + zone
                if want not in keys:
                    keys.append(want)
                    mesh.materials.append(bpy.data.materials.get(want) or bpy.data.materials.new(want))
                g.material_index = keys.index(want)
    bm.to_mesh(mesh)
    bm.free()


def fold_slivers(obj, thin=0.026, tiny=3e-4):
    """The chamfers are a texel wide: by themselves each would cost a margin round it. They are laid along the edge of the plate they belong to, inside its margin, so the plates
    get the picture."""
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    uv = bm.loops.layers.uv.active
    names = [m.name for m in mesh.materials]

    def narrow(f):
        a = f.calc_area()
        return names[f.material_index].startswith("z.") and (a < tiny or a / max(e.calc_length() for e in f.edges) < thin)
    todo = {f for f in bm.faces if narrow(f)}
    for _ in range(5):
        done = []
        for f in todo:
            best, along = None, 0.5 * max(e.calc_length() for e in f.edges)   # by its long side, never by its end
            for lp in f.loops:
                if lp.edge.calc_length() < along:
                    continue
                for o in lp.edge.link_loops:
                    if o.face is not f and o.face not in todo and o.face.material_index == f.material_index and (best is None or lp.edge.calc_length() > best[0].edge.calc_length()):
                        best = (lp, o)
            if best is None:
                continue
            lp, o = best
            p, q = o[uv].uv.copy(), o.link_loop_next[uv].uv.copy()
            a, b = o.vert.co, o.link_loop_next.vert.co
            long = (b - a).length
            if long < 1e-7 or (q - p).length < 1e-9:
                continue
            k = (q - p).length / long
            t, side = (q - p) / (q - p).length, None
            side = Vector((t.y, -t.x))           # out of the plate: its loops run round it the other way
            mid = sum((x[uv].uv for x in o.face.loops), Vector((0, 0))) / len(o.face.loops)
            if (mid - p).dot(side) > 0:
                side = -side
            d = (b - a) / long
            new = []
            for x in f.loops:
                r = x.vert.co - a
                s = r.dot(d)
                new.append((x, p + t * (s * k) + side * ((r - d * s).length * k)))
            done.append((f, new))
        if not done:
            break
        for f, new in done:
            for x, v in new:
                x[uv].uv = v
            todo.discard(f)
    bm.to_mesh(mesh)
    bm.free()


def unwrap(obj, tex, less=None, share=None):
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    unique = {i for i, m in enumerate(mesh.materials) if m.name.startswith("z.")}
    laid = np.zeros(len(mesh.polygons), np.int32)   # rings are laid out where they are made
    if "strip" in mesh.attributes:
        mesh.attributes["strip"].data.foreach_get("value", laid)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    for p in mesh.polygons:
        p.select = p.material_index in unique and not laid[p.index]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.context.tool_settings.mesh_select_mode = (False, False, True)
    margin = 4 / tex
    bpy.ops.uv.smart_project(angle_limit=math.radians(52), island_margin=margin, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    fold_slivers(obj)
    for p in mesh.polygons:
        p.select = p.material_index in unique
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT")
    shrink_islands(obj, less, share)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, rotate_method="AXIS_ALIGNED", margin_method="FRACTION", margin=margin, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = mesh.uv_layers.active.data
    co = [v.co.copy() for v in mesh.vertices]
    for p in mesh.polygons:
        kind, zone = mesh.materials[p.material_index].name.split(".", 1)
        if kind == "z":
            for li in p.loop_indices:
                uv[li].uv = uv[li].uv * KEEP
        else:
            u0, v0, u1, v1 = swatch_box(zone)
            cu, cv, hu, hv = (u0 + u1) / 2, (v0 + v1) / 2, (u1 - u0) * 0.42, (v1 - v0) * 0.42
            for li in p.loop_indices:
                a, b = common.box_uv(co[mesh.loops[li].vertex_index], p.normal, 1.0)
                uv[li].uv = (cu + hu * math.sin(a * 2.1 + b), cv + hv * math.sin(b * 1.7 - a))


def bake_shade(obj, tex, twin=None):
    """The corner shade (Cycles, on the processor), each piece by itself: they are moved far apart first, so a closed door leaves no shadow on what it closes."""
    size = tex // 2
    mesh = obj.data
    at = np.zeros(len(mesh.vertices) * 3, np.float32)
    mesh.vertices.foreach_get("co", at)
    far = at.reshape(-1, 3).copy()
    pid = np.zeros(len(mesh.polygons), np.int32)
    mesh.attributes["piece"].data.foreach_get("value", pid)
    of = np.zeros(len(far), np.int32)
    for p in mesh.polygons:
        of[list(p.vertices)] = pid[p.index]
    far[:, 2] += 200.0 * of
    mesh.vertices.foreach_set("co", far.ravel())
    mesh.update()
    img = bpy.data.images.new("shade", size, size, alpha=False, float_buffer=False)
    img.colorspace_settings.name = "Non-Color"
    img.generated_color = (1, 1, 1, 1)
    for m in mesh.materials:
        m.use_nodes = True
        t = m.node_tree.nodes.get("bake") or m.node_tree.nodes.new("ShaderNodeTexImage")
        t.name = "bake"
        t.image = img
        m.node_tree.nodes.active = t
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 20
    sc.cycles.use_denoising = False
    if sc.world is None:
        sc.world = bpy.data.worlds.new("w")
    sc.world.light_settings.distance = 1.4
    sc.render.bake.margin = 6
    sc.render.bake.use_clear = False
    other = None
    if twin is not None and twin.any():   # the far side's twins stand in their places while the shade is baked
        other = keep_faces(copy_of(obj, "twins"), lambda j, _: twin[j] > 0)
        move(other, Matrix.Scale(-1, 4, (0, 1, 0)))
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.bake(type="AO")
    if other:
        bpy.data.objects.remove(other)
    px = np.empty(size * size * 4, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(size, size, 4)[::-1, :, 0]
    bpy.data.images.remove(img)
    mesh.vertices.foreach_set("co", at)
    mesh.update()
    for _ in range(2):   # two small blurs take the grain out, then up to full size
        px = (px * 4 + np.roll(px, 1, 0) + np.roll(px, -1, 0) + np.roll(px, 1, 1) + np.roll(px, -1, 1)) / 8
    return np.repeat(np.repeat(px, 2, 0), 2, 1)


def raster(obj, tex):
    """What lies under every texel of the unwrapped faces: place, normal, zone, layout, the nearest hard edge of its plate (how far, how far along it), the nearest inner
    corner; and the metres of one texel."""
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.faces.ensure_lookup_table()
    bm.normal_update()
    grp = np.zeros(len(mesh.polygons), np.int32)
    mesh.attributes["grp"].data.foreach_get("value", grp)
    grp = np.maximum(grp - 1, 0)
    hard, inner = {}, {}
    for f in bm.faces:
        h, i = [], []
        for e in f.edges:
            seg = (np.array(e.verts[0].co, np.float32), np.array(e.verts[1].co, np.float32))
            if len(e.link_faces) == 2:
                if e.calc_face_angle(0.0) < math.radians(33):
                    continue
                (h if e.is_convex else i).append(seg)
        hard[f.index], inner[f.index] = h, i
    bm.free()
    mesh.calc_loop_triangles()
    uv = np.zeros(len(mesh.loops) * 2, np.float32)
    mesh.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    co = np.zeros(len(mesh.vertices) * 3, np.float32)
    mesh.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    names = [m.name.split(".", 1) for m in mesh.materials]
    H = W = tex
    out = {"xyz": np.zeros((H, W, 3), np.float32), "n": np.zeros((H, W, 3), np.float32), "zone": np.full((H, W), -1, np.int16), "grp": np.zeros((H, W), np.int16),
           "edge": np.full((H, W), 9.0, np.float32), "along": np.zeros((H, W), np.float32), "inner": np.full((H, W), 9.0, np.float32), "size": np.zeros((H, W), np.float32),
           "poly": np.zeros((H, W), np.int32), "fine": np.ones((H, W), np.float32)}
    share = np.ones(len(mesh.polygons), np.float32)
    mesh.attributes["fine"].data.foreach_get("value", share)
    a3 = a2 = 0.0
    owner = np.full((H, W), -9.0, np.float32)

    def near(p, segs):
        best, where = np.full(len(p), 9.0, np.float32), np.zeros(len(p), np.float32)
        for a, b in segs:
            d = b - a
            ln = float(np.linalg.norm(d)) + 1e-9
            t = np.clip(((p - a) @ d) / (ln * ln), 0, 1)
            dist = np.linalg.norm(p - (a + t[:, None] * d), axis=1)
            m = dist < best
            best[m], where[m] = dist[m], (t[m] - 0.5) * ln
        return best, where
    for tri in mesh.loop_triangles:
        kind, zone = names[tri.material_index]
        if kind != "z":
            continue
        q = uv[list(tri.loops)]
        pts = np.stack([q[:, 0] * W - 0.5, (1 - q[:, 1]) * H - 0.5], -1)
        c3 = co[list(tri.vertices)]
        (ax, ay), (bx, by), (cx, cy) = pts
        d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        a2 += abs(d) / 2 / share[tri.polygon_index] ** 2
        a3 += tri.area
        if abs(d) < 1e-4:   # a chamfer laid flat along its plate's edge may have no width left
            continue
        x0, y0 = np.floor(pts.min(0)).astype(int) - 1
        x1, y1 = np.ceil(pts.max(0)).astype(int) + 1
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, W - 1), min(y1, H - 1)
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        l1 = ((by - cy) * (xs - cx) + (cx - bx) * (ys - cy)) / d
        l2 = ((cy - ay) * (xs - cx) + (ax - cx) * (ys - cy)) / d
        l3 = 1 - l1 - l2
        e = 0.75 * max(np.hypot(bx - ax, by - ay), np.hypot(cx - bx, cy - by), np.hypot(ax - cx, ay - cy)) / abs(d)   # about a texel over the edge
        deep = np.minimum(np.minimum(l1, l2), l3).clip(max=0)   # a texel on an edge goes to the face it lies in, not to the last one drawn
        ok = (deep >= -e) & (deep / e > owner[y0:y1 + 1, x0:x1 + 1])
        if not ok.any():
            continue
        yy, xx = ys[ok], xs[ok]
        owner[yy, xx] = (deep / e)[ok]
        w = np.clip(np.stack([l1[ok], l2[ok], l3[ok]], -1), -0.5, 1.5)
        p = ((w / w.sum(-1, keepdims=True)) @ c3).astype(np.float32)
        pi = tri.polygon_index
        out["xyz"][yy, xx] = p
        out["n"][yy, xx] = np.array(mesh.polygons[pi].normal, np.float32)
        out["zone"][yy, xx] = NAMES.index(zone)
        out["grp"][yy, xx] = grp[pi]
        out["poly"][yy, xx] = pi
        out["fine"][yy, xx] = share[pi]
        out["size"][yy, xx] = mesh.polygons[pi].area
        out["edge"][yy, xx], out["along"][yy, xx] = near(p, hard[pi])
        out["inner"][yy, xx] = near(p, inner[pi])[0]
    return out, math.sqrt(a3 / max(a2, 1e-9))


def lines_at(v, places):
    """Distance to the nearest of these numbers."""
    if places is None or len(places) == 0:
        return np.full(len(v), 9.0, np.float32)
    return np.min(np.abs(v[:, None] - np.array(places, np.float32)[None, :]), axis=1)


def cells(g, p, n):
    """A number for the plate each point lies on (between the seams), so that no two plates are quite the same."""
    flat = np.abs(n[:, 2]) > np.abs(n[:, 1])
    turn = (n[:, 2] > 0).astype(np.int32) + 2 * (n[:, 1] > 0)
    if g["kind"] == "hull":
        a = np.searchsorted(np.sort(g.get("xs") or [0.0]), p[:, 0])
        b = np.where(flat, 9, np.searchsorted(np.sort(g.get("zs") or [0.0]), p[:, 2]))
    elif g["kind"] == "wing":
        a, b = np.searchsorted(np.sort(g["ys"]), np.abs(p[:, 1])), np.searchsorted(np.sort(g["xs"]), p[:, 0])
    else:
        q = p - np.array(g["at"], np.float32)
        u, w, s = (q[:, 0], q[:, 1], q[:, 2]) if g["kind"] == "ring" else (q[:, 1], q[:, 2], q[:, 0])
        a, b = np.round(np.arctan2(w, u) / (2 * math.pi / g["n"]) + 0.5).astype(np.int32) + 20, np.searchsorted(np.sort(g.get("zs") or g.get("xs") or [0.0]), s)
    return (a * 37 + b * 101 + turn * 211 + (p[:, 1] > 0) * 53) % 997


def plating(g, p, n):
    """A plate layout at the points: how far from the nearest seam, and how far along it, for two families of seams."""
    ax, ay, az = np.abs(n[:, 0]), np.abs(n[:, 1]), np.abs(n[:, 2])
    if g["kind"] == "hull":
        side = ay > az
        one = np.where(ax < 0.8, lines_at(p[:, 0], g.get("xs")), 9.0)
        two = np.where(ax > 0.8, 9.0, np.where(side, lines_at(p[:, 2], g.get("zs")), lines_at(np.abs(p[:, 1]), g.get("ys"))))
        return (one, np.where(side, p[:, 2], p[:, 1])), (two, p[:, 0])
    if g["kind"] == "wing":
        flat = az > 0.4
        return (np.where(flat, lines_at(np.abs(p[:, 1]), g.get("ys")), 9.0), p[:, 0]), (np.where(flat, lines_at(p[:, 0], g.get("xs")), 9.0), p[:, 1])
    q = p - np.array(g["at"], np.float32)
    u, w, s = (q[:, 0], q[:, 1], q[:, 2]) if g["kind"] == "ring" else (q[:, 1], q[:, 2], q[:, 0])
    r = np.hypot(u, w)
    a = np.arctan2(w, u)
    step = 2 * math.pi / g["n"]
    off = (a / step - np.round(a / step)) * step
    return (np.abs(off) * r, s + r * 0.6), (lines_at(s, g.get("zs") or g.get("xs")), a * r)


def paint(obj, model, how, tex=TEX, seed=5):
    """The maps. how: soot [(from, to, r0, r1, strength)], decals [(zone, test(xyz, n) -> mask)], burnt, leading (wear on faces looking ahead), shade (baked), flow (True: the
    airflow draws the oil back along X; False: it runs down), dust (what the belly wears), glow (the ember cracks in Diffuse's alpha, as round.frag wants),
    burns [(place, the way it faces, radius)]: scorched iron round a hole and black drawn back from it, scrapes and mud: how much of each the belly wears,
    char: how far soot hides rust and the colours of heat too (the ship's craft: black from its fall, the colours left at the black's edge)."""
    L, mpp = raster(obj, tex)
    H = W = tex
    full = L["zone"] >= 0
    yy, xx = np.nonzero(full)
    p, n, zone, grp = L["xyz"][full], L["n"][full], L["zone"][full].copy(), L["grp"][full]
    edge, along, inner, size = L["edge"][full], L["along"][full], L["inner"][full], L["size"][full]
    burnt, shade, N = how.get("burnt", False), how["shade"][full], len(p)
    of = NAMES.index
    for z, test in how.get("decals", []):
        m = test(p, n) & np.isin(zone, [of(q) for q in ("plates", "coat", "panel", "band", "white", "iron", "olive")])
        zone[m] = of(z)
    tab = [ZONES[z] for z in NAMES]
    painted = np.array([t[1] for t in tab])[zone]
    rough = np.array([t[3] for t in tab], np.float32)[zone]
    metal = np.array([t[4] for t in tab], np.float32)[zone]
    albedo = to_lin(np.array([t[2] or (128, 128, 128) for t in tab], np.float32)[zone] / 255)
    big, mid, fine = fbm(p * 1.3 + seed, 3), fbm(p * 7.0 + 31 + seed, 4), fbm(p * 45.0 + 7, 3)
    coats = painted | np.isin(zone, [of(q) for q in ("bone", "white", "orange", "olive", "black")])   # paint over iron
    metalish = coats | np.isin(zone, [of(q) for q in ("iron", "steel", "hot", "brass")])
    h = np.where(coats & (size > 0.05), (fbm(p * 2.6 + 11, 2) - 0.5) * 0.012, 0) * np.clip(edge / 0.08, 0, 1)   # thin plate between its frames is never flat
    clear = zone == of("glass")
    h = h + np.where(clear, 0, np.where(metalish, (fine - 0.5) * 0.0012, (fine - 0.5) * 0.004))
    seam, riv, halo = np.zeros(N, np.float32), np.zeros(N, np.float32), np.zeros(N, np.float32)

    def rivets(dist, run, inset, gap, ok, r=0.0135):
        off = (run / gap - np.round(run / gap)) * gap
        d = np.hypot(dist - inset, off)
        return np.where(ok, 1 - smooth(d, r * 0.55, r * 1.15), 0), np.where(ok, (1 - smooth(d, r, r * 2.1)) * smooth(d, r * 0.7, r * 1.2), 0)
    plate = np.zeros(N, np.int32)
    for g in np.unique(grp):
        if g:
            m = grp == g
            plate[m] = cells(GROUPS[g], p[m], n[m]) + g * 1000
        m = (grp == g) & coats
        if g == 0 or not m.any():
            continue
        for dist, run in plating(GROUPS[g], p[m], n[m]):
            dist = dist.astype(np.float32)
            seam[m] = np.maximum(seam[m], 1 - smooth(dist, 0.003, 0.009))
            a, b = rivets(dist, run, 0.032, 0.085, edge[m] > 0.02)
            riv[m], halo[m] = np.maximum(riv[m], a), np.maximum(halo[m], b)
    if how.get("rivets", True):
        a, b = rivets(edge, along, 0.036, 0.095, coats & (size > 0.035) & (inner > 0.03))
        riv, halo = np.maximum(riv, a), np.maximum(halo, b)
    h = h + riv * 0.0035 - seam * 0.0035
    # wear: at the plates' edges and on what meets the wind, in ragged patches
    lead = np.clip(n[:, 0], 0, 1) ** 2 * how.get("leading", 0.6)
    ragged = np.clip((fbm(p * 11.0 + 3 + seed, 5, 0.65) - 0.28) / 0.44, 0, 1)
    rim = 1 - smooth(edge, 0.002, 0.022 + 0.03 * mid)
    order = np.clip(0.46 + 0.60 * ragged - 0.44 * rim * smooth(big + 0.25 * mid, 0.44, 0.74) - 0.24 * lead - 0.10 * riv - how.get("worn", 0.0), 0.02, 1)
    down = smooth(-n[:, 2], 0.45, 0.92)
    scrape = down * how.get("scrapes", 0.0) * smooth(fbm(p * np.array((1.3, 34.0, 34.0), np.float32) + 21, 3), 0.56, 0.68) * smooth(fbm(p * 1.7 + 60 + seed, 3), 0.46, 0.60)   # long scratches of a belly put down on iron and stone
    order = np.clip(order - 0.42 * scrape, 0.02, 1)
    scorch, trail = np.zeros(N, np.float32), np.zeros(N, np.float32)
    if how.get("burns"):
        soft, streak = fbm(p * 5.0 + 70, 4, 0.6), fbm(p * np.array((1.1, 17.0, 17.0), np.float32) + 33, 3)
    for at, way, r in how.get("burns", []):   # round a hole the paint is burnt off to blued iron, its edge lost in soot; behind it the wind has drawn the black along the skin
        at, way = np.array(at, np.float32), np.array(way, np.float32)
        q = p - at
        off = q @ way
        flat = np.linalg.norm(q - off[:, None] * way, axis=1)
        level = smooth(0.30 - np.abs(off), 0.0, 0.12) * smooth(n @ way, 0.10, 0.45)
        scorch = np.maximum(scorch, level * smooth(1.30 - flat / (1.55 * r) + 1.5 * (soft - 0.5) + 0.5 * (mid - 0.5), 0.0, 0.62))
        back, long = -q[:, 0], 1.0 + 6.5 * r
        lat = np.linalg.norm(np.stack([q[:, 1] * (1 - abs(way[1])), q[:, 2] * (1 - abs(way[2]))], -1), axis=1)
        t = np.clip(back / long, 0, 1)
        wide = r * (0.85 + 0.75 * t)
        body = smooth(1.15 - lat / wide + 0.9 * (streak - 0.5), 0.0, 0.5) * smooth(back, -0.4 * r, 0.3 * r) * (1 - t) ** 0.45 * smooth(n @ way, 0.0, 0.4) * smooth(0.55 - np.abs(off), 0.0, 0.2)
        trail = np.maximum(trail, body * np.clip(0.95 + 1.5 * (streak - 0.45), 0.40, 1))
    # dirt in the corners and seams; oil and wash drawn back along the airflow
    corner = np.maximum(1 - smooth(inner, 0.0, 0.07), 1 - smooth(shade, 0.25, 0.8))
    q = p * np.array((0.55, 15.0, 15.0) if how.get("flow", True) else (13.0, 13.0, 0.7), np.float32)
    oil = smooth(fbm(q + 5, 4, 0.6), 0.52, 0.74) * (0.25 + 0.75 * smooth(big, 0.42, 0.62))
    soot = np.zeros(N, np.float32)
    for a0, b0, r0, r1, k in how.get("soot", []):
        a0, b0 = np.array(a0, np.float32), np.array(b0, np.float32)
        d = b0 - a0
        ln = float(np.linalg.norm(d))
        t = ((p - a0) @ d) / (ln * ln)
        lat = np.linalg.norm(p - (a0 + np.clip(t, 0, 1)[:, None] * d), axis=1)
        r = r0 + (r1 - r0) * np.clip(t, 0, 1)
        s = np.clip(1 - lat / r, 0, 1) ** 0.7 * (1 - 0.65 * np.clip(t, 0, 1))
        soot = np.maximum(soot, s * k * (0.6 + 0.6 * mid))
    soot = np.clip(np.maximum(soot, np.clip(trail, 0, 1) ** 0.6), 0, 1)
    tone = (1 + (mid - 0.5) * 0.34 + (big - 0.5) * 0.30 + (fine - 0.5) * 0.14) * (1 - 0.45 * corner) * (1 - 0.35 * oil) * (1 - 0.75 * seam) * (1 - 0.30 * halo) * (1 - 0.86 * soot)
    tone *= 1 + 0.30 * riv * (1 - soot)
    luck = np.random.default_rng(seed + 9).random(int(plate.max()) + 1)[plate]   # some plates are newer, some have faded
    tone *= np.where(plate > 0, 0.80 + 0.46 * luck ** 1.5, 1)
    scratch = smooth(fbm(p * np.array((2.2, 70.0, 70.0), np.float32) + 8, 2), 0.70, 0.80) * smooth(ragged, 0.55, 0.8)
    tone *= 1 + 0.5 * scratch
    tone *= (0.93 + 0.14 * np.random.default_rng(seed).random(int(L["poly"].max()) + 1))[L["poly"][full]]   # each plate took the paint a little differently
    dust = smooth(-n[:, 2], 0.2, 0.9) * how.get("dust", 0.0) * smooth(mid, 0.35, 0.75)
    tone *= 1 + 0.55 * dust
    rough = np.clip(rough + np.where(plate > 0, (luck - 0.5) * 0.18, 0) - 0.12 * scratch + (mid - 0.5) * 0.34 - 0.20 * oil * (1 - soot) + 0.42 * soot + 0.18 * corner + 0.2 * dust, 0.06, 1)
    colour = albedo * np.clip(tone, 0.06, 2.2)[:, None]
    char = how.get("char", 0.0) * soot
    hot = zone == of("hot")
    if hot.any():   # iron that has been red: straw, violet and blue bands under the soot
        t = (fbm(p * 3.1, 3) * 1.5 + p[:, 0] * 0.9)[hot]
        colour[hot] *= 1 + (np.clip(np.stack([0.75 + 0.5 * np.sin(t * 6.0), 0.75 + 0.3 * np.sin(t * 6.0 + 1.2), 0.8 + 0.5 * np.sin(t * 6.0 + 2.6)], -1), 0.4, 1.4) - 1) * (1 - char[hot])[:, None]
    thick = np.isin(zone, [of(q) for q in ("bone", "white", "orange", "olive", "black")])
    if thick.any():   # paint that no scheme changes: scuffed to iron at the edges and where boots and crates go
        worn = np.clip((0.55 * fbm(p * 8.0 + 3 + seed, 4, 0.5) + 0.45 * fbm(p * 2.2 + 44 + seed, 2) - 0.28) / 0.44, 0, 1)   # rubbed through slowly, not chipped: soft edges
        s = np.where(thick, 1 - smooth(0.62 * worn - 0.34 * rim - 0.14 * smooth(n[:, 2], 0.5, 0.9) + 0.10, 0.0, 0.17), 0)
        colour = colour * (1 - s[:, None]) + rgb(64, 62, 60) * s[:, None]
        rough, metal = rough * (1 - s) + 0.42 * s, metal * (1 - s) + 0.7 * s
    raw = metalish & ~coats   # bare metal: bright at the edges, rust in the corners
    colour = np.where(raw[:, None], colour * (1 + 1.1 * rim * smooth(ragged, 0.3, 0.6))[:, None], colour)
    rust = np.where(raw & (zone != of("steel")) & (zone != of("brass")), smooth(fbm(p * 5 + 50, 4), 0.56, 0.72) * 0.5 * (1 - char), 0)
    colour = colour * (1 - rust[:, None]) + rgb(96, 62, 42) * rust[:, None]
    metal, rough = metal * (1 - 0.8 * rust) * (1 - 0.7 * soot), np.clip(rough + 0.3 * rust, 0, 1)
    if burnt:   # no paint is left: black crust, rust where it burnt hottest, pale ash lying on what looks up
        r1 = smooth(fbm(p * 1.9 + 9, 5, 0.66), 0.49, 0.68)
        r2 = smooth(fbm(p * 8.0 + 2, 4, 0.6), 0.45, 0.62)
        ash = smooth(n[:, 2], 0.3, 0.9) * smooth(fbm(p * 2.7 + 40, 4), 0.46, 0.62)
        base = rgb(27, 25, 24)[None, :] * (0.6 + 0.8 * mid)[:, None]
        red = rgb(82, 55, 41)[None, :] * (0.55 + 0.9 * r2)[:, None]
        colour = base * (1 - r1[:, None] * 0.85) + red * r1[:, None] * 0.85
        colour = colour * (1 - 0.6 * ash[:, None]) + rgb(128, 122, 114) * 0.6 * ash[:, None]
        colour = colour * (1 - 0.55 * corner)[:, None] * (1 - 0.6 * seam)[:, None]
        rough = np.clip(0.80 + 0.18 * r1 + (fine - 0.5) * 0.2, 0.3, 1)
        metal = np.where(metalish, 0.25 * (1 - r1), 0)
        h = h + (r2 - 0.5) * 0.004
        painted = np.zeros(N, bool)
    if clear.any() and not burnt:   # thick glass: dark, clean in the middle, dust packed round its edges
        e = (1 - smooth(edge, 0.0, 0.07)) * mid
        colour[clear] = (albedo * 0.8)[clear] + (rgb(120, 110, 96) * (0.35 * e)[:, None])[clear]
        rough[clear] = (0.05 + 0.10 * mid + 0.5 * e)[clear]
    cover = painted.astype(np.float32)   # how much of a place is still the scheme's paint
    grey = np.clip(tone, 0.08, 3.2)
    lin_rgb = np.where(painted[:, None], 0.2159 * grey[:, None], colour)
    if how.get("mud") and not burnt:   # what the fans and the wheels throw up dries on the underside, thickest in its corners
        wet = fbm(p * np.array((1.6, 2.6, 2.6), np.float32) + 81 + seed, 4, 0.62)
        mud = down * how["mud"] * np.clip(smooth(wet, 0.50, 0.68) * (0.35 + 0.65 * smooth(fine, 0.35, 0.65)) + 0.35 * corner, 0, 1) * (1 - 0.8 * soot) * np.where(clear, 0.3, 1)
        lin_rgb = lin_rgb * (1 - mud[:, None]) + (rgb(122, 112, 99)[None, :] * (0.7 + 0.6 * mid)[:, None]) * mud[:, None]
        cover, rough, metal = cover * (1 - mud), rough * (1 - mud) + 0.95 * mud, metal * (1 - mud)
    if how.get("burns"):
        heat = smooth(scorch, 0.10, 0.45) * (1 - smooth(scorch, 0.55, 0.95))   # straw and blue where it was hot, black in the middle
        iron = rgb(41, 38, 36)[None, :] * (0.55 + 0.9 * mid)[:, None]
        band = np.stack([0.60 + 0.28 * np.sin(6 * scorch + 4 * big), 0.50 + 0.10 * np.sin(6 * scorch + 4 * big + 1.0), 0.52 + 0.20 * np.sin(6 * scorch + 4 * big + 2.8)], -1)
        iron = iron * (1 - 0.55 * heat[:, None]) + to_lin(band * 0.52) * 0.55 * heat[:, None]
        flake = smooth(fbm(p * 26.0 + 5, 3), 0.60, 0.70) * heat   # scales of pale ash where the paint blistered
        iron = iron * (1 - 0.34 * flake[:, None]) + rgb(112, 104, 95) * 0.34 * flake[:, None]
        first, then = smooth(scorch, 0.0, 0.50), smooth(scorch, 0.50, 1.0)   # the paint goes black before it goes: half-covered texels of its neutral grey would stand round the hole as a pale ring
        lin_rgb = lin_rgb * (1 - first[:, None]) + iron * first[:, None]
        cover, rough, metal = cover * (1 - then), rough * (1 - scorch) + (0.72 + 0.2 * flake) * scorch, metal * (1 - scorch) + 0.35 * scorch * (1 - flake)
        h = h + scorch * (fbm(p * 19.0 + 14, 3) - 0.5) * 0.004   # blisters
    ember = zone == of("ember")
    crack = np.where(ember, smooth(np.abs(fbm(p * 11.0, 4) - 0.5), 0.048, 0.0) * smooth(big + 0.5 * mid, 0.55, 0.95), 0)
    if ember.any():
        lin_rgb[ember] = (rgb(44, 38, 35)[None, :] * (0.7 + 0.8 * mid[ember])[:, None]) * (1 - crack[ember])[:, None] + rgb(255, 132, 38) * crack[ember][:, None]
    diffuse, arm, pnt = np.zeros((H, W, 4), np.float32), np.zeros((H, W, 4), np.float32), np.zeros((H, W, 4), np.float32)
    diffuse[yy, xx] = np.concatenate([to_srgb(lin_rgb), cover[:, None]], -1)
    arm[yy, xx] = np.stack([np.clip(shade * 1.02, 0.05, 1), rough, metal, np.where(painted, order, 1)], -1)
    if not burnt:
        for z, t in ZONES.items():
            if t[0] is not None:
                m = zone == of(z)
                pnt[yy[m], xx[m], t[0]] = 1
    light, hm = np.zeros((H, W), np.float32), np.zeros((H, W), np.float32)
    light[yy, xx], hm[yy, xx] = crack, h
    # the swatches: a plain square of each zone with the small grain
    ys, xs = np.mgrid[0:H, 0:W]
    flat = np.stack([xs, ys, np.zeros_like(xs)], -1).astype(np.float32)
    filled = full.copy()
    for z in sorted({m.name.split(".", 1)[1] for m in obj.data.materials if m.name[0] in "sd"}):
        u0, v0, u1, v1 = swatch_box(z)
        sl = (slice(max(int((1 - v1) * H) - 2, 0), min(int((1 - v0) * H) + 2, H)), slice(int(u0 * W) - 4, min(W, int(u1 * W) + 4)))
        shape = (sl[0].stop - sl[0].start, sl[1].stop - sl[1].start)
        f = flat[sl].reshape(-1, 3)
        g, g2 = fbm(f * 0.09 + 3, 4).reshape(shape), fbm(f * 0.35 + 9, 3).reshape(shape)
        ch, pt, alb, ro, me = ZONES[z]
        t = 0.72 + 0.5 * g + 0.2 * g2
        one, none = np.ones(shape), np.zeros(shape)
        if burnt:
            r1 = smooth(g, 0.46, 0.62)[..., None]
            diffuse[sl] = np.concatenate([to_srgb(rgb(27, 25, 24) * t[..., None] * (1 - r1) + rgb(78, 53, 40) * t[..., None] * r1), none[..., None]], -1)
            arm[sl] = np.stack([0.9 * one, 0.86 * one, 0.15 * one, one], -1)
        elif pt:
            c = to_srgb(0.2159 * t)
            diffuse[sl] = np.stack([c, c, c, one], -1)
            arm[sl] = np.stack([one, np.clip(ro + (g - 0.5) * 0.3, 0.1, 1), none, 0.62 + 0.3 * (g2 - 0.5)], -1)
        else:
            c = rgb(*alb) * t[..., None]
            if me > 0.5 and z not in ("steel", "brass"):
                r1 = smooth(g2, 0.55, 0.7)[..., None] * 0.35
                c = c * (1 - r1) + rgb(96, 62, 42) * r1
            diffuse[sl] = np.concatenate([to_srgb(c), none[..., None]], -1)
            arm[sl] = np.stack([one, np.clip(ro + (g - 0.5) * 0.25, 0.04, 1), me * one, one], -1)
        block = np.zeros(shape + (4,), np.float32)
        if ch is not None and not burnt:
            block[..., ch] = 1
        pnt[sl] = block
        filled[sl] = True
    for _ in range(6):
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            src = np.roll(np.roll(filled, dy, 0), dx, 1) & ~filled
            for im in (diffuse, arm, pnt, hm, light):
                im[src] = np.roll(np.roll(im, dy, 0), dx, 1)[src]
            filled = filled | src
    diffuse[~filled] = (0.5, 0.5, 0.5, 0)
    arm[~filled] = (1, 0.8, 0, 1)
    if how.get("glow"):
        diffuse[..., 3] = 1 - light
    du = np.clip((np.roll(hm, -1, 1) - np.roll(hm, 1, 1)) / (2 * mpp) * L["fine"], -1.2, 1.2)
    dv = np.clip((np.roll(hm, 1, 0) - np.roll(hm, -1, 0)) / (2 * mpp) * L["fine"], -1.2, 1.2)
    du[~filled] = dv[~filled] = 0
    ln = np.sqrt(du * du + dv * dv + 1)
    nor = np.stack([0.5 - 0.5 * du / ln, 0.5 - 0.5 * dv / ln, 0.5 + 0.5 / ln, np.ones((H, W))], -1)
    folder = common.own_set_dir(model, "body")

    def eight_bit(a):
        return np.clip(a * 255 + 0.5, 0, 255).astype(np.uint8)
    vk.write_rgba(os.path.join(folder, "Diffuse.png"), eight_bit(diffuse))
    vk.write_rgba(os.path.join(folder, "arm.png"), eight_bit(arm))
    vk.write_rgba(os.path.join(folder, "nor_gl.png"), eight_bit(nor))
    if how.get("masks", True) and not burnt:
        k = tex // 1024
        m = pnt if k == 1 else pnt.reshape(1024, k, 1024, k, 4).mean((1, 3)) if k > 1 else np.repeat(np.repeat(pnt, 1024 // tex, 0), 1024 // tex, 1)
        vk.write_rgba(os.path.join(folder, "paint.png"), eight_bit(m))
    print(f"  {model}: {full.mean() * 100:.0f}% of the square used, {1 / mpp:.0f} px/m")
    return 1 / mpp


# ---- Corners, levels, files -------------------------------------------------------------------------------------
def corners(obj, dirt=None):
    """COLOR_0 on the faces' corners: r 0, g dirt (dirt(co) or none), b the shade of the faces that share a swatch (the unwrapped ones have theirs in the map), a 1."""
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.normal_update()
    tree = BVHTree.FromBMesh(bm)
    names = [m.name for m in mesh.materials]
    col = mesh.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    for f, poly in zip(bm.faces, mesh.polygons):
        b, n = 1.0, f.normal
        if not names[poly.material_index].startswith("z.") and n.length > 0.5:
            a = n.orthogonal().normalized()
            c = n.cross(a)
            p = f.calc_center_median() + n * 0.004
            b = 0.35 + 0.65 * sum(tree.ray_cast(p, a * d.x + c * d.y + n * d.z, 0.6)[0] is None for d in DIRS) / len(DIRS)
        for li in poly.loop_indices:
            col.data[li].color = (0.0, dirt(mesh.vertices[mesh.loops[li].vertex_index].co) if dirt else 0.0, b, 1.0)
    bm.free()
    mesh.color_attributes.active_color = col


def shade_smooth(obj, angle=38.0):
    """Round where it is round, flat where it is plate: hard edges stay, and big faces hold their own normal against the small chamfers beside them."""
    mesh = obj.data
    for p in mesh.polygons:
        p.use_smooth = True
    mesh.set_sharp_from_angle(angle=math.radians(angle))
    apply_mod(obj, "WEIGHTED_NORMAL", mode="FACE_AREA", keep_sharp=True, weight=100, thresh=0.01)


def thin(obj, name, cap, drop=("d.",), least=0.0, far=False):
    """A lighter level: the small things (kind d, and solids of less skin than least, m2) left out, then thinned, held inside the first one's bounds. far: what was tagged
    "near" is left out too (bolted-on plates, hoops: thinned they would tear, and the skin under them, tagged "skin", shows instead)."""
    out = copy_of(obj, name)
    bm = bmesh.new()
    bm.from_mesh(out.data)
    near = bm.faces.layers.int.get("near")
    if far and near:
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[near]], context="FACES")
    if least:
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
        bm.faces.ensure_lookup_table()
        seen, small = set(), []
        for f in bm.faces:
            if f.index in seen:
                continue
            stack, solid = [f], []
            seen.add(f.index)
            while stack:
                g = stack.pop()
                solid.append(g)
                for e in g.edges:
                    for h in e.link_faces:
                        if h.index not in seen:
                            seen.add(h.index)
                            stack.append(h)
            if sum(g.calc_area() for g in solid) < least:
                small += solid
        if len(small) < len(bm.faces):
            bmesh.ops.delete(bm, geom=small, context="FACES")
    names = [m.name for m in out.data.materials]
    gone = [f for f in bm.faces if names[f.material_index].startswith(drop)]
    if len(gone) < len(bm.faces):
        bmesh.ops.delete(bm, geom=gone, context="FACES")
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    bm.to_mesh(out.data)
    bm.free()
    t = tris(out)
    if t > cap:
        lo = [min(v.co[i] for v in out.data.vertices) for i in range(3)]
        hi = [max(v.co[i] for v in out.data.vertices) for i in range(3)]
        apply_mod(out, "DECIMATE", ratio=cap * 0.97 / t)
        for v in out.data.vertices:
            v.co = [min(max(v.co[i], lo[i]), hi[i]) for i in range(3)]
        uv = np.zeros(len(out.data.loops) * 2, np.float32)
        out.data.uv_layers.active.data.foreach_get("uv", uv)
        out.data.uv_layers.active.data.foreach_set("uv", np.clip(np.nan_to_num(uv, nan=0.5), 0.0005, 0.9995))
        out.data.update()
    return out


def export(levels, path):
    bpy.ops.object.select_all(action="DESELECT")
    for i, o in enumerate(levels):
        o.name = f"LOD{i}"
        o.select_set(True)
    bpy.context.view_layer.objects.active = levels[0]
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_apply=True, export_yup=True, export_normals=True, export_texcoords=True,
                              export_tangents=True, export_materials="EXPORT", export_image_format="NONE", export_vertex_color="ACTIVE", export_all_vertex_colors=False,
                              export_animations=False, export_skins=False, export_morph=False, export_cameras=False, export_lights=False, export_extras=False)


def clear(obj, owner):
    name = "own.body" if owner is None else f"own.body@{owner}"
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        b = m.node_tree.nodes.get("Principled BSDF")
        b.inputs["Base Color"].default_value = (1, 1, 1, 1)
        b.inputs["Roughness"].default_value = 1
        b.inputs["Metallic"].default_value = 1
        m.use_backface_culling = True
    obj.data.materials.clear()
    obj.data.materials.append(m)
    for p in obj.data.polygons:
        p.material_index = 0


def twin(obj):
    """This object is built for the left side only: the same faces, turned over, are added on the right after the painting, on the same part of the picture."""
    obj = obj.finish() if isinstance(obj, Part) else obj
    a = obj.data.attributes.new("twin", "INT", "FACE")
    a.data.foreach_set("value", np.ones(len(obj.data.polygons), np.int32))
    return obj


def flat_faces(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    many = [f for f in bm.faces if len(f.verts) > 4]
    for f in many:   # a face with a hole bridged into it can be cut wrongly: its triangles must cover just its own area
        want, at = f.calc_area(), f.calc_center_median()
        bent = max(abs((v.co - at).dot(f.normal)) for v in f.verts) > 0.004
        r = bmesh.ops.triangulate(bm, faces=[f], quad_method="BEAUTY", ngon_method="EAR_CLIP")
        got = sum(g.calc_area() for g in r["faces"])
        if abs(got - want) > 0.02 * want + 0.0005 and not bent:
            print(f"  not well cut: a face of {want:.3f} m2 became {got:.3f} at {[round(c, 2) for c in at]}")
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.validate()


def keep_faces(obj, test):
    """Only the faces test(number, face) says."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not test(f.index, f)], context="FACES")
    bm.to_mesh(obj.data)
    bm.free()
    return obj


def ready(o, small):
    """A piece made ready for the atlas: no buried faces, the small things on swatches."""
    o = o.finish() if isinstance(o, Part) else o
    k = cull_hidden(o)
    if small:
        small_to_swatch(o, small)
    print(f"  {o.name}: {tris(o)} triangles ({k} buried faces taken out)", flush=True)
    return o


def tag(o, name, value):
    a = o.data.attributes.get(name) or o.data.attributes.new(name, "INT", "FACE")
    a.data.foreach_set("value", np.full(len(o.data.polygons), value, np.int32))
    return o


def lay_out(objs, tex, less=None):
    """Unwraps these together and gives them back one by one: a wreck is then put together from copies of them, bent each its own way, on the same part of the picture."""
    objs = [tag(ready(o, 0.12), "piece", i) for i, o in enumerate(objs)]
    whole = vk.join(objs, "laid")
    for p in whole.data.polygons:
        p.use_smooth = False
    unwrap(whole, tex, less)
    pid = np.zeros(len(whole.data.polygons), np.int32)
    whole.data.attributes["piece"].data.foreach_get("value", pid)
    out = [keep_faces(copy_of(whole, f"laid{i}"), lambda j, _: pid[j] == i) for i in range(len(objs))]
    bpy.data.objects.remove(whole)
    for o in out:
        if "twin" in o.data.attributes:
            o.data.attributes.remove(o.data.attributes["twin"])
    return out


def make(owner, pieces, how, tex=TEX, seed=5, thrown=None):
    """pieces: {file: {"obj": object in the craft's own frame (rest pose), "pivot": place of its origin, "caps": (near, middle, far), "dirt": fn}}; owner is the file whose set they all
    wear. Unwraps them together, bakes, paints, splits and writes every .glb. thrown: {file: (from file, test(face centre, its "bit" number))}: pieces cut out of a piece's own
    faces, each made one solid thing with a torn edge, its origin in its middle. Returns {file: triangles a level}."""
    import air_break as br
    names = list(pieces)
    objs = []
    for i, f in enumerate(names):
        o = pieces[f]["obj"]
        o = o if how.get("laid") else ready(o, how.get("small", 0.07))
        objs.append(tag(o, "piece", i))
    whole = vk.join(objs, owner + "_atlas") if len(objs) > 1 else objs[0]
    for p in whole.data.polygons:
        p.use_smooth = False
    if not how.get("laid"):
        unwrap(whole, tex, how.get("less"), how.get("share"))
    how = dict(how)
    tw = np.zeros(len(whole.data.polygons), np.int32)
    if "twin" in whole.data.attributes:
        whole.data.attributes["twin"].data.foreach_get("value", tw)
    how["shade"] = bake_shade(whole, tex, tw)
    paint(whole, owner, how, tex, seed)
    out = {}
    pid = np.zeros(len(whole.data.polygons), np.int32)
    whole.data.attributes["piece"].data.foreach_get("value", pid)
    for i, f in enumerate(names):
        o = keep_faces(copy_of(whole, f), lambda j, _: pid[j] == i)
        twins = mirrored(keep_faces(copy_of(whole, f), lambda j, _: pid[j] == i and tw[j] > 0), f + "_t") if (tw[pid == i] > 0).any() else None
        if "mirror" in pieces[f]:   # the same piece for the other side: turned over, on the same part of the picture
            q = mirrored(o, pieces[f]["mirror"])
            at = pieces[f]["pivot"]
            out[pieces[f]["mirror"]] = write(q, pieces[f]["mirror"], dict(pieces[f], pivot=(at[0], -at[1], at[2])), owner)
            bpy.data.objects.remove(q)
        if twins:
            o = vk.join([o, twins], f)
        for name, (src, test) in (thrown or {}).items():
            if src != f:
                continue
            bits = np.zeros(len(o.data.polygons), np.int32)
            if "bit" in o.data.attributes:
                o.data.attributes["bit"].data.foreach_get("value", bits)
            q = br.one_body(br.heal(br.one_body(keep_faces(copy_of(o, name), lambda j, g: test(g.calc_center_median(), bits[j]))), seed))
            lo, hi = [Vector([fn(v.co[k] for v in q.data.vertices) for k in range(3)]) for fn in (min, max)]
            out[name] = write(q, name, {"pivot": (lo + hi) / 2, "caps": (3900, 900), "after": lambda lv: br.one_body(lv, 0.014)}, owner)
            bpy.data.objects.remove(q)
        out[f] = write(o, f, pieces[f], None if f == owner else owner)
        bpy.data.objects.remove(o)
    bpy.data.objects.remove(whole)
    return out


def write(o, f, spec, owner):
    caps = spec["caps"]
    for a in ("piece", "grp", "twin", "fine", "bit", "strip"):
        if a in o.data.attributes:
            o.data.attributes.remove(o.data.attributes[a])
    move(o, spec.get("turn", Matrix.Identity(4)) @ Matrix.Translation(-Vector(spec.get("pivot", (0, 0, 0)))))
    flat_faces(o)
    levels = [copy_of(o, f + "_0") if tris(o) <= caps[0] else thin(o, f + "_0", caps[0])]
    if len(caps) > 1 and tris(levels[0]) > caps[1]:
        levels.append(thin(o, f + "_1", caps[1]))
    if len(caps) > 2 and len(levels) > 1 and tris(levels[-1]) > caps[2] * 1.3:
        levels.append(thin(levels[-1], f + "_2", caps[2], drop=("none",), least=spec.get("least", 0.0), far=True))
    if "after" in spec:   # thinning may have parted what was joined
        levels = [spec["after"](lv) for lv in levels]
    counts = []
    for lv in levels:
        lv.data.validate()
        corners(lv, spec.get("dirt"))
        shade_smooth(lv)
        clear(lv, owner)
        common.triangulate_ngons(lv)
        counts.append(tris(lv))
    path = os.path.join(common.MODELS, f + ".glb")
    common.check_own_uvs(levels, path)
    export(levels, path)
    print(f"  wrote {f}.glb: {' / '.join(map(str, counts))} triangles", flush=True)
    for lv in levels:
        bpy.data.objects.remove(lv)
    return counts


# ---- The show material: what crowd.frag makes of the maps -----------------------------------------------------------
def show_material(model, worn=0.30, scheme=None):
    """One plain picture of the paint worked out here (scheme colours through the masks, chips by the chip order), so Blender shows what the game will."""
    key = "show:" + model
    if key in bpy.data.materials:
        return bpy.data.materials[key]
    folder = common.own_set_dir(model, "body")

    def load(name):
        im = bpy.data.images.load(os.path.join(folder, name + ".png"), check_existing=False)
        im.colorspace_settings.name = "Non-Color"
        im.alpha_mode = "CHANNEL_PACKED"
        w, h = im.size
        a = np.empty(w * h * 4, np.float32)
        im.pixels.foreach_get(a)
        bpy.data.images.remove(im)
        return a.reshape(h, w, 4)
    D, A = load("Diffuse"), load("arm")
    size = D.shape[0]
    lin = to_lin(D[..., :3])
    glows = model.startswith("round_")
    if os.path.exists(os.path.join(folder, "paint.png")) and not glows:
        P = load("paint")
        k = size // P.shape[0]
        if k > 1:   # as the card reads it: smoothly between its texels
            P = np.repeat(np.repeat(P, k, 0), k, 1)
            for ax in (0, 1):
                P = (np.roll(P, 1, ax) + 2 * P + np.roll(P, -1, ax)) / 4
        elif k < 1:
            P = P[::2, ::2]
        s = dict(SCHEME)
        s.update(scheme or {})
        c = {z: np.array(vk.lin(v), np.float32) for z, v in s.items()}
        rest = np.clip(1 - P.sum(-1), 0, 1)[..., None]
        coat = c["plates"] * rest + c["coat"] * P[..., 0:1] + c["panel"] * P[..., 1:2] + c["accent"] * P[..., 2:3] + c["band"] * P[..., 3:4]
        tone, o, w = lin[..., 1:2] / 0.2159, A[..., 3:4], worn
        col = coat * tone * (1 - 0.35 * (1 - smooth(o, w + 0.04, w + 0.16)))
        chip = 1 - smooth(o, w - 0.04, w + 0.04)
        col = col * (1 - chip) + (UNDER + (PALE - UNDER) * (1 - smooth(o, w * 0.25, w * 0.6))) * (0.6 + 0.4 * tone) * chip
        lin = lin * (1 - D[..., 3:4]) + col * D[..., 3:4]
    lin = lin * (0.35 + 0.65 * A[..., 0:1])
    img = bpy.data.images.new(key, size, size, alpha=False)
    img.pixels.foreach_set(np.concatenate([to_srgb(lin), np.ones((size, size, 1))], -1).astype(np.float32).ravel())
    img.pack()
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]

    def tex(im, colour):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = im
        t.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"
        t.image.alpha_mode = "CHANNEL_PACKED"
        return t
    t = tex(img, True)
    nt.links.new(t.outputs[0], b.inputs["Base Color"])
    sp = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(tex(bpy.data.images.load(os.path.join(folder, "arm.png")), False).outputs[0], sp.inputs[0])
    nt.links.new(sp.outputs[1], b.inputs["Roughness"])
    nt.links.new(sp.outputs[2], b.inputs["Metallic"])
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tex(bpy.data.images.load(os.path.join(folder, "nor_gl.png")), False).outputs[0], nm.inputs["Color"])
    nt.links.new(nm.outputs[0], b.inputs["Normal"])
    if glows and (D[..., 3] < 0.9).any():   # a round's own light: Diffuse's alpha, as round.frag reads it
        g = nt.nodes.new("ShaderNodeMath")
        g.operation = "SUBTRACT"
        g.inputs[0].default_value = 1.0
        nt.links.new(tex(bpy.data.images.load(os.path.join(folder, "Diffuse.png")), True).outputs[1], g.inputs[1])
        e = nt.nodes.new("ShaderNodeMath")
        e.operation = "MULTIPLY"
        e.inputs[1].default_value = 6.0
        nt.links.new(g.outputs[0], e.inputs[0])
        b.inputs["Emission Color"].default_value = (1.0, 0.25, 0.04, 1)
        nt.links.new(e.outputs[0], b.inputs["Emission Strength"])
    return m


def bring(model, lod=0, at=(0, 0, 0), parent=None, rot=None, scheme=None):
    """One of our .glb files as the game would place it: the level asked for, at a place (Blender axes) under a parent, turned (degrees about X, Y, Z)."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(common.MODELS, model + ".glb"))
    new = [o for o in bpy.data.objects if o not in before]
    got = {o.name.split(".")[0]: o for o in new if o.type == "MESH"}
    want = next(got[k] for k in (f"LOD{lod}", "LOD1", "LOD0") if k in got)
    for o in new:
        if o is not want:
            bpy.data.objects.remove(o)
    owner = re.match(r"own\.body(?:@([a-z0-9_]+))?", want.data.materials[0].name).group(1) or model
    want.data.materials.clear()
    want.data.materials.append(show_material(owner, scheme=scheme))
    want.parent = parent
    want.rotation_mode = "XYZ"
    want.location = at
    want.rotation_euler = [math.radians(a) for a in (rot or (0, 0, 0))]
    want.name = model
    return want
