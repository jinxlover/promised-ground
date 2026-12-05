# b3-integrate: final integration of Build 3

5 December 2026. Branch `build3`, worktree `E:/Dirtside-data/wt/build3`. Owner's finishing rule: skip the whole test suite; only check for crashes and fix them.

## Done
- **Build:** whole solution in Release, 0 errors. 53 warnings, all from before Build 3 (checked with blame); none new.
- **Crash checks (one run each, all passed):** new `B3CrashTests` (a war with every Build 3 thing: all lessons taught, every building placed finished and as an outline, hospital, bunker, every make queued, rally on the bunker, a band joined then parted, move-into-bunker and board-truck orders, two squads to the commander, Glue and Flame bugs sent at the band; 3 game minutes; ~3 s). Broken on purpose once (a throw in the Flame bug's step): it failed. A first version passed while broken (the bugs never fought), so it now sends them in and checks Flame bugs exist. Also `SaveTests`, `SettingsTests`, `SavesTests`, `B3IdleTests`, `B3HudUiTests`.
- **Code read for crashes:** new UI (commander strip, top bar, F10), idle tables, enum switches (all have defaults), building looks by name (defaults), save-load errors (caught). No crash found.
- **Fixed (defect, not crash):** Plough and field-kit research could be bought but did nothing (tracks never ran). Locked in `war.json` with `"needs": "Not in this build"`. Bunker text no longer promises going inside.
- **Docs:** `CONTROLS.md` (commander row, F10 row, key precedence, F12 Teach), `PLAN.md` section 1 (Build 3 decisions), `GAME_BIBLE.md` register (bunker, hospital, fitting hall, Plough, Flame bug), `docs/BUILD3_TRY.md` (play sheet).
- View.cs, Orders.cs, WarView.cs, PlayPart.cs: not changed here.

## Items 1-23
| Done | Partly | Not done |
|---|---|---|
| 1 grenades, 2 bugs learn, 3 F10, 4 fair AI, 11 depot slider, 19 resource strip, 20 lighter UI, 21 commander (+ trenches free) | 6 merge (rules only, no J/K), 8 rally (old button only), 9 idles (looks yes, cover seeking no), 13 (Coal rename yes, ore colours no) | 5 labels, 7 bunkers, 10 squad bar, 12 Engineers +50%, 14 line tools, 15 ghosts, 16 trenches used, 17 enter cursor, 18 cover shield, 22 Plough, 23 kit and veterancy |

Not done = tracks `cover`, `labels-ore`, `hands-ui`, `bunkers`, `builders`, `kit-vet` never ran or never committed (no branches).
Owner answers: done: Coal, head start kept, saves may break, F10, gas sleep + medics + hospital + carry after combat, Normal 2.5 s, Glue/Flame names, idles for every building, no Auto formation. Partly: merging any number of one type (rules only). Not done: enter bunkers and trucks, bunker cut-away, bunker door, hover/"!"/Alt labels, idle cover within 25 m unless Hold.

## Questions for the owner
- Run the six missing tracks for a Build 3.1, or ship as is? (Track questions are in each `b3-*.md` report.)
