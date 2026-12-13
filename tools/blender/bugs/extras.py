"""What a finished bug gets on top of its model (v0.1.2 bugart): python extras.py bug_hurrier [bug_bier ...] (or "all").

1. Its night glow dots: paint.glow's weights, per vertex of every level, written into assets/models/<kind>.glb as the attribute _GLOW
   (four normalised bytes; the game's loader reads it into the crowd's spare vertex slot, crowd.frag draws the dots). Run again, it replaces them.
2. Its kill sockets (B7 2.5): grip_l, grip_r at the tips of the forelimbs (scythe, shield, trowel or hook) and jaw between the jaw tips, each a
   joint and a point in that joint's frame, written into assets/models/<kind>.body.json. Kill moves hold a man there.
build.py runs this at the end of every build. It reads only the finished files, so it works the same on bugs built before it existed.
"""
import json, os, struct, sys
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import paint
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
KINDS = ["bug_hurrier", "bug_shoveller", "bug_bier", "bug_beadle", "bug_censer", "bug_porter", "bug_biter", "bug_mason", "bug_taper", "bug_guard", "bug_chrism", "bug_lych", "bug_verger", "bug_mourner", "bug_snuffer"]
SIZE = {"bug_chrism": .46, "bug_hurrier": 1.0, "bug_shoveller": 2.0, "bug_bier": 4.6, "bug_beadle": 1.6, "bug_censer": 1.4, "bug_porter": 1.0, "bug_biter": 1.0, "bug_mason": 1.0, "bug_taper": 1.45, "bug_guard": 2.0, "bug_lych": 1.3, "bug_verger": 7.6, "bug_mourner": 1.2, "bug_snuffer": 1.8}   # v0.3.3 (v033-bomber)
COMP = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}; COUNT = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}

def read(path):
    b = open(path, "rb").read(); magic, ver, total = struct.unpack("<III", b[:12]); assert magic == 0x46546C67, path
    n, t = struct.unpack("<II", b[12:20]); js = json.loads(b[20:20 + n]); o = 20 + n; m, t2 = struct.unpack("<II", b[o:o + 8]); assert t2 == 0x004E4942, path
    return js, bytearray(b[o + 8:o + 8 + m])

def array(js, bin_, i):
    a = js["accessors"][i]; v = js["bufferViews"][a["bufferView"]]; fmt, size = COMP[a["componentType"]]; k = COUNT[a["type"]]; start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    stride = v.get("byteStride", size * k)
    if stride == size * k: return np.frombuffer(bytes(bin_[start:start + a["count"] * stride]), np.dtype("<" + fmt)).reshape(a["count"], k)
    return np.stack([np.frombuffer(bytes(bin_[start + r * stride:start + r * stride + size * k]), np.dtype("<" + fmt)) for r in range(a["count"])])

def write(path, js, bin_):
    """Keeps only the buffer views some accessor uses, packed again (so a second run leaves no dead bytes)."""
    used = sorted({a["bufferView"] for a in js["accessors"]}); blob = bytearray(); views = []
    for vi in used:
        v = dict(js["bufferViews"][vi]); s = v.get("byteOffset", 0); data = bin_[s:s + v["byteLength"]]
        while len(blob) % 4: blob.append(0)
        v["byteOffset"] = len(blob); blob.extend(data); views.append(v)
    remap = {o: n for n, o in enumerate(used)}
    for a in js["accessors"]: a["bufferView"] = remap[a["bufferView"]]
    js["bufferViews"] = views
    while len(blob) % 4: blob.append(0)
    js["buffers"] = [dict(byteLength=len(blob))]; t = json.dumps(js, separators=(",", ":")).encode(); t += b" " * (-len(t) % 4)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(t) + len(blob))); f.write(struct.pack("<II", len(t), 0x4E4F534A) + t); f.write(struct.pack("<II", len(blob), 0x004E4942) + bytes(blob))

def zup(v): return np.stack([v[:, 0], -v[:, 2], v[:, 1]], 1)

def skin(js):
    """Joint names in skin order, and each joint's rest place (glTF axes)."""
    sk = js["skins"][0]; names = [js["nodes"][j]["name"] for j in sk["joints"]]; return names

def joint_places(js, bin_):
    sk = js["skins"][0]; ib = array(js, bin_, sk["inverseBindMatrices"]).reshape(-1, 4, 4); return -ib[:, 3, :3]     # identity rest turns: the bind is a plain move

def glow(kind):
    path = os.path.join(ROOT, "assets", "models", kind + ".glb"); js, bin_ = read(path); names = skin(js); S = SIZE[kind]
    tex = os.path.join(ROOT, "assets", "textures", "models", kind, "body", "Diffuse.png"); alpha = np.asarray(Image.open(tex).convert("RGBA"))[..., 3].astype(np.float32) / 255; H, W = alpha.shape
    lit = 0; total = 0
    for mesh in js["meshes"]:
        for prim in mesh["primitives"]:
            at = prim["attributes"]; at.pop("_GLOW", None); P = zup(array(js, bin_, at["POSITION"]).astype(float)); N = zup(array(js, bin_, at["NORMAL"]).astype(float))
            J = array(js, bin_, at["JOINTS_0"]); Wt = array(js, bin_, at["WEIGHTS_0"]).astype(float); main = J[np.arange(len(J)), Wt.argmax(1)]; joint = [names[j] for j in main]
            uv = array(js, bin_, at["TEXCOORD_0"]); x = np.clip((uv[:, 0] * W).astype(int), 0, W - 1); y = np.clip((uv[:, 1] * H).astype(int), 0, H - 1); shell = alpha[y, x]
            g = paint.glow(kind, P, N, joint, shell, S); data = np.clip(np.round(g * 255), 0, 255).astype(np.uint8)
            while len(bin_) % 4: bin_.append(0)
            js["bufferViews"].append(dict(buffer=0, byteOffset=len(bin_), byteLength=data.nbytes, target=34962)); bin_.extend(data.tobytes())
            js["accessors"].append(dict(bufferView=len(js["bufferViews"]) - 1, componentType=5121, normalized=True, count=len(data), type="VEC4")); at["_GLOW"] = len(js["accessors"]) - 1
            lit += int((data[:, 0] > 2).sum()); total += len(data)
    # accessors no primitive uses any more (an old _GLOW) go
    keep = sorted({i for m in js["meshes"] for p in m["primitives"] for i in list(p["attributes"].values()) + [p["indices"]]} | {s["inverseBindMatrices"] for s in js.get("skins", [])})
    remap = {o: n for n, o in enumerate(keep)}; js["accessors"] = [js["accessors"][i] for i in keep]
    for m in js["meshes"]:
        for p in m["primitives"]: p["attributes"] = {k: remap[v] for k, v in p["attributes"].items()}; p["indices"] = remap[p["indices"]]
    for s in js.get("skins", []): s["inverseBindMatrices"] = remap[s["inverseBindMatrices"]]
    write(path, js, bin_); print(f"{kind}: glow on {lit} of {total} vertices ({lit / max(total, 1):.0%})"); assert lit > 0, kind

def tip(P, J, Wt, joint, from_):
    """The point of a part farthest from where it hangs (rest pose, glTF axes)."""
    own = J[np.arange(len(J)), Wt.argmax(1)] == joint
    if not own.any(): return None
    q = P[own]; return q[np.argmax(np.linalg.norm(q - from_, axis=1))]

def sockets(kind):
    """grip_l, grip_r, jaw: written into the body file (joint and point in its frame)."""
    path = os.path.join(ROOT, "assets", "models", kind + ".glb"); js, bin_ = read(path); names = skin(js); at = joint_places(js, bin_)
    prim = js["meshes"][0]["primitives"][0]["attributes"]; P = array(js, bin_, prim["POSITION"]).astype(float); J = array(js, bin_, prim["JOINTS_0"]); Wt = array(js, bin_, prim["WEIGHTS_0"]).astype(float)
    bp = os.path.join(ROOT, "assets", "models", kind + ".body.json"); body = json.load(open(bp)); so = body.setdefault("sockets", {})
    for side in ("l", "r"):
        for j in (f"arm_{side}_c", f"arm_{side}_b", f"leg_{side}1_d"):           # the forelimb's last piece; a bug with no arms grips with its front feet
            if j in names:
                i = names.index(j); p = tip(P, J, Wt, i, at[i])
                if p is not None: so[f"grip_{side}"] = j; body[f"grip_{side}"] = [round(float(v), 4) for v in p - at[i]]; break
    jl, jr, h = (names.index(n) if n in names else -1 for n in ("jaw_l", "jaw_r", "head"))
    if h >= 0:
        tips = [tip(P, J, Wt, j, at[j]) for j in (jl, jr) if j >= 0]; tips = [t for t in tips if t is not None]
        mid = np.mean(tips, 0) if tips else at[h]; so["jaw"] = "head"; body["jaw"] = [round(float(v), 4) for v in mid - at[h]]
    missing = [s for s in ("grip_l", "grip_r", "jaw") if s not in so]; assert not missing, (kind, missing)
    open(bp, "w", newline="\n").write(json.dumps(body, indent=1)); print(f"{kind}: sockets", {k: (so[k], body[k]) for k in ("grip_l", "grip_r", "jaw")})

def run(kind): glow(kind); sockets(kind)

if __name__ == "__main__":
    for k in (KINDS if sys.argv[1:] == ["all"] else sys.argv[1:]):
        if os.path.exists(os.path.join(ROOT, "assets", "models", k + ".glb")): run(k)
        else: print(f"{k}: no model yet")
