"""v0.1.2 humans (B7 2.5 C, B4 stand-ins 4 and 10, B16 4.2): what our men's bodies need for the gore and the lasers, cut from the bodies themselves. Plain Python + numpy.

    python tools/blender/humans/build_gore.py [all|parts|strip|stumps|gore] [--kinds soldier_rifle,...]

parts   every man's body.json (and its .fp/.legs copies) gets the part "halves" (the Hips joint: the lower half of a man torn in two at the waist, the rules' part 6)
strip   the old baked guns come off the soldiers' bodies (every triangle wholly on the Rifle joint, every level): the laser each man carries is drawn on that joint by the
        crowd (assets/models/held_laser_*.glb, CrowdPart Weapon). The flamer keeps his flamer (it is no laser) and the worker has none.
stumps  a raw cap closes the body where each part comes off (arms, legs, head, the waist): drawn only when that part is lost. Cap vertices hang on the body side of the cut and carry
        u = -1 (raw flesh: crowd.frag) and v = the part's bit + 0.5 (CrowdLod.Pack numbers them 16 + bit: crowd_common.glsl crowdLost shows them only when the part is lost).
        Levels 0 and 1 (the far level is too small to see a hole). Run again: the old caps go first.
extras  every man's body file lists the extra clips he has (CrowdKind fails on a listed one that is missing)
gore    <kind>.gore.glb: one piece for each of arm_l, arm_r, leg_l, leg_r, head and halves (the hips and both legs), cut from the body's best level with sleeve, trouser and
        collar as they are, the cut closed with raw flesh (u = -1: gore_piece_own.frag). In the body's bind space, facing +X; they wear the body's own textures.
Register rows: GAME_BIBLE 8.24.
"""
import json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import menglb as G  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..")); MODELS = os.path.join(ROOT, "assets", "models")
KINDS = ["soldier_rifle", "soldier_gunner", "soldier_flame", "soldier_sergeant", "soldier_officer", "worker"]
ARMED = ["soldier_rifle", "soldier_gunner", "soldier_sergeant", "soldier_officer"]  # whose baked gun becomes a laser on the Rifle joint
PIECES = {"arm_l": ["arm_l"], "arm_r": ["arm_r"], "leg_l": ["leg_l"], "leg_r": ["leg_r"], "head": ["head"], "halves": ["halves", "leg_l", "leg_r"]}
FLESH_U = -1.0


def body_json(kind): return os.path.join(MODELS, kind + ".body.json")


def parts(kinds):
    for kind in kinds:
        for end in ("", ".fp", ".legs"):
            p = os.path.join(MODELS, kind + end + ".body.json")
            if not os.path.exists(p): continue
            d = json.load(open(p, encoding="utf-8")); names = [x["name"] for x in d["parts"]]
            if "halves" not in names:
                assert len(names) == 6, f"{p}: the rules number a man's parts rifle, arm_l, arm_r, leg_l, leg_r, head; halves is the seventh (BattleSim.ManHalves = 6)"
                d["parts"].append({"name": "halves", "joints": ["Hips"]}); json.dump(d, open(p, "w", encoding="utf-8"), indent=1); print("parts:", p)


def part_table(m, kind):
    d = json.load(open(body_json(kind), encoding="utf-8")); names = [x["name"] for x in d["parts"]]; of = np.full(len(m["names"]), 255, np.int64)
    for bit, x in enumerate(d["parts"]):
        for j in x["joints"]: of[m["names"].index(j)] = bit
    return names, of


def seam(a, b, c):
    """CrowdLod.SeamPart."""
    if a != 255 and (a == b or a == c): return a
    if b != 255 and b == c: return b
    best = 255
    for p in (a, b, c):
        if p != 255 and p < best: best = p
    return best


def tri_parts(prim, of):
    vp = of[G.main_joint(prim)]; flesh = prim["attr"]["TEXCOORD_0"][:, 0] < -.5
    vp = np.where(flesh, 16 + np.floor(prim["attr"]["TEXCOORD_0"][:, 1]).astype(np.int64), vp)
    return np.array([seam(*vp[t]) for t in prim["idx"]], np.int64)


def welded(pos):
    _, w = np.unique(np.round(pos / 1e-5).astype(np.int64), axis=0, return_inverse=True); return w.reshape(-1)


def loops_of(prim, inside, outside):
    """Closed loops of edges between the triangles `inside` and `outside` (masks), each edge as (a, b) running the way the triangle in `outside`... no: the way
    the INSIDE triangle runs it. Returns [[(a, b), ...], ...] with vertex numbers of the inside triangle."""
    w = welded(prim["attr"]["POSITION"]); idx = prim["idx"]; out_edges = set()
    for t in idx[outside]:
        for i in range(3): out_edges.add((w[t[(i + 1) % 3]], w[t[i]]))  # the inside triangle runs the shared edge the other way
    nxt = {}
    for t in idx[inside]:
        for i in range(3):
            a, b = t[i], t[(i + 1) % 3]
            if (w[a], w[b]) in out_edges: nxt.setdefault(w[a], (a, b))
    # Where the cut crosses separate shells (a coat tail over the trousers) the edges make open runs as well as rings: runs are walked from their start, then the rings.
    # Each of three edges or more is closed (a run by its fan's last triangles across the gap).
    loops, seen = [], set(); ends = {w[e[1]] for e in nxt.values()}
    for s0 in [s for s in nxt if s not in ends] + list(nxt):
        if s0 in seen: continue
        loop, s = [], s0
        while s in nxt and s not in seen:
            seen.add(s); e = nxt[s]; loop.append(e); s = w[e[1]]
        if len(loop) >= 3: loops.append(loop)
    return loops


def root_of(m, kind, piece):
    """Where the part comes off: its first joint's place in the bind pose."""
    d = json.load(open(body_json(kind), encoding="utf-8")); j = next(x["joints"][0] for x in d["parts"] if x["name"] == PIECES[piece][0])
    return G.bind(m)[m["names"].index(j)][:3, 3]


def open_rims(prim, side, at, reach=0.14):
    """Loops of the open rim (edges used by one triangle only) of the triangles `side` within `reach` m of `at`: where a coarse level's body ends in a hole of its own."""
    w = welded(prim["attr"]["POSITION"]); P = prim["attr"]["POSITION"]; count = {}
    for t in prim["idx"]:
        for i in range(3):
            a, b = w[t[i]], w[t[(i + 1) % 3]]; count[(min(a, b), max(a, b))] = count.get((min(a, b), max(a, b)), 0) + 1
    nxt = {}
    for t in prim["idx"][side]:
        for i in range(3):
            a, b = t[i], t[(i + 1) % 3]
            if count[(min(w[a], w[b]), max(w[a], w[b]))] == 1 and np.linalg.norm(P[a] - at) < reach and np.linalg.norm(P[b] - at) < reach: nxt.setdefault(w[a], (a, b))
    loops, seen = [], set(); ends = {w[e[1]] for e in nxt.values()}
    for s0 in [s for s in nxt if s not in ends] + list(nxt):
        if s0 in seen: continue
        loop, s = [], s0
        while s in nxt and s not in seen:
            seen.add(s); e = nxt[s]; loop.append(e); s = w[e[1]]
        if len(loop) >= 3: loops.append(loop)
    return loops


def cap(prim, loops, bit, outward=True):
    """Adds a flat raw-flesh cap over each loop (a fan from its middle). The loop's edges run the way the triangles they close run them, so the fan turns the other way.
    The cap's corners copy the loop corners' weights; its middle the nearest corner's."""
    A = {k: list(v) for k, v in prim["attr"].items()}; tris = [list(t) for t in prim["idx"]]; P = prim["attr"]["POSITION"]; added = 0; w = welded(P)
    for loop in loops:
        ring = np.array([P[a] for a, _ in loop], np.float64); mid = ring.mean(0); n = np.zeros(3)
        for a, b in loop: n += np.cross(P[b] - mid, P[a] - mid)
        ln = np.linalg.norm(n)
        if ln < 1e-12: continue
        n /= ln; t = np.cross(n, [0, 1, 0] if abs(n[1]) < .9 else [1, 0, 0]); t /= np.linalg.norm(t); first = len(A["POSITION"]); corner = {}
        for a in [a for a, _ in loop] + ([loop[-1][1]] if w[loop[-1][1]] != w[loop[0][0]] else []):  # an open run's last corner too
            corner[w[a]] = len(A["POSITION"])
            for k in A: A[k].append(np.array(prim["attr"][k][a], copy=True))
            A["NORMAL"][-1] = n.astype(np.float32); A["TEXCOORD_0"][-1] = np.array([FLESH_U, bit + .5], np.float32)
            if "TANGENT" in A: A["TANGENT"][-1] = np.array([*t, 1.0], np.float32)
        near = min(loop, key=lambda e: np.linalg.norm(P[e[0]] - mid))[0]; c = len(A["POSITION"])
        for k in A: A[k].append(np.array(A[k][corner[w[near]]], copy=True))
        A["POSITION"][-1] = mid.astype(np.float32)
        for a, b in loop: tris.append([corner[w[b]], corner[w[a]], c])
        added += len(loop)
    out = {k: np.array(v) for k, v in A.items()}
    for k in out: out[k] = out[k].astype(prim["attr"][k].dtype)
    return {"attr": out, "idx": np.array(tris, np.int64), "material": prim["material"]}, added


def strip(kinds):
    for kind in kinds:
        if kind not in ARMED: continue
        path = os.path.join(MODELS, kind + ".glb"); m = G.load(path); rifle = m["names"].index("Rifle"); gone = 0
        for lod in m["lods"]:
            for i, p in enumerate(lod):
                on = G.main_joint(p) == rifle; mask = ~on[p["idx"]].all(1); gone += int((~mask).sum()); lod[i] = G.keep_triangles(p, mask)
        G.save(m, path, "Dirtside build_gore.py strip"); print(f"strip: {kind}: {gone} triangles of the old gun off (the laser is drawn on the Rifle joint)")


def stumps(kinds):
    for kind in kinds:
        path = os.path.join(MODELS, kind + ".glb"); m = G.load(path); names, of = part_table(m, kind); said = []
        for L, lod in enumerate(m["lods"]):  # noqa: B007
            for i, p in enumerate(lod):
                p = G.keep_triangles(p, ~(p["attr"]["TEXCOORD_0"][p["idx"]][:, :, 0] < -.5).any(1))  # the old caps go
                if L < 2:
                    tp = tri_parts(p, of)
                    for piece in ("arm_l", "arm_r", "leg_l", "leg_r", "head", "halves"):
                        bit = names.index(piece); group = [names.index(x) for x in PIECES[piece]]
                        inside = np.isin(tp, group); outside = ~inside & (tp != names.index("rifle"))
                        loops = loops_of(p, outside, inside)  # the body's side of the cut: its edges run the way the body's triangles run them
                        if not loops: loops = open_rims(p, outside, root_of(m, kind, piece))  # a coarse level whose part is a shell of its own: close the body's open rim there
                        p, n = cap(p, loops, bit); tp = np.concatenate([tp, np.full(len(p["idx"]) - len(tp), 16 + bit)]); said.append(f"L{L} {piece} {len(loops)} loops {n} edges")
                lod[i] = G.keep_triangles(p, np.ones(len(p["idx"]), bool))  # no corner left unused
        G.save(m, path, "Dirtside build_gore.py stumps"); print(f"stumps: {kind}: " + "; ".join(said))


def gore(kinds):
    for kind in kinds:
        m = G.load(os.path.join(MODELS, kind + ".glb")); names, of = part_table(m, kind); p = m["lods"][0][0]
        p = G.keep_triangles(p, ~(p["attr"]["TEXCOORD_0"][p["idx"]][:, :, 0] < -.5).any(1)); tp = tri_parts(p, of); pieces = []
        for piece, group in PIECES.items():
            inside = np.isin(tp, [names.index(x) for x in group]); outside = ~inside
            q = G.keep_triangles(p, inside); qtp = np.zeros(len(q["idx"]), np.int64)
            loops = loops_of(p, inside, outside); full, n = cap(p, loops, names.index(piece))  # the piece's side of the cut
            extra = np.zeros(len(full["idx"]), bool); extra[len(p["idx"]):] = True
            q = G.keep_triangles(full, np.concatenate([inside, np.ones(len(full["idx"]) - len(p["idx"]), bool)]))
            q["attr"] = {k: v for k, v in q["attr"].items() if k not in ("JOINTS_0", "WEIGHTS_0")}; q["material"] = 0
            pieces.append((piece, q)); print(f"gore: {kind} {piece}: {len(q['idx'])} triangles, {len(loops)} cuts closed ({n} edges)")
        G.write_static(os.path.join(MODELS, kind + ".gore.glb"), pieces, [{"name": "own.body"}], "Dirtside build_gore.py")


# CrowdKind IdleTable.ExtraClips and ThrownClips.Names, in that order; OWN_ONLY: never the shared file (IdleTable.OwnOnly)
BETWEEN = ["stand_to_kneel", "kneel_to_stand", "kneel_to_prone", "prone_to_kneel"]
# v0.1.6 (fp): the launcher's tube on his shoulder (mixamo_clips.py mode T); the rifleman's files, so every kind in his body lists them (CrowdPart.TubeClips)
TUBE = ["tube_idle", "tube_walk", "tube_run", "tube_aim", "tube_fire", "tube_reload", "tube_kneel_aim", "tube_kneel_fire", "tube_crouch_walk", "tube_prone_aim",
        "tube_kneel_reload", "tube_prone_fire", "tube_prone_reload", "tube_stand_to_kneel", "tube_kneel_to_stand", "tube_kneel_to_prone", "tube_prone_to_kneel"]  # IdleTable.TubeClips, same order
MOTIONS = ["walk_back", "walk_left", "walk_right", "crouch_back", "crouch_left", "crouch_right", "limp", "limp_run", "turn_left", "turn_right", "turn_aim_left", "turn_aim_right", "throw_kneel", "throw_prone", "dive_prone"]   # v0.3.9 (v039-motions)
EXTRA = [*MOTIONS, "kneel_aim", "prone_aim", "slide", "crouch_walk", "crouch_idle", "kneel_fire", "kneel_reload", "prone_fire", "prone_reload", "carry_idle", "carry_idle_sack", "crate_carry_idle",
         "board_wait", "ride_aim", "ride_fire", *BETWEEN, "thrown_back", "thrown_forward", "thrown_left", "thrown_right", "thrown_spin", "thrown_skid",
         "up_from_back", "up_from_stomach", "kneel_body", "hand_over", "crew_lay_seat", *TUBE]  # v0.1.6 crews: the tank layer's seated work; v0.1.2 humans: getting up after a knock; the sergeant's kneel at a body and hand over
OWN_ONLY = {*TUBE, *MOTIONS, "up_from_back", "up_from_stomach", "kneel_body", "hand_over", "crouch_walk", "crouch_idle", "kneel_fire", "kneel_reload", "prone_fire", "prone_reload", "carry_idle", "carry_idle_sack", "crate_carry_idle", "board_wait", "ride_aim", "ride_fire", "crew_lay_seat", *BETWEEN}
CLIPS_OF = {"soldier_officer": "soldier_sergeant", "soldier_marksman": "soldier_rifle", "soldier_shortgun": "soldier_rifle", "soldier_launcher": "soldier_rifle"}


def extras(kinds):
    """Every man's body file (and its first-person copies) lists his extra clips: the ones there are files for (CrowdKind loads each listed one or fails)."""
    anim = os.path.join(ROOT, "assets", "anim"); every = kinds + [k for k in CLIPS_OF if k not in kinds]
    for kind in every:
        owner = CLIPS_OF.get(kind, kind); have = [n for n in EXTRA if os.path.exists(os.path.join(anim, f"{owner}_{n}.wlanim")) or n not in OWN_ONLY and os.path.exists(os.path.join(anim, n + ".wlanim"))]
        for end in ("", ".fp", ".legs"):
            p = os.path.join(MODELS, kind + end + ".body.json")
            if not os.path.exists(p): continue
            d = json.load(open(p, encoding="utf-8")); d["extras"] = have + [n for n in d.get("extras", []) if n not in have];   # v0.3.9 (v039-motions): what later tracks listed stays (this list had fallen behind and dropped 14 clips)
            json.dump(d, open(p, "w", encoding="utf-8"), indent=1); print("extras:", os.path.basename(p), len(have))


def main():
    a = sys.argv[1:]; what = a[0] if a and not a[0].startswith("--") else "all"; kinds = a[a.index("--kinds") + 1].split(",") if "--kinds" in a else KINDS
    if what in ("all", "parts"): parts(kinds)
    if what in ("all", "strip"): strip(kinds)
    if what in ("all", "stumps"): stumps(kinds)
    if what in ("all", "gore"): gore(kinds)
    if what in ("all", "extras"): extras(kinds)


if __name__ == "__main__":
    main()
