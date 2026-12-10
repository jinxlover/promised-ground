# v0.3.1 track: medbug (plan 06)

The Medbug (the bugs' Chrism) and the double right-click charge for bugs. Branch `track/v031-medbug` from `c13d6a56`. Done; builds (Release, no new warnings). No tests written or run, the game was not run, nothing downloaded.

## What it does
- **Medbug rules** (`War/BattleSim.War.Chrism.cs`): 5 in every war nest (4% of the Blade bugs' share). Once a second each picks the hurt bug of its own nest that needs it most (worth, hurt, bleeding, near). It runs to its flank, climbs on (0.8 s) when the patient is slow, rides at the patient's back point and spits a gob every 1.2 s: health up, bleeding stopped, one lost leg or plate grows back over 20 s of gobs. Shell chips stay. Gets off by a real leap beside the patient (whole again, sac dry, patient dead, moved, burrowing, thrown, a blast). Hops off and waits through a tear, stays on through a big bug's charge, never starts a climb in a charge. Empty sac: filled at a Basket bug (or the nest mouth) for 3 food. Cut off: gets off and holds still; wild: spills its sac. Killed on a back: falls from there. The Hive thinks "Medbugs healed N this attack".
- **The charge**: a double right-click on a nest's Move or Attack sets `Forced` ("Charging"), goes over the ground (no tunnel), rushes at once on an Attack. Ends on a Move within 20 m of its point, on an Attack after 10 s with no man within 70 m. Every other order ends it.
- **Bug player**: "Add a Chrism" button ("Add a Medbug" behind it), up to 10 a nest, 5 at a click, 20 food; nests you raise keep 5 places for them. Medbug counts and price under the buttons.
- **Model** (`tools/blender/bugs/chrism.py`): small flat bug, long hooked legs, a glowing see-through crop under pushed-apart rear plates, pad brushes, a spout. Gore, 10 clips (the workers' moves plus mount, cling, spit), card, icon. Built at the workers' scale and written at 0.46 of it (the model, gore and clip roots together).
- **Back points** (`tools/blender/bugs/backs.py`, bodies.json `backs`): each bug kind's back point from its own model, as the picture finds a seat. Rules, table and picture put a clinging Medbug at the same spot.
- **Picture**: seated on the back point (middle plate's joint), climb drawn from where it started in the patient's frame, crop glow by sac, salve coat on wounds (glows, goes out over 8 s, dries), parts growing back scaled in from their root, salve drops from the spout (a few rest glowing on the ground).
- **Window**: "Charging" solid orange line and colour, orange ring on a forced Move, the hint in the bugs' words, and the chase re-sends keep the charge.
- **Docs**: GAME_BIBLE 8.31 + names table, DOCTRINE 3d's one exception, BUG_INDUSTRY row, CONTROLS bug lines, field book.

## View.cs / SideView.cs / WarView.cs
- None changed by this track.

## Files outside my own (small hunks)
- `Battle/BattleSim.Thrown.cs` (melee): `Launch` keeps a falling Medbug's height. `shaders/crowd.vert` (melee): burnLook passes all its bits. `shaders/gore_drop.vert` (melee): salve beads rest on the ground. `Crowd/CrowdPass.cs` (melee): 16 part-root rows before each kind's rows.
- `Render/FrameLighting.cs` + `shaders/lighting.glsl`: `LookSalve` appended to the frame block. `Play/CommandPanel.cs`: the button. `Battle/BattleSim.cs`: a spitting Medbug keeps its seat. `tools/blender/check_assets.py`: one budget line.

## For the joiner and lead
- bodies.json: expect the bug_guard comma conflict; keep bugmove's numbers. Re-run `python tools/blender/bugs/backs.py` if any bug model is rebuilt.
- regroup: `MoveInto` clears `_tends` (as the contract says) and should also set `_fill[i] = -1` for a moved Medbug. `StepJoins` still says "A Psybug has joined its nest" for a Medbug (regroup's file).
- bugmove: 03 A.6 "badly wounded go to the nearest free Medbug" is in Bugs.cs (a free Medbug: `Role.Chrism`, `PatientOf(i) < 0`).
- At gore Off the salve drops are not drawn (the gore part doesn't run); the coat and crop glow still show.
- Sounds (chrism_spit, chrism_skitter) are the audio track's.

## Needs the owner
- Nothing.
