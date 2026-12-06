# b5-gaps (Build 5, wave 5): what the joins left undone

Worktree `E:/Dirtside-data/wt/b5-gaps`, branch `track/b5-gaps`, cut from `build5` at 73144f8 (wave 4 join).

## Gaps found (checked against EXEC5 section 2, every b5 report and the four join reports)
| # | Gap | Where | Why | Status |
|---|---|---|---|---|
| G1 | **Wave 1's code tracks were never joined**: `track/b5-fp` (13 commits: the streak fix, item 5; the held view, arms and legs, slide, recoil, item 5/Q9; the Engineers' kit and the folding tool, item 12), `track/b5-building-models` (build_war.py, place and ruin checks), `track/b5-vehicle-models` (truck, Sower and Plough builders, variant checks). The wave 1 join took only b5-select. | build5 | join gap | joined here |
| G2 | Smoke over a damaged truck and over a new wreck (W 7.8) | `Effects/EffectsPart.cs` | vehicles-wire could not reach it in wave 4 | open |
| G3 | Belt, inserter and pole ghosts wait for goods but show no flashing icon or hover (owner answer on item 9) | views, WarBar | no waiting flag on their views | open |
| G4 | `builders.refillReach` and `plough.crew` are read by nothing | data, settings | left by men W2 and the plough join | open |

(More rows are added as the audit goes on.)

## Done
- G1: merged the three branches. Conflicts kept both sides (listed in the commit messages). check_assets selftest passes.

## Lines in files other wave-5 tracks own (for the lead)
- Joining `track/b5-fp` brings its wave 1 lines in `Play/PlaySound.cs` (hit and kill mark sound), `data/audio.json` (9 lines) and `PlaySmoke.Script.cs` (script words rightdown, rightup), and its doc lines (PLAN, ENGINEERS, GAME_BIBLE). They are fp's wave 1 work, not new edits.

## Questions for the owner
- none yet
