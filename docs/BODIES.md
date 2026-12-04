# BODIES: the file contract between models, crowd and gore

For every kind that moves in numbers (`KindInfo.Name`, e.g. `bug_hurrier`, `soldier_rifle`). `docs/asset-conventions.md` still holds, except where this says otherwise.

| File | What |
|---|---|
| `assets/models/<kind>.glb` | Skinned. Nodes `LOD0`, `LOD1`, `LOD2`. At most 4 weights a vertex, at most 48 joints. Faces +X at rest like the soldiers, origin on the ground |
| `assets/models/<kind>.gore.glb` | Not skinned. One closed node per breakable part, named as the part, origin at its joint, raw flesh on the torn end. Plus `chunk_1..n`: meat and shell lumps |
| `assets/models/<kind>.body.json` | Below |
| `assets/anim/<kind>_<clip>.wlanim` | Clips in the existing format (`Anim/AnimClip.cs`), 30 a second. Walk cycles in place, feet planted for the stated speed |
| `assets/textures/models/<kind>/...` | Own texture sets. Shell is painted **neutral grey-brown** so a look can colour it |

```json
{
  "height": 1.3, "radius": 0.6,
  "acts": { "Idle": {"clip": "idle"}, "Run": {"clip": "run", "speed": 5.0}, "Walk": {"clip": "walk", "speed": 1.6}, "Strike": {"clip": "strike"}, "Dead": {"clip": "die", "hold": true} },
  "parts": [ {"name": "leg_l1", "kind": "limb", "joints": ["leg_l1_a", "leg_l1_b", "leg_l1_c"]}, {"name": "plate_1", "kind": "plate", "joints": ["plate_1"]} ],
  "sockets": { "load": "basket", "mouth": "head" },
  "looks": { "plain": {"shell": [0.33,0.22,0.12], "rough": 0.75, "metal": 0.0}, "iron": {"shell": [0.10,0.05,0.04], "rough": 0.45, "metal": 0.6, "wear": [0.5,0.45,0.42]} },
  "glow": [0,0,0]
}
```
- **A part is whole joints.** Every vertex of a breakable part is weighted only to that part's joints, so the picture can drop it (bit n of `PartsLost` = part n in this list).
- **There is something underneath.** Raw wine-red flesh is modelled beneath plates and at stumps, always there, hidden until the part is gone.
- Parts for bugs, in this order: `leg_l1, leg_r1, leg_l2, leg_r2, arm_l, arm_r, plate_1 .. plate_5, head`. Kinds may add up to four more.
- **An act without a clip** falls back: Run→Walk→Idle, Strike→Idle, anything→Idle. A missing Dead clip means gore or a ragdoll takes over.
- **Looks** colour only the shell mask (texture alpha of `Diffuse.png`: 1 shell, 0 flesh, joints, mouth).

| | LOD0 | LOD1 | LOD2 |
|---|---|---|---|
| Small (Hurrier, workers) | 6,000 triangles | 1,500 | 250 |
| Man-high to bus (Shoveller, Censer, Crucible) | 12,000 | 3,000 | 400 |
| Giant (Bier, Verger) | 40,000 | 8,000 | 1,000 |
| Soldiers | 8,000 | 1,800 | 250 |
