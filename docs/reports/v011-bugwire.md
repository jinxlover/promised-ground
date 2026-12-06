# v011-bugwire (v0.1.1, wave 2): the bug works' draw side

Plan A1 section 5 rows W1-W5 and the WarYard line, with the owner's answers 3, 6 and 9 (EXEC011 section 0). Branch `track/v011-bugwire`.
The bug art (`art/v011-bugs`) is not merged. Everything here works with today's boxes and picks up `assets/places/<kind>.place` and
`<kind>_ruin.place` as soon as they are merged. The lookup does not change. Nothing was run in the game.

## Done
- **W1, `PlacesPart.cs`:** a model whose file header says `"grown": true` is drawn as a bug work. It gets no scaffold, no gothic rubble,
  no hurt smoke, no lamps and no piles beside it. Its instance gets Light.W = 1, and so does its ruin.
  - Growth eases between the rules' twentieths, one easing per place (`GrownLook.Step`). It goes at the pace the rules were seen to go
    and **never runs ahead of them**, so it stops when building stops and at finished (answer 3).
  - The drawn growth moves in two-hundredths, so the kept shadows are redrawn a few times a second while a work grows, not every frame.
  - A ruin loses its growth in reverse as it fades and sinks. A kind with no ruin model of its own is drawn stripped toward its frame.
- **W2, shaders:** `place_common.glsl` gains `grownThere` and `placeOrGrown`. Every caller uses them: place.vert/.frag,
  place_depth.vert/.frag and place_velocity.frag. Ghost.vert/.frag handle a grown model too (a negative height marks it).
  - A grown face shows by its growth order, read from the Spare byte (growth << 3 | optional). That is the code `grown.py` writes.
  - Hurt takes growth away in reverse: the life goes first, and the frame stays down to a fifth.
  - The seed leaves out about two in five of the optional groups.
  - The newest growth is wet, dark and glossy.
  - Shadows and motion follow what shows. `founded()` no longer pushes grown works into the ground.
  - The ghost colour table now covers the 7 bug layers. Our buildings draw as before.
- **W3, `place.frag`:** branches for turf, paste (dries pale and matt), shell (light through thin edges), copper rib, resin and sap
  (glossy, lit through) and black glass (dark and still). Grown works get no worn bright iron, rust streaks, soot or scorch. A layer with
  no branch is drawn plain.
- **W4:** the idle rate comes from the `.place` header (`"idle"`, default 0). The hard-coded `bastion_tower` is gone.
  - A grown work's vents (its smokes) give pale mist with soot 0 whenever it stands finished, busy or not.
  - At night a faint, slowly breathing, pale amber glow sits in each vent (never green): a small ball on the fire layer, Light.W = 2.
- **W5, `HoleDraw.cs`:** with `bug_hole.place` no hole boxes are made, and the place pass draws the hole and its ruin. Tremors and heave
  stay.
- **`WarYard.cs`:** growing bug works have no orange rails. They rise with their newest course dark and wet.
  - The stand-ins use bug colours: turf, paste, shell, copper ribs, amber sap, a dark mouth. Their mark is a dull copper seam, not
    bright green, and nothing on them glows.
  - A fallen stand-in is slumped shell, paste and standing copper ribs, not soot-black masonry and iron.
- **No bug work reaches the ghost queue:** the rule is now `PlacesPart.Ghosted` (only ours), and hand ghosts of bug kinds are skipped.

## Lines outside my files
- `data/interface.json`: one new line, **`bugWorks`**: `mist` 0.45, `mistNear` 320 m, **`ventGlow` [0.6 strength, 7 breaths a minute]**
  and `night` [3, 12], the sun height in degrees (fully dark at or below the first, no glow at or above the second). It is read by
  `GrownLook`. It is look, not balance, so it has no F1 line.
- `assets/places/bastion_tower.place`: `"idle": 0.35` added to its header (it used to be hard-coded). If its Blender script ever
  rebuilds the file, that key has to be written again.
- View.cs, Orders.cs, WarView.cs, PlayPart.cs: not touched.

## Checks (`V011BugWireTests.cs`, each run with `tools/run.py --max 3`): all 4 pass, and each was seen failing once
- 0, 1 and 1,200 bug works: they grow, hurt and fall, with mist and glow, by day and by night. No garbage, no broken numbers, never
  drawn past the rules' Built, never shrinking while growing, the mist always soot 0, the glow only at night. Easing gives many small
  steps and stops where the rules stop. *Broken:* the drawn growth was allowed past Built, and the check failed with "drawn grown past
  what the rules say".
- No bug kind reaches the ghost queue in any state, while ours still does. *Broken:* the side test was removed ("a bug Mine at 0 reached
  the ghost queue").
- The 7 place and ghost shaders compile. *Broken:* a missing `;` in place_common.glsl, which failed to compile.
- HoleDraw with a hole model (tiny `fixtures/bugwire/bug_hole.place`) makes no boxes, and without one it does. *Broken:* the model was
  ignored ("Values differ").
- The 1,200 check runs the same `GrownLook` code the place pass calls. The GPU draw itself was not run (that would be running the game).
- The solution builds. My files add no new warnings.

## Not done / for the lead and bugrules
- **A hole shovelled shut** (`bug_hole_filled.place`) can only be picked once the rules tell the picture how a hole was closed. The view
  has no such field today (bugrules or the lead: one View line). Until then, a closed hole draws as blown in (`bug_hole_ruin`).
- W6-W12 belong to other tracks: the generic mound under bug works (`LiveRun.Settle`), grey wear round them, char, and the dig's cut.

## Please try this in the game (the owner, once the bug art is merged)
- Watch a new place grow: the frame comes first, then the skin, then the life. The top is wet and dark, it rises smoothly with no orange
  rails, and it stops if its builders are killed.
- Shell a psy tower to half, then down: the life goes first, the ribs stand last, then the ruin fades and sinks. There is no soot and no
  gothic rubble.
- Zoom near a burrow or the Hive: pale mist from the vents. Look at a bug work from the top camera and up close.
- Before the art is merged: their boxes are in bug colours and grow with no orange rails.

## Questions for the owner
- **The planet has no night today:** the sun stands fixed at 24 degrees. The vent glow shows only when the planet's sun is at 12 degrees
  or lower (`interface.json` bugWorks `night`), so it will not be seen until there is a dusk or night look. Should night come in an
  update, or should the glow show at today's light?

## Review (wave 2 review, 6 Dec 2026)
Read the whole diff against v011 (W1-W5, WarYard, shaders, checks). Found and fixed:
- **A grown work's moving parts stood still.** The tick kept their phase at the `.place` idle rate, but `GrownWork` drew every grown work with
  phase 0, so W4's idle rate moved nothing. `GrownLook.Standing` now takes the phase and the last drawn phase (motion stays right), as ours do.
  The 1,200-works check now also asks that the phase reaches the instance; seen failing once with the old line, then passing.
- **`WarYard.cs`: our mine and farm stand-ins took the bug colours** (paste rim, sap pods, dark pool) whenever they fall back to boxes.
  Today they have models, so nothing showed, but the boxes are the fallback; the bug colours are now for theirs only, ours as before.
Checked and fine: no bug ghosts (queue and hand), growth never passes the rules and stops at finished, no orange rails, no scaffold, rubble,
lamps or hurt smoke on bug works, ruins grown, mist soot 0 and not tied to Busy, glow pale amber and its numbers in `interface.json`
(`bugWorks.ventGlow`), hole boxes gone with a hole model, no new player text. The glow can be seen now by setting the Sun height setting low.
Note for the art merge: `layers.json` has 18 layers on this branch; the 7 bug layers (18-24) arrive with `art/v011-bugs`, and a bug `.place`
refuses to load without them (by design).
