"""Body-only export of a skinned soldier (1944 forces, plan Task 2 / Task 4): the new body plays the 11 shipped clips
unchanged because it carries the SHIPPED skin, copied from assets/models/soldier_skinned.glb.

What the exported .glb gets from the shipped file (byte for byte): the 29 joint nodes with their bind-pose
translation / rotation / scale, their parent tree, the skin's joint order and its inverse bind matrices, the
SoldierRig root and the LOD0 node that carries the mesh. What comes from the new body: the mesh (positions in the
shipped model space, normals, UV0, tangents, COLOR_0 masks, JOINTS_0 / WEIGHTS_0) and its materials. Joint indices
are remapped by joint NAME from Blender's order to the shipped order.

Checks (each one fails the export; the file only replaces the old one after it passes):
- joint names, order and parents equal to the shipped skin; every inverse bind matrix element and every joint
  node's translation / rotation / scale within 1e-6 of the shipped one;
- no vertex has any weight on the joint "Rifle" (weapons are separate models drawn on that joint);
- joint indices inside the skin, no JOINTS_1, the mesh node is LOD0 with skin 0;
- before the skin is copied: Blender's own bind joint positions within 0.1 mm of the shipped ones by name (so the
  mesh was built in the shipped model space, not somewhere else).

Use inside Blender (build_soldier_1944.py):
    import export_body
    export_body.export_body(mesh_obj, armature_obj, "soldier_us_jacket")
Use with any Python 3 (no Blender, no numpy):
    python tools/blender/export_body.py --check assets/models/soldier_us_jacket.glb [...]
    python tools/blender/export_body.py --selftest      (breaks a body on purpose for each rule; exit 1 if missed)
"""
import copy
import json
import math
import os
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.abspath(os.path.join(HERE, "..", ".."))
MODELS = os.path.join(PROJECT, "assets", "models")
SHIPPED = os.path.join(MODELS, "soldier_skinned.glb")
TOL = 1e-6
BIND_POS_TOL = 1e-4
RIFLE = "Rifle"
MAX_TRIS = 30000

_COMP = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
_WIDTH = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT2": 4, "MAT3": 9, "MAT4": 16}


class ExportError(Exception):
    pass


# ------------------------------------------------------------------------------------------------ glb io

def read_glb(path):
    with open(path, "rb") as f:
        data = f.read()
    magic, version, length = struct.unpack_from("<III", data, 0)
    if magic != 0x46546C67 or length != len(data):
        raise ExportError(f"{path}: not a glb")
    jlen, jtype = struct.unpack_from("<II", data, 12)
    js = json.loads(data[20:20 + jlen].decode("utf-8"))
    binary = b""
    if 20 + jlen < len(data):
        blen, _ = struct.unpack_from("<II", data, 20 + jlen)
        binary = data[28 + jlen:28 + jlen + blen]
    return js, binary


def write_glb(path, js, binary):
    text = json.dumps(js, separators=(",", ":")).encode("utf-8")
    text += b" " * (-len(text) % 4)
    binary = bytes(binary) + b"\0" * (-len(binary) % 4)
    total = 12 + 8 + len(text) + 8 + len(binary)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, total))
        f.write(struct.pack("<II", len(text), 0x4E4F534A) + text)
        f.write(struct.pack("<II", len(binary), 0x004E4942) + binary)


def _view_span(js, acc):
    a = js["accessors"][acc]
    bv = js["bufferViews"][a["bufferView"]]
    fmt, size = _COMP[a["componentType"]]
    n = _WIDTH[a["type"]]
    stride = bv.get("byteStride") or size * n
    return a, bv.get("byteOffset", 0) + a.get("byteOffset", 0), stride, fmt, size, n


def read_accessor(js, binary, acc):
    """List of tuples (raw component values; normalized integers are NOT scaled)."""
    a, off, stride, fmt, size, n = _view_span(js, acc)
    st = struct.Struct("<" + fmt * n)
    return [st.unpack_from(binary, off + k * stride) for k in range(a["count"])]


def _weight_scale(js, acc):
    a = js["accessors"][acc]
    if a["componentType"] == 5126:
        return 1.0
    return 1.0 / (255.0 if a["componentType"] == 5121 else 65535.0)


# ------------------------------------------------------------------------------------------------ skin facts

def _parents(js):
    out = {}
    for i, n in enumerate(js["nodes"]):
        for c in n.get("children", []):
            out[c] = i
    return out


def skin_facts(js, binary):
    """names (skin order), parents (skin index or -1), ibm (16 floats each), trs (node TRS) of the only skin."""
    skins = js.get("skins", [])
    if len(skins) != 1:
        raise ExportError(f"expected one skin, found {len(skins)}")
    skin = skins[0]
    joints = skin["joints"]
    par = _parents(js)
    pos = {node: k for k, node in enumerate(joints)}
    names = [js["nodes"][j].get("name", f"#{j}") for j in joints]
    parents = [pos.get(par.get(j, -1), -1) for j in joints]
    ibm = read_accessor(js, binary, skin["inverseBindMatrices"])
    trs = []
    for j in joints:
        n = js["nodes"][j]
        if "matrix" in n:
            trs.append(("matrix", tuple(n["matrix"])))
        else:
            trs.append((tuple(n.get("translation", (0.0, 0.0, 0.0))), tuple(n.get("rotation", (0.0, 0.0, 0.0, 1.0))),
                        tuple(n.get("scale", (1.0, 1.0, 1.0)))))
    return {"names": names, "parents": parents, "ibm": ibm, "trs": trs, "joints": joints}


def _flat(t):
    out = []
    for x in t:
        if isinstance(x, (tuple, list)):
            out.extend(_flat(x))
        else:
            out.append(x)
    return out


def compare_skins(ref, got):
    """Problems where `got` differs from the shipped skin `ref` (names, order, parents, IBM, joint TRS)."""
    problems = []
    if got["names"] != ref["names"]:
        diff = [f"{k}: {b!r} (shipped {a!r})" for k, (a, b) in enumerate(zip(ref["names"], got["names"])) if a != b]
        problems.append(f"joint names / order differ ({len(got['names'])} vs {len(ref['names'])} joints): "
                        + ", ".join(diff[:4]))
        return problems
    if got["parents"] != ref["parents"]:
        bad = [n for n, a, b in zip(ref["names"], ref["parents"], got["parents"]) if a != b]
        problems.append(f"joint parents differ for {bad}")
    worst, where = 0.0, None
    for name, a, b in zip(ref["names"], ref["ibm"], got["ibm"]):
        d = max(abs(x - y) for x, y in zip(a, b))
        if d > worst:
            worst, where = d, name
    if worst > TOL:
        problems.append(f"inverse bind matrix of '{where}' differs by {worst:.3g} (limit {TOL:g})")
    worst, where = 0.0, None
    for name, a, b in zip(ref["names"], ref["trs"], got["trs"]):
        if (a[0] == "matrix") != (b[0] == "matrix"):
            problems.append(f"joint node '{name}' stores its transform differently")
            continue
        fa, fb = [x for x in _flat(a) if not isinstance(x, str)], [x for x in _flat(b) if not isinstance(x, str)]
        d = max(abs(x - y) for x, y in zip(fa, fb))
        if d > worst:
            worst, where = d, name
    if worst > TOL:
        problems.append(f"joint node '{where}' bind transform differs by {worst:.3g} (limit {TOL:g})")
    return problems


def mesh_problems(js, binary, names):
    """Rifle weights, joint ranges, JOINTS_1, the LOD0 node."""
    problems = []
    rifle = names.index(RIFLE) if RIFLE in names else -1
    mesh_nodes = [n for n in js["nodes"] if "mesh" in n]
    if len(mesh_nodes) != 1 or mesh_nodes[0].get("name") != "LOD0" or mesh_nodes[0].get("skin") != 0:
        problems.append(f"expected one mesh node LOD0 with skin 0, got {[(n.get('name'), n.get('skin')) for n in mesh_nodes]}")
    rifle_verts, out_of_range, vertices = 0, 0, 0
    for mesh in js["meshes"]:
        for p in mesh["primitives"]:
            at = p["attributes"]
            if "JOINTS_1" in at or "WEIGHTS_1" in at:
                problems.append("JOINTS_1 / WEIGHTS_1 present (the game reads four influences)")
            if "JOINTS_0" not in at or "WEIGHTS_0" not in at:
                problems.append("a primitive has no JOINTS_0 / WEIGHTS_0")
                continue
            jo = read_accessor(js, binary, at["JOINTS_0"])
            we = read_accessor(js, binary, at["WEIGHTS_0"])
            sc = _weight_scale(js, at["WEIGHTS_0"])
            vertices += len(jo)
            for j4, w4 in zip(jo, we):
                if any(j >= len(names) for j in j4):
                    out_of_range += 1
                if rifle >= 0 and any(j == rifle and w * sc > 0.0 for j, w in zip(j4, w4)):
                    rifle_verts += 1
    if rifle_verts:
        problems.append(f"{rifle_verts} vertices are weighted to '{RIFLE}' (weapons are separate models)")
    if out_of_range:
        problems.append(f"{out_of_range} vertices use a joint index outside the skin")
    if not vertices:
        problems.append("no skinned vertices")
    return problems


def verify_data(js, binary, ref_js=None, ref_bin=None):
    if ref_js is None:
        ref_js, ref_bin = read_glb(SHIPPED)
    try:
        got = skin_facts(js, binary)
    except ExportError as e:
        return [str(e)]
    ref = skin_facts(ref_js, ref_bin)
    return compare_skins(ref, got) + mesh_problems(js, binary, got["names"])


def verify(path):
    js, binary = read_glb(path)
    return verify_data(js, binary)


# ------------------------------------------------------------------------------------------------ rewrite

def _compact(js, binary, keep_accessors):
    """New accessor / bufferView lists holding only `keep_accessors` (in that order), packed into a new binary."""
    new_bin = bytearray()
    views, accessors = [], []
    for acc in keep_accessors:
        a = copy.deepcopy(js["accessors"][acc])
        bv = js["bufferViews"][a["bufferView"]]
        start = bv.get("byteOffset", 0)
        chunk = binary[start:start + bv["byteLength"]]
        new_bin += b"\0" * (-len(new_bin) % 4)
        nv = {k: v for k, v in bv.items() if k not in ("byteOffset", "buffer")}
        nv.update(buffer=0, byteOffset=len(new_bin))
        new_bin += chunk
        views.append(nv)
        a["bufferView"] = len(views) - 1
        accessors.append(a)
    return accessors, views, new_bin


def adopt_shipped_skin(body_glb, out_path, shipped=SHIPPED):
    """Rewrites a Blender-exported skinned body so it carries the shipped skin, then verifies the result. The old
    `out_path` is replaced only when every check passes. Returns the report lines."""
    b_js, b_bin = read_glb(body_glb)
    s_js, s_bin = read_glb(shipped)
    ref = skin_facts(s_js, s_bin)
    got = skin_facts(b_js, b_bin)
    if sorted(got["names"]) != sorted(ref["names"]):
        raise ExportError(f"{body_glb}: Blender's skeleton {sorted(got['names'])} is not the shipped one")
    remap = [ref["names"].index(n) for n in got["names"]]

    # Blender's bind joint positions vs the shipped ones, by name (the mesh must be in the shipped model space).
    def bind_pos(m):   # column-major inverse bind -> joint position (rigid inverse: -R^T t)
        r = [[m[0], m[4], m[8]], [m[1], m[5], m[9]], [m[2], m[6], m[10]]]
        t = (m[12], m[13], m[14])
        return [-(r[0][i] * t[0] + r[1][i] * t[1] + r[2][i] * t[2]) for i in range(3)]
    worst = 0.0
    for k, name in enumerate(got["names"]):
        a, b = bind_pos(got["ibm"][k]), bind_pos(ref["ibm"][remap[k]])
        worst = max(worst, max(abs(x - y) for x, y in zip(a, b)))
    if worst > BIND_POS_TOL:
        raise ExportError(f"{body_glb}: Blender's joint positions are {worst * 1000:.2f} mm from the shipped ones; "
                          "the body was not built in the shipped model space")

    if len(b_js.get("meshes", [])) != 1:
        raise ExportError(f"{body_glb}: expected one mesh, got {len(b_js.get('meshes', []))}")
    mesh = copy.deepcopy(b_js["meshes"][0])
    mesh["name"] = "LOD0"
    binary = bytearray(b_bin)
    done = set()
    for p in mesh["primitives"]:
        acc = p["attributes"].get("JOINTS_0")
        if acc is None:
            raise ExportError(f"{body_glb}: a primitive is not skinned")
        if acc in done:
            continue
        done.add(acc)
        a, off, stride, fmt, size, n = _view_span(b_js, acc)
        st = struct.Struct("<" + fmt * n)
        for k in range(a["count"]):
            vals = st.unpack_from(binary, off + k * stride)
            st.pack_into(binary, off + k * stride, *[remap[v] for v in vals])

    keep = []
    for p in mesh["primitives"]:
        for key in sorted(p["attributes"]):
            if p["attributes"][key] not in keep:
                keep.append(p["attributes"][key])
        if "indices" in p and p["indices"] not in keep:
            keep.append(p["indices"])
    accessors, views, new_bin = _compact(b_js, bytes(binary), keep)
    index = {old: new for new, old in enumerate(keep)}
    for p in mesh["primitives"]:
        p["attributes"] = {k: index[v] for k, v in p["attributes"].items()}
        if "indices" in p:
            p["indices"] = index[p["indices"]]
        p.pop("targets", None)

    # The shipped inverse binds, byte for byte.
    s_ibm_acc = s_js["skins"][0]["inverseBindMatrices"]
    a, off, stride, fmt, size, n = _view_span(s_js, s_ibm_acc)
    ibm_bytes = s_bin[off:off + a["count"] * size * n] if stride == size * n else b"".join(
        s_bin[off + k * stride:off + k * stride + size * n] for k in range(a["count"]))
    new_bin += b"\0" * (-len(new_bin) % 4)
    views.append({"buffer": 0, "byteOffset": len(new_bin), "byteLength": len(ibm_bytes)})
    new_bin += ibm_bytes
    ibm_acc = {k: v for k, v in s_js["accessors"][s_ibm_acc].items() if k not in ("bufferView", "byteOffset")}
    ibm_acc["bufferView"] = len(views) - 1
    accessors.append(ibm_acc)

    out = {"asset": {"version": "2.0", "generator": "Winter Line export_body.py (shipped skin of soldier_skinned.glb)"},
           "scene": s_js.get("scene", 0), "scenes": copy.deepcopy(s_js["scenes"]),
           "nodes": copy.deepcopy(s_js["nodes"]), "meshes": [mesh],
           "materials": copy.deepcopy(b_js.get("materials", [])),
           "skins": [dict(copy.deepcopy(s_js["skins"][0]), inverseBindMatrices=len(accessors) - 1)],
           "accessors": accessors, "bufferViews": views, "buffers": [{"byteLength": len(new_bin)}]}
    if b_js.get("extensionsUsed"):
        out["extensionsUsed"] = list(b_js["extensionsUsed"])
    mesh_nodes = [i for i, nd in enumerate(out["nodes"]) if "mesh" in nd]
    if len(mesh_nodes) != 1:
        raise ExportError(f"{shipped}: expected one mesh node, got {len(mesh_nodes)}")
    out["nodes"][mesh_nodes[0]]["mesh"] = 0

    tmp = out_path + ".tmp"
    write_glb(tmp, out, new_bin)
    problems = verify(tmp)
    if problems:
        os.replace(tmp, out_path + ".rejected")
        raise ExportError(f"{out_path}: " + "; ".join(problems) + f" (kept as {out_path}.rejected)")
    os.replace(tmp, out_path)
    return [f"{os.path.basename(out_path)}: shipped skin adopted (29 joints equal within {TOL:g}), Blender bind "
            f"positions within {worst * 1000:.4f} mm, no Rifle weights"]


# ------------------------------------------------------------------------------------------------ Blender side

def export_body(mesh_obj, arm_obj, model, out_dir=MODELS, max_tris=MAX_TRIS, work_dir=None):
    """Exports `mesh_obj` (named LOD0, armature modifier / parent on `arm_obj`, imported from the shipped glb) as
    assets/models/<model>.glb with the shipped skin. Refuses Rifle weights, own-UVs outside 0..1 and the budget."""
    import bpy  # noqa: F401  (Blender only)
    sys.path.insert(0, HERE)
    import common

    if not model.startswith("soldier_"):
        raise ExportError(f"{model}: body models are named soldier_<faction>_<kind>")
    if mesh_obj.name != "LOD0":
        raise ExportError(f"{model}: the mesh object must be named LOD0, got {mesh_obj.name}")
    g = mesh_obj.vertex_groups.get(RIFLE)
    if g is not None:
        hits = sum(1 for v in mesh_obj.data.vertices for e in v.groups if e.group == g.index and e.weight > 0.0)
        if hits:
            raise ExportError(f"{model}: {hits} vertices are weighted to {RIFLE}")
    common.triangulate_ngons(mesh_obj)
    tris = common.triangle_count(mesh_obj)
    if tris > max_tris:
        raise ExportError(f"{model}: {tris} triangles, budget {max_tris}")
    common.check_own_uvs([mesh_obj], model)
    common.texel_density([mesh_obj], model)
    work_dir = work_dir or common.WORK
    os.makedirs(work_dir, exist_ok=True)
    raw = os.path.join(work_dir, model + ".blender_export.glb")
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.export_scene.gltf(
        filepath=raw, export_format="GLB", use_selection=True, export_apply=False, export_yup=True,
        export_normals=True, export_texcoords=True, export_tangents=True, export_materials="EXPORT",
        export_image_format="NONE", export_vertex_color="ACTIVE", export_all_vertex_colors=False,
        export_animations=False, export_skins=True, export_def_bones=False, export_rest_position_armature=True,
        export_influence_nb=4, export_morph=False, export_cameras=False, export_lights=False, export_extras=False)
    out = os.path.join(out_dir, model + ".glb")
    lines = adopt_shipped_skin(raw, out)
    for line in lines:
        print("  " + line, flush=True)
    print(f"  wrote {out} ({tris} triangles)", flush=True)
    return out


# ------------------------------------------------------------------------------------------------ self-test

def _clean_body(js, binary):
    """The shipped soldier with its rifle vertices moved to LeftHand: a body that must pass."""
    js = copy.deepcopy(js)
    binary = bytearray(binary)
    names = skin_facts(js, binary)["names"]
    rifle, hand = names.index(RIFLE), names.index("LeftHand")
    for mesh in js["meshes"]:
        for p in mesh["primitives"]:
            a, off, stride, fmt, size, n = _view_span(js, p["attributes"]["JOINTS_0"])
            st = struct.Struct("<" + fmt * n)
            for k in range(a["count"]):
                vals = st.unpack_from(binary, off + k * stride)
                if rifle in vals:
                    st.pack_into(binary, off + k * stride, *[hand if v == rifle else v for v in vals])
    return js, bytes(binary)


def _nudge_ibm(js, binary, joint, element, delta):
    binary = bytearray(binary)
    a, off, stride, fmt, size, n = _view_span(js, js["skins"][0]["inverseBindMatrices"])
    at = off + joint * stride + element * size
    (v,) = struct.unpack_from("<f", binary, at)
    struct.pack_into("<f", binary, at, v + delta)
    return js, bytes(binary)


def selftest(body=None):
    ref_js, ref_bin = read_glb(SHIPPED)
    if body:
        base_js, base_bin = read_glb(body)
        label = os.path.basename(body)
    else:
        base_js, base_bin = _clean_body(ref_js, ref_bin)
        label = "shipped soldier with its rifle vertices moved to LeftHand"
    names = skin_facts(base_js, base_bin)["names"]
    results = []

    def case(title, js, binary, expect=None):
        probs = verify_data(js, binary, ref_js, ref_bin)
        if expect is None:
            ok = not probs
            print(f"{'passed' if ok else 'FAILED'}: {title} -> {probs[:1]}")
        else:
            ok = any(expect in p for p in probs)
            print(f"{'caught' if ok else 'MISSED'}: {title} -> {probs[:1]}")
        results.append(ok)

    case(f"clean body ({label})", base_js, base_bin)
    case("the shipped soldier_skinned (rifle merged)", ref_js, ref_bin, expect="weighted to 'Rifle'")
    head = names.index("Head")
    case("inverse bind nudged by 2e-6", *_nudge_ibm(base_js, base_bin, head, 13, 2e-6), expect="inverse bind")
    case("inverse bind nudged by 5e-7 (inside 1e-6)", *_nudge_ibm(base_js, base_bin, head, 13, 5e-7))
    j = copy.deepcopy(base_js)
    j["nodes"][j["skins"][0]["joints"][names.index("Neck")]]["name"] = "neck"
    case("joint renamed", j, base_bin, expect="joint names")
    j = copy.deepcopy(base_js)
    sk = j["skins"][0]["joints"]
    sk[1], sk[2] = sk[2], sk[1]
    case("joint order swapped", j, base_bin, expect="joint names")
    j = copy.deepcopy(base_js)
    hand = j["skins"][0]["joints"][names.index("LeftHand")]
    thumb = j["skins"][0]["joints"][names.index("LeftHandThumb1")]
    j["nodes"][hand]["children"].remove(thumb)
    rhand = j["nodes"][j["skins"][0]["joints"][names.index("RightHand")]]
    rhand["children"].append(thumb)
    case("joint re-parented", j, base_bin, expect="parents differ")
    j = copy.deepcopy(base_js)
    node = j["nodes"][j["skins"][0]["joints"][names.index("Rifle")]]
    node["translation"] = [node["translation"][0] + 0.0038] + node["translation"][1:]
    case("Rifle bind moved 3.8 mm (the clip exporter's drift)", j, base_bin, expect="bind transform differs")
    j = copy.deepcopy(base_js)
    node = j["nodes"][j["skins"][0]["joints"][names.index("Spine")]]
    node["rotation"] = [node["rotation"][0] + 2e-6] + node["rotation"][1:]
    case("joint rotation nudged by 2e-6", j, base_bin, expect="bind transform differs")
    ok = all(results)
    print(f"export_body self-test: {sum(results)}/{len(results)} as expected" + ("" if ok else " - FAILED"))
    return ok


def main(argv):
    if "--selftest" in argv:
        rest = [a for a in argv if not a.startswith("--")]
        return 0 if selftest(rest[0] if rest else None) else 1
    if "--check" in argv:
        bad = 0
        for path in [a for a in argv if not a.startswith("--")]:
            probs = verify(path)
            print(f"{'ok' if not probs else 'FAIL'}: {path}" + "".join(f"\n  - {p}" for p in probs))
            bad += bool(probs)
        return 1 if bad else 0
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
