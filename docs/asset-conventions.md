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
| an aircraft's pieces, all together (v0.3.10, below; LOD0 / LOD1 / LOD2) | `sparrow_*` 30k / 8k / 1k, `billygoat_*` 32k / 9k / 1.2k, `lifter_*` 40k / 12k / 1.5k, the ship's craft 12k / 4k / 600 |
| an aircraft, hurt or wrecked | no more than its own LOD1 |
| an aircraft's load, its clinker | 2k |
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

## Aircraft (v0.3.10)
`tools/blender/build_air.py`. Register lines first: GAME_BIBLE 8.55 on. Sizes are true: Sparrow 12.0 m long, 10.5 across, 3.8 tall; Billygoat 11, 9.5, 3.4;
Lifter Mach 1 15, 11, 4.2.
- **One `.glb` for each piece that moves,** named `<craft>_<piece>.glb`: the hull; legs and wheels, flaps, air brakes, bay doors, clinker flap (Sparrow);
  tilting arms, blades, gun, lamp (Billygoat); fans, doors, ramp, door guns, ropes (Lifter Mach 1). Each is modelled at rest with its origin on its hinge.
- **`<craft>.vehicle.json`** says where each piece goes: its place in the hull's frame, its axis and how far it turns or slides, and the places of seats,
  stretchers, muzzles, hooks for loads and lights. The game reads places from there, never from code.
- The craft's origin is **on the ground under its weight,** wheels or skids touching: an aircraft in the air is lifted by its height, not by its model.
- **Three levels.** The belly counts as a near side: it is what the men see. No hole may show when a door or the bay is open.
- One own texture set for each craft, shared by its pieces. Paint masks from the start (black plate, white, orange), and one orange plate on top.
- **The ship's bombing craft** (`air_ship.py`: `flight_craft`, its two bay doors, `flight_craft.vehicle.json`) is a round to its axes: nose along +Z, Y up, +X its left, origin in the middle of the hull.
- Hurt and wrecked forms are models of their own. A load is its own model with its origin where it hangs.
- The airstrip and hangars are places (`.place`), not vehicles: their budgets stand with the other places in `check_assets.py`.
- Every file goes in `tools/release_needs.txt` in the same change.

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

## In the game
- An own set is loaded once per model and shared by the still and skinned passes. Colour, roughness and metal come
  from the maps as they are (tint white, factors 1); the snow layer, dirt (g), cavity (b) and edge wear (a) masks
  and the per-soldier tone, snow and mud work as on library materials. A missing map or a bad set name stops the
  game before the GPU starts (exit 2, naming the file).
- Start-up and capture logs print `Model texture VRAM: ... (library ..., own sets ... in N sets)`.

## Checking
`python tools/blender/check_assets.py` (all models, own sets, VRAM) and `--selftest` (breaks a file for each rule).

### In-game look: `--inspect` (the texture checker's tool)
Build once (`dotnet build src/WinterLine -c Release`, from the project folder), then, one run at a time (each takes
about 10 s and 0.4 GB; no window opens, nothing is played):

```
src\WinterLine\bin\Release\net10.0\WinterLine.exe --inspect assets\models\<model>.glb [--view close|game] [--state intact|damaged|burnt] [--out FOLDER] [--width N] [--height N]
```

- `--view close` (default): four PNGs, `<model>[_<state>]_close_000/090/180/270.png`, the model turned 0, 90, 180 and
  270 degrees, the sun over the camera's left shoulder, no depth of field. The log gives the screen pixels per metre;
  use `--width 3840 --height 2160` to see a 1024 px/m set at full detail.
- `--view game`: one PNG, `<model>[_<state>]_game.png`, from the default game camera (yaw 0, pitch 40, 70 m across).
- `--state damaged|burnt`: split models (the truck) show `X_Damaged` / `X_Burnt` instead of `X` where they exist.
- `--out`: default `E:\WinterLine-data\out\inspect`. The log names every file written and exits 0; exit 2 is a bad
  model, map or argument (the message names it).
- Scene: the look-test snow field and sun, nothing else but a soldier for scale. Skinned bodies stand in the first
  frame of `idle_ready`; `weapon_*` models are held on the shipped soldier's Rifle joint (his merged rifle left out);
  anything else stands at its origin.
- What to look for: the right way up and round (lettering, stencils), colour not washed out or too dark (sRGB),
  bumps lit from the sun's side (OpenGL normal), metal only where meant, seams, stretching, density.
- Reference: `tests/WinterLine.Tests/fixtures/own/models/own_checker.glb` is a correct test panel (red F upright in
  its top left, domes lit from the upper left, the gamma patch's two halves equally bright, a darker metal patch at
  bottom left); `own_checker_wrong.glb` shows each fault (F upside down, darker with mismatched gamma halves, domes
  lit from below). Rebuild them with `tests/WinterLine.Tests/fixtures/own/make_own_checker.py` in Blender.
