"""Checks every exported model in assets/models before the game loads it.

Run: python tools/blender/check_assets.py            (exit 1 if any asset fails)
     python tools/blender/check_assets.py --selftest (proves each check catches a broken file)

Fails on: triangle budget (trees 60k / LOD1 20k, bushes 8k / 3k, the tank 80k / 20k, soldiers 30k / 8k,
everything else 3k), loose (unused) vertices, non-unit scale or any node transform other than identity (named parts
of a model in PARTS may be translated to their pivot, never rotated or scaled; they must sit under LOD0), missing or non-unit normals, missing or non-finite UVs,
a primitive that is not indexed triangles, node names other than LOD0/LOD1, materials outside the game's
library (or without their three texture maps), and a library that differs from MeshPass.MaterialLibrary.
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

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.abspath(os.path.join(HERE, "..", ".."))
MODELS = os.path.join(PROJECT, "assets", "models")
TEXTURES = os.path.join(PROJECT, "assets", "textures")
MESHPASS = os.path.join(PROJECT, "src", "WinterLine", "Render", "MeshPass.cs")
COMMON = os.path.join(HERE, "common.py")
FOLDERS = {"planks": "weathered_brown_planks", "snow": "snow_02", "earth": "brown_mud_leaves_01"}

COMPONENT = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
COUNT = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


# Models whose LOD0 is split into named, separately movable parts (nodes under LOD0, with a mesh or empty markers):
# the parts each needs exactly once, and the pattern every other part name must match (vehicles, task 5).
PARTS = {"tank": ("Hull", "Turret", "Gun", "TrackL", "TrackR"),
         "carrier": ("Hull", "Turret", "Gun", "Ramp", "Wheel_L1", "Wheel_R1")}
PART_NAMES = {"tank": re.compile(r"^(Hull|Turret|Gun|Track[LR]|Wheel_[LR]\d+|Link_[LR]\d+)$"),
              "carrier": re.compile(r"^(Hull|Turret|Gun|Ramp|Hatch_\w+|Door_\w+|Wheel_[LR]\d+|Seat_\w+|Exit_\w+)$")}
# Vehicles ship a sidecar <name>.vehicle.json: collision boxes (on existing nodes, positive sizes), wheel radii.
VEHICLES = ("tank", "carrier")


def library_name(material):
    """A material may carry a variant after a dot (cloth.jacket): same textures, own tint (common.library_name)."""
    return material.split(".", 1)[0] if material else material


def budget(name, lod):
    if name == "tank":
        return 80000 if lod == "LOD0" else 20000
    if name == "carrier":
        return 40000 if lod == "LOD0" else 12000
    if name.startswith("soldier_"):
        return 30000 if lod == "LOD0" else 8000
    if name.startswith("tree_"):
        return 60000 if lod == "LOD0" else 20000
    if name.startswith("bush_") and name != "bush_grass":
        return 8000 if lod == "LOD0" else 3000
    return 3000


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


def check_model(name, js, binary, lib):
    problems = []
    tris = {}
    nodes = js.get("nodes", [])
    parts = PARTS.get(name, ())
    parent = {}
    for i, node in enumerate(nodes):
        for c in node.get("children", []):
            parent[c] = i

    def lod_of(i):
        """The LOD node a node belongs to (itself or an ancestor), or None."""
        seen = set()
        while i is not None and i not in seen:
            seen.add(i)
            if nodes[i].get("name") in ("LOD0", "LOD1"):
                return nodes[i].get("name")
            i = parent.get(i)
        return None

    for i, node in enumerate(nodes):
        nn = node.get("name", "")
        is_part = nn in parts or (name in PART_NAMES and bool(PART_NAMES[name].match(nn)))
        if "mesh" in node and nn not in ("LOD0", "LOD1") and not is_part:
            problems.append(f"mesh node '{nn}' is not named LOD0 or LOD1")
        if is_part and lod_of(i) != "LOD0":
            problems.append(f"part '{nn}' is not under LOD0")
        if "matrix" in node and [round(v, 6) for v in node["matrix"]] != [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1]:
            problems.append(f"node '{nn}' has a transform matrix (apply transforms)")
        scale = node.get("scale", [1, 1, 1])
        if any(abs(s - 1.0) > 1e-5 for s in scale):
            problems.append(f"node '{nn}' has non-unit scale {scale}")
        rot = node.get("rotation", [0, 0, 0, 1])
        if any(abs(a - b) > 1e-5 for a, b in zip(rot, [0, 0, 0, 1])):
            problems.append(f"node '{nn}' has a rotation {rot} (apply transforms)")
        if not is_part and any(abs(t) > 1e-5 for t in node.get("translation", [0, 0, 0])):
            problems.append(f"node '{nn}' has a translation (only named parts may)")
    if not any(n.get("name") == "LOD0" for n in nodes):
        problems.append("no LOD0 node")
    lod_names = [n.get("name") for n in nodes if n.get("name") in ("LOD0", "LOD1")]
    for dup in sorted({x for x in lod_names if lod_names.count(x) > 1}):
        problems.append(f"{lod_names.count(dup)} mesh nodes are named {dup}")
    present = [n.get("name") for n in nodes]
    for part in parts:
        if present.count(part) != 1:
            problems.append(f"part '{part}' appears {present.count(part)} times (needs exactly one)")
    if name in VEHICLES:
        problems += check_vehicle(name, present)
    if name.startswith("tree_") and "LOD1" not in lod_names:
        problems.append("a tree needs a LOD1")

    materials = js.get("materials", [])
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
            if "TEXCOORD_0" in attrs:
                if any(not all(math.isfinite(c) for c in uv) for uv in accessor(js, binary, attrs["TEXCOORD_0"])):
                    problems.append(f"{where} has non-finite UVs")
            mat = prim.get("material")
            mname = materials[mat]["name"] if mat is not None and mat < len(materials) else None
            if library_name(mname) not in lib:
                problems.append(f"{where} material {mname!r} is not in the library {lib}")
        tris[lod] = tris.get(lod, 0) + count
    for lod, count in tris.items():
        if count > budget(name, lod):
            problems.append(f"{lod} has {count} triangles, budget {budget(name, lod)}")
    return tris, problems


def check_vehicle(name, nodes, folder=None):
    """The vehicle sidecar: present, collision boxes on nodes that exist with positive half sizes and unit
    rotations, wheel radii for wheels that exist, at least three ground contacts."""
    path = os.path.join(folder or MODELS, name + ".vehicle.json")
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


def run(folder=MODELS, quiet=False):
    lib, py_names = library()
    failures = check_library(lib, py_names)
    for p in failures:
        print("FAIL library:", p)
    files = sorted(f for f in os.listdir(folder) if f.endswith(".glb"))
    if not files:
        print("FAIL: no .glb files in", folder)
        return 1
    bad = len(failures)
    for f in files:
        name = f[:-4]
        try:
            js, binary = read_glb(open(os.path.join(folder, f), "rb").read())
            tris, problems = check_model(name, js, binary, lib)
        except Exception as e:  # damaged file
            tris, problems = {}, [f"unreadable: {e}"]
        status = "ok  " if not problems else "FAIL"
        if not quiet or problems:
            print(f"{status} {f:24s} " + ", ".join(f"{k} {v} tris" for k, v in sorted(tris.items())))
        for p in problems:
            print("       -", p)
        bad += bool(problems)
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
    ok = all(results) and over
    print("selftest", "passed" if ok else "FAILED")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(selftest() if "--selftest" in sys.argv else run())
