"""Build 5 (fp W1; V 5c, the owner's answer 9: first person has arms AND legs). A man's first-person models, cut from his own model (our own soldier: suit.py's
body, gun, stock and sleeve; never another game's files), on the shipped skeleton byte for byte so his own clips play on them:

    <kind>.fp.glb    his arms and rifle alone, as the eye sees them (Crowd/HeldView.cs draws it in its own lens), the sleeves closed where they were cut
    <kind>.legs.glb  his body without its head, the collar closed, for looking down at his own legs and body (Crowd/CrowdPart.cs, the legs view)

Each gets a copy of <kind>.body.json (the same acts, parts and paint: the game plays <kind>'s clips and wears <kind>'s textures, CrowdKind.ViewOf). The part of a triangle is the
game's own rule (CrowdLod.Pack, CrowdLod.SeamPart): a seam triangle goes with the limb. All levels of detail point at the one cut mesh (it is only ever seen up close).

Models (any Python 3 with numpy, a second or two):
    python tools/blender/humans/build_fp.py [--kinds soldier_rifle] [--out assets/models]
Stills from the eye for the owner (Blender, CPU, a few minutes; ART: never called approved):
    E:/Blender/4.2/blender.exe -b --factory-startup --python tools/blender/humans/build_fp.py -- --render --models assets/models --out E:/Dirtside-data/build5-prep/fp-renders
"""
import copy, json, math, os, struct, sys

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.dirname(HERE)); sys.path.insert(0, HERE)
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
import export_body as E  # noqa: E402

ARMS = ("rifle", "arm_l", "arm_r")
# The first-person arms are the forearms, hands and rifle: the upper arms and their shoulder plates would sit in the eye's face (the sprint lifts them into view), so they are cut at the elbow.
HANDS = tuple(f"{s}{b}" for s in ("Left", "Right") for b in ("ForeArm", "ForeArmTwist", "Hand", "HandThumb1", "HandThumb2", "HandIndex1", "HandIndex2", "HandMiddle1", "HandMiddle2")) + ("Rifle",)  # B11: 39 joints
# Iron sights for the eye (the crowd's rifle has a solid block at the back and a post no taller than it, so down the sights nothing lines up): a taller front post near the muzzle
# and two ears at the back with a gap between them, plain boxes on the Rifle joint, in its own frame (Y along the barrel, +Z up, X across), metres: (middle, size).
SIGHTS = [((0, 0.60, 0.072), (0.006, 0.012, 0.074)), ((-0.012, -0.03, 0.094), (0.008, 0.016, 0.03)), ((0.012, -0.03, 0.094), (0.008, 0.016, 0.03))]


def args():
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    get = lambda f, d: a[a.index(f) + 1] if f in a else d  # noqa: E731
    return a, get


# ---------------------------------------------------------------------------------------------------------------- models

def read(js, binary, acc):
    import numpy as np
    a = js["accessors"][acc]; dt = {5126: "<f4", 5123: "<u2", 5121: "u1", 5125: "<u4"}[a["componentType"]]
    return np.array(E.read_accessor(js, binary, acc), dtype=dt).reshape(a["count"], -1)


def seam_part(a, b, c):
    """CrowdLod.SeamPart: a limb before the body (255); between two limbs the one most corners hang on, the lower bit on a tie."""
    if a != 255 and (a == b or a == c): return a
    if b != 255 and b == c: return b
    best = 255
    for p in (a, b, c):
        if p != 255 and p < best: best = p
    return best


def boxes(A, tris, ibm, rifle, pick):
    """Adds the SIGHTS boxes on the Rifle joint, each corner wearing the paint and texture place of vertex `pick` (dark metal of the gun), flat-shaded."""
    import numpy as np
    bind = np.linalg.inv(ibm[rifle]); faces = [((0, 0, -1), (0, 1, 3, 2)), ((0, 0, 1), (4, 6, 7, 5)), ((0, -1, 0), (0, 4, 5, 1)), ((0, 1, 0), (2, 3, 7, 6)), ((-1, 0, 0), (0, 2, 6, 4)), ((1, 0, 0), (1, 5, 7, 3))]
    for mid, size in SIGHTS:
        corners = [np.array(mid) + np.array(size) / 2 * np.array([(c & 1) * 2 - 1, (c >> 1 & 1) * 2 - 1, (c >> 2 & 1) * 2 - 1]) for c in range(8)]
        for normal, quad in faces:
            base = len(A["POSITION"]); n = bind[:3, :3] @ np.array(normal, float); n /= np.linalg.norm(n)
            for c in quad:
                for k in A: A[k].append(copy.copy(A[k][pick]))
                A["POSITION"][-1] = (bind @ np.append(corners[c], 1))[:3].astype(np.float32); A["NORMAL"][-1] = n.astype(np.float32)
                A["JOINTS_0"][-1] = np.array([rifle, 0, 0, 0], A["JOINTS_0"][-1].dtype); A["WEIGHTS_0"][-1] = np.array([1, 0, 0, 0], np.float32)
            tris += [[base, base + 1, base + 2], [base, base + 2, base + 3]]


def cut(kind, models, keep, name, sights=False, joints_kept=None, below=None):
    """The triangles of <kind>'s best level whose part `keep` says yes to, with every hole the cut made closed by a fan. `below`: and only those wholly below this height (bind, m)."""
    import numpy as np
    js, binary = E.read_glb(os.path.join(models, kind + ".glb")); body = json.load(open(os.path.join(models, kind + ".body.json")))
    joints = [js["nodes"][j]["name"] for j in js["skins"][0]["joints"]]; part_names = [p["name"] for p in body["parts"]]
    part_of_joint = np.full(len(joints), 255, np.int64)
    for bit, p in enumerate(body["parts"]):
        for j in p["joints"]: part_of_joint[joints.index(j)] = bit
    lod0 = next(n for n in js["nodes"] if n.get("name") == "LOD0"); prim = js["meshes"][lod0["mesh"]]["primitives"][0]; at = prim["attributes"]
    A = {k: read(js, binary, v) for k, v in at.items()}; idx = read(js, binary, prim["indices"]).reshape(-1, 3).astype(np.int64)
    part = part_of_joint[A["JOINTS_0"][np.arange(len(A["WEIGHTS_0"])), np.argmax(A["WEIGHTS_0"], 1)]]
    tri_part = np.array([seam_part(*part[t]) for t in idx]); kept = idx[np.array([keep(part_names[p] if p != 255 else "body") for p in tri_part])]
    if below is not None: kept = kept[(A["POSITION"][kept][:, :, 1] <= below).all(1)]
    if joints_kept is not None:  # and of those, only triangles with two or more corners on these joints (the cut runs on the far side of them)
        on = np.isin(A["JOINTS_0"][np.arange(len(A["WEIGHTS_0"])), np.argmax(A["WEIGHTS_0"], 1)], [joints.index(j) for j in joints_kept]); kept = kept[on[kept].sum(1) >= 2]
    # The holes the cut made: edges (by place, as seams split vertices) that two triangles shared before and one shares now.
    key = {}; pos = A["POSITION"]
    for v in range(len(pos)): key.setdefault(tuple(np.round(pos[v], 5)), v)
    who = np.array([key[tuple(np.round(p, 5))] for p in pos])
    def edges(tris):
        count = {}
        for t in tris:
            for i in range(3):
                a, b = who[t[i]], who[t[(i + 1) % 3]]; count.setdefault((min(a, b), max(a, b)), []).append((t[i], t[(i + 1) % 3]))
        return count
    before, now = edges(idx), edges(kept); open_ = [now[e][0] for e in now if len(now[e]) == 1 and len(before.get(e, [])) == 2]
    nxt = {}
    for a, b in open_: nxt[who[a]] = (a, b)
    loops, seen = [], set()
    for a, b in open_:
        if who[a] in seen: continue
        loop, s = [], who[a]
        while s in nxt and s not in seen:
            seen.add(s); e = nxt[s]; loop.append(e); s = who[e[1]]
        if len(loop) >= 3: loops.append(loop)
    new = {k: [v for v in A[k]] for k in A}; tris = [list(t) for t in kept]
    for loop in loops:
        ring = np.array([pos[a] for a, _ in loop]); mid = ring.mean(0); near = min(loop, key=lambda e: np.linalg.norm(pos[e[0]] - mid))[0]
        n = np.zeros(3)
        for (a, b) in loop: n += np.cross(pos[a] - mid, pos[b] - mid)
        n = n / (np.linalg.norm(n) or 1); c = len(new["POSITION"])
        for k in new: new[k].append(copy.copy(A[k][near]))
        new["POSITION"][c] = mid.astype(np.float32); new["NORMAL"][c] = (-n).astype(np.float32)  # the cap faces out of the hole
        for a, b in loop: tris.append([b, a, c])  # the boundary runs a->b in the kept triangle: the cap turns the other way
    if sights:
        rifle = joints.index("Rifle"); a = js["accessors"][js["skins"][0]["inverseBindMatrices"]]; _, off, *_ = E._view_span(js, js["skins"][0]["inverseBindMatrices"])
        ibm = np.frombuffer(binary, "<f4", count=a["count"] * 16, offset=off).reshape(-1, 4, 4).transpose(0, 2, 1); gun = np.where(A["JOINTS_0"][np.arange(len(pos)), np.argmax(A["WEIGHTS_0"], 1)] == rifle)[0]
        top = gun[np.argmax(pos[gun] @ (ibm[rifle][2, :3]))]; boxes(new, tris, ibm, rifle, top)  # the gun's highest vertex: its dark metal
    out = {k: np.array(v) for k, v in new.items()}; tris = np.array(tris, np.int64)
    used = np.unique(tris); remap = np.full(len(out["POSITION"]), -1, np.int64); remap[used] = np.arange(len(used))  # only the vertices still used
    out = {k: v[used] for k, v in out.items()}; tris = remap[tris].astype(np.uint32)
    print(f"{name}: {len(kept)} of {len(idx)} triangles kept, {len(loops)} holes closed ({sum(len(l) for l in loops)} edges), {len(out['POSITION'])} vertices")
    return js, binary, prim, out, tris, body


def write(models_in, out_dir, kind, ending, js, binary, prim, A, tris, body):
    import numpy as np
    blob = bytearray(); views, accs = [], []
    def add(arr, ctype, typ, normalized=False, target=34962, minmax=False):
        blob.extend(b"\0" * (-len(blob) % 4)); data = np.ascontiguousarray(arr).tobytes(); views.append({"buffer": 0, "byteOffset": len(blob), "byteLength": len(data), **({"target": target} if target else {})}); blob.extend(data)
        a = {"bufferView": len(views) - 1, "componentType": ctype, "count": int(arr.shape[0]), "type": typ}
        if normalized: a["normalized"] = True
        if minmax: a["min"] = [float(x) for x in arr.min(0)]; a["max"] = [float(x) for x in arr.max(0)]
        accs.append(a); return len(accs) - 1
    at = {"POSITION": add(A["POSITION"].astype("<f4"), 5126, "VEC3", minmax=True), "NORMAL": add(A["NORMAL"].astype("<f4"), 5126, "VEC3"), "TEXCOORD_0": add(A["TEXCOORD_0"].astype("<f4"), 5126, "VEC2"),
          "TANGENT": add(A["TANGENT"].astype("<f4"), 5126, "VEC4"), "COLOR_0": add(A["COLOR_0"].astype("<u2"), 5123, "VEC4", normalized=True), "JOINTS_0": add(A["JOINTS_0"].astype("u1"), 5121, "VEC4"),
          "WEIGHTS_0": add(A["WEIGHTS_0"].astype("<f4"), 5126, "VEC4")}
    big = len(A["POSITION"]) > 65535; ind = add(tris.reshape(-1, 1).astype("<u4" if big else "<u2"), 5125 if big else 5123, "SCALAR", target=34963)
    ia = js["accessors"][js["skins"][0]["inverseBindMatrices"]]; a, off, stride, fmt, size, n = E._view_span(js, js["skins"][0]["inverseBindMatrices"])
    ibm = np.frombuffer(binary, "<f4", count=a["count"] * 16, offset=off).reshape(-1, 16); ibm_acc = add(ibm, 5126, "MAT4", target=None)
    out = copy.deepcopy(js); out["meshes"] = [{"name": "LOD0", "primitives": [{"attributes": at, "indices": ind, "material": prim.get("material", 0)}]}]
    for nd in out["nodes"]:
        if "mesh" in nd: nd["mesh"] = 0  # every level is the one cut mesh: it is only seen up close
    out["skins"][0]["inverseBindMatrices"] = ibm_acc; out["accessors"] = accs; out["bufferViews"] = views; out["buffers"] = [{"byteLength": len(blob)}]
    out["asset"] = {"version": "2.0", "generator": "Dirtside build_fp.py"}
    os.makedirs(out_dir, exist_ok=True); path = os.path.join(out_dir, f"{kind}{ending}.glb"); E.write_glb(path, out, bytes(blob))
    b = copy.deepcopy(body); b["_"] = (f"Build 5 (fp W1): {kind}'s " + ("arms and rifle as the eye sees them" if ending == ".fp" else "body below the eye, without its head") +
                                       f", cut by tools/blender/humans/build_fp.py. It plays {kind}'s clips and wears {kind}'s textures (CrowdKind.ViewOf); keep it the same as {kind}.body.json.")
    json.dump(b, open(os.path.join(out_dir, f"{kind}{ending}.body.json"), "w"), indent=1)
    print("wrote", path)


# v0.1.2 humans (B4 stand-in 12, B16 4.2): first person for every kind of soldier that can be driven. Name: (the body his arms are cut from, what he holds on the Rifle joint).
# Lasers keep their own textures (own.<set>@<weapon>, MeshPass.OwnSetFolder); the flamer's flamer is on his body already; the launcher shoulders his tube (placed as
# CrowdPart places it: TubeBack behind the Rifle joint; v0.1.6: his tube clips lay it on his shoulder). Workers can't be driven (BattleSim.Steer CanSteer), so they have none.
# v0.1.5 (fp): every laser held in first person is its first-person variant (build_lasers.py <name>_fp: iron sights on one line, rounded edges).
# v0.1.5 (fp, round 12): the flamer holds his own first-person flamer and the launcher his first-person tube (build_lasers.py tube_fp, flamer_fp), each in its own baked sets:
# the tube wore plain library paints and the flamer's flamer his body sheet's black iron. The flamer's crowd flamer is cut from his first-person arms.
FP = {"soldier_rifle": ("soldier_rifle", "weapon_laser_rifle_fp"), "soldier_gunner": ("soldier_gunner", "weapon_laser_gun_fp"), "soldier_flame": ("soldier_flame", "weapon_flamer_fp"),
      "soldier_sergeant": ("soldier_sergeant", "weapon_laser_pistol_fp"), "soldier_officer": ("soldier_officer", "weapon_laser_pistol_fp"), "soldier_marksman": ("soldier_rifle", "weapon_laser_marksman_fp"),
      "soldier_shortgun": ("soldier_rifle", "weapon_laser_shortgun_fp"), "soldier_launcher": ("soldier_rifle", "weapon_tube_fp")}
LEGS = ["soldier_rifle", "soldier_gunner", "soldier_flame", "soldier_sergeant", "soldier_officer"]
# v0.1.5 (v015-fp): his body below the eye ends at the top of his helmet (bind height, m): the sergeant's number board stands above it on its staff and, when he leans
# to reload or out of a window, came over his head into the eye's view (V015FirstPersonTests). The staff stays on his back.
LEGS_TOP = 1.9
TUBE_BACK = 0.10  # CrowdPart TubeBack, mixamo_clips.TUBE_BACK (v0.1.6 fp: the tube clips lay it on his shoulder; the old lift is gone)
TUBE_HELD = {"Aim": "tube_aim", "Fire": "tube_fire", "Reload": "tube_reload", "Run": "tube_run"}  # v0.1.6 (fp): the launcher's held view plays his tube clips (CrowdSource.Held)
TUBES = ("held_tube", "weapon_tube_fp")  # placed as CrowdPart places the launcher's tube


# v0.1.8 (fp, round 15 r6_reload: "rifle reload has no magazine change"): each first-person laser's cell, as build_lasers.py's cartridge() lays it under the box (y0, y1, depth,
# half, tilt; keep in step with its calls there). held() parts its triangles from the weapon's: a part of their own ("cell", hidden while it is out) and a copy in the right
# hand (seen only while it is out), so the reload shows the hand pulling the cell, carrying it down to the belt and striking a fresh one home (Crowd/HeldView.cs CellOut).
CELLS = {"weapon_laser_rifle_fp": (0.062, 0.156, 0.150, 0.021, 12.0), "weapon_laser_gun_fp": (0.040, 0.170, 0.150, 0.030, 12.0), "weapon_laser_marksman_fp": (0.062, 0.156, 0.110, 0.021, 12.0),
         "weapon_laser_shortgun_fp": (0.050, 0.150, 0.120, 0.025, 12.0), "weapon_laser_pistol_fp": (0.075, 0.125, 0.110, 0.018, 0.0)}
CELL_STRIKE = 0.645  # share of the reload clip where the hand strikes the cell home (fp_clips.HAND; steer.json held.cellIn): the hand's cell is laid as it sits then


def cell_mask(pos, idx, spec):
    """Which triangles of one primitive are the cell: whole islands (points welded by place) lying inside the cell's tilted box, in the weapon's own frame."""
    import numpy as np
    y0, y1, depth, half, tilt = spec; t = idx.reshape(-1, 3).astype(np.int64)
    key = np.round(pos / 1e-5).astype(np.int64); _, weld = np.unique(key, axis=0, return_inverse=True); weld = weld.reshape(-1)
    root = np.arange(weld.max() + 1)
    def find(a):
        while root[a] != a: root[a] = root[root[a]]; a = root[a]
        return a
    for a, b, c in weld[t]:
        ra, rb, rc = find(a), find(b), find(c); root[rb] = ra; root[find(rc)] = ra
    island = np.array([find(i) for i in range(len(root))])[weld]
    a = math.radians(tilt); pivot = np.array([0, (y0 + y1) / 2, -0.03]); q = pos - pivot; c_, s_ = math.cos(a), math.sin(a)
    q = np.c_[q[:, 0], c_ * q[:, 1] + s_ * q[:, 2], -s_ * q[:, 1] + c_ * q[:, 2]] + pivot  # undo the tilt about X
    inside = (np.abs(q[:, 0]) <= half + 0.0045) & (q[:, 1] >= y0 - 0.012) & (q[:, 1] <= y1 + 0.012) & (q[:, 2] >= -0.03 - depth - 0.0075) & (q[:, 2] <= -0.026)
    bad = np.unique(island[~inside]); return ~np.isin(island[t[:, 0]], bad)


def hand_of_cell(clip_body, names, ibm):
    """The 4x4 that takes a point on the Rifle joint (its bind space) to the same place on the RightHand joint (its bind space) as the hand holds the cell when it strikes it
    home in the first-person reload clip; None when the body has no such clip."""
    import numpy as np
    import fp_clips as FC
    path = os.path.join(ROOT, "assets", "anim", f"{clip_body}_fp_reload.wlanim")
    if not os.path.exists(path): return None
    _, cn, frames = FC.read(path); sk, parent, rest = FC.skeleton(clip_body); f = frames[int(round(CELL_STRIKE * (len(frames) - 1)))]
    R = [FC.q2m(f[3 + 4 * cn.index(n):7 + 4 * cn.index(n)]) for n in sk]; Gw = FC.fk(sk, parent, rest, f[:3].astype(float), R)
    rifle, hand = sk.index("Rifle"), sk.index("RightHand"); assert sk == list(names), clip_body
    return np.linalg.inv(ibm[hand]) @ np.linalg.inv(Gw[hand]) @ Gw[rifle] @ ibm[rifle]


def compact(attr, idx):
    """Only the points <idx> uses, and <idx> renumbered onto them (v0.1.8 review: a split primitive's pieces each carried every point of the whole, and CrowdLod.Pack packs
    every point it is given, so the fp models grew nearly threefold)."""
    import numpy as np
    idx = np.asarray(idx, np.int64); used, new = np.unique(idx, return_inverse=True)
    return {k: np.asarray(v)[used] for k, v in attr.items()}, new.reshape(-1).astype(np.int64)


def held(models, name, A, tris, ibm, rifle, cell_hand=None):
    """The weapon's primitives on the Rifle joint, in the body's bind space: [(attributes, triangles, material dict, "" / "cell" / "hand")]. v0.1.8: a laser's cell (CELLS) is its own
    primitive ("cell"), and with <cell_hand> (hand_of_cell) a copy of it on the RightHand joint ("hand")."""
    import numpy as np
    sys.path.insert(0, HERE); import menglb as G
    w = G.load(os.path.join(models, name + ".glb")); B = np.linalg.inv(ibm[rifle]); out = []
    shift = np.array([0, -TUBE_BACK, 0.0]) if name in TUBES else np.zeros(3)
    for p in w["lods"][0]:
        a = p["attr"]; n = len(a["POSITION"]); pos = (B[:3, :3] @ (a["POSITION"] + shift).T).T + B[:3, 3]
        nor = (B[:3, :3] @ a["NORMAL"].T).T; tan = a.get("TANGENT"); tan = np.c_[(B[:3, :3] @ tan[:, :3].T).T, tan[:, 3]] if tan is not None else np.tile([1, 0, 0, 1.0], (n, 1))
        uv = a.get("TEXCOORD_0", np.zeros((n, 2)))
        mat = copy.deepcopy(w["materials"][p["material"]]); nm = mat.get("name", "")
        if nm.startswith("own."): mat["name"] = f"{nm}@{name}"
        attr = {"POSITION": pos.astype(np.float32), "NORMAL": nor.astype(np.float32), "TEXCOORD_0": uv.astype(np.float32), "TANGENT": tan.astype(np.float32),
                "COLOR_0": np.tile([0, 0, 1, 1.0], (n, 1)), "JOINTS_0": np.tile(np.array([rifle, 0, 0, 0], np.uint8), (n, 1)), "WEIGHTS_0": np.tile([1, 0, 0, 0.0], (n, 1)).astype(np.float32)}
        if name not in CELLS: out.append((attr, p["idx"], mat, "")); continue
        mask = cell_mask(np.asarray(a["POSITION"], float), np.asarray(p["idx"]), CELLS[name]); t = np.asarray(p["idx"]).reshape(-1, 3)
        if (~mask).any(): out.append((*compact(attr, t[~mask]), mat, ""))
        if not mask.any(): continue
        out.append((*compact(attr, t[mask]), copy.deepcopy(mat), "cell"))
        if cell_hand is not None:  # the fresh cell in his right hand: the same triangles, laid on the hand as it holds the cell at the strike
            M, hand_joint = cell_hand; ha = dict(attr); ha["POSITION"] = ((M[:3, :3] @ attr["POSITION"].T.astype(float)).T + M[:3, 3]).astype(np.float32)
            ha["NORMAL"] = (M[:3, :3] @ attr["NORMAL"].T.astype(float)).T.astype(np.float32); ha["TANGENT"] = np.c_[(M[:3, :3] @ attr["TANGENT"][:, :3].T.astype(float)).T, attr["TANGENT"][:, 3]].astype(np.float32)
            ha["JOINTS_0"] = np.tile(np.array([hand_joint, 0, 0, 0], np.uint8), (n, 1)); out.append((*compact(ha, t[mask]), copy.deepcopy(mat), "hand"))
    return out


def build(kinds, models_in, out_dir):
    import numpy as np
    sys.path.insert(0, HERE); import menglb as G
    for kind in kinds:
        src, weapon = FP.get(kind, (kind, None)); js, binary, prim, A, tris, body = cut(src, models_in, lambda p: p in ARMS, kind + ".fp", sights=weapon is None and kind != "soldier_flame", joints_kept=HANDS)
        m = G.load(os.path.join(models_in, src + ".glb")); rifle = m["names"].index("Rifle"); keep = ~(A["TEXCOORD_0"][tris.astype(np.int64)][:, :, 0] < -.5).any(1)  # no stump caps
        # v0.1.5 (fp): his crowd forearms and mitten hands go; the first-person ones (fp_hands.py: a padded sleeve and cuff, a palm, a thumb and four fingers on his own finger
        # joints) take their place, in his own textures. What else was cut stays (a flamer's flamer, the plain sights of a man with no laser).
        import fp_hands as H
        names = m["names"]; main = A["JOINTS_0"][np.arange(len(A["JOINTS_0"])), np.argmax(A["WEIGHTS_0"], 1)]; old_arm = np.isin(main, [names.index(n) for n in H.ARM_JOINTS])
        keep &= ~old_arm[tris.astype(np.int64)].any(1)
        if weapon: keep &= ~(main == m["names"].index("Rifle"))[tris.astype(np.int64)].any(1)  # v0.1.5 (fp, round 12): his own crowd weapon goes (the flamer's): he holds the first-person one
        import fp_grip as GR
        held_hands = None
        grip = GR.GRIP_OF.get(weapon) or {"soldier_flame": "flamer", "soldier_launcher": "tube"}.get(kind)  # v0.1.5 (fp): the flamer's and the launcher's hands on their own grips too
        if grip:  # v0.1.5 (fp): hands made round this weapon's grip and fore-end in the aim clip's first frame
            clip_body = {"soldier_officer": "soldier_sergeant"}.get(src, src); clip = TUBE_HELD["Aim"] if grip == "tube" else json.load(open(os.path.join(models_in, src + ".body.json")))["acts"]["Aim"]["clip"]
            shift = np.zeros(3)  # v0.1.6 (fp): fp_grip's tube grips are in the Rifle joint's frame already (the old bind-space lift is gone)
            if weapon:  # the weapon in its own frame on the Rifle joint, as held() places it, for the hands' contact shading
                wg = G.load(os.path.join(models_in, weapon + ".glb")); sh0 = np.array([0, -TUBE_BACK, 0.0]) if weapon in TUBES else np.zeros(3); wp, wt = [], []
                for q in wg["lods"][0]: wt.append(q["idx"].reshape(-1, 3).astype(np.int64) + sum(len(x) for x in wp)); wp.append(q["attr"]["POSITION"] + sh0)
                wgeo = (np.vstack(wp), np.vstack(wt))
            else:  # the flamer's flamer: his own triangles on the Rifle joint
                own = A["JOINTS_0"][np.arange(len(A["JOINTS_0"])), np.argmax(A["WEIGHTS_0"], 1)] == rifle; tt = tris.astype(np.int64).reshape(-1, 3); tt = tt[own[tt].all(1)]
                wgeo = ((m["ibm"][rifle][:3, :3] @ A["POSITION"].T).T + m["ibm"][rifle][:3, 3], tt)
            held_hands = GR.build(names, m["ibm"], GR.aim_pose(m, os.path.join(ROOT, "assets", "anim", f"{clip_body}_{clip}.wlanim")), rifle, grip, shift, wgeo)
        src_prim = m["lods"][0][0]; new_attr, new_tris, skin_tris = H.arms(src_prim["attr"], src_prim["idx"].astype(np.int64), names, m["ibm"], held_hands, sheet=kind != "soldier_flame")  # the flamer wears gloves (suit.py): his own sheet
        # v0.1.5 (fp): COLOR_0 stays 0..1 (cast to the cut body's whole numbers, any share below 1 became 0: a shaded point would have lost its occlusion and wear).
        # menglb.save scales a normalized attribute from 0..1 itself: COLOR_0 goes in as 0..1 (the cut body's whole numbers divided down).
        unit = lambda k, v: np.asarray(v, float) / np.iinfo(A[k].dtype).max if k == "COLOR_0" and np.issubdtype(np.asarray(v).dtype, np.integer) else v  # noqa: E731
        new = {k: np.clip(np.asarray(new_attr[k], float), 0, 1) if k == "COLOR_0" else np.asarray(new_attr[k]).astype(A[k].dtype) for k in A}
        prims = [{"attr": {k: unit(k, v) for k, v in A.items()}, "idx": tris.astype(np.int64)[keep], "material": 0}, {"attr": new, "idx": new_tris, "material": 0}]
        m["materials"] = [copy.deepcopy(m["materials"][0])]
        if len(skin_tris):  # v0.1.5 (fp): the bare hands' own skin sheet (fp_skin.py), assets/textures/models/fp_hands/skin
            skin_mat = copy.deepcopy(m["materials"][0]); skin_mat["name"] = "own.skin@fp_hands"; m["materials"].append(skin_mat); prims.append({"attr": new, "idx": skin_tris, "material": len(m["materials"]) - 1})
        if weapon:
            cell_hand = hand_of_cell({"soldier_officer": "soldier_sergeant"}.get(src, src), names, m["ibm"]) if weapon in CELLS else None; cells = {"cell": [], "hand": []}
            for attr, idx, mat, piece in held(models_in, weapon, A, tris, m["ibm"], rifle, None if cell_hand is None else (cell_hand, names.index("RightHand"))):
                m["materials"].append(mat); prims.append({"attr": attr, "idx": idx, "material": len(m["materials"]) - 1})
                if piece: cells[piece].append(len(m["materials"]) - 1)
            if cells["cell"]:  # v0.1.8 (fp): the cell's own part, by material (CrowdSource.PartMaterials): hidden while out of the weapon; the hand's copy seen only then
                body = copy.deepcopy(body); body["parts"] = list(body["parts"]) + [{"name": "cell", "joints": [], "materials": cells["cell"], "shows": cells["hand"]}]
            spec = os.path.join(models_in, weapon + ".weapon.json")
            if os.path.exists(spec):
                pts = json.load(open(spec))["points"]; body = copy.deepcopy(body); back = TUBE_BACK if weapon in TUBES else 0.0  # the tube's points on the Rifle joint
                body["muzzle"] = [pts["muzzle"][0], pts["muzzle"][1] - back, pts["muzzle"][2]]
                for k in ("sight", "sight_front"):  # v0.1.5 (fp): its own iron sights, which HeldView lines up with the eye
                    if k in pts: body[k] = [pts[k][0], pts[k][1] - back, pts[k][2]]; body.setdefault("sockets", {})[k] = "Rifle"
            elif weapon == "held_tube": body = copy.deepcopy(body); body["muzzle"] = [0, 0.75 - TUBE_BACK, 0.0]
            if grip == "tube": body = copy.deepcopy(body); body["held"] = dict(TUBE_HELD)  # v0.1.6 (fp): the tube on his shoulder in the held view too
        clips_of = {"soldier_officer": "soldier_sergeant"}.get(src, src)
        if grip and grip != "tube" and os.path.exists(os.path.join(ROOT, "assets", "anim", f"{clips_of}_fp_reload.wlanim")):  # v0.1.5 (fp): his reload as the eye sees it (fp_clips.py)
            body = copy.deepcopy(body); body["acts"]["Reload"] = dict(body["acts"]["Reload"], clip="fp_reload")
        if grip == "pistol":  # v0.1.8 (fp, round 15 s4/o4_sprint): the sergeant's run clip pumps his free left arm and swings the gun in one hand, so in the eye the left hand's
            # closed grip hung open in the air (a finger bent back) and the gun's grip ran through the right hand. Sprinting, he keeps both hands where the aim has them; the held
            # view's sprint turn and tilt (steer.json held.sprintTurn, sprintTilt) carry the gun low and across. The officer plays the sergeant's clips.
            # v0.1.8 round 2: by a flag, not by swapping the Run act's clip (that dropped a clip from his list, and CrowdPart.View refused the file): HeldRig plays the aim clip.
            body = copy.deepcopy(body); body["sprintOnAim"] = True
        m["lods"] = [prims for _ in m["lods"]]; path = os.path.join(out_dir, kind + ".fp.glb"); G.save(m, path, "Dirtside build_fp.py")
        b = copy.deepcopy(body); b["_"] = (f"{kind}'s arms and what he holds as the eye sees them, cut by tools/blender/humans/build_fp.py from {src}. It plays {src}'s clips and wears its textures (CrowdKind.ViewOf); "
                                           f"keep it the same as {src}.body.json.")
        json.dump(b, open(os.path.join(out_dir, f"{kind}.fp.body.json"), "w"), indent=1); print("wrote", path, len(prims), "parts")
        if kind in LEGS:
            write(models_in, out_dir, kind, ".legs", *cut(kind, models_in, lambda p: p not in ("head",), kind + ".legs", below=LEGS_TOP))


# ---------------------------------------------------------------------------------------------------------------- stills

def steer():
    h = json.load(open(os.path.join(ROOT, "data", "battle", "steer.json")))["steer"]; return h, h["held"]


def get_arg(f, d):
    return sys.argv[sys.argv.index(f) + 1] if f in sys.argv else d


def render(models, out):
    """Stills from the eye on grey ground (the planet look is not approved yet), each as the game puts the models: the arms and rifle at the hip or on the sights in front of
    the eye (HeldView.Pose's rule: the rifle of the aim clip's first frame lined up with the look), his body set behind and below the eye (CrowdPart.LegsPlace's rule)."""
    import bpy, numpy as np
    from mathutils import Matrix, Vector
    import common, build_soldier_1944 as S
    st, h = steer(); common.reset_scene(); cam = S.render_setup(); sc = bpy.context.scene; sc.cycles.samples = 24; sc.render.resolution_x, sc.render.resolution_y = 1600, 900
    g = bpy.data.objects["ground"].data.materials[0].node_tree.nodes["Principled BSDF"]; g.inputs["Base Color"].default_value = (.20, .20, .20, 1)
    BL = np.linalg.inv(S.GAME_FROM_BL)  # game -> Blender
    # A grey wall and posts ahead, for scale and to show nothing cuts into them.
    def box(at, size, grey):
        bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.active_object; o.scale = size; o.location = at
        m = bpy.data.materials.new("grey"); m.use_nodes = True; m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (grey, grey, grey, 1); o.data.materials.append(m)
    box((0, -4.0, .5), (6, .6, 1.0), .32); box((-2.2, -9, 1.2), (.4, .4, 2.4), .4); box((2.5, -14, 1.2), (.4, .4, 2.4), .4)  # ahead of the eye (game +Z is Blender -Y)

    def load(path, tag):
        before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=path, bone_heuristic="TEMPERANCE"); made = [o for o in bpy.data.objects if o not in before]
        rig = next(o for o in made if o.type == "ARMATURE"); meshes = [o for o in made if o.type == "MESH"]; mat = S_review_mat()
        for o in meshes:
            if "--textured" in sys.argv:  # v0.1.5 (fp): each set in its own textures as the game reads them (no army paint, no game light): to judge the sheets' layout
                for slot in o.material_slots: slot.material = textured(slot.material.name, FP.get(os.path.basename(path).split(".")[0], (os.path.basename(path).split(".")[0],))[0])
            else:
                o.data.materials.clear(); o.data.materials.append(mat)
            o.hide_render = o.name.split(".")[0] != "LOD0"
        rig.name = tag; rig["meshes"] = [o.name for o in meshes if not o.hide_render]; return rig

    def textured(name, model):
        if not name.startswith("own."): return bpy.data.materials[name]  # v0.1.5 (fp, round 12): a library paint keeps its own colour (it took the body's sheet: the tube looked wrong)
        set_ = name[4:].split(".")[0]; folder = os.path.join(ROOT, "assets", "textures", "models", *(reversed(set_.split("@")) if "@" in set_ else (model, set_)))
        m = bpy.data.materials.new("tex." + name); m.use_nodes = True; nt = m.node_tree; bsdf = nt.nodes["Principled BSDF"]
        def img(f, colour):
            t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(folder, f)); t.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"; return t
        d = img("Diffuse.png", True); occ = nt.nodes.new("ShaderNodeVertexColor"); sc = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(occ.outputs["Color"], sc.inputs[0])
        mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"; mix.blend_type = "MULTIPLY"; mix.inputs[0].default_value = 0.85; nt.links.new(d.outputs["Color"], mix.inputs[6])
        gc = nt.nodes.new("ShaderNodeCombineColor"); [nt.links.new(sc.outputs[2], gc.inputs[i]) for i in range(3)]; nt.links.new(gc.outputs[0], mix.inputs[7]); nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])  # the occlusion (colour.b), roughly as the game lays it
        a = img("arm.png", False); sp = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(a.outputs["Color"], sp.inputs[0])
        nt.links.new(sp.outputs[1], bsdf.inputs["Roughness"]); nt.links.new(sp.outputs[2], bsdf.inputs["Metallic"]); n = img("nor_gl.png", False); nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(n.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
        return m

    def S_review_mat():
        import suit_paint
        return suit_paint.review_mat("soldier_rifle", "registry")

    names, parents, ibm, rest_t = S.shipped_skin()
    def game_pose(clip, frac):
        """Each joint's place and turn (game, model space) at a share of a clip, as the game decodes it."""
        cn, cp, root, quats = S.read_wlanim(os.path.join(S.ANIM, clip + ".wlanim")); t = int(round(frac * (len(root) - 1))); G = {}
        for k, name in enumerate(names):
            q = quats[t, cn.index(name)] if name in cn else np.array([0, 0, 0, 1.0]); m = np.eye(4); m[:3, :3] = S.quat_to_mat(q); p = parents[k]; m[:3, 3] = root[t] if p < 0 else rest_t[k]
            G[k] = m if p < 0 else G[p] @ m
        return G
    KIND = get_arg("--kind", "soldier_rifle"); CB = {"soldier_officer": "soldier_sergeant"}.get(FP.get(KIND, (KIND,))[0], FP.get(KIND, (KIND,))[0])  # v0.1.5 (fp): any kind's arms, in its own clips
    body = json.load(open(os.path.join(models, f"{KIND}.fp.body.json"))); rifle = names.index("Rifle"); head = names.index("Head")
    def rig(clip):
        ref = game_pose(clip, 0.0); grip = ref[rifle][:3, 3]; muzzle = (ref[rifle] @ np.array(body["muzzle"] + [1.0]))[:3]; fwd_m = (muzzle - grip) / np.linalg.norm(muzzle - grip)
        right_m = np.cross(fwd_m, [0, 1, 0]); right_m /= np.linalg.norm(right_m); return grip, fwd_m, np.cross(right_m, fwd_m), right_m
    TUBE = KIND == "soldier_launcher"  # v0.1.7 (fp): the launcher's arms play his tube clips and sit at held.tubeHip (HeldView: rig.Own)
    CL = lambda c: "tube_" + c if TUBE and c in ("aim", "run", "reload", "fire") else c  # noqa: E731
    rigs = {"aim": rig(CB + "_" + CL("aim")), "run": rig(CB + "_" + CL("run"))}
    arms, legs = load(os.path.join(models, f"{KIND}.fp.glb"), "arms"), load(os.path.join(models, "soldier_rifle.legs.glb"), "legs")
    import bmesh
    hide = {j for p in body["parts"] if p["name"] in ARMS for j in p["joints"]}
    for o in [bpy.data.objects[n] for n in legs["meshes"]]:  # in first person the game hides his body's arms and rifle (the held view has them)
        bm = bmesh.new(); bm.from_mesh(o.data); dl = bm.verts.layers.deform.active; groups = {g.index: g.name for g in o.vertex_groups}
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if v[dl] and groups.get(max(v[dl].items(), key=lambda kv: kv[1])[0]) in hide], context="VERTS"); bm.to_mesh(o.data); bm.free()

    def look(yaw, pitch): return np.array([math.sin(yaw) * math.cos(pitch), math.sin(pitch), math.cos(yaw) * math.cos(pitch)])
    def place_arms(eye, f, ads, clip, frac, drop=0.0):
        """HeldView.Pose without the feel's motion: the reference rifle onto the look, its grip at the hip or the sights."""
        r = np.cross(f, [0, 1, 0]); r /= np.linalg.norm(r); u = np.cross(r, f); hip, sights = np.array(h["tubeHip"] if TUBE else h["hip"]), np.array(h["sights"]); o = hip + (sights - hip) * ads; o[1] -= drop
        grip, fwd_m, up_m, right_m = rigs["aim"]; grip = rigs["run"][0] if clip == "run" else grip  # sprinting: the aim's turn, the run clip's grip at the hip spot (HeldView)
        A = np.stack([fwd_m, up_m, right_m]); V = np.stack([f, u, r]); R = A.T @ V  # row vectors: body -> (ahead, up, right) -> world
        if clip == "run" and not TUBE:  # the sprint's tilt and lowered muzzle (held.sprintTilt; HeldView's 0.25 rad)
            t, l = math.radians(h["sprintTilt"]), 0.0; L = np.array([[math.cos(l), math.sin(l), 0], [-math.sin(l), math.cos(l), 0], [0, 0, 1]]) @ np.array([[1, 0, 0], [0, math.cos(t), math.sin(t)], [0, -math.sin(t), math.cos(t)]]); R = A.T @ L @ V
        M = np.eye(4); M[:3, :3] = R.T; M[:3, 3] = eye + f * o[2] + u * o[1] + r * o[0] - R.T @ grip
        S.pose_rig(arms, S.clip_skin_matrices(CB + "_" + CL(clip), frac)); arms.matrix_world = Matrix((BL @ M @ S.GAME_FROM_BL).tolist())
    def place_legs(eye, yaw, clip, frac):
        """CrowdPart.LegsPlace: turned with the look, his head held.eyeForward behind and below the eye."""
        G = game_pose("soldier_rifle_" + clip, frac); a = yaw - math.pi / 2; T = np.eye(4); T[:3, :3] = [[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]]
        top = T[:3, :3] @ G[head][:3, 3]; back = h["eyeForward"]; flat = np.array([math.sin(yaw), 0, math.cos(yaw)]); want = eye - flat * back - np.array([0, back, 0])
        y = max(min(0.0, want[1] - top[1]), -h["bodyDown"]); T[:3, 3] = [want[0] - top[0], y, want[2] - top[2]]
        S.pose_rig(legs, S.clip_skin_matrices("soldier_rifle_" + clip, frac)); legs.matrix_world = Matrix((BL @ T @ S.GAME_FROM_BL).tolist())
    def shoot(name, eye, f, fov):
        e = Vector((BL @ np.append(eye, 1))[:3]); d = Vector((BL[:3, :3] @ f)); cam.location = e; cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
        cam.data.sensor_fit = "VERTICAL"; cam.data.angle_y = math.radians(fov); cam.data.clip_start = 0.02; cam.data.clip_end = 400; sc.render.filepath = os.path.join(out, name); bpy.ops.render.render(write_still=True); S.log("render", name)

    os.makedirs(out, exist_ok=True); eye = np.array([0, st["eye"], 0.0]); level = look(0, -0.03)
    if "--clips" in sys.argv:  # v0.1.5 (fp): the arms alone at shares of clips, e.g. --clips reload:0.4,fp_reload:0.4
        for o in [bpy.data.objects[n] for n in legs["meshes"]]: o.hide_render = True
        for c in sys.argv[sys.argv.index("--clips") + 1].split(","):
            name, frac = c.split(":"); place_arms(eye, level, 0, name, float(frac)); shoot(f"clip_{name}_{frac}.png", eye, level, h["viewFov"])
            if "--from-side" in sys.argv:  # and from his right, a little ahead, looking back at his hands
                side = eye + np.array([0.55, -0.25, 0.45]); at = eye + np.array([0.0, -0.25, 0.35]); shoot(f"side_{name}_{frac}.png", side, (at - side) / np.linalg.norm(at - side), 50)
        sys.stdout.flush(); os._exit(0)
    place_legs(eye, 0, "aim", 0.0); place_arms(eye, level, 0, "aim", 0.0); shoot("fp_1_hip.png", eye, level, h["viewFov"])
    place_arms(eye, level, 1, "aim", 0.0); shoot("fp_2_sights.png", eye, level, h["viewFov"])
    place_arms(eye, level, 0, "reload", 0.4); shoot("fp_3_reload.png", eye, level, h["viewFov"])
    place_arms(eye, level, 0, "run", 0.3, drop=h["sprintDrop"]); place_legs(eye, 0, "run", 0.3); shoot("fp_4_sprint.png", eye, level, h["viewFov"])
    if "--only-sprint" in sys.argv: sys.stdout.flush(); os._exit(0)
    down = look(0, -1.3); place_arms(eye, down, 0, "aim", 0.0); place_legs(eye, 0, "aim", 0.0); shoot("fp_5_legs_standing.png", eye, down, st["fov"])
    place_legs(eye, 0, "crouch_walk", 0.3); shoot("fp_6_legs_walking.png", eye, down, st["fov"])
    # And the two models from outside, so their cut edges show: the arms (sleeves closed), the body (collar closed).
    arms.matrix_world = Matrix.Translation((3, 0, 0)); S.pose_rig(arms, S.clip_skin_matrices("soldier_rifle_aim", 0)); legs.matrix_world = Matrix.Translation((4.2, 0, 0)); S.pose_rig(legs, S.clip_skin_matrices("soldier_rifle_aim", 0))
    cam.data.sensor_fit = "AUTO"; S.shoot(cam, os.path.join(out, "fp_7_models_outside.png"), (3.6, 0, 1.2), 70, 18, 4.2, res=(1600, 900), lens=40)
    sys.stdout.flush(); os._exit(0)


if __name__ == "__main__":
    a, get = args()
    if "--render" in a:
        render(os.path.abspath(get("--models", os.path.join(ROOT, "assets", "models"))), os.path.abspath(get("--out", r"E:\Dirtside-data\build5-prep\fp-renders")))
    else:
        build(get("--kinds", ",".join(FP)).split(","), os.path.join(ROOT, "assets", "models"), os.path.abspath(get("--out", os.path.join(ROOT, "assets", "models"))))
