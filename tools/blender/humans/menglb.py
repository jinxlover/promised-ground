"""v0.1.2 humans: reading and writing our men's skinned .glb files as plain numpy arrays (no Blender), for build_gore.py and build_fp.py.

A model is {"js": the json, "lods": [[prim, ...] per LOD node in file order], "names": joint names, "ibm": (J,4,4) inverse binds (row-major, as numpy), "materials": [...]}.
A prim is {"attr": {name: array}, "idx": (T,3) int array, "material": int}. Writing keeps the nodes, skin, scene and material names; it lays the buffers out again.
"""
import copy, json, os, struct, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.dirname(HERE))
import export_body as E  # noqa: E402

DT = {5126: "<f4", 5123: "<u2", 5121: "u1", 5125: "<u4", 5120: "i1", 5122: "<i2"}
TYPE_N = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}
# How each attribute is written back (component type, normalized)
WRITE = {"POSITION": (5126, False), "NORMAL": (5126, False), "TANGENT": (5126, False), "TEXCOORD_0": (5126, False), "COLOR_0": (5123, True), "JOINTS_0": (5121, False), "WEIGHTS_0": (5126, False)}


def accessor(js, binary, i):
    a = js["accessors"][i]; bv = js["bufferViews"][a["bufferView"]]; n = TYPE_N[a["type"]]; dt = np.dtype(DT[a["componentType"]])
    off = bv.get("byteOffset", 0) + a.get("byteOffset", 0); stride = bv.get("byteStride", dt.itemsize * n)
    raw = np.frombuffer(binary, np.uint8, count=stride * (a["count"] - 1) + dt.itemsize * n, offset=off)
    out = np.lib.stride_tricks.as_strided(raw, (a["count"], dt.itemsize * n), (stride, 1)).copy().view(dt).reshape(a["count"], n)
    if a.get("normalized"): out = out.astype(np.float64) / np.iinfo(dt).max
    return out


def load(path):
    js, binary = E.read_glb(path); m = {"js": js, "path": path, "materials": copy.deepcopy(js.get("materials", []))}
    lod_nodes = [n for n in js["nodes"] if "mesh" in n]
    m["lod_names"] = [n.get("name", f"LOD{i}") for i, n in enumerate(lod_nodes)]
    m["lods"] = []
    for n in lod_nodes:
        prims = []
        for p in js["meshes"][n["mesh"]]["primitives"]:
            prims.append({"attr": {k: accessor(js, binary, v) for k, v in p["attributes"].items()}, "idx": accessor(js, binary, p["indices"]).reshape(-1, 3).astype(np.int64), "material": p.get("material", 0)})
        m["lods"].append(prims)
    if js.get("skins"):
        sk = js["skins"][0]; m["names"] = [js["nodes"][j]["name"] for j in sk["joints"]]
        m["ibm"] = accessor(js, binary, sk["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(np.float64)  # column-major in the file
    return m


def bind(m):
    """World bind matrix of every joint (row-major numpy)."""
    return np.linalg.inv(m["ibm"])


def material(m, name):
    """Index of a material by name, added when missing."""
    for i, x in enumerate(m["materials"]):
        if x.get("name") == name: return i
    m["materials"].append({"name": name}); return len(m["materials"]) - 1


def main_joint(prim):
    return prim["attr"]["JOINTS_0"][np.arange(len(prim["attr"]["WEIGHTS_0"])), np.argmax(prim["attr"]["WEIGHTS_0"], 1)].astype(np.int64)


def keep_triangles(prim, tri_mask):
    """The prim with only the masked triangles, and only the vertices they use."""
    idx = prim["idx"][tri_mask]; used = np.unique(idx); remap = np.full(len(next(iter(prim["attr"].values()))), -1, np.int64); remap[used] = np.arange(len(used))
    return {"attr": {k: v[used] for k, v in prim["attr"].items()}, "idx": remap[idx], "material": prim["material"]}


def save(m, path, generator):
    js = copy.deepcopy(m["js"]); blob = bytearray(); views, accs = [], []

    def add(arr, ctype, typ, normalized=False, target=34962, minmax=False):
        blob.extend(b"\0" * (-len(blob) % 4)); data = np.ascontiguousarray(arr).tobytes(); views.append({"buffer": 0, "byteOffset": len(blob), "byteLength": len(data), **({"target": target} if target else {})}); blob.extend(data)
        a = {"bufferView": len(views) - 1, "componentType": ctype, "count": int(arr.shape[0]), "type": typ}
        if normalized: a["normalized"] = True
        if minmax: a["min"] = [float(x) for x in arr.min(0)]; a["max"] = [float(x) for x in arr.max(0)]
        accs.append(a); return len(accs) - 1
    meshes = []
    for name, prims in zip(m["lod_names"], m["lods"]):
        out = []
        for p in prims:
            if len(p["idx"]) == 0: continue
            at = {}
            for k, v in p["attr"].items():
                ctype, norm = WRITE.get(k, (5126, False)); n = v.shape[1]; typ = {1: "SCALAR", 2: "VEC2", 3: "VEC3", 4: "VEC4"}[n]
                if norm: arr = np.clip(np.rint(np.asarray(v, np.float64) * np.iinfo(DT[ctype]).max), 0, np.iinfo(DT[ctype]).max).astype(DT[ctype])
                else: arr = np.asarray(v).astype(DT[ctype])
                at[k] = add(arr, ctype, typ, norm, minmax=(k == "POSITION"))
            big = int(p["idx"].max()) > 65535; ind = add(p["idx"].reshape(-1, 1).astype("<u4" if big else "<u2"), 5125 if big else 5123, "SCALAR", target=34963)
            out.append({"attributes": at, "indices": ind, "material": int(p["material"])})
        meshes.append({"name": name, "primitives": out})
    js["meshes"] = meshes; k = 0
    for nd in js["nodes"]:
        if "mesh" in nd: nd["mesh"] = k; k += 1
    if js.get("skins"):
        ibm = m["ibm"].transpose(0, 2, 1).reshape(-1, 16).astype("<f4"); js["skins"][0]["inverseBindMatrices"] = add(ibm, 5126, "MAT4", target=None)
    js["materials"] = m["materials"]; js["accessors"] = accs; js["bufferViews"] = views; js["buffers"] = [{"byteLength": len(blob)}]
    js["asset"] = {"version": "2.0", "generator": generator}
    tmp = path + ".tmp"; E.write_glb(tmp, js, bytes(blob)); os.replace(tmp, path)


def write_static(path, pieces, materials, generator):
    """A file of unskinned pieces, one node each (the gore pieces): pieces = [(name, {"attr", "idx", "material"}), ...]."""
    blob = bytearray(); views, accs = [], []

    def add(arr, ctype, typ, normalized=False, target=34962, minmax=False):
        blob.extend(b"\0" * (-len(blob) % 4)); data = np.ascontiguousarray(arr).tobytes(); views.append({"buffer": 0, "byteOffset": len(blob), "byteLength": len(data), **({"target": target} if target else {})}); blob.extend(data)
        a = {"bufferView": len(views) - 1, "componentType": ctype, "count": int(arr.shape[0]), "type": typ}
        if normalized: a["normalized"] = True
        if minmax: a["min"] = [float(x) for x in arr.min(0)]; a["max"] = [float(x) for x in arr.max(0)]
        accs.append(a); return len(accs) - 1
    nodes, meshes = [], []
    for name, p in pieces:
        at = {}
        for k in ("POSITION", "NORMAL", "TANGENT", "TEXCOORD_0", "COLOR_0"):
            if k not in p["attr"]: continue
            ctype, norm = WRITE[k]; v = p["attr"][k]; typ = {2: "VEC2", 3: "VEC3", 4: "VEC4"}[v.shape[1]]
            arr = np.clip(np.rint(np.asarray(v, np.float64) * 65535), 0, 65535).astype("<u2") if norm else np.asarray(v).astype("<f4")
            at[k] = add(arr, ctype, typ, norm, minmax=(k == "POSITION"))
        big = int(p["idx"].max()) > 65535; ind = add(p["idx"].reshape(-1, 1).astype("<u4" if big else "<u2"), 5125 if big else 5123, "SCALAR", target=34963)
        meshes.append({"name": name, "primitives": [{"attributes": at, "indices": ind, "material": int(p["material"])}]}); nodes.append({"name": name, "mesh": len(meshes) - 1})
    js = {"asset": {"version": "2.0", "generator": generator}, "scene": 0, "scenes": [{"nodes": list(range(len(nodes)))}], "nodes": nodes, "meshes": meshes, "materials": materials,
          "accessors": accs, "bufferViews": views, "buffers": [{"byteLength": len(blob)}]}
    tmp = path + ".tmp"; E.write_glb(tmp, js, bytes(blob)); os.replace(tmp, path)
