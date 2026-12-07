"""B11 step 1: the human skeleton on Mixamo's layout (39 joints). Plain Python + numpy.

    python tools/mixamo/skeleton.py OLD_SKINNED.glb BASE.npz [OUT.json]

Writes tools/mixamo/skeleton.json, the one definition every human model and clip is built on: joint names in order,
parents, each joint's bind matrix (model space of the game: front +X, up +Y, right +Z; columns are the joint's axes,
its Y axis along the bone as Blender makes them) and, for the weight painting (heat_weights.py), each bone's tail.

Made once from the 29-joint skeleton the game shipped until v0.1.1 (`git show 9e64e3f:assets/models/soldier_skinned.glb`)
and the CC0 base body it was modelled on (BASE.npz from heat_weights.py --dump). What changed, and why:
- Mixamo's names, hierarchy and order of chains; new joints ArmTwist, ForeArmTwist (leaves, written per frame by the
  clip converter so shoulders and wrists don't pinch), HandThumb2, HandMiddle1, HandMiddle2 (ring and little finger
  are weighted to Middle).
- Hips and hip joints up into the pelvis (the old hip joints sat on the groin line, so thighs bent from too low);
  knees up onto the kneecap; spine moved back toward the backbone so the body bends where a man bends; shoulder
  joints up and out into the top of the arm.
- Head, neck, elbows, wrists, hands, ankles and toes stay where they were (they were right), and Rifle keeps its
  exact bind, so muzzle points and weapon data in the Rifle frame stay true.
"""
import json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "blender"))
import export_body as E  # noqa: E402

SIDES = ("Left", "Right")
ARM = ["Shoulder", "Arm", "ArmTwist", "ForeArm", "ForeArmTwist", "Hand", "HandThumb1", "HandThumb2", "HandIndex1", "HandIndex2", "HandMiddle1", "HandMiddle2"]
LEG = ["UpLeg", "Leg", "Foot", "ToeBase"]
NAMES = ["Hips", "Spine", "Spine1", "Spine2", "Neck", "Head"] + [f"Left{b}" for b in ARM] + ["Rifle"] + [f"Right{b}" for b in ARM] + [f"{s}{b}" for s in SIDES for b in LEG]
PARENT = {"Spine": "Hips", "Spine1": "Spine", "Spine2": "Spine1", "Neck": "Spine2", "Head": "Neck", "Rifle": "LeftHand"}
for s in SIDES:
    PARENT.update({f"{s}Shoulder": "Spine2", f"{s}Arm": f"{s}Shoulder", f"{s}ArmTwist": f"{s}Arm", f"{s}ForeArm": f"{s}Arm",
                   f"{s}ForeArmTwist": f"{s}ForeArm", f"{s}Hand": f"{s}ForeArm", f"{s}HandThumb1": f"{s}Hand", f"{s}HandThumb2": f"{s}HandThumb1",
                   f"{s}HandIndex1": f"{s}Hand", f"{s}HandIndex2": f"{s}HandIndex1", f"{s}HandMiddle1": f"{s}Hand", f"{s}HandMiddle2": f"{s}HandMiddle1",
                   f"{s}UpLeg": "Hips", f"{s}Leg": f"{s}UpLeg", f"{s}Foot": f"{s}Leg", f"{s}ToeBase": f"{s}Foot"})
TWIST = {f"{s}{b}" for s in SIDES for b in ("ArmTwist", "ForeArmTwist")}
# The joint each bone points at (its Y axis); leaves keep their old direction.
AIM = {"Hips": "Spine", "Spine": "Spine1", "Spine1": "Spine2", "Spine2": "Neck", "Neck": "Head"}
for s in SIDES:
    AIM.update({f"{s}Shoulder": f"{s}Arm", f"{s}Arm": f"{s}ForeArm", f"{s}ForeArm": f"{s}Hand", f"{s}Hand": f"{s}HandIndex1",
                f"{s}HandThumb1": f"{s}HandThumb2", f"{s}HandIndex1": f"{s}HandIndex2", f"{s}HandMiddle1": f"{s}HandMiddle2",
                f"{s}UpLeg": f"{s}Leg", f"{s}Leg": f"{s}Foot", f"{s}Foot": f"{s}ToeBase"})
assert len(NAMES) == 39 and len(set(NAMES)) == 39 and all(n in PARENT or n == "Hips" for n in NAMES)


def norm(v):
    return v / np.linalg.norm(v)


def rot_min(a, b):
    a, b = norm(a), norm(b); v = np.cross(a, b); c = float(np.dot(a, b))
    vx = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + vx + vx @ vx / (1 + c)


def old_skeleton(path):
    js, b = E.read_glb(path); f = E.skin_facts(js, b)
    bind = {n: np.linalg.inv(np.array(m, float).reshape(4, 4).T) for n, m in zip(f["names"], f["ibm"])}
    return bind


def build(old_path, base_path):
    old = old_skeleton(old_path)
    if len(old) != 29:
        raise SystemExit(f"{old_path}: expected the old 29-joint skeleton, found {len(old)}")
    P = {n: m[:3, 3].copy() for n, m in old.items()}
    R = {n: m[:3, :3].copy() for n, m in old.items()}
    base = np.load(base_path)["v"]
    # ---- trunk and legs (game axes; the left side is -Z)
    P["Hips"] = np.array([0.000, 0.930, 0.0])
    P["Spine"] = np.array([-0.025, 1.057, 0.0])
    P["Spine1"] = np.array([-0.035, 1.178, 0.0])
    P["Spine2"] = np.array([-0.035, 1.293, 0.0])
    for s, z in (("Left", -1), ("Right", 1)):
        P[f"{s}UpLeg"] = np.array([0.012, 0.867, 0.095 * z])
        # the knee on the kneecap: 3 cm above the old joint, in the middle of the leg's cross-section there
        band = base[(np.abs(base[:, 1] - 0.50) < 0.03) & (base[:, 2] * z > 0.04) & (base[:, 2] * z < 0.25)]
        P[f"{s}Leg"] = np.array([0.5 * (band[:, 0].min() + band[:, 0].max()) - 0.01, 0.500, z * 0.5 * (np.abs(band[:, 2]).min() + np.abs(band[:, 2]).max())])
        P[f"{s}Shoulder"] = np.array([0.020, 1.455, 0.035 * z])
        P[f"{s}Arm"] = P[f"{s}Arm"] + np.array([-0.004, 0.013, 0.006 * z])
        # twist joints: mid upper arm and mid forearm, on the bone's line
        P[f"{s}ArmTwist"] = 0.5 * (P[f"{s}Arm"] + P[f"{s}ForeArm"])
        P[f"{s}ForeArmTwist"] = 0.5 * (P[f"{s}ForeArm"] + P[f"{s}Hand"])
        # fingers: the thumb's second joint 3.3 cm along it; the middle finger 2.2 cm behind the index (the hand hangs palm in)
        hand, idx1 = P[f"{s}Hand"], P[f"{s}HandIndex1"]
        d = norm(idx1 - hand); side = P[f"{s}HandThumb1"] - hand; side = norm(side - d * side.dot(d))
        P[f"{s}HandThumb2"] = P[f"{s}HandThumb1"] + R[f"{s}HandThumb1"][:, 1] * 0.033
        P[f"{s}HandMiddle1"] = idx1 - side * 0.022 + d * 0.004
        P[f"{s}HandMiddle2"] = P[f"{s}HandIndex2"] - side * 0.022 + d * 0.006
    # ---- frames: old frame turned the least so Y points at the new child; new joints copy a neighbour's frame
    copy_from = {}
    for s in SIDES:
        copy_from.update({f"{s}ArmTwist": f"{s}Arm", f"{s}ForeArmTwist": f"{s}ForeArm", f"{s}HandThumb2": f"{s}HandThumb1",
                          f"{s}HandMiddle1": f"{s}HandIndex1", f"{s}HandMiddle2": f"{s}HandIndex2"})
    Rn = {}
    for n in NAMES:
        src = copy_from.get(n, n)
        if n in AIM:
            Rn[n] = rot_min(R[src][:, 1], P[AIM[n]] - P[n]) @ R[src]
        elif n in old:
            Rn[n] = R[n]
    for n in NAMES:
        if n not in Rn:
            Rn[n] = Rn[copy_from[n]]
    Rn["Rifle"] = R["Rifle"]; P["Rifle"] = old["Rifle"][:3, 3]
    # ---- bone tails for the weight painting
    tail = {}
    for n in NAMES:
        if n in AIM:
            tail[n] = P[AIM[n]]
    for s in SIDES:
        tail[f"{s}Arm"] = P[f"{s}ArmTwist"]; tail[f"{s}ArmTwist"] = P[f"{s}ForeArm"]
        tail[f"{s}ForeArm"] = P[f"{s}ForeArmTwist"]; tail[f"{s}ForeArmTwist"] = P[f"{s}Hand"]
        tail[f"{s}Hand"] = P[f"{s}HandMiddle1"]
        for leaf, ln in (("HandThumb2", 0.03), ("HandIndex2", 0.035), ("HandMiddle2", 0.04), ("ToeBase", 0.07)):
            tail[f"{s}{leaf}"] = P[f"{s}{leaf}"] + Rn[f"{s}{leaf}"][:, 1] * ln
    tail["Head"] = P["Head"] + Rn["Head"][:, 1] * 0.15
    tail["Rifle"] = P["Rifle"] + Rn["Rifle"][:, 1] * 0.2
    out = {"_": __doc__.split("\n\n")[0] + " Built by tools/mixamo/skeleton.py; do not edit by hand.",
           "names": NAMES, "parents": [NAMES.index(PARENT[n]) if n in PARENT else -1 for n in NAMES],
           "twist": sorted(TWIST), "bind": {}, "tail": {}}
    for n in NAMES:
        u, _, vt = np.linalg.svd(Rn[n]); Rn[n] = u @ vt   # exact rotations (the old file's are float32)
        m = np.eye(4); m[:3, :3] = Rn[n]; m[:3, 3] = P[n]
        assert abs(np.linalg.det(Rn[n]) - 1) < 1e-6, n
        out["bind"][n] = [round(float(x), 7) for x in m.reshape(-1)]
        out["tail"][n] = [round(float(x), 5) for x in tail[n]]
    return out


def load(path=os.path.join(HERE, "skeleton.json")):
    """names, parents, bind (39, 4, 4), tails (39, 3) of the rig."""
    d = json.load(open(path))
    bind = np.array([np.array(d["bind"][n]).reshape(4, 4) for n in d["names"]])
    return d["names"], d["parents"], bind, np.array([d["tail"][n] for n in d["names"]]), d


if __name__ == "__main__":
    a = sys.argv[1:]
    out = a[2] if len(a) > 2 else os.path.join(HERE, "skeleton.json")
    json.dump(build(a[0], a[1]), open(out, "w"), indent=1)
    names, parents, bind, tails, _ = load(out)
    for n, p, m in zip(names, parents, bind):
        print(f"{n:20s} {names[p] if p >= 0 else '-':18s} {np.round(m[:3, 3], 3)}")
