"""1944 soldier bodies (1944 forces plan, Task 4, builder S): US and German winter infantry over the shipped shell.

Run (headless, a time limit inside; nothing here uses the GPU):
    blender -b --factory-startup --python tools/blender/build_soldier_1944.py -- [--models a,b] [--no-render]
        [--max-seconds N]

Bodies (assets/models/<model>.glb, one own texture set `own.body` each, 2048 px, placeholder maps until the texturer
delivers):
    soldier_us_jacket      US rifleman, M1943 field jacket, M1 helmet, light canvas cartridge belt, suspenders,
                           haversack, canteen, entrenching tool, canvas leggings
    soldier_us_overcoat    the same kit over a knee-length wool overcoat with collar
    soldier_de_greatcoat   German rifleman, greatcoat to mid-calf with turned-up collar, M42 helmet, dark leather belt
                           and Y-straps, two triple rifle pouches, fluted gas-mask canister, bread bag, canteen,
                           entrenching tool and bayonet
    soldier_de_parka       padded reversible parka (grey side out) and overtrousers, hood down, same German kit
    soldier_de_at_gunner   Panzerschreck gunner (shield launcher: no hood or mask): parka, pistol holster instead of
                           rifle pouches, canister, bread bag

How: the shipped soldier_skinned.glb is imported (never soldier.blend). Its body layers (jacket, trousers, gloves,
boots, face, eyes, knit head-over) are kept, so shoulders and arms stay where the clips expect them; its modern kit
and rifle are dropped. New clothing and kit are built in the shipped bind pose. Weights: kept layers keep theirs;
new pieces take them from the nearest shell surface (rigid kit from one anchor point, helmet on Head, coat skirts a
hip / thigh blend). No vertex is weighted to Rifle. Export through export_body.py (copies the shipped skin).
Masks (COLOR_0): r snow allowance, g dirt, b cavity (ray cast), a edge wear.

For the texturer: E:\\Dirtside-data\\blender\\soldiers_1944.blend (one collection per model with the separate
parts, unwrapped, plus the joined LOD0), and E:\\Dirtside-data\\blender\\soldiers_1944\\<model>_parts.png (part ID
map in UV space) with parts.json (part -> fabric, ID colour). Placeholder maps are flat part colours; they are only
rewritten while they are still this script's own placeholders (hashes kept in placeholder_hashes.json).
Review renders (Cycles on the CPU): E:\\Dirtside-data\\review\\1944-soldiers\\.
"""
import hashlib
import json
import math
import os
import sys
import threading
import time
import zlib

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import common  # noqa: E402
import export_body  # noqa: E402
from common import MeshBuilder  # noqa: E402

SHIPPED = os.path.join(common.MODELS, "soldier_skinned.glb")
WORK = os.path.join(common.WORK, "soldiers_1944")
BLEND_NAME = "soldiers_1944"
REVIEW = r"E:\Dirtside-data\review\1944-soldiers"
ANIM = os.path.join(common.ASSETS, "anim")
SET = "body"
MAP = 2048
MODELS = ("soldier_us_jacket", "soldier_us_overcoat", "soldier_de_greatcoat", "soldier_de_parka",
          "soldier_de_at_gunner")
KEEP = {"cloth.jacket": "jacket", "cloth.trousers": "trousers", "leather.gloves": "gloves", "skin": "face",
        "leather.eye": "eyes", "cloth.gaiter": "headover", "leather.boots": "boots"}
ARM_BONES = {f"{s}{b}" for s in ("Left", "Right")
             for b in ("Arm", "ArmTwist", "ForeArm", "ForeArmTwist", "Hand", "HandThumb1", "HandThumb2", "HandIndex1", "HandIndex2", "HandMiddle1", "HandMiddle2")}  # B11: 39 joints
HEAD_C = Vector((0.056, 0.0, 1.672))     # head centre (Blender: front +X, left +Y, up +Z)
HIP_Z, KNEE_Z = 0.897, 0.47


def log(*a):
    print("[s1944]", *a, flush=True)


def watchdog(seconds):
    def _expire():
        log(f"time limit {seconds}s reached, exiting")
        os._exit(3)
    t = threading.Timer(seconds, _expire)
    t.daemon = True
    t.start()


# ------------------------------------------------------------------------------------------------ fabrics / colours

# fabric: what the texturer paints; colour: placeholder albedo (sRGB) per faction; rough: placeholder roughness.
FABRIC = {
    "jacket": "cotton sateen field jacket (M1943) / wool tunic", "coat": "wool overcoat / greatcoat (melton)",
    "parka": "padded reversible parka, grey side out", "skirt": "same cloth as the coat body",
    "collar": "coat collar wool", "hood": "parka hood (rolled down)", "trousers": "wool trousers / overtrousers",
    "gloves": "knit wool gloves", "face": "skin (no hyper-real detail)", "eyes": "eyes",
    "headover": "knit wool head-over / toque", "boots": "leather boots", "helmet": "painted steel helmet",
    "belt": "web belt (US canvas) / leather belt (DE)", "pouches": "ammunition pouches",
    "straps": "suspenders (US canvas) / Y-straps (DE leather)", "haversack": "canvas haversack",
    "canteen": "canteen with cover", "etool": "entrenching tool and carrier", "leggings": "canvas leggings",
    "canister": "fluted steel gas-mask canister", "breadbag": "canvas bread bag", "holster": "leather holster",
    "bayonet": "bayonet scabbard", "buckle": "plain steel buckle (no emblem)",
    "lining": "insides: coat lining, helmet liner (small islands; seen only from below)",
}
COLOUR = {
    "us": {"jacket": (112, 98, 66), "coat": (92, 76, 54), "skirt": (92, 76, 54), "collar": (88, 72, 51),
           "trousers": (84, 74, 54), "gloves": (96, 86, 66), "face": (176, 138, 112), "eyes": (40, 36, 34),
           "headover": (92, 84, 66), "boots": (78, 54, 36), "helmet": (74, 74, 50), "belt": (166, 150, 112),
           "pouches": (160, 145, 108), "straps": (166, 150, 112), "haversack": (156, 142, 106),
           "canteen": (120, 110, 80), "etool": (140, 128, 96), "leggings": (170, 154, 116),
           "buckle": (90, 90, 84), "lining": (70, 62, 46)},
    "de": {"jacket": (78, 82, 72), "coat": (76, 82, 72), "skirt": (76, 82, 72), "collar": (60, 66, 60),
           "parka": (122, 125, 118), "hood": (122, 125, 118), "trousers": (74, 77, 69), "gloves": (74, 74, 68),
           "face": (176, 138, 112), "eyes": (40, 36, 34), "headover": (80, 82, 76), "boots": (42, 36, 32),
           "helmet": (70, 74, 66), "belt": (32, 29, 27), "pouches": (36, 32, 29), "straps": (32, 29, 27),
           "canister": (86, 92, 76), "breadbag": (110, 102, 80), "canteen": (107, 91, 69), "etool": (60, 56, 50),
           "holster": (40, 33, 28), "bayonet": (30, 30, 30), "buckle": (90, 92, 88), "lining": (58, 60, 54)},
}
ROUGH = {"helmet": 0.65, "face": 0.6, "eyes": 0.3, "boots": 0.6, "belt": 0.7, "straps": 0.7, "pouches": 0.7,
         "canister": 0.6, "holster": 0.6, "buckle": 0.45, "bayonet": 0.5}
# masks per part: (snow allowance r, base dirt g, edge wear a)
MASKS = {"helmet": (0.55, 0.05, 0.8), "boots": (0.2, 0.85, 0.85), "leggings": (0.2, 0.55, 1.0),
         "gloves": (0.15, 0.3, 1.0), "face": (0.0, 0.0, 1.0), "eyes": (0.0, 0.0, 1.0), "headover": (0.15, 0.05, 1.0),
         "haversack": (0.45, 0.15, 1.0), "canister": (0.35, 0.1, 0.8), "buckle": (0.1, 0.0, 0.7),
         "default": (0.2, 0.08, 1.0)}
ID_PALETTE = [(230, 25, 75), (60, 180, 75), (255, 225, 25), (0, 130, 200), (245, 130, 48), (145, 30, 180),
              (70, 240, 240), (240, 50, 230), (210, 245, 60), (250, 190, 212), (0, 128, 128), (220, 190, 255),
              (170, 110, 40), (255, 250, 200), (128, 0, 0), (170, 255, 195), (128, 128, 0), (255, 215, 180),
              (0, 0, 128), (128, 128, 128), (255, 255, 255), (0, 0, 0), (90, 160, 255), (255, 120, 120)]


# ------------------------------------------------------------------------------------------------ shell

def import_shell():
    common.reset_scene()
    # merge_vertices: the shipped file splits vertices along its old tiling UVs; joined, each layer unwraps into
    # sensible islands instead of thousands of loose faces.
    bpy.ops.import_scene.gltf(filepath=SHIPPED, bone_heuristic="TEMPERANCE", merge_vertices=True)
    arm = bpy.data.objects["SoldierRig"]
    shell = bpy.data.objects["LOD0"]
    shell.name = "Shell"
    shell.hide_render = True
    shell.hide_viewport = True
    for b in arm.data.bones:
        if b.name not in [g.name for g in shell.vertex_groups]:
            raise RuntimeError(f"shell has no vertex group for {b.name}")
    return arm, shell


def dominant(obj):
    names = [g.name for g in obj.vertex_groups]
    out = []
    for v in obj.data.vertices:
        best = max(v.groups, key=lambda e: e.weight, default=None)
        out.append(names[best.group] if best else None)
    return out


def extract(shell, mats, name, coll):
    """A copy of the shell holding only the faces of the given material names (vertex groups kept, Rifle removed)."""
    obj = shell.copy()
    obj.data = shell.data.copy()
    obj.name = name
    obj.modifiers.clear()
    obj.parent = None
    obj.hide_render = obj.hide_viewport = False
    coll.objects.link(obj)
    keep = {i for i, m in enumerate(obj.data.materials) if m and m.name in mats}
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index not in keep], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()
    g = obj.vertex_groups.get("Rifle")
    if g is not None:
        obj.vertex_groups.remove(g)
    return obj


def delete_faces(obj, test):
    """Deletes faces where test(centre, dominant bones of its vertices) is true."""
    dom = dominant(obj)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    dead = [f for f in bm.faces if test(f.calc_center_median(), [dom[v.index] for v in f.verts],
                                       [v.co.z for v in f.verts])]
    bmesh.ops.delete(bm, geom=dead, context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()
    return len(dead)


def group_weights(obj):
    names = [g.name for g in obj.vertex_groups]
    return [{names[e.group]: e.weight for e in v.groups if e.weight > 0} for v in obj.data.vertices]


def smooth_torso(obj, iters=12, factor=0.5):
    """Irons the anatomy out of the shell jacket's torso (it was the body surface pushed out, made to sit under a
    plate carrier): repeated Laplacian smoothing of the non-arm, non-neck vertices, fading in at the edges of
    that region."""
    ws = group_weights(obj)
    share = []
    for w in ws:
        total = sum(w.values()) or 1.0
        arm = sum(x for k, x in w.items() if k in ARM_BONES) / total
        neck = (w.get("Neck", 0) + w.get("Head", 0)) / total
        share.append(max(0.0, 1.0 - 2.0 * arm - 2.0 * neck))
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    sel = [v for v in bm.verts if share[v.index] > 0.05 and not v.is_boundary]
    for _ in range(iters):
        new = {}
        for v in sel:
            nb = [e.other_vert(v).co for e in v.link_edges]
            if nb:
                avg = sum(nb, Vector()) / len(nb)
                new[v] = v.co.lerp(avg, factor * share[v.index])
        for v, co in new.items():
            v.co = co
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def inflate(obj, torso, arms, neck_fade=True, z_fade=None):
    """Pushes a kept layer out along its normals: `torso` metres on the body, `arms` on arm-weighted vertices,
    fading to nothing at the neck (and below z_fade=(z0, z1) if given)."""
    ws = group_weights(obj)
    for v, w in zip(obj.data.vertices, ws):
        total = sum(w.values()) or 1.0
        arm = sum(x for k, x in w.items() if k in ARM_BONES) / total
        neck = (w.get("Neck", 0) + w.get("Head", 0)) / total if neck_fade else 0.0
        d = torso * (1 - arm) + arms * arm
        d *= max(0.0, 1 - 1.6 * neck)
        if z_fade:
            z0, z1 = z_fade
            d *= min(1.0, max(0.0, (v.co.z - z0) / (z1 - z0)))
        v.co += v.normal * d


# ------------------------------------------------------------------------------------------------ surfaces

def bvh_of(objs, skip_arms=True):
    verts, polys = [], []
    for obj in objs:
        dom = dominant(obj) if skip_arms and obj.vertex_groups else None
        base = len(verts)
        mw = obj.matrix_world
        verts.extend(mw @ v.co for v in obj.data.vertices)
        for p in obj.data.polygons:
            if dom and sum(dom[i] in ARM_BONES for i in p.vertices) * 2 > len(p.vertices):
                continue
            polys.append([base + i for i in p.vertices])
    return BVHTree.FromPolygons(verts, polys)


def surface_at(bvh, z, theta, cx=0.0, r0=0.8):
    """Outermost surface point and normal of a horizontal ray from outside towards (cx, 0, z) at angle theta."""
    d = Vector((math.cos(theta), math.sin(theta), 0.0))
    hit = bvh.ray_cast(Vector((cx, 0, z)) + d * r0, -d, r0)
    if hit[0] is None:
        return None, None
    n = Vector(hit[1])
    if n.dot(d) < 0:
        n = -n
    return Vector(hit[0]), n


def ring_profile(bvh, z, n, cx=0.0):
    out = []
    for i in range(n):
        p, _ = surface_at(bvh, z, 2 * math.pi * i / n, cx)
        out.append((Vector((p.x - cx, p.y, 0)).length) if p else None)
    return out


def smooth_circular(vals, passes=2):
    v = list(vals)
    for _ in range(passes):
        v = [(v[i - 1] + 2 * v[i] + v[(i + 1) % len(v)]) / 4 for i in range(len(v))]
    return v


def grid_faces(b, rings, mat, closed=True, flip=False):
    n = len(rings[0])
    for i in range(len(rings) - 1):
        for k in range(n if closed else n - 1):
            k2 = (k + 1) % n
            q = [rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]]
            b.face(q[::-1] if flip else q, mat)


def finish(obj, flat=False):
    """Welds coincident vertices (so a part unwraps into whole islands, not loose faces), then sets normals: smooth
    from the geometry, or flat per face (bevelled kit boxes) through custom loop normals."""
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.to_mesh(me)
    bm.free()
    if flat:
        me.normals_split_custom_set(_loop_face_normals(me))
    else:
        me.normals_split_custom_set_from_vertices([n.vector.copy() for n in me.vertex_normals])
    return obj


def _loop_face_normals(me):
    out = [None] * len(me.loops)
    for p in me.polygons:
        for i in p.loop_indices:
            out[i] = p.normal.copy()
    return out


def new_obj(b, name, coll):
    obj = b.build(name)
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    coll.objects.link(obj)
    return obj


# ------------------------------------------------------------------------------------------------ weights

class WeightSource:
    """Weights of the shipped shell's body layers, sampled at any point (inverse-distance over the k nearest)."""

    def __init__(self, objs):
        self.items, torso_items = [], []
        for obj in objs:
            for v, w in zip(obj.data.vertices, group_weights(obj)):
                w = {k: x for k, x in w.items() if k != "Rifle"}
                if not w:
                    continue
                co = obj.matrix_world @ v.co
                self.items.append((co, w))
                if max(w, key=w.get) not in ARM_BONES:
                    torso_items.append((co, w))
        self.torso = torso_items
        self.kd_all = self._tree(self.items)
        self.kd_torso = self._tree(self.torso)

    @staticmethod
    def _tree(items):
        kd = KDTree(len(items))
        for i, (co, _) in enumerate(items):
            kd.insert(co, i)
        kd.balance()
        return kd

    def sample(self, co, torso=True, k=6):
        kd, items = (self.kd_torso, self.torso) if torso else (self.kd_all, self.items)
        acc = {}
        for _, i, d in kd.find_n(co, k):
            f = 1.0 / (d + 0.004) ** 2
            for name, w in items[i][1].items():
                acc[name] = acc.get(name, 0.0) + f * w
        return acc


def set_weights(obj, per_vertex):
    """per_vertex: list of {bone: weight}; keeps the four largest, normalised."""
    obj.vertex_groups.clear()
    groups = {}
    for i, w in enumerate(per_vertex):
        top = sorted(w.items(), key=lambda kv: -kv[1])[:4]
        s = sum(x for _, x in top)
        if s <= 0:
            raise RuntimeError(f"{obj.name}: vertex {i} has no weight")
        for name, x in top:
            if name == "Rifle":
                raise RuntimeError(f"{obj.name}: Rifle weight")
            g = groups.get(name) or obj.vertex_groups.new(name=name)
            groups[name] = g
            g.add([i], x / s, "REPLACE")


def weights_nearest(obj, src, torso=True):
    set_weights(obj, [src.sample(obj.matrix_world @ v.co, torso) for v in obj.data.vertices])


def weights_rigid(obj, src, anchor, torso=True):
    w = src.sample(Vector(anchor), torso, k=10)
    set_weights(obj, [w] * len(obj.data.vertices))


def weights_bone(obj, bone):
    set_weights(obj, [{bone: 1.0}] * len(obj.data.vertices))


def weights_skirt(obj, z_top):
    """Coat skirts: hips at the top, blending into the thighs (by side) further down, a little shin below the knee."""
    out = []
    for v in obj.data.vertices:
        z, y = v.co.z, v.co.y
        t = min(1.0, max(0.0, (z_top - z) / (z_top - KNEE_Z)))
        leg = 0.12 + 0.68 * t
        s = min(1.0, max(0.0, (y + 0.09) / 0.18))
        s = s * s * (3 - 2 * s)
        shin = 0.45 * min(1.0, max(0.0, (KNEE_Z + 0.03 - z) / 0.16))
        w = {"Hips": 1.0 - leg}
        for side, f in (("Left", s), ("Right", 1 - s)):
            if f > 0:
                w[f"{side}UpLeg"] = leg * f * (1 - shin)
                if shin > 0:
                    w[f"{side}Leg"] = leg * f * shin
        out.append({k: x for k, x in w.items() if x > 1e-4})
    set_weights(obj, out)


# ------------------------------------------------------------------------------------------------ garments

def skirt(name, coll, bvh, z_top, z_hem, flare, clear=0.012, thick=0.010, n_ang=44, n_rings=13, cx=0.0):
    """A coat skirt hanging from z_top to the hem: at least `clear` outside the body at every level, widening by
    `flare` (fraction of the top radius per metre of drop); outer and inner wall joined at the hem."""
    top = smooth_circular([r if r else 0.15 for r in ring_profile(bvh, z_top, n_ang, cx)], 3)
    radii = []
    prev = None
    for i in range(n_rings):
        z = z_top + (z_hem - z_top) * i / (n_rings - 1)
        body = ring_profile(bvh, z, n_ang, cx)
        r = [max(top[k] * (1 + flare * (z_top - z)) + clear, (body[k] + clear) if body[k] else 0.0)
             for k in range(n_ang)]
        r = smooth_circular(r, 3)
        r = [max(a, (body[k] + clear) if body[k] else 0.0) for k, a in enumerate(r)]
        if prev:
            r = [max(a, b) for a, b in zip(r, prev)]
        radii.append((z, r))
        prev = r
    b, bi = MeshBuilder(), MeshBuilder()
    mat = common.own_material(SET)
    outer, inner = [], []
    hem_in = []
    for z, r in radii:
        ring_o, ring_i = [], []
        for k in range(n_ang):
            a = 2 * math.pi * k / n_ang
            d = Vector((math.cos(a), math.sin(a), 0))
            ring_o.append(b.vertex(Vector((cx, 0, z)) + d * r[k], d, (0, 0)))
            ring_i.append(bi.vertex(Vector((cx, 0, z)) + d * (r[k] - thick), -d, (0, 0)))
        outer.append(ring_o)
        inner.append(ring_i)
    z, r = radii[-1]
    for k in range(n_ang):
        a = 2 * math.pi * k / n_ang
        d = Vector((math.cos(a), math.sin(a), 0))
        hem_in.append(b.vertex(Vector((cx, 0, z)) + d * (r[k] - thick), Vector((0, 0, -1)), (0, 0)))
    grid_faces(b, outer, mat, flip=True)
    grid_faces(b, [outer[-1], hem_in], mat, flip=True)
    grid_faces(bi, inner, mat, flip=False)
    return finish(new_obj(b, name, coll)), finish(new_obj(bi, name + "_lining", coll))


def repack(objs, low, factor=0.3):
    """Shrinks the UV islands of hidden linings to `factor`, then packs every island of the set again (relative
    scale kept), so visible cloth gets the texels."""
    for o in low:
        uv = o.data.uv_layers.active.data
        arr = np.zeros(len(uv) * 2, np.float32)
        uv.foreach_get("uv", arr)
        uv.foreach_set("uv", arr * factor)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, margin_method="FRACTION", margin=8 / MAP)
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")


def band(name, coll, bvh, z0, z1, offset, n_ang=48, cx=0.0, flare_top=0.0, rings=2, thick=0.008, inner=True):
    """A closed band (belt, collar) around the body between z0 and z1, `offset` outside the surface; top edge may
    flare out. Outer face, inner face and both edges."""
    b = MeshBuilder()
    mat = common.own_material(SET)
    rings_o, rings_i = [], []
    for j in range(rings + 1):
        t = j / rings
        z = z0 + (z1 - z0) * t
        prof = smooth_circular([r if r else 0.1 for r in ring_profile(bvh, z, n_ang, cx)], 2)
        ro, ri = [], []
        for k in range(n_ang):
            a = 2 * math.pi * k / n_ang
            d = Vector((math.cos(a), math.sin(a), 0))
            r = prof[k] + offset + flare_top * t * t
            ro.append(b.vertex(Vector((cx, 0, z)) + d * r, d, (0, 0)))
            ri.append(b.vertex(Vector((cx, 0, z)) + d * (r - thick), -d, (0, 0)))
        rings_o.append(ro)
        rings_i.append(ri)
    # rings go bottom -> top: the default winding faces out
    grid_faces(b, rings_o, mat)
    if inner:
        grid_faces(b, rings_i, mat, flip=True)
    grid_faces(b, [rings_o[0], rings_i[0]], mat, flip=True)
    grid_faces(b, [rings_o[-1], rings_i[-1]], mat)
    return finish(new_obj(b, name, coll))


def frame_at(bvh, z, theta, out=0.0, cx=0.0):
    """Matrix with x = tangent (left-going), y = outward normal (horizontal), z = up at the body surface."""
    p, n = surface_at(bvh, z, theta, cx)
    if p is None:
        raise RuntimeError(f"no surface at z={z} theta={math.degrees(theta):.0f}")
    n.z = 0
    n.normalize()
    up = Vector((0, 0, 1))
    t = up.cross(n).normalized()
    m = Matrix((t, n, up)).transposed().to_4x4()
    m.translation = p + n * out
    return m


def kit_box(b, m, size, centre=(0, 0, 0), bevel=0.006):
    """A bevelled box in a frame from frame_at: size (along tangent, outward, up); centre in that frame."""
    common.box(b, centre, size, common.own_material(SET), matrix=m, bevel=bevel)


def strap(name, coll, bvh, points, width, thick=0.004, offset=0.004, step=0.025):
    """A flat strap over the body through rough control points (each pulled onto the nearest surface)."""
    path = []
    for i in range(len(points) - 1):
        a, c = Vector(points[i]), Vector(points[i + 1])
        n = max(1, int((c - a).length / step))
        path += [a.lerp(c, j / n) for j in range(n)]
    path.append(Vector(points[-1]))
    snapped = []
    for p in path:
        loc, nrm, _, _ = bvh.find_nearest(p)
        snapped.append((Vector(loc), Vector(nrm).normalized()))
    # smooth positions a little
    pos = [s[0] for s in snapped]
    for _ in range(2):
        pos = [pos[0]] + [(pos[i - 1] + 2 * pos[i] + pos[i + 1]) / 4 for i in range(1, len(pos) - 1)] + [pos[-1]]
    b = MeshBuilder()
    mat = common.own_material(SET)
    rows = []
    for i, (p, (_, nrm)) in enumerate(zip(pos, snapped)):
        tan = (pos[min(i + 1, len(pos) - 1)] - pos[max(i - 1, 0)]).normalized()
        side = nrm.cross(tan).normalized()
        o = p + nrm * offset
        rows.append([b.vertex(o + side * width / 2 + nrm * thick, nrm, (0, 0)),
                     b.vertex(o - side * width / 2 + nrm * thick, nrm, (0, 0)),
                     b.vertex(o - side * width / 2, -side, (0, 0)),
                     b.vertex(o + side * width / 2, side, (0, 0))])
    for i in range(len(rows) - 1):
        r0, r1 = rows[i], rows[i + 1]
        b.face([r0[0], r0[1], r1[1], r1[0]], mat)
        b.face([r0[3], r0[0], r1[0], r1[3]], mat)
        b.face([r0[1], r0[2], r1[2], r1[1]], mat)
    return finish(new_obj(b, name, coll))


def helmet(name, coll, kind, n_phi=40):
    """M1 (round deep bowl, narrow level brim) or M42 (flared skirt over ears and neck, short visor)."""
    if kind == "m1":
        cx, crown, p_exp = 0.050, 1.806, 0.55

        def r_s(ph):
            a, bb = 0.148, 0.128
            return a * bb / math.sqrt((bb * math.cos(ph)) ** 2 + (a * math.sin(ph)) ** 2)

        def z_s(ph):
            return 1.6635 + 0.0195 * math.cos(ph)

        def r_e(ph):
            return r_s(ph) + 0.014

        def z_e(ph):
            return z_s(ph) - 0.006
        skirt_rings, q = 1, 1.0
    else:
        cx, crown, p_exp = 0.052, 1.800, 0.75

        def r_s(ph):
            a = 0.142 if math.cos(ph) > 0 else 0.138
            bb = 0.121
            return a * bb / math.sqrt((bb * math.cos(ph)) ** 2 + (a * math.sin(ph)) ** 2)

        def z_s(ph):
            return 1.696 + 0.004 * math.cos(ph)

        def r_e(ph):
            return r_s(ph) + 0.030 - 0.006 * math.cos(ph)

        def z_e(ph):
            return 1.688 - 0.100 * ((1 - math.cos(ph)) / 2) ** 0.32
        skirt_rings, q = 4, 1.7
    th = 0.007
    phis = [2 * math.pi * k / n_phi for k in range(n_phi)]

    def pt(ph, rho, z):
        return Vector((cx + rho * math.cos(ph), rho * math.sin(ph), z))
    # profile samples (rho, z) per phi, crown -> shoulder -> edge
    dome_u = [0.92, 0.8, 0.66, 0.5, 0.34, 0.18, 0.0]
    prof = []
    for ph in phis:
        col = []
        for u in dome_u:
            col.append((r_s(ph) * math.cos(u * math.pi / 2) ** p_exp,
                        z_s(ph) + (crown - z_s(ph)) * math.sin(u * math.pi / 2)))
        for j in range(1, skirt_rings + 1):
            t = j / skirt_rings
            col.append((r_s(ph) + (r_e(ph) - r_s(ph)) * t ** q, z_s(ph) + (z_e(ph) - z_s(ph)) * t))
        prof.append(col)
    b = MeshBuilder()
    mat = common.own_material(SET)
    n_prof = len(prof[0])
    outer = [[b.vertex(pt(ph, *prof[k][j]), (0, 0, 1), (0, 0)) for k, ph in enumerate(phis)] for j in range(n_prof)]
    top = b.vertex(Vector((cx, 0, crown + 0.001)), (0, 0, 1), (0, 0))
    for k in range(n_phi):
        b.face([top, outer[0][k], outer[0][(k + 1) % n_phi]], mat)
    grid_faces(b, outer, mat, flip=True)   # rings go crown -> edge
    # inner wall: the outer profile pulled in by the shell thickness, edge to crown (every other ring)
    inner_idx = list(range(n_prof - 1, -1, -1))
    inner_idx = [i for i in inner_idx if i == n_prof - 1 or i % 2 == 0 or i == 0]
    bi = MeshBuilder()
    inner = []
    for j in inner_idx:
        ring = []
        for k, ph in enumerate(phis):
            rho, z = prof[k][j]
            p = pt(ph, rho, z)
            n = (p - Vector((cx, 0, z_s(ph) - 0.04))).normalized()   # roughly the shell normal
            ring.append(bi.vertex(p - n * th, -n, (0, 0)))
        inner.append(ring)
    rho_e = [prof[k][-1] for k in range(n_phi)]
    lip = [b.vertex(pt(ph, max(rho_e[k][0] - th, 0.0), rho_e[k][1] + th * 0.5), (0, 0, -1), (0, 0))
           for k, ph in enumerate(phis)]
    grid_faces(b, [outer[-1], lip], mat, flip=True)
    grid_faces(bi, inner, mat, flip=True)
    itop = bi.vertex(Vector((cx, 0, crown - th)), (0, 0, -1), (0, 0))
    for k in range(n_phi):
        bi.face([itop, inner[-1][(k + 1) % n_phi], inner[-1][k]], mat)
    return finish(new_obj(b, name, coll)), finish(new_obj(bi, name + "_lining", coll))


def leggings(name, coll, bvh_legs, z0=0.11, z1=0.32, n_ang=24, offset=0.007):
    b = MeshBuilder()
    mat = common.own_material(SET)
    for side in (1, -1):
        knee = Vector((-0.018, 0.146 * side, 0.47))
        ankle = Vector((-0.067, 0.181 * side, 0.067))
        rings_o, rings_i = [], []
        for j in range(4):
            z = z0 + (z1 - z0) * j / 3
            t = (z - ankle.z) / (knee.z - ankle.z)
            c = ankle.lerp(knee, t)
            rr = []
            for k in range(n_ang):
                a = 2 * math.pi * k / n_ang
                d = Vector((math.cos(a), math.sin(a), 0))
                hit = bvh_legs.ray_cast(c + d * 0.12, -d, 0.12)
                rr.append((0.12 - hit[3]) if hit[0] else 0.06)
            rr = smooth_circular(rr, 2)
            ro, ri = [], []
            for k in range(n_ang):
                a = 2 * math.pi * k / n_ang
                d = Vector((math.cos(a), math.sin(a), 0))
                r = rr[k] + offset + (0.004 if j == 3 else 0.0)
                ro.append(b.vertex(c + d * r, d, (0, 0)))
                ri.append(b.vertex(c + d * (r - 0.004), -d, (0, 0)))
            rings_o.append(ro)
            rings_i.append(ri)
        grid_faces(b, rings_o, mat)   # bottom -> top
        grid_faces(b, rings_i, mat, flip=True)
        grid_faces(b, [rings_o[-1], rings_i[-1]], mat)
        grid_faces(b, [rings_o[0], rings_i[0]], mat, flip=True)
    return finish(new_obj(b, name, coll))


def canister(b, m, length=0.26, radius=0.054, ribs=9):
    """Fluted gas-mask canister along the frame's z axis (centre at the frame origin), lid at the top."""
    n = ribs * 2 + 1
    radii, pts = [], []
    for i in range(n + 2):
        t = i / (n + 1)
        z = -length / 2 + length * t
        r = radius * (1.0 + (0.045 if (i % 2 == 1 and 1 < i < n) else 0.0))
        if i >= n:
            r = radius * 1.06
        radii.append(r)
        pts.append(m @ Vector((0, 0, z)))
    rings = common.tube(b, pts, radii, common.own_material(SET), 14, cap_end=True)
    tip = b.vertex(pts[0] - (pts[1] - pts[0]).normalized() * radius * 0.25, pts[0] - pts[1], (0, 0))
    for s in range(14):
        b.face([rings[0][s + 1], rings[0][s], tip], common.own_material(SET))


# ------------------------------------------------------------------------------------------------ one body

def build_body(model, arm, shell_parts, src, root_coll):
    faction = model.split("_")[1]
    coll = bpy.data.collections.new(model + "_parts")
    root_coll.children.link(coll)
    parts = {}

    def keep(part, new_name=None):
        o = shell_parts[part].copy()
        o.data = shell_parts[part].data.copy()
        o.name = f"{model}.{new_name or part}"
        o.hide_viewport = o.hide_render = False
        coll.objects.link(o)
        finish(o)
        parts[new_name or part] = o
        return o

    for p in ("trousers", "gloves", "face", "eyes", "headover", "boots"):
        keep(p)
    coat_kind = {"soldier_us_jacket": None, "soldier_us_overcoat": "coat", "soldier_de_greatcoat": "coat",
                 "soldier_de_parka": "parka", "soldier_de_at_gunner": "parka"}[model]
    top = keep("jacket", coat_kind or "jacket")

    z_belt = 0.99 if faction == "us" else 0.985
    smooth_torso(top)
    if coat_kind is None:
        inflate(top, 0.008, 0.0)
    if coat_kind == "coat":
        inflate(top, 0.014, 0.005)
        z_top, z_hem, flare = 0.975, (0.50 if faction == "us" else 0.37), (0.30 if faction == "us" else 0.36)
    elif coat_kind == "parka":
        inflate(top, 0.020, 0.008)
        inflate(parts["trousers"], 0.010, 0.0, neck_fade=False, z_fade=(0.30, 0.42))
        z_top, z_hem, flare = 0.975, 0.665, 0.22
    if coat_kind:
        # the coat body hides the old jacket below the belt; trousers above the hem are inside the skirt
        delete_faces(top, lambda c, dom, zs: max(zs) < z_top - 0.035 and not any(d in ARM_BONES for d in dom))
        delete_faces(parts["trousers"], lambda c, dom, zs: min(zs) > z_hem + 0.06)
    body_bvh = bvh_of([top, parts["trousers"], parts["boots"]])
    if coat_kind:
        sk, lin = skirt(f"{model}.skirt", coll, body_bvh, z_top, z_hem, flare,
                        clear=0.012 if coat_kind == "coat" else 0.016)
        weights_skirt(sk, z_top)
        weights_skirt(lin, z_top)
        parts["skirt"], parts["skirt_lining"] = sk, lin
    garment_bvh = bvh_of([top] + ([parts["skirt"]] if coat_kind else []) + [parts["trousers"]])

    # collar / hood
    if coat_kind == "coat":
        neck_bvh = bvh_of([top, parts["headover"]])
        if faction == "de":
            col = band(f"{model}.collar", coll, neck_bvh, 1.44, 1.565, 0.012, cx=0.012, flare_top=0.02, rings=3)
        else:
            col = band(f"{model}.collar", coll, neck_bvh, 1.43, 1.525, 0.010, cx=0.012, flare_top=0.025, rings=2)
        weights_nearest(col, src, torso=True)
        parts["collar"] = col
    elif coat_kind == "parka":
        b = MeshBuilder()
        pts, rr = [], []
        for i in range(9):
            a = math.radians(105 + 150 * i / 8)
            pts.append(Vector((0.005 + 0.115 * math.cos(a), 0.118 * math.sin(a), 1.475 + 0.012 * math.sin(i / 8 * math.pi))))
            rr.append(0.034 + 0.030 * math.sin(i / 8 * math.pi))
        common.tube(b, pts, rr, common.own_material(SET), 12, cap_end=True)
        hood = finish(new_obj(b, f"{model}.hood", coll))
        weights_nearest(hood, src, torso=True)
        parts["hood"] = hood

    # helmet
    hel, hlin = helmet(f"{model}.helmet", coll, "m1" if faction == "us" else "m42")
    weights_bone(hel, "Head")
    weights_bone(hlin, "Head")
    parts["helmet"], parts["helmet_lining"] = hel, hlin

    # belt and kit
    belt_h = 0.058 if faction == "us" else 0.046
    belt = band(f"{model}.belt", coll, garment_bvh, z_belt - belt_h / 2, z_belt + belt_h / 2, 0.006, rings=1,
                inner=False)
    weights_nearest(belt, src)
    parts["belt"] = belt
    belt_bvh = bvh_of([belt], skip_arms=False)
    kit = {}

    def add_kit(part, fn, anchor):
        b = kit.setdefault(part, [MeshBuilder(), anchor])[0]
        fn(b)

    deg = math.radians
    if faction == "us":
        for side in (1, -1):
            for i in range(5):
                th = side * deg(28 + 15 * i)
                add_kit("pouches", lambda b, th=th: kit_box(b, frame_at(belt_bvh, z_belt, th, 0.016),
                                                            (0.058, 0.032, 0.074), (0, 0, -0.008), 0.006),
                        (0.12, 0, z_belt))
        add_kit("canteen", lambda b: kit_box(b, frame_at(garment_bvh, z_belt - 0.10, deg(-128), 0.042),
                                             (0.13, 0.075, 0.18), bevel=0.02), (-0.10, -0.12, z_belt - 0.05))
        add_kit("etool", lambda b: (kit_box(b, frame_at(garment_bvh, z_belt - 0.10, deg(132), 0.026),
                                            (0.15, 0.04, 0.21), bevel=0.012),
                                    kit_box(b, frame_at(garment_bvh, z_belt - 0.10, deg(132), 0.026),
                                            (0.035, 0.03, 0.17), (0, 0, 0.17), bevel=0.008)),
                (-0.10, 0.12, z_belt - 0.05))
        add_kit("pouches", lambda b: kit_box(b, frame_at(belt_bvh, z_belt, deg(100), 0.014),
                                             (0.09, 0.03, 0.07), (0, 0, -0.012), 0.006), (0.0, 0.17, z_belt))
        hv = frame_at(garment_bvh, 1.28, deg(180), 0.050)
        add_kit("haversack", lambda b: (kit_box(b, hv, (0.25, 0.09, 0.30), bevel=0.025),
                                        kit_box(b, hv, (0.22, 0.05, 0.10), (0, 0.012, -0.20), bevel=0.02)),
                (-0.15, 0, 1.30))
        for side in (1, -1):
            s = strap(f"{model}.straps{'L' if side > 0 else 'R'}", coll, bvh_of([top] + ([parts.get('collar')] if parts.get('collar') else [])),
                      [(0.13, 0.085 * side, z_belt + 0.01), (0.15, 0.10 * side, 1.20), (0.12, 0.115 * side, 1.38),
                       (0.03, 0.135 * side, 1.49), (-0.07, 0.115 * side, 1.45), (-0.12, 0.09 * side, 1.38)],
                      0.042, offset=0.005)
            weights_nearest(s, src)
            parts[s.name.split(".")[1]] = s
        legs = bvh_of([parts["trousers"], parts["boots"]], skip_arms=False)
        lg = leggings(f"{model}.leggings", coll, legs)
        weights_nearest(lg, src, torso=False)
        parts["leggings"] = lg
    else:
        add_kit("buckle", lambda b: kit_box(b, frame_at(belt_bvh, z_belt, 0.0, 0.004), (0.062, 0.01, 0.048),
                                            bevel=0.004), (0.13, 0, z_belt))
        if model != "soldier_de_at_gunner":
            for side in (1, -1):
                for i in range(3):
                    th = side * deg(20 + 13 * i)
                    add_kit("pouches", lambda b, th=th: kit_box(b, frame_at(belt_bvh, z_belt, th, 0.020),
                                                                (0.052, 0.040, 0.085), (0, 0, -0.012), 0.007),
                            (0.12, 0, z_belt))
        else:
            add_kit("holster", lambda b: kit_box(b, frame_at(garment_bvh, z_belt - 0.07, deg(55), 0.030),
                                                 (0.12, 0.045, 0.16), (0, 0, 0.0), 0.02),
                    (0.08, 0.15, z_belt - 0.04))
        add_kit("breadbag", lambda b: kit_box(b, frame_at(garment_bvh, z_belt - 0.11, deg(-118), 0.034),
                                              (0.24, 0.06, 0.17), bevel=0.02), (-0.06, -0.15, z_belt - 0.06))
        add_kit("canteen", lambda b: kit_box(b, frame_at(garment_bvh, z_belt - 0.13, deg(-150), 0.075),
                                             (0.11, 0.07, 0.17), bevel=0.028), (-0.12, -0.08, z_belt - 0.06))
        add_kit("etool", lambda b: (kit_box(b, frame_at(garment_bvh, z_belt - 0.12, deg(118), 0.026),
                                            (0.15, 0.035, 0.19), bevel=0.012),
                                    kit_box(b, frame_at(garment_bvh, z_belt - 0.12, deg(118), 0.026),
                                            (0.03, 0.03, 0.17), (0.02, 0.0, -0.17), bevel=0.008)),
                (-0.06, 0.15, z_belt - 0.06))
        add_kit("bayonet", lambda b: kit_box(b, frame_at(garment_bvh, z_belt - 0.14, deg(98), 0.022),
                                             (0.035, 0.022, 0.30), (0, 0, 0.0), 0.006), (0.0, 0.17, z_belt - 0.06))
        cm = frame_at(garment_bvh, z_belt - 0.12, deg(152), 0.068)
        tilt = Matrix.Rotation(deg(12), 4, "Y")
        add_kit("canister", lambda b: canister(b, cm @ tilt), (-0.13, 0.08, z_belt - 0.04))
        strap_bvh = bvh_of([top] + ([parts.get("collar")] if parts.get("collar") else [])
                           + ([parts.get("hood")] if parts.get("hood") else []))
        for side in (1, -1):
            s = strap(f"{model}.straps{'L' if side > 0 else 'R'}", coll, strap_bvh,
                      [(0.12, 0.085 * side, z_belt + 0.01), (0.15, 0.10 * side, 1.20), (0.12, 0.112 * side, 1.38),
                       (0.03, 0.135 * side, 1.49), (-0.08, 0.10 * side, 1.43), (-0.14, 0.03 * side, 1.30)],
                      0.034, offset=0.005)
            weights_nearest(s, src)
            parts[s.name.split(".")[1]] = s
        s = strap(f"{model}.strapsB", coll, strap_bvh, [(-0.14, 0.0, 1.31), (-0.14, 0.0, 1.15), (-0.13, 0.0, z_belt)],
                  0.036, offset=0.005)
        weights_nearest(s, src)
        parts["strapsB"] = s
    for part, (b, anchor) in kit.items():
        o = finish(new_obj(b, f"{model}.{part}", coll), flat=part != "canister")
        if part == "haversack":
            weights_nearest(o, src)   # follows the back when the spine bends (rigid stood off it in kneel_aim)
        else:
            weights_rigid(o, src, anchor)
        parts[part] = o
    for key, o in parts.items():
        o["fabric_part"] = ("straps" if key.startswith("straps") else "lining" if key.endswith("_lining")
                            else coat_kind if key == "skirt" else key)
    return coll, parts


# ------------------------------------------------------------------------------------------------ masks

def write_masks(obj, part_of_face):
    """COLOR_0 per corner: r snow allowance, g dirt, b cavity (ray cast against the body), a edge wear."""
    me = obj.data
    for c in list(me.color_attributes):
        me.color_attributes.remove(c)
    col = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    me.color_attributes.active_color = col
    bvh = BVHTree.FromObject(obj, bpy.context.evaluated_depsgraph_get())
    rng = np.random.default_rng(7)
    dirs = rng.normal(size=(10, 3))
    dirs /= np.linalg.norm(dirs, axis=1, keepdims=True)
    cav = np.ones(len(me.vertices))
    vn = [n.vector.copy() for n in me.vertex_normals]
    for v in me.vertices:
        n = vn[v.index]
        open_r = 0
        for d in dirs:
            d = Vector(d)
            if d.dot(n) < 0:
                d = -d
            if bvh.ray_cast(v.co + n * 0.003, d, 0.18)[0] is None:
                open_r += 1
        cav[v.index] = 0.3 + 0.7 * open_r / len(dirs)
    data = np.zeros((len(me.loops), 4), dtype=np.float32)
    for poly in me.polygons:
        part = part_of_face[poly.index]
        snow, dirt0, wear = MASKS.get(part, MASKS["default"])
        for li in poly.loop_indices:
            v = me.vertices[me.loops[li].vertex_index]
            z = v.co.z
            dirt = max(dirt0, 0.7 * min(1.0, max(0.0, (0.5 - z) / 0.4)))
            if part in ("skirt",) and z < 0.75:
                dirt = max(dirt, 0.35 * min(1.0, (0.75 - z) / 0.3))
            w = wear
            if part == "helmet":
                w = 0.55 if z < 1.70 and v.co.x > 0.15 or z < 1.66 else 1.0
            data[li] = (snow, min(1.0, dirt), cav[v.index], w)
    col.data.foreach_set("color", data.ravel())


# ------------------------------------------------------------------------------------------------ maps

def write_png_array(path, arr):
    arr = np.ascontiguousarray(arr.astype(np.uint8))
    h, w, c = arr.shape
    raw = b"".join(b"\0" + arr[y].tobytes() for y in range(h))

    def chunk(kind, data):
        import struct
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    import struct
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as fh:
        fh.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6 if c == 4 else 2, 0, 0, 0))
                 + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b""))


def raster_ids(parts_order, objs, size):
    """Part index per pixel of the shared 0..1 square (PNG row 0 = v 1, as Blender saves), dilated 6 px."""
    img = np.full((size, size), -1, dtype=np.int16)
    for pid, name in enumerate(parts_order):
        obj = objs[name]
        me = obj.data
        uv = me.uv_layers.active.data
        for poly in me.polygons:
            li = list(poly.loop_indices)
            pts = [(uv[i].uv.x * size - 0.5, (1 - uv[i].uv.y) * size - 0.5) for i in li]
            for k in range(1, len(pts) - 1):
                tri = np.array([pts[0], pts[k], pts[k + 1]])
                x0, y0 = np.floor(tri.min(0)).astype(int)
                x1, y1 = np.ceil(tri.max(0)).astype(int)
                x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, size - 1), min(y1, size - 1)
                if x1 < x0 or y1 < y0:
                    continue
                xs, ys = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
                (ax, ay), (bx, by), (cx, cy) = tri
                det = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
                if abs(det) < 1e-12:
                    continue
                l1 = ((by - cy) * (xs - cx) + (cx - bx) * (ys - cy)) / det
                l2 = ((cy - ay) * (xs - cx) + (ax - cx) * (ys - cy)) / det
                inside = (l1 >= -0.02) & (l2 >= -0.02) & (1 - l1 - l2 >= -0.02)
                img[ys[inside], xs[inside]] = pid
    for _ in range(6):
        empty = img < 0
        if not empty.any():
            break
        grown = img.copy()
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            sh = np.roll(np.roll(img, dy, 0), dx, 1)
            take = empty & (grown < 0) & (sh >= 0)
            grown[take] = sh[take]
        img = grown
    return img


def placeholder_maps(model, faction, parts_order, img):
    """Flat part colours (Diffuse), flat normal, AO 1 / part roughness / metal 0. Only replaces files that are
    still this script's placeholders (or missing)."""
    folder = common.own_set_dir(model, SET)
    reg_path = os.path.join(WORK, "placeholder_hashes.json")
    reg = json.load(open(reg_path)) if os.path.exists(reg_path) else {}
    size = img.shape[0]
    pal = np.array([COLOUR[faction].get(p, (128, 128, 128)) for p in parts_order] + [(0, 0, 0)], dtype=np.uint8)
    rough = np.array([round(255 * ROUGH.get(p, 0.9)) for p in parts_order] + [230], dtype=np.uint8)
    idx = np.where(img < 0, len(parts_order), img)
    diffuse = np.concatenate([pal[idx], np.full((size, size, 1), 255, np.uint8)], 2)
    nor = np.zeros((size, size, 4), np.uint8)
    nor[...] = (128, 128, 255, 255)
    arm = np.zeros((size, size, 4), np.uint8)
    arm[..., 0] = 255
    arm[..., 1] = rough[idx]
    arm[..., 3] = 255
    wrote = []
    for kind, arr in (("Diffuse", diffuse), ("nor_gl", nor), ("arm", arm)):
        path = os.path.join(folder, kind + ".png")
        key = os.path.relpath(path, common.PROJECT).replace("\\", "/")
        if os.path.exists(path):
            h = hashlib.sha1(open(path, "rb").read()).hexdigest()
            if reg.get(key) != h:
                log(f"{key}: not a placeholder of this script (texturer's map?), left alone")
                continue
        write_png_array(path, arr)
        reg[key] = hashlib.sha1(open(path, "rb").read()).hexdigest()
        wrote.append(kind)
    os.makedirs(WORK, exist_ok=True)
    with open(reg_path, "w") as f:
        json.dump(reg, f, indent=1)
    log(f"{model}: placeholder maps {wrote or 'kept'}")


# ------------------------------------------------------------------------------------------------ clips (review)

def read_wlanim(path):
    import struct
    data = open(path, "rb").read()
    assert data[:4] == b"WLAN"
    _, J, N, fps, flags = struct.unpack_from("<IIIfI", data, 4)
    at, names, parents = 24, [], []
    for _ in range(J):
        n = data[at]
        at += 1
        names.append(data[at:at + n].decode())
        at += n
        parents.append(struct.unpack_from("<i", data, at)[0])
        at += 4
    arr = np.frombuffer(data, dtype="<f4", offset=at).reshape(N, 3 + 4 * J).astype(float)
    return names, parents, arr[:, :3], arr[:, 3:].reshape(N, J, 4)


def quat_to_mat(q):
    x, y, z, w = q / np.linalg.norm(q)
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


SKIN = None


def shipped_skin():
    global SKIN
    if SKIN is None:
        js, binary = export_body.read_glb(SHIPPED)
        f = export_body.skin_facts(js, binary)
        ibm = np.array([np.array(m).reshape(4, 4).T for m in f["ibm"]])
        bind = np.linalg.inv(ibm)
        rest_t = np.array([(np.linalg.inv(bind[p]) @ bind[k])[:3, 3] if p >= 0 else bind[k][:3, 3]
                           for k, p in enumerate(f["parents"])])
        SKIN = (f["names"], f["parents"], ibm, rest_t)
    return SKIN


GAME_FROM_BL = np.array([[1.0, 0, 0, 0], [0, 0, 1, 0], [0, -1, 0, 0], [0, 0, 0, 1]])


def clip_skin_matrices(clip, frac):
    """{joint: 4x4 Blender-space skin matrix} at a fraction of the clip, with the game's decoding."""
    names, parents, ibm, rest_t = shipped_skin()
    cn, cp, root, quats = read_wlanim(os.path.join(ANIM, clip + ".wlanim"))
    t = int(round(frac * (len(root) - 1)))
    G = {}
    out = {}
    for k, name in enumerate(names):
        if name not in cn:
            q = np.array([0, 0, 0, 1.0])
        else:
            q = quats[t, cn.index(name)]
        m = np.eye(4)
        m[:3, :3] = quat_to_mat(q)
        p = parents[k]
        m[:3, 3] = root[t] if p < 0 else rest_t[k]
        G[k] = m if p < 0 else G[p] @ m
        S = G[k] @ ibm[k]
        out[name] = np.linalg.inv(GAME_FROM_BL) @ S @ GAME_FROM_BL
    return out


def pose_rig(rig, mats):
    for pb in rig.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    if mats is None:
        return
    depth = {}
    for b in rig.data.bones:
        d, p = 0, b.parent
        while p:
            d, p = d + 1, p.parent
        depth[b.name] = d
    for level in range(max(depth.values()) + 1):
        for pb in rig.pose.bones:
            if depth[pb.name] == level:
                pb.matrix = Matrix(mats[pb.name].tolist()) @ pb.bone.matrix_local
        bpy.context.view_layer.update()


# ------------------------------------------------------------------------------------------------ review renders

def review_material(model):
    name = f"review.{model}"
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(os.path.join(common.own_set_dir(model, SET), "Diffuse.png"), check_existing=False)
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(vc.outputs[0], sep.inputs[0])
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type = "RGBA"
    mul.blend_type = "MULTIPLY"
    mul.inputs[0].default_value = 1.0
    nt.links.new(tex.outputs[0], mul.inputs[6])
    nt.links.new(sep.outputs[2], mul.inputs[7])
    nt.links.new(mul.outputs[2], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.85
    return mat


def render_setup():
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 16
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 3
    sc.render.threads_mode = "FIXED"
    sc.render.threads = 8
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    world = bpy.data.worlds.new("sky")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.62, 0.7, 0.92, 1.0)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.8
    sc.world = world
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 4.0
    sun.data.color = (1.0, 0.92, 0.8)
    sun.data.angle = math.radians(2)
    sun.rotation_euler = (math.radians(55), 0, math.radians(140))
    sc.collection.objects.link(sun)
    bpy.ops.mesh.primitive_plane_add(size=200)
    g = bpy.context.active_object
    g.name = "ground"
    gm = bpy.data.materials.new("snow_ground")
    gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.78, 0.8, 0.85, 1)
    gm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
    g.data.materials.append(gm)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    return cam


def shoot(cam, path, target, az, el, dist, res=(640, 860), lens=50):
    sc = bpy.context.scene
    a, e = math.radians(az), math.radians(el)
    t = Vector(target)
    cam.location = t + Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))) * dist
    cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = lens
    cam.data.clip_end = 500
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.filepath = path
    t0 = time.time()
    bpy.ops.render.render(write_still=True)
    log(f"render {os.path.basename(path)} {time.time() - t0:.1f}s")


# ------------------------------------------------------------------------------------------------ main

def main():
    args = common.script_args()
    secs = int(args[args.index("--max-seconds") + 1]) if "--max-seconds" in args else 1500
    watchdog(secs)
    models = args[args.index("--models") + 1].split(",") if "--models" in args else list(MODELS)
    render = "--no-render" not in args
    os.makedirs(WORK, exist_ok=True)
    os.makedirs(REVIEW, exist_ok=True)
    arm, shell = import_shell()
    root = bpy.context.scene.collection
    pristine = bpy.data.collections.new("shell_layers")
    root.children.link(pristine)
    shell_parts = {KEEP[m]: extract(shell, {m}, f"shell.{KEEP[m]}", pristine) for m in KEEP}
    src = WeightSource(list(shell_parts.values()))
    for o in shell_parts.values():
        o.hide_render = True
        o.hide_viewport = True
    report = {}
    finals = {}
    for model in models:
        t0 = time.time()
        faction = model.split("_")[1]
        coll, parts = build_body(model, arm, shell_parts, src, root)
        order = sorted(parts)
        # one own set for the body; unique unwrap shared by all parts
        for o in parts.values():
            o.data.materials.clear()
            o.data.materials.append(common.own_material(SET))
            for c in list(o.data.color_attributes):
                o.data.color_attributes.remove(c)
        common.unwrap_own([parts[n] for n in order], margin_px=8, size=MAP)
        repack([parts[n] for n in order], [parts[n] for n in order if n.endswith("_lining")], 0.3)
        fabric_names = sorted({parts[n]["fabric_part"] for n in order})
        img = raster_ids(order, parts, MAP)
        fab_img = np.full(img.shape, -1, np.int16)
        for pid, n in enumerate(order):
            fab_img[img == pid] = fabric_names.index(parts[n]["fabric_part"])
        placeholder_maps(model, faction, fabric_names, fab_img)
        pal = np.array(ID_PALETTE[:len(fabric_names)] + [(0, 0, 0)], np.uint8)
        write_png_array(os.path.join(WORK, f"{model}_parts.png"), pal[np.where(fab_img < 0, len(fabric_names), fab_img)])
        # join a copy of the parts into LOD0 (the parts stay for the texturer)
        copies = []
        for n in order:
            o = parts[n].copy()
            o.data = parts[n].data.copy()
            root.objects.link(o)
            a = o.data.attributes.new("fabric_id", "INT", "FACE")
            a.data.foreach_set("value", [fabric_names.index(parts[n]["fabric_part"])] * len(o.data.polygons))
            copies.append(o)
        bpy.ops.object.select_all(action="DESELECT")
        for o in copies:
            o.select_set(True)
        bpy.context.view_layer.objects.active = copies[0]
        bpy.ops.object.join()
        lod = bpy.context.view_layer.objects.active
        lod.name = "LOD0"
        ids = [0] * len(lod.data.polygons)
        lod.data.attributes["fabric_id"].data.foreach_get("value", ids)
        write_masks(lod, [fabric_names[i] for i in ids])
        lod.parent = arm
        mod = lod.modifiers.new("Armature", "ARMATURE")
        mod.object = arm
        dens = common.texel_density([lod], model, size=MAP)
        tris = common.triangle_count(lod)
        export_body.export_body(lod, arm, model)
        lod.name = f"{model}.LOD0"
        for c in list(lod.users_collection):
            c.objects.unlink(lod)
        out_coll = bpy.data.collections.new(model)
        root.children.link(out_coll)
        out_coll.objects.link(lod)
        finals[model] = lod
        report[model] = {"triangles": common.triangle_count(lod), "density_px_per_m": dens,
                         "parts": {n: {"fabric": FABRIC.get(parts[n]["fabric_part"], parts[n]["fabric_part"]),
                                       "id_colour": ID_PALETTE[fabric_names.index(parts[n]["fabric_part"])],
                                       "fabric_part": parts[n]["fabric_part"],
                                       "triangles": common.triangle_count(parts[n])} for n in order}}
        log(f"{model}: {tris} -> {report[model]['triangles']} triangles, {time.time() - t0:.0f}s")
        for o in parts.values():
            o.hide_render = True
    with open(os.path.join(WORK, "parts.json"), "w") as f:
        json.dump(report, f, indent=1)
    arm.hide_render = True
    common.save_work(BLEND_NAME)
    log("saved", os.path.join(common.WORK, BLEND_NAME + ".blend"))
    if render:
        review(arm, finals)
    log("done")
    sys.stdout.flush()
    os._exit(0)


def review(arm, finals):
    cam = render_setup()
    rigs, views = {}, {}
    for i, (model, lod) in enumerate(finals.items()):
        v = lod.copy()
        v.data = lod.data.copy()
        v.data.materials.clear()
        v.data.materials.append(review_material(model))
        rig = arm.copy()
        bpy.context.scene.collection.objects.link(rig)
        bpy.context.scene.collection.objects.link(v)
        rig.location = (0, 0, 0)
        v.parent = rig
        v.modifiers["Armature"].object = rig
        rig.hide_render = True
        rigs[model], views[model] = rig, v
        lod.hide_render = True
    models = list(finals)

    def only(ms, spread=1.1):
        for k, m in enumerate(models):
            on = m in ms
            views[m].hide_render = not on
            rigs[m].location = (0, (k - (len(models) - 1) / 2) * -spread, 0) if len(ms) > 1 else (0, 0, 0)
        bpy.context.view_layer.update()

    for m in models:
        only([m])
        for r in rigs.values():
            pose_rig(r, None)
        shoot(cam, os.path.join(REVIEW, f"{m}_front.png"), (0, 0, 0.95), 25, 8, 3.6)
        shoot(cam, os.path.join(REVIEW, f"{m}_back.png"), (0, 0, 0.95), 205, 14, 3.6)
        for clip, frac in (("run", 0.3), ("kneel_aim", 0.9)):
            mats = clip_skin_matrices(clip, frac)
            pose_rig(rigs[m], mats)
            hip = rigs[m].matrix_world @ rigs[m].pose.bones["Hips"].head
            shoot(cam, os.path.join(REVIEW, f"{m}_{clip}.png"), (hip.x, hip.y, 0.75), 60, 10, 3.6)
        pose_rig(rigs[m], None)
    only(models)
    shoot(cam, os.path.join(REVIEW, "lineup_close.png"), (0, 0, 0.95), 15, 8, 7.5, res=(1400, 700), lens=50)
    mats = clip_skin_matrices("idle_ready", 0.5)
    for m in models:
        pose_rig(rigs[m], mats)
    shoot(cam, os.path.join(REVIEW, "lineup_game.png"), (0, 0, 0.9), 20, 40, 45, res=(1280, 720), lens=50)
    mats = clip_skin_matrices("run", 0.3)
    for m in models:
        pose_rig(rigs[m], mats)
    hip = rigs[models[0]].pose.bones["Hips"].head
    shoot(cam, os.path.join(REVIEW, "lineup_game_run.png"), (hip.x, 0, 0.9), 200, 40, 45, res=(1280, 720), lens=50)


if __name__ == "__main__":
    main()
