# Asset conventions (export rules for models and their textures)

`tools/blender/check_assets.py` enforces everything here on the exported `.glb` files in `assets/models` (run it, and
`--selftest`, with any Python 3). `tools/blender/common.py` holds the helpers. Build scripts run headless:
`E:\Blender\4.2\blender.exe -b --factory-startup --python tools/blender/<script>.py`.

## Every model
- Metres, Blender Z up (exported as glTF Y up). Origin on the ground at the base. Transforms applied.
- Mesh nodes are `LOD0` (and `LOD1`), or named parts under an empty `LOD0` (vehicles, see below). Parts may carry a
  pivot translation, never a rotation or scale. A skin's joints carry their bind pose (rotation and translation)
  and never a mesh.
- Every vertex has a normal and UV0; indexed triangles; no loose vertices.
- Vertex colour `COLOR_0` is masks, not colour: r snow allowance, g dirt, b cavity (1 open, 0 enclosed), a edge wear
  (1 clean, 0 worn).
- No images inside the `.glb` (`export_image_format NONE`). The material **name** picks the textures.

## Two kinds of material
| | Library material | Own texture set |
|---|---|---|
| Name | `<library>` or `<library>.<variant>`, e.g. `cloth.jacket` | `own.<set>`, set = lower case letters, digits, `_` |
| Maps | shared tiling set in `assets/textures/<library>/` | `assets/textures/models/<model>/<set>/Diffuse.png, nor_gl.png, arm.png` |
| UV0 | box projected in metres (`common.box_uv`), tiles | unique unwrap inside 0..1 with margins, no overlap |
| Colour | texture x base-colour tint | the maps; base colour white, factors neutral (`common.own_material`) |
| Use for | scenery, terrain props, anything that tiles | soldiers, weapons, the truck, cargo, debris: anything that needs markings, seams, grain along a part, per-part grime |

`<model>` is the `.glb` file name without `.glb` (`weapon_m1.glb` -> `assets/textures/models/weapon_m1/`). A set
belongs to one model. Library materials keep working unchanged; one model may mix both kinds.

### Own set maps
- `Diffuse.png`: sRGB albedo, RGB(A) 8-bit.
- `nor_gl.png`: tangent-space normal, OpenGL convention (green = up / +V), as Blender bakes it.
- `arm.png`: R ambient occlusion, G roughness, B metal (linear), as the library sets.
- PNG, power of two, all three the same size. Largest side 2048 for the truck and soldier bodies, 1024 for everything
  else (weapons, cargo, debris).
- Saved the normal way round (top row first, exactly as Blender saves a baked image). Do not flip V: the glTF exporter
  flips UVs and the game samples in glTF convention, so a Blender bake lines up as it is.

### Texel density (LOD0, pixels per metre, average per set)
Floors: soldiers (`soldier_*`) 512, weapons (`weapon_*`) 1024, truck 384. Others have no floor but the figure is
printed. Density = sqrt(UV area used x map pixels / surface area).

### VRAM
Estimated as RGBA8 with full mips (width x height x 4 x 4/3) for every map under `assets/textures/models`.
check_assets fails above 0.8 GB for all model sets together. Unused set folders are still counted (and noted), so
delete sets that no model uses.

## Budgets (triangles, LOD0 / LOD1)
| Model | Budget |
|---|---|
| `tank` | 80k / 20k |
| `carrier`, `truck` (or `truck_<variant>`) | 40k / 12k |
| `soldier_*` (bodies) | 30k / 8k |
| `tree_*` | 60k / 20k |
| `bush_*` (not `bush_grass`) | 8k / 3k |
| `weapon_*` | 6k |
| `cargo_*`, `debris_*` | 2k |
| everything else | 3k |

## The truck's parts
The truck is exported like the carrier (`common.export_parts_glb`): an empty `LOD0` with named parts, plus a sidecar
`<name>.vehicle.json` (collision boxes on existing parts, wheel radii, at least three contacts).
- Required once each: `Cab`, `Hood`, `Bed`, `Wheel_L1`, `Wheel_R1`.
- Allowed: `Canvas`, `Bows`, `Tailgate`, `Winch`, `FuelTank`, `SpareWheel`, `SteeringWheel`, `Wheel_[LR]<n>`,
  `Cargo_<name>`, `Door_<name>`, `Seat_<name>`, `Exit_<name>` (empties are fine for markers).
- State parts: any allowed name plus `_Damaged` or `_Burnt` (`Hood_Damaged`, `Wheel_L3_Burnt`, `Canvas_Burnt`). The
  game shows the intact part or one of its states.
- UV space: intact parts share each set's 0..1 square without overlap. A state part may reuse the islands of the
  intact part it replaces (a damaged copy keeps its UVs), so overlap is checked within each state's parts only. Burnt
  parts normally use their own sets (`own.burnt_body`, ...). Instanced parts (wheels sharing one mesh) share texels.
- Separate flying pieces are their own models: `debris_truck_<piece>.glb` (2k) with their own sets.

## Helpers in `common.py`
- `material("own.<set>")` or `own_material(set, double_sided=False)`: the own material with neutral factors.
- `own_set(name)`, `own_set_dir(model, set)`: the set of a material name; where its maps go.
- `unwrap_own(objects, margin_px=8, size=2048, angle_limit=66)`: Smart UV Project plus pack (rotation, margin in
  pixels at `size`) for every face with an `own.*` material, one 0..1 square per set shared by all the given
  objects; library faces keep their metre UVs. Pass LOD0 objects (all parts together); make LOD1 afterwards by
  decimating, which keeps the UVs.
- `texel_density(objects, model, size=None)`: prints and returns px/m per set, from the set's `Diffuse.png` or the
  planned `size`.
- `write_flat_set(model, set, size, albedo, roughness, metal)`: flat placeholder maps so a builder's export passes
  check_assets and loads before the texturer replaces them (never overwrites unless `overwrite=True`).
- `export_glb` and `export_parts_glb` keep `own.*` names, refuse faces of an own set with UVs outside 0..1 and print
  the density.

## Checking
`python tools/blender/check_assets.py` (all models, own sets, VRAM) and `--selftest` (breaks a file for each rule).
In-game look: `--inspect` (Task 1b).
