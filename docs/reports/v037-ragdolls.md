# v0.3.7 ragdolls track: report

Plan: `E:/Dirtside-data/v037-prep/plan-v037-ragdolls.md`. Fixes only. No tests run, game not run. Builds clean (Release). Measuring scripts: `E:/Dirtside-data/v037-prep/scratch/ragdolls/`.

| Item | Done |
|---|---|
| F02 grab-kill clips | The bake recorded the pins too. Fixed, 38 `killed_*` clips + `torn_lower` re-baked (kills.json untouched). Joint turn a frame while held, median: was 174-179 degrees, now 5-56; hips a frame: was 0.5-3 m, now 0.01-0.16 m (`clipworld_final.txt`). The violent moves (Tunnel bug mauls and shakes, Psybug holds) still whip the head and free arm past 40 degrees in some frames: a hand-shape bake shows the same, so it is the bug's shake, not the fix. |
| F15 sunk men | Capsules fitted to each man kind's own mesh at load (`Ragdoll.Fit`), plus one capsule for kit on the back (gunner's drum). Live slots take their kind's shapes as they start. Weight kept as before. Lying on his back the shapes now reach within 0-3.5 cm of the mesh (was 3-23 cm short); per body most sink 1-6 cm (coat tails at the hips up to 10). A sergeant's aerial is left out (thin). |
| F16 limbs snap | Live swing joints get anatomical frames (hip 55 ahead and 15 out, 75/45; shoulder 45 ahead, 80/65; spine, chest, neck 10 ahead). Every pose men go limp from (kneel, crouch, run, walk, aim, prone, reload) now sits inside (`cones.py`). The bake keeps its old frames. |
| F18 slow motion | A frame of more than 1.5x what four steps cover: this tick's dead take the baked falls. Calm counts physics time. |
| F23 jump | Live start from the drawn blend (place, turn, clip time). |
| F24 hip spring | Critically damped against the rules' speed (`followDamp` now a share, 1); pull across the ground only while flying or more than `followFrom` (1 m) off. Men and bugs. |
| F25 piles | Resting bodies stay unless the ground under them really moved (5 cm); a shaken dead man is thrown again in his own slot. Bugs whose ground moved leave as before. |
| F26 get-up | Face up/down from the ragdoll's chest; the get-up starts turned to lie as the ragdoll lay and eases to the rules' heading over the clip. |
| F34 big bugs | 128 samples a side (`bugPatchBig`), counted as four fills. |
| F35 bug legs | Femur cones 95. |
| F45 hops | New ragdolls' own ground first, under `fillsNew` (12). |
| F49 | `living` 0.1. |

New numbers (planet.json ragdoll block + settings lines): `followFrom` 1, `fillsNew` 12, `bugPatchBig` 128; `followDamp` 8 -> 1 (its meaning changed), `living` 0.2 -> 0.1. Defaults in `V031Data.cs` RagdollData (old planet.json still loads).

Files outside the plain list: `CrowdLive.Bugs.cs` (ragdoll bug code, nobody else's), `CrowdPart.cs` one line at the get-up pick (:623), `RagdollRig.cs`. View.cs/WarView.cs/SideView.cs: not touched.

For the pace track: `CrowdPart.RagdollTimes` = (StepMs, WaitMs, LastMs, Steps).

For the lead: crash check should load every man kind (each fits its shapes and the live world makes a holder body per extra kind), play a fight at 1x and 16x, and save/load with corpses. Read in code, not staged: grab near/far, >128 ground changes, a big bug's death, a get-up.
