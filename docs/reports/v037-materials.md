# v0.3.7 track: materials

Branch `track/v037-materials`, worktree `E:/Dirtside-data/wt/v037-materials`. Fixes only. Plan: `E:/Dirtside-data/v037-prep/plan-v037-materials.md`.
Build: Release, 0 errors. Shaders compile at start-up (ShaderC), so the one-line `place.frag` change is first compiled in the lead's crash check.

## Done
| Item | What changed |
|---|---|
| F06 | `PlacesPart.cs`: ordered, not-started plans (buildings, lines) get ghosts only when the person plays the humans (`BugUi.Playing(c.Sim)`). Playing the bugs, the computer's (or far player's) plans no longer show. Sites already begun still draw as themselves. Spectate unchanged. The headquarters line (`GhostHand.Base`) still runs whoever plays. |
| F07 | Paste: 7 thick swirling courses (was 22 thin), soft broken grooves, course ids wrap (no 2 m line), packed-earth colour sRGB ~116 (was ~172; 0.18 linear, was 0.42). |
| F08 | `place.frag:63` `0.82 + 0.36*big` (centred on 1). Plate and iron paint soot black-grey (sRGB ~55), less rust; concrete a cooler grey. |
| F09 | Plate: 8 m tile, 32 plates, straight rows (no stagger), per-plate shade .1, faint rim, about half the chips (13.8% to 6.6%), metal .6 (was .85). Mean 0.04 linear (was 0.13). |
| F10 | Shell: overlapping round scales, about 4 a metre, jittered, the lower over the upper, wraps cleanly; dull grey horn (sRGB ~92, was orange-brown). |
| F13 | Turf: 4 m tile; blotches one per tile, softer; dark patches rounder, fainter. Fibres and caps keep their size in metres. |
| F31 | Farm earth: colour kept at 30%, darker grey tint (mean sRGB 67,66,63; was 79,66,50). |
| F40 | Timber, burlap and ground `planks`: a seamless pass (edge bands cross-faded with a best-matching shifted copy) and a wrap-safe resize. Edge jumps now 0.8-1.1x (were up to 1.5-1.6x). Earth gets only the wrap-safe resize: its photo already wrapped, and the pass only softened a band at every 2 m edge (review fix). |

Tile contract: plate 8 m, turf 4 m, others unchanged; `layers.json` written by the tool.
`build_ground.py` now takes names (`build_ground.py planks`) so one texture can be remade alone; only planks was remade.

## Checks (CPU only, no game run)
- Measures and 3x3 old/new tilings: `E:/Dirtside-data/v037-prep/scratch/materials/` (`tile_*.png`, `sheet2.png`, tools in `tools/`).
- `check_assets.py --places-only`: pass. `--bugs-only` fails on `ridge_piece*.place` ("ours with bug layers"); the same fail is on main-dirtside, not from this track.

## Review fixes
- Earth: `photo(..., seam=False)`; edge detail back to the shipped level (band 8.9 vs inside 8.4; was 6.5). Only earth remade.
- `PlacePass.cs` `LayerTone`: plate and iron (1, 2) and farm earth (17) now bounce their new pictures' mean colour (0.045 and 0.062 linear), not the old pale 0.14 / orange 0.20. Rust, sheet and lumps keep theirs. Concrete's old by-eye 0.30 left as is (older than this track).
- Not changed: ship plate is 128 px a metre (8 m tile at 1024, as the plan asked), so rivets are about 5 px; look close up in the capture for softness or shimmer.

## Notes
- No View.cs / WarView.cs / SideView.cs change. No other track's files touched.
- Shell's light-through (`place.frag:55`, 0.45) left as is (Left out in 20-fixes; look at it on a still).
