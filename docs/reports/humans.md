# Track humans: report

**State (4 Dec):** first version finished: both soldiers, 35 places, and the part that draws them. Seen working with the ground, crowd and factory tracks joined in a scratch tree.
Pictures: `E:\Dirtside-data\out\humans\` (`c5` whole front, `c1`, `c4`, `f2` the real factory's smelters, `s1` soldiers, `mv_*` moving parts).

## What is there
- **`soldier_rifle`, `soldier_gunner`** (6,982 / 1,759 / 210 and 7,404 / 1,760 / 210 triangles, 29 joints, own 2048 maps, `.body.json`, 14 clips each).
  Guns are part of the body on the joint `Rifle`. Diffuse alpha is 0: nothing takes a shell colour. `Dead` also lists `others` (a second fall).
  New clips from the library's poses: standing aim, fire, burst, reload, flinch, two falls. The rest are the captured ones, made to stay in place.
- **Places** (`assets/places/*.place`, our own small format): wall bay, corner, gate, gun tower, bell tower, furnace hall and its end, chimney, pipes, lamp, scaffold, rubble · coffin closed, open, as wall ·
  crates, shells, drums, heap, shed · breastwork, sandbags, boards, wire, trap · belt, drill, smelter, works, tank, loading arm, post, mast, wires · house.
- **`src/Dirtside/Places`**, part "places": one draw a kind and level, 18 materials in one texture array. Built: rises in blocks with scaffolding. Health: scorch, then crumbles, with rubble and smoke. Busy: wheels, hammers, bell, turret, gate, fire, light, smoke. Full: piles and belt loads.
- A battle without places gets a test bastion (`TestBastion.cs`), X 8 to 37. `DIRTSIDE_BASTIONS=100` repeats it for timing.

## Speed (RTX 3060, 1920x1080, places alone, other agents using the PC)
101 places: 7.2 ms a frame, 0.03 ms of it processor. **10,100 places, 1,132 in view: 9.6 ms, 1.2 ms processor;** the worst 1% of frames were 19 ms and I did not find out why.

## For the others
- **Effects:** `PlacesPart.Current.Smokes` says where smoke comes out and how strongly. Set `OwnSmoke = false` to draw it yourselves; mine is a plain stand-in (round puffs, no soft edge against walls, casts no shadow).
- **Factory:** a kind is drawn by its name. `assets/places/names.json` says which model stands in for kinds without one, and how many metres across.
- **Rebuild:** `make_clips.py`, `make_materials.py`, then `build_soldiers.py` and `build_bastion.py [kind] --pictures DIR` in Blender (all processor, minutes).

## Stand-ins and unfinished
- Most factory machines are stand-ins: kilns and ovens are the smelter, presses, mills, saws and the rest are the works, other houses are the house. No model yet: pipe, lander, field, grave, anything of the bugs'. Belts have no corner, splitter or bridge shape.
- No `.gore.glb` for soldiers and no Strike, Work, Lift or Carry clip (they fall back to Idle). `Walk` is the crouched walk.
- Wires are their own place, not hung by themselves between masts. The test yard stands on grass: nobody has churned the ground there.
- Soldiers' faces are nearly hidden under the brim when aiming. Glow on the models' own walls is baked; only two fires at a time light the ground.
- The Vulkan checking layer isn't installed on this PC, so the pass has never been checked by it. `check_assets.py` complains about `LOD2` and 12 px/m on the gunner: BODIES.md wins.
- Tests run: 17 passed (the new `PlaceTests`, shipped clips, skinned loading). The whole suite was not run.

## Edits outside my files
`tests/Dirtside.Tests/PlaceTests.cs` (new), `src/Dirtside/shaders/place*` (new), `assets/textures/places` and `assets/places` (new), one line in `assets/CREDITS.md`.
