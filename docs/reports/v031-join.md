# v0.3.1 join

All six tracks joined into main-dirtside, in the contract's order, each with `--no-ff`. Every track had commits
(audio 6, infantry 18, bugmove 9, regroup 4, medbug 13, melee 22). The Release build succeeded after each join.

| Track | Merge | Conflicts |
|---|---|---|
| audio | clean | none |
| infantry | clean | none |
| bugmove | clean | none |
| regroup | 2015b117 | settings.json, Houses.cs `Muster`, PlaySound.cs |
| medbug | 0c9fe824 | bodies.json, tactics.json, Houses.cs, BugHand.cs, HiveMail.cs, CrowdPart.cs, GorePart.cs, CommandPanel.cs, Commands.cs |
| melee | 3593122d | Bugs.cs strike block, CrowdPart.cs, LiquidColours.cs |

Every conflict kept both sides. The merge commit messages list each resolution.

## Fixes made in the join
- **Medbug merge:** `Commands.Rechase` (regroup) now carries the chase's Force (medbug) through a re-key. Without this the build failed.
- **f1ef7b61:** a Medbug that regroups forgets its old filling place (`_fill`). A corpse swapped by regroup stays in bugmove's carcass cover ring. Both items were in the regroup and medbug reports' joiner notes.

## Checks
- All data JSON files parse.
- All 217 shader variants compile offline (`ShaderLoader.CompileAll`, fresh, no graphics card). A shader broken on purpose made it fail.
- Every file the tracks added to `tools/release_needs.txt` exists and is tracked.
- No changes under `server/`. Protocol is still 2, in both ONLINE.md and the server.
- No tests were written or run, and the game was not run.

## Needs the owner
- Vote on the v0.3.1 sound board (audio). The 14 new sounds stay silent until then.
- melee: deviations 1 to 3 (no height-field ground patch, no live pins on held men, torn limbs are rigid pieces) are scale-backs of the binding Q1 answer. The reviewer left them for the lead's call.
