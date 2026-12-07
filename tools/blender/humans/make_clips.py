"""Clips for the soldiers (docs/BODIES.md), made from the existing motion-captured library; any Python 3 with numpy.

    python tools/blender/humans/make_clips.py

Every kind gets its own files assets/anim/<kind>_<clip>.wlanim. Travelling clips are put in place (root forward motion taken
out, speed printed). New here, built from the library's poses: stand_aim (standing legs of idle_ready under the aiming upper body
of kneel_aim), stand_fire and burst (recoil on top of it), reload, flinch, die_back and die_side (keyed falls, kept on the ground).
Build 4 (items 11, 12): the worker's own clips: arms that hang and swing free, nothing in his hands but the tool when he digs. Build 5 (item 12): dig is a stroke of the short
folding entrenching tool everybody digs with (1.6 s, on bent knees: set, chop and drive, lever, flick the earth to his left; the Rifle joint carries the tool prop).
Build 5 (item 7): ride, seated on a truck's bench (every soldier and the worker). Build 5 (gaps): slide, feet first, for the driven man. Then writes assets/models/<kind>.body.json and worker.body.json.
"""
import json, math, os, struct
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
ANIM, MODELS = os.path.join(ROOT, "assets", "anim"), os.path.join(ROOT, "assets", "models")
KINDS = ("soldier_rifle", "soldier_gunner", "soldier_flame", "soldier_sergeant"); MUZZLE = {"soldier_rifle": .66, "soldier_gunner": .81, "soldier_flame": .82, "soldier_sergeant": .41}


def read(name):
    d = open(os.path.join(ANIM, name + ".wlanim"), "rb").read()
    _, J, N, fps, flags = struct.unpack_from("<IIIfI", d, 4); at, names, parents = 24, [], []
    for _ in range(J):
        n = d[at]; at += 1; names.append(d[at:at + n].decode()); at += n; parents.append(struct.unpack_from("<i", d, at)[0]); at += 4
    a = np.frombuffer(d, "<f4", offset=at).reshape(N, 3 + 4 * J).astype(float)
    return dict(names=names, parents=parents, fps=fps, loops=flags & 1, root=a[:, :3].copy(), q=a[:, 3:].reshape(N, J, 4).copy())


def write(path, c):
    q = c["q"] / np.linalg.norm(c["q"], axis=2, keepdims=True)
    for t in range(1, len(q)):
        flip = (q[t] * q[t - 1]).sum(1) < 0; q[t][flip] *= -1
    out = bytearray(b"WLAN" + struct.pack("<IIIfI", 1, len(c["names"]), len(q), c["fps"], int(c["loops"])))
    for n, p in zip(c["names"], c["parents"]): out += bytes([len(n)]) + n.encode() + struct.pack("<i", p)
    out += np.concatenate([c["root"], q.reshape(len(q), -1)], 1).astype("<f4").tobytes(); open(path, "wb").write(out)


def mul(a, b):
    ax, ay, az, aw = np.moveaxis(np.asarray(a, float), -1, 0); bx, by, bz, bw = np.moveaxis(np.asarray(b, float), -1, 0)
    return np.stack([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz], -1)


def inv(a): return np.asarray(a, float) * np.array([-1, -1, -1, 1.0])


def turn(axis, deg):
    a = np.array(axis, float); a /= np.linalg.norm(a); h = math.radians(deg) / 2; return np.append(a * math.sin(h), math.cos(h))


def slerp(a, b, t):
    a, b = np.array(a, float), np.array(b, float); d = (a * b).sum(-1, keepdims=True); b = np.where(d < 0, -b, b); d = np.clip(abs(d), 0, 1); th = np.arccos(d); s = np.sin(th)
    with np.errstate(all="ignore"): r = np.where(s < 1e-5, a + (b - a) * t, (np.sin((1 - t) * th) * a + np.sin(t * th) * b) / s)
    return r / np.linalg.norm(r, axis=-1, keepdims=True)


def rot(q, v):
    u = np.append(v, 0.0); return mul(mul(q, u), inv(q))[:3]


def rest_offsets(names, parents):
    """Joint offsets in the parent's frame, from the body's own skin."""
    import sys; sys.path.insert(0, os.path.join(ROOT, "tools", "blender")); import export_body as eb
    js, b = eb.read_glb(os.path.join(MODELS, "soldier_skinned.glb")); f = eb.skin_facts(js, b); bind = [np.linalg.inv(np.array(m).reshape(4, 4).T) for m in f["ibm"]]; out = {}
    for k, n in enumerate(f["names"]):
        p = f["parents"][k]; out[n] = (np.linalg.inv(bind[p]) @ bind[k])[:3, 3] if p >= 0 else np.zeros(3)
    return out


def rest_turns(names):
    import sys; sys.path.insert(0, os.path.join(ROOT, "tools", "blender")); import export_body as eb
    js, _ = eb.read_glb(os.path.join(MODELS, "soldier_skinned.glb")); by = {n.get("name"): n for n in js["nodes"]}; return np.array([by[n].get("rotation", [0, 0, 0, 1]) for n in names], float)


def world(c, t, off):
    Q, P = {}, {}
    for k, n in enumerate(c["names"]):
        p = c["parents"][k]
        if p < 0: Q[n], P[n] = c["q"][t, k], c["root"][t]
        else:
            pn = c["names"][p]; Q[n] = mul(Q[pn], c["q"][t, k]); P[n] = P[pn] + rot(Q[pn], off[n])
    return Q, P


def place(c):
    """In place: forward and sideways drift out, the bob stays."""
    c = dict(c); r = c["root"].copy(); n = len(r); d = r[-1] - r[0]; s = np.linspace(0, 1, n)[:, None]; speed = math.hypot(d[0], d[2]) / ((n - 1) / c["fps"])
    move = s * d; move[:, 1] = 0; c["root"] = r - move; return c, speed


def local_turn(c, t, joint, q_world, off):
    """Turns a joint by a rotation given in the model's axes (forward +X, up +Y, right +Z), about itself."""
    Q, _ = world(c, t, off); k = c["names"].index(joint); p = c["parents"][k]; P = Q[c["names"][p]] if p >= 0 else np.array([0, 0, 0, 1.0])
    c["q"][t, k] = mul(mul(mul(inv(P), q_world), P), c["q"][t, k])


def stand_aim(idle, kneel, off):
    n = len(kneel["q"]); c = {k: (v.copy() if hasattr(v, "copy") else v) for k, v in idle.items()}; ix = {x: i for i, x in enumerate(c["names"])}
    src = np.linspace(0, len(idle["q"]) - 1, n).round().astype(int); c["q"] = idle["q"][src].copy(); c["root"] = idle["root"][src].copy(); up = [x for x in c["names"] if x not in ("Hips", "Spine", "Spine1", "Spine2") and "Leg" not in x and "Foot" not in x and "Toe" not in x]
    for t in range(n):
        Qk, _ = world(kneel, t, off); Qi, _ = world(c, t, off); want = mul(inv(Qi["Hips"]), Qk["Spine2"])
        s0, s1, s2 = (c["q"][t, ix[j]] for j in ("Spine", "Spine1", "Spine2")); have = mul(mul(s0, s1), s2); fix = mul(want, inv(have)); third = slerp([0, 0, 0, 1], fix, 0.34)
        s0 = mul(third, s0); s1 = mul(third, s1); c["q"][t, ix["Spine"]], c["q"][t, ix["Spine1"]] = s0, s1; c["q"][t, ix["Spine2"]] = mul(inv(mul(s0, s1)), want)
        for j in up: c["q"][t, ix[j]] = kneel["q"][t, ix[j]]
        local_turn(c, t, "Head", turn([0, 0, 1], 2), off)  # cheek on the stock, eyes level: the helmet has no brim to look past
    c["loops"] = 1; return c


def lower(idle, off, deg):
    """Standing easy: both arms and the gun in them come down together about the line through the shoulders, so no hand leaves its grip and the white chest shows."""
    c = {k: (v.copy() if hasattr(v, "copy") else v) for k, v in idle.items()}
    for t in range(len(c["q"])):
        for j, d in (("Spine", 5), ("Spine1", 4), ("Head", 9)): local_turn(c, t, j, turn([0, 0, 1], d), off)
        _, P = world(c, t, off); axis = P["RightArm"] - P["LeftArm"]
        for j in ("LeftArm", "RightArm"): local_turn(c, t, j, turn(axis, -deg), off)
    return c


def recoil(aim, off, kicks, frames, power, loops):
    c = dict(aim); c["q"] = np.repeat(aim["q"][:1], frames, 0).copy(); c["root"] = np.repeat(aim["root"][:1], frames, 0).copy(); c["loops"] = loops
    for t in range(frames):
        k = max(math.exp(-(t - a) / 2.6) if t >= a else 0.0 for a in kicks) * power
        local_turn(c, t, "Spine1", turn([0, 0, 1], 2.2 * k), off); local_turn(c, t, "Spine2", turn([0, 0, 1], 1.6 * k), off); local_turn(c, t, "Head", turn([0, 0, 1], -2.5 * k), off); c["root"][t, 0] -= 0.012 * k
    return c


def keyed(base, off, keys, frames, loops=0, ground=False):
    """keys: [(frame, {joint: [(axis, degrees), ...]}, (dx, height, dz))] on top of frame 0 of `base`; smoothstep between keys."""
    poses = []
    for f, turns, move, *other in keys:
        of = other[0] if other else base; c = dict(base); c["q"] = of["q"][:1].copy(); c["root"] = base["root"][:1].copy()
        for j, ts in turns.items():
            if j == "Gun": continue
            for a, d in ts: local_turn(c, 0, j, turn(a, d), off)
        if "Gun" in turns:  # the gun lies on its side on the ground, barrel towards `yaw`
            a = math.radians(turns["Gun"]); y = np.array([math.cos(a), -.04, math.sin(a)]); z = np.array([-math.sin(a), .1, math.cos(a)]); y /= np.linalg.norm(y); z -= y * z.dot(y); z /= np.linalg.norm(z); R = np.stack([np.cross(y, z), y, z], 1)
            w = math.sqrt(max(1e-9, 1 + np.trace(R))) / 2
            if w < .05: w = .05
            g = np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1], 4 * w * w]) / (4 * w); g /= np.linalg.norm(g); Q, _ = world(c, 0, off); c["q"][0, c["names"].index("Rifle")] = mul(inv(Q["LeftHand"]), g)
        c["root"][0] += np.array(move, float); poses.append((f, c))
    out = dict(base); out["q"] = np.zeros((frames,) + base["q"].shape[1:]); out["root"] = np.zeros((frames, 3)); out["loops"] = loops
    size = {"Hips": .15, "Spine2": .15, "Head": .13, "LeftHand": .05, "RightHand": .05, "LeftForeArm": .07, "RightForeArm": .07, "LeftLeg": .09, "RightLeg": .09, "LeftFoot": .067, "RightFoot": .067, "LeftToeBase": .035, "RightToeBase": .035, "LeftArm": .1, "RightArm": .1, "Rifle": .06}
    for t in range(frames):
        for (f0, a), (f1, b) in zip(poses, poses[1:]):
            if f0 <= t <= f1:
                u = (t - f0) / (f1 - f0); u = u * u * (3 - 2 * u) if b.get("soft", 1) else u * u; out["q"][t] = slerp(a["q"][0], b["q"][0], u); out["root"][t] = a["root"][0] * (1 - u) + b["root"][0] * u; break
        else: out["q"][t], out["root"][t] = poses[-1][1]["q"][0], poses[-1][1]["root"][0]
        if ground:
            _, P = world(out, t, off); low = min(P[j][1] - r for j, r in size.items()); out["root"][t, 1] -= low
    return out


def aim_bone(c, t, joint, child, want, off):
    """Turns a joint by the least turn so the bone to its child points along `want` (model axes: forward +X, up +Y, right +Z)."""
    _, P = world(c, t, off); have = P[child] - P[joint]; have = have / np.linalg.norm(have); w = np.array(want, float); w /= np.linalg.norm(w); axis = np.cross(have, w); s = np.linalg.norm(axis)
    if s < 1e-6: return
    local_turn(c, t, joint, turn(axis, math.degrees(math.atan2(s, float(have.dot(w))))), off)


def curve(keys, u):
    """Smoothstep through [(u, value...)], u in 0..1 and looping (the last key should equal the first)."""
    for (u0, *a), (u1, *b) in zip(keys, keys[1:]):
        if u0 <= u <= u1:
            x = (u - u0) / max(1e-9, u1 - u0); x = x * x * (3 - 2 * x); return [p + (q - p) * x for p, q in zip(a, b)]
    return list(keys[-1][1:])


# Build 5 (item 12, the owner: everybody digs with the folding entrenching tool from the pack): one stroke of a short tool, 1.6 s. He is down on bent knees, bent well over: the
# blade is set close before his feet, chopped in and pushed (the drive at 0.30 s, assets/anim/work.json "drive"), levered up, and a short twist of the chest flicks the earth to his
# left at 0.95 s ("throw"), then back. Keys: (share of the stroke, arms down from the aim in degrees, lean forward, twist to his left, knees bent).
# (Build 4's long trench shovel stroke was [(0, 40, 12, 0), (.19, 74, 30, 0), (.28, 80, 33, 0), (.44, 55, 20, 0), (.59, 26, 8, 40), (.81, 36, 11, 10), (1, 40, 12, 0)]; the long shovel is gone.)
DIG = [(0, 25, 28, 0, 30), (.17, 40, 46, 0, 38), (.28, 44, 50, 0, 40), (.42, 25, 40, 6, 36), (.58, 0, 26, 38, 30), (.80, 12, 30, 12, 30), (1, 25, 28, 0, 30)]
# Checked: the blade is in the ground 0.45-0.55 m before his feet at the drive, and up at his left (1.06, 0.68, -0.46 m) at the throw.
WORK = [(0, 40, 12, 0), (.25, 66, 26, 0), (.5, 48, 18, 0), (.75, 62, 24, 0), (1, 40, 12, 0)]  # the worker's work at a building: the stroke without the throw


def stroke(aim, off, keys, seconds=1.6):
    """Both hands keep their grip on the handle (the aim's hold on the rifle) while the arms turn about the shoulders, the back bends and the chest twists. Keys with a fifth
    value bend the knees that much too (Build 5, the short folding tool), and his feet are kept on the ground."""
    n = int(round(seconds * aim["fps"])) + 1; c = dict(aim); c["q"] = np.repeat(aim["q"][:1], n, 0).copy(); c["root"] = np.repeat(aim["root"][:1], n, 0).copy(); c["loops"] = 1
    feet = {"LeftFoot": .067, "RightFoot": .067, "LeftToeBase": .035, "RightToeBase": .035}; _, P0 = world(c, 0, off); floor = min(P0[j][1] - r for j, r in feet.items())
    for t in range(n):
        down, lean, twist, *knee = curve(keys, t / (n - 1))
        if knee:
            for side in ("Left", "Right"): local_turn(c, t, side + "UpLeg", turn([0, 0, 1], knee[0]), off); local_turn(c, t, side + "Leg", turn([0, 0, 1], -2 * knee[0]), off)
            _, P = world(c, t, off); c["root"][t, 1] -= min(P[j][1] - r for j, r in feet.items()) - floor
        for j, share in (("Spine", .45), ("Spine1", .55)): local_turn(c, t, j, turn([0, 0, 1], -lean * share), off)
        local_turn(c, t, "Spine2", turn([0, 1, 0], twist), off); local_turn(c, t, "Head", turn([0, 0, 1], -down * .18 + lean * .4), off)
        _, P = world(c, t, off); axis = P["RightArm"] - P["LeftArm"]
        for j in ("LeftArm", "RightArm"): local_turn(c, t, j, turn(axis, -(down - 0)), off)
    c["q"][-1], c["root"][-1] = c["q"][0], c["root"][0]; return c


def free_arms(base, off, swing=None, hold=None):
    """The worker's arms, which hold nothing: they hang beside him (swing: per frame, -1..1, his left arm forward when +), or rest on his knees (hold)."""
    c = {k: (v.copy() if hasattr(v, "copy") else v) for k, v in base.items()}
    for t in range(len(c["q"])):
        for side, z in (("Left", -1), ("Right", 1)):
            if hold is not None: up, fore = (hold[0], hold[1], .10 * z), (hold[2], hold[3], .02 * z)
            else:
                k = (swing[t] if swing is not None else 0) * (1 if side == "Left" else -1); up = (.04 + .55 * k, -1, .16 * z); fore = (.30 + .9 * max(0, k) + (.5 if swing is not None else 0), -1 + (.4 if swing is not None else 0), .05 * z)
            aim_bone(c, t, side + "Arm", side + "ForeArm", up, off); aim_bone(c, t, side + "ForeArm", side + "Hand", fore, off)
    return c


def step_phase(run, off):
    """For a walk: -1..1, how far his left foot is ahead of his right (his left arm swings the other way)."""
    d = np.array([world(run, t, off)[1]["LeftFoot"][0] - world(run, t, off)[1]["RightFoot"][0] for t in range(len(run["q"]))]); return d / max(1e-6, np.abs(d).max())


def ride(base, off, lap=-26, seconds=3.0):
    """Build 5 (item 7): seated on a truck's bench, riding. Thighs level and a little apart, shins down, feet flat on the bed's floor (the clip's floor: the hips end 0.57 m over it,
    on a bench 0.45 m high); the back a little bent; the rifle held upright between the knees, muzzle to the floor, both hands on it (`lap`: the arms of the lowered idle brought down
    about the shoulders, degrees). A slow sway with the truck, `seconds` a loop. The picture puts his feet on the bed's floor under his seat (truck.vehicle.json seats, bed)."""
    n = int(round(seconds * base["fps"])) + 1; c = dict(base); c["q"] = np.repeat(base["q"][:1], n, 0).copy(); c["root"] = np.repeat(base["root"][:1], n, 0).copy(); c["loops"] = 1
    feet = {"LeftFoot": .067, "RightFoot": .067, "LeftToeBase": .035, "RightToeBase": .035}
    for t in range(n):
        for side, z in (("Left", -1), ("Right", 1)):
            aim_bone(c, t, side + "UpLeg", side + "Leg", (1, -0.04, 0.10 * z), off); aim_bone(c, t, side + "Leg", side + "Foot", (0.10, -1, 0.02 * z), off); aim_bone(c, t, side + "Foot", side + "ToeBase", (1, -0.25, 0.05 * z), off)
        u = t / (n - 1) * 2 * math.pi; local_turn(c, t, "Spine", turn([0, 0, 1], -6 - 1.5 * math.sin(u)), off); local_turn(c, t, "Spine1", turn([1, 0, 0], 2.2 * math.sin(u + .6)), off); local_turn(c, t, "Head", turn([1, 0, 0], -1.5 * math.sin(u + .9)), off)
        if lap is not None:
            _, P = world(c, t, off); axis = P["RightArm"] - P["LeftArm"]
            for j in ("LeftArm", "RightArm"): local_turn(c, t, j, turn(axis, lap), off)
        _, P = world(c, t, off); c["root"][t, 1] -= min(P[j][1] - r for j, r in feet.items())
    c["q"][-1], c["root"][-1] = c["q"][0], c["root"][0]; return c


def slide(aim, off, seconds=1.0, drop=0.18):
    """Build 5 (gaps; item 5, the owner: AAA feel, his legs moving with every move): the slide (crouch while sprinting). Feet first, as in a baseball slide: the left leg thrown out
    straight ahead, toes up; the right folded under it, knee out to his right; the back leaning back with the chest brought forward again so the rifle stays near level. He drops
    into it over `drop` seconds from the standing aim, then holds it (not looped: the rules end the slide). Grounded on the hips and the folded leg."""
    fps = aim["fps"]; n = int(round(seconds * fps)) + 1; into = max(2, int(round(drop * fps)))
    end = dict(aim); end["q"] = aim["q"][:1].copy(); end["root"] = aim["root"][:1].copy()
    aim_bone(end, 0, "LeftUpLeg", "LeftLeg", (1, -0.30, -0.10), off); aim_bone(end, 0, "LeftLeg", "LeftFoot", (1, -0.22, -0.04), off); aim_bone(end, 0, "LeftFoot", "LeftToeBase", (0.35, 1, 0), off)
    aim_bone(end, 0, "RightUpLeg", "RightLeg", (0.65, -0.30, 0.60), off); aim_bone(end, 0, "RightLeg", "RightFoot", (-0.85, -0.20, 0.20), off); aim_bone(end, 0, "RightFoot", "RightToeBase", (-1, -0.15, 0), off)
    Z = [0, 0, 1]; local_turn(end, 0, "Spine", turn(Z, 24), off); local_turn(end, 0, "Spine1", turn(Z, 10), off); local_turn(end, 0, "Spine2", turn(Z, -18), off); local_turn(end, 0, "Head", turn(Z, -10), off)
    size = {"Hips": .15, "LeftFoot": .067, "RightFoot": .067, "LeftToeBase": .035, "RightToeBase": .035, "LeftLeg": .09, "RightLeg": .09}
    _, P = world(end, 0, off); end["root"][0, 1] -= min(P[j][1] - r for j, r in size.items())
    c = dict(aim); c["q"] = np.zeros((n,) + aim["q"].shape[1:]); c["root"] = np.zeros((n, 3)); c["loops"] = 0
    for t in range(n):
        u = min(1.0, t / into); u = u * u * (3 - 2 * u); c["q"][t] = slerp(aim["q"][0], end["q"][0], u); c["root"][t] = aim["root"][0] * (1 - u) + end["root"][0] * u
        _, P = world(c, t, off); c["root"][t, 1] -= min(0.0, min(P[j][1] - r for j, r in size.items()))  # never through the ground on the way down
    return c


def main():
    lib = {n: read(n) for n in ("idle_ready", "kneel_aim", "kneel_fire", "run", "crouch_walk", "prone_crawl", "prone_aim", "throw_grenade", "to_prone", "from_prone")}
    off = rest_offsets(lib["run"]["names"], lib["run"]["parents"]); made, speed = {}, {}
    for n in ("run", "crouch_walk", "prone_crawl"): made[n], speed[n] = place(lib[n])
    made["idle"] = lower(lib["idle_ready"], off, 34); made["cover"] = lib["kneel_aim"]; made["prone"] = lib["prone_aim"]; made["throw"] = lib["throw_grenade"]; made["emerge"], _ = place(lib["from_prone"])
    aim = stand_aim(lib["idle_ready"], lib["kneel_aim"], off); made["aim"] = aim
    made["fire"] = recoil(aim, off, [0], 12, 1.6, 0); made["burst"] = recoil(aim, off, [0, 3, 6, 9], 12, 0.9, 1)
    Z, X, Y = [0, 0, 1], [1, 0, 0], [0, 1, 0]
    down = {"Spine2": [(Z, -8)], "Head": [(Z, -14)], "RightArm": [(X, 18), (Z, -42)], "RightForeArm": [(Z, -28)]}
    up = {"Spine2": [(Z, -5)], "Head": [(Z, -12)], "RightArm": [(X, 10), (Z, -20)], "RightForeArm": [(Z, 10)]}
    made["reload"] = keyed(aim, off, [(0, {}, (0, 0, 0)), (10, down, (0, -.02, 0)), (22, up, (0, -.02, 0)), (34, down, (0, -.02, 0)), (48, up, (0, -.02, 0)), (60, {}, (0, 0, 0))], 61)
    made["flinch"] = keyed(aim, off, [(0, {}, (0, 0, 0)), (4, {"Spine1": [(Z, -16), (Y, 10)], "Head": [(Z, -10)], "LeftUpLeg": [(Z, 10)], "RightUpLeg": [(Z, 12)], "LeftLeg": [(Z, -18)], "RightLeg": [(Z, -20)]}, (-.03, -.06, 0)), (15, {}, (0, 0, 0))], 16)
    # Falls: hit, knees give, down on the back or on the face, settle. Limbs are turned from the rest pose in the upright body's axes, the hips last.
    rest = dict(aim); rest["q"] = rest_turns(aim["names"])[None].copy(); rest["root"] = aim["root"][:1].copy()
    give = {"Spine1": [(Z, -10)], "Head": [(Z, 16)], "LeftUpLeg": [(Z, 42)], "RightUpLeg": [(Z, 30)], "LeftLeg": [(Z, -78)], "RightLeg": [(Z, -70)], "LeftArm": [(X, -14)], "RightArm": [(X, 30), (Z, -20)]}
    back = {"Head": [(Y, 38)], "LeftUpLeg": [(X, -8), (Z, 34)], "LeftLeg": [(Z, -66)], "RightUpLeg": [(X, 14)], "RightLeg": [(Z, -8)], "LeftArm": [(X, -34)], "LeftForeArm": [(X, -30)], "RightArm": [(X, 48)], "RightForeArm": [(Z, 34)], "Hips": [(Y, 10), (Z, 80)], "Gun": 25}
    flat = {**back, "LeftUpLeg": [(X, -20), (Z, 16)], "LeftLeg": [(Z, -38)], "Hips": [(Y, 10), (Z, 90)]}
    made["die"] = keyed(aim, off, [(0, {}, (0, 0, 0)), (4, {"Spine1": [(Z, 14)], "Head": [(Z, 14)]}, (-.05, 0, 0)), (12, give, (-.16, -.34, 0)), (25, back, (-.55, -.7, 0), rest), (31, flat, (-.6, -.72, 0), rest)], 36, ground=True)
    face = {"Head": [(Y, -60)], "LeftUpLeg": [(X, -16)], "LeftLeg": [(Z, -10)], "RightUpLeg": [(X, 20), (Z, 24)], "RightLeg": [(Z, -50)], "LeftArm": [(X, -70)], "LeftForeArm": [(X, -34)], "RightArm": [(X, 10)], "Hips": [(Y, -24), (Z, -86)], "Gun": -20}
    made["die_face"] = keyed(aim, off, [(0, {}, (0, 0, 0)), (4, {"Spine1": [(Z, -16)], "Head": [(Z, -20)]}, (0, -.03, 0)), (15, {**give, "Spine1": [(Z, -34)], "Head": [(Z, -26)]}, (.06, -.42, .03)), (26, {**face, "Hips": [(Y, -24), (Z, -76)]}, (.5, -.7, .05), rest), (32, face, (.54, -.74, .05), rest)], 38, ground=True)
    # Build 4 (critic 3.5): one parts list for every soldier; the rifle is a part so it can be stowed, the limbs and head so they can be lost.
    PARTS = [{"name": "rifle", "joints": ["Rifle"]},
             {"name": "arm_l", "joints": ["LeftArm", "LeftForeArm", "LeftHand", "LeftHandThumb1", "LeftHandIndex1", "LeftHandIndex2", "LeftArmTwist", "LeftForeArmTwist", "LeftHandThumb2", "LeftHandMiddle1", "LeftHandMiddle2"]},
             {"name": "arm_r", "joints": ["RightArm", "RightForeArm", "RightHand", "RightHandThumb1", "RightHandIndex1", "RightHandIndex2", "RightArmTwist", "RightForeArmTwist", "RightHandThumb2", "RightHandMiddle1", "RightHandMiddle2"]},
             {"name": "leg_l", "joints": ["LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToeBase"]},
             {"name": "leg_r", "joints": ["RightUpLeg", "RightLeg", "RightFoot", "RightToeBase"]},
             {"name": "head", "joints": ["Head"]}]
    made["dig"] = stroke(aim, off, DIG)
    made["ride"] = ride(made["idle"], off)  # Build 5 (item 7): seated on the truck's bench
    made["slide"] = slide(aim, off)  # Build 5 (gaps): the slide, for the driven man (the picture plays it while the rules say he slides; loaded as an extra clip)
    for kind in KINDS:
        names = [n for n in made if not (n == "burst" and kind == "soldier_rifle") and not (n == "fire" and kind == "soldier_gunner")]
        for n in names: write(os.path.join(ANIM, f"{kind}_{n}.wlanim"), made[n])
        acts = {"Idle": {"clip": "idle"}, "Walk": {"clip": "crouch_walk", "speed": round(speed["crouch_walk"], 3)}, "Run": {"clip": "run", "speed": round(speed["run"], 3)}, "Crawl": {"clip": "prone_crawl", "speed": round(speed["prone_crawl"], 3)},
                "TakeCover": {"clip": "cover"}, "Aim": {"clip": "aim"}, "Fire": {"clip": "burst" if kind == "soldier_gunner" else "fire"}, "Reload": {"clip": "reload"}, "Throw": {"clip": "throw"}, "Emerge": {"clip": "emerge"}, "Flinch": {"clip": "flinch"},
                "Wounded": {"clip": "prone"}, "Dead": {"clip": "die", "hold": True, "others": ["die_face"]}, "Dig": {"clip": "dig"}, "Ride": {"clip": "ride"}}
        json.dump({"height": 1.85, "radius": 0.4, "acts": acts, "parts": PARTS, "sockets": {"muzzle": "Rifle", "load": "Spine2", "head": "Head"}, "muzzle": [0, MUZZLE[kind], 0.018],
                   "looks": {"standard": {}}, "glow": [0, 0, 0],
                   "paint": {"zones": "soldier", "bare": [0.07, 0.06, 0.05], "rim": [0.42, 0.38, 0.31], "number": [0.085, 1.335, 0.105, 0.085]}}, open(os.path.join(MODELS, kind + ".body.json"), "w"), indent=1)
    # Build 4: the worker (items 11, 12). His own clips on the same skeleton: arms free, no gun; the folding tool (Build 5) only while he digs.
    widle = free_arms(made["idle"], off); w = {"idle": widle, "run": free_arms(made["run"], off, swing=-step_phase(made["run"], off)), "cover": free_arms(made["cover"], off, hold=(.55, -1, .8, -.7)),
         "prone": made["prone"], "prone_crawl": made["prone_crawl"], "emerge": made["emerge"], "dig": made["dig"], "work": stroke(aim, off, WORK, 1.4)}
    w["ride"] = free_arms(ride(widle, off, lap=None), off, hold=(.35, -1, 1, -.25))  # Build 5: seated on a bench, hands on his knees
    w["flinch"] = keyed(widle, off, [(0, {}, (0, 0, 0)), (4, {"Spine1": [(Z, -16), (Y, 10)], "Head": [(Z, -10)], "LeftUpLeg": [(Z, 10)], "RightUpLeg": [(Z, 12)], "LeftLeg": [(Z, -18)], "RightLeg": [(Z, -20)]}, (-.03, -.06, 0)), (15, {}, (0, 0, 0))], 16)
    w["die"] = keyed(widle, off, [(0, {}, (0, 0, 0)), (4, {"Spine1": [(Z, 14)], "Head": [(Z, 14)]}, (-.05, 0, 0)), (12, give, (-.16, -.34, 0)), (25, back, (-.55, -.7, 0), rest), (31, flat, (-.6, -.72, 0), rest)], 36, ground=True)
    w["die_face"] = keyed(widle, off, [(0, {}, (0, 0, 0)), (4, {"Spine1": [(Z, -16)], "Head": [(Z, -20)]}, (0, -.03, 0)), (15, {**give, "Spine1": [(Z, -34)], "Head": [(Z, -26)]}, (.06, -.42, .03)), (26, {**face, "Hips": [(Y, -24), (Z, -76)]}, (.5, -.7, .05), rest), (32, face, (.54, -.74, .05), rest)], 38, ground=True)
    for n, c in w.items(): write(os.path.join(ANIM, f"worker_{n}.wlanim"), c)
    acts = {"Idle": {"clip": "idle"}, "Walk": {"clip": "run", "speed": round(speed["run"], 3)}, "Run": {"clip": "run", "speed": round(speed["run"], 3)}, "Crawl": {"clip": "prone_crawl", "speed": round(speed["prone_crawl"], 3)},
            "TakeCover": {"clip": "cover"}, "Emerge": {"clip": "emerge"}, "Flinch": {"clip": "flinch"}, "Wounded": {"clip": "prone"}, "Dead": {"clip": "die", "hold": True, "others": ["die_face"]}, "Work": {"clip": "work"}, "Dig": {"clip": "dig"}, "Ride": {"clip": "ride"}}
    json.dump({"height": 1.85, "radius": 0.4, "acts": acts, "_": "The worker (Build 4, items 11, 12): knit cap, pale smock, tool roll, empty hands. No gun: the Rifle joint carries only the shovel prop while he digs.",
               "stowed": ["rifle"], "parts": PARTS, "sockets": {"muzzle": "Rifle", "load": "Spine2", "head": "Head"}, "muzzle": [0, 0.66, 0.018], "looks": {"standard": {}}, "glow": [0, 0, 0],
               "paint": {"zones": "soldier", "bare": [0.07, 0.06, 0.05], "rim": [0.42, 0.38, 0.31], "own": [0.62, 0.60, 0.55]}}, open(os.path.join(MODELS, "worker.body.json"), "w"), indent=1)
    print({k: round(v, 2) for k, v in speed.items()}, {n: len(c["q"]) for n, c in made.items()}, {n: len(c["q"]) for n, c in w.items()})


main()
