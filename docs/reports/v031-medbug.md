# v0.3.1 track: medbug (plan 06)

The Medbug (the bugs' Chrism) and the double right-click charge for bugs. Branch `track/v031-medbug` from `c13d6a56`. Done; builds (Release, no new warnings). No tests written or run, the game was not run, nothing downloaded.

## What it does
- **Medbug rules** (`War/BattleSim.War.Chrism.cs`): 5 in every war nest (4% of the Blade bugs' share). Once a second each picks the hurt bug of its own nest that needs it most (worth, hurt, bleeding, near). It runs to its flank, climbs on (0.8 s) when the patient is slow, rides at the patient's back point and spits a gob every 1.2 s: health up, bleeding stopped, one lost leg or plate grows back over 20 s of gobs. Shell chips stay. Gets off by a real leap beside the patient (whole again, sac dry, patient dead, moved, burrowing, thrown, a blast). Hops off and waits through a tear, stays on through a big bug's charge, never starts a climb in a charge. Empty sac: filled at a Basket bug (or the nest mouth) for 3 food. Cut off: gets off and holds still; wild: spills its sac. Killed on a back: falls from there. The Hive thinks "Medbugs healed N this attack".
- **The charge**: a double right-click on a nest's Move or Attack sets `Forced` ("Charging"), goes over the ground (no tunnel), rushes at once on an Attack. Ends on a Move within 20 m of its point, on an Attack after 10 s with no man within 70 m. Every other order ends it.
- **Bug player**: "Add a Chrism" button ("Add a Medbug" behind it), up to 10 a nest, 5 at a click, 20 food; nests you raise keep 5 places for them. Medbug counts and price under the buttons.
- **Model** (`tools/blender/bugs/chrism.py`): small flat bug, long hooked legs, a glowing see-through crop under pushed-apart rear plates, pad brushes, a spout. Gore, 10 clips (the workers' moves plus mount, cling, spit), card, icon. Built at the workers' scale and written at 0.562 of it (the model, gore and clip roots together): 0.55 m high, radius 0.43, as the owner's Q2 answer (knee high).
- **Back points** (`tools/blender/bugs/backs.py`, bodies.json `backs`): each bug kind's back point from its own model, as the picture finds a seat. Rules, table and picture put a clinging Medbug at the same spot.
- **Picture**: seated on the back point (middle plate's joint), climb drawn from where it started in the patient's frame, crop glow by sac, salve coat on wounds (glows, goes out over 8 s, dries), parts growing back scaled in from their root, salve drops from the spout (a few rest glowing on the ground).
- **Window**: "Charging" solid orange line and colour, orange ring on a forced Move, the hint in the bugs' words, and the chase re-sends keep the charge.
- **Docs**: GAME_BIBLE 8.31 + names table, DOCTRINE 3d's one exception, BUG_INDUSTRY row, CONTROLS bug lines, field book.

## View.cs / SideView.cs / WarView.cs
- None changed by this track.

## Files outside my own (small hunks)
- `Battle/BattleSim.Thrown.cs` (melee): `Launch` keeps a falling Medbug's height. `shaders/crowd.vert` (melee): burnLook passes all its bits. `shaders/gore_drop.vert` (melee): salve beads rest on the ground. `Crowd/CrowdPass.cs` (melee): 16 part-root rows before each kind's rows.
- Review fixes: `War/BattleSim.War.Quiet.cs` (Coasts), `War/BattleSim.War.HiveGrow.cs` (DeepAsleep), `War/BattleSim.War.HiveMail.cs` (BugTreats), `War/V031Data.cs` (ChrismData gains five numbers at its end), `Play/HoverLabel.cs`, `Crowd/CrowdKind.cs` (Grows), `Gore/GoreFluid.cs` (Clear), `Liquid/LiquidColours.cs`.
- `Render/FrameLighting.cs` + `shaders/lighting.glsl`: `LookSalve` appended to the frame block. `Play/CommandPanel.cs`: the button. `Battle/BattleSim.cs`: a spitting Medbug keeps its seat. `tools/blender/check_assets.py`: one budget line.

## Review fixes (all ten findings taken)
1. A Medbug killed on a back now falls from it: the on-back test reads the tick's snapshot (`Kill` sets Act.Dead first) and Climb.
2. A tending or filling Medbug never coasts (`Quiet.cs` Coasts) and is never deep asleep (`HiveGrow.cs` DeepAsleep), so refills take `refillTime` and healing goes on in a sleeping nest.
3. `StepJoins` names a Medbug as a Medbug.
4. The hover says "Treating" (InspectBug code 10, `BodyJob.Treating` set).
5. A Medbug sits in the rider seat nearest the back point; riders never take it or the seat beside it.
6. The drawn climb runs over `chrism.climbTime` as the rules go by now.
7. Gore level none: the salve drops still fly (blood cleared once); no blood, pieces or stains.
8. Model rebuilt at 0.55 m (bodies.json height 0.55, radius 0.43; clips rewritten).
9. Numbers to data: `tactics.chrism` wait, fillNear (settings), spitClip, leapGap, fallGap (internal); the salve colour comes from planet.json only.
10. `crowdGrow` reads only bug kinds' part roots (`CrowdKind.Grows`), so the Ox's belt bits are never a growing part.

## For the joiner and lead
- bodies.json: expect the bug_guard comma conflict; keep bugmove's numbers. Re-run `python tools/blender/bugs/backs.py` if any bug model is rebuilt.
- regroup: `MoveInto` clears `_tends` (as the contract says) and should also set `_fill[i] = -1` for a moved Medbug. `StepJoins` now names the joiner by role ("A Medbug has joined its nest"): keep that line if regroup's copy of `BugHand.cs` conflicts.
- bugmove: 03 A.6 "badly wounded go to the nearest free Medbug" is in Bugs.cs (a free Medbug: `Role.Chrism`, `PatientOf(i) < 0`).
- Sounds (chrism_spit, chrism_skitter) are the audio track's.

## Needs the owner
- Nothing.
