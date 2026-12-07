"""B11 (v0.1.2): the shipped soldier_skinned.glb is no longer this script's 29-joint rig: it is on the 39-joint Mixamo layout
(tools/mixamo/skeleton.json, made by tools/mixamo/make_rig.py). Running this again needs that step after it.

The look test's infantryman (task 6): one rigged soldier in winter combat kit, posed four ways, two factions.

Run (always with --disable-autoexec: the base mesh comes from a downloaded .blend):
    blender -b --factory-startup --disable-autoexec --python tools/blender/build_soldier.py [-- --preview [--gpu]]
Writes assets/models/soldier_<pose>.glb (faction A) and soldier_<pose>_b.glb (faction B) for the poses run,
kneel_aim, prone and crouch_walk, assets/models/soldier_contacts.json (where each pose touches the ground), and
E:\\Dirtside-data\\blender\\soldier.blend: the rest-pose mesh skinned to the rig (armature modifier kept), the
rifle, and one action per pose, ready for motion capture in stage 2.

Base body: "Body Male - Realistic" by Dan Ulrich from the Blender Studio Human Base Meshes bundle v1.4.1 (CC0),
appended from E:\\Dirtside-data\\downloads\\human-base\\unpacked\\ (base level of its multires; nothing else from
the bundle is used). Everything else is built here: the clothes are the body surface pushed out with procedural
folds (jacket with hem / cuff / collar lips, trousers bloused into boots, gloves, neck gaiter), boots with soles,
helmet with cover, band, rails and strap, plate carrier with cummerbund, shoulder straps and pouches, belt kit,
assault pack with a bedroll, and an invented carbine.

Rig: a standard humanoid skeleton (Hips, Spine, Spine1, Spine2, Neck, Head, Left/Right Shoulder, Arm, ForeArm,
Hand, HandThumb1, HandIndex1/2, UpLeg, Leg, Foot, ToeBase; the common mocap naming), joints found from the base
mesh's face sets, weights painted from the face-set regions and smoothed over the surface. Poses are set from joint
targets: spine and head by rotations, arms and legs by two-bone IK to the rifle grips and the ground, hands oriented
to the grips with curled fingers. After posing, each pose is shifted so its lowest point is on the ground (z = 0).

Model space of the exported poses: front = +X (game +X), up = game +Y, origin on the ground under the body.
Vertex colour: r snow allowance (low: soldiers move), g dirt (boots, knees, lower legs), b cavity.
"""
import json
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

sys.path.insert(0, os.path.dirname(__file__))
import common  # noqa: E402
from common import MeshBuilder  # noqa: E402

BUNDLE = r"E:\Dirtside-data\downloads\human-base\unpacked\human-base-meshes-bundle-v1.4.1\human_base_meshes_bundle.blend"
BODY = "GEO-body_male_realistic"
SCALE = 1.05            # 1.69 m base -> 1.775 m soldier
POSES = ("run", "kneel_aim", "prone", "crouch_walk")
CLOTH_TILE = 0.5        # cloth texture repeats every 0.5 m
UVS_CLOTH = 1.0 / CLOTH_TILE

# Face sets of the base body (printed from the bundle): character's left = +x, front = -y.
HEAD_SETS = {17, 2, 3, 4, 5, 6, 7, 8, 22}
CHEST, BELLY, PELVIS = 1, 19, 18
UPARM = {"L": 21, "R": 20}
FORE = {"L": 12, "R": 11}
HAND = {"L": 9, "R": 10}
THIGH = {"L": 24, "R": 23}
SHIN = {"L": 15, "R": 16}
FOOT = {"L": 14, "R": 13}

FACTIONS = {
    # Linear tints. Cloth / leather textures are bright neutrals (about 0.7 / 0.5 linear), so a tint is roughly the
    # wanted colour divided by that. A: dark green kit (reads dark on snow). B: grey-blue with coyote tan gear.
    "a": {"cloth.jacket": (0.120, 0.145, 0.078), "cloth.trousers": (0.110, 0.132, 0.072),
          "cloth.vest": (0.205, 0.200, 0.120), "cloth.pouch": (0.190, 0.188, 0.112),
          "cloth.helmet": (0.135, 0.155, 0.085), "cloth.band": (0.50, 0.36, 0.11), "cloth.gaiter": (0.16, 0.16, 0.13),
          "cloth.pack": (0.150, 0.160, 0.095), "cloth.roll": (0.20, 0.19, 0.14),
          "leather.boots": (0.16, 0.12, 0.085), "leather.gloves": (0.20, 0.18, 0.14),
          "leather.straps": (0.13, 0.13, 0.085), "skin": (1.0, 1.0, 1.0),
          "paint.gun": (0.045, 0.045, 0.045), "leather.polymer": (0.06, 0.06, 0.058), "leather.eye": (0.07, 0.06, 0.055)},
    "b": {"cloth.jacket": (0.34, 0.38, 0.42), "cloth.trousers": (0.30, 0.33, 0.37),
          "cloth.vest": (0.40, 0.30, 0.18), "cloth.pouch": (0.38, 0.285, 0.17),
          "cloth.helmet": (0.36, 0.28, 0.17), "cloth.band": (0.85, 0.85, 0.82), "cloth.gaiter": (0.22, 0.22, 0.22),
          "cloth.pack": (0.36, 0.27, 0.16), "cloth.roll": (0.12, 0.13, 0.12),
          "leather.boots": (0.18, 0.12, 0.08), "leather.gloves": (0.09, 0.09, 0.09),
          "leather.straps": (0.33, 0.25, 0.15), "skin": (1.0, 1.0, 1.0),
          "paint.gun": (0.045, 0.045, 0.045), "leather.polymer": (0.06, 0.06, 0.058), "leather.eye": (0.07, 0.06, 0.055)},
}

SKIN_VIEW = (0.36, 0.23, 0.17)
EYE_R, EYE_BACK = 0.0125, 0.011   # eyeball radius and how far behind the eye face set's centre it sits   # linear mean of assets/textures/skin/Diffuse (for flat review renders only)

BONES = ["Hips", "Spine", "Spine1", "Spine2", "Neck", "Head"]
for _s in ("Left", "Right"):
    BONES += [f"{_s}Shoulder", f"{_s}Arm", f"{_s}ForeArm", f"{_s}Hand", f"{_s}HandThumb1", f"{_s}HandIndex1",
              f"{_s}HandIndex2", f"{_s}UpLeg", f"{_s}Leg", f"{_s}Foot", f"{_s}ToeBase"]
PARENT = {"Spine": "Hips", "Spine1": "Spine", "Spine2": "Spine1", "Neck": "Spine2", "Head": "Neck"}
for _s in ("Left", "Right"):
    PARENT.update({f"{_s}Shoulder": "Spine2", f"{_s}Arm": f"{_s}Shoulder", f"{_s}ForeArm": f"{_s}Arm",
                   f"{_s}Hand": f"{_s}ForeArm", f"{_s}HandThumb1": f"{_s}Hand", f"{_s}HandIndex1": f"{_s}Hand",
                   f"{_s}HandIndex2": f"{_s}HandIndex1", f"{_s}UpLeg": "Hips", f"{_s}Leg": f"{_s}UpLeg",
                   f"{_s}Foot": f"{_s}Leg", f"{_s}ToeBase": f"{_s}Foot"})
SIDE = {"L": "Left", "R": "Right"}


def V(*a):
    return Vector(a)


# ================================================================================================ base body

def safety_check():
    prefs = bpy.context.preferences.filepaths
    if prefs.use_scripts_auto_execute:
        raise SystemExit("Refusing to run: start Blender with --factory-startup --disable-autoexec (the base mesh comes "
                         "from a downloaded .blend).")


def load_body():
    """Appends only the realistic male body (no scripts run: autoexec is off) and returns plain arrays."""
    with bpy.data.libraries.load(BUNDLE, link=False) as (src, dst):
        if BODY not in src.objects:
            raise SystemExit(f"{BODY} not found in {BUNDLE}")
        dst.objects = [BODY]
    obj = dst.objects[0]
    mesh = obj.data
    verts = np.array([v.co[:] for v in mesh.vertices]) * SCALE
    faces = [tuple(p.vertices) for p in mesh.polygons]
    fs_attr = mesh.attributes[".sculpt_face_set"]
    facesets = np.array([fs_attr.data[i].value for i in range(len(faces))])
    uv_layer = mesh.uv_layers["UVMap"]
    loop_uv = [tuple(uv_layer.data[li].uv) for li in range(len(mesh.loops))]
    face_loops = [list(p.loop_indices) for p in mesh.polygons]
    # UDIM tiles have different densities: rescale each tile's UVs to metres (then to cloth tiles).
    tile_scale = {}
    sums = {}
    for f_i, (f, loops) in enumerate(zip(faces, face_loops)):
        for a, b in zip(range(len(f)), list(range(1, len(f))) + [0]):
            ua, ub = Vector(loop_uv[loops[a]]), Vector(loop_uv[loops[b]])
            du = (ua - ub).length
            if du < 1e-7:
                continue
            tile = (math.floor(ua.x), math.floor(ua.y))
            d3 = np.linalg.norm(verts[f[a]] - verts[f[b]])
            sums.setdefault(tile, []).append(d3 / du)
    for tile, vals in sums.items():
        tile_scale[tile] = float(np.median(vals))
    face_uvs = []
    for f, loops in zip(faces, face_loops):
        uvs = []
        for li in loops:
            u = Vector(loop_uv[li])
            tile = (math.floor(u.x), math.floor(u.y))
            s = tile_scale.get(tile, 0.5)
            uvs.append(((u.x - tile[0]) * s * UVS_CLOTH + tile[0] * 7.31, (u.y - tile[1]) * s * UVS_CLOTH + tile[1] * 3.17))
        face_uvs.append(uvs)
    bpy.data.objects.remove(obj)
    bpy.data.meshes.remove(mesh)
    return verts, faces, facesets, face_uvs


class Body:
    """The base body as arrays plus adjacency, regions and the rest-pose joints."""

    def __init__(self):
        self.v, self.f, self.fs, self.fuv = load_body()
        n = len(self.v)
        self.vfaces = [[] for _ in range(n)]
        for i, f in enumerate(self.f):
            for vi in f:
                self.vfaces[vi].append(i)
        self.nbrs = [set() for _ in range(n)]
        for f in self.f:
            for a in range(len(f)):
                self.nbrs[f[a]].add(f[a - 1])
                self.nbrs[f[a]].add(f[(a + 1) % len(f)])
        self.region = self.classify_faces()
        self.vregion = self.vertex_regions()
        self.normals = self.vertex_normals(self.v)
        self.joints = self.find_joints()

    def classify_faces(self):
        """Face -> region name ('head', 'chest', 'belly', 'pelvis', 'uparm_L', 'fore_L', 'hand_L', 'thigh_L',
        'shin_L', 'foot_L', ...). Unknown face sets (fingers, toes) go by position."""
        known = {CHEST: "chest", BELLY: "belly", PELVIS: "pelvis"}
        for s in ("L", "R"):
            known[UPARM[s]] = f"uparm_{s}"
            known[FORE[s]] = f"fore_{s}"
            known[HAND[s]] = f"hand_{s}"
            known[THIGH[s]] = f"thigh_{s}"
            known[SHIN[s]] = f"shin_{s}"
            known[FOOT[s]] = f"foot_{s}"
        for h in HEAD_SETS:
            known[h] = "head"
        out = []
        for f, s in zip(self.f, self.fs):
            if int(s) in known:
                out.append(known[int(s)])
                continue
            c = self.v[list(f)].mean(0)
            side = "L" if c[0] > 0 else "R"
            if c[2] < 0.12 * SCALE:
                out.append(f"foot_{side}")
            elif abs(c[0]) > 0.3 * SCALE and c[2] < 0.95 * SCALE:
                out.append(f"hand_{side}")
            elif c[2] > 1.35 * SCALE:
                out.append("head")
            else:
                out.append("chest")
        return out

    def vertex_regions(self):
        vr = []
        for vi in range(len(self.v)):
            regs = [self.region[f] for f in self.vfaces[vi]]
            vr.append(max(set(regs), key=regs.count))
        return vr

    def vertex_normals(self, pos):
        n = np.zeros_like(pos)
        for f in self.f:
            p = pos[list(f)]
            fn = np.cross(p[2] - p[0], p[3 % len(f)] - p[1]) if len(f) == 4 else np.cross(p[1] - p[0], p[2] - p[0])
            for vi in f:
                n[vi] += fn
        ln = np.linalg.norm(n, axis=1, keepdims=True)
        return n / np.maximum(ln, 1e-12)

    def boundary(self, ra, rb):
        """Centroid of vertices touching faces of both region sets."""
        ra = {ra} if isinstance(ra, str) else set(ra)
        rb = {rb} if isinstance(rb, str) else set(rb)
        pts = [self.v[vi] for vi in range(len(self.v))
               if any(self.region[f] in ra for f in self.vfaces[vi]) and any(self.region[f] in rb for f in self.vfaces[vi])]
        if not pts:
            raise RuntimeError(f"no boundary between {ra} and {rb}")
        return Vector(np.mean(pts, axis=0))

    def region_points(self, reg):
        return np.array([self.v[vi] for vi in range(len(self.v)) if self.vregion[vi] == reg])

    def find_joints(self):
        j = {}
        hip = {s: self.boundary("pelvis", f"thigh_{s}") for s in ("L", "R")}
        j["hips"] = (hip["L"] + hip["R"]) / 2 + V(0, 0.01, 0.06)
        j["spine_a"] = self.boundary("pelvis", "belly") + V(0, 0.02, 0)
        j["spine_b"] = self.boundary("belly", "chest") + V(0, 0.03, 0)
        j["neck"] = self.boundary("head", "chest") + V(0, 0.01, 0.0)
        j["spine_c"] = j["spine_b"].lerp(j["neck"], 0.45) + V(0, 0.01, 0)
        head_pts = self.region_points("head")
        top = head_pts[:, 2].max()
        crown = head_pts[head_pts[:, 2] > top - 0.15]
        lo, hi = crown.min(0), crown.max(0)
        j["helmet_c"] = V((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2 + 0.004, top - 0.105)
        j["helmet_r"] = V((hi[0] - lo[0]) / 2 + 0.03, (hi[1] - lo[1]) / 2 + 0.028, 0.133)
        face_pts = lambda sid: self.v[sorted({vi for f, s in zip(self.f, self.fs) if s == sid for vi in f})]  # noqa: E731
        j["nose_z"] = float(face_pts(7)[:, 2].min())
        j["mouth_z"] = float(face_pts(8)[:, 2].min())
        j["eye_L"] = Vector(face_pts(2).mean(0))
        j["eye_R"] = Vector(face_pts(3).mean(0))
        j["head"] = j["neck"] + V(0, 0.0, 0.11)
        j["head_top"] = V(j["head"].x, j["head"].y - 0.01, top)
        for s, sx in (("L", 1), ("R", -1)):
            sh = self.boundary("chest", f"uparm_{s}")
            j[f"shoulder_{s}"] = sh + V(0, 0.0, 0.025)
            j[f"clav_{s}"] = V(sx * 0.025, j["neck"].y - 0.01, j["neck"].z - 0.04)
            j[f"elbow_{s}"] = self.boundary(f"uparm_{s}", f"fore_{s}")
            j[f"wrist_{s}"] = self.boundary(f"fore_{s}", f"hand_{s}")
            hand = self.region_points(f"hand_{s}")
            w = np.array(j[f"wrist_{s}"])
            far = hand[np.argmax(np.linalg.norm(hand - w, axis=1))]
            fdir = (Vector(far) - j[f"wrist_{s}"]).normalized()
            j[f"hand_dir_{s}"] = fdir
            j[f"knuckle_{s}"] = j[f"wrist_{s}"] + fdir * 0.095
            j[f"fingmid_{s}"] = j[f"wrist_{s}"] + fdir * 0.14
            j[f"fingtip_{s}"] = Vector(far)
            j[f"palm_{s}"] = Vector(hand.mean(0))
            # Thumb: hand points forward of the palm plane (front = -y).
            fwd = V(0, -1, 0)
            side_n = (fwd - fdir * fwd.dot(fdir)).normalized()
            rel = hand - w
            proj_f = rel @ np.array(side_n)
            thumb = hand[proj_f > np.percentile(proj_f, 90)]
            j[f"thumb_tip_{s}"] = Vector(thumb[np.argmax(np.linalg.norm(thumb - w, axis=1))])
            j[f"thumb_base_{s}"] = j[f"wrist_{s}"] + fdir * 0.03 + side_n * 0.02
            j[f"hip_{s}"] = hip[s]
            j[f"knee_{s}"] = self.boundary(f"thigh_{s}", f"shin_{s}")
            j[f"ankle_{s}"] = self.boundary(f"shin_{s}", f"foot_{s}") + V(0, 0.005, 0.0)
            foot = self.region_points(f"foot_{s}")
            tip = foot[np.argmin(foot[:, 1])]
            j[f"toe_tip_{s}"] = V(tip[0], tip[1], 0.03)
            heel_y = foot[:, 1].max()
            j[f"ball_{s}"] = V(tip[0] * 0.5 + j[f"ankle_{s}"].x * 0.5, tip[1] + (heel_y - tip[1]) * 0.28, 0.035)
        return j


# ================================================================================================ rig and weights

def bone_segments(j):
    """Rest-pose bones: name -> (head, tail, roll hint 'z axis')."""
    seg = {
        "Hips": (j["hips"], j["spine_a"]),
        "Spine": (j["spine_a"], j["spine_b"]),
        "Spine1": (j["spine_b"], j["spine_c"]),
        "Spine2": (j["spine_c"], j["neck"]),
        "Neck": (j["neck"], j["head"]),
        "Head": (j["head"], j["head_top"]),
    }
    for s in ("L", "R"):
        n = SIDE[s]
        seg[f"{n}Shoulder"] = (j[f"clav_{s}"], j[f"shoulder_{s}"])
        seg[f"{n}Arm"] = (j[f"shoulder_{s}"], j[f"elbow_{s}"])
        seg[f"{n}ForeArm"] = (j[f"elbow_{s}"], j[f"wrist_{s}"])
        seg[f"{n}Hand"] = (j[f"wrist_{s}"], j[f"knuckle_{s}"])
        seg[f"{n}HandIndex1"] = (j[f"knuckle_{s}"], j[f"fingmid_{s}"])
        seg[f"{n}HandIndex2"] = (j[f"fingmid_{s}"], j[f"fingtip_{s}"])
        seg[f"{n}HandThumb1"] = (j[f"thumb_base_{s}"], j[f"thumb_tip_{s}"])
        seg[f"{n}UpLeg"] = (j[f"hip_{s}"], j[f"knee_{s}"])
        seg[f"{n}Leg"] = (j[f"knee_{s}"], j[f"ankle_{s}"])
        seg[f"{n}Foot"] = (j[f"ankle_{s}"], j[f"ball_{s}"])
        seg[f"{n}ToeBase"] = (j[f"ball_{s}"], j[f"toe_tip_{s}"])
    return seg


def make_armature(seg):
    arm_data = bpy.data.armatures.new("SoldierRig")
    arm = bpy.data.objects.new("SoldierRig", arm_data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for name in BONES:
        h, t = seg[name]
        eb = arm_data.edit_bones.new(name)
        eb.head = h
        eb.tail = t
        # Roll: bone Z toward the body's front (-y) for the trunk and legs, up for arms; consistent for mocap tools.
        d = (t - h).normalized()
        hint = V(0, -1, 0) if abs(d.y) < 0.8 else V(0, 0, 1)
        eb.align_roll(hint)
    for name, parent in PARENT.items():
        eb = arm_data.edit_bones[name]
        eb.parent = arm_data.edit_bones[parent]
        eb.use_connect = (eb.head - eb.parent.tail).length < 1e-4
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm


def body_weights(body, seg):
    """Per-vertex bone weights: hard regions from the face sets, refined near joints, then smoothed."""
    j = body.joints
    n = len(body.v)
    idx = {b: i for i, b in enumerate(BONES)}
    W = np.zeros((n, len(BONES)))

    def along(p, bone):
        h, t = seg[bone]
        d = t - h
        return (Vector(p) - h).dot(d) / d.length_squared

    for vi in range(n):
        reg = body.vregion[vi]
        p = body.v[vi]
        side = reg[-1] if reg[-2:] in ("_L", "_R") else ("L" if p[0] > 0 else "R")
        S = SIDE[side]
        if reg == "head":
            b = "Head" if p[2] > j["head"].z - 0.02 else "Neck"
        elif reg == "chest":
            if abs(p[0]) > 0.1 * SCALE and p[2] > j["neck"].z - 0.13:
                b = f"{S}Shoulder"
            else:
                b = "Spine2" if p[2] > j["spine_c"].z else "Spine1"
        elif reg == "belly":
            b = "Spine"
        elif reg == "pelvis":
            b = "Hips"
        elif reg.startswith("uparm"):
            b = f"{S}Arm"
        elif reg.startswith("fore"):
            b = f"{S}ForeArm"
        elif reg.startswith("hand"):
            t_hand = (Vector(p) - j[f"wrist_{side}"]).dot(j[f"hand_dir_{side}"])
            fwd = V(0, -1, 0)
            fd = j[f"hand_dir_{side}"]
            side_n = (fwd - fd * fwd.dot(fd)).normalized()
            lateral = (Vector(p) - j[f"wrist_{side}"]).dot(side_n)
            if lateral > 0.022 and 0.02 < t_hand < 0.13:
                b = f"{S}HandThumb1"
            elif t_hand < 0.09:
                b = f"{S}Hand"
            elif t_hand < 0.135:
                b = f"{S}HandIndex1"
            else:
                b = f"{S}HandIndex2"
        elif reg.startswith("thigh"):
            b = f"{S}UpLeg"
        elif reg.startswith("shin"):
            b = f"{S}Leg"
        else:
            b = f"{S}ToeBase" if along(p, f"{S}Foot") > 1.0 else f"{S}Foot"
        W[vi, idx[b]] = 1.0
    # Smooth over the surface: joints blend over a few centimetres. Fingers and toes get fewer passes.
    fine = np.array([body.vregion[vi].startswith(("hand", "foot")) for vi in range(n)])
    nb = [list(s) for s in body.nbrs]
    for it in range(10):
        avg = np.array([W[nb[vi]].mean(0) for vi in range(n)])
        mix = np.where(fine[:, None], 0.25 if it < 3 else 0.0, 0.5)
        W = W * (1 - mix) + avg * mix
    # Keep the 4 strongest, normalise.
    order = np.argsort(-W, axis=1)
    keep = np.zeros_like(W)
    rows = np.arange(n)[:, None]
    keep[rows, order[:, :4]] = W[rows, order[:, :4]]
    keep /= np.maximum(keep.sum(1, keepdims=True), 1e-9)
    return keep


# ================================================================================================ garments

class Garment:
    """A layer made from body faces: own vertex copies, an offset per vertex, own material per face."""

    def __init__(self, body, name):
        self.body = body
        self.name = name
        self.faces = []      # (body face index, material)
        self.offset = {}

    def add(self, face_index, mat):
        self.faces.append((face_index, mat))


def fold_wave(x, phase=0.0):
    """Rounded ridges with sharper valleys, -1..1."""
    s = math.sin(x + phase)
    return s + 0.35 * math.sin(2 * x + phase * 1.7 + 1.0)


def noise3(p, seed=0):
    """Cheap smooth value noise from summed sines (deterministic, no textures)."""
    x, y, z = p
    return (math.sin(x * 1.7 + seed) * math.sin(y * 2.3 + seed * 1.3) * math.sin(z * 1.9 + seed * 0.7)
            + 0.5 * math.sin(x * 3.1 + z * 2.7 + seed * 2.1) * math.sin(y * 3.7 - x * 1.3))


def build_layers(body, W, seg, factions_mats):
    """Returns a list of (bmesh-like mesh dict) layers: dict(verts, normals, uvs, faces, mats, weights, colours)."""
    j = body.joints
    v0 = body.v
    nrm = body.normals
    m = factions_mats
    hem_z = j["hips"].z - 0.10           # jacket hem, below the belt at hip level
    belt_z = j["spine_a"].z - 0.02
    boot_top = 0.30
    collar_z = j["neck"].z + 0.035
    gaiter_top = j["nose_z"] + 0.004     # pulled up over the mouth, under the nose
    hc, hr = j["helmet_c"], j["helmet_r"]

    def under_helmet(c):
        q = ((c[0] - hc.x) / (hr.x - 0.02)) ** 2 + ((c[1] - hc.y) / (hr.y - 0.02)) ** 2 + ((c[2] - hc.z) / (hr.z - 0.02)) ** 2
        return q < 1.0 and c[2] > hc.z - 0.035

    def bone_frame(bone):
        h, t = seg[bone]
        d = (t - h).normalized()
        u = d.cross(V(0, -1, 0))
        if u.length < 1e-3:
            u = d.cross(V(1, 0, 0))
        u.normalize()
        w = d.cross(u)
        return h, d, u, w, (t - h).length

    frames = {b: bone_frame(b) for b in BONES}

    def bone_coords(p, bone):
        h, d, u, w, L = frames[bone]
        r = Vector(p) - h
        return r.dot(d), math.atan2(r.dot(w), r.dot(u)), L

    rng = random.Random(11)
    layers = []

    def jacket_offset(vi):
        p = v0[vi]
        reg = body.vregion[vi]
        z = p[2]
        off = 0.03
        if reg.startswith(("uparm", "fore")):
            S = SIDE[reg[-1]]
            off = 0.027
            s_up, ang_up, L_up = bone_coords(p, f"{S}Arm")
            s_fo, ang_fo, L_fo = bone_coords(p, f"{S}ForeArm")
            if reg.startswith("fore"):
                # Elbow compression rings (stronger inside the elbow, front = -y), bunching above the cuff.
                inside = 0.6 + 0.4 * max(0.0, -math.sin(ang_fo))
                k = s_fo / 0.045 * 2 * math.pi
                amp = 0.006 * inside * math.exp(-(s_fo / 0.09) ** 2) + 0.005 * math.exp(-((s_fo - L_fo) / 0.06) ** 2)
                off += amp * fold_wave(k, ang_fo * 0.8)
                off += 0.004 * math.exp(-((s_fo - L_fo + 0.03) / 0.03) ** 2)   # loose cuff
            else:
                inside = 0.6 + 0.4 * max(0.0, -math.sin(ang_up))
                k = (L_up - s_up) / 0.05 * 2 * math.pi
                amp = 0.006 * inside * math.exp(-((L_up - s_up) / 0.1) ** 2)
                off += amp * fold_wave(k, ang_up)
                # Long diagonal drape folds down the upper arm.
                off += 0.003 * math.sin(ang_up * 3 + s_up * 20)
        else:
            # Torso: vertical drape below the belt, bunching above it, drag folds from the armpits on the back.
            ang = math.atan2(p[1] - j["spine_b"].y, p[0])
            if z < belt_z:
                off = 0.03 + 0.006 * fold_wave(ang * 9 + 0.7 * math.sin(z * 31))
                off += 0.012 * max(0.0, (belt_z - z) / 0.12)   # skirt flares out a little
            else:
                d = abs(z - belt_z)
                off = 0.032 + 0.006 * math.exp(-(d / 0.05) ** 2) * fold_wave(z / 0.022 * 2 * math.pi + ang * 2)
                if p[1] > 0.02:   # back: diagonal folds
                    off += 0.004 * math.sin((abs(p[0]) * 1.2 + z) / 0.05 * 2 * math.pi) * math.exp(-((z - j["spine_c"].z) / 0.15) ** 2)
            if z > j["neck"].z - 0.02:
                off = 0.022   # collar stands close round the neck
        off += 0.002 * noise3(p * 40, 1)
        return off

    def trouser_offset(vi):
        p = v0[vi]
        reg = body.vregion[vi]
        z = p[2]
        off = 0.02
        if reg.startswith(("thigh", "shin")):
            S = SIDE[reg[-1]]
            s_t, ang_t, L_t = bone_coords(p, f"{S}UpLeg")
            s_s, ang_s, L_s = bone_coords(p, f"{S}Leg")
            if reg.startswith("thigh"):
                # Diagonal folds from the crotch, knee rings.
                off = 0.022 + 0.004 * fold_wave((s_t * 0.8 + ang_t * 0.04) / 0.07 * 2 * math.pi)
                off += 0.006 * math.exp(-((L_t - s_t) / 0.08) ** 2) * fold_wave((L_t - s_t) / 0.04 * 2 * math.pi, ang_t)
            else:
                back = 0.6 + 0.4 * max(0.0, math.sin(ang_s))
                off = 0.019 + 0.006 * back * math.exp(-(s_s / 0.09) ** 2) * fold_wave(s_s / 0.04 * 2 * math.pi, ang_s)
                # Bloused over the boot tops: a ring of bunched cloth, then tucked in.
                if z < boot_top + 0.1:
                    t = (z - boot_top) / 0.1
                    off = 0.02 + 0.014 * math.sin(max(0.0, min(1.0, t)) * math.pi) + 0.004 * fold_wave(ang_s * 7 + z * 90)
                if z < boot_top + 0.01:
                    off = 0.012
        off += 0.002 * noise3(p * 40, 2)
        return off

    # Balaclava (stage 2 task 2b round 5; replaces the neck gaiter and the bare scalp): knitted, covering the head,
    # ears, mouth and neck under the helmet, with an oval opening for the eyes and nose whose edge is snapped to a
    # smooth curve (the face polygons are coarse, so a per-face cut was ragged). The skin layer is the face inside
    # the opening plus a margin, so nothing shows through the balaclava's rolled edge.
    eye_c = (j["eye_L"] + j["eye_R"]) / 2
    # (the user, 2026-11-30: cover the faces with masks) the opening is a narrow band round the eyes only.
    open_c = V(0.0, eye_c.y, eye_c.z + 0.004)
    open_a = abs(j["eye_L"].x - j["eye_R"].x) / 2 + 0.028
    open_b = 0.024
    head_y = j["head"].y

    def opening_r(c):
        """Normalised distance from the opening's centre in the front view (1 = on its edge); 9 behind the face."""
        if c[1] > head_y - 0.035:
            return 9.0
        return math.hypot((c[0] - open_c.x) / open_a, (c[2] - open_c.z) / open_b)

    # Assign faces.
    jacket = Garment(body, "jacket")
    trousers = Garment(body, "trousers")
    gloves = Garment(body, "gloves")
    face = Garment(body, "face")
    gaiter = Garment(body, "gaiter")
    for fi, f in enumerate(body.f):
        reg = body.region[fi]
        c = v0[list(f)].mean(0)
        z = c[2]
        if reg == "head":
            if z < collar_z - 0.005:
                jacket.add(fi, m["cloth.jacket"])
                continue
            r_open = opening_r(c)
            if r_open < 1.45:
                face.add(fi, m["skin"])
            if r_open > 1.0:
                gaiter.add(fi, m["cloth.gaiter"])
        elif reg in ("chest", "belly") or reg.startswith(("uparm", "fore")):
            jacket.add(fi, m["cloth.jacket"])
        elif reg == "pelvis":
            trousers.add(fi, m["cloth.trousers"])
            if z > hem_z:
                jacket.add(fi, m["cloth.jacket"])
        elif reg.startswith("hand"):
            s = reg[-1]
            t_hand = (Vector(c) - j[f"wrist_{s}"]).dot(j[f"hand_dir_{s}"])
            gloves.add(fi, m["leather.gloves"])
            if t_hand < 0.012:
                jacket.add(fi, m["cloth.jacket"])   # the cuff reaches over the glove's edge
        elif reg.startswith("thigh"):
            trousers.add(fi, m["cloth.trousers"])
            if z > hem_z:
                jacket.add(fi, m["cloth.jacket"])
        elif reg.startswith("shin"):
            if z > boot_top - 0.11:
                trousers.add(fi, m["cloth.trousers"])
        # Feet and the shins inside the boots are dropped: the boots are modelled (build_boots).

    def balaclava_offset(vi):
        p = v0[vi]
        if under_helmet(p):
            return 0.005                      # thin under the shell, so it never shows through it
        off = 0.008
        if p[2] < j["mouth_z"] - 0.01:        # gathered round the neck: soft folds
            t = min(1.0, (j["mouth_z"] - 0.01 - p[2]) / 0.04)
            off += t * (0.005 + 0.003 * fold_wave(p[2] / 0.02 * 2 * math.pi, math.atan2(p[1], p[0]) * 3))
        return off

    body_bvh = BVHTree.FromPolygons([tuple(p) for p in v0], [tuple(f) for f in body.f])

    def snap_opening(bm):
        """Moves the open edge round the face onto the smooth oval (r = 1), on the cloth surface."""
        moved, flips = 0, 0
        normals_before = {fc.index: fc.normal.copy() for fc in bm.faces}
        for e in bm.edges:
            if not e.is_boundary:
                continue
            for bv in e.verts:
                c = bv.co
                if c.z < open_c.z - open_b - 0.03 or c.y > head_y - 0.02 or bv.tag:
                    continue
                th = math.atan2((c.z - open_c.z) / open_b, (c.x - open_c.x) / open_a)
                x, z = open_c.x + open_a * math.cos(th), open_c.z + open_b * math.sin(th)
                hit, n, _, _ = body_bvh.ray_cast(V(x, head_y - 0.4, z), V(0, 1, 0), 1.0)
                if hit is None:
                    continue
                bv.co = hit + n * 0.008
                bv.tag = True
                moved += 1
        # Relax the two rings of cloth behind the snapped edge (a boundary vertex that moved past its neighbour left
        # a sawtooth): Laplacian steps, each put back on the cloth surface; the edge itself stays on the oval.
        edge = [bv for bv in bm.verts if bv.tag]
        ring, seen = set(), set(edge)
        front = edge
        for _ in range(2):
            nxt = {o for bv in front for e_ in bv.link_edges for o in [e_.other_vert(bv)] if o not in seen}
            ring |= nxt
            seen |= nxt
            front = nxt
        for _ in range(6):
            new = {}
            for bv in ring:
                nb_ = [e_.other_vert(bv).co for e_ in bv.link_edges]
                avg = sum(nb_, V(0, 0, 0)) / len(nb_)
                loc, n, _, _ = body_bvh.find_nearest(bv.co * 0.5 + avg * 0.5)
                new[bv] = loc + n * 0.008
            for bv, co in new.items():
                bv.co = co
        bm.normal_update()
        for fc in bm.faces:
            if fc.index in normals_before and fc.normal.dot(normals_before[fc.index]) < 0:
                flips += 1
        print(f"  balaclava opening: {moved} edge vertices on the oval, {flips} faces flipped")
        if flips:
            raise RuntimeError("balaclava opening snap folded the cloth")

    specs = [
        (jacket, jacket_offset, 0.024, True, None),
        (trousers, trouser_offset, 0.0, False, None),
        (gloves, lambda vi: 0.004, 0.0, False, None),
        (face, lambda vi: 0.0, 0.0, False, None),
        (gaiter, balaclava_offset, 0.008, True, snap_opening),
    ]
    for garment, off_fn, lip, close, edge_fn in specs:
        layers.append(garment_layer(body, garment, off_fn, W, lip if close else 0.0, edge_fn))
    return layers


def garment_layer(body, garment, off_fn, W, lip, edge_fn=None):
    """Makes a layer: copies of the garment's body vertices pushed out along the normal (smoothed offsets), body UVs,
    and an inward lip along open edges (hem, cuffs, collar, boot tops) so the cloth has thickness.
    New (lip) vertices take the weights of the nearest original vertex."""
    used = sorted({vi for fi, _ in garment.faces for vi in garment.body.f[fi]})
    local = {vi: k for k, vi in enumerate(used)}
    base = body.v.copy()
    normals = body.normals
    off = np.array([off_fn(vi) for vi in used])
    # Smooth the offsets once so folds are soft.
    nb = [[local[x] for x in garment.body.nbrs[vi] if x in local] for vi in used]
    off = np.array([0.5 * off[k] + 0.5 * (off[nb[k]].mean() if nb[k] else off[k]) for k in range(len(used))])
    pos = np.array([base[vi] + normals[vi] * off[k] for k, vi in enumerate(used)])
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    bverts = [bm.verts.new(p) for p in pos]
    bm.verts.ensure_lookup_table()
    mats = []
    mat_index = {}
    for fi, mat in garment.faces:
        try:
            face = bm.faces.new([bverts[local[vi]] for vi in body.f[fi]])
        except ValueError:
            continue
        if mat not in mat_index:
            mat_index[mat] = len(mats)
            mats.append(mat)
        face.material_index = mat_index[mat]
        for loop, uv in zip(face.loops, body.fuv[fi]):
            loop[uv_layer].uv = uv
    original = [(bv.co.copy(), W[used[k]]) for k, bv in enumerate(bverts)]
    if edge_fn is not None:
        bm.faces.index_update()
        edge_fn(bm)
    if lip > 0:
        boundary = [e for e in bm.edges if e.is_boundary]
        if boundary:
            bm.normal_update()
            ret = bmesh.ops.extrude_edge_only(bm, edges=boundary)
            new_verts = [e for e in ret["geom"] if isinstance(e, bmesh.types.BMVert)]
            bm.verts.index_update()
            kd = KDTree(len(bm.verts))
            for bv in bm.verts:
                if bv not in new_verts:
                    kd.insert(bv.co, bv.index)
            kd.balance()
            bm.verts.ensure_lookup_table()
            moves = []
            for nv in new_verts:
                _, k, _ = kd.find(nv.co)
                src = bm.verts[k]
                moves.append((nv, src.co - src.normal * lip))
            for nv, co in moves:
                nv.co = co
    bm.verts.index_update()
    kd = KDTree(len(original))
    for k, (co, _) in enumerate(original):
        kd.insert(co, k)
    kd.balance()
    weights = {}
    for bv in bm.verts:
        _, k, _ = kd.find(bv.co)
        weights[bv.index] = original[k][1]
    bm.faces.ensure_lookup_table()
    return {"bm": bm, "mats": mats, "weights": weights, "name": garment.name}


# ================================================================================================ gear (rest pose)

def colour_gear(dirt=0.15, snow=0.15):
    return lambda co, n: (snow, dirt + 0.25 * max(0.0, 0.5 - co.z), 1.0, 1.0)


def ray_surface(bvh, origin, direction, fallback):
    hit = bvh.ray_cast(origin, direction, 2.0)
    return hit[0] if hit[0] is not None else fallback


def build_gear(body, layers_bvh, m):
    """Rigid and semi-rigid kit in the rest pose. Returns list of (MeshBuilder, bone or None)."""
    j = body.joints
    gear = []
    rng = random.Random(5)

    # --- Helmet: an ellipsoid shell over the head, high-cut at the ears, with a cover, band, rails, strap.
    hc = j["helmet_c"]
    rx, ry, rz = j["helmet_r"]
    b = MeshBuilder()
    rings, segs = 14, 40
    grid = []
    for i in range(rings + 1):
        row = []
        for k in range(segs + 1):
            a = 2 * math.pi * k / segs
            front = -math.sin(a)                  # 1 at the front (-y)
            sidev = abs(math.cos(a))              # 1 over the ears
            # Rim angle from the top: at the brow in front, cut high over the ears, lower at the back.
            rim = math.radians(99 - 12 * sidev ** 3 + 12 * max(0.0, -front) ** 1.5)
            el = (i / rings) * rim
            x = math.sin(el) * math.cos(a)
            y = math.sin(el) * math.sin(a)
            z = math.cos(el)
            # Flatter sides and a slightly flared lower edge.
            flare = 1.0 + 0.06 * max(0.0, el - 1.3)
            p = hc + V(x * rx * flare, y * ry * flare, z * rz)
            n = V(x / rx, y / ry, z / rz).normalized()
            row.append((p, n))
        grid.append(row)
    ids = [[b.vertex(p, n, (k / segs * 2.6, i / rings * 0.7), (0.5, 0.05, 1, 1)) for k, (p, n) in enumerate(row)]
           for i, row in enumerate(grid)]
    for i in range(rings):
        for k in range(segs):
            b.face([ids[i][k], ids[i + 1][k], ids[i + 1][k + 1], ids[i][k + 1]], m["cloth.helmet"])
    # Rim lip: turn the edge under (thickness).
    last = grid[-1]
    inner = [b.vertex(p - n * 0.012 + V(0, 0, 0.004), -n, (k / segs * 2.6, 0.75), (0.2, 0.05, 0.5, 1)) for k, (p, n) in enumerate(last)]
    edge = [b.vertex(p + n * 0.004 - V(0, 0, 0.004), V(0, 0, -1), (k / segs * 2.6, 0.72), (0.2, 0.05, 0.7, 1)) for k, (p, n) in enumerate(last)]
    for k in range(segs):
        b.face([ids[rings][k], edge[k], edge[k + 1], ids[rings][k + 1]], m["cloth.helmet"])
        b.face([edge[k], inner[k], inner[k + 1], edge[k + 1]], m["cloth.helmet"])
    # Band round the helmet (faction colour) at 40% down.
    i_band = int(rings * 0.55)
    band_ids = []
    for (p, n) in grid[i_band]:
        band_ids.append(((p + n * 0.006), n))
    bb = []
    for (p, n) in grid[i_band - 1]:
        bb.append(((p + n * 0.006), n))
    a_ids = [b.vertex(p, n, (k * 0.05, 0), (0.4, 0.05, 1, 1)) for k, (p, n) in enumerate(band_ids)]
    b_ids = [b.vertex(p, n, (k * 0.05, 0.1), (0.4, 0.05, 1, 1)) for k, (p, n) in enumerate(bb)]
    for k in range(segs):
        b.face([a_ids[k], a_ids[k + 1], b_ids[k + 1], b_ids[k]], m["cloth.band"])
    # Side rails, front mount, rear counterweight pouch, chin strap.
    # Side rails seated on the shell above the ear cut (round 5: they hung 4 cm below the shell, beside the face):
    # centred 70 degrees down from the crown, turned to lie along the shell, sunk 3 mm so the short straight rail
    # touches the curved shell along its length.
    el = math.radians(68)
    for sx in (1, -1):
        nx, nz = math.sin(el) / rx, math.cos(el) / rz
        tilt = math.atan2(nz, nx)
        p = hc + V(sx * (math.sin(el) * rx + 0.006 - 0.003), 0.0, math.cos(el) * rz)
        common.box(b, (0, 0, 0), (0.012, 0.085, 0.02), m["leather.polymer"],
                   matrix=Matrix.Translation(p) @ Matrix.Rotation(-sx * tilt, 4, "Y"), colour=(0.3, 0.05, 1, 1))
    common.box(b, hc + V(0, -ry - 0.004, 0.03), (0.06, 0.016, 0.04), m["leather.polymer"], colour=(0.3, 0.05, 1, 1), bevel=0.004)
    common.box(b, hc + V(0, ry - 0.01, -0.02), (0.08, 0.03, 0.05), m["cloth.pouch"], colour=(0.3, 0.05, 1, 1), bevel=0.008)
    # Chin strap (round 5: it was a hoop standing off in front of the face): from under the shell in front of each
    # ear, down the cheek and jaw and under the chin, lying on the balaclava (body surface + cloth + strap radius).
    head_bvh = BVHTree.FromPolygons([tuple(p_) for p_ in body.v], [tuple(f) for f in body.f])
    chin_z = j["mouth_z"] - 0.035
    guide = []
    for k in range(25):
        a = math.pi * k / 24                     # 0: right temple, pi/2: under the chin, pi: left temple
        x = -math.cos(a) * 0.085
        y = j["head"].y - 0.025 - math.sin(a) * 0.07
        z = (hc.z + 0.005) - math.sin(a) * (hc.z + 0.005 - chin_z + 0.02)
        guide.append(V(x, y, z))
    pts = []
    for g in guide:
        loc, n, _, _ = head_bvh.find_nearest(g)
        pts.append(loc + n * (0.008 + 0.0045))
    # light smoothing along the strap (the base mesh is coarse), keeping the ends
    for _ in range(3):
        pts = [pts[0]] + [(pts[i - 1] + pts[i] * 2 + pts[i + 1]) / 4 for i in range(1, len(pts) - 1)] + [pts[-1]]
    common.tube(b, pts, [0.0045] * len(pts), m["leather.straps"], 6, uv_scale=4.0)
    # Eyes (round 5): the base mesh's eye sockets are open; a dark eyeball fills each one.
    for s in ("L", "R"):
        c = j[f"eye_{s}"] + V(0, EYE_BACK, 0)
        rows, cols = 8, 12
        ids = []
        for i in range(rows + 1):
            th = math.pi * i / rows
            ids.append([b.vertex(c + V(math.sin(th) * math.cos(2 * math.pi * k / cols) * EYE_R,
                                         math.sin(th) * math.sin(2 * math.pi * k / cols) * EYE_R, math.cos(th) * EYE_R),
                                 V(math.sin(th) * math.cos(2 * math.pi * k / cols), math.sin(th) * math.sin(2 * math.pi * k / cols), math.cos(th)),
                                 (k / cols, i / rows), (0.0, 0.0, 0.6, 1)) for k in range(cols + 1)])
        for i in range(rows):
            for k in range(cols):
                b.face([ids[i][k], ids[i + 1][k], ids[i + 1][k + 1], ids[i][k + 1]], m["leather.eye"])
    gear.append((b, "Head"))

    # --- Plate carrier: front and back plates projected onto the jacket, cummerbund, shoulder straps, pouches.
    vest = MeshBuilder()
    plate_rows = []
    zs = [j["spine_b"].z - 0.10 + i * 0.03 for i in range(13)]
    xs = [-0.15 + i * 0.025 for i in range(13)]

    def plate(sign):
        grid_p = []
        for z in zs:
            row = []
            for x in xs:
                # Corners cut: narrower at the top (neck) and chamfered at the bottom.
                top = (z - zs[0]) / (zs[-1] - zs[0])
                w = 0.15 - 0.05 * max(0.0, top - 0.7) / 0.3
                xx = max(-w, min(w, x))
                origin = V(xx, sign * 0.5, z)
                hit = ray_surface(layers_bvh, origin, V(0, -sign, 0), V(xx, sign * 0.12, z))
                row.append(hit + V(0, sign * 0.012, 0))
            grid_p.append(row)
        # Flatten: plates are stiff; blend toward a smooth fit.
        for i in range(len(zs)):
            ys = [p.y for p in grid_p[i]]
            ext = max(ys) if sign > 0 else min(ys)
            for k, p in enumerate(grid_p[i]):
                p.y = p.y * 0.4 + ext * 0.6 if abs(xs[k]) < 0.11 else p.y * 0.7 + ext * 0.3
        return grid_p

    def slab(builder, grid_p, sign, mat, thick):
        nz = len(grid_p)
        nx = len(grid_p[0])
        outer = [[builder.vertex(p + V(0, sign * thick, 0), V(0, sign, 0), (p.x * 2, p.z * 2), (0.15, 0.08, 1, 1)) for p in row] for row in grid_p]
        inner = [[builder.vertex(p, V(0, -sign, 0), (p.x * 2, p.z * 2), (0.0, 0.05, 0.6, 1)) for p in row] for row in grid_p]
        for i in range(nz - 1):
            for k in range(nx - 1):
                q = [outer[i][k], outer[i][k + 1], outer[i + 1][k + 1], outer[i + 1][k]]
                builder.face(q if sign < 0 else q[::-1], mat)
        # Rim: side walls round the edge.
        rim = [(0, k) for k in range(nx)] + [(i, nx - 1) for i in range(1, nz)] + [(nz - 1, k) for k in range(nx - 2, -1, -1)] + [(i, 0) for i in range(nz - 2, 0, -1)]
        for a, c in zip(rim, rim[1:] + rim[:1]):
            pa, pc = grid_p[a[0]][a[1]], grid_p[c[0]][c[1]]
            ids_ = [builder.vertex(pa, V(0, 0, 0), (0, 0)), builder.vertex(pc, V(0, 0, 0), (0.02, 0)),
                    builder.vertex(pc + V(0, sign * thick, 0), V(0, 0, 0), (0.02, 0.02)), builder.vertex(pa + V(0, sign * thick, 0), V(0, 0, 0), (0, 0.02))]
            e1 = pc - pa
            nrm = e1.cross(V(0, sign, 0)).normalized()
            centre = sum((p for row in grid_p for p in row), Vector()) / (nz * nx)
            if nrm.dot(pa - centre) < 0:
                nrm = -nrm
                ids_ = ids_[::-1]
            for i_ in ids_:
                builder.normals[i_] = tuple(nrm)
            builder.face(ids_, mat)

    front = plate(-1)
    back = plate(1)
    slab(vest, front, -1, m["cloth.vest"], 0.03)
    slab(vest, back, 1, m["cloth.vest"], 0.028)
    plate_rows.append(front)

    # Cummerbund: a band round the torso between the plates (from the jacket surface, pushed out).
    band_z0, band_z1 = zs[0], zs[0] + 0.15
    ring = []
    for zi, z in enumerate((band_z0, (band_z0 + band_z1) / 2, band_z1)):
        row = []
        for k in range(33):
            a = 2 * math.pi * k / 32
            d = V(math.cos(a), math.sin(a), 0)
            centre = V(0, j["spine_b"].y, z)
            hit = ray_surface(layers_bvh, centre + d * 0.5, -d, centre + d * 0.16)
            row.append(hit + d * 0.014)
        ring.append(row)
    rids = [[vest.vertex(p, (p - V(0, j["spine_b"].y, p.z)).normalized(), (k * 0.06, zi * 0.07), (0.1, 0.1, 1, 1)) for k, p in enumerate(row)] for zi, row in enumerate(ring)]
    for zi in range(2):
        for k in range(32):
            vest.face([rids[zi][k], rids[zi][k + 1], rids[zi + 1][k + 1], rids[zi + 1][k]], m["cloth.vest"])
    for zi, sgn in ((0, -1), (2, 1)):
        # Thickness lips top and bottom.
        lip = [vest.vertex(p - (p - V(0, j["spine_b"].y, p.z)).normalized() * 0.014, V(0, 0, sgn), (k * 0.06, 0.2), (0.1, 0.1, 0.6, 1)) for k, p in enumerate(ring[zi])]
        for k in range(32):
            q = [rids[zi][k], rids[zi][k + 1], lip[k + 1], lip[k]]
            vest.face(q if sgn > 0 else q[::-1], m["cloth.vest"])
    # Shoulder straps: strips over each shoulder from the front plate top to the back plate top.
    for sx in (1, -1):
        pts = []
        for k in range(11):
            t = k / 10
            y = -0.16 + 0.32 * t
            x = sx * 0.105
            origin = V(x, y, j["neck"].z + 0.4)
            hit = ray_surface(layers_bvh, origin, V(0, 0, -1), V(x, y, j["neck"].z))
            pts.append(hit + V(0, 0, 0.012))
        for k in range(10):
            a, c = pts[k], pts[k + 1]
            d = (c - a)
            side = V(1, 0, 0) * 0.03
            n_up = d.cross(side).normalized()
            if n_up.z < 0:
                n_up = -n_up
            ids_ = [vest.vertex(a - side, n_up, (0, k * 0.1)), vest.vertex(a + side, n_up, (0.06, k * 0.1)),
                    vest.vertex(c + side, n_up, (0.06, k * 0.1 + 0.1)), vest.vertex(c - side, n_up, (0, k * 0.1 + 0.1))]
            vest.face(ids_ if d.y > 0 else ids_[::-1], m["cloth.vest"])
            # Thickness.
            ids2 = [vest.vertex(a - side, -n_up, (0, 0)), vest.vertex(c - side, -n_up, (0, 0.1)),
                    vest.vertex(c + side, -n_up, (0.06, 0.1)), vest.vertex(a + side, -n_up, (0.06, 0))]
            del ids2
    gear.append((vest, "trunk"))

    # Pouches on the front plate: three double magazine pouches, an admin pouch, side radio and grenade pouches.
    pouch = MeshBuilder()
    fr = front

    def on_front(x, z):
        # Point on the outer plate surface.
        zi = min(range(len(zs)), key=lambda i: abs(zs[i] - z))
        xi = min(range(len(xs)), key=lambda i: abs(xs[i] - x))
        p = fr[zi][xi]
        return V(x, p.y - 0.03, z)

    def boxy(builder, centre, size, mat, rot=Matrix.Identity(4), bevel=0.008, flap=True):
        mtx = Matrix.Translation(centre) @ rot
        common.box(builder, (0, 0, 0), size, mat, matrix=mtx, colour=(0.12, 0.1, 1, 1), bevel=bevel, uv_scale=2.0)
        if flap:
            common.box(builder, (0, -0.002, size[2] / 2 - 0.012), (size[0] + 0.006, size[1] + 0.008, 0.03), mat,
                       matrix=mtx, colour=(0.2, 0.1, 1, 1), bevel=0.006, uv_scale=2.0)
            common.box(builder, (0, -size[1] / 2 - 0.005, size[2] / 2 - 0.03), (0.018, 0.006, 0.022), m["leather.straps"],
                       matrix=mtx, colour=(0.1, 0.1, 1, 1))

    z_mag = zs[0] + 0.07
    for k, x in enumerate((-0.085, 0.0, 0.085)):
        c = on_front(x, z_mag)
        boxy(pouch, c + V(0, -0.025, 0), (0.078, 0.05, 0.13), m["cloth.pouch"], rot=Matrix.Rotation(rng.uniform(-0.03, 0.03), 4, "Y"))
    c = on_front(0.0, zs[-1] - 0.08)
    boxy(pouch, c + V(0, -0.016, 0), (0.14, 0.03, 0.09), m["cloth.pouch"], flap=False)
    common.box(pouch, c + V(0, -0.034, 0.02), (0.1, 0.004, 0.03), m["cloth.band"], colour=(0.1, 0.1, 1, 1))   # name tape
    for sx, kind in ((1, "radio"), (-1, "grenade")):
        a = math.radians(160 if sx > 0 else 20)
        d = V(math.cos(a), math.sin(a) * 0.2 - 0.05, 0).normalized()
        centre = V(0, j["spine_b"].y, band_z0 + 0.07)
        hit = ray_surface(layers_bvh, centre + d * 0.5, -d, centre + d * 0.17)
        rot = Matrix.Rotation(math.atan2(d.y, d.x) - math.pi / 2 * (1 if sx > 0 else 1), 4, "Z")
        if kind == "radio":
            boxy(pouch, hit + d * 0.05 + V(0, 0, 0.02), (0.08, 0.06, 0.16), m["cloth.pouch"], rot=Matrix.Rotation(math.atan2(d.y, d.x) + math.pi / 2, 4, "Z"))
            common.box(pouch, hit + d * 0.05 + V(0, 0.01, 0.17), (0.012, 0.012, 0.12), m["leather.polymer"], colour=(0.1, 0.1, 1, 1))
        else:
            for dz in (0.0, 0.0):
                pass
            mtx = Matrix.Translation(hit + d * 0.045)
            cylinder(pouch, mtx @ V(0, 0, -0.05), mtx @ V(0, 0, 0.06), 0.04, m["cloth.pouch"], 12)
        del rot
    # Back: medical pouch.
    gear.append((pouch, "trunk"))

    # --- Belt with a canteen and a dump pouch.
    belt = MeshBuilder()
    bz = j["spine_a"].z - 0.05
    ring = []
    for zi, z in enumerate((bz - 0.025, bz + 0.025)):
        row = []
        for k in range(33):
            a = 2 * math.pi * k / 32
            d = V(math.cos(a), math.sin(a), 0)
            centre = V(0, j["spine_a"].y, z)
            hit = ray_surface(layers_bvh, centre + d * 0.5, -d, centre + d * 0.16)
            row.append(hit + d * 0.008)
        ring.append(row)
    bids = [[belt.vertex(p, (p - V(0, j["spine_a"].y, p.z)).normalized(), (k * 0.06, zi * 0.05), (0.1, 0.12, 1, 1)) for k, p in enumerate(row)] for zi, row in enumerate(ring)]
    for k in range(32):
        belt.face([bids[0][k], bids[0][k + 1], bids[1][k + 1], bids[1][k]], m["leather.straps"])
    common.box(belt, ring[0][24] + V(0, -0.012, 0.025), (0.06, 0.012, 0.045), m["leather.polymer"], colour=(0.1, 0.1, 1, 1))  # buckle
    for k_, kind in ((6, "canteen"), (12, "dump"), (20, "pouch")):
        p = (ring[0][k_] + ring[1][k_]) / 2
        d = (p - V(0, j["spine_a"].y, p.z)).normalized()
        if kind == "canteen":
            cylinder(belt, p + d * 0.045 - V(0, 0, 0.11), p + d * 0.045 + V(0, 0, 0.04), 0.045, m["cloth.pouch"], 12)
            cylinder(belt, p + d * 0.045 + V(0, 0, 0.04), p + d * 0.045 + V(0, 0, 0.06), 0.02, m["leather.polymer"], 8)
        else:
            rot = Matrix.Rotation(math.atan2(d.y, d.x) + math.pi / 2, 4, "Z")
            boxy(belt, p + d * 0.035 - V(0, 0, 0.05), (0.1, 0.05, 0.12) if kind == "pouch" else (0.13, 0.06, 0.14), m["cloth.pouch"], rot=rot)
    gear.append((belt, "trunk"))

    # --- Cargo pockets on the thighs.
    pockets = MeshBuilder()
    for s, sx in (("L", 1), ("R", -1)):
        h, t = j[f"hip_{s}"], j[f"knee_{s}"]
        p = h.lerp(t, 0.55)
        d = V(sx, 0.0, 0)
        hit = ray_surface(layers_bvh, p + d * 0.4, -d, p + d * 0.09)
        axis = (t - h).normalized()
        rot = Matrix.Rotation(math.atan2(axis.x, -axis.z) * 0, 4, "Y")
        boxy(pockets, hit + d * 0.016, (0.035, 0.14, 0.17), m["cloth.trousers"], rot=Matrix.Rotation(math.pi / 2, 4, "Z") @ rot if False else rot, bevel=0.01)
    gear.append((pockets, None))

    # --- Assault pack with a bedroll on top.
    pack = MeshBuilder()
    # Front face of the pack (half depth 0.09) on the back plate's outer face (plate thickness 0.028).
    back_y = max(p.y for row in back for p in row) + 0.028
    pc = V(0, back_y + 0.09 - 0.008, j["spine_c"].z - 0.02)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=2, use_grid_fill=True)
    for v in bm.verts:
        x, y, z = v.co
        v.co = V(x * 0.3, y * 0.18, z * 0.4)
        v.co.y += 0.03 * (y + 0.5) * (1 - (2 * x) ** 2) * (1 - (2 * z) ** 2) * 2   # bulge outward
        v.co += V(rng.uniform(-1, 1) * 0.004, rng.uniform(-1, 1) * 0.004, rng.uniform(-1, 1) * 0.004)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.035, segments=2, affect="EDGES", clamp_overlap=True)
    # The front of the pack follows the curve of the back (shoulder blades, hollow of the lower back) so it rests on
    # the back plate along its whole height instead of touching at one point.
    plate_back = {}
    for v in bm.verts:
        if v.co.y >= 0.0:
            continue
        key = (round(v.co.x, 3), round(v.co.z, 3))
        if key not in plate_back:
            wx, wz = pc.x + v.co.x, pc.z + v.co.z
            hit = ray_surface(layers_bvh, V(wx, 0.6, wz), V(0, -1, 0), V(wx, back_y - 0.06, wz))
            surface = hit.y - 0.012   # beyond the plate: pressed into the padded jacket, so a raised shoulder never opens a gap
            if zs[0] - 0.01 <= wz <= zs[-1] + 0.01 and abs(wx) <= 0.16:
                zi = min(range(len(zs)), key=lambda i: abs(zs[i] - wz))
                xi = min(range(len(xs)), key=lambda i: abs(xs[i] - wx))
                surface = max(surface, back[zi][xi].y + 0.028)        # outer face of the back plate
            plate_back[key] = surface + 0.004
        target = plate_back[key] - pc.y        # local y where the pack's front face should be here
        w = min(1.0, -v.co.y / 0.04)   # the whole front half, rounded rim included, moves with the face
        v.co.y += (target - (-0.09)) * w
    common.bmesh_into(pack, bm, m["cloth.pack"], Matrix.Translation(pc), colour_fn=colour_gear(0.1, 0.25), smooth=True, uv_scale=2.0)
    bm.free()
    for sx in (1, -1):
        boxy(pack, pc + V(sx * 0.165, 0.0, -0.06), (0.05, 0.12, 0.2), m["cloth.pack"], rot=Matrix.Rotation(math.pi / 2, 4, "Z"))
    boxy(pack, pc + V(0, 0.105, -0.06), (0.22, 0.04, 0.18), m["cloth.pack"])
    common.box(pack, pc + V(0, -0.0, 0.205), (0.3, 0.17, 0.02), m["cloth.pack"], colour=(0.3, 0.1, 1, 1), bevel=0.008)
    cylinder(pack, pc + V(-0.21, 0.02, 0.27), pc + V(0.21, 0.02, 0.27), 0.065, m["cloth.roll"], 14)
    for sx in (-0.12, 0.12):
        cylinder(pack, pc + V(sx - 0.012, 0.02, 0.27), pc + V(sx + 0.012, 0.02, 0.27), 0.068, m["leather.straps"], 14)
    # Pack straps over the shoulders to the front: their own entry so they follow the shoulders (not only the trunk).
    straps = MeshBuilder()
    for sx in (1, -1):
        pts = []
        for k in range(9):
            t = k / 8
            y = 0.09 - 0.23 * t
            x = sx * 0.125
            origin = V(x, y, j["neck"].z + 0.4)
            hit = ray_surface(layers_bvh, origin, V(0, 0, -1), V(x, y, j["neck"].z - 0.02))
            pts.append(hit + V(0, 0, 0.004))
        pts.append(on_front(sx * 0.1, zs[-1] - 0.06) + V(0, -0.012, 0))
        common.tube(straps, pts, [0.012] * len(pts), m["leather.straps"], 4, uv_scale=4.0)
    gear.append((pack, "trunk"))
    gear.append((straps, None))
    return gear


def build_boots(body, m, boot_top=0.30):
    """Modelled combat boots (the base foot is dropped): a lofted foot with a rounded toe box and heel, a padded
    shaft round the lower shin, a rubber sole, laces and a pull loop. Weights: shaft -> Leg, foot -> Foot, toe box
    -> ToeBase, blended across the ankle and the ball."""
    j = body.joints
    out = []
    li = {b: i for i, b in enumerate(BONES)}
    for s, sx in (("L", 1), ("R", -1)):
        S = SIDE[s]
        foot = body.region_points(f"foot_{s}")
        heel_y = float(foot[:, 1].max()) + 0.022
        toe_y = float(foot[:, 1].min()) - 0.02
        cx = float(np.median(foot[:, 0]))
        length = heel_y - toe_y
        ankle = j[f"ankle_{s}"]
        b = MeshBuilder()
        weights = []

        def wfoot(p):
            w = np.zeros(len(BONES))
            t = (heel_y - p.y) / length               # 0 heel .. 1 toe
            leg = min(1.0, max(0.0, (p.z - 0.10) / 0.08))
            toe = min(1.0, max(0.0, (t - 0.64) / 0.14)) * (1 - leg)
            w[li[f"{S}Leg"]] = leg
            w[li[f"{S}ToeBase"]] = toe
            w[li[f"{S}Foot"]] = max(0.0, 1.0 - leg - toe)
            return w

        def add(first):
            for vi in range(first, len(b.verts)):
                weights.append(wfoot(Vector(b.verts[vi])))

        def top_at(t):
            return 0.115 + 0.04 * math.exp(-((t - 0.3) / 0.2) ** 2) - 0.055 * max(0.0, t - 0.55) / 0.45

        # Foot loft: sections across x, along y (heel -> toe), rounded ends.
        N = 18
        nsec = 16
        rows = []
        for k in range(nsec + 1):
            t = k / nsec
            y = heel_y - t * length
            w = 0.05 + 0.012 * math.sin(min(t / 0.72, 1.0) * math.pi * 0.9) + 0.004 * t
            end = 1.0
            if t < 0.08:
                end = math.sqrt(max(0.0, 1 - ((0.08 - t) / 0.08) ** 2)) * 0.85 + 0.15
            if t > 0.86:
                end = math.sqrt(max(0.0, 1 - ((t - 0.86) / 0.14) ** 2)) * 0.9 + 0.1
            bottom = 0.024
            hgt = (top_at(t) - bottom) * (0.55 + 0.45 * end)
            ring = []
            for i in range(N):
                a = 2 * math.pi * i / N
                ca, sa = math.cos(a), math.sin(a)
                ex = math.copysign(abs(ca) ** 0.8, ca)
                ez = math.copysign(abs(sa) ** 0.9, sa)
                x = cx + ex * w * end + sx * 0.004 * t
                if sa >= 0:
                    z = bottom + (ez * 0.5 + 0.5) * hgt
                else:
                    z = max(bottom + (0.5 + 0.5 * ez) * hgt * 0.6, bottom)
                ring.append(V(x, y, z))
            rows.append(ring)
        start = len(b.verts)
        ids = []
        for ring in rows:
            c = sum(ring, Vector()) / N
            ids.append([b.vertex(p, (p - c).normalized(), ((p.x - cx) * 6, p.y * 3), (0.2, 0.6, 1, 1)) for p in ring])
        for k in range(nsec):
            for i in range(N):
                i2 = (i + 1) % N
                q = [ids[k][i], ids[k + 1][i], ids[k + 1][i2], ids[k][i2]]
                fix_winding(b, q, sum(rows[k], Vector()) / N)
                b.face(q, m["leather.boots"])
        for k in (0, nsec):
            c = sum(rows[k], Vector()) / N
            n = V(0, 1, 0) if k == 0 else V(0, -1, 0)
            cid = b.vertex(c + n * 0.004, n, (0, 0), (0.2, 0.6, 1, 1))
            for i in range(N):
                i2 = (i + 1) % N
                q = [ids[k][i], ids[k][i2], cid]
                fix_winding(b, q, c - n * 0.05)
                b.face(q, m["leather.boots"])
        add(start)
        # Shaft: rings round the shin axis from inside the foot up to the boot top, padded collar.
        knee = j[f"knee_{s}"]
        axis = (knee - ankle).normalized()
        shin = body.region_points(f"shin_{s}")
        start = len(b.verts)
        levels = [0.08, 0.13, 0.18, 0.23, 0.27, boot_top - 0.01, boot_top + 0.005]
        sids = []
        centres = []
        for zi, z in enumerate(levels):
            c = ankle + axis * ((z - ankle.z) / max(axis.z, 1e-3))
            centres.append(c)
            near = shin[np.abs(shin[:, 2] - z) < 0.02]
            r = float(np.median(np.linalg.norm((near - np.array(c))[:, :2], axis=1))) if len(near) > 8 else 0.05
            r = r + (0.017 if zi < len(levels) - 1 else 0.023)
            ring = []
            for i in range(N):
                a = 2 * math.pi * i / N
                d = V(math.cos(a), math.sin(a) * 1.12, 0)
                p = c + d * r
                ring.append(b.vertex(p, d.normalized(), (i / N * 1.2, z * 3), (0.2, 0.45, 1, 1)))
            sids.append(ring)
        for zi in range(len(levels) - 1):
            for i in range(N):
                i2 = (i + 1) % N
                q = [sids[zi][i], sids[zi][i2], sids[zi + 1][i2], sids[zi + 1][i]]
                fix_winding(b, q, centres[zi])
                b.face(q, m["leather.boots"])
        top_c = centres[-1]
        inner = []
        for i in range(N):
            p = Vector(b.verts[sids[-1][i]])
            d = p - top_c
            d.z = 0
            d.normalize()
            inner.append(b.vertex(p - d * 0.02 - V(0, 0, 0.012), -d, (i / N, 0.9), (0.1, 0.3, 0.5, 1)))
        for i in range(N):
            i2 = (i + 1) % N
            q = [sids[-1][i], sids[-1][i2], inner[i2], inner[i]]
            fix_winding(b, q, top_c - V(0, 0, 0.1))
            b.face(q, m["leather.boots"])
        # Cap the shaft just inside the lip: the trouser leg goes down through it, and the ring between trouser and
        # shaft shows dark leather instead of a hole through to the (back-face culled) inside of the boot.
        lip_z = Vector(b.verts[inner[0]]).z
        cap_c = b.vertex(V(top_c.x, top_c.y, lip_z), V(0, 0, 1), (0.5, 0.95), (0.05, 0.3, 0.3, 1))
        cap_ring = [b.vertex(Vector(b.verts[k]), V(0, 0, 1), (0.5, 0.9), (0.05, 0.3, 0.3, 1)) for k in inner]
        for i in range(N):
            i2 = (i + 1) % N
            q = [cap_ring[i], cap_ring[i2], cap_c]
            fix_winding(b, q, V(top_c.x, top_c.y, lip_z - 0.1))
            b.face(q, m["leather.boots"])
        add(start)
        # Sole: a rubber slab under the foot outline (a little wider), heel counter, laces, pull loop.
        start = len(b.verts)
        outline = []
        for k in range(nsec + 1):
            xs_ = [p.x for p in rows[k]]
            outline.append((min(xs_) - 0.006, max(xs_) + 0.006, rows[k][0].y))
        loop = [(lo, y) for lo, hi, y in outline] + [(hi, y) for lo, hi, y in reversed(outline)]
        pts_top, pts_bot = [], []
        for x, y in loop:
            y2 = y + (0.007 if y > heel_y - 0.01 else (-0.007 if y < toe_y + 0.01 else 0.0))
            pts_top.append(V(x, y2, 0.027))
            pts_bot.append(V(x, y2, 0.0))
        cen = sum(pts_top, Vector()) / len(pts_top)
        top_ids, bot_ids = [], []
        for pt, pb in zip(pts_top, pts_bot):
            d = pt - cen
            d.z = 0
            d.normalize()
            top_ids.append(b.vertex(pt, d, (pt.x * 8, pt.y * 8), (0.1, 0.8, 1, 1)))
            bot_ids.append(b.vertex(pb, d, (pb.x * 8, pb.y * 8 + 0.2), (0.1, 0.8, 1, 1)))
        n = len(loop)
        for i in range(n):
            i2 = (i + 1) % n
            q = [top_ids[i], bot_ids[i], bot_ids[i2], top_ids[i2]]
            fix_winding(b, q, V(cen.x, cen.y, 0.013))
            b.face(q, m["leather.polymer"])
        cb = b.vertex(V(cen.x, cen.y, 0.0), V(0, 0, -1), (0, 0), (0.1, 0.8, 1, 1))
        for i in range(n):
            i2 = (i + 1) % n
            q = [bot_ids[i2], bot_ids[i], cb]
            fix_winding(b, q, V(cen.x, cen.y, 0.05))
            b.face(q, m["leather.polymer"])
        common.box(b, (cx, heel_y - 0.04, 0.06), (0.098, 0.05, 0.05), m["leather.boots"], colour=(0.2, 0.7, 1, 1), bevel=0.012)
        for k in range(5):
            t = 0.44 - k * 0.07
            y = heel_y - t * length
            common.box(b, (cx, y, top_at(t) + 0.002), (0.04, 0.008, 0.005), m["leather.polymer"],
                       colour=(0.1, 0.4, 1, 1))
        common.box(b, (top_c.x, top_c.y + 0.07, boot_top - 0.02), (0.025, 0.008, 0.05), m["leather.straps"], colour=(0.1, 0.3, 1, 1))
        add(start)
        out.append((b, np.array(weights)))
    return out


def fix_winding(b, ids, inside):
    """Reverses a face's corner order in place when its geometric normal points toward `inside`."""
    p = [Vector(b.verts[i]) for i in ids]
    if len(p) == 4:
        n = (p[2] - p[0]).cross(p[3] - p[1])
    else:
        n = (p[1] - p[0]).cross(p[2] - p[0])
    c = sum(p, Vector()) / len(p)
    if n.dot(c - inside) < 0:
        ids.reverse()


def cylinder(builder, a, b, r, mat, sides=12):
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    up = V(0, 0, 1) if abs(d.z) < 0.9 else V(1, 0, 0)
    u = d.cross(up).normalized()
    w = d.cross(u)
    ra, rb = [], []
    for s in range(sides + 1):
        t = 2 * math.pi * s / sides
        n = u * math.cos(t) + w * math.sin(t)
        ra.append(builder.vertex(a + n * r, n, (s / sides * 0.5, 0), (0.15, 0.1, 1, 1)))
        rb.append(builder.vertex(b + n * r, n, (s / sides * 0.5, (b - a).length * 2), (0.15, 0.1, 1, 1)))
    for s in range(sides):
        builder.face([ra[s], ra[s + 1], rb[s + 1], rb[s]], mat)
    for c, nrm, rev in ((a, -d, True), (b, d, False)):
        ids = []
        for s in range(sides):
            t = 2 * math.pi * s / sides
            p = c + (u * math.cos(t) + w * math.sin(t)) * r
            ids.append(builder.vertex(p, nrm, (math.cos(t) * r * 2, math.sin(t) * r * 2), (0.15, 0.1, 1, 1)))
        builder.face(ids[::-1] if rev else ids, mat)


# ================================================================================================ rifle

GRIP_R = V(0.0, 0.0, -0.05)       # right hand palm centre on the pistol grip (rifle frame)
GRIP_L = V(0.22, 0.0, -0.012)     # left hand under the handguard
STOCK_END = V(-0.37, 0.0, 0.02)
SIGHT = V(0.03, 0.0, 0.095)


def build_rifle(m):
    """An invented carbine (rifle frame: x forward along the bore, y left, z up; origin at the top of the grip)."""
    b = MeshBuilder()
    gun, poly = m["paint.gun"], m["leather.polymer"]
    col = (0.05, 0.08, 1, 1)

    def bx(c, s, mat, bevel=0.003, rot=None):
        mtx = Matrix.Translation(c) @ (rot or Matrix.Identity(4))
        common.box(b, (0, 0, 0), s, mat, matrix=mtx, colour=col, bevel=bevel, uv_scale=4.0)

    bx(V(0.05, 0, 0.012), (0.27, 0.026, 0.05), gun)                 # lower receiver
    bx(V(0.06, 0, 0.05), (0.3, 0.028, 0.028), gun)                  # upper receiver
    bx(V(0.06, 0, 0.068), (0.3, 0.02, 0.008), gun, bevel=0.001)     # top rail
    for k in range(12):
        bx(V(-0.07 + k * 0.024, 0, 0.073), (0.012, 0.022, 0.004), gun, bevel=0.0)
    # Handguard: an octagonal tube with slots.
    pts = [V(0.21, 0, 0.042), V(0.5, 0, 0.042)]
    common.tube(b, pts, [0.023, 0.023], poly, 8, uv_scale=8.0, colour_fn=lambda co, d, t: col)
    for k in range(5):
        bx(V(0.25 + k * 0.05, 0.0235, 0.042), (0.025, 0.002, 0.012), gun, bevel=0.0)
        bx(V(0.25 + k * 0.05, -0.0235, 0.042), (0.025, 0.002, 0.012), gun, bevel=0.0)
    common.tube(b, [V(0.5, 0, 0.042), V(0.64, 0, 0.042)], [0.0085, 0.0085], gun, 8, uv_scale=8.0, colour_fn=lambda co, d, t: col)
    common.tube(b, [V(0.64, 0, 0.042), V(0.69, 0, 0.042)], [0.014, 0.014], gun, 8, uv_scale=8.0, colour_fn=lambda co, d, t: col)
    # Foregrip under the handguard (the left hand holds round it).
    common.tube(b, [V(0.33, 0, 0.02), V(0.335, 0, -0.06)], [0.014, 0.013], poly, 8, colour_fn=lambda co, d, t: col)
    # Pistol grip, trigger guard, magazine (curved), stock and buffer tube.
    bx(V(-0.012, 0, -0.045), (0.034, 0.026, 0.1), poly, rot=Matrix.Rotation(-0.3, 4, "Y"))
    bx(V(0.04, 0, -0.022), (0.06, 0.006, 0.006), gun, bevel=0.0)
    for k in range(5):
        a = 0.06 * k
        bx(V(0.095 + 0.012 * k, 0, -0.03 - 0.03 * k), (0.032, 0.022, 0.034), poly, bevel=0.002, rot=Matrix.Rotation(-0.25 - a, 4, "Y"))
    common.tube(b, [V(-0.1, 0, 0.04), V(-0.26, 0, 0.035)], [0.015, 0.015], gun, 8, colour_fn=lambda co, d, t: col)
    bx(V(-0.3, 0, 0.022), (0.15, 0.034, 0.06), poly, bevel=0.006, rot=Matrix.Rotation(0.06, 4, "Y"))
    bx(V(-0.372, 0, 0.012), (0.02, 0.036, 0.11), poly, bevel=0.005)
    # Optic: a compact sight with a hood.
    bx(V(0.03, 0, 0.098), (0.07, 0.03, 0.035), gun, bevel=0.004)
    common.tube(b, [V(0.065, 0, 0.1), V(0.075, 0, 0.1)], [0.014, 0.014], m["paint.gun"], 10, colour_fn=lambda co, d, t: col)
    bx(V(0.18, 0, 0.074), (0.015, 0.008, 0.02), gun)                # front iron sight folded
    # Sling loops.
    bx(V(0.48, -0.025, 0.03), (0.02, 0.006, 0.015), gun, bevel=0.0)
    return b


# ================================================================================================ posing

def two_bone(a, target, l1, l2, pole):
    d_vec = target - a
    d = min(d_vec.length, l1 + l2 - 1e-4)
    d = max(d, abs(l1 - l2) + 1e-4)
    direction = d_vec.normalized()
    x = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
    h = math.sqrt(max(l1 * l1 - x * x, 0.0))
    q = pole - direction * pole.dot(direction)
    if q.length < 1e-6:
        q = direction.orthogonal()
    q.normalize()
    mid = a + direction * x + q * h
    reached = a + direction * d
    return mid, (target - reached).length


def frame_from(y_axis, z_hint):
    y = y_axis.normalized()
    x = y.cross(z_hint)
    if x.length < 1e-6:
        x = y.orthogonal()
    x.normalize()
    z = x.cross(y)
    return Matrix((x, y, z)).transposed()


def rot_between_frames(y0, h0, y1, h1):
    """Rotation taking the frame (y0, hinge h0) to (y1, h1)."""
    f0 = frame_from(y0, h0)
    f1 = frame_from(y1, h1)
    return f1 @ f0.transposed()


class Poser:
    def __init__(self, arm, seg, body):
        self.arm = arm
        self.seg = seg
        self.j = body.joints
        self.rest = {b: arm.data.bones[b].matrix_local.copy() for b in BONES}
        self.world = {}   # bone -> pose matrix (armature space)

    def length(self, bone):
        h, t = self.seg[bone]
        return (t - h).length

    def set_rot(self, bone, rot, head):
        r = self.rest[bone]
        m3 = rot @ r.to_3x3()
        m4 = m3.to_4x4()
        m4.translation = head
        self.world[bone] = m4

    def tail(self, bone):
        m4 = self.world[bone]
        return m4.translation + (m4.to_3x3() @ V(0, 1, 0)) * self.length(bone)

    def point(self, bone, rest_point):
        """Where a point fixed to a bone in the rest pose is now."""
        r = self.rest[bone]
        return self.world[bone] @ (r.inverted() @ rest_point)

    def apply(self):
        pb = self.arm.pose.bones
        for name in BONES:   # parents first
            pb[name].matrix = self.world[name]
            bpy.context.view_layer.update()


def euler(x=0.0, y=0.0, z=0.0):
    """Rotation in the body frame: x = lean forward (+), y = side bend (+ toward the character's right), z = turn left."""
    return (Matrix.Rotation(z, 3, "Z") @ Matrix.Rotation(y, 3, "Y") @ Matrix.Rotation(x, 3, "X"))


def pose_body(P, spec, rifle_m):
    """Sets every bone from a pose spec. spec keys: root (Vector hips position), body (3x3 rotation of the pelvis),
    spine [3 rotations], neck, head (rotations relative to the parent chain), feet: {s: (ankle, forward, up, pole,
    toe_bend)}, shoulders: {s: rotation}, arm poles {s: Vector}, rifle (4x4)."""
    j = P.j
    R = spec["body"]
    P.set_rot("Hips", R, spec["root"])
    acc = R
    head_pos = P.tail("Hips")
    for name, r in zip(("Spine", "Spine1", "Spine2"), spec["spine"]):
        acc = acc @ r
        P.set_rot(name, acc, head_pos)
        head_pos = P.tail(name)
    chest = acc
    neck_acc = chest @ spec["neck"]
    P.set_rot("Neck", neck_acc, P.point("Spine2", j["neck"]))
    P.set_rot("Head", neck_acc @ spec["head"], P.tail("Neck"))
    residual = {}
    # Arms.
    for s in ("L", "R"):
        n = SIDE[s]
        sh_rot = chest @ spec["shoulders"].get(s, Matrix.Identity(3))
        P.set_rot(f"{n}Shoulder", sh_rot, P.point("Spine2", j[f"clav_{s}"]))
        shoulder = P.tail(f"{n}Shoulder")
        # Hand frame from the rifle grip.
        if s == "R":
            f_dir = rifle_m.to_3x3() @ spec.get("hand_r_dir", V(0.9, 0.0, -0.42))
            palm_n = rifle_m.to_3x3() @ V(0, 1, 0)
            grip = rifle_m @ GRIP_R
        else:
            f_dir = rifle_m.to_3x3() @ spec.get("hand_l_dir", V(0.25, -0.85, 0.45))
            palm_n = rifle_m.to_3x3() @ V(0, 0, 1)
            grip = rifle_m @ GRIP_L
        f_dir.normalize()
        # Rest hand frame: finger direction and palm normal (palm faces the body's midline in the A-pose).
        f0 = j[f"hand_dir_{s}"]
        p0 = V(-1, 0, 0) if s == "L" else V(1, 0, 0)
        p0 = (p0 - f0 * p0.dot(f0)).normalized()
        palm_n = (palm_n - f_dir * palm_n.dot(f_dir)).normalized()
        R_hand = rot_between_frames(f0, p0, f_dir, palm_n)
        palm_rest = j[f"palm_{s}"]
        wrist_rest = j[f"wrist_{s}"]
        wrist = grip - palm_n * spec.get("grip_offset", 0.03) - R_hand @ (palm_rest - wrist_rest)
        l1, l2 = P.length(f"{n}Arm"), P.length(f"{n}ForeArm")
        pole = spec["arm_poles"][s]
        elbow, miss = two_bone(shoulder, wrist, l1, l2, pole)
        residual[f"hand_{s}"] = miss
        # Upper arm and forearm rotations (hinge-consistent), forearm takes half the hand's twist.
        fwd0 = V(0, -1, 0)
        ua0 = (j[f"elbow_{s}"] - j[f"shoulder_{s}"]).normalized()
        fa0 = (j[f"wrist_{s}"] - j[f"elbow_{s}"]).normalized()
        hinge0 = ua0.cross(fwd0).normalized()
        ua1 = (elbow - shoulder).normalized()
        fa1 = (wrist - elbow).normalized()
        hinge1 = ua1.cross(fa1)
        if hinge1.length < 1e-3:
            hinge1 = ua1.cross(pole)
        hinge1.normalize()
        R_ua = rot_between_frames(ua0, hinge0, ua1, hinge1)
        R_fa = rot_between_frames(fa0, hinge0, fa1, hinge1)
        # Twist: compare where the hand frame would put the rest palm with the forearm frame's.
        hand_x = R_hand @ p0
        fa_x = R_fa @ p0
        hx = (hand_x - fa1 * hand_x.dot(fa1)).normalized()
        fx = (fa_x - fa1 * fa_x.dot(fa1)).normalized()
        twist = math.atan2(fx.cross(hx).dot(fa1), fx.dot(hx))
        R_fa = Matrix.Rotation(twist * 0.5, 3, fa1) @ R_fa
        P.set_rot(f"{n}Arm", R_ua, shoulder)
        P.set_rot(f"{n}ForeArm", R_fa, P.tail(f"{n}Arm"))
        P.set_rot(f"{n}Hand", R_hand, P.tail(f"{n}ForeArm"))
        # Fingers curl round the grip; the thumb closes over it.
        curl_axis = (f_dir.cross(palm_n)).normalized()
        if s == "L":
            curl_axis = -curl_axis
        c1, c2 = spec.get("curl", (1.1, 1.2))
        R_i1 = Matrix.Rotation(c1 * (1 if s == "R" else -1) * -1, 3, curl_axis) @ R_hand
        R_i1 = Matrix.Rotation(-c1, 3, curl_axis) @ R_hand if True else R_i1
        P.set_rot(f"{n}HandIndex1", curl_fix(R_hand, f_dir, palm_n, c1), P.point(f"{n}Hand", j[f"knuckle_{s}"]))
        P.set_rot(f"{n}HandIndex2", curl_fix(R_hand, f_dir, palm_n, c1 + c2), P.tail(f"{n}HandIndex1"))
        P.set_rot(f"{n}HandThumb1", curl_fix(R_hand, f_dir, palm_n, 0.5), P.point(f"{n}Hand", j[f"thumb_base_{s}"]))
    # Legs.
    for s in ("L", "R"):
        n = SIDE[s]
        ankle, fwd, up, pole, toe_bend = spec["feet"][s]
        hip = P.point("Hips", j[f"hip_{s}"])
        l1, l2 = P.length(f"{n}UpLeg"), P.length(f"{n}Leg")
        if spec.get("kneel") == s:
            # The knee goes on the ground below the hip (thigh a little forward), the shin lies back along the
            # ground to the ankle, raised on the curled toes.
            kz = spec.get("knee_z", 0.075)
            dz = hip.z - kz
            horiz = math.sqrt(max(l1 * l1 - dz * dz, 0.0))
            back = V(0, 1, 0)
            knee_t = hip + V(0, -1, 0) * horiz + V(0, 0, -dz)
            rise = spec.get("ankle_rise", 0.07)
            ankle = knee_t + back * math.sqrt(max(l2 * l2 - rise * rise, 0.0)) * 0.995 + V(0, 0, rise) + V(spec.get("ankle_dx", 0.0), 0, 0)
        knee, miss = two_bone(hip, ankle, l1, l2, pole)
        residual[f"foot_{s}"] = miss
        back0 = V(0, 1, 0)
        th0 = (j[f"knee_{s}"] - j[f"hip_{s}"]).normalized()
        sh0 = (j[f"ankle_{s}"] - j[f"knee_{s}"]).normalized()
        hinge0 = th0.cross(back0).normalized()
        th1 = (knee - hip).normalized()
        sh1 = (ankle - knee).normalized()
        hinge1 = th1.cross(sh1)
        if hinge1.length < 1e-3:
            hinge1 = th1.cross(-pole)
        hinge1.normalize()
        P.set_rot(f"{n}UpLeg", rot_between_frames(th0, hinge0, th1, hinge1), hip)
        P.set_rot(f"{n}Leg", rot_between_frames(sh0, hinge0, sh1, hinge1), P.tail(f"{n}UpLeg"))
        # Foot: rest forward (-y) and up (+z) to the asked forward / up.
        R_foot = rot_between_frames(V(0, -1, 0), V(0, 0, 1), fwd, up)
        R_foot = frame_from(fwd, up) @ frame_from(V(0, -1, 0), V(0, 0, 1)).transposed()
        P.set_rot(f"{n}Foot", R_foot, P.tail(f"{n}Leg"))
        side_axis = (fwd.cross(up)).normalized()
        R_toe = Matrix.Rotation(toe_bend, 3, side_axis) @ R_foot
        P.set_rot(f"{n}ToeBase", R_toe, P.point(f"{n}Foot", j[f"ball_{s}"]))
    return residual


def curl_fix(R_hand, f_dir, palm_n, angle):
    """Rotates the hand's rotation so the fingers bend toward the palm by `angle`."""
    axis = f_dir.cross(palm_n).normalized()
    return Matrix.Rotation(angle, 3, axis) @ R_hand


def rifle_matrix(origin, forward, up=V(0, 0, 1), cant=0.0):
    x = forward.normalized()
    y = up.cross(x).normalized()
    z = x.cross(y)
    m3 = Matrix((x, y, z)).transposed()
    m3 = m3 @ Matrix.Rotation(cant, 3, "X")
    m4 = m3.to_4x4()
    m4.translation = origin
    return m4


def pose_specs(j, P):
    """The four poses. The body faces -y in Blender (rest), +x after export."""
    F = V(0, -1, 0)
    hips0 = j["hips"]
    specs = {}
    ankle_h = {s: j[f"ankle_{s}"].z for s in ("L", "R")}
    flat_up = V(0, 0, 1)

    # ---------------- run: torso leaning forward, left foot planted ahead, right foot pushing off behind (toe).
    lean = 0.62
    root = V(0.0, -0.08, hips0.z - 0.12)
    body_r = euler(x=lean * 0.6, z=-0.38)
    spec = {
        "root": root, "body": body_r,
        "spine": [euler(x=0.08, z=0.04), euler(x=0.06, z=0.04), euler(x=0.02, z=0.02)],
        "neck": euler(x=-0.15, z=0.1), "head": euler(x=-0.2, z=0.12),
        "shoulders": {"L": euler(z=0.05), "R": euler(z=-0.08)},
        "arm_poles": {"L": V(0.6, 0.3, -0.6), "R": V(-0.8, 0.4, -0.3)},
        "feet": {
            "L": (V(j["ankle_L"].x + 0.02, -0.38, ankle_h["L"] + 0.01), V(0.06, -1, 0.05), V(0.0, 0.05, 1), V(0.0, -1, 0.2), 0.0),
            "R": (V(j["ankle_R"].x - 0.01, 0.5, 0.24), V(0.0, -0.42, -0.91), V(0.0, -0.91, 0.42), V(0.0, -1, -0.1), 0.75),
        },
        "curl": (1.2, 1.25),
    }
    specs["run"] = spec

    # ---------------- crouch_walk: deep crouch, torso forward, rifle at a compressed ready.
    root = V(0.0, -0.02, hips0.z - 0.26)
    spec = {
        "root": root, "body": euler(x=0.62, z=-0.72),
        "spine": [euler(x=0.1, z=0.06), euler(x=0.05, z=0.05), euler(x=0.0, z=0.04)],
        "neck": euler(x=-0.45, z=0.1), "head": euler(x=-0.35, z=0.12, y=-0.15),
        "shoulders": {"L": euler(z=0.05), "R": euler(z=-0.05)},
        "arm_poles": {"L": V(0.7, 0.2, -0.7), "R": V(-0.9, 0.3, -0.3)},
        "feet": {
            "L": (V(j["ankle_L"].x + 0.06, -0.36, ankle_h["L"]), V(0.1, -1, 0), flat_up, V(0.2, -1, 0.0), 0.0),
            "R": (V(j["ankle_R"].x - 0.04, 0.36, 0.19), V(0.0, -0.62, -0.78), V(0.0, -0.78, 0.62), V(-0.1, -1, 0.2), 0.7),
        },
        "curl": (1.2, 1.25),
    }
    specs["crouch_walk"] = spec

    # ---------------- kneel_aim: right knee down, left foot forward, rifle shouldered and level.
    thigh = P.length("RightUpLeg")
    root = V(0.02, 0.06, 0.045 + thigh * 0.965 + (j["hips"].z - j["hip_R"].z))
    spec = {
        "root": root, "body": euler(x=0.08, z=-0.72),
        "spine": [euler(x=0.04, z=0.08), euler(x=0.05, z=0.08), euler(x=0.02, z=0.05, y=-0.04)],
        "neck": euler(x=0.1, z=0.12), "head": euler(x=0.2, y=-0.25, z=0.12),
        "shoulders": {"L": euler(z=0.12), "R": euler(z=-0.05, x=-0.1)},
        "arm_poles": {"L": V(0.4, 0.1, -1.0), "R": V(-1.0, 0.3, -0.2)},
        "feet": {
            "L": (V(0.16, -0.42, ankle_h["L"]), V(0.25, -1, 0), flat_up, V(0.1, -1, 0.3), 0.0),
            "R": (V(-0.14, 0.52, 0.12), V(0.0, -0.25, -0.97), V(0.0, -0.97, 0.25), V(0.0, -1, -0.2), 1.05),
        },
        "curl": (1.2, 1.25), "kneel": "R", "knee_z": 0.07, "ankle_rise": 0.075,
    }
    specs["kneel_aim"] = spec

    # ---------------- prone: lying on the front, propped on the elbows, rifle aimed forward, legs apart.
    body_r = euler(x=math.radians(84), z=-0.22)
    root = V(0.0, 0.25, 0.15)
    spec = {
        "root": root, "body": body_r,
        "spine": [euler(x=-0.02), euler(x=-0.05), euler(x=-0.05)],
        "neck": euler(x=-0.45, z=0.1), "head": euler(x=-0.45, y=-0.15, z=0.12),
        "shoulders": {"L": euler(z=0.06), "R": euler(z=-0.06)},
        "arm_poles": {"L": V(0.35, 0.1, -1.0), "R": V(-0.35, 0.1, -1.0)},
        "feet": {
            "L": (V(0.27, 1.06, 0.11), V(0.3, 0.5, -0.8), V(0.2, -0.85, -0.5), V(0.2, 0.0, -1), 0.5),
            "R": (V(-0.23, 1.07, 0.11), V(-0.3, 0.5, -0.8), V(-0.2, -0.85, -0.5), V(-0.2, 0.0, -1), 0.5),
        },
        "curl": (1.2, 1.25),
    }
    specs["prone"] = spec
    return specs


def place_rifle_for(P, spec, pose):
    """Puts the rifle where the pose needs it, relative to the posed chest / shoulders."""
    j = P.j
    sh_r = P.tail("RightShoulder")
    chest_rot = P.world["Spine2"].to_3x3() @ P.rest["Spine2"].to_3x3().inverted()
    if pose == "run":
        # Low ready: stock in the shoulder pocket, muzzle down in front and a little to the left.
        aim = V(0.3, -1.0, -0.5).normalized()
        pocket = sh_r + chest_rot @ V(0.05, -0.08, -0.05)
        origin = pocket - rifle_axes(aim) @ STOCK_END
        return rifle_matrix(origin, aim)
    if pose == "crouch_walk":
        aim = (V(0, -1, -0.38)).normalized()
        pocket = sh_r + chest_rot @ V(0.04, -0.07, -0.04)
        origin = pocket - rifle_axes(aim) @ STOCK_END
        return rifle_matrix(origin, aim)
    if pose == "kneel_aim":
        aim = V(0.0, -1, 0.0)
        pocket = sh_r + chest_rot @ V(0.045, -0.06, -0.035)
        origin = pocket - rifle_axes(aim) @ STOCK_END
        return rifle_matrix(origin, aim)
    if pose == "prone":
        aim = V(0.08, -1, -0.02).normalized()
        pocket = sh_r + chest_rot @ V(0.05, -0.05, -0.03) - V(0, 0, 0.05)
        origin = pocket - rifle_axes(aim) @ STOCK_END
        return rifle_matrix(origin, aim)
    raise ValueError(pose)


def rifle_axes(forward, up=V(0, 0, 1)):
    x = forward.normalized()
    y = up.cross(x).normalized()
    z = x.cross(y)
    return Matrix((x, y, z)).transposed()


# ================================================================================================ assembly

def build_meshes(body, W, seg, m):
    """Builds the skinned rest-pose soldier as one Blender mesh with vertex groups, plus the rifle mesh."""
    layers = build_layers(body, W, seg, m)
    # A BVH of the clothed torso and legs (no arms) for projecting gear onto the clothes.
    torso_regions = ("chest", "belly", "pelvis", "thigh_L", "thigh_R")
    pushed = [tuple(body.v[i] + body.normals[i] * (0.02 if body.vregion[i].startswith(("thigh", "pelvis")) else 0.033))
              for i in range(len(body.v))]
    polys = [f for fi, f in enumerate(body.f) if body.region[fi] in torso_regions]
    bvh = BVHTree.FromPolygons(pushed, polys)
    gear = build_gear(body, bvh, m)
    gear += build_boots(body, m)

    # Merge: layers (with weights) and gear (weights by nearest body vertex, or one bone).
    builder = MeshBuilder()
    weights = []
    kd = KDTree(len(body.v))
    for i, p in enumerate(body.v):
        kd.insert(Vector(p), i)
    kd.balance()
    for layer in layers:
        bm = layer["bm"]
        bm.normal_update()
        uv_layer = bm.loops.layers.uv.get("UVMap")
        for f in bm.faces:
            ids = []
            for loop in f.loops:
                v = loop.vert
                uv = loop[uv_layer].uv if uv_layer else (0, 0)
                colour = vertex_colour(layer["name"], v.co)
                ids.append(builder.vertex(v.co, v.normal, (uv.x, uv.y), colour))
                w = layer["weights"].get(v.index)
                if w is None:
                    _, k, _ = kd.find(v.co)
                    w = W[k]
                weights.append(w)
            builder.face(ids, layer["mats"][f.material_index])
        bm.free()
    head_i = BONES.index("Head")
    for gb, bone in gear:
        base = len(builder.verts)
        builder.append(gb)
        for vi in range(base, len(builder.verts)):
            if isinstance(bone, np.ndarray):
                w = bone[vi - base]
            elif bone == "trunk":
                # Kit on the torso follows the trunk and collar bones under it (never an arm, a leg or the head).
                hits = kd.find_n(Vector(builder.verts[vi]), 6)
                w = np.mean([W[k] for _, k, _ in hits], axis=0)
                trunk = [BONES.index(b_) for b_ in ("Hips", "Spine", "Spine1", "Spine2", "LeftShoulder", "RightShoulder")]
                keep = np.zeros(len(BONES))
                keep[trunk] = w[trunk]
                w = keep if keep.sum() > 1e-6 else np.eye(len(BONES))[BONES.index("Spine2")]
                w = w / w.sum()
            elif bone is not None:
                w = np.zeros(len(BONES))
                w[BONES.index(bone)] = 1.0
            else:
                # Nearest body points, averaged (gear moves with the torso surface under it).
                hits = kd.find_n(Vector(builder.verts[vi]), 6)
                w = np.mean([W[k] for _, k, _ in hits], axis=0)
                # Gear never follows arms or hands.
                for b_ in BONES:
                    if any(x in b_ for x in ("Arm", "Hand")):
                        w[BONES.index(b_)] = 0.0
                if w.sum() < 1e-6:
                    w[BONES.index("Spine2")] = 1.0
                w = w / w.sum()
            weights.append(w)
        # Kit gets little snow (the builders' default colour allows full snow).
        for vi in range(base, len(builder.colours)):
            c = builder.colours[vi]
            builder.colours[vi] = (min(c[0], 0.25), c[1], c[2], c[3])
    del head_i
    obj = builder.build("SoldierMesh")
    # Recompute vertex colours' cavity later; set up vertex groups.
    for b_ in BONES:
        obj.vertex_groups.new(name=b_)
    for vi, w in enumerate(weights):
        for bi in np.nonzero(w > 0.01)[0]:
            obj.vertex_groups[BONES[bi]].add([vi], float(w[bi]), "REPLACE")
    rifle = build_rifle(m).build("Rifle")
    return obj, rifle


def vertex_colour(layer, co):
    """r snow (low, soldiers move), g dirt (boots, lower legs, knees), b cavity (baked later)."""
    z = co.z
    if layer == "trousers":
        return (0.12, max(0.0, min(0.45, (0.55 - z) * 1.0)), 1.0, 1.0)
    if layer == "gloves":
        return (0.05, 0.15, 1.0, 1.0)
    if layer == "face":
        return (0.0, 0.0, 1.0, 1.0)
    return (0.15, 0.05, 1.0, 1.0)


def posed_copy(obj, arm, rifle, rifle_m, name):
    """The evaluated (posed) mesh as a new object, joined with the rifle placed at rifle_m."""
    deps = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(deps)
    mesh = bpy.data.meshes.new_from_object(ev, depsgraph=deps)
    posed = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(posed)
    rm = rifle.data.copy()
    rm.transform(rifle_m)
    r_obj = bpy.data.objects.new(name + "_rifle", rm)
    bpy.context.scene.collection.objects.link(r_obj)
    bpy.ops.object.select_all(action="DESELECT")
    posed.select_set(True)
    r_obj.select_set(True)
    bpy.context.view_layer.objects.active = posed
    bpy.ops.object.join()
    return posed


def ground_and_face(obj, pose):
    """Shifts the posed mesh so its lowest point is on the ground (prone sinks 1 cm into the snow) and turns it to
    face +x (Blender front -y -> +x)."""
    mesh = obj.data
    zs = np.array([v.co.z for v in mesh.vertices])
    sink = 0.01 if pose == "prone" else 0.0
    shift = -zs.min() - sink
    xy = np.array([v.co[:2] for v in mesh.vertices])
    mid = np.array([np.median(xy[:, 0]), np.median(xy[:, 1])])
    mesh.transform(Matrix.Translation((-mid[0], -mid[1], shift)))
    mesh.transform(Matrix.Rotation(math.pi / 2, 4, "Z"))
    mesh.update()


def contacts(obj, limit=0.025):
    """Ground contact points (game axes: x forward, y up, z = -Blender y): clusters of vertices within `limit` of
    the lowest point, one point per 12 cm cell."""
    cells = {}
    floor = min(v.co.z for v in obj.data.vertices)
    for v in obj.data.vertices:
        if v.co.z < floor + limit:
            key = (round(v.co.x / 0.12), round(v.co.y / 0.12))
            cells.setdefault(key, []).append(v.co.copy())
    pts = []
    for vs in cells.values():
        low = min(vs, key=lambda p: p.z)
        pts.append([round(low.x, 4), round(low.z, 4), round(-low.y, 4)])
    return sorted(pts)


def set_faction(materials, faction):
    for name, mat in materials.items():
        col = FACTIONS[faction][name]
        mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*col, 1.0)
        # Viewport / workbench colour (the review videos): skin's colour lives in its texture (tint white), so the
        # flat review colour is the texture's mean tone instead of white.
        mat.diffuse_color = (*(SKIN_VIEW if name == "skin" else col), 1.0)


def make_materials():
    mats = {}
    for name in FACTIONS["a"]:
        rough = 0.5 if name == "skin" else 1.0
        metal = 1.0 if name.startswith("paint") else 0.0
        mats[name] = common.material(name, (*FACTIONS["a"][name], 1.0), roughness=rough, metallic=metal)
    return mats


def build(preview=False, gpu=False):
    safety_check()
    common.reset_scene()
    body = Body()
    seg = bone_segments(body.joints)
    for k in ("hips", "spine_b", "neck", "head", "shoulder_L", "elbow_L", "wrist_L", "hip_L", "knee_L", "ankle_L", "ball_L"):
        print(f"  joint {k}: {tuple(round(c, 3) for c in body.joints[k])}")
    arm = make_armature(seg)
    W = body_weights(body, seg)
    m = make_materials()
    obj, rifle = build_meshes(body, W, seg, m)
    print(f"  rest mesh: {common.triangle_count(obj)} triangles (+ rifle {common.triangle_count(rifle)})")
    common.bake_cavity(obj, rays=10, distance=0.12)
    common.bake_cavity(rifle, rays=6, distance=0.05)
    obj.parent = arm
    mod = obj.modifiers.new("Rig", "ARMATURE")
    mod.object = arm
    mod.use_vertex_groups = True

    P = Poser(arm, seg, body)
    specs = pose_specs(body.joints, P)
    contact_table = {}
    support_table = {}
    exported = {}
    arm.animation_data_create()
    # Vertices that belong mostly to each bone (for measuring what touches the ground).
    names = {g.index: g.name for g in obj.vertex_groups}
    owned = {}
    for v in obj.data.vertices:
        for g in v.groups:
            if g.weight > 0.5:
                owned.setdefault(names[g.group], []).append(v.index)
    # Parts that must rest on the ground in each pose; their targets are nudged until they do.
    touch = {"run": [("R", "foot")], "kneel_aim": [("L", "foot"), ("R", "knee"), ("R", "toe")],
             "crouch_walk": [("L", "foot"), ("R", "foot")], "prone": []}

    def lowest(bone_names):
        deps = bpy.context.evaluated_depsgraph_get()
        ev = obj.evaluated_get(deps)
        me = ev.to_mesh()
        z = min(me.vertices[i].co.z for b_ in bone_names for i in owned.get(b_, []))
        ev.to_mesh_clear()
        return z

    for pose in POSES:
        spec = specs[pose]
        spec["feet"] = {k: list(v) for k, v in spec["feet"].items()}
        for it in range(5):
            # Body without arms first to find the chest, then the rifle, then the arms solved to its grips.
            tmp_rifle = spec.get("rifle", rifle_matrix(V(0, -0.4, 1.0), V(0, -1, 0)))
            pose_body(P, spec, tmp_rifle)
            rifle_m = place_rifle_for(P, spec, pose)
            residual = pose_body(P, spec, rifle_m)
            P.apply()
            worst = 0.0
            for s, part in touch[pose]:
                S = SIDE[s]
                if part == "foot":
                    err = lowest([f"{S}Foot", f"{S}ToeBase"])
                    spec["feet"][s][0] = spec["feet"][s][0] - V(0, 0, err)
                elif part == "knee":
                    err = lowest([f"{S}Leg"])
                    spec["knee_z"] = spec["knee_z"] - err
                else:
                    err = lowest([f"{S}ToeBase"])
                    spec["ankle_rise"] = spec["ankle_rise"] - err
                worst = max(worst, abs(err))
            if worst < 0.004:
                break
        print(f"  pose {pose}: reach misses " + ", ".join(f"{k} {v * 100:.1f} cm" for k, v in residual.items()))
        # Keep the pose as an action for stage 2.
        action = bpy.data.actions.new(f"pose_{pose}")
        arm.animation_data.action = action
        for pb in arm.pose.bones:
            pb.keyframe_insert("location", frame=1)
            pb.keyframe_insert("rotation_quaternion", frame=1)
        action.use_fake_user = True
        posed = posed_copy(obj, arm, rifle, rifle_m, f"soldier_{pose}")
        ground_and_face(posed, pose)
        # How high each foot / knee / elbow sits above the ground (what should touch, does).
        clear = {}
        names = {g.index: g.name for g in posed.vertex_groups}
        for v in posed.data.vertices:
            for g in v.groups:
                if g.weight > 0.5:
                    nm = names[g.group]
                    if nm.endswith(("Foot", "ToeBase", "Leg", "ForeArm")):
                        clear[nm] = min(clear.get(nm, 9.0), v.co.z)
        print(f"  pose {pose}: lowest points " + ", ".join(f"{k} {v * 100:.1f} cm" for k, v in sorted(clear.items())))
        contact_table[pose] = contacts(posed)
        support_table[pose] = contacts(posed, limit=0.10)
        print(f"  pose {pose}: {common.triangle_count(posed)} triangles, {len(contact_table[pose])} contact cells")
        exported[pose] = posed
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)

    for faction, suffix in (("a", ""), ("b", "_b")):
        set_faction(m, faction)
        for pose, posed in exported.items():
            posed.name = "LOD0"
            path = os.path.join(common.MODELS, f"soldier_{pose}{suffix}.glb")
            common.export_glb([posed], path, max_tris=30000)
            posed.name = f"soldier_{pose}"
    set_faction(m, "a")
    with open(os.path.join(common.MODELS, "soldier_contacts.json"), "w", encoding="utf-8") as fh:
        json.dump({"note": "Per pose, model space (metres, x forward, y up), the lowest vertex of each 12 cm cell: "
                           "'poses' = cells within 2.5 cm of the lowest point (what touches the ground), 'support' = "
                           "cells within 10 cm (the body lying along the ground, for fitting it to the slope). Written "
                           "by tools/blender/build_soldier.py.", "poses": contact_table, "support": support_table},
                  fh, indent=1)
    common.save_work("soldier")
    return exported, m


if __name__ == "__main__":
    args = common.script_args()
    exported, mats = build()
    if "--preview" in args:
        import preview
        dev = "GPU" if "--gpu" in args else "CPU"
        for pose, posed in exported.items():
            for o in bpy.data.objects:
                o.hide_render = o is not posed
            views = [("close", dict(size=1000, width=1000, samples=64, pitch=16, yaw=55, distance=4.0)),
                     ("front", dict(size=700, width=700, samples=32, pitch=6, yaw=90, distance=4.6)),
                     ("right", dict(size=700, width=700, samples=32, pitch=6, yaw=0, distance=4.6)),
                     ("left", dict(size=700, width=700, samples=32, pitch=6, yaw=180, distance=4.6)),
                     ("head", dict(size=600, width=600, samples=48, pitch=10, yaw=70, distance=1.3)),
                     ("game", dict(size=500, width=500, samples=32, pitch=40, yaw=0, distance=14, lens=85))]
            for tag, kw in views:
                if tag == "head":
                    zs = [v.co.z for v in posed.data.vertices]
                    hi = max(zs)
                    kw["focus"] = max((v.co for v in posed.data.vertices if v.co.z > hi - 0.02), key=lambda c: c.z) - Vector((0, 0, 0.12))
                preview.render([posed], os.path.join(common.PREVIEWS, f"soldier_{pose}_{tag}.png"), device=dev, **kw)
