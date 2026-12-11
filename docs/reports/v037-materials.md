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
| F40 | Timber, burlap, earth and ground `planks`: a seamless pass (edge bands cross-faded with a best-matching shifted copy) and a wrap-safe resize. Edge jumps now 0.8-1.1x (were up to 1.5-1.6x). |

Tile contract: plate 8 m, turf 4 m, others unchanged; `layers.json` written by the tool.
`build_ground.py` now takes names (`build_ground.py planks`) so one texture can be remade alone; only planks was remade.

## Checks (CPU only, no game run)
- Measures and 3x3 old/new tilings: `E:/Dirtside-data/v037-prep/scratch/materials/` (`tile_*.png`, `sheet2.png`, tools in `tools/`).
- `check_assets.py --places-only`: pass. `--bugs-only` fails on `ridge_piece*.place` ("ours with bug layers"); the same fail is on main-dirtside, not from this track.

## Notes
- No View.cs / WarView.cs / SideView.cs change. No other track's files touched.
- Shell's light-through (`place.frag:55`, 0.45) left as is (Left out in 20-fixes; look at it on a still).
