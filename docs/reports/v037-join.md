# v0.3.7 join

Joiner, 11 Dec 2026. Main checkout, branch `main-dirtside`, from 05888ba3. Each track merged `--no-ff`, built after each.
Every track made commits (materials 5, shapes 13, light 11, ragdolls 10, draw 14, pace 13), and every worktree was clean. No track joined empty.

| Track | Merge | Conflicts | Build (Release) |
|---|---|---|---|
| materials | 974ab643 | none | 0 errors, 22 warnings (old) |
| shapes | 0fc7b87d | none; `layers.json` is materials' (plate 8, turf 4) | 0 errors |
| light | 0adf7fcc | none | 0 errors |
| ragdolls | 68209497 | none (`planet.json`, `settings.json` shared with light: separate lines, both parse) | 0 errors |
| draw | 42ffe49c | none (`CrowdPart.cs`, `check_assets.py` auto-merged; get-up line and loads both kept) | 0 errors |
| pace | f4a20817 | none | 0 errors |
| join seam | 91628f08 | | 0 errors, 20 warnings |

## What the join added
- Pace left one join item: print the ragdolls' `RagdollTimes` in the state line. The state line already prints each part's own line,
  and the crowd's carries the ragdolls' step and wait. That line (`CrowdLive.LiveTimes`) now also gives the last step's ms and the steps so far. One line, no new plumbing.

## Checked after the join
- All 221 shaders compile on the processor, both variants (a throwaway program in the joiner's scratchpad calling `ShaderLoader.CompileAll`). Broken once on purpose (a copy of `ground_plants.frag`): caught.
- `check_assets.py`: 199 checked, 64 failing: exactly the same 64 old failures as before the update (VRAM, thatch variants, `ridge_piece` bug layers, goods without UVs). 199, not 224, because light deleted the WinterLine leftovers.
- Nothing in `src`, `data` or the release lists names a deleted WinterLine file.
- `View.cs`, `WarView.cs`, `SideView.cs`: untouched by every track.
- New numbers each have a `settings.json` line: `plantDay`, `followDamp`, `followFrom`, `bugPatchBig`, `fillsNew`.
- No icon changed, so the icon sheet was not remade. The new bug loads are git-tracked and in `tools/release_needs.txt`.
- No code found swallowed by a mid-line `//` in the added lines.

## Open seams (for the lead)
- `fastFps` (60 to 40) lives in `data/interface.json` and has no `settings.json` line. It had none before either.
- Pace's patch-note line says the frame rate may drop to about 40 at 2x and 4x when catching up. The owner said "during fast time". Confirm the wording.
- Not done by the tracks, on purpose: F44 (no picture shows a pop), shell light-through (`place.frag:55`), F27's soft band (owed only if e14 still shows squares), seams on thin rounds (shapes), F02 partly met (Tunnel bug and Psybug kill clips still swing the man with the bug's hand), F15 bodies still sink 1-6 cm.
- Shapes: never rebuild places before materials' `layers.json` is in. It is in now, so a rebuild on `main-dirtside` is safe.

Not done here, as briefed: no version bump, no deploy, no tests, game not run, worktrees kept.
