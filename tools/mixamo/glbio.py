# Minimal glb / wlanim readers for the B11 Mixamo tools (game conventions: column matrices,
# model space front +X, up +Y, right +Z; G = G_parent * T(rest) * R(q)).
import json, struct, math
import numpy as np

def read_glb(path):
    data = open(path, "rb").read()
    jlen, _ = struct.unpack_from("<II", data, 12)
    gj = json.loads(data[20:20 + jlen])
    blen, _ = struct.unpack_from("<II", data, 20 + jlen)
    binary = data[28 + jlen:28 + jlen + blen]
    comp = {5126: "f4", 5125: "u4", 5123: "u2", 5121: "u1"}
    width = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}
    def acc(i):
        a = gj["accessors"][i]; bv = gj["bufferViews"][a["bufferView"]]
        dt = np.dtype("<" + comp[a["componentType"]]); n = width[a["type"]]
        stride = bv.get("byteStride", dt.itemsize * n); off = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        raw = np.frombuffer(binary, dtype=np.uint8, count=stride * (a["count"] - 1) + dt.itemsize * n, offset=off)
        out = np.lib.stride_tricks.as_strided(raw, shape=(a["count"], dt.itemsize * n), strides=(stride, 1)).copy()
        out = out.view(dt).reshape(a["count"], n)
        if a.get("normalized") and dt.kind == "u":
            out = out.astype(float) / float(np.iinfo(dt).max)
        return out
    return gj, acc

def quat_to_mat(q):
    x, y, z, w = q / np.linalg.norm(q)
    return np.array([[1 - 2*(y*y + z*z), 2*(x*y - z*w), 2*(x*z + y*w)],
                     [2*(x*y + z*w), 1 - 2*(x*x + z*z), 2*(y*z - x*w)],
                     [2*(x*z - y*w), 2*(y*z + x*w), 1 - 2*(x*x + y*y)]])

def mat4(R, t):
    m = np.eye(4); m[:3, :3] = R; m[:3, 3] = t; return m

def node_world(gj):
    parents = {c: i for i, n in enumerate(gj["nodes"]) for c in n.get("children", [])}
    world = {}
    def local(n):
        if "matrix" in n: return np.array(n["matrix"]).reshape(4, 4).T
        R = quat_to_mat(np.array(n.get("rotation", [0, 0, 0, 1]), float)) @ np.diag(n.get("scale", [1, 1, 1]))
        return mat4(R, n.get("translation", [0, 0, 0]))
    def get(i):
        if i not in world:
            m = local(gj["nodes"][i]); world[i] = get(parents[i]) @ m if i in parents else m
        return world[i]
    for i in range(len(gj["nodes"])): get(i)
    return world, parents

class Glb:
    def __init__(self, path):
        gj, acc = read_glb(path)
        self.gj = gj
        skin = gj["skins"][0]; jn = skin["joints"]
        self.names = [gj["nodes"][j]["name"] for j in jn]
        world, parents = node_world(gj)
        jpos = {n: k for k, n in enumerate(jn)}
        self.parents = [jpos.get(parents.get(j, -1), -1) for j in jn]
        self.IBM = np.array([m.reshape(4, 4).T for m in acc(skin["inverseBindMatrices"]).astype(float)])
        self.Bind = np.linalg.inv(self.IBM)
        self.rest_local_t = np.array([(np.linalg.inv(self.Bind[p]) @ self.Bind[k])[:3, 3] if p >= 0 else self.Bind[k][:3, 3]
                                      for k, p in enumerate(self.parents)])
        self.ix = {n: k for k, n in enumerate(self.names)}
        pos, jo, we, idx, col, mats = [], [], [], [], [], []
        base = 0
        for m in gj["meshes"]:
            for p in m["primitives"]:
                a = p["attributes"]
                P = acc(a["POSITION"]).astype(float)
                pos.append(P); jo.append(acc(a["JOINTS_0"]).astype(int)); we.append(acc(a["WEIGHTS_0"]).astype(float))
                idx.append(acc(p["indices"]).reshape(-1, 3).astype(int) + base)
                mat = gj["materials"][p["material"]] if "material" in p else {}
                bc = mat.get("pbrMetallicRoughness", {}).get("baseColorFactor", [0.6, 0.6, 0.6, 1])
                if "COLOR_0" in a:
                    c = acc(a["COLOR_0"]).astype(float)[:, :3]
                    c = c * np.array(bc[:3])
                else:
                    c = np.tile(np.array(bc[:3]), (len(P), 1))
                col.append(c); mats.append((mat.get("name"), bc, "COLOR_0" in a, len(P)))
                base += len(P)
        self.pos = np.concatenate(pos); self.joints = np.concatenate(jo); self.weights = np.concatenate(we)
        self.weights /= self.weights.sum(1, keepdims=True)
        self.tris = np.concatenate(idx); self.col = np.concatenate(col); self.mats = mats
        dom = self.joints[np.arange(len(self.pos)), np.argmax(self.weights, 1)]
        self.dom = dom

    def skin(self, S):
        vh = np.concatenate([self.pos, np.ones((len(self.pos), 1))], 1)
        out = np.zeros((len(self.pos), 3))
        for k in range(4):
            out += self.weights[:, k:k+1] * np.einsum("vab,vb->va", S[self.joints[:, k]][:, :3, :], vh)
        return out

def read_wlanim(path):
    data = open(path, "rb").read()
    assert data[:4] == b"WLAN"
    _, J, N, fps, flags = struct.unpack_from("<IIIfI", data, 4)
    at, names, parents = 24, [], []
    for _ in range(J):
        n = data[at]; at += 1
        names.append(data[at:at + n].decode()); at += n
        parents.append(struct.unpack_from("<i", data, at)[0]); at += 4
    arr = np.frombuffer(data, dtype="<f4", offset=at).reshape(N, 3 + 4 * J).astype(float)
    return names, parents, fps, bool(flags & 1), arr[:, :3], arr[:, 3:].reshape(N, J, 4)

def decode(root, quats, glb):
    """-> world matrices G (N,J,4,4) in model space, as the game's Pose.ModelMatrices."""
    N, J = quats.shape[:2]
    G = np.zeros((N, J, 4, 4))
    for t in range(N):
        for k, p in enumerate(glb.parents):
            m = mat4(quat_to_mat(quats[t, k]), root[t] if p < 0 else glb.rest_local_t[k])
            G[t, k] = m if p < 0 else G[t, p] @ m
    return G
