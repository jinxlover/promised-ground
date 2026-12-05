# b3-final: the last pass of Build 3

5 December 2026. Branch `build3`, worktree `E:/Dirtside-data/wt/build3`. The owner: "skip the test suite and just test for things that will crash the program, fix those". Game never run.

## Done
- **Build:** whole solution, Release, 0 errors. Two new warnings fixed (`WarMarks._groupsN` left unused by hands-ui; UTF-8 names in `B3LabelsOreTests`). The rest are old.
- **Crash checks, one run:** `SaveTests`, `SavesTests`, `SettingsTests` (rerun alone: the first filter missed it, it has no namespace), `B3CrashTests`. All passed.
- **`B3CrashTests` extended:** its war now also has a squad sent into a dug trench, one into the bunker, one onto a truck, the meeting point on the bunker, four Engineer squads told to one outline, a Plough researched, made and told to dig, a gun kit ordered at the fitting hall and fitted, three squads joined as J joins them, then split. It checks men were seen in the trench, the bunker and the truck, at least 2 Engineer squads on the site, the Plough "Digging", the kit fitted, experience gained. ~5 s. Broken on purpose once (kit fitting throws): it failed.
- **Code read for crashes** (new renderer files never run by tests: CommandsIntent, WarBar line tool, WarPanels bunker and fitting panels, HoverRest, LineDraw, WarLabels, WarMap, WarMarks, WarYard bunker, OreYard, CrowdKind Plough; sim Garrison, Plough, Kit; saves): no crash found. Index reads are bounded, enum switches have defaults, J/K keys have defaults, new state saves by reflection, Build 2 saves fail with a message.
- **Stopgaps:** the "Not in this build" locks and the bunker text were already undone by the join waves; checked, none left.
- **Docs:** `BUILD3_TRY.md` rewritten as one line per item 1-23; `CONTROLS.md` Plough and kit lines; `PLAN.md` section 1 "not yet built" line replaced. GAME_BIBLE rows were already in.
- View.cs, Orders.cs, WarView.cs, PlayPart.cs: not changed here.

## Items 1-23
| Done | Partly | Not done |
|---|---|---|
| 1, 2, 3, 4, 5, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23 | 6: any number of one kind joins; lone specialists can't merge into squads because none exist yet | none |

Small gaps inside done items (from the track reports): a rifleman at a bunker's second nest fires his rifle; men in a bunker don't fetch ammunition; a Shift-queued "go in" happens at once; no flag sound; bands don't seek idle cover; the commander never fills the player's bunkers; F10 can't be rebound.

Owner answers: done: Coal, head start, saves may break, F10, gas sleep + medics + hospital + carry after combat, Normal 2.5 s, Glue/Flame names, idles for every building, no Auto formation, bunker cut-away and door, entering bunkers and trucks, hover + "!" + Alt, idle cover within 25 m unless Hold, merging any number of one type. Partly: specialists merging (no specialists yet).

## Questions for the owner
None new. The track reports' questions stand (each `b3-*.md`, defaults kept).
