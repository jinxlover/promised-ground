# v0.3.7 ragdolls track: report

Plan: `E:/Dirtside-data/v037-prep/plan-v037-ragdolls.md`. Fixes only. No tests run, game not run. Builds clean (Release). Measuring scripts: `E:/Dirtside-data/v037-prep/scratch/ragdolls/`.

| Item | Done |
|---|---|
| F02 grab-kill clips | The bake recorded the pins too. Fixed, 38 `killed_*` clips + `torn_lower` re-baked (kills.json untouched). Joint turn a frame while held, median: was 174-179 degrees, now 5-56; hips a frame, median: was 0.5-3 m, now 0.01-0.16 m (`clipworld_final.txt`). **Not met for every frame:** the largest hip steps while held are still 1.5-2.4 m (tunnel_furrow 2.42, tunnel_maul 2.04, tunnel_tear 1.84, psy_lift 1.47) and 0.6-0.9 m (shield and guard moves, psy_snatch). Measured against the bug's own grip (`scratch/ragdolls/pinpath.py`): in those frames the bug's hand itself moves as far (tunnel_tear hand 1.97 m, hips 1.81; tunnel_maul hand 2.16, hips 2.04; psy_snatch 0.92 / 0.90). The Tunnel bug's kill clips swing the gripping hand 55-70 m/s, and the man goes with it. Two frames run ahead of the hand (psy_lift at 0.43 s: hips 1.47, hand 0.86; shield_dig at 0.87 s: 0.87 / 0.47): there the bug's two grips move apart while both hold him, and he is stretched between them. So the owner may still see a grabbed man jump with a Tunnel bug's or Psybug's hands; the fix for that is the bugs' kill clips (their speed), not the ragdoll, and is left for the owner to judge. |
| F15 sunk men | Capsules fitted to each man kind's own mesh at load (`Ragdoll.Fit`), plus one capsule for kit on the back (gunner's drum). Live slots take their kind's shapes as they start. Weight kept as before. Lying on his back the shapes now reach within 0-3.5 cm of the mesh (was 3-23 cm short); per body most sink 1-6 cm (coat tails at the hips up to 10). A sergeant's aerial is left out (thin). |
| F16 limbs snap | Live swing joints get anatomical frames (hip 55 ahead and 15 out, 75/45; shoulder 45 ahead, 80/65; spine, chest, neck 10 ahead). Every pose men go limp from (kneel, crouch, run, walk, aim, prone, reload) now sits inside (`cones.py`). The bake keeps its old frames. |
| F18 slow motion | A frame of more than 1.5x what four steps cover: this tick's dead take the baked falls. Calm counts physics time. |
| F23 jump | Live start from the drawn blend (place, turn, clip time). |
| F24 hip spring | Critically damped against the rules' speed (`followDamp` now a share, 1); pull across the ground only while flying or, dead, more than `followFrom` (1 m) off. Men and bugs. The rules' speed is per second of the physics time stepped that frame (review fix). The living are pulled on across the ground (review fix), so a knocked man doesn't glide up to 1 m as his get-up blends in. |
| F25 piles | Resting bodies stay unless the ground under them really moved (5 cm); a shaken dead man is thrown again in his own slot. Bugs whose ground moved leave as before. |
| F26 get-up | Face up/down from the ragdoll's chest; the get-up starts turned to lie as the ragdoll lay and eases to the rules' heading over the clip. |
| F34 big bugs | 128 samples a side (`bugPatchBig`), counted as four fills. |
| F35 bug legs | Femur cones 95. |
| F45 hops | New ragdolls' own ground first, under `fillsNew` (12). |
| F49 | `living` 0.1. |

New numbers (planet.json ragdoll block + settings lines): `followFrom` 1 (the dead only), `fillsNew` 12, `bugPatchBig` 128, `groundStill` 0.05 (F25, was in code); `followDamp` 8 -> 1 (its meaning changed), `living` 0.2 -> 0.1. Defaults in `V031Data.cs` RagdollData (old planet.json still loads).

Files outside the plain list: `CrowdLive.Bugs.cs` (ragdoll bug code, nobody else's), `CrowdPart.cs` one line at the get-up pick (:623), `RagdollRig.cs`. View.cs/WarView.cs/SideView.cs: not touched.

For the pace track: `CrowdPart.RagdollTimes` = (StepMs, WaitMs, LastMs, Steps).

For the lead: crash check should load every man kind (each fits its shapes and the live world makes a holder body per extra kind), play a fight at 1x and 16x, and save/load with corpses. Read in code, not staged: grab near/far, >128 ground changes, a big bug's death, a get-up.

## Review fixes
- **F24 speed (reviewer 2):** the speed was divided by the frame clamped to 0.1 s. Agreed it was wrong, but the fix is not the game time: the pull acts only for the physics steps run that frame (at most 4 x 1/60 s), so the speed is now the rules' move over that time (frames with no step wait for the next). Dividing by game time would brake bodies to a quarter of the rules' pace at 16x (slow motion again, F18's complaint). The old value never drove anyone past his spot (0.1 s is always more than the steps run), it lagged. A jump in the rules' place is capped at 30 m/s (was dropped to 0).
- **Get-up slide (reviewer 3):** fixed as above: `followFrom` holds for the dead only.
- **Numbers in code (reviewer 4):** `GroundStill` moved to data (`groundStill`). `Behind` (1.5) stays in code: it is the rule F18 asked for, not a setting.
- **torn_lower (reviewer 5):** now baked from biter_pair (the last halves move); no code plays it. Left.
