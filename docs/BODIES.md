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
- At most 16 parts: the crowd uses the other bits of that number for the chest number.

| | LOD0 | LOD1 | LOD2 |
|---|---|---|---|
| Small (Hurrier, workers) | 6,000 triangles | 1,500 | 250 |
| Man-high to bus (Shoveller, Censer, Crucible) | 12,000 | 3,000 | 400 |
| Giant (Bier, Verger) | 40,000 | 8,000 | 1,000 |
| Soldiers | 8,000 | 1,800 | 250 |

## Paint masks: in every model from the first one
Players repaint their army ✔ ([design/PAINT.md](design/PAINT.md)). The colour comes from the game, so the texture only says **what may be painted, which zone it is, and where it chips first.** A mask added later means texturing the model twice.

`Diffuse.png` alpha means the same for everybody: **1 = the game may colour this, 0 = leave it as painted.** For bugs that is the shell mask, exactly as before. **The seven finished bugs stay valid as they are.**

| File and channel | Soldiers, vehicles, guns, trains | Bugs |
|---|---|---|
| `Diffuse.png` RGB | **Neutral grey where alpha is 1.** Real colour where it is 0: skin, leather, wood, gun metal, hide | Shell neutral grey-brown, flesh real colour, as before |
| `Diffuse.png` A | 1 plates, coat, panel, accent, band | 1 shell, as before |
| `paint.png` R | Coat | Rims |
| `paint.png` G | Chest panel, and the strip below each shoulder | Where patterns may go: the outer third of the back plates, never over a fifth of the shell |
| `paint.png` B | Accent: the top slabs of **both** shoulders. The game colours one side and gives the other to the plates | 0 |
| `paint.png` A | Helmet band | 0 |
| *none of the four* | **Plates** | Plain shell |
| `arm.png` A | **Chip order:** 0 chips first, 1 never chips. Sharp edges and rivets low, flat middles high, cloth always 1 | 1 |

- `paint.png` sits beside the other maps: linear, RGBA, half their size (1024 for a 2048 set). Each spot is in one zone. Zones never blend.
- **The grey:** every zone averages **sRGB 128** (linear 0.216), within 5%. Detail stays between 90 and 170: growth rings, stitching, scratches, dents. **No colour, no light, no shadow, no mud, no lettering.** If the plates average darker than the coat, every scheme comes out wrong.
- **How wear shows:** worn 0 to 1 is a number for each soldier. Where chip order is below it, the paint is gone and **the bare material shows: dark horn, with bone on the pale rings and rims.** So the growth rings must be in the grey under the paint. A thin dark edge round each chip gives the paint thickness. Cloth doesn't chip, it fades. Mud and blood go on top, from the game.
- **A zone ends where a piece of the model ends,** never across the middle of one. Pieces of different zones lie at least 16 pixels apart in a 2048 map, and the mask is spread 8 pixels past each edge. Otherwise orange leaks onto black from far away.
- Left and right are unwrapped separately. Nothing mirrored, or numbers come out backwards.
- **Alpha at 0 must keep its colour underneath.** In Blender set the image to *Channel Packed* before saving.
- Torn-off pieces (`<kind>.gore.glb`) use the same sets, so they keep their army's colours.

In `<kind>.body.json`. **A kind without `paint` is never repainted,** and needs no `paint.png`:
```json
"paint": {
  "zones": "soldier",
  "bare": [0.07,0.06,0.05], "rim": [0.55,0.50,0.40],
  "marks": { "number": [0.10,0.20,0.18,0.26], "struck": [0.10,0.27,0.18,0.31], "squad": [0.40,0.10,0.46,0.16], "emblem_l": [0.40,0.30,0.46,0.36], "emblem_r": [0.50,0.30,0.56,0.36] }
}
```
- `zones` is `soldier`, `machine` or `bug`. `bare` and `rim` are what is under the paint. Iron for vehicles, `0.20, 0.20, 0.21`. Bugs need only `zones` and a `mark`.
- **As built for the soldiers (4 December):** the chest number isn't a texture rectangle but a place on the resting body: `"number": [towards his left, up, wide, high]` in metres. It works at every level of detail and needs no flat piece of map. `marks` stays the plan for emblems. At most 16 painted kinds at once. Schemes: `data/paint/schemes.json`. The code: `Crowd/CrowdPaint.cs`, `crowd.frag`.
- `marks` are rectangles in the texture (left, top, right, bottom, 0 to 1). The game stamps numbers and emblems there. Keep them flat, upright and free of rivets. Bodies face +X with +Y up, so **a soldier's left is -Z in the `.glb`, +Y in Blender.** There is an emblem place on both shoulders, because the accent can change sides.

**Check before handing over:** the model in plain grey, in Registry Issue and in Limekiln (light and dark swapped), close and at 60 pixels. No zone missing, nothing leaking, both shoulders tried.
