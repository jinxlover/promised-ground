"""Checks every exported model in assets/models before the game loads it.

Run: python tools/blender/check_assets.py            (exit 1 if any asset fails)
     python tools/blender/check_assets.py --selftest (proves each check catches a broken file)

Fails on: triangle budget (trees 60k / LOD1 20k, bushes 8k / 3k, the tank 80k / 20k, the carrier and the truck
40k / 12k, soldiers 30k / 8k, weapon_* 6k, cargo_* and debris_* 2k, everything else 3k), loose (unused) vertices,
non-unit scale or any node transform other than identity (named parts of a model in PARTS may be translated to their
pivot, never rotated or scaled; they must sit under LOD0; a skin's joints carry their bind pose), missing or non-unit
normals, missing or non-finite UVs, a primitive that is not indexed triangles, node names other than LOD0/LOD1 (LOD2 too for men and vehicles),
materials outside the game's library (or without their three texture maps), and a library that differs from
MeshPass.MaterialLibrary.
Own texture sets (material own.<set>, docs/asset-conventions.md): the three maps exist in
assets/textures/models/<model>/<set>/, are PNG, power of two, the same size, at most 2048 (truck, soldiers) or 1024
(everything else); UV0 of those primitives inside 0..1 without gross overlap (UV area at most 1); texel density at
least 512 px/m (soldiers), 1024 (weapons), 384 (truck); estimated VRAM of all model sets at most 0.8 GB.
Build 5: every vehicle sidecar listing "variants" (repaired, damaged, wreck) names files that exist (.glb and crowd
.body.json), with a health band for each non-repaired state; its "pieces" and "chain" name files that exist. A truck
variant (truck_damaged) may use its family's sidecar (truck.vehicle.json) when that lists it. --only truck,sower,plough
checks just those families (the whole-game VRAM total is then a note, with the family's share).
Runs with any Python 3 (no Blender needed).
"""
import copy
import json
import math
import os
import re
import struct
import sys
import tempfile
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.abspath(os.path.join(HERE, "..", ".."))
MODELS = os.path.join(PROJECT, "assets", "models")
TEXTURES = os.path.join(PROJECT, "assets", "textures")
MESHPASS = os.path.join(PROJECT, "src", "Dirtside", "Render", "MeshPass.cs")
COMMON = os.path.join(HERE, "common.py")
FOLDERS = {"planks": "weathered_brown_planks", "snow": "snow_02", "earth": "brown_mud_leaves_01"}

COMPONENT = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
COUNT = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


# Models whose LOD0 is split into named, separately movable parts (nodes under LOD0, with a mesh or empty markers):
# the parts each needs exactly once, and the pattern every other part name must match (vehicles, task 5).
PARTS = {"tank": ("Hull", "Turret", "Gun", "TrackL", "TrackR"),
         "carrier": ("Hull", "Turret", "Gun", "Ramp", "Wheel_L1", "Wheel_R1"),
         "truck": ("Cab", "Hood", "Bed", "Wheel_L1", "Wheel_R1")}
# The truck's state parts carry a suffix: Hood (intact), Hood_Damaged, Hood_Burnt (docs/asset-conventions.md).
_TRUCK = (r"Cab|Hood|Bed|Canvas|Bows|Tailgate|Winch|FuelTank|SpareWheel|SteeringWheel|Wheel_[LR]\d+|Cargo_\w+"
          r"|Door_\w+|Seat_\w+|Exit_\w+")
PART_NAMES = {"tank": re.compile(r"^(Hull|Turret|Gun|Track[LR]|Wheel_[LR]\d+|Link_[LR]\d+)$"),
              "carrier": re.compile(r"^(Hull|Turret|Gun|Ramp|Hatch_\w+|Door_\w+|Wheel_[LR]\d+|Seat_\w+|Exit_\w+)$"),
              "truck": re.compile(rf"^({_TRUCK})(_(Damaged|Burnt))?$")}
# Vehicles ship a sidecar <name>.vehicle.json: collision boxes (on existing nodes, positive sizes), wheel radii.
VEHICLES = ("tank", "carrier", "truck")
# v0.3.7 (F33): the crowd's vehicles whose bodies, wrecks and larger pieces (far level over 1,000 triangles) ship a LOD2 (vehicle_kit.lod2, build_ox.py).
VEHICLE_FAR = re.compile(r"^(flight_craft|flight_craft_door_[lr]|truck|truck_damaged|truck_wreck|sower_hull|sower_hull_damaged|sower_wreck|thatch_hull|thatch_hull_damaged|thatch_wreck|howitzer_tank_hull|howitzer_tank_hull_damaged|howitzer_tank_wreck|plough_hull|plough_wreck|ox_hull|ox_hull_damaged|ox_wreck|ox_turret|howitzer_tank_turret|thatch_hood|sower_rack|(sparrow|billygoat|lifter)_\w+)$")  # v0.3.10: the aircraft (build_air.py)

# Own texture sets: material own.<set>, maps in assets/textures/models/<model>/<set>/.
OWN_PREFIX = "own."
OWN_SET = re.compile(r"^[a-z0-9_]+$")
OWN_MAPS = ("Diffuse", "nor_gl", "arm")
OWN_VRAM_LIMIT = 0.8 * 1024 ** 3   # bytes, all model sets together (RGBA8 with a full mip chain)


# Bodies that move in numbers (docs/BODIES.md): triangles of LOD0, LOD1, LOD2. <kind>.gore.glb: 8,000 a piece.
_SMALL, _BUS, _GIANT = (6000, 1500, 250), (12000, 3000, 400), (40000, 8000, 1000)
_HOUSE = (16000, 5000, 1000)  # v0.3.10: the Snuffer (Rocket bug), at most three alive, looked at from close by (aircraft plan 8.4)
BODY_BUDGET = {"bug_hurrier": _SMALL, "bug_porter": _SMALL, "bug_biter": _SMALL, "bug_shoveller": _BUS, "bug_beadle": _BUS, "bug_censer": _BUS, "bug_bier": _GIANT, "bug_verger": _GIANT,
               "bug_mason": _SMALL, "bug_taper": _BUS, "bug_guard": _BUS, "bug_chrism": _SMALL,
               "bug_lych": _BUS, "bug_mourner": _BUS, "bug_snuffer": _HOUSE}  # v0.3.10: the Rocket bug; v0.1.2 bugart: the Builder bug, the Flame bug, the Hive guard; v0.3.1: the Medbug; v0.3.3 (v033-pit): the Lych; v0.3.3 (v033-bomber): the Bomber bug
BODY_LODS = ("LOD0", "LOD1", "LOD2")
CROWD_MEN = {"soldier_rifle", "soldier_gunner", "soldier_flame", "soldier_sergeant", "soldier_officer", "worker", "worker_hangar", "soldier_flyer"}  # v0.1.2 humans: drawn by the crowd, three levels


def body_of(name):
    """The kind a body file belongs to (bug_hurrier.gore -> bug_hurrier); the torn pieces wear the body's textures. A man's first-person
    files (soldier_rifle.fp, soldier_rifle.legs) wear his textures too, as the game finds them (CrowdKind.ViewOf)."""
    for end in (".gore", ".fp", ".legs"):
        if name.endswith(end):
            name = name[:-len(end)]; break
    return SAME_BODY.get(name, name)


# v0.1.2 humans: kinds of soldier drawn in the rifleman's body (CrowdKind.SameBody), with their own first-person files
SAME_BODY = {"soldier_marksman": "soldier_rifle", "soldier_shortgun": "soldier_rifle", "soldier_launcher": "soldier_rifle"}


def check_body(name, js, binary, folder=None):
    """docs/BODIES.md: at most 48 joints and 4 weights; body.json's parts are whole joints, and every vertex of a part hangs on that
    part's joints alone; clips exist, with the skin's joints in order; a gore piece for every part."""
    problems = []
    folder = folder or MODELS
    try:
        facts = json.load(open(os.path.join(folder, name + ".body.json"), encoding="utf-8"))
    except Exception as e:
        return [f"{name}.body.json unreadable: {e}"]
    if not js.get("skins"):
        return ["a body needs a skin"]
    nodes = js["nodes"]
    names = [nodes[j]["name"] for j in js["skins"][0]["joints"]]
    if len(names) > 48:
        problems.append(f"{len(names)} joints, at most 48")
    missing = [lod for lod in BODY_LODS if lod not in [n.get("name") for n in nodes]]
    if missing:
        problems.append(f"missing {missing}")
    owner = {}
    for part in facts.get("parts", []):
        for j in part["joints"]:
            if j not in names:
                problems.append(f"part {part['name']} names a joint {j} the skin has not")
            owner[j] = part["name"]
    need = ["leg_l1", "leg_r1", "leg_l2", "leg_r2", "arm_l", "arm_r", "plate_1", "plate_2", "plate_3", "plate_4", "plate_5", "head"]
    if name.startswith("bug_") and [p["name"] for p in facts.get("parts", [])][:12] != need:
        problems.append("body.json's parts are not the twelve of docs/BODIES.md in order")
    for n in nodes:
        if "mesh" not in n or n.get("name") not in BODY_LODS:
            continue
        for prim in js["meshes"][n["mesh"]]["primitives"]:
            at = prim["attributes"]
            if "JOINTS_0" not in at or "WEIGHTS_0" not in at:
                problems.append(f"{n['name']} is not skinned")
                continue
            for j, w in zip(accessor(js, binary, at["JOINTS_0"]), accessor(js, binary, at["WEIGHTS_0"])):
                if len({owner.get(names[a]) for a, b in zip(j, w) if b > 0}) > 1:
                    problems.append(f"{n['name']}: a vertex hangs on two parts ({sorted(names[a] for a, b in zip(j, w) if b > 0)})")
                    break
    for act, a in facts.get("acts", {}).items():
        for clip in [a["clip"], *a.get("others", [])]:
            path = os.path.join(folder, "..", "anim", f"{name}_{clip}.wlanim")
            try:
                d = open(path, "rb").read()
            except OSError:
                problems.append(f"act {act}: no clip {name}_{clip}.wlanim")
                continue
            count, pos, bones = struct.unpack_from("<I", d, 8)[0], 24, []
            for _ in range(count):
                bones.append(d[pos + 1:pos + 1 + d[pos]].decode())
                pos += 5 + d[pos]
            if bones != names:
                problems.append(f"clip {name}_{clip} has other joints than the skin")
    try:
        gjs, _ = read_glb(open(os.path.join(folder, name + ".gore.glb"), "rb").read())
        pieces = {n.get("name") for n in gjs["nodes"] if "mesh" in n}
        lost = [p["name"] for p in facts["parts"] if p["name"] not in pieces]
        if lost or not any(p.startswith("chunk") for p in pieces):
            problems.append(f"gore file lacks {lost or 'chunks'}")
    except Exception as e:
        problems.append(f"gore file unreadable: {e}")
    return problems


def model_kind(name):
    """The rule family a model name belongs to (the truck may be named truck or truck_<variant>)."""
    if name == "truck" or name.startswith("truck_"):
        return "truck"
    return name


def library_name(material):
    """A material may carry a variant after a dot (cloth.jacket): same textures, own tint (common.library_name)."""
    return material.split(".", 1)[0] if material else material


def own_set(material):
    """The set name of an own.<set> material, or None for library materials."""
    if material and material.startswith(OWN_PREFIX):
        return material[len(OWN_PREFIX):]
    return None


def budget(name, lod):
    kind = model_kind(name)
    if kind == "tank":
        return 80000 if lod == "LOD0" else 20000
    if kind in ("carrier", "truck") or name.startswith(("ox_", "thatch_", "sower", "plough")):  # the Ox's pieces (build_ox.py), v0.3.4 the Thatch's (build_thatch.py), and Build 5's Sower and Plough families (whole, _damaged, _wreck, pieces): the truck's budget
        return 40000 if lod == "LOD0" else 12000
    if name.startswith(("sparrow_", "billygoat_", "lifter_")):  # v0.3.10 (build_air.py): hulls and wrecks 32k / 9k / 1.2k, the pieces that move 4k / 1k / 200
        return ((32000, 9000, 1200) if name.endswith(("_hull", "_damaged", "_wreck")) else (4000, 1000, 200))[("LOD0", "LOD1", "LOD2").index(lod) if lod in ("LOD0", "LOD1", "LOD2") else 0]
    if name.startswith("flight_craft"):  # v0.3.10: the ship's bombing craft (air_ship.py; aircraft plan 8.4), its bay's doors
        return ((12000, 4000, 600) if name == "flight_craft" else (500, 200, 30))[("LOD0", "LOD1", "LOD2").index(lod) if lod in ("LOD0", "LOD1", "LOD2") else 0]
    if body_of(name) in BODY_BUDGET:
        return 8000 if name.endswith(".gore") else BODY_BUDGET[body_of(name)][("LOD0", "LOD1", "LOD2").index(lod) if lod in ("LOD0", "LOD1", "LOD2") else 0]
    if name.startswith(("soldier_", "worker")):  # Build 4: the worker is built as the soldiers are
        return 30000 if lod == "LOD0" else 8000
    if name.startswith("tree_"):
        return 60000 if lod == "LOD0" else 20000
    if name.startswith("bush_") and name != "bush_grass":
        return 8000 if lod == "LOD0" else 3000
    if name.startswith("weapon_"):
        return 6000
    if name.startswith(("debris_sparrow", "debris_billygoat", "debris_lifter")):  # v0.3.10: an engine, a wing, a ring with its fan: as big as a truck, one or two at a time
        return 4000 if lod == "LOD0" else 1000
    if name.startswith(("cargo_", "debris_")):
        return 2000
    return 3000


def own_max_size(name):
    """Largest map side for a model's own sets."""
    return 2048 if model_kind(name) == "truck" or name.startswith(("soldier_", "bug_", "worker")) or (name.startswith(("sparrow_", "billygoat_", "lifter_", "flight_craft")) and not name.endswith("_wreck")) else 1024  # v0.3.10: one set for a whole aircraft, all its pieces on it; a hurt hull is seen as near as a whole one


def own_min_density(name):
    """Texel density floor in pixels per metre (LOD0, average over each set), or None."""
    if name.startswith(("soldier_", "worker")):
        return 512
    if name.startswith("weapon_"):
        return 1024
    if model_kind(name) == "truck":
        return 384
    return None


def png_info(path):
    """(width, height) from a PNG header; raises ValueError for anything that is not a PNG."""
    with open(path, "rb") as fh:
        head = fh.read(33)
    if len(head) < 33 or head[:8] != b"\x89PNG\r\n\x1a\n" or head[12:16] != b"IHDR":
        raise ValueError("not a PNG")
    w, h = struct.unpack(">II", head[16:24])
    return w, h


def vram_bytes(w, h):
    """RGBA8 with a full mip chain, as TextureLoad uploads it."""
    return w * h * 4 * 4 // 3


def power_of_two(n):
    return n > 0 and n & (n - 1) == 0


def check_own_set(name, set_name, textures=TEXTURES):
    """Problems with one own set's maps, and the map size ((0, 0) if unknown)."""
    owner = body_of(name)
    if "@" in set_name:  # v0.1.2 humans: own.<set>@<model> wears another model's set (MeshPass.OwnSetFolder)
        set_name, owner = set_name.split("@", 1)
    if not OWN_SET.match(set_name) or not OWN_SET.match(owner):
        return [f"own set name {set_name!r} must be lower case letters, digits and _"], (0, 0)
    folder = os.path.join(textures, "models", owner, set_name)
    problems, sizes = [], []
    for kind in OWN_MAPS:
        path = os.path.join(folder, kind + ".png")
        if not os.path.exists(path):
            problems.append(f"own.{set_name}: {kind}.png missing in {folder}")
            continue
        try:
            w, h = png_info(path)
        except ValueError as e:
            problems.append(f"own.{set_name}: {kind}.png unreadable ({e})")
            continue
        sizes.append((w, h))
        if not (power_of_two(w) and power_of_two(h)):
            problems.append(f"own.{set_name}: {kind}.png is {w}x{h}, not a power of two")
        if max(w, h) > own_max_size(name):
            problems.append(f"own.{set_name}: {kind}.png is {w}x{h}, above {own_max_size(name)} for {name}")
    if len(set(sizes)) > 1:
        problems.append(f"own.{set_name}: maps differ in size {sorted(set(sizes))}")
    return problems, (sizes[0] if sizes else (0, 0))


def own_vram(textures=TEXTURES):
    """Estimated VRAM of every map under assets/textures/models, the sets found, and problems."""
    root = os.path.join(textures, "models")
    total, sets, problems = 0, [], []
    if not os.path.isdir(root):
        return 0, sets, problems
    for model in sorted(os.listdir(root)):
        mdir = os.path.join(root, model)
        if not os.path.isdir(mdir):
            continue
        for set_name in sorted(os.listdir(mdir)):
            sdir = os.path.join(mdir, set_name)
            if not os.path.isdir(sdir):
                continue
            sets.append((model, set_name))
            for kind in OWN_MAPS:
                path = os.path.join(sdir, kind + ".png")
                if os.path.exists(path):
                    try:
                        total += vram_bytes(*png_info(path))
                    except ValueError:
                        pass  # reported by the model's own check
    if total > OWN_VRAM_LIMIT:
        problems.append(f"model texture sets need about {total / 1024 ** 3:.2f} GB VRAM, limit "
                        f"{OWN_VRAM_LIMIT / 1024 ** 3:.1f} GB")
    return total, sets, problems


def library():
    """Material names from MeshPass.cs and common.py; they must agree."""
    cs = open(MESHPASS, encoding="utf-8").read()
    m = re.search(r"MaterialLibrary\s*=\s*\[([^\]]*)\]", cs)
    cs_names = re.findall(r'"([^"]+)"', m.group(1)) if m else []
    py = open(COMMON, encoding="utf-8").read()
    m = re.search(r"MATERIALS\s*=\s*\(([^)]*)\)", py)
    py_names = re.findall(r'"([^"]+)"', m.group(1)) if m else []
    return cs_names, py_names


def read_glb(data):
    if len(data) < 20:
        raise ValueError("too short to be a .glb")
    magic, version, length = struct.unpack_from("<III", data, 0)
    if magic != 0x46546C67 or version != 2 or length != len(data):
        raise ValueError("bad header (magic, version or length)")
    off = 12
    js, binary = None, b""
    while off + 8 <= len(data):
        clen, ctype = struct.unpack_from("<II", data, off)
        chunk = data[off + 8: off + 8 + clen]
        if ctype == 0x4E4F534A:
            js = json.loads(chunk.decode("utf-8"))
        elif ctype == 0x004E4942:
            binary = chunk
        off += 8 + clen
    if js is None:
        raise ValueError("no JSON chunk")
    return js, binary


def accessor(js, binary, index):
    acc = js["accessors"][index]
    view = js["bufferViews"][acc["bufferView"]]
    fmt, size = COMPONENT[acc["componentType"]]
    n = COUNT[acc["type"]]
    stride = view.get("byteStride", size * n)
    base = view.get("byteOffset", 0) + acc.get("byteOffset", 0)
    out = []
    for i in range(acc["count"]):
        vals = struct.unpack_from("<" + fmt * n, binary, base + i * stride)
        if acc.get("normalized"):
            scale = {"B": 255.0, "H": 65535.0, "b": 127.0, "h": 32767.0}[fmt]
            vals = tuple(v / scale for v in vals)
        out.append(vals)
    return out


def check_model(name, js, binary, lib, textures=TEXTURES, vehicle_folder=None):
    problems = []
    tris = {}
    nodes = js.get("nodes", [])
    kind = model_kind(name)
    parts = PARTS.get(kind, ())
    # A skin's joints hold the bind pose (rotation and translation); they may not carry meshes.
    joints = {j for s in js.get("skins", []) for j in s.get("joints", [])}
    parent = {}
    for i, node in enumerate(nodes):
        for c in node.get("children", []):
            parent[c] = i

    lod_ok = BODY_LODS if body_of(name) in BODY_BUDGET or body_of(name) in CROWD_MEN or name.startswith("held_laser_") else ("LOD0", "LOD1")  # v0.1.2 humans: the crowd draws men and their lasers at three levels
    if VEHICLE_FAR.match(name): lod_ok = BODY_LODS  # v0.3.7 (F33): hulls and wrecks have a third, farthest level (tools/blender/vehicle_kit.py lod2)

    def lod_of(i):
        """The LOD node a node belongs to (itself or an ancestor), or None."""
        seen = set()
        while i is not None and i not in seen:
            seen.add(i)
            if nodes[i].get("name") in lod_ok:
                return nodes[i].get("name")
            i = parent.get(i)
        return None

    for i, node in enumerate(nodes):
        nn = node.get("name", "")
        is_part = nn in parts or (kind in PART_NAMES and bool(PART_NAMES[kind].match(nn))) or (name == "ox_hull" and nn == "belt")  # the Ox's rail-gun belt (build_ox.py)
        is_joint = i in joints
        if is_joint and "mesh" in node:
            problems.append(f"joint '{nn}' carries a mesh")
        if "mesh" in node and nn not in lod_ok and not is_part and not name.endswith(".gore"):
            problems.append(f"mesh node '{nn}' is not named LOD0 or LOD1")
        if is_part and lod_of(i) != "LOD0":
            problems.append(f"part '{nn}' is not under LOD0")
        if "matrix" in node and [round(v, 6) for v in node["matrix"]] != [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1]:
            problems.append(f"node '{nn}' has a transform matrix (apply transforms)")
        scale = node.get("scale", [1, 1, 1])
        if any(abs(s - 1.0) > 1e-5 for s in scale):
            problems.append(f"node '{nn}' has non-unit scale {scale}")
        rot = node.get("rotation", [0, 0, 0, 1])
        if not is_joint and any(abs(a - b) > 1e-5 for a, b in zip(rot, [0, 0, 0, 1])):
            problems.append(f"node '{nn}' has a rotation {rot} (apply transforms)")
        if not (is_part or is_joint) and any(abs(t) > 1e-5 for t in node.get("translation", [0, 0, 0])):
            problems.append(f"node '{nn}' has a translation (only named parts and skin joints may)")
    if not any(n.get("name") == "LOD0" for n in nodes) and not name.endswith(".gore"):
        problems.append("no LOD0 node")
    lod_names = [n.get("name") for n in nodes if n.get("name") in ("LOD0", "LOD1")]
    for dup in sorted({x for x in lod_names if lod_names.count(x) > 1}):
        problems.append(f"{lod_names.count(dup)} mesh nodes are named {dup}")
    present = [n.get("name") for n in nodes]
    for part in parts:
        if present.count(part) != 1:
            problems.append(f"part '{part}' appears {present.count(part)} times (needs exactly one)")
    if kind in VEHICLES:
        problems += check_vehicle(name, present, vehicle_folder)
    if name.startswith("tree_") and "LOD1" not in lod_names:
        problems.append("a tree needs a LOD1")

    materials = js.get("materials", [])
    own_bad_uv = set()
    for n_i, node in enumerate(nodes):
        if "mesh" not in node:
            continue
        lod = lod_of(n_i) or node.get("name", "?")
        count = 0
        for p_i, prim in enumerate(js["meshes"][node["mesh"]]["primitives"]):
            where = f"{lod} primitive {p_i}"
            if prim.get("mode", 4) != 4:
                problems.append(f"{where} is not triangles")
                continue
            attrs = prim.get("attributes", {})
            for need in ("POSITION", "NORMAL", "TEXCOORD_0"):
                if need not in attrs:
                    problems.append(f"{where} has no {need}")
            if "POSITION" not in attrs:
                continue
            positions = accessor(js, binary, attrs["POSITION"])
            if "indices" not in prim:
                problems.append(f"{where} is not indexed")
                continue
            idx = [i[0] for i in accessor(js, binary, prim["indices"])]
            if len(idx) % 3:
                problems.append(f"{where} index count is not a multiple of 3")
            count += len(idx) // 3
            used = set(idx)
            if any(i >= len(positions) for i in used):
                problems.append(f"{where} has an index past the vertex count")
            loose = len(positions) - len(used & set(range(len(positions))))
            if loose:
                problems.append(f"{where} has {loose} loose vertices")
            if "NORMAL" in attrs:
                for k, n in enumerate(accessor(js, binary, attrs["NORMAL"])):
                    ln = math.sqrt(sum(c * c for c in n))
                    if not math.isfinite(ln) or abs(ln - 1.0) > 0.02:
                        problems.append(f"{where} vertex {k} normal length {ln:.3f}")
                        break
            uvs = None
            if "TEXCOORD_0" in attrs:
                uvs = accessor(js, binary, attrs["TEXCOORD_0"])
                if any(not all(math.isfinite(c) for c in uv) for uv in uvs):
                    problems.append(f"{where} has non-finite UVs")
                    uvs = None
            mat = prim.get("material")
            mname = materials[mat]["name"] if mat is not None and mat < len(materials) else None
            oset = own_set(mname)
            if oset is None and library_name(mname) not in lib:
                problems.append(f"{where} material {mname!r} is not in the library {lib} nor own.<set>")
            if oset is not None and uvs is not None and oset not in own_bad_uv:
                # v0.1.2 humans: u below -0.5 marks raw flesh (a man's stump caps and torn pieces: tools/blender/humans/build_gore.py), drawn without the texture
                if any(not (-1e-4 <= c <= 1 + 1e-4) for i in used if i < len(uvs) and uvs[i][0] >= -0.5 for c in uvs[i]):
                    own_bad_uv.add(oset)
                    problems.append(f"{where} material {mname}: UVs outside 0..1 (own sets need a unique unwrap)")
        tris[lod] = tris.get(lod, 0) + count
    for lod, count in tris.items():
        if count > budget(name, lod):
            problems.append(f"{lod} has {count} triangles, budget {budget(name, lod)}")
    try:
        own_area = _own_areas(js, binary)
    except (IndexError, KeyError, struct.error):
        own_area = {}  # broken indices or accessors are reported above
    for oset in sorted(({own_set(m.get("name")) for m in materials} - {None}) | {k[0] for k in own_area}):
        set_problems, (w, h) = check_own_set(name, oset, textures)
        problems += set_problems
        floor = own_min_density(name)
        if floor and model_kind(name) == "truck" and os.path.exists(os.path.join(vehicle_folder or MODELS, name + ".body.json")):
            floor = None   # Build 5: the truck family is drawn as crowd bodies at the crowd's one map size (1024), as the Ox: no floor
        for (s_, state), (uv_area, area) in sorted(own_area.items()):
            if s_ != oset:
                continue
            label = f"own.{oset}" + (f" ({state} parts)" if state else "")
            # A bug's left and right limbs, its spikes and its torn pieces share islands on purpose.
            if uv_area > 1.02 and body_of(name) not in BODY_BUDGET and not name.startswith(("held_dart", "round_dart")):  # v0.3.10: a dart's fins, leaves and peels share theirs too (bugs/dart.py)
                problems.append(f"{label}: UV area {uv_area:.2f} of the 0..1 square: islands overlap "
                                "(own sets need a unique unwrap)")
            if floor and w and area > 0:
                density = math.sqrt(uv_area * w * h / area)
                if density < floor:
                    problems.append(f"{label}: texel density {density:.0f} px/m, floor {floor} for {name}")
    return tris, problems


def own_density(name, js, binary, textures=TEXTURES):
    """{set: px per metre} on LOD0 for reports (intact parts; a state's own figure is keyed "set Burnt")."""
    out = {}
    for (oset, state), (uv_area, area) in _own_areas(js, binary).items():
        _, (w, h) = check_own_set(name, oset, textures)
        if w and area > 0:
            out[oset + (f" {state}" if state else "")] = math.sqrt(uv_area * w * h / area)
    return out


STATE = re.compile(r"_(Damaged|Burnt)$")


def _own_areas(js, binary):
    """{(set, state): [UV area, surface area m2]} over LOD0. A part named <Part>_Damaged or <Part>_Burnt counts in
    its state's group, so it may reuse the UV islands of the intact part it replaces. A mesh used by several nodes
    (instanced wheels) counts once per group: instances share their texels."""
    areas = {}
    materials = js.get("materials", [])
    nodes = js.get("nodes", [])
    lod0 = set()
    stack = [i for i, n in enumerate(nodes) if n.get("name") == "LOD0"]
    while stack:
        i = stack.pop()
        if i in lod0:
            continue
        lod0.add(i)
        stack += nodes[i].get("children", [])
    seen = set()
    for i in sorted(lod0):
        if "mesh" not in nodes[i]:
            continue
        m = STATE.search(nodes[i].get("name", ""))
        state = m.group(1) if m else ""
        if (nodes[i]["mesh"], state) in seen:
            continue
        seen.add((nodes[i]["mesh"], state))
        for prim in js["meshes"][nodes[i]["mesh"]]["primitives"]:
            mat = prim.get("material")
            oset = own_set(materials[mat]["name"]) if mat is not None and mat < len(materials) else None
            attrs = prim.get("attributes", {})
            if oset is None or "TEXCOORD_0" not in attrs or "indices" not in prim:
                continue
            pos = accessor(js, binary, attrs["POSITION"])
            uvs = accessor(js, binary, attrs["TEXCOORD_0"])
            idx = [k[0] for k in accessor(js, binary, prim["indices"])]
            acc = areas.setdefault((oset, state), [0.0, 0.0])
            for t in range(0, len(idx) - 2, 3):
                a, b, c = idx[t], idx[t + 1], idx[t + 2]
                if uvs[a][0] < -0.5 or uvs[b][0] < -0.5 or uvs[c][0] < -0.5:
                    continue  # raw flesh (build_gore.py): no texels
                acc[0] += abs((uvs[b][0] - uvs[a][0]) * (uvs[c][1] - uvs[a][1])
                              - (uvs[c][0] - uvs[a][0]) * (uvs[b][1] - uvs[a][1])) / 2
                e1 = [pos[b][k] - pos[a][k] for k in range(3)]
                e2 = [pos[c][k] - pos[a][k] for k in range(3)]
                cr = (e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0])
                acc[1] += math.sqrt(sum(x * x for x in cr)) / 2
    return areas


def check_vehicle(name, nodes, folder=None):
    """The vehicle sidecar: present, collision boxes on nodes that exist with positive half sizes and unit
    rotations, wheel radii for wheels that exist, at least three ground contacts."""
    path = os.path.join(folder or MODELS, name + ".vehicle.json")
    family = os.path.join(folder or MODELS, model_kind(name) + ".vehicle.json")
    if not os.path.exists(path) and os.path.exists(family):
        try:   # Build 5: truck_damaged and truck_wreck share truck.vehicle.json when it lists them under "variants"
            if name in (json.load(open(family, encoding="utf-8")).get("variants") or {}).values():
                path = family
        except Exception:
            pass
    try:
        data = json.load(open(path, encoding="utf-8"))
    except Exception as e:
        return [f"vehicle sidecar {os.path.basename(path)} unreadable: {e}"]
    problems = []
    boxes = data.get("collision", [])
    if not boxes:
        problems.append("the vehicle has no collision boxes")
    for b in boxes:
        if b.get("node") not in nodes:
            problems.append(f"collision box on missing node {b.get('node')!r}")
        if any(not (h > 0) for h in b.get("half", [0])):
            problems.append(f"collision box on {b.get('node')} has a half size that is not positive")
        q = b.get("rotation", [0, 0, 0, 1])
        if abs(math.sqrt(sum(c * c for c in q)) - 1) > 1e-3:
            problems.append(f"collision box on {b.get('node')} has a rotation that is not a unit quaternion")
    for w, r in data.get("wheels", {}).items():
        if w not in nodes or not (r > 0):
            problems.append(f"wheel {w}: missing node or radius {r}")
    if len(data.get("contacts", [])) < 3:
        problems.append("fewer than three ground contacts")
    return problems


def check_variants(folder=None):
    """Build 5: every vehicle sidecar that lists "variants" (repaired, damaged, wreck) or "pieces" names files that are
    there: each a .glb with its crowd .body.json; a damaged or wreck variant names its health band's data key; a "chain"
    names only listed pieces. Returns [(sidecar, problem)]."""
    folder = folder or MODELS
    out = []
    for f in sorted(os.listdir(folder)):
        if not f.endswith(".vehicle.json"):
            continue
        try:
            data = json.load(open(os.path.join(folder, f), encoding="utf-8"))
        except Exception as e:
            out.append((f, f"unreadable: {e}"))
            continue
        if not isinstance(data, dict) or not data.get("variants"):
            continue   # older sidecars (the Build 4 truck's "pieces" is a list of debris parts) have no variants: not checked here
        chain = data.get("chain") or []
        if not all(isinstance(data.get(k) or {}, dict) for k in ("variants", "pieces", "bands")) \
                or not isinstance(chain, list) or not all(isinstance(c, dict) for c in chain):
            out.append((f, "variants, pieces and bands must be objects and chain a list of objects"))
            continue
        variants = {k: v for k, v in (data.get("variants") or {}).items() if not k.startswith("_")}
        pieces = {k: v for k, v in (data.get("pieces") or {}).items() if not k.startswith("_")}
        if "repaired" not in variants or "wreck" not in variants:
            out.append((f, f"variants need at least repaired and wreck, got {sorted(variants)}"))
        for state, model in variants.items():
            for ext in (".glb", ".body.json"):
                if not os.path.exists(os.path.join(folder, model + ext)):
                    out.append((f, f"variant {state}: {model}{ext} is missing"))
            if state != "repaired" and not (data.get("bands") or {}).get(state):
                out.append((f, f"variant {state} has no health band (bands.{state})"))
        for key, model in pieces.items():
            if not os.path.exists(os.path.join(folder, model + ".glb")):
                out.append((f, f"piece {key}: {model}.glb is missing"))
        names = set(pieces.values()) | set(variants.values())
        for link in chain:
            for k in ("piece", "parent"):
                if link.get(k) not in names:
                    out.append((f, f"chain {k} {link.get(k)!r} is not one of its pieces"))
    return out


def check_library(lib, py_names):
    problems = []
    if not lib or lib != py_names:
        problems.append(f"MeshPass.MaterialLibrary {lib} differs from common.MATERIALS {py_names}")
    for m in lib:
        folder = os.path.join(TEXTURES, FOLDERS.get(m, m))
        for kind in ("Diffuse", "nor_gl", "arm"):
            if not any(os.path.exists(os.path.join(folder, kind + ext)) for ext in (".png", ".jpg")):
                problems.append(f"material {m}: {kind} map missing in {folder}")
    return problems


PLACES = os.path.join(os.path.dirname(MODELS), "places")


def check_ruins(folder=PLACES):
    """Build 5: every building's hand-made ruin, <name>_ruin.place, is a readable place file (DPL1, a JSON head with its name) whose intact <name>.place exists."""
    problems = []
    if not os.path.isdir(folder):
        return problems
    for f in sorted(os.listdir(folder)):
        if not f.endswith("_ruin.place"):
            continue
        data = open(os.path.join(folder, f), "rb").read()
        if data[:4] != b"DPL1" or len(data) < 8:
            problems.append(f"{f}: not a place file (DPL1)")
            continue
        size = struct.unpack_from("<I", data, 4)[0]
        try:
            head = json.loads(data[8:8 + size].decode("utf-8"))
        except Exception as e:
            problems.append(f"{f}: head unreadable: {e}")
            continue
        if head.get("name") != f[:-6]:
            problems.append(f"{f}: its head names {head.get('name')!r}")
        if not os.path.exists(os.path.join(folder, f[:-11] + ".place")):
            problems.append(f"{f}: no intact {f[:-11]}.place beside it")
    return problems


# Build 5, item 8: the war buildings' own models (tools/blender/humans/build_war.py), plan X 8.5. Triangles per level: near, middle, far.
PLACE_BUDGET = {"small": (4000, 1500, 300), "medium": (15000, 5000, 800), "large": (30000, 9000, 1500), "ship": (60000, 18000, 3000)}
PLACE_CLASS = {**{k: "small" for k in ("howitzer_pit", "mortar_pit", "offshore_pump", "small_pole", "medium_pole", "big_pole", "sonic_fence", "pipe")},
               **{k: "medium" for k in ("mine", "depot", "hospital", "hand_furnace", "boiler", "steam_engine", "bunker", "listening_post", "electric_mine", "electric_furnace")},
               **{k: "large" for k in ("ammo_works", "gun_works", "farm", "fitting_hall", "repair_depot")}, "ship": "ship",
               # v0.1.1 (track bugart, plan A1 4.2): the bug works; bug_hole_filled is a piece (the hole shovelled shut), not a kind
               "hive": "ship", "psy_tower": "medium", "hive_pit": "medium", "bug_burrow": "medium", "hive_garden": "large", "bug_hole": "small", "bug_hole_filled": "small"}
PLACE_PIECES = {"bug_hole_filled"}   # modelled pieces with no ruin of their own
# v0.1.2 (warart): the coal-fired furnace, the crate, the spotlight; and the pieces drawn on their own (the crate's bays and the carried crate, the
# spotlight's turning yoke, lamp and shutters, the wire's four states and its end picket, the tank trap standing and thrown aside), which have no ruin
PLACE_CLASS.update({"advanced_furnace": "medium", "crate": "medium", "spotlight": "medium",
                    **{k: "small" for k in ("spotlight_yoke", "spotlight_lamp", "spotlight_shutters",
                                            "barbed_wire_picket", "tank_traps_standing", "tank_traps_thrown")},
                    **{k: "medium" for k in ("crate_box", "crate_cartridges", "crate_shells", "crate_rockets", "barbed_wire_whole", "barbed_wire_sagging", "barbed_wire_cut", "barbed_wire_flat")}})
PLACE_PIECES |= {"crate_box", "crate_cartridges", "crate_shells", "crate_rockets", "spotlight_yoke", "spotlight_lamp", "spotlight_shutters",
                 "barbed_wire_whole", "barbed_wire_sagging", "barbed_wire_cut", "barbed_wire_flat", "barbed_wire_picket", "tank_traps_standing", "tank_traps_thrown"}
# v0.1.2 (warrenart): the Warrens (two of each size; <kind>_2 is the second, its ruin <kind>_2_ruin), the Hive's heart in its four states,
# the egg combs and young whole and broken, and our flag
PLACE_CLASS.update({**{f"warren_{s}{v}": "large" for s in ("low", "mid", "tall") for v in ("", "_2")},
                    **{k: "small" for k in ("warren_eggs", "warren_eggs_broken", "warren_young", "warren_young_broken", "our_flag")},
                    **{k: "medium" for k in ("hive_heart", "hive_heart_hurt", "hive_heart_torn", "hive_heart_dead")}})
PLACE_PIECES |= {"warren_eggs", "warren_eggs_broken", "warren_young", "warren_young_broken", "our_flag", "hive_heart", "hive_heart_hurt", "hive_heart_torn", "hive_heart_dead"}
# v0.3.2 (v032-field): the land mine's three states, the fall-back flag and the flare rising and hanging, pieces drawn on their own (FieldDraw.cs)
PLACE_CLASS.update({k: "small" for k in ("land_mine_armed", "land_mine_found", "land_mine_hole", "fallback_flag", "flare_rising", "flare_hanging")})
PLACE_PIECES |= {"land_mine_armed", "land_mine_found", "land_mine_hole", "fallback_flag", "flare_rising", "flare_hanging"}
# v0.3.2 (v032-orbit, tools/blender/war/build_drops.py): the drops from orbit as they stand, and the ammunition drop's bay pieces (no ruin of their own)
PLACE_CLASS.update({"drop_crate": "medium", "kit_crate": "medium", **{k: "medium" for k in ("drop_crate_box", "drop_crate_cartridges", "drop_crate_shells", "drop_crate_rockets")}})
PLACE_PIECES |= {"drop_crate_box", "drop_crate_cartridges", "drop_crate_shells", "drop_crate_rockets"}
# v0.3.3 (v033-ages): the ship's sections (tools/blender/humans/build_war.py) and the Hive's grown works (tools/blender/bugworks/build_works.py), with their ruins
PLACE_CLASS.update({k: "large" for k in ("section_quarters", "section_foundry", "section_mast", "turning_place", "hearth", "moulting_hall")})
# v0.3.4 (v034-garrison, tools/blender/humans/build_war.py): the gun tower, the plated bunker, the Muster hall, with their ruins (their roofs and the tower's ring are pieces, as bunker_roof)
PLACE_CLASS.update({"gun_tower": "medium", "plated_bunker": "medium", "muster_hall": "large"})
# v0.3.4 (v034-walls, tools/blender/war/build_walls.py, tools/blender/bugworks/build_ridge.py): the gate and its ruin; the wall's cribs, posts and the gate's leaves, and the Ridge's
# pieces, all drawn on their own (pieces: no ruin of their own)
PLACE_CLASS.update({"gate": "medium", **{k: "medium" for k in ("wall_crib", "wall_crib_dented", "wall_crib_breached", "gate_leaf", "gate_leaf_bent", "ridge_piece", "ridge_piece_hurt", "ridge_charred")},
                    "wall_post": "small"})
PLACE_PIECES |= {"wall_crib", "wall_crib_dented", "wall_crib_breached", "wall_post", "gate_leaf", "gate_leaf_bent", "ridge_piece", "ridge_piece_hurt", "ridge_charred"}
# v0.3.4 (v034-sky): the Sky gun's pit and the Gun nest (tools/blender/humans/build_war.py), and their turning pieces drawn on their own (Places/MountDraw.cs), which have no ruin
PLACE_CLASS.update({"sky_gun": "medium", "gun_nest": "small", **{k: "small" for k in ("sky_gun_mount", "sky_gun_barrels", "gun_nest_mount", "gun_nest_barrels")}})
PLACE_PIECES |= {"sky_gun_mount", "sky_gun_barrels", "gun_nest_mount", "gun_nest_barrels"}
# v0.3.5 (v035-siege, C14; tools/blender/war/build_walls.py): the plated crib in its three states, drawn on its own (pieces: the Plated wall's ruin is its breached cribs)
PLACE_CLASS.update({k: "medium" for k in ("wall_crib_plated", "wall_crib_plated_dented", "wall_crib_plated_breached")})
PLACE_PIECES |= {"wall_crib_plated", "wall_crib_plated_dented", "wall_crib_plated_breached"}
# v0.3.5 (v035-raid, tools/blender/war/build_crate.py cradle): the cradle (a young taken alive) and its ruin
PLACE_CLASS.update({"cradle": "medium"})
# v0.3.9 (v039-medics, tools/blender/war/build_crate.py stretcher): carried between two medics, drawn on its own (a piece: no ruin)
PLACE_CLASS.update({"stretcher": "small"}); PLACE_PIECES |= {"stretcher"}
# v0.3.10 (art-field, tools/blender/war/build_strip.py, build_hangar.py): the airstrip's pieces of 30 m (a strip has 20 and more, so each is cheap), its cells where it was hit,
# the lane, the apron; the hangar with its stages, hurt, burnt and ruin, and what moves in it
PLACE_BUDGET["strip"] = (1600, 400, 48); PLACE_BUDGET["cell"] = (1800, 450, 80)
PLACE_CLASS.update({**{k: "strip" for k in ("strip_a", "strip_b", "strip_c", "strip_d", "strip_earth", "strip_stone", "strip_lane", "strip_apron", "strip_apron_2", "strip_link", "strip_link_2")},
                    **{k: "small" for k in ("strip_end", "strip_sill", "strip_laying", "strip_lamp", "strip_crossing")}, **{k: "medium" for k in ("strip_broken", "strip_lifted", "strip_mended")},
                    **{k: "cell" for k in ("strip_cell", "strip_cell_hole", "strip_cell_torn", "strip_cell_torn_end", "strip_cell_gone", "strip_cell_mended", "strip_cell_mended_2", "strip_cell_lifted", "strip_cell_bars", "strip_cell_bars_2", "strip_cell_line", "strip_cell_line_a", "strip_cell_line_b", "strip_cell_lane", "strip_lane_side", "strip_side", "strip_side_hole")},
                    **{k: "large" for k in ("hangar", "hangar_stage_1", "hangar_stage_2", "hangar_hurt", "hangar_burnt")},
                    **{k: "small" for k in ("hangar_winch", "hangar_lamp", "hangar_trolley_bombs", "hangar_trolley_bigbomb", "hangar_trolley_coal", "hangar_trolley_belts", "hangar_trolley_rockets")}})
PLACE_PIECES |= {k for k in PLACE_CLASS if k.startswith(("strip_", "hangar_"))}
WAR_JSON = os.path.join(PROJECT, "data", "battle", "war.json")


def place_budget(name):
    """(near, middle, far) triangles for a building's .place, half that for its _ruin; None if it is not a modelled building."""
    base = name[:-5] if name.endswith("_ruin") else name
    if base not in PLACE_CLASS:
        return None
    b = PLACE_BUDGET[PLACE_CLASS[base]]
    return tuple(x // 2 for x in b) if name.endswith("_ruin") else b


def read_place(path):
    """The head and the near level's vertex positions of a .place file (src/Dirtside/Places/PlaceModel.cs); raises if damaged."""
    data = open(path, "rb").read()
    if data[:4] != b"DPL1":
        raise ValueError("not a place file (DPL1)")
    size = struct.unpack_from("<I", data, 4)[0]
    head = json.loads(data[8:8 + size].decode("utf-8"))
    at, near = 8 + size, None
    for i, lv in enumerate(head.get("levels", [])):
        nv, ni = lv["vertices"], lv["indices"]
        if i == 0:
            near = [struct.unpack_from("<3f", data, at + 32 * v) for v in range(nv)]
        at += nv * 32 + ni * 4
    if at != len(data):
        raise ValueError(f"levels hold {at} bytes, the file {len(data)}")
    return head, near or []


def check_places(folder=None, only=None):
    """Every war building's <kind>.place and <kind>_ruin.place: readable, three levels (near, middle, far: one per distance),
    each level whole triangles and no more than the nearer one, triangles within the 8.5 budget, the building's foot inside its
    war.json footprint (+5%), nothing reaching more than 1.5 m beyond it (thin arms and horns may), and a ruin beside each."""
    problems = []; folder = folder or PLACES
    if not os.path.isdir(folder):
        return problems
    sizes = {b["name"]: (b["halfWide"], b["halfDeep"], b["height"]) for b in json.load(open(WAR_JSON, encoding="utf-8"))["buildings"]}
    sizes.update({k + "_2": v for k, v in list(sizes.items()) if k.startswith("warren_")})   # warrenart: the second Warren of each size
    names = sorted(f[:-6] for f in os.listdir(folder) if f.endswith(".place") and place_budget(f[:-6]))
    if only is not None:
        names = [n for n in names if n in only] + [f"{n}: missing" for n in only if n not in names and place_budget(n)]
    for name in names:
        if name.endswith(": missing"):
            problems.append(f"{name[:-9]}.place: missing")
            continue
        base = name[:-5] if name.endswith("_ruin") else name
        try:
            head, pts = read_place(os.path.join(folder, name + ".place"))
        except Exception as e:
            problems.append(f"{name}.place: unreadable: {e}")
            continue
        if head.get("name") != name:
            problems.append(f"{name}.place: its head names {head.get('name')!r}")
        levels = head.get("levels", [])
        if len(levels) != 3:
            problems.append(f"{name}.place: {len(levels)} levels, needs 3 (near, middle, far)")
            continue
        tris = [lv["indices"] // 3 for lv in levels]
        for i, (lv, t, cap) in enumerate(zip(levels, tris, place_budget(name))):
            if lv["vertices"] <= 0 or lv["indices"] <= 0 or lv["indices"] % 3:
                problems.append(f"{name}.place: level {i} is empty or not whole triangles")
            if t > cap:
                problems.append(f"{name}.place: level {i} has {t} triangles, budget {cap}")
        if not tris[0] >= tris[1] >= tris[2]:
            problems.append(f"{name}.place: levels not coarser with distance {tris}")
        hw, hd, h = sizes.get(base, (0, 0, 0))
        if hw > 0 and pts:
            out = max(max(abs(x) - hw, abs(z) - hd) for x, y, z in pts)
            if out > 1.5:
                problems.append(f"{name}.place: reaches {out:.2f} m beyond its footprint (most 1.5)")
            if name == base:
                foot = [(x, z) for x, y, z in pts if y < min(2.0, .5 * h)]
                worst = max((max(abs(x) - hw * 1.05, abs(z) - hd * 1.05) for x, z in foot), default=0)
                if worst > .05:
                    problems.append(f"{name}.place: its foot leaves the {2 * hw:g} x {2 * hd:g} m footprint by {worst:.2f} m")
        if name == base and name not in PLACE_PIECES and not os.path.exists(os.path.join(folder, name + "_ruin.place")):
            problems.append(f"{name}.place: no {name}_ruin.place beside it")
    return problems


def selftest_places():
    """A good building and ruin pass; a ruin missing a level, one over budget, a foot outside its footprint and a missing ruin
    are each caught. If the real files are present, one of them is broken the same way."""
    def tri_place(path, name, levels, spread=1.0):
        head = {"name": name, "min": [0, 0, 0], "max": [1, 1, 1], "levels": [{"vertices": 3, "indices": 3 * n, "still": 3 * n} for n in levels], "parts": [], "smokes": [], "lights": []}
        js = json.dumps(head).encode(); js += b" " * (-len(js) % 4); blob = b""
        for n in levels:
            blob += b"".join(struct.pack("<3f", *p) + b"\0" * 20 for p in ((0, 0, 0), (spread, 0, 0), (0, 1, spread))) + struct.pack(f"<{3 * n}I", *([0, 1, 2] * n))
        open(path, "wb").write(b"DPL1" + struct.pack("<I", len(js)) + js + blob)

    out = []
    with tempfile.TemporaryDirectory() as tmp:
        tri_place(os.path.join(tmp, "mine.place"), "mine", [100, 50, 10]); tri_place(os.path.join(tmp, "mine_ruin.place"), "mine_ruin", [60, 30, 5])
        ok = not check_places(tmp); print(f"{'passed' if ok else 'FAILED'}: good building and ruin -> {check_places(tmp)[:1]}"); out.append(ok)
        for label, fix, expect in (("ruin missing a level", lambda: tri_place(os.path.join(tmp, "mine_ruin.place"), "mine_ruin", [60, 30]), "levels, needs 3"),
                                   ("over budget", lambda: tri_place(os.path.join(tmp, "mine.place"), "mine", [16000, 50, 10]), "budget"),
                                   ("foot outside", lambda: tri_place(os.path.join(tmp, "mine.place"), "mine", [100, 50, 10], 5.6), "footprint"),
                                   ("ruin missing", lambda: os.remove(os.path.join(tmp, "mine_ruin.place")), "no mine_ruin")):
            tri_place(os.path.join(tmp, "mine.place"), "mine", [100, 50, 10]); tri_place(os.path.join(tmp, "mine_ruin.place"), "mine_ruin", [60, 30, 5]); fix()
            probs = check_places(tmp); hit = any(expect in p for p in probs); print(f"{'caught' if hit else 'MISSED'}: {label} -> {probs[:1]}"); out.append(hit)
    real = [f for f in (os.listdir(PLACES) if os.path.isdir(PLACES) else []) if f.endswith("_ruin.place") and place_budget(f[:-6])]
    if real:
        with tempfile.TemporaryDirectory() as tmp:
            f = real[0]; data = open(os.path.join(PLACES, f), "rb").read(); size = struct.unpack_from("<I", data, 4)[0]; head = json.loads(data[8:8 + size])
            last = head["levels"][-1]; cut = last["vertices"] * 32 + last["indices"] * 4; head["levels"] = head["levels"][:-1]
            js = json.dumps(head).encode(); js += b" " * (-len(js) % 4); open(os.path.join(tmp, f), "wb").write(b"DPL1" + struct.pack("<I", len(js)) + js + data[8 + size:len(data) - cut])
            import shutil; shutil.copy(os.path.join(PLACES, f[:-11] + ".place"), tmp)
            probs = check_places(tmp); hit = any("levels, needs 3" in p for p in probs); print(f"{'caught' if hit else 'MISSED'}: real {f} with its far level cut off -> {probs[:1]}"); out.append(hit)
    return out


# v0.1.1 (track bugart, plan A1 4.2): the bug works. Grown, packed and resin-set: their own layers, their growth order in each
# vertex's Spare byte (growth << 3 | optional group), one mark that is not wild ground, only thin tips past the height.
BUG_KINDS = ("hive", "hive_pit", "hive_garden", "bug_burrow", "psy_tower", "bug_hole")
BUG_MORE = ("warren_", "turning_place", "hearth", "moulting_hall", "cistern", "listening_floor")   # v0.1.2 (warrenart): the Warrens, their ruins, the eggs and young are bug works too (not required kinds); v0.3.3 (v033-ages): the grown works
BUG_LAYERS = {"turf", "paste", "shell", "copperrib", "resin", "sap", "blackglass"}
SHARED_LAYERS = {"earth", "lumps"}   # dug earth and broken ore belong to both sides
OURS_HOLDING_BUGS = ("cradle",)   # v0.3.5 (join; v035-raid): ours that hold a bug: the cradle carries a young taken alive (its grubs paste, its stain sap)
WILD_LAYERS = {"turf", "earth"}      # what reads as more land from far off
WILD_MOST = .70                      # near level: at most this share of the area in wild-ground layers
NEAR_MOST = 25000                    # PlaceTests.EveryPlaceLoadsWithThreeShrinkingLevels: every near level under this, whatever its class budget
TIPS_MOST = .06                      # near level: at most this share of the area above the war.json height (thin tips only)
HIVE_JSON = os.path.join(PROJECT, "data", "battle", "hive.json")
LAYERS_JSON = os.path.join(PROJECT, "assets", "textures", "places", "layers.json")


def read_near(path):
    """Head, near level positions [(x, y, z)], (layer, spare) per vertex and triangles of a .place file."""
    data = open(path, "rb").read()
    if data[:4] != b"DPL1":
        raise ValueError("not a place file (DPL1)")
    size = struct.unpack_from("<I", data, 4)[0]; head = json.loads(data[8:8 + size].decode("utf-8")); at = 8 + size; lv = head["levels"][0]
    nv, ni = lv["vertices"], lv["indices"]
    pts = [struct.unpack_from("<3f", data, at + 32 * v) for v in range(nv)]; what = [(data[at + 32 * v + 28], data[at + 32 * v + 31]) for v in range(nv)]
    idx = struct.unpack_from(f"<{ni}I", data, at + 32 * nv); return head, pts, what, [idx[i:i + 3] for i in range(0, ni, 3)]


def all_layers(path):
    """Every layer number used on any level."""
    data = open(path, "rb").read(); size = struct.unpack_from("<I", data, 4)[0]; head = json.loads(data[8:8 + size].decode("utf-8")); at = 8 + size; used = set()
    for lv in head["levels"]:
        used |= {data[at + 32 * v + 28] for v in range(lv["vertices"])}; at += lv["vertices"] * 32 + lv["indices"] * 4
    return used


def bug_reach(kind, hive):
    """Footprint half-size of the size-0 bug kinds from hive.json: the burrow's heap (burrowHeap mounds), the hole's lot (HoleDraw: 2.2 r)."""
    if kind == "bug_burrow":
        return max(math.hypot(m["aside"], m["ahead"]) + m["r"] for m in hive["burrowHeap"]["mounds"])
    if kind == "bug_hole":
        return hive["tunnel"]["hole"] * 2.2
    return 0.0


def check_bug_places(folder=None, layers_json=None):
    """Every layer any .place uses is in layers.json; on the bug works (and their ruins and pieces): their own and shared layers only, no bug
    layer on ours, growth orders spread, the near level at most WILD_MOST wild ground, only thin tips past the height, size-0 kinds inside
    their hive.json reach, and every bug kind has its model and its ruin."""
    problems = []; folder = folder or PLACES
    if not os.path.isdir(folder):
        return problems
    names = [l["name"] for l in json.load(open(layers_json or LAYERS_JSON))["layers"]]
    sizes = {b["name"]: (b["halfWide"], b["halfDeep"], b["height"]) for b in json.load(open(WAR_JSON, encoding="utf-8"))["buildings"]}
    sizes.update({k + "_2": v for k, v in list(sizes.items()) if k.startswith("warren_")})   # warrenart: the second Warren of each size
    hive = json.load(open(HIVE_JSON, encoding="utf-8"))["hive"]
    for f in sorted(x for x in os.listdir(folder) if x.endswith(".place")):
        name = f[:-6]; base = name[:-5] if name.endswith("_ruin") else name; bugs = base.startswith(BUG_KINDS + BUG_MORE)
        try:
            used = all_layers(os.path.join(folder, f))
        except Exception as e:
            problems.append(f"{f}: unreadable: {e}")
            continue
        over = sorted(l for l in used if l >= len(names))
        if over:
            problems.append(f"{f}: uses layer {over} past the {len(names)} in layers.json")
            continue
        named = {names[l] for l in used}
        if bugs and named - BUG_LAYERS - SHARED_LAYERS:
            problems.append(f"{f}: a bug work with our layers {sorted(named - BUG_LAYERS - SHARED_LAYERS)}")
        if not bugs and named & BUG_LAYERS and base not in OURS_HOLDING_BUGS:
            problems.append(f"{f}: ours with bug layers {sorted(named & BUG_LAYERS)}")
        if not bugs:
            continue
        head, pts, what, tris = read_near(os.path.join(folder, f))
        if name.endswith("_ruin") and (head.get("smokes") or head.get("vents")):
            problems.append(f"{f}: a fallen work with smoking or glowing vents")
        if len(tris) >= NEAR_MOST:
            problems.append(f"{f}: near level {len(tris)} triangles; PlaceTests allows under {NEAR_MOST}")
        grow = {sp >> 3 for _, sp in what}
        if len(grow) < 4 and name not in PLACE_PIECES:
            problems.append(f"{f}: growth orders not spread ({sorted(grow)}): a bug work grows frame first, life last")
        area = {}; total = 0.0; high = 0.0; h = sizes.get(base.replace("_filled", ""), (0, 0, 0))[2]; land = float(head.get("ground", 0))   # heights from the land round it (a hole's middle is its crater's floor)
        for a, b, c in tris:
            pa, pb, pc = pts[a], pts[b], pts[c]; u = [pb[i] - pa[i] for i in range(3)]; v = [pc[i] - pa[i] for i in range(3)]
            s = .5 * math.sqrt((u[1] * v[2] - u[2] * v[1]) ** 2 + (u[2] * v[0] - u[0] * v[2]) ** 2 + (u[0] * v[1] - u[1] * v[0]) ** 2)
            area[names[what[a][0]]] = area.get(names[what[a][0]], 0) + s; total += s
            if h and (pa[1] + pb[1] + pc[1]) / 3 - land > h: high += s
        if total and name not in PLACE_PIECES and sum(area.get(l, 0) for l in WILD_LAYERS) / total > WILD_MOST:
            problems.append(f"{f}: {sum(area.get(l, 0) for l in WILD_LAYERS) / total:.0%} wild ground: it reads as more land (most {WILD_MOST:.0%})")
        if total and high / total > TIPS_MOST:
            problems.append(f"{f}: {high / total:.0%} of it stands above its {h:g} m height (only thin tips may, most {TIPS_MOST:.0%})")
        reach = bug_reach(base.replace("_filled", ""), hive)
        if reach and pts:
            out = max(max(abs(x), abs(z)) - reach for x, y, z in pts)
            if out > 1.5:
                problems.append(f"{f}: reaches {out:.2f} m beyond its {reach:.1f} m reach from hive.json (most 1.5)")
    for k in BUG_KINDS:
        for n in (k, k + "_ruin"):
            if not os.path.exists(os.path.join(folder, n + ".place")):
                problems.append(f"{n}.place: missing")
    return problems


def selftest_bug_places():
    """Each bug check is broken once on purpose: a layer past the table, a human layer on a bug work, a bug layer on ours, growth not
    spread, all wild ground, a mass above the height, a burrow past its reach, a missing ruin. The real files, if present, pass."""
    def tri_place(path, name, layer, spare, pts=((0, 0, 0), (1, 0, 0), (0, 0, 1)), vents=()):
        tris = [[(p[0] + i, p[1], p[2]) for p in pts] for i in range(6)]; head = {"name": name, "min": [0, 0, 0], "max": [1, 1, 1], "levels": [{"vertices": 18, "indices": 18, "still": 18}] * 3, "parts": [], "smokes": list(vents), "lights": [], "vents": list(vents)}
        js = json.dumps(head).encode(); js += b" " * (-len(js) % 4); blob = b""
        for _ in range(3):
            for i, t in enumerate(tris):
                for p in t: blob += struct.pack("<3f", *p) + b"\0" * 16 + bytes([layer, 0, 0, spare[i % len(spare)]])
            blob += struct.pack("<18I", *range(18))
        open(path, "wb").write(b"DPL1" + struct.pack("<I", len(js)) + js + blob)
    L = {l["name"]: i for i, l in enumerate(json.load(open(LAYERS_JSON))["layers"])}; spread = [0, 40, 80, 120, 200, 248]; out = []
    def good(tmp):
        for k in BUG_KINDS:
            for n in (k, k + "_ruin"): tri_place(os.path.join(tmp, n + ".place"), n, L["paste"], spread)
        tri_place(os.path.join(tmp, "mine.place"), "mine", L["concrete"], [0])
    with tempfile.TemporaryDirectory() as tmp:
        good(tmp); ok = not check_bug_places(tmp); print(f"{'passed' if ok else 'FAILED'}: good bug works -> {check_bug_places(tmp)[:1]}"); out.append(ok)
        for label, fix, expect in (("layer past the table", lambda: tri_place(os.path.join(tmp, "hive.place"), "hive", len(L), spread), "past the"),
                                   ("our layer on a bug work", lambda: tri_place(os.path.join(tmp, "psy_tower.place"), "psy_tower", L["orange"], spread), "with our layers"),
                                   ("bug layer on ours", lambda: tri_place(os.path.join(tmp, "mine.place"), "mine", L["resin"], [0]), "ours with bug layers"),
                                   ("growth not spread", lambda: tri_place(os.path.join(tmp, "hive_pit.place"), "hive_pit", L["paste"], [0]), "not spread"),
                                   ("all wild ground", lambda: tri_place(os.path.join(tmp, "hive_garden.place"), "hive_garden", L["turf"], spread), "wild ground"),
                                   ("a mass above the height", lambda: tri_place(os.path.join(tmp, "psy_tower.place"), "psy_tower", L["paste"], spread, ((0, 20, 0), (1, 20, 0), (0, 20, 1))), "stands above"),
                                   ("a burrow past its reach", lambda: tri_place(os.path.join(tmp, "bug_burrow.place"), "bug_burrow", L["paste"], spread, ((0, 0, 0), (1, 0, 0), (0, 0, 14))), "reach from hive.json"),
                                   ("a missing ruin", lambda: os.remove(os.path.join(tmp, "bug_hole_ruin.place")), "bug_hole_ruin.place: missing"),
                                   ("a ruin with vents", lambda: tri_place(os.path.join(tmp, "hive_ruin.place"), "hive_ruin", L["paste"], spread, vents=[[0, 1, 0, .4]]), "smoking or glowing vents")):
            good(tmp); fix(); probs = check_bug_places(tmp); hit = any(expect in p for p in probs); print(f"{'caught' if hit else 'MISSED'}: {label} -> {probs[:1]}"); out.append(hit)
    global NEAR_MOST
    with tempfile.TemporaryDirectory() as tmp:   # the near-level cap, lowered under the fixture's six triangles
        good(tmp); keep, NEAR_MOST = NEAR_MOST, 5; probs = check_bug_places(tmp); NEAR_MOST = keep; hit = any("PlaceTests allows" in p for p in probs); print(f"{'caught' if hit else 'MISSED'}: a near level past PlaceTests' cap -> {probs[:1]}"); out.append(hit)
    if all(os.path.exists(os.path.join(PLACES, k + ".place")) for k in BUG_KINDS):
        probs = check_bug_places(); ok = not probs; print(f"{'passed' if ok else 'FAILED'}: the real bug works -> {probs[:3]}"); out.append(ok)
    return out


def run(folder=MODELS, quiet=False, textures=TEXTURES, only=None):
    """only: model name prefixes (--only truck,sower,plough): check just those files and their sidecars; the
    all-models VRAM total is then printed as a note with the family's share (it is a whole-game figure)."""
    lib, py_names = library()
    failures = check_library(lib, py_names)
    for p in failures:
        print("FAIL library:", p)
    files = sorted(f for f in os.listdir(folder) if f.endswith(".glb") and (not only or f.startswith(tuple(only))))
    if not files:
        print("FAIL: no .glb files in", folder)
        return 1
    bad = len(failures)
    used_sets = set()
    for f in files:
        name = f[:-4]
        density = {}
        try:
            js, binary = read_glb(open(os.path.join(folder, f), "rb").read())
            tris, problems = check_model(name, js, binary, lib, textures)
            if name in BODY_BUDGET:
                problems += check_body(name, js, binary, folder)
            used_sets |= {(body_of(name), own_set(m.get("name"))) for m in js.get("materials", []) if own_set(m.get("name"))}
            density = own_density(name, js, binary, textures)
        except Exception as e:  # damaged file
            tris, problems = {}, [f"unreadable: {e}"]
        status = "ok  " if not problems else "FAIL"
        if not quiet or problems:
            line = f"{status} {f:24s} " + ", ".join(f"{k} {v} tris" for k, v in sorted(tris.items()))
            if density:
                line += "; own " + ", ".join(f"{s} {d:.0f} px/m" for s, d in sorted(density.items()))
            print(line)
        for p in problems:
            print("       -", p)
        bad += bool(problems)
    for sidecar, p in check_variants(folder):
        if not only or sidecar.startswith(tuple(only)):
            print(f"FAIL variants {sidecar}: {p}")
            bad += 1
    vram, sets, vram_problems = own_vram(textures)
    for model, set_name in sets:
        if (model, set_name) not in used_sets and not only:
            print(f"note: texture set models/{model}/{set_name} is not used by any model (still counted in VRAM)")
    print(f"own texture sets: {len(sets)}, estimated VRAM {vram / 1024 ** 3:.3f} GB "
          f"(limit {OWN_VRAM_LIMIT / 1024 ** 3:.1f} GB)")
    if only:
        share = 0
        for model, set_name in sets:
            if model.startswith(tuple(only)):
                for kind in OWN_MAPS:
                    path = os.path.join(textures, "models", model, set_name, kind + ".png")
                    if os.path.exists(path):
                        share += vram_bytes(*png_info(path))
        print(f"of which {'/'.join(only)}: {share / 1024 ** 2:.0f} MB")
        for p in vram_problems:
            print("note (whole game, not this family):", p)
        vram_problems = []
    for p in vram_problems:
        print("FAIL textures:", p)
    bad += len(vram_problems)
    for p in ([] if only else check_ruins(PLACES)):
        print("FAIL ruins:", p)
        bad += 1
    for p in ([] if only else check_places()):
        print("FAIL places:", p)
        bad += 1
    for p in ([] if only else check_bug_places()):
        print("FAIL bug places:", p)
        bad += 1
    print(f"{len(files)} assets checked, {bad} failing")
    return 1 if bad else 0


def write_glb(path, js, binary):
    jb = json.dumps(js).encode("utf-8")
    jb += b" " * (-len(jb) % 4)
    binary += b"\0" * (-len(binary) % 4)
    total = 12 + 8 + len(jb) + 8 + len(binary)
    with open(path, "wb") as fh:
        fh.write(struct.pack("<III", 0x46546C67, 2, total))
        fh.write(struct.pack("<II", len(jb), 0x4E4F534A) + jb)
        fh.write(struct.pack("<II", len(binary), 0x004E4942) + binary)


def selftest():
    """Breaks a good asset in each way the checker guards against and expects each to fail."""
    src = os.path.join(MODELS, "debris_crate.glb")
    js, binary = read_glb(open(src, "rb").read())
    lib, _ = library()
    tris, problems = check_model("debris_crate", js, binary, lib)
    assert not problems, f"the clean asset should pass: {problems}"

    def broken(label, mutate, name="debris_crate", expect=""):
        j = copy.deepcopy(js)
        b = bytearray(binary)
        b = mutate(j, b) or b
        with tempfile.TemporaryDirectory() as tmp:
            path = os.path.join(tmp, name + ".glb")
            write_glb(path, j, bytes(b))
            jj, bb = read_glb(open(path, "rb").read())
            _, probs = check_model(name, jj, bb, lib)
        ok = any(expect in p for p in probs)
        print(f"{'caught' if ok else 'MISSED'}: {label} -> {probs[:1]}")
        return ok

    def scale(j, b):
        j["nodes"][0]["scale"] = [2, 2, 2]

    def no_normals(j, b):
        for p in j["meshes"][0]["primitives"]:
            p["attributes"].pop("NORMAL")

    def no_uvs(j, b):
        for p in j["meshes"][0]["primitives"]:
            p["attributes"].pop("TEXCOORD_0")

    def loose(j, b):
        # Drop the last triangle: its vertices become unused.
        prim = j["meshes"][0]["primitives"][0]
        j["accessors"][prim["indices"]]["count"] -= 3

    def bad_material(j, b):
        j["materials"][0]["name"] = "chrome"

    def bad_name(j, b):
        j["nodes"][0]["name"] = "Cube"

    def dup_lod(j, b):
        # A second LOD0 node pointing at the same mesh: its triangles must count twice and the name is a duplicate.
        j["nodes"].append(dict(j["nodes"][0]))
        j["scenes"][0]["nodes"].append(len(j["nodes"]) - 1)

    results = [
        broken("non-unit scale", scale, expect="non-unit scale"),
        broken("missing normals", no_normals, expect="no NORMAL"),
        broken("missing UVs", no_uvs, expect="no TEXCOORD_0"),
        broken("loose vertices", loose, expect="loose vertices"),
        broken("material outside the library", bad_material, expect="not in the library"),
        broken("wrong node name", bad_name, expect="not named LOD0"),
        broken("duplicate LOD node", dup_lod, expect="mesh nodes are named LOD0"),
        broken("tree without LOD1", lambda j, b: None, name="tree_probe", expect="needs a LOD1"),
    ]
    # Named parts (the tank): each must exist once, sit under LOD0 and carry only a translation.
    tjs, tbin = read_glb(open(os.path.join(MODELS, "tank.glb"), "rb").read())
    _, tprobs = check_model("tank", tjs, tbin, lib)
    assert not tprobs, f"the clean tank should pass: {tprobs}"

    def tank_broken(label, mutate, expect):
        j = copy.deepcopy(tjs)
        mutate(j)
        _, probs = check_model("tank", j, tbin, lib)
        ok = any(expect in p for p in probs)
        print(f"{'caught' if ok else 'MISSED'}: {label} -> {probs[:1]}")
        return ok

    def node(j, name):
        return next(n for n in j["nodes"] if n.get("name") == name)

    def rename_gun(j):
        node(j, "Gun")["name"] = "Barrel"

    def rotate_turret(j):
        node(j, "Turret")["rotation"] = [0, 0.3826834, 0, 0.9238795]

    def detach_hull(j):
        lod = node(j, "LOD0")
        hull = j["nodes"].index(node(j, "Hull"))
        lod["children"] = [c for c in lod["children"] if c != hull]
        j["scenes"][0]["nodes"].append(hull)

    def move_lod(j):
        node(j, "LOD0")["translation"] = [0, 1, 0]

    results += [
        tank_broken("missing tank part", rename_gun, "part 'Gun' appears 0 times"),
        tank_broken("rotated part", rotate_turret, "node 'Turret' has a rotation"),
        tank_broken("part outside LOD0", detach_hull, "part 'Hull' is not under LOD0"),
        tank_broken("translated LOD node", move_lod, "node 'LOD0' has a translation"),
    ]
    # Over budget: the same clean crate against a 100-triangle budget.
    global budget
    real = budget
    budget = lambda name, lod: 100  # noqa: E731
    try:
        _, probs = check_model("debris_crate", js, binary, lib)
    finally:
        budget = real
    over = any("budget 100" in p for p in probs)
    print(f"{'caught' if over else 'MISSED'}: over budget -> {probs[:1]}")
    results.append(over)
    results += selftest_skin(lib)
    results += selftest_own(lib)
    results += selftest_truck(lib)
    results += selftest_variants()
    results += selftest_body()
    results += selftest_places()
    results += selftest_bug_places()
    ok = all(results)
    print("selftest", "passed" if ok else "FAILED")
    return 0 if ok else 1


def selftest_body():
    """Breaks a shipped bug one way at a time and sees check_body say so."""
    name = "bug_hurrier"
    if not os.path.exists(os.path.join(MODELS, name + ".glb")):
        return []
    js, binary = read_glb(open(os.path.join(MODELS, name + ".glb"), "rb").read())
    out = [not check_body(name, js, binary)]
    print("ok" if out[0] else "MISSED", ": the shipped bug passes check_body")
    prim = next(js["meshes"][n["mesh"]]["primitives"][0] for n in js["nodes"] if n.get("name") == "LOD2")
    acc = js["accessors"][prim["attributes"]["JOINTS_0"]]
    at = js["bufferViews"][acc["bufferView"]].get("byteOffset", 0)
    wacc = js["accessors"][prim["attributes"]["WEIGHTS_0"]]
    wat = js["bufferViews"][wacc["bufferView"]].get("byteOffset", 0)
    names = [js["nodes"][j]["name"] for j in js["skins"][0]["joints"]]
    torn = bytearray(binary)
    struct.pack_into("<4H", torn, at, names.index("leg_l1_a"), names.index("plate_1"), 0, 0)
    struct.pack_into("<4f", torn, wat, 0.5, 0.5, 0, 0)
    renamed = copy.deepcopy(js)
    renamed["nodes"][js["skins"][0]["joints"][3]]["name"] = "elbow"
    nolod = copy.deepcopy(js)
    next(n for n in nolod["nodes"] if n.get("name") == "LOD2")["name"] = "LOD7"
    for what, j, b, word in (("a vertex on two parts", js, bytes(torn), "two parts"), ("a renamed joint", renamed, binary, "other joints"), ("no LOD2", nolod, binary, "missing")):
        ok = any(word in p for p in check_body(name, j, b))
        print(("caught" if ok else "MISSED") + f": body, {what}")
        out.append(ok)
    return out


def selftest_skin(lib):
    """The shipped skinned soldier passes (its joints hold the bind pose); a rotated non-joint node and a joint
    with a mesh still fail."""
    path = os.path.join(MODELS, "soldier_skinned.glb")
    js, binary = read_glb(open(path, "rb").read())
    _, probs = check_model("soldier_skinned", js, binary, lib)
    clean = not probs
    print(f"{'passed' if clean else 'FAILED'}: shipped soldier_skinned with its bind-pose joints -> {probs[:1]}")
    out = [clean]
    j = copy.deepcopy(js)
    root = next(n for n in j["nodes"] if n.get("name") == "SoldierRig")
    root["rotation"] = [0, 0.3826834, 0, 0.9238795]
    _, probs = check_model("soldier_skinned", j, binary, lib)
    ok = any("node 'SoldierRig' has a rotation" in p for p in probs)
    print(f"{'caught' if ok else 'MISSED'}: rotated rig root (not a joint) -> {probs[:1]}")
    out.append(ok)
    j = copy.deepcopy(js)
    head = next(n for n in j["nodes"] if n.get("name") == "Head")
    head["mesh"] = 0
    _, probs = check_model("soldier_skinned", j, binary, lib)
    ok = any("joint 'Head' carries a mesh" in p for p in probs)
    print(f"{'caught' if ok else 'MISSED'}: joint with a mesh -> {probs[:1]}")
    out.append(ok)
    return out


def write_png_header(path, w, h):
    """A PNG with only its header (enough for the checker, which reads the size, never the pixels)."""
    os.makedirs(os.path.dirname(path), exist_ok=True)

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    with open(path, "wb") as fh:
        fh.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
                 + chunk(b"IEND", b""))


def write_set(textures, model, set_name, sizes):
    for kind, (w, h) in zip(OWN_MAPS, sizes):
        write_png_header(os.path.join(textures, "models", model, set_name, kind + ".png"), w, h)


def cube_glb(material, side, cells=(3, 2), margin=0.02, uv_shift=0.0, full=False, parts=None):
    """A cube of `side` metres with one UV island per face in a cells grid (a unique unwrap), as glTF json and
    binary. `parts` (names) makes an empty LOD0 with one translated cube node per part instead of one LOD0 mesh."""
    s = side / 2
    faces = [((1, 0, 0), [(s, -s, -s), (s, s, -s), (s, s, s), (s, -s, s)]),
             ((-1, 0, 0), [(-s, s, -s), (-s, -s, -s), (-s, -s, s), (-s, s, s)]),
             ((0, 1, 0), [(s, s, -s), (-s, s, -s), (-s, s, s), (s, s, s)]),
             ((0, -1, 0), [(-s, -s, -s), (s, -s, -s), (s, -s, s), (-s, -s, s)]),
             ((0, 0, 1), [(-s, -s, s), (s, -s, s), (s, s, s), (-s, s, s)]),
             ((0, 0, -1), [(-s, s, -s), (s, s, -s), (s, -s, -s), (-s, -s, -s)])]
    pos, nrm, uv, idx = [], [], [], []
    cw, ch = 1 / cells[0], 1 / cells[1]
    for f, (n, corners) in enumerate(faces):
        cx, cy = (f % cells[0]) * cw, (f // cells[0]) * ch
        box_uv = [(0, 0), (1, 0), (1, 1), (0, 1)]
        base = len(pos)
        for (x, y, z), (a, b) in zip(corners, box_uv):
            pos.append((x, y, z))
            nrm.append(n)
            if full:
                uv.append((a, b))
            else:
                uv.append((cx + margin + a * (cw - 2 * margin) + uv_shift, cy + margin + b * (ch - 2 * margin)))
        idx += [base, base + 1, base + 2, base, base + 2, base + 3]
    blobs = [b"".join(struct.pack("<3f", *p) for p in pos), b"".join(struct.pack("<3f", *p) for p in nrm),
             b"".join(struct.pack("<2f", *p) for p in uv), b"".join(struct.pack("<H", i) for i in idx)]
    binary, views = b"", []
    for blob in blobs:
        views.append({"buffer": 0, "byteOffset": len(binary), "byteLength": len(blob)})
        binary += blob + b"\0" * (-len(blob) % 4)
    lo = [min(p[k] for p in pos) for k in range(3)]
    hi = [max(p[k] for p in pos) for k in range(3)]
    js = {"asset": {"version": "2.0"}, "buffers": [{"byteLength": len(binary)}], "bufferViews": views,
          "accessors": [{"bufferView": 0, "componentType": 5126, "count": len(pos), "type": "VEC3", "min": lo,
                         "max": hi},
                        {"bufferView": 1, "componentType": 5126, "count": len(pos), "type": "VEC3"},
                        {"bufferView": 2, "componentType": 5126, "count": len(pos), "type": "VEC2"},
                        {"bufferView": 3, "componentType": 5123, "count": len(idx), "type": "SCALAR"}],
          "materials": [{"name": material}],
          "meshes": [{"primitives": [{"attributes": {"POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2}, "indices": 3,
                                      "material": 0}]}]}
    if parts:
        js["nodes"] = [{"name": "LOD0", "children": list(range(1, len(parts) + 1))}]
        js["nodes"] += [{"name": p, "mesh": 0, "translation": [0, i * side * 2.0, 0]} for i, p in enumerate(parts)]
    else:
        js["nodes"] = [{"name": "LOD0", "mesh": 0}]
    js["scenes"] = [{"nodes": [0]}]
    return js, binary


def selftest_own(lib):
    """Own texture sets: a clean weapon-sized cube passes; each rule fails on a broken copy."""
    out = []
    with tempfile.TemporaryDirectory() as tex:
        write_set(tex, "weapon_probe", "steel", [(1024, 1024)] * 3)
        js, binary = cube_glb("own.steel", 0.3)
        _, probs = check_model("weapon_probe", js, binary, lib, tex)
        dens = own_density("weapon_probe", js, binary, tex)
        clean = not probs and dens.get("steel", 0) > 1024
        print(f"{'passed' if clean else 'FAILED'}: clean own set, {dens.get('steel', 0):.0f} px/m -> {probs[:1]}")
        out.append(clean)

        def case(label, expect, model="weapon_probe", glb=None, sizes=None, set_name="steel", material=None):
            with tempfile.TemporaryDirectory() as t:
                if sizes is not False:
                    write_set(t, model, set_name, sizes or [(1024, 1024)] * 3)
                j, b = glb or cube_glb(material or f"own.{set_name}", 0.3)
                _, p = check_model(model, j, b, lib, t)
            ok = any(expect in x for x in p)
            print(f"{'caught' if ok else 'MISSED'}: {label} -> {p[:1]}")
            out.append(ok)

        case("own map missing", "arm.png missing", sizes=[(1024, 1024)] * 2)
        case("no own set folder at all", "Diffuse.png missing", sizes=False)
        case("map not a power of two", "not a power of two", sizes=[(1000, 1000)] * 3)
        case("map too large for a weapon", "above 1024", sizes=[(2048, 2048)] * 3)
        case("maps of different sizes", "maps differ in size", sizes=[(1024, 1024), (512, 512), (1024, 1024)])
        case("UVs outside 0..1", "UVs outside 0..1", glb=cube_glb("own.steel", 0.3, uv_shift=0.5))
        case("overlapping islands", "islands overlap", glb=cube_glb("own.steel", 0.3, full=True))
        case("texel density below the weapon floor", "texel density", sizes=[(256, 256)] * 3)
        case("soldier set below 512 px/m", "texel density", model="soldier_probe", sizes=[(512, 512)] * 3,
             glb=cube_glb("own.wool", 1.0), set_name="wool")
        case("bad own set name", "must be lower case", material="own.Steel")
        case("not library and not own", "nor own.<set>", material="steel")
        case("own set under the wrong model name", "Diffuse.png missing", model="weapon_other", sizes=False)

    with tempfile.TemporaryDirectory() as tex:
        for i in range(12):
            write_set(tex, f"truck_probe{i}", "paint", [(2048, 2048)] * 3)
        total, _, probs = own_vram(tex)
        under = not probs
        write_set(tex, "truck_probe12", "paint", [(2048, 2048)] * 3)
        total2, _, probs2 = own_vram(tex)
        ok = under and any("GB VRAM" in p for p in probs2)
        print(f"{'caught' if ok else 'MISSED'}: model sets over 0.8 GB VRAM ({total / 1024 ** 3:.3f} GB passes, "
              f"{total2 / 1024 ** 3:.3f} GB) -> {probs2[:1]}")
        out.append(ok)
    return out


def selftest_variants():
    """Build 5: a vehicle family whose sidecar lists its variants; break it by taking one away."""
    out = []
    with tempfile.TemporaryDirectory() as tmp:
        def touch(name):
            open(os.path.join(tmp, name), "w").close()
        spec = {"variants": {"repaired": "van", "damaged": "van_damaged", "wreck": "van_wreck"},
                "bands": {"damaged": "war.json vehicleLooks.damagedBelow", "wreck": "war.json vehicleLooks.wreckAt"},
                "pieces": {"Hull": "van", "Arm": "van_arm"}, "chain": [{"piece": "van_arm", "parent": "van"}]}
        json.dump(spec, open(os.path.join(tmp, "van.vehicle.json"), "w"))
        for m in ("van", "van_damaged", "van_wreck", "van_arm"):
            touch(m + ".glb")
            touch(m + ".body.json")

        def case(label, expect=None):
            p = check_variants(tmp)
            ok = not p if expect is None else any(expect in x for _, x in p)
            print(f"{('passed' if ok else 'FAILED') if expect is None else ('caught' if ok else 'MISSED')}: {label} -> {p[:1]}")
            out.append(ok)
        case("a whole family")
        os.remove(os.path.join(tmp, "van_damaged.glb"))
        case("a missing variant", "van_damaged.glb is missing")
        touch("van_damaged.glb")
        os.remove(os.path.join(tmp, "van_arm.glb"))
        case("a missing piece", "van_arm.glb is missing")
        touch("van_arm.glb")
        spec["chain"].append({"piece": "van_scoop", "parent": "van_arm"})
        json.dump(spec, open(os.path.join(tmp, "van.vehicle.json"), "w"))
        case("a chain naming a piece it has not", "van_scoop")
        spec["chain"].pop()
        del spec["bands"]["wreck"]
        json.dump(spec, open(os.path.join(tmp, "van.vehicle.json"), "w"))
        case("a wreck without its health band", "bands.wreck")
        spec["variants"] = ["van", "van_wreck"]
        json.dump(spec, open(os.path.join(tmp, "van.vehicle.json"), "w"))
        case("variants written as a list (no crash)", "must be objects")
    return out


def selftest_truck(lib):
    """Truck parts and the new budgets."""
    out = []
    names = ["Cab", "Hood", "Hood_Damaged", "Hood_Burnt", "Bed", "Wheel_L1", "Wheel_R1", "Wheel_L1_Burnt",
             "Cargo_Jerrycan1", "Door_L", "Seat_Driver", "Tailgate_Burnt"]
    with tempfile.TemporaryDirectory() as tmp:
        write_set(tmp, "truck", "body", [(2048, 2048)] * 3)
        write_set(tmp, "truck_cckw", "body", [(2048, 2048)] * 3)
        with open(os.path.join(tmp, "truck.vehicle.json"), "w", encoding="utf-8") as fh:
            json.dump({"collision": [{"node": "Cab", "half": [1, 1, 1]}], "wheels": {"Wheel_L1": 0.5},
                       "contacts": [[0, 0, 0], [1, 0, 0], [0, 0, 1]]}, fh)

        def truck(label, parts, expect=None, name="truck", own_mesh=()):
            js, binary = cube_glb("own.body", 1.0, parts=parts)
            for n in js["nodes"]:
                if n.get("name") in own_mesh:   # a separate mesh with the same UV islands
                    js["meshes"].append(copy.deepcopy(js["meshes"][0]))
                    n["mesh"] = len(js["meshes"]) - 1
            _, p = check_model(name, js, binary, lib, tmp, vehicle_folder=tmp)
            ok = not p if expect is None else any(expect in x for x in p)
            print(f"{('passed' if ok else 'FAILED') if expect is None else ('caught' if ok else 'MISSED')}: "
                  f"{label} -> {p[:1]}")
            out.append(ok)

        truck("clean truck with state parts, instanced meshes", names)
        truck("state parts reusing the intact part's islands", names, own_mesh=("Hood_Damaged",))
        truck("two intact parts on the same islands", names, "islands overlap", own_mesh=("Hood",))
        truck("unknown truck part", names + ["Bonnet"], "mesh node 'Bonnet' is not named")
        truck("unknown state suffix", names + ["Hood_Wrecked"], "mesh node 'Hood_Wrecked' is not named")
        truck("missing hood", [n for n in names if n != "Hood"], "part 'Hood' appears 0 times")
        truck("truck variant without its sidecar", names, "vehicle sidecar", name="truck_cckw")
    expect = {("truck_cckw", "LOD0"): 40000, ("truck", "LOD1"): 12000, ("soldier_rifle", "LOD0"): 30000,
              ("soldier_gunner", "LOD1"): 8000, ("weapon_laser_rifle", "LOD0"): 6000, ("cargo_jerrycan", "LOD0"): 2000,
              ("debris_scrap", "LOD0"): 2000, ("tank", "LOD0"): 80000, ("power_pole", "LOD0"): 3000}
    wrong = {k: budget(*k) for k, v in expect.items() if budget(*k) != v}
    print(f"{'passed' if not wrong else 'FAILED'}: budget table -> {wrong}")
    out.append(not wrong)
    return out


if __name__ == "__main__":
    if "--places" in sys.argv:  # the buildings' art branch keeps its .place files in its own worktree
        PLACES = os.path.abspath(sys.argv[sys.argv.index("--places") + 1])
    if "--places-only" in sys.argv:  # just the place checks (and their selftest with --selftest)
        sys.exit(0 if (all(selftest_places()) if "--selftest" in sys.argv else not [print("FAIL places:", p) for p in check_ruins(PLACES) + check_places()]) else 1)
    if "--bugs-only" in sys.argv:  # v0.1.1: just the bug works' checks (and their selftest with --selftest)
        sys.exit(0 if (all(selftest_bug_places()) if "--selftest" in sys.argv else not [print("FAIL bug places:", p) for p in check_bug_places() + check_places(only=[n for k in BUG_KINDS for n in (k, k + "_ruin")])]) else 1)
    _only = sys.argv[sys.argv.index("--only") + 1].split(",") if "--only" in sys.argv else None
    sys.exit(selftest() if "--selftest" in sys.argv else run(only=_only))
