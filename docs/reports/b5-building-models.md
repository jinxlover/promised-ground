# b5-building-models (Build 5, wave 1, art track): report

Item 8 (gothic military-industrial buildings), owner answer 7 (a hand-made ruin per building), the repair depot model.
Nothing here is approved: the lead shows round 1 to the owner.

## Where things are
- Script: `tools/blender/humans/build_war.py` on branch `track/b5-building-models` (worktree `E:/Dirtside-data/wt/b5-building-models`).
  `-- build [kind...] --out DIR` writes the files; `-- render|anchor|kitshot|base --pics DIR --round N` makes the pictures.
- Game files: `assets/places/<kind>.place`, `<kind>_ruin.place` and `bunker_roof.place` on branch `art/b5-buildings`
  (worktree `E:/Dirtside-data/wt/b5-building-models-art`), 49 files. Not merged: the lead merges after the owner's yes.
- Renders and `OWNER_LOOP.md`: `E:/Dirtside-data/build5-prep/building-renders` (round 1).

## Done
- Round 1a: the existing bastion kit pictures (`r1_kit/`) and the hall + chimney from the game camera (`r1_kit_rtscam*.png`).
- Round 1b: the anchor, the ammunition works: game camera, front three-quarter, dusk, beside the box it replaces, and stages.
- Round 1c: every human war building in plan X 8.6 order, the repair depot right after the supply depot, and the ship (HQ):
  ammo_works, ship, mine, farm, depot, repair_depot, hand_furnace, bunker, hospital, gun_works, howitzer_pit, mortar_pit,
  fitting_hall, listening_post, offshore_pump, boiler, steam_engine, small/medium/big_pole, electric_mine, electric_furnace,
  sonic_fence (post), pipe (one length). Each: built model (3 levels), its own hand-made ruin (3 levels), and a stages render
  (being built with scaffold, built, damaged, ruin). Damage and rising are the shader's, as planned; the render imitates them.
- Sizes come from `data/battle/war.json`; the foot of every building stays in its footprint; only thin parts (chimneys, masts,
  horns, pole arms) rise above or reach out. Front +Z. Moving parts: the mine wheel, the steam engine's flywheel and governor,
  the listening post's horns, the electric drill head (spin); the repair depot's and gun works' cranes (slide); goods that fill
  with what a place holds (stack): crates, rockets, gun barrels.
- Supply depot shows rockets racked under a lean-to beside its ammunition crates. Repair depot: a 14 x 10 m gantry hall, open bay
  4.75 m wide right through (truck 7.2 x 3.05 m fits), crane on the gantry, rocket racks at the back of the bay, workshop and forge.
- No turrets, no emblems, no lettering, no borrowed symbols. Hospital has the orange open hand on a white square (no cross).

## Checks (crash/break only)
- `check_assets.py`: new `check_places` (every war building's `.place` and `_ruin.place`: readable, exactly 3 levels, whole
  triangles, coarser with distance, the 8.5 budgets with ruins at half, foot inside the war.json footprint +5%, nothing more than
  1.5 m beyond it, a ruin beside each built file). Runs inside `run()`; `--places DIR` points it at the art worktree,
  `--places-only` runs just this. Budgets in `PLACE_CLASS`/`PLACE_BUDGET`; `build_war.py` checks each file as it writes it.
- Broken on purpose (selftest `--places-only --selftest`): a ruin missing a level, over budget, a foot outside, a missing ruin,
  and a real `ammo_works_ruin.place` with its far level cut off: all caught. Real files: all 49 pass.
- No C# changed, so no build needed for this track. No joint files touched.

## For the lead and buildings-wire (not the owner)
- `bunker_roof.place` is the bunker's roof as its own piece; `bunker.place` has no roof (walls, slits, door, inside). Draw the roof
  over the bunker and lift it near the camera, as WarYard's cut-away does.
- `assets/places/names.json` maps `steam_engine` (and `pump`, `belt`, `arm`) to stand-ins, and today that line wins over the kind's
  own file (the `Find` order bug in check5-X). Delete the `steam_engine` line, or fix the order, when the art merges.
- Branch name: the harness line said `art/b5-building-models` for the scripts worktree; I used `track/b5-building-models` as EXEC5
  and the other art tracks do. The art branch is `art/b5-buildings` as briefed.
- I edited `tools/blender/check_assets.py` (not in my owned list, but the brief's check lives there): one table, two functions, a
  selftest, two lines in `run()` and `--places`/`--places-only` in `__main__`.

## Not done
- Nothing lit with the planet look yet (later rounds, after the look sheet's yes, as the brief says).
- GAME_BIBLE register rows marked *(built)*: left for after the owner's yes (docs are not this track's).

## Please try this in the game (after the art is merged and wired)
1. Build one of each building and watch it rise inside its scaffold.
2. Shell one to half health, then to a ruin; the ruin should fade away.
3. Zoom from the highest camera to the closest; the buildings should not pop badly between distances.
4. Look at the ammunition works at dusk with its lamps on.
5. Check the bunker's roof comes off near the camera.
6. Say whether anything reads as a church, or as somebody else's army.

## Questions for the owner
1. Is the gothic direction right (kit pictures, then the ammunition works)?
2. The ship: the footprint is long (28 x 48 m), so I laid the hull lengthways with its cold engines at the back, rather than
   standing on its engine as one line of the bible suggests. Lengthways is the reading closest to the game's size. Keep it?
3. The farm's long sheds are 2.4 m to the ridge where the game says 2 m tall; the ship's mast rises to 26 m. Fine as thin parts?
4. Poles, the pipe length and the fence post each got their own small ruin too (snapped and fallen). Keep?

## Review (5 Dec 2026, adversarial pass by reading)
- **Round 1's pictures were mostly missing.** OWNER_LOOP.md listed the anchor's five views, every building's front34 and stages,
  the ship's rtscam and the base shots, but the folder held only the kit pictures and `ammo_works_r1_rtscam.png` (the run was
  stopped after its first picture). Re-rendered: anchor, all 24 kinds (four runs, each under `tools/run.py --max 20`), and base.
- **Repair depot: the truck could not get in.** The crane's orange hook block hung at 2.1 m in the middle of the bay; the truck is
  3.05 m tall over the tarp (3.05 is its height, not its width: plan W). Hook raised to clear 3.2 m. `repair_depot.place`
  rebuilt on `art/b5-buildings` (0dcb11a); the bay's clear width beside the rocket racks is about 3.6 m for the 2.5 m truck.
- **Stages picture scaled back:** plan X 8.4 asks for the rise at 1/4, 1/2 and 3/4; it showed only 1/2. Now 1/4, 1/2, 3/4, built,
  damaged, ruin.
- Checked and fine: every human war kind except lines (bank, trench line, belt, inserter) has a model and its own ruin; yard box
  absent; no turrets, emblems, lettering or borrowed symbols; hospital uses the orange hand; Supply depot shows rockets;
  `check_assets.py --places-only` passes on all files after the rebuild (run once, 2 s).
- Still for the lead: the `names.json` `steam_engine` line must go when the art merges, or the new model is never drawn.
