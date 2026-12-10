"""Each bug kind's back point (v0.3.1, plan 06 A.3): where a Medbug clings. python backs.py [--check]

Worked out from the finished model the way the picture finds a seat on a back (Crowd/CrowdPart.cs SeatAt): its simplest level of detail, the points of its plates and trunk
(no limbs, no head), the middle back plate's joint (plate_3; the load socket's where a kind has none); the point is that joint's place along the body (ahead of the middle) and the top of the back
there (up from the feet), as the seat's height is. Written into data/battle/bodies.json "backs" ([{name, ahead, up}], metres), which the rules read (BattleData.Backs):
rules, table and picture then put a clinging Medbug in the same place. Run after a bug kind is built or rebuilt. --check: only says whether the file is up to date.
"""
import json, os, re, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from extras import read, array, skin, joint_places
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
BODIES = os.path.join(ROOT, "data", "battle", "bodies.json")

def back(kind):
    """(ahead, up) in metres, or None when the kind has no model of its own."""
    glb = os.path.join(ROOT, "assets", "models", kind + ".glb"); fact = os.path.join(ROOT, "assets", "models", kind + ".body.json")
    if not os.path.exists(glb) or not os.path.exists(fact): return None
    js, bin_ = read(glb); names = skin(js); rest = joint_places(js, bin_); body = json.load(open(fact))
    part = {}                                                     # joint -> the part it belongs to (body file); a joint of no part is the trunk
    for p in body.get("parts", []):
        for j in p.get("joints", []): part[j] = p["name"]
    mesh = next((m for m in js["meshes"] if m["name"] == "LOD2"), js["meshes"][-1]); prim = mesh["primitives"][0]; at = prim["attributes"]
    P = array(js, bin_, at["POSITION"]).astype(float); J = array(js, bin_, at["JOINTS_0"]).astype(int)[:, 0]
    keep = np.array([part.get(names[j], "").startswith("plate") or names[j] not in part for j in J]); back = P[keep] if keep.any() else P
    j = "plate_3" if "plate_3" in names else body.get("sockets", {}).get("load"); x = float(rest[names.index(j)][0]) if j in names else float(back[:, 0].mean())   # the middle plate's joint (the picture seats it there too)
    wide = float(back[:, 2].max()); gap = min(max(wide * .8, .5), 1.7); near = gap * .6
    sel = back[(np.abs(back[:, 0] - x) < near) & (np.abs(back[:, 2]) < near)]; y = float((sel if len(sel) else back)[:, 1].max())
    return round(x, 3), round(y - .05, 3)

def main():
    s = open(BODIES, encoding="utf-8").read(); kinds = [k["name"] for k in json.loads(s)["kinds"] if k.get("side") == "bugs" and k["name"] != "bug_chrism"]
    out = []
    for k in kinds:
        b = back(k)
        if b: out.append({"name": k, "ahead": b[0], "up": b[1]})
    text = '"backs": [\n    ' + ",\n    ".join(json.dumps(o) for o in out) + "\n  ]"
    new = re.sub(r'"backs": \[[^\]]*\]', lambda m: text, s, count=1); assert new.count('"backs"') == 1
    if "--check" in sys.argv: print("up to date" if new == s else "out of date"); return
    open(BODIES, "w", encoding="utf-8", newline="\n").write(new); print("\n".join(f"{o['name']}: ahead {o['ahead']} m, up {o['up']} m" for o in out))

if __name__ == "__main__": main()
