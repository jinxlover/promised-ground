"""B11 step 1: puts a human model on the 39-joint skeleton (tools/mixamo/skeleton.json). Plain Python + numpy.

    python tools/mixamo/reskin.py HEAT.npz assets/models/soldier_rifle.glb [...]

For each file: the skin's joints, parents and inverse binds become the new skeleton's; every vertex gets new weights;
nothing else changes (positions, normals, UVs, colours, materials, levels of detail keep their bytes).
Weights:
- A rigid piece (an island of the mesh, welded by position, whose every vertex hangs wholly on one joint: plates,
  pouches, helmet, rifle, eyes) stays rigid on that joint, as suit.py made it.
- Everything else takes the base body's heat weights (HEAT.npz from tools/blender/humans/heat_weights.py) from the
  four nearest base-body points, only from the same limb the vertex hung on before (left arm, right arm, left leg,
  right leg, or the trunk and head), so an arm never pulls at the ribs and one thigh never drags the other; and only
  what hung on Head before may hang on Head (it is the gore part "head").
The file is written over itself only after the result reads back with the right joints and weights.
"""
import json, os, struct, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "blender")); sys.path.insert(0, HERE)
import export_body as E  # noqa: E402
import skeleton as S  # noqa: E402


def group(name):
    """Which limb a joint belongs to: 0 trunk and head (shoulder blades included), 1/2 left/right arm, 3/4 left/right leg, 5 the rifle."""
    if name == "Rifle": return 5
    side = 1 if name.startswith("Left") else 2 if name.startswith("Right") else 0
    if side == 0 or name.endswith("Shoulder"): return 0
    return side + (2 if any(k in name for k in ("UpLeg", "Leg", "Foot", "Toe")) else 0)


def accessor(js, binary, i):
    a, off, stride, fmt, size, n = E._view_span(js, i)
    dt = {"f": "<f4", "B": "u1", "H": "<u2", "I": "<u4", "b": "i1", "h": "<i2"}[fmt]
    raw = np.frombuffer(binary, np.uint8, count=stride * (a["count"] - 1) + size * n, offset=off)
    out = np.lib.stride_tricks.as_strided(raw, (a["count"], size * n), (stride, 1)).copy().view(dt).reshape(a["count"], n)
    if a.get("normalized"):
        out = out.astype(float) / np.iinfo(dt).max
    return out


def islands(pos, tris):
    """Island id per vertex, vertices at the same position counted as one."""
    key = np.round(pos / 1e-5).astype(np.int64)
    _, weld = np.unique(key, axis=0, return_inverse=True); weld = weld.reshape(-1)
    parent = np.arange(weld.max() + 1)

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]; x = parent[x]
        return x
    for a, b, c in weld[tris]:
        ra, rb, rc = find(a), find(b), find(c)
        parent[rb] = ra; parent[find(rc)] = ra
    roots = np.array([find(x) for x in range(len(parent))])
    return roots[weld]


def nearest_weights(pos, groups, base_v, base_w, base_group, k=4):
    out = np.zeros((len(pos), base_w.shape[1]))
    for g in np.unique(groups):
        sel = np.nonzero(groups == g)[0]; src = np.nonzero(base_group == g)[0]
        if len(src) < k: src = np.arange(len(base_v))
        bv = base_v[src]
        for c in range(0, len(sel), 2048):
            p = pos[sel[c:c + 2048]]
            d2 = (p * p).sum(1)[:, None] - 2 * p @ bv.T + (bv * bv).sum(1)[None]
            nn = np.argpartition(d2, k, axis=1)[:, :k]
            dist = np.sqrt(np.maximum(np.take_along_axis(d2, nn, 1), 0))
            f = 1.0 / (dist + 0.004) ** 2; f /= f.sum(1, keepdims=True)
            out[sel[c:c + 2048]] = np.einsum("vk,vkj->vj", f, base_w[src][nn])
    return out


def top4(W):
    j = np.argsort(-W, axis=1)[:, :4]; w = np.take_along_axis(W, j, 1)
    w[w < 0.01] = 0; w /= w.sum(1, keepdims=True)
    j[w == 0] = 0
    return j.astype(np.uint8), w.astype(np.float32)


def reskin(path, heat, out=None):
    names, parents, bind, _, _ = S.load()
    js, binary = E.read_glb(path); f = E.skin_facts(js, binary); old = f["names"]
    if old == names:
        raise SystemExit(f"{path}: already on the new skeleton")
    base_v, base_w = heat["v"], heat["w"]
    if [str(x) for x in heat["names"]] != names:
        raise SystemExit("heat weights were painted for another skeleton: run heat_weights.py again")
    base_group = np.array([group(names[j]) for j in base_w.argmax(1)])
    binary = bytearray(binary); add = []

    def append(arr, ctype, typ, extra=None):
        binary.extend(b"\0" * (-len(binary) % 4)); off = len(binary); raw = np.ascontiguousarray(arr).tobytes(); binary.extend(raw)
        js["bufferViews"].append({"buffer": 0, "byteOffset": off, "byteLength": len(raw)})
        a = {"bufferView": len(js["bufferViews"]) - 1, "componentType": ctype, "count": len(arr), "type": typ}
        a.update(extra or {}); js["accessors"].append(a); return len(js["accessors"]) - 1
    report = []
    for mesh in js["meshes"]:
        for prim in mesh["primitives"]:
            at = prim["attributes"]
            pos = accessor(js, binary, at["POSITION"]).astype(float)
            oj = accessor(js, binary, at["JOINTS_0"]).astype(int); ow = accessor(js, binary, at["WEIGHTS_0"]).astype(float)
            tris = accessor(js, binary, prim["indices"]).reshape(-1, 3).astype(int)
            dom = np.take_along_axis(oj, ow.argmax(1)[:, None], 1)[:, 0]
            single = ow.max(1) > 0.999
            isl = islands(pos, tris)
            _, isl = np.unique(isl, return_inverse=True); n = isl.max() + 1
            lo = np.full(n, 1 << 30); hi = np.full(n, -1); allone = np.ones(n, bool)
            np.minimum.at(lo, isl, dom); np.maximum.at(hi, isl, dom); np.logical_and.at(allone, isl, single)
            rigid = (allone & (lo == hi))[isl]
            groups = np.array([group(old[d]) for d in dom])
            W = nearest_weights(pos, groups, base_v, base_w, base_group)
            # Head is the gore part "head": only what hung on Head before may hang on it now (collars, the jaw, the
            # first-person legs model's neck stay with the neck)
            off = np.array([old[d] != "Head" for d in dom]); hn, nk = names.index("Head"), names.index("Neck")
            W[off, nk] += W[off, hn]; W[off, hn] = 0
            J, Wt = top4(W)
            J[rigid] = 0; Wt[rigid] = 0
            J[rigid, 0] = [names.index(old[d]) for d in dom[rigid]]; Wt[rigid, 0] = 1
            if groups.max() == 5 and not (Wt[groups == 5, 0] == 1).all():
                raise SystemExit(f"{path}: a vertex on the rifle is not rigid")
            at["JOINTS_0"] = append(J, 5121, "VEC4"); at["WEIGHTS_0"] = append(Wt, 5126, "VEC4")
            report.append(f"{mesh['name']}: {len(pos)} vertices, {int(rigid.sum())} rigid")
    ibm = np.array([np.linalg.inv(m).T.reshape(-1) for m in bind], np.float32)
    ibm_acc = append(ibm, 5126, "MAT4")
    # nodes: the 39 joints first (in skin order), then every other node as it was
    oldjoints = set(f["joints"]); others = [i for i in range(len(js["nodes"])) if i not in oldjoints]
    remap = {o: len(names) + k for k, o in enumerate(others)}
    old_hips = f["joints"][old.index("Hips")]
    nodes = []
    for k, n in enumerate(names):
        p = parents[k]; local = bind[k] if p < 0 else np.linalg.inv(bind[p]) @ bind[k]
        q = S_quat(local[:3, :3]); kids = [c for c, pp in enumerate(parents) if pp == k]
        node = {"name": n, "rotation": [float(x) for x in q], "translation": [float(x) for x in local[:3, 3]]}
        if kids: node["children"] = kids
        nodes.append(node)
    for o in others:
        node = dict(js["nodes"][o])
        if "children" in node:
            node["children"] = [0 if c == old_hips else remap[c] for c in node["children"] if c == old_hips or c in remap]
        nodes.append(node)
    for sc in js["scenes"]:
        sc["nodes"] = [remap[i] for i in sc["nodes"]]
    js["nodes"] = nodes
    js["skins"] = [{"name": js["skins"][0].get("name", "SoldierRig"), "joints": list(range(len(names))), "inverseBindMatrices": ibm_acc}]
    keep = []
    for mesh in js["meshes"]:
        for prim in mesh["primitives"]:
            keep += [x for x in list(prim["attributes"].values()) + [prim["indices"]] if x not in keep]
    keep.append(ibm_acc)
    acc, views, nb = E._compact(js, bytes(binary), keep); index = {o: i for i, o in enumerate(keep)}
    for mesh in js["meshes"]:
        for prim in mesh["primitives"]:
            prim["attributes"] = {k: index[v] for k, v in prim["attributes"].items()}; prim["indices"] = index[prim["indices"]]
    js["skins"][0]["inverseBindMatrices"] = index[ibm_acc]
    js["accessors"], js["bufferViews"], js["buffers"] = acc, views, [{"byteLength": len(nb)}]
    js["asset"]["generator"] = (js["asset"].get("generator", "") + "; B11 tools/mixamo/reskin.py").lstrip("; ")
    tmp = (out or path) + ".tmp"; E.write_glb(tmp, js, nb)
    check(tmp, names, parents, bind)
    os.replace(tmp, out or path)
    return report


def S_quat(R):
    t = np.trace(R)
    if t > 0:
        s = np.sqrt(t + 1) * 2; q = [(R[2, 1] - R[1, 2]) / s, (R[0, 2] - R[2, 0]) / s, (R[1, 0] - R[0, 1]) / s, 0.25 * s]
    elif R[0, 0] > R[1, 1] and R[0, 0] > R[2, 2]:
        s = np.sqrt(1 + R[0, 0] - R[1, 1] - R[2, 2]) * 2; q = [0.25 * s, (R[0, 1] + R[1, 0]) / s, (R[0, 2] + R[2, 0]) / s, (R[2, 1] - R[1, 2]) / s]
    elif R[1, 1] > R[2, 2]:
        s = np.sqrt(1 + R[1, 1] - R[0, 0] - R[2, 2]) * 2; q = [(R[0, 1] + R[1, 0]) / s, 0.25 * s, (R[1, 2] + R[2, 1]) / s, (R[0, 2] - R[2, 0]) / s]
    else:
        s = np.sqrt(1 + R[2, 2] - R[0, 0] - R[1, 1]) * 2; q = [(R[0, 2] + R[2, 0]) / s, (R[1, 2] + R[2, 1]) / s, 0.25 * s, (R[1, 0] - R[0, 1]) / s]
    q = np.array(q); return q / np.linalg.norm(q)


def check(path, names, parents, bind):
    """Reads the written file back: skin, node tree and weights as meant."""
    js, b = E.read_glb(path); f = E.skin_facts(js, b)
    if f["names"] != names or f["parents"] != parents:
        raise SystemExit(f"{path}: joints or parents came out wrong")
    ibm = np.array(f["ibm"]).reshape(-1, 4, 4).transpose(0, 2, 1)
    if np.abs(np.linalg.inv(ibm) - bind).max() > 1e-4:
        raise SystemExit(f"{path}: inverse binds came out wrong")
    # the node tree must give the same bind as the inverse binds
    world = {}
    for k, p in enumerate(parents):
        n = js["nodes"][k]; x, y, z, w = n["rotation"]
        R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
        m = np.eye(4); m[:3, :3] = R; m[:3, 3] = n["translation"]; world[k] = m if p < 0 else world[p] @ m
        if np.abs(world[k] - bind[k]).max() > 1e-4:
            raise SystemExit(f"{path}: node {names[k]} does not sit at its bind")
    for mesh in js["meshes"]:
        for prim in mesh["primitives"]:
            j = accessor(js, b, prim["attributes"]["JOINTS_0"]); w = accessor(js, b, prim["attributes"]["WEIGHTS_0"])
            if j.max() >= len(names) or np.abs(w.sum(1) - 1).max() > 1e-4:
                raise SystemExit(f"{path}: bad joint index or weights not adding up to one")


if __name__ == "__main__":
    heat = np.load(sys.argv[1])
    for p in sys.argv[2:]:
        print(p, reskin(p, heat))
