# b5-final: Build 5 (v0.1) final pass

Branch `build5`, worktree `E:/Dirtside-data/wt/build5`. Brief: EXEC5.md section 8 plus the lead's final-pass brief. Nothing published, zipped, pushed or alerted. The game was never run.
The contracts step (C0) was already complete on this branch (all 11 steps, `b5-contracts.md`); every wave 1-5 track is joined. This pass starts after the wave 5 join (8666452).

## 1. Release build
Whole solution, Release, `--no-incremental`: 0 errors. 51 warnings, all from Build 4 or older (BRUTALCORE0011 in PlaceModel/LayerTextures/PlacesPart/HeldWeaponTests, CS0649 in SaveTests and Blueprint, CS0169 SupplyTool, CS0414 Ui, CS8602 PlayApp:394). Four new ones were Build 5's (LookSheetTests:54, PlaceTests:66, 67, 111): fixed with UTF-8 names.

## 2. Crash checks (each `python tools/run.py --max 3`)
| Check | Result |
|---|---|
| **B5CrashTests** (new, `tests/Dirtside.Sim.Tests`) | pass, about 2 s of stepping for 105 s of war. Broken once on purpose (repair depot step returned at once): failed "the repair depot never mended the damaged truck"; restored, passes |
| SaveTests (7), SettingsTests (2), SavesTests (2), KeyMapTests (4), B4CrashTests (both projects) | pass |
| B3CrashTests | **failed**: no Plough was made (Build 5: crews come from *idle* workers and the start works took all 20). Test now starts with 12 more workers. Passes |
| B4CrashTests.WorkersDigThenGoHome | **failed**: no worker went home in 150 s (Build 5: four hands to a line, the line takes about 150 s). Given 240 s. Passes |
| B5ContractsTests (word test, key test) | **failed**: the word test caught the supply depot slider's inner name `depot.want` / deed "depot want"; renamed `supply.want` / "supply want" (Tutorial, WarPanels, PlaySmoke, CONTRACTS.md, tutorial check). The key test asked CONTROLS for "A slide." where the docs say "**C while sprinting** slides": test reads the docs' line. Passes |
| Every other B5 check, RocketTruck, TruckModel (Sim 59, front end 53 incl. LookSheet, Place, Panel, Tutorial, Ghost, Sound) | pass |

B5CrashTests' one war: Detach on Ctrl+1 then Move, Face, Hold, Stop; a forced move (Force); influence refusing a supply depot 500 m out; a ghost waiting for iron, then Deconstructed; a finished depot Deconstructed; the repair depot holding rockets (TakeRockets: none from the ship, 4 from the depot) and mending a parked truck; a Sower raised from idle workers firing a 16-rocket ripple; a Plough made from idle workers biting a 10 m line to the end; blood poured into a trench until it floods; a heavy wound bleeding out, a light one getting up; a mortar bomb on a man in the open; a squad holding in the open digging 5 foxholes; a tunnel heaving under watched ground; three squads on Advance: a 16-sided base line and one garrison squad; the unseen Hive not drawn and a heave by it hidden. Saved, loaded, stepped 100 ticks.

**Read for crash risks:** the new code's throwing calls (First/Single/Last/Max/Min), divisions and indexing from orders; nothing found beyond the above. Version: `Directory.Build.props` 0.1.0, shown "v0.1" in the log's first line and the menu; `version.txt` is written by the publish tools.

## 3. Items 1-36 and the owner's answers
Done = in code and checked. "Art waits" = the code works with the stand-in; the art is made on its branch and waits for the owner's yes (Q1: v0.1 is held until then).
| # | Status |
|---|---|
| 1 liquid (flow, craters, trenches by volume, 0.5 m flood, soak, dry, plume, wading, purple metallic juice) | done |
| 2 poses kept; cover decides; poses change aim and hits (Q11) | done |
| 3, 34 Engineers' range, far jobs only when placed or assigned, hammer | done |
| 4 command panel option B, Build above | done |
| 5 first person: streaks, grey boxes, panels hidden, sights, recoil, slide, legs | **partly**: code done; arms-and-legs art made for the rifleman only (art waits); other soldiers' first-person art and the launcher's tube in the held view not made |
| 6 diggers: 10 m stretches, one team each | done |
| 7 truck model (scale, three states, coat-colour tarp, benches) | code done, art waits |
| 8 gothic buildings, hand-made ruins, repair depot | code done, art waits |
| 9 Factorio placing, R / Shift+R, waiting ghosts with "!" and hover, locked greyed | done |
| 10, 16 inserters, Deconstruct, Supply depot | done (word test passes) |
| 11 smart Deconstruct, wrecks cleared | done |
| 12 Engineers' back kit, folding tool | done (stand-in boxes, as gameplay-before-looks asks) |
| 13 icons on their units | done |
| 14 fog: every bug drawing path, last-seen ghosts | done |
| 15 commander's base line in depth, follows influence, garrison (Q8) | done |
| 17 tutorial teaches ammunition, manpower, hospitals | done |
| 18 sound picks, pump and belt silent, new sounds (Q10) | **partly**: picks applied, pump and belt silent; new Sower, Plough, bug-growth and heave takes wait on the owner (art/b5-sound); until then the Sower fires silently |
| 19 influence | done |
| 20 the Sower, rockets a good, Rocketry, over the cab, commander's Sowers (Q6) | code done, model art waits |
| 21, 25 Fill a squad removed; squads grow by medics, hospitals, joining | done |
| 22 research tree tighter + search | done |
| 23 yard box removed, supply depot goods room | done |
| 24, 31 single men, profile cards, Ctrl+number, double-click follows, Ctrl+click | done |
| 26 self-care, Hold means hold, fell back holds | done |
| 27 ring men into cover | **partly**: men take cover beside trenches, banks and bunker walls; they don't go *into* a bunker with room by themselves (needs a per-man garrison change) |
| 28 ring size by drag | done |
| 29 big-group drag, forced double right-click | done |
| 30 commander squads jitter in direct control | done |
| 32 hellish planet | **partly**: drawing done with today's colours; palette, spires and textures wait on the owner (art/b5-look); far vent smoke as a standing column not built |
| 33 dig in on arrival (foxholes, then a trench; not forced, not flooded) | done |
| 35 the Plough remade (scoop by scoop, spoil bank at the back, Hold) | code done, model art waits |
| 36 visible tunnels, smooth pour | done; heave sound waits (art/b5-sound) |
| Q3 crews from idle workers; Q4 repair depot; Q5 tarp coat colour, Plough wreck; Q7 ruins fade; Q9 arms and legs; wrecks stay; version 0.1 | done in code (Q5, Q7, Q9 models wait) |
| Q1, Q12 hold v0.1, ask before release | held: nothing published |

## 4. Art branches (none merged; each waits on the owner's yes)
`art/b5-buildings` (2 commits), `art/b5-fp` (1), `art/b5-look` (4), `art/b5-sound` (3), `art/b5-vehicles` (6). Every path they add is read by name with a fallback to the stand-in (places and `<kind>_ruin.place`, `soldier_rifle.fp/.legs`, `plough.vehicle.json`, `sower.vehicle.json`, `spire_*`, ground `*_a/_n.png`, the audio bank).
Trial merges (`git merge-tree`, nothing written): buildings, fp, sound and vehicles merge clean. **`art/b5-look` conflicts in `data/battle/planet.json`**: take the art's palette but keep build5's `look.liquid` block (the only key the art side lacks); without it the game stops loading, by name. Also for the lead (from building-models): the `names.json` `steam_engine` line must go when the buildings art merges.

## For the lead
- Docs updated: BUILD5_TRY (a "Not in yet" line), CONTROLS (first person's missing pieces), PLAN section 1 (final pass and still-owed lines), GAME_BIBLE 8.14 rows marked built.
- `check_assets.py` full run still shows 9 failures already on build5 (LOD2 names, dead trees, truck, VRAM 1.79 of 0.8 GB), per gaps; not run here.
- The listening board needs republishing with the new takes (b5-sound).

## Questions for the owner
None new. Open ones from the tracks are listed in `b5-join-Wave-5.md` (silent Sower until the takes are approved, the hospital tutorial step, the Sower name, the slide pose).
