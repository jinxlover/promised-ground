# v0.3.7 review: the joined update, checked where the tracks meet

Read `git diff ea74f572..HEAD` on `main-dirtside` (76 commits, six tracks and the join). No tests written or run; the game was not run.

## Fixed
- **Live ragdolls' ground (ragdolls F34 meets the men's patches).** The ragdolls' shared height scratch grew to 128 x 128 for big bugs, but every
  patch, the men's 64 x 64 ones too, handed Jolt the whole 16,384 numbers while saying it has 64 x 64. Jolt asks for exactly n x n. Now each patch
  hands over its own n x n. (`src/Dirtside/Anim/RagdollLive.cs` MakePatch.) If Jolt refused the shape, no live ragdolls would have started at all.

## Checked and fine
- Ground glow picture (draw F21): binding 8 is in the ground set's layout and written; only `ground.frag` reads it; the minimap's map has none and never needs it.
- Light's shader changes vs draw's: `ground_plants.frag` only reads the frame's colour slot w; `ground_common.glsl` gains binding 8, unused by the others.
- Deleted WinterLine files: nothing in `src`, `data`, `tools/release_needs.txt` or the publish scripts names them; the 16 removed sound keys are named nowhere.
  Every file the release list names exists (two lines are build outputs, as before).
- Kept crowd kinds (draw F43) vs ragdolls: the fitted shapes and the bug rigs only read a kind's points; the pass sets FirstRow/FirstLook again each battle.
- Pace's sleeping-nest skip (S1): every wake clears Deep, which ends the skip at once; Show is not skipped (Spectate, online, the bug player see them).
- Fast time: every caller of Run/Batch in the game steers it; tools start with no clock (0) and step the whole count. Online guest: no rules here, nothing changes.
- Saves: every new field in the rules is marked not saved, or is a plain number; Crew is marked. Old saves: `_still` is worked out again.
- Settings: plantDay, followFrom, fillsNew, groundStill, bugPatchBig each have a line; all changed JSON files parse.
- No code is swallowed by a mid-line `//` in any added line (scanned every added src, shader and tool line).
- Protocol stays 7: nothing on the wire changed (View.cs, WarView.cs, SideView.cs, Net untouched).

## Open, for the lead (not changed: numbers and wording are the owner's)
- **fastFps 40 also covers 2x and 4x, and meets the ragdolls' fast-time rule (F18).** At 4x a frame of 40 fps is 0.1 s of war, exactly the
  edge where new deaths stop falling live (four steps a frame x 1.5). At 4x near 40 fps the dead will switch between live falls and baked
  falls from frame to frame, and the live ones run at about two thirds speed. At 60 fps (v0.3.6) 4x stayed live. Ask the owner whether
  "fast time" means 16x and 64x only; if so, 2x and 4x should keep the 60 floor.
- fastFps has no settings line: no number in `data/interface.json` has one (the settings page covers `data/battle/` only). Same as before.
- Crew threads now spin up to 1.5 ms between runs during every batch (S2), at 2x and 4x too, while the crowd's own threads work beside them.
  Watch the processor's crowd ms at 4x and 16x in the capture.
- A man thrown again after the ground moved (F25) is woken only at 1x-4x; in fast time he stays where he lay until it ends (by design).

Build after the fix: 0 errors, 22 old warnings. Commit `ddca1550`.
