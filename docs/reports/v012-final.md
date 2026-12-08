# v0.1.2 final pass

Branch `v012`, worktree `E:/Dirtside-data/wt/v012`. Started after the Wave 6 join (60e4df6). Done.

## Mixamo
`track/v012-mixamo` was merged before Wave 4 (5e62dea), its review commit (55f0afc) included. No track listed human clips still to convert (humans W5 converted every named list and re-baked the kill clips). Nothing owed.

## Build
- Release, whole solution: 0 errors. Warnings 55 -> 49. The six new ones (all in v0.1.2 tests: V012TrenchTests, B11ClipTests, B11SkeletonTests) are fixed. The 49 left are older than v0.1.2 (SaveTests' test records, Blueprint.Mine, LayerTextures/PlaceModel/PlacesPart UTF-8 hints, PlayApp line 419, Ui._world, older tests).

## Files the game opens
- `assets/volumes/*.wlvol` (15, git-ignored) copied from the main repo into the worktree. **The lead must copy them again into the play copy** (lore "the missing fire").
- `tools/release_needs.txt` checked against every file v0.1.2 added under `assets/` and `data/`. Added: `data/battle/items.json`, `kills.json`, `stacks.json`, `steer.json`, `works.json` (the rules read them at the start). Not added, on purpose: rooms files (inside the rules library), item/module/order/card pictures (on the icon sheet, listed), `weapon_laser_*` (the Inspect tool only; men hold `held_laser_*`, listed). Missing in the worktree only: `assets/volumes/dynamic/dyn_*.wlvol` and `shaders/compiled/*.spv` (made by the game and by publish_itch, as before).

## Crash checks (each run with `tools/run.py --max 3`)
| Check | Result | Seen failing |
|---|---|---|
| `Dirtside.Sim.Tests.V012CrashTests.AWarWithEveryV012ThingRunsAndSavesAndLoads` (new, about 8 s): a night war: a Home raises the cap; labourers carry ore to a depot; a band of 33 sent into a CX-12 splits off one squad that boards; Reverse told while they climb in, it backs once they are in; Unload; a crate fetched and set down; lasers fire; Entrench; a Warren cleared; small bugs climb our gun works; a Tunnel bug's pair stands; a Psybug sent; a spotlight shines at night; wire slows a small bug, traps laid; a tank's parts hit; a kill move; the 60-man cap refuses a join; saved, loaded, stepped; the Hive's heart killed ends the war won | pass | yes: unloading switched off gave "the CX-12 never unloaded"; it also found the lost-Reverse bug below |
| `V012CrashTests.EveryMapSizeIsMadeAndTheHiveIsFurtherOnBiggerOnes` (new, 2 s) | pass | |
| `Dirtside.Tests.V012CrashTests.The_menu_has_no_battle_modes` (new): menu pages, and no "New battle", "Play this battle", "Tutorial" or "New war" in the menu code | pass | yes: it named a comment line before comments were skipped |
| SettingsTests, Dirtside.Tests.V011CrashTests | pass | |
| Sim V011CrashTests | pass after fix | its 4,000 iron start made the furnace stop at "Enough iron" (a v0.1.2 rule); the test now raises `works.enough` |
| B3, B4, B5 crash wars | pass after fix | B5: labourers finished the Plough's line first, and tunnels are now dug by a Tunnel bug; expectations brought to v0.1.2 |
| V012ContractsTests | pass after fix | `kills.knock.getUp` had no settings line: added |
| NoStandInPlacesTests | pass after fix | piles had no ruin models; the check had silently stopped looking at wire and trap pieces (lines were skipped first) |
| V011IconTests, V011CardTests, V012DriveTests, V012CrateTests, V012EconomyTests | pass | |

## Fixed in this pass
1. **A transport's order given while its squad still climbed in was lost** (`TruckOrders.cs`): now it waits until all are aboard, then goes (Move and Reverse).
2. **Piles:** a pile blown apart is scattered and leaves no ruin (no ruin models exist for piles; `BattleSim.War.cs`).
3. `Muster` never takes an empty slice (a crash if a squad slot had no room; `BattleSim.Detach.cs`).
4. Settings line for `kills.knock.getUp`; release list; test warnings; the no-stand-in check order.
No View.cs change.

## The owner's notes: done / partly / not done
| Item | State | Note |
|---|---|---|
| Ship exporter only | done | never fills |
| Trucks carry no goods; CX-12 Troop Transport, Unload | done | |
| Labourers move every good, animated | done | |
| Crates fetched by a team, Unload, 10x, switch per kind, only when ordered, from depots | done | |
| "First" removed; "Ammo"/"Ammunition", never "Rounds" | done | contract checks |
| Gun without full crew turns slower | done | every crewed gun |
| Builder bug, original design | done | |
| Tunnel bug: burrows, pair of holes, plough head | done | |
| Hive knows only what it sees; Psybug messengers and orders | done | |
| Colony count + slider; extra colonies on poorer fields | done | |
| Listening Posts 6 km x posts | done | power is gone: each hears round itself, 6 km x posts; "the tutorial says so" is void (no tutorial) |
| Day/night, glowing plants, pale bug glow; sun-moon dial | done | |
| Howitzer tank real model; no placeholders; the 14 stand-ins replaced | done | stand-in checks pass; see "Still owed" for one bible tag |
| News lines and tab removed | done | |
| CV 15 steel | done | |
| Ore Mine on the ore; placing card at the pointer; left-drag aim | done | |
| Keys page clash (must reassign) and commander heading; building keys by position; E entrenches | done | |
| Trenches: one per squad, engineer needed, lone men foxholes; riflemen don't dig drawn lines | done | |
| Kill moves per bug, throws, tears, save window, no swarming, jaws lift from trenches, Tunnel bug charge | done | |
| Small bugs walk over big ones (keep) | done | kept |
| Artillery circle holding every shell; drift with range | done | |
| Main menu: New Game; New battle and Play this battle gone; no tutorial | done | checked |
| Map size scales the Hive distance, colonies, ore | done | |
| Spotlights, tank traps, barbed wire, Biter, every defence breakable, trenches and banks breakable | done | |
| Entrench in formation shape | done | |
| 60-man cap; too-big squad splits on boarding; nearest men when no full squad; queue and climb clips | done | |
| Men stuck in big groups / looping | done | in code; only play shows it |
| Fast time slows only on real sight | done | |
| Mixamo skeleton and every human clip | done | B11 |
| "Stop production" | done | |
| Hover says what a man is doing | done | |
| Shift-queued Engineer orders run first to last | done | |
| Vehicles feel real; reverse; part damage; bench shooters; tow and drag; no tipping; plain ruts | done | fuel put off by the owner |
| Hive-kill cheat text | done | |
| Many squads, one click | done | |
| 3-hour run: phantom bug groups, workers vanishing, crews, mine deadlock, works stop at enough, graphics to Low, choppy fast time, damaged labels, overlaps, "/20k", logs | done | per the economy, app, rtsui, defences and squads reports |
| Population as a cap from homes; labourers | done | home prices are a first guess (q66 was cut off) |
| Lasers by weapon colour; never through each other | done | |
| Warrens, clearing, Clearing squad, breaching, eggs, flag, cutaway, our buildings entered and infested, Hive heart and guards | done | a Warren a new colony grows stands empty until its bugs use it |
| Soldier kit (inventories) | done | weapons can't be picked up |
| The sergeant feel | done | |
| Sounds with a better pipeline | partly | made on `art/v012-sound` (116 takes, a new pipeline); **not merged into v012**: the lead merges it (owner, 22:35: straight in) |
| Belts, power, inserters, splitters; rations, mess hall, starving; ship interior | scrapped by the owner | removed / not built |
| Fuel; AI commander; bugs carrying their dead home; tutorial; save compatibility | put off by the owner | |
| Stringent playtest after the final rebuild | not done here | the lead's step after the merge |

## Still owed (small; not scaled back)
- `docs/design/GAME_BIBLE.md` line 812 still tags "Shells stacked by the gun" as a stand-in (the old pile of shell boxes). Whether those stacks have their own model was not checked here.
- Towing: the vehicle drives past the gun and hooks on rather than backing up to it; the crew run after a fast tow (artillery report, its question 3).

## Docs
`docs/PATCH_NOTES_v0.1.2.md` (two lines added), `docs/V012_TRY.md` (line 16), `docs/PLAN.md` section 1 (final pass line), `docs/design/GAME_BIBLE.md` (Piles row). `docs/CONTROLS.md` 1f checked: nothing changed by this pass.

## Questions for the owner
1. Home prices (q66 was cut off: "they cost like the..."): built as Home 8 iron, Bunkhouse 30 iron + 4 copper, Block 40 iron + 30 steel. Say if different.
2. A pile blown apart is scattered (its goods lost). Or should the goods stay as a smaller pile?
