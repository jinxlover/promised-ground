"""Shared helpers for the Winter Line Blender build scripts (Blender 4.2, run headless with -b).

Conventions every asset follows (check_assets.py enforces them on the exported .glb):
- Metres, Blender Z up (the exporter turns it into glTF / game Y up). Origin on the ground at the base.
- One mesh object per level of detail, named LOD0 (full) and LOD1 (far). Transforms applied (unit scale).
- Material names pick a texture set in assets/textures/<name> (the game's material library), so no images are
  embedded. Materials named *_card are alpha tested (MASK) and double sided.
- Vertex colour COLOR_0: r = how much snow may settle (0..1), g = dirt / wetness (0..1), b = baked cavity
  occlusion (1 open .. 0 enclosed), a = 1.
- Every vertex has a normal and a UV (texture coordinates in metres for tiling materials).
- Own texture sets (docs/asset-conventions.md): a material named own.<set> uses the model's own maps in
  assets/textures/models/<model>/<set>/{Diffuse, nor_gl, arm}.png, and its faces need a unique unwrap inside 0..1
  (unwrap_own). Library materials keep working unchanged.
"""
import math
import os
import random
import re
import struct
import sys
import zlib

import bmesh
import bpy
from mathutils import Matrix, Vector

PROJECT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ASSETS = os.path.join(PROJECT, "assets")
MODELS = os.path.join(ASSETS, "models")
TEXTURES = os.path.join(ASSETS, "textures")
WORK = r"E:\Dirtside-data\blender"
PREVIEWS = os.path.join(WORK, "previews")

# Materials the game knows (assets/textures/<name>/Diffuse.png|jpg, nor_gl, arm). Keep in step with
# MeshPass.MaterialLibrary in src/Dirtside/Render/MeshPass.cs; check_assets.py compares them.
MATERIALS = ("bark", "twig_card", "planks", "burlap", "metal", "snow", "earth", "paint", "cloth", "skin", "leather")


def library_name(name):
    """A material may carry a variant after a dot (cloth.jacket, cloth.vest): same textures, its own tint."""
    return name.split(".", 1)[0]


# Own texture sets: material own.<set>; maps in assets/textures/models/<model>/<set>/ (check_assets.py enforces).
OWN_PREFIX = "own."
OWN_MAPS = ("Diffuse", "nor_gl", "arm")
_OWN_SET = re.compile(r"^[a-z0-9_]+$")


def own_set(name):
    """The set of an own.<set> material name, or None for a library material."""
    return name[len(OWN_PREFIX):] if name and name.startswith(OWN_PREFIX) else None


def own_set_dir(model, set_name):
    """assets/textures/models/<model>/<set>: where the set's Diffuse.png, nor_gl.png and arm.png go. <model> is the
    .glb's file name without .glb."""
    return os.path.join(TEXTURES, "models", model, set_name)


def own_material(set_name, double_sided=False):
    """The material own.<set>. Its factors stay neutral (white base colour, roughness 1, metallic 1) because the maps
    carry everything: Diffuse (sRGB albedo), nor_gl (OpenGL normal), arm (R ambient occlusion, G roughness,
    B metal). The game multiplies the maps by these factors, so do not tint an own material."""
    if not _OWN_SET.match(set_name):
        raise ValueError(f"own set name {set_name!r} must be lower case letters, digits and _")
    name = OWN_PREFIX + set_name
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = (1.0, 1.0, 1.0, 1.0)
        bsdf.inputs["Roughness"].default_value = 1.0
        bsdf.inputs["Metallic"].default_value = 1.0
        mat.use_backface_culling = not double_sided
    return mat


def script_args():
    """Arguments after `--` on the Blender command line."""
    argv = sys.argv
    return argv[argv.index("--") + 1:] if "--" in argv else []


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for block in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.objects):
        for item in list(block):
            block.remove(item)


def material(name, colour=(1.0, 1.0, 1.0, 1.0), roughness=1.0, metallic=0.0):
    """A named material; the exporter writes its name and factors, the game maps the name to textures and
    multiplies them by the factors (white / 1 = the texture as is). Alpha testing follows the name (*_card).
    own.<set> names go to own_material (the colour and factors are ignored)."""
    if own_set(name) is not None:
        return own_material(own_set(name))
    if library_name(name) not in MATERIALS:
        raise ValueError(f"unknown material {name}; add it to MATERIALS and MeshPass")
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = colour
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
        if name.endswith("_card"):
            mat.use_backface_culling = False  # exported as doubleSided
        else:
            mat.use_backface_culling = True
    return mat


class MeshBuilder:
    """Collects vertices / faces with per-vertex normals, UVs and colours, then makes one Blender mesh."""

    def __init__(self):
        self.verts = []
        self.normals = []
        self.uvs = []        # per vertex (faces use the vertex's UV)
        self.colours = []
        self.faces = []      # (indices, material slot)
        self.slots = []

    def slot(self, mat):
        if mat not in self.slots:
            self.slots.append(mat)
        return self.slots.index(mat)

    def vertex(self, co, normal, uv, colour=(1.0, 0.0, 1.0, 1.0)):
        self.verts.append(tuple(co))
        n = Vector(normal)
        self.normals.append(tuple(n.normalized() if n.length > 1e-9 else Vector((0, 0, 1))))
        self.uvs.append(tuple(uv))
        self.colours.append(tuple(colour))
        return len(self.verts) - 1

    def face(self, indices, mat):
        self.faces.append((tuple(indices), self.slot(mat)))

    def triangle_count(self):
        return sum(len(f) - 2 for f, _ in self.faces)

    def append(self, other, matrix=Matrix.Identity(4)):
        base = len(self.verts)
        normal_matrix = matrix.to_3x3().inverted().transposed()
        for co, n, uv, c in zip(other.verts, other.normals, other.uvs, other.colours):
            self.vertex(matrix @ Vector(co), normal_matrix @ Vector(n), uv, c)
        for f, s in other.faces:
            self.face([i + base for i in f], other.slots[s])

    def build(self, name):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.verts, [], [f for f, _ in self.faces])
        for mat in self.slots:
            mesh.materials.append(mat)
        for poly, (_, s) in zip(mesh.polygons, self.faces):
            poly.material_index = s
            poly.use_smooth = True
        uv = mesh.uv_layers.new(name="UVMap")
        col = mesh.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
        for loop in mesh.loops:
            uv.data[loop.index].uv = self.uvs[loop.vertex_index]
        for i, c in enumerate(self.colours):
            col.data[i].color = c
        mesh.color_attributes.active_color = col
        mesh.normals_split_custom_set_from_vertices(self.normals)
        mesh.validate(clean_customdata=False)
        mesh.update()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def tube(builder, points, radii, mat, sides, uv_scale=1.0, colour_fn=None, cap_end=True, twist=0.0):
    """A tapered tube through `points` (Vectors) with one radius per point. `uv_scale` is repeats per metre:
    u goes round a whole number of repeats (so the seam matches), v along the length. Returns the rings."""
    n = len(points)
    if n < 2:
        return []
    # Parallel-transport frames, so the tube does not twist at bends.
    tangents = []
    for i in range(n):
        a = points[max(i - 1, 0)]
        b = points[min(i + 1, n - 1)]
        tangents.append((b - a).normalized())
    up = Vector((0, 0, 1)) if abs(tangents[0].z) < 0.9 else Vector((1, 0, 0))
    normal = tangents[0].cross(up).normalized()
    frames = []
    for i in range(n):
        if i > 0:
            axis = tangents[i - 1].cross(tangents[i])
            if axis.length > 1e-6:
                angle = tangents[i - 1].angle(tangents[i])
                normal = Matrix.Rotation(angle, 3, axis.normalized()) @ normal
        binormal = tangents[i].cross(normal).normalized()
        frames.append((normal.copy(), binormal))

    circumference = 2 * math.pi * max(radii[0], 1e-4)
    u_tiles = max(1.0, round(circumference * uv_scale)) if uv_scale > 0 else 1.0
    rings = []
    length = 0.0
    for i in range(n):
        if i > 0:
            length += (points[i] - points[i - 1]).length
        nrm, bi = frames[i]
        ring = []
        for s in range(sides + 1):
            a = 2 * math.pi * s / sides + twist * i
            d = nrm * math.cos(a) + bi * math.sin(a)
            co = points[i] + d * radii[i]
            colour = colour_fn(co, d, i / (n - 1)) if colour_fn else (1.0, 0.0, 1.0, 1.0)
            ring.append(builder.vertex(co, d, (u_tiles * s / sides, length * uv_scale), colour))
        rings.append(ring)
    for i in range(n - 1):
        for s in range(sides):
            builder.face([rings[i][s], rings[i][s + 1], rings[i + 1][s + 1], rings[i + 1][s]], mat)
    if cap_end and radii[-1] > 0.004:
        tip = builder.vertex(points[-1] + tangents[-1] * radii[-1] * 0.6, tangents[-1], (0.0, length * uv_scale),
                             colour_fn(points[-1], tangents[-1], 1.0) if colour_fn else (1, 0, 1, 1))
        for s in range(sides):
            builder.face([rings[-1][s], rings[-1][s + 1], tip], mat)
    return rings


def box(builder, centre, size, mat, matrix=Matrix.Identity(4), colour=(1.0, 0.0, 1.0, 1.0), bevel=0.0, uv_scale=1.0):
    """An axis-aligned box (optionally bevelled by a chamfer) transformed by `matrix`; UVs in metres per face."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) + Vector(centre)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect="EDGES", profile=0.5)
    bmesh_into(builder, bm, mat, matrix, colour, uv_scale)
    bm.free()


def bmesh_into(builder, bm, mat, matrix=Matrix.Identity(4), colour=(1.0, 0.0, 1.0, 1.0), uv_scale=1.0,
               colour_fn=None, smooth=False):
    """Copies a bmesh into the builder: flat (per-face vertices) unless smooth; box-projected UVs in metres."""
    bm.normal_update()
    nm = matrix.to_3x3().inverted().transposed()
    if smooth:
        index = {}
        for v in bm.verts:
            co = matrix @ v.co
            n = (nm @ v.normal).normalized()
            uv = box_uv(co, n, uv_scale)
            index[v.index] = builder.vertex(co, n, uv, colour_fn(co, n) if colour_fn else colour)
        for f in bm.faces:
            builder.face([index[v.index] for v in f.verts], mat)
        return
    for f in bm.faces:
        n = (nm @ f.normal).normalized()
        ids = []
        for v in f.verts:
            co = matrix @ v.co
            ids.append(builder.vertex(co, n, box_uv(co, n, uv_scale), colour_fn(co, n) if colour_fn else colour))
        builder.face(ids, mat)


def box_uv(co, n, scale=1.0):
    ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
    if az >= ax and az >= ay:
        return (co.x * scale, co.y * scale)
    if ax >= ay:
        return (co.y * scale, co.z * scale)
    return (co.x * scale, co.z * scale)


def triangle_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def _own_slots(obj):
    """{set: [material slot indices]} for the own.* materials of a mesh object."""
    out = {}
    if obj.type != "MESH":
        return out
    for i, mat in enumerate(obj.data.materials):
        s = own_set(mat.name) if mat else None
        if s:
            out.setdefault(s, []).append(i)
    return out


def unwrap_own(objects, margin_px=8, size=2048, angle_limit=66.0):
    """Gives every face with an own.* material a unique unwrap inside 0..1, one 0..1 square per set shared by all
    the given objects (so a truck's Cab and Hood on own.body never overlap): Smart UV Project, then a pack with
    rotation and an island margin of `margin_px` pixels at `size`. Faces with library materials keep their metre
    UVs. Pass LOD0 objects only; make LOD1 afterwards by decimating (it keeps the UVs). Returns the sets done."""
    objects = [o for o in objects if o.type == "MESH"]
    sets = {}
    for obj in objects:
        for s in _own_slots(obj):
            sets.setdefault(s, []).append(obj)
    if not sets:
        return []
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    margin = margin_px / size
    for s, objs in sorted(sets.items()):
        bpy.ops.object.select_all(action="DESELECT")
        for obj in objs:
            if not obj.data.uv_layers:
                obj.data.uv_layers.new(name="UVMap")
            slots = _own_slots(obj)[s]
            for poly in obj.data.polygons:
                poly.select = poly.material_index in slots
            for e in obj.data.edges:
                e.select = False
            for v in obj.data.vertices:
                v.select = False
            obj.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.context.tool_settings.mesh_select_mode = (False, False, True)
        bpy.ops.uv.smart_project(angle_limit=math.radians(angle_limit), island_margin=margin, area_weight=0.0,
                                 correct_aspect=True, scale_to_bounds=False)
        bpy.ops.uv.select_all(action="SELECT")
        bpy.ops.uv.pack_islands(rotate=True, margin_method="FRACTION", margin=margin)
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    print(f"  unwrapped own sets {sorted(sets)} on {[o.name for o in objects]}")
    return sorted(sets)


def png_size(path):
    """(width, height) from a PNG header."""
    with open(path, "rb") as fh:
        head = fh.read(24)
    if head[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError(f"{path} is not a PNG")
    return struct.unpack(">II", head[16:24])


def texel_density(objects, model, size=None):
    """Prints and returns {set: px per metre} for the own sets on `objects` (LOD0): sqrt(UV area x pixels / surface
    area). The map size is the set's Diffuse.png if it exists, else `size` (the planned size); a set with neither
    is reported as None. Floors (check_assets): soldiers 512, weapons 1024, truck 384 px/m."""
    areas = {}
    for obj in objects:
        slots = _own_slots(obj)
        if not slots or not obj.data.uv_layers:
            continue
        mesh = obj.data
        uv = mesh.uv_layers.active.data
        mw = obj.matrix_world
        by_slot = {i: s for s, idx in slots.items() for i in idx}
        for poly in mesh.polygons:
            s = by_slot.get(poly.material_index)
            if s is None:
                continue
            loops = list(poly.loop_indices)
            uvs = [uv[i].uv for i in loops]
            uv_area = abs(sum(uvs[i].x * uvs[(i + 1) % len(uvs)].y - uvs[(i + 1) % len(uvs)].x * uvs[i].y
                              for i in range(len(uvs)))) / 2
            co = [mw @ mesh.vertices[mesh.loops[i].vertex_index].co for i in loops]
            area = sum(((co[i] - co[0]).cross(co[i + 1] - co[0])).length / 2 for i in range(1, len(co) - 1))
            a = areas.setdefault(s, [0.0, 0.0])
            a[0] += uv_area
            a[1] += area
    out = {}
    for s, (uv_area, area) in sorted(areas.items()):
        path = os.path.join(own_set_dir(model, s), "Diffuse.png")
        w, h = png_size(path) if os.path.exists(path) else ((size, size) if size else (0, 0))
        out[s] = math.sqrt(uv_area * w * h / area) if w and area > 0 else None
        shown = f"{out[s]:.0f} px/m at {w}x{h}" if out[s] else "no map size yet"
        print(f"  {model} own.{s}: UV area {uv_area:.2f}, surface {area:.2f} m2, {shown}")
    return out


def check_own_uvs(objects, path):
    """Fails the export when a face with an own.* material has a UV outside 0..1 (needs unwrap_own)."""
    for obj in objects:
        slots = {i for idx in _own_slots(obj).values() for i in idx}
        if not slots:
            continue
        if not obj.data.uv_layers:
            raise ValueError(f"{path}: {obj.name} has own.* materials but no UVs")
        uv = obj.data.uv_layers.active.data
        for poly in obj.data.polygons:
            if poly.material_index in slots and any(
                    not (-1e-4 <= c <= 1 + 1e-4) for i in poly.loop_indices for c in uv[i].uv):
                mat = obj.data.materials[poly.material_index].name
                raise ValueError(f"{path}: {obj.name} face {poly.index} ({mat}) has UVs outside 0..1; "
                                 "run unwrap_own first")


def write_png(path, width, height, rgba):
    """A solid-colour 8-bit RGBA PNG."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    row = b"\0" + bytes(rgba) * width
    raw = zlib.compress(row * height, 6)

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    with open(path, "wb") as fh:
        fh.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0))
                 + chunk(b"IDAT", raw) + chunk(b"IEND", b""))


def write_flat_set(model, set_name, size=1024, albedo=(128, 128, 128), roughness=0.8, metal=0.0, overwrite=False):
    """Placeholder maps for an own set (flat albedo, flat OpenGL normal, AO 1): lets the builder's export pass
    check_assets and load in the game before the texturer replaces them. Never overwrites unless asked."""
    folder = own_set_dir(model, set_name)
    maps = {"Diffuse": tuple(albedo) + (255,), "nor_gl": (128, 128, 255, 255),
            "arm": (255, round(roughness * 255), round(metal * 255), 255)}
    for kind, colour in maps.items():
        path = os.path.join(folder, kind + ".png")
        if overwrite or not os.path.exists(path):
            write_png(path, size, size, colour)
    return folder


def bake_cavity(obj, rays=12, distance=0.6, seed=1):
    """Bakes a cheap ambient occlusion into the blue channel of the colour attribute by ray casting against
    the object itself (vertex positions offset along the normal)."""
    from mathutils.bvhtree import BVHTree
    mesh = obj.data
    bvh = BVHTree.FromObject(obj, bpy.context.evaluated_depsgraph_get())
    col = mesh.color_attributes["Col"]
    rng = random.Random(seed)
    dirs = []
    for _ in range(rays):
        while True:
            d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1)))
            if 0.05 < d.length <= 1:
                dirs.append(d.normalized())
                break
    normals = [Vector(n.vector) for n in mesh.corner_normals] if hasattr(mesh, "corner_normals") else None
    vnormal = {}
    if normals:
        for loop in mesh.loops:
            vnormal[loop.vertex_index] = normals[loop.index]
    for v in mesh.vertices:
        n = vnormal.get(v.index, v.normal)
        open_rays = 0
        total = 0
        for d in dirs:
            if d.dot(n) < 0:
                d = -d
            total += 1
            hit = bvh.ray_cast(v.co + n * 0.004, d, distance)
            if hit[0] is None:
                open_rays += 1
        ao = open_rays / max(total, 1)
        c = col.data[v.index].color
        col.data[v.index].color = (c[0], c[1], 0.35 + 0.65 * ao, 1.0)


def export_glb(objects, path, max_tris, lod1_max=None):
    """Exports the given LOD objects (named LOD0 / LOD1) to a .glb. Fails when LOD0 is over `max_tris`
    triangles (or LOD1 over `lod1_max`), when a name is wrong or a transform is not applied."""
    names = sorted(o.name for o in objects)
    if names not in (["LOD0"], ["LOD0", "LOD1"], ["LOD0", "LOD1", "LOD2"]):   # v0.3.7 (F33): vehicles have a third, farthest level
        raise ValueError(f"{path}: objects must be named LOD0 (and LOD1, LOD2), got {names}")
    for obj in objects:
        if obj.type != "MESH":
            raise ValueError(f"{path}: {obj.name} is not a mesh")
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

    for obj in objects:
        tris = triangle_count(obj)
        limit = max_tris if obj.name == "LOD0" else (lod1_max or max_tris)
        if tris > limit:
            raise ValueError(f"{path}: {obj.name} has {tris} triangles, budget {limit}")
        print(f"  {os.path.basename(path)} {obj.name}: {tris} triangles, materials "
              f"{[m.name for m in obj.data.materials]}")
    check_own_uvs(objects, path)
    texel_density([o for o in objects if o.name == "LOD0"], os.path.splitext(os.path.basename(path))[0])

    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=path,
        export_format="GLB",
        use_selection=True,
        export_apply=True,
        export_yup=True,
        export_normals=True,
        export_texcoords=True,
        export_tangents=True,
        export_materials="EXPORT",
        export_image_format="NONE",
        export_vertex_color="ACTIVE",
        export_all_vertex_colors=False,
        export_animations=False,
        export_skins=False,
        export_morph=False,
        export_cameras=False,
        export_lights=False,
        export_extras=False,
    )
    return path


def triangulate_ngons(obj):
    """Splits faces with more than four corners (caps, bevel corners) so the exporter can compute tangents."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    ngons = [f for f in bm.faces if len(f.verts) > 4]
    if ngons:
        bmesh.ops.triangulate(bm, faces=ngons)
        bm.to_mesh(obj.data)
    bm.free()


def export_parts_glb(lod0, parts, path, max_tris):
    """Exports a model split into named parts under an empty LOD0 (the tank's Hull / Turret / Gun / wheels / track
    links, the carrier's ramp and hatches). Parts may sit at a pivot (translation only), never rotated or scaled;
    empties (TrackL, seat and exit markers) are allowed as parts. All mesh parts together must stay within
    `max_tris`."""
    if lod0.name != "LOD0" or lod0.type != "EMPTY":
        raise ValueError(f"{path}: the root must be an empty named LOD0")
    total = 0
    for obj in parts:
        if obj.type not in ("MESH", "EMPTY"):
            raise ValueError(f"{path}: part {obj.name} is not a mesh or an empty")
        if any(abs(a) > 1e-6 for a in obj.rotation_euler) or any(abs(s - 1) > 1e-6 for s in obj.scale):
            raise ValueError(f"{path}: part {obj.name} is rotated or scaled; only a pivot translation is allowed")
        if obj.type == "MESH":
            total += triangle_count(obj)
    if total > max_tris:
        raise ValueError(f"{path}: {total} triangles, budget {max_tris}")
    print(f"  {os.path.basename(path)}: {len(parts)} parts, {total} triangles")
    check_own_uvs(parts, path)
    texel_density(parts, os.path.splitext(os.path.basename(path))[0])
    for obj in parts:
        if obj.type == "MESH":
            triangulate_ngons(obj)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in [lod0] + list(parts):
        obj.select_set(True)
    bpy.context.view_layer.objects.active = lod0
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=path, export_format="GLB", use_selection=True, export_apply=True, export_yup=True,
        export_normals=True, export_texcoords=True, export_tangents=True, export_materials="EXPORT",
        export_image_format="NONE", export_vertex_color="ACTIVE", export_all_vertex_colors=False,
        export_animations=False, export_skins=False, export_morph=False, export_cameras=False, export_lights=False,
        export_extras=False)
    return path


def edge_wear(obj, origin=Vector(), amount=0.75, seed=1):
    """Worn paint along convex edges: COLOR_0 alpha = 1 - wear (mesh_surface.glsl lightens and scuffs it). Only
    long thin faces (bevel chamfers, edge strips) on a convex corner take it, so the wear stays a line along the
    edge instead of spreading over whole plates (vertices are per face, flat shaded)."""
    mesh = obj.data
    col = mesh.color_attributes["Col"]
    groups = {}
    for poly in mesh.polygons:
        centre = Vector(poly.center)
        for vi in poly.vertices:
            key = tuple(round(c, 4) for c in mesh.vertices[vi].co)
            groups.setdefault(key, []).append((Vector(poly.normal), centre))

    def convex(key):
        items = groups[key]
        avg = sum((n for n, _ in items), Vector())
        if avg.length < 1e-6 or min(n.dot(avg.normalized()) for n, _ in items) > math.cos(math.radians(14)):
            return False
        avg.normalize()
        p = Vector(key)
        return sum((c - p).dot(avg) for _, c in items) / len(items) < -0.002

    rng = random.Random(seed)
    cells = {}
    worn = 0
    for poly in mesh.polygons:
        vs = [mesh.vertices[i].co for i in poly.vertices]
        longest = max((vs[i] - vs[(i + 1) % len(vs)]).length for i in range(len(vs)))
        if longest < 0.12 or poly.area / longest > 0.05:
            continue
        keys = [tuple(round(c, 4) for c in v) for v in vs]
        if sum(convex(k) for k in keys) < len(keys) // 2 + 1:
            continue
        cell = tuple(int(math.floor((poly.center[i] + origin[i]) / 0.3)) for i in range(3))
        if cell not in cells:
            cells[cell] = rng.random()
        wear = amount * max(0.0, cells[cell] * 1.4 - 0.25)
        for vi in poly.vertices:
            c = col.data[vi].color
            col.data[vi].color = (c[0], c[1], c[2], 1.0 - min(wear, 1.0))
        worn += 1
    print(f"  {obj.name}: worn paint on {worn} of {len(mesh.polygons)} faces")


def write_json(name, data):
    """Writes assets/models/<name> (a vehicle's sidecar: collision shapes, wheels, track loop, contacts)."""
    import json
    path = os.path.join(MODELS, name)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(data, f, indent=1)
    print(f"  wrote {path}")
    return path


def save_work(name):
    """Keeps the .blend next to the other work files on E: (never in the project)."""
    os.makedirs(WORK, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, name + ".blend"), compress=True)
