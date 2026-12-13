"""B11 step 2: Mixamo moves -> our .wlanim clips on the 39-joint skeleton. Plain Python + numpy (CPU).

    python tools/blender/mixamo_clips.py extract           Blender -b reads the FBX files named in clips.json (once)
    python tools/blender/mixamo_clips.py calibrate         the rifle's grip, from step 1's aim clip in git -> tools/mixamo/grip.json
    python tools/blender/mixamo_clips.py [clip ...]        convert (all, or the named clips), write assets/anim and (all only) the body.json acts
    python tools/blender/mixamo_clips.py acts              write the body.json acts only, from clips.json and the speeds in report.json

Why not inside Blender: Blender is only needed to read the FBX (tools/mixamo/extract_fbx.py writes each move's joint matrices to
E:/Dirtside-data/work/mixamo/fbx/NNNN.npz); the fitting is matrix work done faster and repeatably in numpy. Settings per clip:
tools/mixamo/clips.json. The raw FBX files never go into the repo (Mixamo's terms): only these converted clips.

Per clip:
1. Turns: each joint's world turn away from Mixamo's rest is put on our joint's rest, after a swing that lines our bone up with
   Mixamo's at rest (same names: Mixamo's layout). ForeArmTwist takes half of the hand's roll about the forearm (wrists don't pinch);
   ArmTwist rides the upper arm.
2. Hips: placed from Mixamo's, scaled by hip height (ours / Mixamo's), so the whole move is Mixamo's at our size.
3. Feet: a foot is planted while it is within 3 cm of its lowest and moving under 0.15 m/s; planted feet are locked to one spot,
   the legs solved by two-bone IK (knees bend the way a knee bends). Soles go on the ground from the real boot vertices.
4. Root: in-place walks get their travel back (forward speed = the planted foot's backward speed), so the clip's GroundSpeed is
   true; one-off moves keep their travel capped at 1 m (deaths lie near where the rules put the man). Loops are cut to one cycle
   whose last frame is the first again; what is left of the seam is spread over the cycle.
5. Rifle: Mixamo holds no rifle. The rifle turns with Mixamo's holding hand (mode R: right, the grip; L: left, for throws), its
   grip on Mixamo's hand calibrated once (aim clip 0040); our hands are put on our rifle's grips by IK. The rifle hangs from our
   left hand (step 1's skeleton), so the left hand always holds it: where Mixamo's left hand leaves the rifle (reloads) ours stays
   on the handguard. stowed: put away; hips/chest: held still against that joint (the bench ride, the slide).
6. Checks (each fails the clip; tests break them once): foot slide < 3 cm, measured on the sole too for keyed moves (sole_slide), nothing > 3 cm under the ground, hands within 5 cm of
   their grips, loop seam < 5 degrees, no knee or elbow bent backwards, travel under the cap, the written file decoded the game's
   way matches within 1 mm. Results: E:/Dirtside-data/work/mixamo/report.json.
"""
import glob, json, math, os, struct, subprocess, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "mixamo"))
import skeleton as S  # noqa: E402
from glbio import Glb  # noqa: E402
from convert_old_clips import Rig, rot_min, norm, mat_to_quat, q2m, hinge_pole, read as read_clip, write as write_clip  # noqa: E402

WORK = r"E:/Dirtside-data/work/mixamo"; NPZ = os.path.join(WORK, "fbx")
ANIM, MODELS = os.path.join(ROOT, "assets", "anim"), os.path.join(ROOT, "assets", "models")
CFG = json.load(open(os.path.join(ROOT, "tools", "mixamo", "clips.json")))
GRIP = os.path.join(ROOT, "tools", "mixamo", "grip.json")
STEP1 = "d1e8c6f"   # step 1: the 39-joint skeleton, clips moved onto it; its aim and ride hold the rifle as we want it held
SOLDIERS = ("soldier_rifle", "soldier_gunner", "soldier_flame", "soldier_sergeant")
WAYS = {"ahead": np.array([1.0, 0, 0]), "back": np.array([-1.0, 0, 0]), "left": np.array([0, 0, -1.0]), "right": np.array([0, 0, 1.0])}   # +X forward, +Z his right
CAP = 1.0           # metres a one-off move may carry the body (the owner, board q62: death falls capped at about 1 m)
FPS = 30.0

NAMES, PARENTS, BIND, _, _ = S.load()
RIG = Rig(NAMES, PARENTS, BIND); IX = RIG.ix; J = len(NAMES)
BR = BIND[:, :3, :3]
TWIST_FROM = {f"{s}ForeArmTwist": (f"{s}ForeArm", f"{s}Hand") for s in ("Left", "Right")}
DIR_CHILD = {"Hips": "Spine", "Spine": "Spine1", "Spine1": "Spine2", "Spine2": "Neck", "Neck": "Head"}
for s in ("Left", "Right"):
    DIR_CHILD.update({f"{s}Shoulder": f"{s}Arm", f"{s}Arm": f"{s}ForeArm", f"{s}ForeArm": f"{s}Hand", f"{s}Hand": f"{s}HandMiddle1",
                      f"{s}HandThumb1": f"{s}HandThumb2", f"{s}HandIndex1": f"{s}HandIndex2", f"{s}HandMiddle1": f"{s}HandMiddle2",
                      f"{s}UpLeg": f"{s}Leg", f"{s}Leg": f"{s}Foot", f"{s}Foot": f"{s}ToeBase"})

# ---------------------------------------------------------------------------------------------------------------- Mixamo
RZ = np.array([[0.0, -1, 0], [1, 0, 0], [0, 0, 1]]); YUP = np.array([[1.0, 0, 0], [0, 0, 1], [0, -1, 0]]); CB = YUP @ RZ   # Blender -> game


def orthonorm(R):
    u, _, vt = np.linalg.svd(R); return u @ vt


def load_mix(seq):
    d = np.load(os.path.join(NPZ, f"{seq:04d}.npz"))
    names = [str(s) for s in d["names"]]; ix = {n: k for k, n in enumerate(names)}
    def conv(M):
        R = np.einsum("ab,...bc->...ac", CB, M[..., :3, :3]); R = R / np.linalg.norm(R, axis=-2, keepdims=True)
        return R, np.einsum("ab,...b->...a", CB, M[..., :3, 3])
    Rr, tr = conv(d["rest"]); Ra, ta = conv(d["anim"])
    return ix, Rr, tr, Ra, ta, str(d["source"])


def mirrored(ix, Rr, tr, Ra, ta):
    """The move mirrored left for right: the game's side axis (z) flipped, each world turn R -> F R F (still a turn), and Left/Right joints swapped."""
    F = np.diag([1.0, 1.0, -1.0])
    def m(R, t): return np.einsum("ab,...bc,cd->...ad", F, R, F), t * np.array([1.0, 1.0, -1.0])
    Rr, tr = m(Rr, tr); Ra, ta = m(Ra, ta)
    swap = {n: "Right" + n[4:] if n.startswith("Left") else "Left" + n[5:] if n.startswith("Right") else n for n in ix}
    return {swap[n]: k for n, k in ix.items()}, Rr, tr, Ra, ta


def turned(ix, Ra, ta, degrees, ramp):
    """v0.3.1 (v031-melee, plan 07 D.3): the move turned about the upright through his hips' first place, by `degrees` (+ to his left: about +Y, +X forward, +Z his right),
    reached over the first `ramp` frames, so he turns as he goes and the clip starts as he stands."""
    p0 = ta[0, ix["Hips"]] * np.array([1.0, 0.0, 1.0]); Ra, ta = Ra.copy(), ta.copy()
    for f in range(len(Ra)):
        a = math.radians(degrees) * min(1.0, f / max(1, ramp)); c, s = math.cos(a), math.sin(a); Ry = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
        Ra[f] = np.einsum("ab,...bc->...ac", Ry, Ra[f]); ta[f] = p0 + np.einsum("ab,...b->...a", Ry, ta[f] - p0)
    return Ra, ta


def slerp_m(A, B, t):
    if t <= 0: return A
    if t >= 1: return B
    qa, qb = mat_to_quat(A), mat_to_quat(B)
    if np.dot(qa, qb) < 0: qb = -qb
    th = math.acos(min(1.0, float(np.dot(qa, qb))))
    q = qa * (1 - t) + qb * t if th < 1e-4 else (math.sin((1 - t) * th) * qa + math.sin(t * th) * qb) / math.sin(th)
    return q2m(q)


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)


def axis_turn(a, ang):
    a = norm(a); K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + math.sin(ang) * K + (1 - math.cos(ang)) * K @ K


def two_bone(Rw, root, a, b, c, target, knee, way=None, share=1.0):
    """convert_old_clips.two_bone, on world turns: joint c on target, the bend in the plane it is in, a hinge's way if unsure."""
    P = RIG.positions(Rw, root); pa, pb, pc = P[a], P[b], P[c]
    l1, l2 = np.linalg.norm(pb - pa), np.linalg.norm(pc - pb)
    d = target - pa; dist = float(np.clip(np.linalg.norm(d), abs(l1 - l2) + 1e-5, l1 + l2 - 1e-5)); dn = norm(d)
    pole = (pb - pa) - dn * np.dot(pb - pa, dn); want = hinge_pole(RIG, Rw, a, b, knee, dn); want = want - dn * np.dot(want, dn)
    if np.linalg.norm(pole) < 0.02 or np.dot(pole, want) < 0: pole = want
    if way is not None:   # v0.3.10 (v0310-clips): the elbow or knee points this way ("share" of it), so it can't swap sides from one frame to the next
        w = np.array(way, dtype=float); w = w - dn * np.dot(w, dn); pole = norm(pole) * (1 - share) + norm(w) * share
    pole = norm(pole); ca = (l1 * l1 + dist * dist - l2 * l2) / (2 * l1 * dist); sa = math.sqrt(max(0.0, 1 - ca * ca))
    kp = pa + l1 * (ca * dn + sa * pole)
    D = rot_min(pb - pa, kp - pa)
    for k in RIG.below(a): Rw[k] = D @ Rw[k]
    P = RIG.positions(Rw, root); D = rot_min(P[c] - P[b], pa + dn * dist - P[b])
    for k in RIG.below(b): Rw[k] = D @ Rw[k]


# ---------------------------------------------------------------------------------------------------------------- the rifle grip
def decode(root, q):
    """Our clip -> world turns (N,J,3,3) and joint places (N,J,3)."""
    N = len(q); Rw = np.zeros((N, J, 3, 3)); P = np.zeros((N, J, 3))
    for t in range(N): Rw[t], P[t] = RIG.world(root[t], q[t])
    return Rw, P


def rifle_world(Rw, P):
    i = IX["Rifle"]; return Rw[i], P[i]


def calibrate():
    """Our grip (from step 1's aim, the rifle at the shoulder as the game shows it) and Mixamo's (from 0040 frame 0)."""
    out = {}
    for name in ("aim", "ride"):
        tmp = os.path.join(WORK, "ref", f"{name}.wlanim"); os.makedirs(os.path.dirname(tmp), exist_ok=True)
        open(tmp, "wb").write(subprocess.run(["git", "show", f"{STEP1}:assets/anim/soldier_rifle_{name}.wlanim"], cwd=ROOT, capture_output=True, check=True).stdout)
    c = read_clip(os.path.join(WORK, "ref", "aim.wlanim")); assert c["names"] == NAMES
    Rw, P = RIG.world(c["root"][0], c["q"][0])
    def rel(j):   # the rifle in joint j's frame
        R = Rw[IX[j]].T @ Rw[IX["Rifle"]]; t = Rw[IX[j]].T @ (P[IX["Rifle"]] - P[IX[j]]); return R, t
    (ORr, ORt), (OLr, OLt), (OCr, OCt) = rel("RightHand"), rel("LeftHand"), rel("Spine2")
    out["aim_R"] = Rw[IX["Rifle"]].tolist()
    out.update({"right_R": ORr.tolist(), "right_t": ORt.tolist(), "left_R": OLr.tolist(), "left_t": OLt.tolist(), "chest_R": OCr.tolist(), "chest_t": OCt.tolist()})
    r = read_clip(os.path.join(WORK, "ref", "ride.wlanim")); Rw, P = RIG.world(r["root"][0], r["q"][0])
    out.update({"hips_R": (Rw[0].T @ Rw[IX["Rifle"]]).tolist(), "hips_t": (Rw[0].T @ (P[IX["Rifle"]] - P[0])).tolist()})
    # Mixamo's own grip: in 0040's first frame the rifle is level, pointing along the hands (top view), sights up.
    ix, Rr, tr, Ra, ta, _ = load_mix(40)
    RH = orthonorm(Ra[0, ix["RightHand"]]); LH = orthonorm(Ra[0, ix["LeftHand"]]); d = ta[0, ix["LeftHand"]] - ta[0, ix["RightHand"]]
    b = norm(np.array([d[0], 0.0, d[2]])); up = np.array([0.0, 1, 0]); R = np.stack([np.cross(b, up), b, up], 1)
    out.update({"mix_right": (RH.T @ R).tolist(), "mix_left": (LH.T @ R).tolist(), "mix_left_at": (R.T @ d).tolist(), "mix_right_at": (R.T @ -d).tolist(),
                "_": "B11: the rifle's grip on our hands (step 1's aim, d1e8c6f) and on Mixamo's (0040 frame 0). Made by mixamo_clips.py calibrate."})
    json.dump(out, open(GRIP, "w"), indent=1); print("wrote", GRIP)


# ---------------------------------------------------------------------------------------------------------------- the model's skin (ground)
GLB = {}
def model(kind):
    if kind not in GLB:
        g = Glb(os.path.join(MODELS, f"{kind}.glb")); assert g.names == NAMES, kind
        feet = [IX[n] for n in ("LeftFoot", "RightFoot", "LeftToeBase", "RightToeBase")]
        g.boot = np.nonzero(np.isin(g.dom, feet))[0]; g.some = np.arange(0, len(g.pos), 3)
        g.norifle = np.nonzero(g.dom != IX["Rifle"])[0][::3]
        GLB[kind] = g
    return GLB[kind]


def skin_min(g, Rw, P, subset):
    """Lowest skinned point of each frame (y)."""
    vh = np.c_[g.pos[subset], np.ones(len(subset))]; out = []
    for t in range(len(Rw)):
        G = np.zeros((J, 4, 4)); G[:, :3, :3] = Rw[t]; G[:, :3, 3] = P[t]; G[:, 3, 3] = 1
        Sm = G @ g.IBM; v = np.zeros((len(subset), 3))
        for k in range(4): v += g.weights[subset, k:k + 1] * np.einsum("vab,vb->va", Sm[g.joints[subset, k]][:, :3, :], vh)
        out.append(v[:, 1].min())
    return np.array(out)


# ---------------------------------------------------------------------------------------------------------------- one clip
def retarget(name, c, who):
    grip = json.load(open(GRIP)); G = {k: np.array(v) for k, v in grip.items() if k != "_"}
    ix, Rr, tr, Ra, ta, src = load_mix(c["seq"])
    if c.get("mirror"): ix, Rr, tr, Ra, ta = mirrored(ix, Rr, tr, Ra, ta)   # v0.1.2 (Wave 3 join): one Mixamo file for both sides
    if c.get("turn"): Ra, ta = turned(ix, Ra, ta, *c["turn"])   # v0.3.1 (v031-melee): a forward move turned to his side over its first frames (a dive clear of a charge)
    a, b = c.get("frames", [0, len(Ra) - 1]); Ra, ta = Ra[a:b + 1], ta[a:b + 1]; N = len(Ra)
    mode, loops, travel = c["mode"], c["loop"], c.get("travel", "none" if c["loop"] else "keep")
    # 1. rest alignment
    A = {}
    for j, n in enumerate(NAMES):
        if n not in ix or n == "Rifle": continue
        ch = DIR_CHILD.get(n)
        A[j] = rot_min(BIND[IX[ch]][:3, 3] - BIND[j][:3, 3], tr[ix[ch]] - tr[ix[n]]) if ch and ch in ix else np.eye(3)
    hip_mix = 0.5 * (tr[ix["LeftUpLeg"], 1] + tr[ix["RightUpLeg"], 1]); hip_our = 0.5 * (BIND[IX["LeftUpLeg"]][1, 3] + BIND[IX["RightUpLeg"]][1, 3])
    sc = hip_our / hip_mix
    T = ta * sc   # Mixamo's joints at our size
    # 3a. planted feet and the forward speed of in-place walks
    feet = {s: T[:, ix[f"{s}Foot"]].copy() for s in ("Left", "Right")}
    toes = {s: T[:, ix[f"{s}ToeBase"]] for s in ("Left", "Right")}
    def vel(p):
        return (np.roll(p, -1, 0) - np.roll(p, 1, 0)) * FPS / 2 if loops else np.gradient(p, axis=0) * FPS
    planted = {s: feet[s][:, 1] < feet[s][:, 1].min() + 0.03 for s in feet}   # low; still is tested once the travel is back
    speed = 0.0; way = WAYS[c.get("way", "ahead")]   # v0.3.9 (v039-motions): a walk backwards or sideways travels that way
    if travel == "walk":
        vs = []
        for s in feet:
            vx = -vel(feet[s]) @ way; vs += list(vx[planted[s]])
        speed = float(np.median(vs)) if vs else 0.0
        if speed < 0.05: raise SystemExit(f"{name}: an in-place walk with no forward speed")
    shift = np.outer(speed * np.arange(N) / FPS, way)
    if travel != "walk":   # standing moves: planted while low and still. A walk's stance foot is planted while low.
        for s in feet:
            v = np.linalg.norm(vel(feet[s])[:, [0, 2]], axis=1); planted[s] &= v < 0.3   # slow shuffles and pivots lock too
    # a loop's cycle: Mixamo's file either ends on its first frame again (closing) or stops one frame short of it
    def turn_deg(A_, B_): return math.degrees(math.acos(np.clip((np.trace(A_.T @ B_) - 1) / 2, -1, 1)))
    closing = max(turn_deg(Ra[0, k], Ra[-1, k]) for k in range(Ra.shape[1])) < 5
    period = N - 1 if closing else N; cycle = speed * period / FPS * way
    # lock: each planted run of frames stands on one spot. A loop is laid out three cycles long first, so a stance over the seam
    # is one stance and the cycle still closes.
    target = {}
    for s in feet:
        p = feet[s] + shift; pl = planted[s]
        if loops: p = np.concatenate([p[:period] - cycle, p[:period], p[:period] + cycle]); pl = np.concatenate([pl[:period]] * 3)
        out = p.copy(); runs = []; t = 0; M_ = len(p)
        while t < M_:
            if pl[t]:
                u = t
                while u + 1 < M_ and pl[u + 1]: u += 1
                runs.append((t, u)); t = u + 1
            else: t += 1
        for t0, t1 in runs:   # only along the ground: the heel still lifts as it rolls onto the toe
            spot = p[t0:t1 + 1, [0, 2]].mean(0)
            for t in range(max(0, t0 - 2), min(M_, t1 + 3)):
                w = 1.0 if t0 <= t <= t1 else 1.0 - min(abs(t - t0), abs(t - t1)) / 3.0
                out[t, [0, 2]] = out[t, [0, 2]] * (1 - w) + spot * w
        if loops:
            out = out[period:2 * period]
            if closing: out = np.concatenate([out, out[:1] + cycle])
        target[s] = out
    # rifle grip on Mixamo's hands
    hold = {"R": "R", "L": "L"}.get(mode); one_hand = False
    tube = c.get("tube") if mode == "T" else None   # v0.1.6 (fp): the launcher's tube on his right shoulder (tube_place)
    # review: how much both hands hold the rifle, per frame, eased over about a third of a second. Taken frame by frame, a hand
    # leaving the rifle (a reload, a flinch) swung it 20-30 degrees in two frames (a snap of up to 500 deg/s).
    W2 = np.ones(N)
    if hold or tube == "aim":
        for t in range(N):
            if hold in ("R", None): m_ = np.linalg.norm(ta[t, ix["RightHand"]] + orthonorm(Ra[t, ix["RightHand"]]) @ G["mix_right"] @ G["mix_left_at"] - ta[t, ix["LeftHand"]]) * sc
            else: m_ = np.linalg.norm(ta[t, ix["LeftHand"]] + orthonorm(Ra[t, ix["LeftHand"]]) @ G["mix_left"] @ G["mix_right_at"] - ta[t, ix["RightHand"]]) * sc
            W2[t] = 1.0 - smoothstep(0.12, 0.22, m_)
        k = 5; box = np.ones(2 * k + 1) / (2 * k + 1)
        for _ in range(2): W2 = np.convolve(np.pad(W2, k, mode="wrap" if loops else "edge"), box, mode="valid")
    Rw_all = np.zeros((N, J, 3, 3)); root_all = np.zeros((N, 3)); misses = []
    for t in range(N):
        Rw = np.zeros((J, 3, 3))
        for j, n in enumerate(NAMES):
            if j in A: Rw[j] = orthonorm(Ra[t, ix[n]] @ Rr[ix[n]].T @ A[j] @ BR[j])
            else: p = PARENTS[j]; Rw[j] = Rw[p] @ BR[p].T @ BR[j]
        P = RIG.positions(Rw, np.zeros(3))
        mid_our = 0.5 * (P[IX["LeftUpLeg"]] + P[IX["RightUpLeg"]]); mid_mix = 0.5 * (T[t, ix["LeftUpLeg"]] + T[t, ix["RightUpLeg"]]) + shift[t]
        root = mid_mix - mid_our
        for s in ("Left", "Right"):
            keep = {k: Rw[k].copy() for k in RIG.below(IX[f"{s}Foot"])}
            two_bone(Rw, root, IX[f"{s}UpLeg"], IX[f"{s}Leg"], IX[f"{s}Foot"], target[s][t], True)
            for k, R in keep.items(): Rw[k] = R
        # 5. the rifle
        P = RIG.positions(Rw, root); Rifle = None
        if hold:
            mR, mL = orthonorm(Ra[t, ix["RightHand"]]), orthonorm(Ra[t, ix["LeftHand"]])
            if hold == "R":
                Rm = mR @ G["mix_right"]; miss = np.linalg.norm(ta[t, ix["RightHand"]] + Rm @ G["mix_left_at"] - ta[t, ix["LeftHand"]]) * sc
                other = ta[t, ix["LeftHand"]] - ta[t, ix["RightHand"]]; at = G["mix_left_at"]
            else:
                Rm = mL @ G["mix_left"]; miss = np.linalg.norm(ta[t, ix["LeftHand"]] + Rm @ G["mix_right_at"] - ta[t, ix["RightHand"]]) * sc
                other = ta[t, ix["RightHand"]] - ta[t, ix["LeftHand"]]; at = G["mix_right_at"]
            w = 0.0 if one_hand else float(W2[t])
            if w > 0:   # both hands on: the bore onto the line between Mixamo's hands
                Rm = slerp_m(Rm, rot_min(Rm @ at, other) @ Rm, w)
                if c.get("level"):   # sights turned up about the bore (a clip whose hands sit off Mixamo's rifle grip)
                    bo = Rm[:, 1]; z = Rm[:, 2]; upp = np.array([0.0, 1, 0]) - bo * bo[1]
                    if np.linalg.norm(upp) > 1e-6:
                        upp = norm(upp); ang = math.atan2(np.dot(np.cross(z, upp), bo), np.dot(z, upp)); Rm = axis_turn(bo, ang * w) @ Rm
            hand = "Right" if hold == "R" else "Left"
            O_R, O_t = (G["right_R"], G["right_t"]) if hold == "R" else (G["left_R"], G["left_t"])
            Rifle = Rm; at_rifle = P[IX[f"{hand}Hand"]] + Rw[IX[f"{hand}Hand"]] @ O_t   # where it is with the hand as it is
            # the rifle's place: kept where Mixamo's hand holds it (the hand's own place), its turn from Mixamo's hand
            rifle_pos = P[IX[f"{hand}Hand"]] + (Rifle @ O_R.T) @ O_t
            wt = {"Right": 1.0 if hold == "R" else w, "Left": 1.0}   # the left hand always: the rifle hangs from it
        elif mode == "LF":   # crawling: the rifle level along the body, pointing ahead, carried by the handguard in the left hand
            fwd = P[IX["Spine2"]] - P[0]; fwd[1] = 0; fwd = norm(fwd); cur = G["aim_R"][:, 1].copy(); cur[1] = 0
            Rifle = rot_min(norm(cur), fwd) @ G["aim_R"]
            rifle_pos = P[IX["LeftHand"]] + (Rifle @ G["left_R"].T) @ G["left_t"]; wt = {"Right": 0.0, "Left": 1.0}
        elif mode in ("hips", "chest"):   # hips: still against the hips (the bench ride); chest: at the chest, kept level and pointing ahead (the slide)
            j = 0 if mode == "hips" else IX["Spine2"]; Rifle = Rw[j] @ G[f"{mode}_R"]; rifle_pos = P[j] + Rw[j] @ G[f"{mode}_t"]
            if mode == "chest":
                cur = G["aim_R"][:, 1].copy(); cur[1] = 0; Rifle = rot_min(norm(cur), np.array([1.0, 0, 0])) @ G["aim_R"]
            wt = {"Right": 1.0, "Left": 1.0}
        if tube:
            misses.append(tube_place(name, c, tube, t, Rw, root, P, Ra, ta, ix, G, W2, N))
        elif Rifle is not None:
            # our hands onto our rifle. Where our left arm can't reach the rifle where Mixamo holds it, the rifle moves toward
            # the left hand (it hangs from it in the game), and the right hand follows: a few rounds settle both.
            for _ in range(4):
                for s in ("Right", "Left"):
                    O_R, O_t = (G["right_R"], G["right_t"]) if s == "Right" else (G["left_R"], G["left_t"])
                    handR = Rifle @ O_R.T; handP = rifle_pos - handR @ O_t
                    P = RIG.positions(Rw, root); cur = P[IX[f"{s}Hand"]]
                    tgt = cur + wt[s] * (handP - cur); hR = slerp_m(Rw[IX[f"{s}Hand"]], handR, wt[s])
                    two_bone(Rw, root, IX[f"{s}Arm"], IX[f"{s}ForeArm"], IX[f"{s}Hand"], tgt, False)
                    D = hR @ Rw[IX[f"{s}Hand"]].T
                    for k in RIG.below(IX[f"{s}Hand"]): Rw[k] = D @ Rw[k]
                Rw[IX["Rifle"]] = Rifle; P = RIG.positions(Rw, root); off = P[IX["Rifle"]] - rifle_pos
                if np.linalg.norm(off) < 0.003: break
                rifle_pos = rifle_pos + off
            right_at = rifle_pos - (Rifle @ G["right_R"].T) @ G["right_t"]
            misses.append(float(np.linalg.norm(P[IX["RightHand"]] - right_at)) if wt["Right"] > 0.99 else 0.0)
        else:
            p = IX["LeftHand"]; Rw[IX["Rifle"]] = Rw[p] @ BR[p].T @ BR[IX["Rifle"]]
        # 1b. twist joints
        for s in ("Left", "Right"):
            f, h = IX[f"{s}ForeArm"], IX[f"{s}Hand"]; tw = IX[f"{s}ForeArmTwist"]
            D = (Rw[f] @ BR[f].T).T @ (Rw[h] @ BR[h].T)   # the hand's turn against the forearm's, in rest space
            ax = norm(BIND[h][:3, 3] - BIND[f][:3, 3]); qd = mat_to_quat(D); qd = qd if qd[3] >= 0 else -qd; tw_ang = 2 * math.atan2(float(np.dot(qd[:3], ax)), qd[3])
            Rw[tw] = (Rw[f] @ BR[f].T) @ axis_turn(ax, 0.5 * tw_ang) @ BR[tw]
            at_ = IX[f"{s}ArmTwist"]; a_ = IX[f"{s}Arm"]; Rw[at_] = Rw[a_] @ BR[a_].T @ BR[at_]
        Rw_all[t] = Rw; root_all[t] = root
    return dict(Rw=Rw_all, root=root_all, closing=closing, speed=speed, scale=sc, source=src, frames=[a, b], planted=planted, misses=misses, loops=loops, travel=travel, mode=mode, way=way)


# ---------------------------------------------------------------------------------------------------------------- the launcher's tube
# v0.1.6 (fp, owner 8 Dec 2026: "needs to be held over the shoulder not under the arm like a rifle"). Mode T: the tube rests on his right shoulder, carried and fired.
# The Rifle joint keeps its meaning for the left hand (the rifle's left grip, so the skeleton, which hangs the Rifle joint from the left hand, is unchanged); the tube's
# own frame sits TUBE_BACK behind it along the bore (CrowdPart.TubeBack, build_fp.TUBE_BACK). Per frame: the bore (aim: the rise of Mixamo's rifle line, turned onto his aim;
# ahead: his aim, level; carry: his chest's forward; each raised by "pitch" degrees; "square": the rifle's bladed chest turned to face the aim first), the tube laid on the top of his right shoulder (started at SHOULDER on the collarbone, then let down until it rests on his skin and pushed
# out of his neck, head and shoulder), then both hands put on its grips by IK: the left on the tube where the rifle's handguard would be, the right round the trigger grip.
# "reload": his right hand goes to the back of the tube (a fresh rocket) and back while the tube dips by "dip" degrees.
TUBE_BACK = 0.10                        # the tube's own origin, behind the Rifle joint along the bore (m): his left hand 0.39 m along it, the right on the grip at 0.21
TUBE_REST = -0.15                       # where along the tube (its own y) it rests on the shoulder: the rubber pad (build_lasers.build_tube), 0.36 m behind the grip
TUBE_R = 0.05                           # the tube's radius with its clamp bands
TUBE_SPAN = (-0.62, 0.55)               # the tube's length, its own y
SHOULDER = np.array([-0.005, 1.545, 0.17])   # start: above his right collarbone (bind, m; +X forward, +Z right)
GRIP_R = np.array([0.0, 0.206 - TUBE_BACK + 0.012, -0.058 + 0.030])  # the tube's trigger grip (its own y 0.206, z -0.058) against the rifle's pistol grip (-0.012, -0.030), Rifle joint frame
REAR = np.array([0.075, -0.55, -0.02])   # reloading, his right hand at the back of the tube (tube's own frame)
SHOULDER_JOINTS = ("Spine1", "Spine2", "Neck", "RightShoulder", "RightArm", "RightArmTwist")   # what the tube rests on
HEAD_JOINTS = ("Head",)                                                                # what leans aside from it
_TUBE_SKIN = {}


def tube_skin(Rw, P, which):
    """His chest and right shoulder ("rest"), or his neck and head ("head"), as posed: the points the tube rests on, or must never pass through."""
    if which not in _TUBE_SKIN:
        g = model("soldier_rifle"); sub = np.nonzero(np.isin(g.dom, [IX[n] for n in (SHOULDER_JOINTS if which == "rest" else HEAD_JOINTS)]))[0]
        _TUBE_SKIN[which] = (g, sub, np.c_[g.pos[sub], np.ones(len(sub))])
    g, sub, vh = _TUBE_SKIN[which]
    G4 = np.zeros((J, 4, 4)); G4[:, :3, :3] = Rw; G4[:, :3, 3] = P; G4[:, 3, 3] = 1; Sm = G4 @ g.IBM; v = np.zeros((len(sub), 3))
    for k in range(4): v += g.weights[sub, k:k + 1] * np.einsum("vab,vb->va", Sm[g.joints[sub, k]][:, :3, :], vh)
    return v


def tube_pen(O, bore, V):
    """How far the deepest point of V is inside the tube (m; <= 0: none), and the push square to the bore that takes the tube off it."""
    d = V - O; s = d @ bore; m = (s > TUBE_SPAN[0]) & (s < TUBE_SPAN[1])
    if not m.any(): return 0.0, np.zeros(3)
    rp = d[m] - np.outer(s[m], bore); dist = np.linalg.norm(rp, axis=1) + 1e-9; pen = TUBE_R - dist; k = int(np.argmax(pen))
    return float(pen[k]), -rp[k] / dist[k] * (pen[k] + 0.0005)


def tube_rest(A, bore, up, V):
    """The tube's axis point: let down from well above A (along up) until it touches V, then out of whatever it touches, square to the bore."""
    O = A + up * 0.12
    for _ in range(60):
        pen, push = tube_pen(O - up * 0.004, bore, V)
        if pen > 0: break
        O = O - up * 0.004
    for _ in range(20):
        pen, push = tube_pen(O, bore, V)
        if pen <= 0.0005: break
        O = O + push
    return O


def tube_place(name, c, tube, t, Rw, root, P, Ra, ta, ix, G, W2, N):
    """Mode T for frame t: the tube on his right shoulder and his hands on it (Rw changed in place). Returns how far a hand is off its grip (m)."""
    S2, RS = IX["Spine2"], IX["RightShoulder"]; u = t / max(1, N - 1); Y = np.array([0.0, 1, 0])
    if c.get("square") is not None:   # the rifle's bladed stance squared up to the aim ("square": the chest's turn left of the aim, degrees), his head kept looking where it looked
        f = (Rw[S2] @ BR[S2].T) @ np.array([1.0, 0, 0]); delta = math.radians(c["square"]) - math.atan2(-f[2], f[0])
        for j, share in (("Spine", 0.3), ("Spine1", 0.3), ("Spine2", 0.4)):
            D = axis_turn(Y, share * delta)
            for k in RIG.below(IX[j]): Rw[k] = D @ Rw[k]
        D = axis_turn(Y, -delta)
        for k in RIG.below(IX["Neck"]): Rw[k] = D @ Rw[k]
        P = RIG.positions(Rw, root)
    C = Rw[S2] @ BR[S2].T
    bump = float(smoothstep(0.15, 0.35, u) * (1 - smoothstep(0.7, 0.9, u))) if c.get("reload") else 0.0
    if tube == "aim":   # along the line Mixamo's hands hold the rifle on (its pitch kept, the roll levelled)
        mR = orthonorm(Ra[t, ix["RightHand"]]); Rm = mR @ G["mix_right"]; other = ta[t, ix["LeftHand"]] - ta[t, ix["RightHand"]]
        Rm = slerp_m(Rm, rot_min(Rm @ G["mix_left_at"], other) @ Rm, float(W2[t])); b = norm(Rm[:, 1].copy())
        bore = np.array([math.sqrt(max(0.0, 1 - b[1] * b[1])), b[1], 0.0])   # its rise kept, turned onto his aim (the clip's forward: the rules aim along the body's turn)
    elif tube == "ahead":   # along his aim (the clip's forward), level before "pitch"
        bore = np.array([1.0, 0, 0])
    else:   # carry: along his chest's forward
        f = C @ np.array([1.0, 0, 0]); f[1] = 0; bore = norm(f)
    pitch = math.radians(c.get("pitch", 0.0) - c.get("dip", 0.0) * bump)
    flat = np.array([bore[0], 0.0, bore[2]]); flat = norm(flat) if np.linalg.norm(flat) > 1e-6 else np.array([1.0, 0, 0]); side = norm(np.cross(flat, np.array([0.0, 1, 0])))
    bore = axis_turn(side, pitch) @ bore
    right = norm(np.cross(bore, np.array([0.0, 1, 0]))); up = np.cross(right, bore); Tm = np.stack([right, bore, up], 1)
    Cs = Rw[RS] @ BR[RS].T; A = P[RS] + Cs @ (SHOULDER - BIND[RS][:3, 3])
    O = tube_rest(A, bore, up, tube_skin(Rw, P, "rest")) - bore * TUBE_REST
    # His head leans left, off the tube (the rifle's aim had his cheek down on the stock where the tube now is): turned at the neck about the bore, a little more each
    # step, until no point of his head or neck is inside it.
    lean = 0.0
    if c.get("upright", c.get("square") is not None):   # his head up off the rifle's stock, looking along the tube (it lay down on the stock, where the tube now lies)
        H = IX["Head"]; Hr = Rw[H] @ BR[H].T; hf, hu = Hr @ np.array([1.0, 0, 0]), Hr @ Y
        want_f = norm(np.array([bore[0], 0.0, bore[2]])); src = np.stack([hf, hu, np.cross(hf, hu)], 1); src = orthonorm(src)
        dst = orthonorm(np.stack([want_f, Y, np.cross(want_f, Y)], 1)); D = dst @ src.T; nk = IX["Neck"]
        for k in RIG.below(nk): Rw[k] = D @ Rw[k]
    nk = IX["Neck"]; base = {k: Rw[k].copy() for k in RIG.below(nk)}
    def leaned(a):   # his neck and head turned a degrees to the left about the bore; how far the tube is then inside his head
        D = axis_turn(bore, -math.radians(a))
        for k, R0 in base.items(): Rw[k] = D @ R0
        return tube_pen(O, bore, tube_skin(Rw, RIG.positions(Rw, root), "head"))[0]
    if leaned(0.0) > 0.002:   # the least lean that clears (in steps, then halved twice), so it eases from frame to frame
        hi = 3.0
        while hi < 48 and leaned(hi) > 0.002: hi += 3.0
        lo = hi - 3.0
        for _ in range(3):
            mid = 0.5 * (lo + hi)
            if leaned(mid) > 0.002: lo = mid
            else: hi = mid
        leaned(hi); lean = hi
    Q = O + Tm @ np.array([0.0, TUBE_BACK, 0.0])   # the Rifle joint
    for _ in range(3):
        for s, at, R_, t_ in (("Left", Q, G["left_R"], G["left_t"]), ("Right", Q + Tm @ GRIP_R, G["right_R"], G["right_t"])):
            handR = Tm @ R_.T; handP = at - handR @ t_
            if s == "Right" and bump > 0: handP = handP + bump * ((O + Tm @ REAR) - handP)
            two_bone(Rw, root, IX[f"{s}Arm"], IX[f"{s}ForeArm"], IX[f"{s}Hand"], handP, False)
            D = handR @ Rw[IX[f"{s}Hand"]].T
            for k in RIG.below(IX[f"{s}Hand"]): Rw[k] = D @ Rw[k]
        Rw[IX["Rifle"]] = Tm
    P2 = RIG.positions(Rw, root); miss_l = float(np.linalg.norm(P2[IX["Rifle"]] - Q))
    right_at = (Q + Tm @ GRIP_R) - (Tm @ G["right_R"].T) @ G["right_t"]; miss_r = float(np.linalg.norm(P2[IX["RightHand"]] - right_at)) if bump < 0.01 else 0.0
    TUBE_LOG.append((name, t, O.tolist(), miss_l, miss_r, lean))
    return max(miss_l, miss_r)


TUBE_LOG = []


# ---------------------------------------------------------------------------------------------------------------- keyed moves
# v0.3.10 (v0310-clips): what Mixamo has no move for (a crank turned, a rope slid down, a bomb held up under a wing), put on a Mixamo stance by keys. Every key is [seconds, value ...]; between
# keys it eases; a loop's keys go round (the last one leads back to the first). All of it on our skeleton, feet and hands held by the same IK as everything else.
#   first   seconds his first frame is held, last: his last (as long again as the keys need)
#   flow    true: a loop's keys run through without stopping at each (a crank, a sway)
#   back    the move run backwards
#   slow    times as long
#   hips    [s, ahead, up, right]: his hips moved, his feet staying where they stand
#   knees   with "hips": his knees go straight ahead and this much outward (0.2) as he goes down (without it they follow his stance, and may swap sides in a deep squat)
#   feet    {"Left"|"Right": [[s, ahead, up, right, toe]]}: an ankle held there, its toe so many degrees down (0: the sole flat; a flat sole is 0.067 under the ankle)
#   feet_by "toe": those places are the boot's toe tip, not the ankle: the heel comes down and the toe stays where it is
#   feet_on {"Left"|"Right": [[s, 0 to 1]]}: how much of that place (0: where his stance has that foot); let go of it while the foot is in the air, or it slides
#   legs    "Left"|"Right": that leg's boot stands still from heel to toe while it is down (the converter holds the ankle, so the toe slid back as the heel came up), and the other leg walks as
#           this one does, half a cycle later (a walk whose one leg is bad in Mixamo's file)
#   hang    seconds: from then on his feet are off the floor and may go below it (he hangs on a rope past the edge): he is grounded by the time before it, and only that is looked at
#   bend    {joint: [[s, forward, right, turn]]}: degrees there (turn: + to his left)
#   look    [ahead, up, right], or keys of it: his head turned that way whatever his back does ("look_w": how much of it, 1)
#   grips   {"Left"|"Right": {"keys": [[s, ahead, up, right]], "axis": [..] (the bar he holds), or "haft": [[s, degrees]] (a tool's handle swung in the plane ahead of him: 0 ahead, 90 up), "palm": [..] (the way his palm faces), "fingers": [..] (which way they point, if not along his arm), "open": 0 to 1, "arc": [..] (a long swing bulges that way, for each metre of it), "elbow": [..] (which way it points; down and out), "on": [[s, 0 to 1]]}}: the middle of
#           his fist held on that spot ("crank": {"at": [..], "r": m, "every": s, "wide": m} in place of keys: round a crank's circle); "pace": true: the spot travels with his walk
#   from    {"clip", "frame", "seconds"}: starts as that clip of ours stands at that frame and eases into this one
TOE = np.array([0.239, -0.066, 0.0])   # the boot's toe tip from the ankle, the sole flat (m)
FIST = (0.085, 0.032)   # a bar in his fist, from the wrist: along the fingers, off the palm (m)
KEYED = ("first", "last", "back", "slow", "hips", "feet", "bend", "look", "grips", "from", "legs")


def keyed(keys, t, period=None, flow=False, arc=None):
    """The value at t seconds of [[seconds, value ...], ...], eased at each key; with a period it goes round."""
    k = np.array(keys, dtype=float)
    if period and flow and len(k) > 2:   # a smooth closed curve through the keys
        n = len(k); t = t % period; i = max([j for j in range(n) if k[j, 0] <= t + 1e-9], default=n - 1); g = lambda j: np.r_[k[j % n, 0] + period * (j // n), k[j % n, 1:]]
        if t < k[0, 0]: t += period
        p0, p1, p2, p3 = g(i - 1), g(i), g(i + 1), g(i + 2); h = p2[0] - p1[0]; u = (t - p1[0]) / h; m1, m2 = (p2[1:] - p0[1:]) / (p2[0] - p0[0]) * h, (p3[1:] - p1[1:]) / (p3[0] - p1[0]) * h
        return (2 * u ** 3 - 3 * u ** 2 + 1) * p1[1:] + (u ** 3 - 2 * u ** 2 + u) * m1 + (3 * u ** 2 - 2 * u ** 3) * p2[1:] + (u ** 3 - u ** 2) * m2
    if period: t = t % period; k = np.concatenate([k, np.r_[period + k[0, 0], k[0, 1:]][None]]) if k[-1, 0] < period + k[0, 0] - 1e-6 else k
    if t <= k[0, 0] and period and k[0, 0] > 0: t += period
    if t <= k[0, 0]: return k[0, 1:]
    for a, b in zip(k[:-1], k[1:]):
        if t <= b[0]: u = float(smoothstep(a[0], b[0], t)) if b[0] > a[0] else 1.0; return a[1:] + (b[1:] - a[1:]) * u + (np.array(arc) * float(np.linalg.norm(b[1:] - a[1:])) * math.sin(math.pi * u) if arc else 0.0)
    return k[-1, 1:]


def fist(Rw, s, axis, palm, open_, fingers=None):
    """His hand (and fingers) turned to hold a bar along axis with the palm facing palm: the world turns put into Rw. Returns the bar's place from the wrist."""
    h = IX[f"{s}Hand"]; f0 = norm(BIND[IX[f"{s}HandMiddle1"]][:3, 3] - BIND[h][:3, 3]); n0 = np.array([0, 0, 1.0 if s == "Left" else -1.0]); n0 = norm(n0 - f0 * np.dot(n0, f0))
    M0 = np.stack([f0, n0, np.cross(f0, n0)], 1); a = norm(np.array(axis, dtype=float)); n = np.array(palm, dtype=float); n = norm(n - a * np.dot(n, a))
    arm = Rw[IX[f"{s}ForeArm"]] @ BR[IX[f"{s}ForeArm"]].T @ norm(BIND[h][:3, 3] - BIND[IX[f"{s}ForeArm"]][:3, 3]); f = np.cross(n, a)
    if np.dot(f, arm if fingers is None else np.array(fingers, dtype=float)) < 0: f = -f
    # a hand rolls round a bar as far as its wrist needs: at most 40 degrees off his forearm; then, where the bar lies along the forearm, it is held askew in the fist (28 degrees at most)
    flat = arm - a * np.dot(arm, a); k = float(np.linalg.norm(flat))
    if k > 1e-3:
        off = math.atan2(float(np.dot(np.cross(flat / k, f), a)), float(np.dot(flat / k, f))); roll = axis_turn(a, (np.clip(off, -0.7, 0.7) - off) * float(smoothstep(0.15, 0.5, k))); f, n = roll @ f, roll @ n
    c = np.cross(f, n); D = np.stack([f, n, c], 1); over = math.acos(float(np.clip(np.dot(f, arm), -1, 1))) - 0.9
    if over > 0 and np.linalg.norm(np.cross(f, arm)) > 1e-6: D = axis_turn(np.cross(f, arm), min(over, 0.49)) @ D; f, n, c = D[:, 0], D[:, 1], D[:, 2]
    D = D @ M0.T; Rw[h] = D @ BR[h]
    for fi in ("Index", "Middle"):
        for k, deg in ((1, 62), (2, 130)):
            j = IX[f"{s}Hand{fi}{k}"]; Rw[j] = axis_turn(c, math.radians(deg * (1 - open_))) @ D @ BR[j]
    for k, deg in ((1, 24), (2, 48)):
        j = IX[f"{s}HandThumb{k}"]; Rw[j] = axis_turn(f, math.radians(deg * (1 - open_)) * (1 if np.dot(np.cross(f, c), n) * np.dot(D @ np.array([1.0, 0, 0]), c) > 0 else -1)) @ D @ BR[j]
    if s == "Left": r = IX["Rifle"]; Rw[r] = Rw[h] @ BR[h].T @ BR[r]
    return f * FIST[0] + n * FIST[1]


def square_arm(Rw, root, s, w=1.0):
    """His upper arm and forearm rolled so that the elbow bends about its own hinge (they came by the shortest turn from another pose, which can leave the forearm rolled right over and the
    sleeve wrung at the wrist). The joints stay where they are; w: how much of it."""
    a, b, h = IX[f"{s}Arm"], IX[f"{s}ForeArm"], IX[f"{s}Hand"]; P = RIG.positions(Rw, root); u, v = norm(P[b] - P[a]), norm(P[h] - P[b]); hinge = np.cross(u, v); k = float(np.linalg.norm(hinge))
    w *= float(smoothstep(0.1, 0.35, k))
    if w <= 0: return
    for j, d, kid in ((a, u, b), (b, v, h)):
        d0 = norm(BIND[kid][:3, 3] - BIND[j][:3, 3]); h0 = norm(np.cross(d0, np.array([1.0, 0, 0]))); h1 = norm(hinge - d * np.dot(hinge, d))
        Rw[j] = slerp_m(Rw[j], np.stack([d, h1, np.cross(d, h1)], 1) @ np.stack([d0, h0, np.cross(d0, h0)], 1).T @ BR[j], w)


def twist_joints(Rw):
    """The twist joints after a hand was turned (as retarget's 1b)."""
    for s in ("Left", "Right"):
        f, h = IX[f"{s}ForeArm"], IX[f"{s}Hand"]; D = (Rw[f] @ BR[f].T).T @ (Rw[h] @ BR[h].T); ax = norm(BIND[h][:3, 3] - BIND[f][:3, 3]); qd = mat_to_quat(D); qd = qd if qd[3] >= 0 else -qd
        ang = 2 * math.atan2(float(np.dot(qd[:3], ax)), qd[3]); Rw[IX[f"{s}ForeArmTwist"]] = (Rw[f] @ BR[f].T) @ axis_turn(ax, 0.5 * ang) @ BR[IX[f"{s}ForeArmTwist"]]
        a_, at_ = IX[f"{s}Arm"], IX[f"{s}ArmTwist"]; Rw[at_] = Rw[a_] @ BR[a_].T @ BR[at_]


def boot_points(g, s, R, at):
    """The skinned points of one boot in one pose."""
    sub = np.nonzero(np.isin(g.dom, [IX[f"{s}Foot"], IX[f"{s}ToeBase"]]))[0]; vh = np.c_[g.pos[sub], np.ones(len(sub))]; P = RIG.positions(R, at); v = np.zeros((len(sub), 3))
    G = np.zeros((J, 4, 4)); G[:, :3, :3] = R; G[:, :3, 3] = P; G[:, 3, 3] = 1; Sm = G @ g.IBM
    for k in range(4): v += g.weights[sub, k:k + 1] * np.einsum("vab,vb->va", Sm[g.joints[sub, k]][:, :3, :], vh)
    return v


def boot_step(was, v, touch=0.015):
    """How far a boot went along the ground between two poses: the least that any point touching it in both moved, or None if it was off the ground."""
    both = (v[:, 1] < touch) & (was[:, 1] < touch)
    if not both.any(): return None
    d = (v - was)[both][:, [0, 2]]; return d[np.argmin(np.linalg.norm(d, axis=1))]


def still_boot(Rw, root, s, pace, g):
    """A closing walk's one foot moved so that the part of the boot on the ground stays where it came down (Rw changed in place); in the air the foot eases back to its own path."""
    n = len(Rw) - 1; foot = IX[f"{s}Foot"]; V = [boot_points(g, s, Rw[t], root[t]) - pace * t / FPS for t in range(n)]; start = int(np.argmax([v[:, 1].min() for v in V])); low = min(v[:, 1].min() for v in V)
    V = [v - np.array([0, low, 0]) for v in V]; move = np.zeros((n + 1, 3)); down = np.zeros(n + 1, bool)
    for i in range(1, n + 1):
        a, b = (start + i - 1) % n, (start + i) % n; d = boot_step(V[a], V[b] + pace / FPS, 0.03); down[i] = d is not None; move[i] = move[i - 1] - (np.array([d[0], 0, d[1]]) if down[i] else 0)
    last = int(np.nonzero(down)[0].max())
    for i in range(last + 1, n + 1): move[i] = move[last] * (1 - smoothstep(last, n, i))
    for t in range(n + 1):
        two_bone_foot(Rw[t], root[t], s, RIG.positions(Rw[t], root[t])[foot] + move[(t - start) % n])


def two_bone_foot(R, at, s, spot):
    """A foot put on a spot by its leg, its own turn kept."""
    keep = {k: R[k].copy() for k in RIG.below(IX[f"{s}Foot"])}; two_bone(R, at, IX[f"{s}UpLeg"], IX[f"{s}Leg"], IX[f"{s}Foot"], spot, True)
    for k, v in keep.items(): R[k] = v


def same_legs(Rw, root, good, pace):
    """The other leg of a closing walk put where the good one is half a cycle later, mirrored (Rw changed in place): its foot's place from the middle of his path, and its turn."""
    N = len(Rw); n = N - 1; F = np.diag([1.0, 1.0, -1.0]); bad = "Right" if good == "Left" else "Left"; mid = float(root[:n, 2].mean())
    feet = [IX[f"{good}Foot"], IX[f"{good}ToeBase"]]; to = [IX[f"{bad}Foot"], IX[f"{bad}ToeBase"]]; P = np.array([RIG.positions(Rw[t], root[t])[feet[0]] - pace * t / FPS for t in range(n)]); G = Rw[:n].copy()
    for t in range(N):
        x = t + n / 2; a = int(math.floor(x)); u = x - a; a, b = a % n, (a + 1) % n; at = P[a] * (1 - u) + P[b] * u; at[2] = 2 * mid - at[2]
        two_bone(Rw[t], root[t], IX[f"{bad}UpLeg"], IX[f"{bad}Leg"], to[0], at + pace * t / FPS, True)
        for j, k in zip(feet, to): Rw[t, k] = F @ slerp_m(G[a, j], G[b, j], u) @ BR[j].T @ F @ BR[k]


def keyed_moves(name, c, r, kind):
    Rw, root = r["Rw"].copy(), r["root"].copy(); loops = c["loop"]
    if c.get("still"): r["loops"], r["closing"] = loops, False
    if c.get("back"): Rw, root = Rw[::-1].copy(), root[::-1].copy()
    if c.get("slow"):
        n = int(round((len(Rw) - 1) * c["slow"])) + 1; at = np.linspace(0, len(Rw) - 1, n); R2 = np.zeros((n, J, 3, 3)); r2 = np.zeros((n, 3))
        for i, x in enumerate(at):
            a = int(min(len(Rw) - 2, math.floor(x))); u = x - a; r2[i] = root[a] * (1 - u) + root[a + 1] * u
            for j in range(J): R2[i, j] = slerp_m(Rw[a, j], Rw[a + 1, j], u)
        Rw, root = R2, r2; r["speed"] /= c["slow"]
    if c.get("first"): n = int(round(c["first"] * FPS)); Rw = np.concatenate([np.repeat(Rw[:1], n, 0), Rw]); root = np.concatenate([np.repeat(root[:1], n, 0), root])
    if c.get("last"): n = int(round(c["last"] * FPS)); Rw = np.concatenate([Rw, np.repeat(Rw[-1:], n, 0)]); root = np.concatenate([root, np.repeat(root[-1:], n, 0)])
    N = len(Rw); g = model(kind); body = c.get("ground") == "body"; P0 = np.array([RIG.positions(Rw[t], root[t]) for t in range(N)])
    root[:, 1] -= float(np.percentile(skin_min(g, Rw, P0, g.norifle), 5 if body else 10))   # on the ground first, so the keys' heights are from it
    root[:, [0, 2]] -= root[0, [0, 2]]; period = (N if not r["closing"] else N - 1) / FPS if loops else None; miss = []; worst = (0.0, "", 0.0); flow = bool(c.get("flow"))
    if c.get("legs"): still_boot(Rw, root, c["legs"], r["speed"] * r["way"], g); same_legs(Rw, root, c["legs"], r["speed"] * r["way"])
    if c.get("from"):
        u = read_clip(os.path.join(ANIM, f"{kind}_{c['from']['clip']}.wlanim")); Uw, _ = decode(u["root"], u["q"]); U, ur = Uw[c["from"]["frame"]], u["root"][c["from"]["frame"]]
    for t in range(N):
        sec = t / FPS; R, at = Rw[t], root[t]; stood = RIG.positions(R, at) if c.get("feet_on") else None; stance = R.copy() if c.get("feet_on") else None   # his own feet, before the keys
        if c.get("from"):
            w = 1 - float(smoothstep(0, c["from"]["seconds"], sec))
            if w > 0:
                for j in range(J): R[j] = slerp_m(R[j], U[j], w)
                at[1] += (ur[1] + c["from"].get("up", 0) - at[1]) * w
        if c.get("hips"):
            P = RIG.positions(R, at); d = keyed(c["hips"], sec, period, flow); at += np.array([d[0], d[1], d[2]])
            if not c.get("feet"):
                for s in ("Left", "Right"):
                    keep = {k: R[k].copy() for k in RIG.below(IX[f"{s}Foot"])}; two_bone(R, at, IX[f"{s}UpLeg"], IX[f"{s}Leg"], IX[f"{s}Foot"], P[IX[f"{s}Foot"]], True, [1, 0, (-1 if s == "Left" else 1) * c["knees"]] if c.get("knees") is not None else None)
                    for k, v in keep.items(): R[k] = v
        for j, ks in c.get("bend", {}).items():
            f, side, turn = keyed(ks, sec, period, flow); D = axis_turn(np.array([0.0, 1, 0]), math.radians(turn)) @ axis_turn(np.array([1.0, 0, 0]), math.radians(side)) @ axis_turn(np.array([0.0, 0, 1]), -math.radians(f))
            for k in RIG.below(IX[j]): R[k] = D @ R[k]
        if c.get("look"):
            f = norm(np.array(keyed(c["look"], sec, period, flow) if isinstance(c["look"][0], list) else c["look"], dtype=float)); z = norm(np.cross(f, np.array([0.0, 1, 0]))); D = np.stack([f, np.cross(z, f), z], 1); w = c.get("look_w", 1.0)
            for n, part in (("Neck", 0.5), ("Head", 1.0)): R[IX[n]] = slerp_m(R[IX[n]], D @ BR[IX[n]], part * w)
        for s, ks in c.get("feet", {}).items():
            x, y, z, toe = keyed(ks, sec, period, flow); on = float(keyed(c["feet_on"][s], sec, None)[0]) if c.get("feet_on") else 1.0; D = axis_turn(np.array([0.0, 0, 1]), -math.radians(toe)); spot = np.array([x, y, z])
            if c.get("feet_by") == "toe": spot = spot - D @ TOE
            if on < 1: spot = spot * on + stood[IX[f"{s}Foot"]] * (1 - on)
            two_bone(R, at, IX[f"{s}UpLeg"], IX[f"{s}Leg"], IX[f"{s}Foot"], spot, True, [1, 0.1, 0], max(on, 0.3))
            for k in RIG.below(IX[f"{s}Foot"]): R[k] = slerp_m(stance[k], D @ BR[k], on) if on < 1 else D @ BR[k]
        for s, e in c.get("grips", {}).items():
            on = float(keyed(e["on"], sec, None)[0]) if e.get("on") else 1.0
            if on <= 0: continue
            if e.get("crank"): q = e["crank"]; a = -2 * math.pi * sec / q["every"]; bar = np.array(q["at"], dtype=float) + np.array([q["r"] * math.cos(a), q["r"] * math.sin(a), q["wide"]])
            else: bar = keyed(e["keys"], sec, period, flow, e.get("arc"))
            if e.get("pace"): bar = bar + r["speed"] * sec * r["way"]
            below = RIG.below(IX[f"{s}Arm"]); was = {k: R[k].copy() for k in below}; h = IX[f"{s}Hand"]
            hold = (e.get("axis", [0, 0, 1]), e.get("fingers"))
            if e.get("haft"): a = math.radians(keyed(e["haft"], sec, period, flow)[0]); hold = ([math.cos(a), math.sin(a), 0], [math.sin(a), -math.cos(a), 0])
            elbow = e.get("elbow", [-0.3, -0.8, -0.5 if s == "Left" else 0.5]); grip = lambda: fist(R, s, hold[0], e.get("palm", [0, -1, 0]), e.get("open", 0.0), hold[1]); off = grip()
            for _ in range(24):
                two_bone(R, at, IX[f"{s}Arm"], IX[f"{s}ForeArm"], h, bar - off, False, elbow); new = grip()
                if np.linalg.norm(new - off) < 0.001: break
                off = 0.5 * off + 0.5 * new
            square_arm(R, at, s); off = grip()
            if on > 0.99: miss.append(float(np.linalg.norm(RIG.positions(R, at)[h] + off - bar))); worst = max(worst, (miss[-1], s, round(sec, 2)))
            if on < 1:   # taking hold or letting go: the wrist part of the way from where his own arm has it, the arm solved again (blended turn by turn the elbow would break)
                hand = RIG.below(h); want = {k: R[k].copy() for k in hand}; there = RIG.positions(R, at)[h]
                for k, v in was.items(): R[k] = v
                two_bone(R, at, IX[f"{s}Arm"], IX[f"{s}ForeArm"], h, (1 - on) * RIG.positions(R, at)[h] + on * there, False, elbow, on); square_arm(R, at, s, on)
                for k in hand: R[k] = slerp_m(was[k], want[k], on)
        twist_joints(R)
    r.update(Rw=Rw, root=root); r["misses"] = miss
    if worst[0] > 0.05: print(f"{name}: his {worst[1]} hand is {worst[0] * 100:.0f} cm short at {worst[2]} s", flush=True)
    return r


def made_up(name, c, r, kind):
    """v0.3.9 (v039-motions): what Mixamo has no single move for, put together from its moves. In this order:
    still   its first frame, held for so many frames
    unturn  a turn on the spot, its whole turn (degrees, + to his left) taken out evenly: the rules turn him, the clip runs with the turn
    upper   (upper_still: its first frame only) everything above his hips from another of our clips (converted before this one), as it stands in the world; or an entry of its own
            ({"seq": ..., "frames": ...}: v039-signs), taken from Mixamo here
    lean    {joint: degrees}: bent forward there (standing), or raised off the ground (on his back)
    side    {joint: degrees}: tilted to his right there (v039-signs; - to his left)
    step    metres to his right (- left) the whole man stands from his place (v039-signs)
    raise   [up, ahead]: both wrists that much higher and further ahead than the move has them, his rifle with them (v039-signs)
    hands   {"Left"|"Right": [ahead, up, right]}: the wrist held on that spot (m, from the middle of the clip's ground place)
    pump    [metres, seconds]: those hands go down and up by so much, so often"""
    Rw, root, N = r["Rw"], r["root"], len(r["Rw"]); up = IX["Spine"]
    if c.get("still"): Rw, root, N = np.repeat(Rw[:1], c["still"], 0), np.repeat(root[:1], c["still"], 0), c["still"]; r["loops"], r["closing"] = True, False   # one frame held that long, for the hands to work over
    if c.get("unturn"):
        for t in range(N):
            D = axis_turn(np.array([0.0, 1, 0]), -math.radians(c["unturn"]) * t / (N - 1)); Rw[t] = np.einsum("ab,jbc->jac", D, Rw[t]); m = root[0] * np.array([1.0, 0, 1]); root[t] = m + D @ (root[t] - m)
        r["loops"], r["closing"], r["travel"] = True, True, "none"
    if c.get("upper"):
        if isinstance(c["upper"], dict): Uw = retarget(name, {"loop": False, **c["upper"]}, "soldier")["Rw"]
        else: u = read_clip(os.path.join(ANIM, f"{kind}_{c['upper']}.wlanim")); Uw, _ = decode(u["root"], u["q"])
        want = len(Uw) if c.get("length") == "upper" else N
        if want != N: idx = [t % N for t in range(want)]; Rw, root, N = Rw[idx].copy(), root[idx].copy(), want; r["misses"] = []
        for t in range(N):
            for k in RIG.below(up): Rw[t, k] = Uw[0 if c.get("unturn") or c.get("upper_still") else t % len(Uw)][k]
        r["misses"] = []
    for t in range(N):
        for j, deg in c.get("lean", {}).items():
            D = axis_turn(np.array([0.0, 0, 1]), -math.radians(deg))
            for k in RIG.below(IX[j]): Rw[t, k] = D @ Rw[t, k]
        for j, deg in c.get("side", {}).items():
            D = axis_turn(np.array([1.0, 0, 0]), math.radians(deg))
            for k in RIG.below(IX[j]): Rw[t, k] = D @ Rw[t, k]
        if c.get("raise"):
            at = RIG.positions(Rw[t], root[t])
            for s in ("Left", "Right"): two_bone(Rw[t], root[t], IX[f"{s}Arm"], IX[f"{s}ForeArm"], IX[f"{s}Hand"], at[IX[f"{s}Hand"]] + np.array([c["raise"][1], c["raise"][0], 0]), False)
        if c.get("hands"):
            base = np.array([root[0][0], root[0][1] - 0.12 if c.get("ground") == "body" else 0, root[0][2]]) + r["speed"] * t / FPS * r["way"]   # a lying man: from the ground under his hips (Mixamo lays him on a bed)
            dip = c["pump"][0] * 0.5 * (1 - math.cos(2 * math.pi * t / FPS / c["pump"][1])) if c.get("pump") else 0.0
            for s, at in c["hands"].items():
                two_bone(Rw[t], root[t], IX[f"{s}Arm"], IX[f"{s}ForeArm"], IX[f"{s}Hand"], base + np.array([at[0], at[1] - dip, at[2]]), False)
                h = RIG.positions(Rw[t], root[t])[IX[f"{s}Hand"]]; r.setdefault("reach", []).append(float(np.linalg.norm(h - base - np.array([at[0], at[1] - dip, at[2]]))))
    r["Rw"], r["root"] = Rw, root
    return keyed_moves(name, c, r, kind) if any(k in c for k in KEYED) else r   # v0.3.10 (v0310-clips)


def finish(name, c, r, kind):
    """Ground, travel cap, loop seam -> local turns; then the checks."""
    Rw, root = r["Rw"].copy(), r["root"].copy(); N = len(Rw); g = model(kind); report = {"frames": N}
    P = np.array([RIG.positions(Rw[t], root[t]) for t in range(N)])
    ground = c.get("ground", "feet")
    ymin = skin_min(g, Rw, P, g.norifle)
    hang = int(round(c["hang"] * FPS)) if c.get("hang") else N   # v0.3.10 (v0310-clips): from this frame on he hangs on a rope past the floor's edge
    if c.get("lift"): off = -ymin[-1]   # emerge ends standing on the ground; before that he is lower (in the trench he climbs out of)
    else: off = -float(np.percentile(ymin[:hang], 5 if ground == "body" else 10))
    root[:, 1] += off; ymin += off
    sink = c.get("sink")   # v0.3.3 (v033-pit): a Lych's pit: he goes down into the ground on purpose (the curve below), so no lift and no under-ground check
    if not c.get("lift") and not sink:   # never through the ground
        lift = np.maximum(0.0, -ymin); lift[hang:] = 0; k = 3; pad = np.pad(lift, k, mode="edge"); lift = np.maximum(lift, np.convolve(pad, np.ones(2 * k + 1) / (2 * k + 1), mode="valid"))
        root[:, 1] += lift
    h = root[:, [0, 2]] - root[0, [0, 2]]
    if r["travel"] == "still": root[:, [0, 2]] = root[0, [0, 2]]   # drawn on the spot (the rules move him)
    elif r["travel"] == "none": root[:, [0, 2]] -= np.outer(np.arange(N) / max(1, N - 1), h[-1])   # no net travel; the sway stays
    elif r["travel"] == "keep":
        far = float(np.linalg.norm(h[-1]))
        if far > CAP: root[:, [0, 2]] = root[0, [0, 2]] + h * (CAP / far)
        report["travel_m"] = round(min(far, CAP), 2); report["travel_mixamo_m"] = round(far, 2)
    root[:, [0, 2]] -= root[0, [0, 2]]
    if c.get("hold"):   # v0.3.3 (v033-pit): made as long as the rules' move (s): a looped Mixamo move ("fill": "loop") goes round again, any other holds its last frame
        want = int(round(c["hold"] * FPS)) + 1
        if N < want:
            idx = [t % N for t in range(want)] if c.get("fill") == "loop" else [min(t, N - 1) for t in range(want)]
            Rw = Rw[idx]; root = root[idx].copy(); N = want
        elif N > want: Rw = Rw[:want]; root = root[:want].copy(); N = want
    if sink:   # v0.3.3 (v033-pit): [seconds, metres] keys: added to his height (down into the pit); "drag": [seconds, metres] keys he is drawn forward (towards the bug he faces)
        ts = np.arange(N) / FPS; sk = np.array(sink, dtype=float); root[:, 1] += np.interp(ts, sk[:, 0], sk[:, 1])
        if c.get("drag"): dg = np.array(c["drag"], dtype=float); root[:, 0] += np.interp(ts, dg[:, 0], dg[:, 1])
    # local turns
    q = np.zeros((N, J, 4))
    for t in range(N):
        for k, p in enumerate(PARENTS): q[t, k] = mat_to_quat(Rw[t, k] if p < 0 else Rw[t, p].T @ Rw[t, k])
    # loops: cut to one cycle (search), then close the seam
    if r["loops"]:
        def deg(i, j): return max(2 * math.degrees(math.acos(min(1.0, abs(float(np.dot(q[i, k], q[j, k])))))) for k in range(J))
        if "cut" not in c and not r["closing"]:   # Mixamo's file has no closing frame: the cycle is all N frames, close it with frame 0
            q = np.concatenate([q, q[:1]]); end = root[0] + r["speed"] * N / FPS * r["way"]; root = np.concatenate([root, end[None]]); N += 1
        L = c.get("cut", N - 1); L = min(L, N - 1)
        def pose_err(i, j): return float(np.mean([1 - abs(np.dot(q[i, k], q[j, k])) for k in range(J)]))
        lens = range(int(L * 0.8), min(N - 1, int(L * 1.25)) + 1) if "cut" in c else [L]
        best, L = min(((s0, l) for l in lens for s0 in range(0, N - l)), key=lambda x: pose_err(x[0], x[0] + x[1]) + 0.5 * abs(root[x[0], 1] - root[x[0] + x[1], 1]))
        q = q[best:best + L + 1].copy(); root = root[best:best + L + 1].copy(); Rw = Rw[best:best + L + 1]; N = len(q)
        root[:, [0, 2]] -= root[0, [0, 2]]
        seam = max(2 * math.degrees(math.acos(min(1.0, abs(float(np.dot(q[-1, k], q[0, k])))))) for k in range(J))
        report["seam_deg"] = round(seam, 2); report["cut"] = [best, best + L]
        D = np.array([quat_mul(quat_inv(q[-1, k]), q[0, k]) for k in range(J)])   # spread what is left of the seam over the cycle
        for t in range(N):
            for k in range(J): q[t, k] = quat_mul(q[t, k], qslerp(np.array([0, 0, 0, 1.0]), D[k], t / (N - 1)))
        end = root[0] + r["speed"] * (N - 1) / FPS * r["way"]; root += np.outer(np.arange(N) / (N - 1), end - root[-1])
        if seam > 5: report.setdefault("fail", []).append(f"loop seam {seam:.1f} degrees")
    if c.get("step"): root[:, 2] += c["step"]   # v0.3.9 (v039-signs): after every recentring
    # checks, on the file as the game will read it
    Rd, Pd = decode(root, q)
    ymin = skin_min(g, Rd, Pd, g.norifle)
    if c.get("hang"): report["hangs_to_cm"] = round(float(ymin[-1]) * 100, 1)
    under = float(-ymin[:hang].min()); report["under_cm"] = round(under * 100, 1)
    air = float(ymin[0] + min(under, 0.0)); report["start_up_cm"] = round(air * 100, 1)   # v0.3.9 (v039-motions): he must start on the ground (the v0.3.1 dives came off a ledge: 1.3 m up)
    if air > 0.10: report.setdefault("fail", []).append(f"he starts {air * 100:.0f} cm up in the air")
    if under > 0.03 and not c.get("lift") and not sink: report.setdefault("fail", []).append(f"{under * 100:.1f} cm under the ground")
    slide = 0.0
    if ground == "feet" and not c.get("lift") and not sink and not c.get("unturn"):   # unturn: the rules turn him under the clip, so its feet do move against his own frame
        for s in ("Left", "Right"):
            f = Pd[:, IX[f"{s}Foot"]]; v = np.linalg.norm(np.gradient(f[:, [0, 2]], axis=0), axis=1) * FPS
            low = (f[:, 1] < f[:, 1].min() + 0.02) & (v < 0.15); t0 = None   # planted: low and still, as the lock sees it
            for t in range(N + 1):
                if t < N and low[t]:
                    if t0 is None: t0 = t
                elif t0 is not None:
                    seg = f[t0:t, [0, 2]]; slide = max(slide, float(np.linalg.norm(seg.max(0) - seg.min(0)))); t0 = None
        report["slide_cm"] = round(slide * 100, 1)
        if slide > 0.03: report.setdefault("fail", []).append(f"a planted foot slides {slide * 100:.1f} cm")
        sole, where = sole_slide(g, Rd, Pd); report["sole_cm"] = round(sole * 100, 1)
        if sole > 0.03 and any(k in c for k in KEYED): report.setdefault("fail", []).append(f"a sole slides {sole * 100:.1f} cm along the ground ({where})")   # Mixamo's own moves: told, not failed
    if r["misses"]:
        m = float(np.max(r["misses"])); report["grip_cm"] = round(m * 100, 1)
        if m > 0.05: report.setdefault("fail", []).append(f"a hand {m * 100:.1f} cm off its grip")
    bent = backwards(Rd, Pd); report["bent_back"] = bent
    if bent: report.setdefault("fail", []).append(f"knee or elbow bent backwards in {bent} frames")
    if r["travel"] == "keep" and not sink and np.linalg.norm(root[-1, [0, 2]]) > CAP + 1e-3: report.setdefault("fail", []).append("travels past the cap")
    report["speed"] = round(r["speed"], 3) if r["speed"] else 0
    return root, q, report


def sole_slide(g, Rw, P, touch=0.015):
    """v0.3.10 (v0310-clips): how far a boot goes along the ground while it touches it (m), whatever its speed (the check above takes a foot that moves for one that is in the air). Between two
    frames: the points of the boot within touch of the ground in both, and the least any of them moved (a boot that rolls over its toe keeps that toe still); added up while it stays down."""
    worst, where = 0.0, ""
    for s in ("Left", "Right"):
        gone, was, t0 = np.zeros(2), None, 0
        for t in range(len(Rw)):
            v = boot_points(g, s, Rw[t], P[t][0]); d = boot_step(was, v, touch) if was is not None else None
            if d is None: gone = np.zeros(2); t0 = t
            else: gone = gone + d
            if np.linalg.norm(gone) > worst: worst, where = float(np.linalg.norm(gone)), f"{s.lower()}, frames {t0} to {t}"
            was = v
    return worst, where


def backwards(Rw, P):
    """Frames where a knee bends forward or an elbow bends backwards (against its hinge), by more than 10 degrees."""
    n = 0
    for t in range(len(P)):
        for s in ("Left", "Right"):
            for a, b, c, knee in ((f"{s}UpLeg", f"{s}Leg", f"{s}Foot", True), (f"{s}Arm", f"{s}ForeArm", f"{s}Hand", False)):
                pa, pb, pc = P[t, IX[a]], P[t, IX[b]], P[t, IX[c]]; dn = norm(pc - pa)
                pole = (pb - pa) - dn * np.dot(pb - pa, dn)
                if np.linalg.norm(pole) < 0.03: continue   # straight
                want = hinge_pole(RIG, Rw[t], IX[a], IX[b], knee, dn); want = want - dn * np.dot(want, dn)
                if np.dot(norm(pole), norm(want)) < -0.17: n += 1; break
    return n


def quat_mul(a, b):
    ax, ay, az, aw = a; bx, by, bz, bw = b
    return np.array([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz])


def quat_inv(a): return a * np.array([-1, -1, -1, 1.0])


def qslerp(a, b, t):
    if np.dot(a, b) < 0: b = -b
    d = min(1.0, float(np.dot(a, b))); th = math.acos(d)
    r = a * (1 - t) + b * t if th < 1e-5 else (math.sin((1 - t) * th) * a + math.sin(t * th) * b) / math.sin(th)
    return r / np.linalg.norm(r)


def decoded_matches(path, root, q):
    """The written file, read back and decoded the game's way (float32), against what was written: within 1 mm."""
    c = read_clip(path); _, P1 = decode(c["root"], c["q"]); _, P0 = decode(root, q)
    return float(np.abs(P1 - P0).max())


# ---------------------------------------------------------------------------------------------------------------- run
ACTS = {  # clip -> act in body.json (others are extras the picture loads by name)
    "idle": "Idle", "walk": "Walk", "run": "Run", "prone_crawl": "Crawl", "cover": "TakeCover", "aim": "Aim", "fire": "Fire", "reload": "Reload",
    "throw": "Throw", "flare": "Flare", "emerge": "Emerge", "flinch": "Flinch", "prone": "Wounded", "die": "Dead", "dig": "Dig", "ride": "Ride", "strike": "Strike",
    "work": "Work", "lift": "Lift", "carry": "Carry", "feed": "Feed", "set_down": "SetDown", "team_carry": "TeamCarry",
    "crate_lift": "CrateLift", "crate_carry": "CrateCarry", "crate_lower": "CrateLower", "drag": "Drag",   # v0.1.2 (Wave 2 join): crates' and artillery's named moves
    "board_climb": "Board",   # v0.1.2 (Wave 3 join): drive's climb in over the tailgate
    "stack_door": "Stack", "enter_room": "EnterRoom", "window_aim": "WindowAim", "ramp": "Ramp",   # v0.1.2 (Wave 4 join): rooms' moves
    "hand_over": "Hand", "kneel_body": "Loot",   # v0.1.2 (Wave 5 join): the sergeant's Give and taking from the dead, on the humans track's clips
    "crew_lay": "Lay", "crew_load": "Load", "crew_ears": "Ears", "crew_pull": "Pull", "crew_swab": "Swab", "crew_spot": "Spot", "crew_idle": "AtPost",   # v0.1.6 (crews): a gun's crew at work
    "bandage": "Bandage", "tend": "Tend", "compress": "Compress", "drag_man": "DragMan", "dragged": "Dragged", "bear": "BearFront", "on_stretcher": "OnStretcher", "call_medic": "CallMedic", "drop_in": "DropIn", "vault": "Vault", "lean_left": "LeanLeft", "lean_right": "LeanRight", "blind_fire": "BlindFire", "signal": "Signal", "check_weapon": "CheckWeapon", "fidget": "Fidget",   # v0.3.9 (v039-motions)
    "pilot": "Pilot", "gun_seat": "GunSeat", "door_gun": "DoorGun", "door_gun_fire": "DoorGunFire", "bomb_hang": "HangBomb", "trolley_push": "PushTrolley", "winch": "TurnWinch", "plank_pin": "PinPlank", "rope_out": "RopeOut", "rope_slide": "RopeSlide", "rope_land": "RopeLand", "bear_wait": "BearWait", "door_gun_low": "DoorGunLow", "door_gun_low_fire": "DoorGunLowFire", "stretcher_on_low": "StretcherOnLow", "stretcher_on_high": "StretcherOnHigh", "stretcher_off_low": "StretcherOffLow", "stretcher_off_high": "StretcherOffHigh", "stretcher_held": "StretcherHeld",   # v0.3.10 (v0310-clips)
    "haul": "Haul"}   # v0.3.3 (v033-pit): a man hauling a mate out of a Lych's pit (a soldier with no haul clip plays Drag: the same Mixamo move)


def body_acts(who, kind, speeds):
    cfg = CFG[who]; acts = {}
    for clip, act in ACTS.items():
        if clip not in cfg: continue
        if kind == "soldier_gunner" and clip == "fire": continue
        e = {"clip": clip}
        if act in ("Walk", "Run", "Crawl", "Carry", "TeamCarry", "CrateCarry", "Ramp", "DragMan", "BearFront", "PushTrolley"): e["speed"] = speeds[clip]
        if act == "Dead": e["hold"] = True; e["others"] = [n for n in ("die_face", "die_side", "die_knees") if n in cfg]
        acts[act] = e
    if "carry_box" in cfg: acts["Carry"] = {"clip": "carry_box", "speed": speeds["carry_box"], "others": ["carry"]}   # v0.1.2 (economy): Carry a box at the chest, Carry2 a sack on the shoulder (CrowdPart picks)
    if "BearFront" in acts: acts["BearBack"] = dict(acts["BearFront"])   # v0.3.9 (v039-motions): both bearers walk the same way round
    if kind == "soldier_gunner": acts["Fire"] = {"clip": "burst"}
    if "kneel_to_stand" in cfg: acts["PopUp"] = {"clip": "kneel_to_stand"}   # v0.3.9 (v039-signs): up from behind his cover
    for act, more in (("Signal", ("signal_b", "signal_c")), ("Fidget", ("fidget_b",))):
        for k, n in enumerate(more):
            if n in cfg: acts[f"{act}{k + 2}"] = {"clip": n}
    if "flinch_b" in cfg: acts["Flinch2"] = {"clip": "flinch_b"}
    order = ["Idle", "Walk", "Run", "Crawl", "TakeCover", "Aim", "Fire", "Reload", "Throw", "Flare", "Strike", "Work", "Lift", "SetDown", "Carry", "TeamCarry", "CrateLift", "CrateCarry", "CrateLower", "Drag", "Haul", "Board", "Stack", "EnterRoom", "WindowAim", "Ramp", "Hand", "Loot", "Lay", "Load", "Ears", "Pull", "Swab", "Spot", "AtPost", "Feed", "Emerge", "Flinch", "Flinch2", "Wounded", "Dead", "Dig", "Ride"]
    order += ["Bandage", "Tend", "Compress", "DragMan", "Dragged", "BearFront", "BearBack", "OnStretcher", "CallMedic", "DropIn", "Vault", "PopUp", "LeanLeft", "LeanRight", "BlindFire", "Signal", "Signal2", "Signal3", "CheckWeapon", "Fidget", "Fidget2"]
    order += ["Pilot", "GunSeat", "DoorGun", "DoorGunFire", "DoorGunLow", "DoorGunLowFire", "HangBomb", "PushTrolley", "TurnWinch", "PinPlank", "RopeOut", "RopeSlide", "RopeLand", "BearWait", "StretcherOnLow", "StretcherOnHigh", "StretcherOffLow", "StretcherOffHigh", "StretcherHeld"]   # v0.3.10
    return {k: acts[k] for k in order if k in acts}


def write_acts(speeds):
    """Each human body.json's acts from clips.json and the clips' speeds; the rest of each file is kept as it is."""
    speeds = {"soldier": {}, "worker": {}}   # v0.3.10 (v0310-clips): measured on the clips in assets/anim: report.json stands on one PC only, and may be older than they are
    for who, kind in (("soldier", SOLDIERS[0]), ("worker", "worker")):
        for name in CFG[who]:
            p = os.path.join(ANIM, f"{kind}_{name}.wlanim")
            if os.path.exists(p): u = read_clip(p); speeds[who][name] = round(float(np.linalg.norm(u["root"][-1, [0, 2]] - u["root"][0, [0, 2]]) / ((len(u["q"]) - 1) / FPS)), 3)
    for who, kinds in (("soldier", SOLDIERS), ("worker", ("worker",))):
        for kind in kinds:
            p = os.path.join(MODELS, f"{kind}.body.json"); body = json.load(open(p)); body["acts"] = body_acts(who, kind, speeds.get(who, {}))
            json.dump(body, open(p, "w"), indent=1); open(p, "a").write("\n")
            # first person (his arms and legs play his clips, so the same acts); a clip made for the first person alone (fp_...: fp_clips.py) stays, and v0.1.2 humans W5: kinds that play his clips (CrowdKind.SameBody, SameClips)
            for other in [f"{kind}.fp", f"{kind}.legs"] + [f"{k}{v}" for k, of in SAME_CLIPS.items() if of == kind for v in ("", ".fp", ".legs")]:
                pv = os.path.join(MODELS, f"{other}.body.json")
                if not os.path.exists(pv): continue
                bv = json.load(open(pv)); own = {k: v for k, v in bv["acts"].items() if v.get("clip", "").startswith("fp_")}; bv["acts"] = {**body["acts"], **own}; json.dump(bv, open(pv, "w"), indent=1); open(pv, "a").write("\n")


SAME_CLIPS = {"soldier_officer": "soldier_sergeant", "soldier_marksman": "soldier_rifle", "soldier_shortgun": "soldier_rifle", "soldier_launcher": "soldier_rifle"}  # CrowdKind.ClipsOf


def main():
    a = sys.argv[1:]
    if a[:1] == ["extract"]:
        seqs = sorted({e["seq"] for w in ("soldier", "worker") for e in CFG[w].values() if isinstance(e, dict) and "seq" in e} | {40})
        subprocess.run([r"E:/Blender/4.2/blender.exe", "-b", "--factory-startup", "--disable-autoexec", "--python", os.path.join(ROOT, "tools", "mixamo", "extract_fbx.py"), "--", NPZ, *map(str, seqs)], check=True); return
    if a[:1] == ["calibrate"]: calibrate(); return
    if a[:1] == ["acts"]: write_acts(json.load(open(os.path.join(WORK, "report.json"))).get("_speeds", {})); return   # body.json acts only, after converting named clips
    want = set(a); rp = os.path.join(WORK, "report.json"); report = json.load(open(rp)) if os.path.exists(rp) else {}
    speeds = {w: dict(report.get("_speeds", {}).get(w, {})) for w in ("soldier", "worker")}
    bad = []
    for who, kinds in (("soldier", SOLDIERS), ("worker", ("worker",))):
        for name, c in CFG[who].items():
            if name.startswith("_") or "seq" not in c or (want and name not in want and f"{who}:{name}" not in want): continue
            r = retarget(name, c, who)
            r = made_up(name, c, r, kinds[0])
            root, q, rep = finish(name, c, r, kinds[0])
            if r.get("reach"): rep["reach_cm"] = round(max(r["reach"]) * 100, 1)
            rep.update({"seq": c["seq"], "mixamo": r["source"], "mode": c["mode"]})
            written = []
            for kind in kinds:
                if c.get("only") and kind not in c["only"]: continue   # v0.1.6 (fp): the launcher's tube clips are the rifleman's only (he wears the rifleman)
                if (name == "burst") != (kind == "soldier_gunner") and name in ("burst", "fire"): continue   # the gunner fires bursts only
                path = os.path.join(ANIM, f"{kind}_{name}.wlanim"); write_clip(path, NAMES, PARENTS, FPS, 1 if r["loops"] else 0, root.copy(), q.copy()); written.append(path)
            err = decoded_matches(written[0], root, q); rep["decode_mm"] = round(err * 1000, 2)
            if err > 0.001: rep.setdefault("fail", []).append(f"decoded {err * 1000:.1f} mm off")
            if r["speed"]: speeds[who][name] = round(float(np.linalg.norm(root[-1, [0, 2]] - root[0, [0, 2]]) / ((len(q) - 1) / FPS)), 3)
            report[f"{who}:{name}"] = rep
            print(f"{who:8s} {name:15s} {c['seq']:4d} {len(q):4d} fr  " + "  ".join(f"{k}={v}" for k, v in rep.items() if k in ("speed", "slide_cm", "sole_cm", "hangs_to_cm", "under_cm", "start_up_cm", "grip_cm", "seam_deg", "reach_cm", "travel_m", "bent_back", "decode_mm")) + (f"  FAIL: {rep['fail']}" if rep.get("fail") else ""), flush=True)
            if rep.get("fail"): bad.append(f"{who}:{name}")
    report["_speeds"] = speeds; json.dump(report, open(rp, "w"), indent=1)
    # body.json acts, written in one place (B11 critic): the rest of each file is kept as it is
    if not want: write_acts(speeds)
    if bad: print("FAILED CHECKS:", " ".join(bad)); sys.exit(1)


if __name__ == "__main__":
    main()
