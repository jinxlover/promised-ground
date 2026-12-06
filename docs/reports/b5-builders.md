# b5-builders (wave 2): stretches, builders' reach and one job order, digging in, crews from workers, ground queries

Branch `track/b5-builders`, worktree `E:/Dirtside-data/wt/b5-builders`, cut from `build5` d17f693 (after the wave 1 join).
Items 3, 6, 33, 34 (rules), crews from idle workers (owner answer 3), Engineers mend vehicles, workers clear wrecks.
Plans: V section 6 + check5-V, AE items 3/33/34, Z5-critic C2, C3, C7, EXEC5 builders brief.

## Status
- [x] 1 Stretches (item 6)
- [x] 2 Range and far jobs (items 3, 34)
- [x] 3 One job order (C7): build > mend > repair vehicles > workers' Deconstruct and wrecks
- [x] 4 Dig in on arrival (item 33)
- [x] 5 Crews from idle workers (C2)
- [x] 6 Ground queries IsDug / IsFlooded (C3)
- [x] 7 Checks (each seen failing once), SaveTests

## Done
- **Stretches (item 6), new `War/BattleSim.War.Stretches.cs`.** Every line (trench, bank, pipe, fence) is cut every `builders.lineStep` (10 m); a leftover under `stretchLeast` (6 m) joins the one before; at most 64 (`LineStretches`, shared with the picture). One team a stretch: an Engineer team of any size, a Plough, a gang of `handsPerGang` (4) workers, or a rifle squad round its engineer. A team takes the free stretch nearest it and digs it from its nearer end; when every stretch is taken it helps the one with most left (at most `helpersMost` 2 teams). Men stand `manGap` (2 m) apart, alternating sides at `digSide` (1.6 m), half a gap from each stretch end so neighbouring teams never touch. Work counts where it is done (the man's spot picks the stretch); each stretch grows by its own teams (`Gain` per stretch, so four teams dig about 4x); 2 m pieces go into the ground as each stretch passes them, in any order. `Structure.Dug` gets a bit per finished stretch. Claims are made again each second from who is where, so a team or gang taken away frees its stretch. Readers of "dug from the start" changed: Cover.cs (trench posts, nearest trench, idle cover), the Plough's dig head, where teams gather, where men and workers stand, which way they face.
- **Picture:** `WarBar.cs` draws each finished stretch solid; `FenceDraw.cs` raises a fence post when its stretch is done.
- **Range (items 3, 34), new `War/BattleSim.War.Jobs.cs`.** Each Engineers team has an anchor (`Squad.AnchorX/Z`): where the player last sent it (Move: where it goes; Hold/Stop: where it stands), or the site it was given. On its own it takes jobs only within `builders.reach` (150) of the anchor, belt and inserter ghosts too. Far jobs: placed by the player with no team in hand, the nearest idle team is sent and its anchor moves there; with none idle the outline says "Waiting for Engineers: none in reach" and the first team with nothing in its own reach goes (one team, not all). Assigned: Build or Mend with the team in hand (the hammer, place-rules W3) moves the anchor there; ordering the team into an area makes it build what is near once there. The AI commander's jobs are orders: its teams get them directly, no range (`Structure.Asked` marks the player's own; the commander's orders pass a flag in `Aide.cs GiveAide`).
- **One job order (C7).** Engineers: outlines in reach (put-first, else nearest) > a far outline the player placed > mending in reach > repairing a hurt vehicle in reach (trucks, Sowers, the Ox, Ploughs). A build job in reach pulls a team off a repair. Nobody self-mends. Vehicle repair costs iron like mending (`builders.mend`, `mendIron`). `OrderKind.Repair` handled (Engineers in hand; What = vehicle body Id, or -1 for the hurt one nearest X, Z). Workers: lines given to them in gangs of 4 (8 a line, two stretches), then buildings marked `Doomed` (taken down after `deconstruct.perThing` gang-seconds, `deconstruct.share` back; an unfinished outline all of it), then marked wrecks (cleared after `wrecks.clearSeconds`; `ClearWreck` gives iron back, news "Wreck cleared: n iron back"). `DoomWreck(number)` is there for place-rules W3. Engineers never build or mend what is marked.
- **Dig in on arrival (item 33), `War/BattleSim.War.DigIn.cs`.** A rifle squad (or idle Engineers) that holds where it was sent for `digIn.after` (8 s), not forced, no bugs near, men at their posts, fewer than half in cover, no trench within `selfCare.reach` and no outline to dig within 40 m, lays foxholes: one per two men, 3 m of trench line across its facing, at their posts; the men's posts move into them. They deepen as the men dig (`digIn.deepen` 60 s). After `joinAfter` (180 s) one trench line is laid through them and the squad digs it at the same pace; when it is done the foxholes are dropped (the ground stays dug). Not on flooded or already dug ground, not on an outline already laid there. Hold does not stop it. A squad that leaves drops unfinished foxholes. At most `digIn.most` (300) in the war, said once in the news. Foxholes are trench lines (`Structure.Fox` = whose), so cover, posts and the picture already know them; only their own squad digs them. Squads digging in don't wander off for idle cover.
- **Crews from idle workers (C2), `War/BattleSim.War.Crews.cs`.** `TakeIdleWorkers` takes the crew at payment (rifle squad `squads.size` 11, Engineers 4, Plough 2, Sower 3): they vanish into the ship, no body. `GiveBackWorkers` brings them out beside the ship on cancel. Idle = alive, no works, no line or job, carrying nothing, resting, holding or walking home. Workers who already went home into the ship (Build 4) now wait there and are taken first. The ship's button says "Needs 11 idle workers (6 idle)".
- **Ground queries (C3), Cover.cs.** `IsDug(x, z)`: the ground's dug mark, now laid per piece in any order. `IsFlooded(x, z)`: dug and `Footing.Flooded`. Flooded places are not cover (trench posts skip them, the nearest-trench search skips them, `WhereMen` and the cover score in `Score.cs` don't count them) and nobody digs in there. `CoverNear(x, z, reach, face, out at)` for formSnap and self-care (men W2): the nearest dry dug place or the back of a bank (earth bank or the Plough's spoil bank); ruins and wrecks are never cover.
- **Old bug fixed on the way:** in Build 4's `Teams()` the line that counted teams on a building sat inside a comment, so `builders.teamsMost` never held. It counts now.

## Lines outside my files (one each)
- `War/BattleSim.War.Aide.cs`: `GiveAide` sets `_aideGives` while the commander's war orders are given (its outlines are not the player's own).
- `War/BattleSim.War.Haul.cs`: a worker who walks home calls `WentIntoShip()` (he waits in the ship for a crew).
- `Battle/BattleSim.Score.cs`: the cover score counts a dug place only when it is not flooded.
- `War/BattleSim.War.cs` (stretch arrays): `Structure` gains `Got, Put, Labour, Mach` (float arrays, made when a line is ordered), `FromEnd`, `Asked`, `Fox`, `Undo`; `Wreck` gains `Doomed`, `Work`. All saved.
- `War/Build5Data.cs` + data: one new key, `war.digIn.after` 8 (settings line "Seconds standing before digging in").
- No joint-file changes (View.cs, WarView.cs, Orders.cs, PlayPart.cs untouched; `BuildingNow.Dug` was already passed on by C0).
- Tests: `WarBuildTests.ResearchGoesOn...` and `B3BuildersTests.RallyOnABunker...` start with 24 workers (they make two squads: 22 workers).

## Checks (`tests/Dirtside.Sim.Tests/B5BuildersTests.cs`, each run with `tools/run.py --max 3`)
All five broken at once on purpose, all five failed, restored, all pass; `SaveTests.EverythingIsSavedOrMarked` passes.
- `FourTeamsTakeFourStretchesAndStandApart`: 40 m line, 4 teams: 4 different stretches, every digger >= manGap - 0.2 m from every other. Broken by sending every team to stretch 0: failed ("0, 0, 0, 0").
- `AFarJobIsTakenOnlyWhenAssignedOrPlaced`: a commander-kind outline 250 m off with reach 100 is never taken; Mend with the team in hand takes it and moves the anchor; a far line placed by the player with no team in hand gets the idle team. Broken by removing the reach test: failed.
- `ASquadInTheOpenDigsFoxholesThatJoin`: a squad holding in the open lays foxholes, a joining trench follows after joinAfter, and when it is dug the foxholes are gone. Broken by switching dig-in off: failed ("0 foxholes laid").
- `AMakeNeedsIdleWorkersAndACancelGivesThemBack`: 8 workers: "Needs 11 idle workers (8 idle)" and nothing is paid; 12 workers: paid leaves 1 idle, cancel gives back 12. Broken by taking nobody: failed.
- `DugPiecesInAnyOrderAndTheFloodedQuery`: a 30 m line dug only in its last stretch: dug there, not at the start, mask bit 2 only; IsFlooded false on open ground and in a dry trench. Broken by IsDug always false: failed.
- Whole solution builds; warnings the same 51 as before (none new).
- Seen while confirming the two adjusted tests: `WarBuildTests.ResearchGoesOnWhileSquadsAreMadeAndOpensThings` fails at its line 75 (expects 5 research entries; there are 28 since Build 4's tree). Not from this track; left for gaps/final.

## Could not do / left for others
- **IsFlooded "true by depth"** can't be checked yet: `Footing.Flooded` is liquid-sim W2's stub (false). Mine is a plain "dug and Flooded", so it turns true when theirs does.
- **The hammer cursor and Deconstruct marking** are place-rules W3's: they send `OrderKind.Mend`/`Repair` and set `Structure.Doomed` / call `DoomWreck`. The workers' side is here and works once things are marked. Grid things (belts, inserters) are not Structures: W3 must take those down itself or give them a mark the workers can reach.
- **The Plough's own range (fault f)** is the plough track's (W4); it already holds one stretch as one team here.
- **The Sower's button** (gun works, `Tanks.cs`/`Armed.cs`, sower W3) does not show the worker shortage before it is made; it is refused with the words when made, and its price goes back (C0 did that).
- **Self-care and formSnap using `CoverNear`, wading**: men W2 / liquid W2.

## Please try (the owner)
1. Draw a 40-60 m trench line near three or four Engineer teams: each team takes its own 10 m stretch, the men spread about 2 m apart, and the trench ends up whole.
2. Give a long trench to the workers ("Dug by: workers"): two gangs of four on two stretches.
3. Park Engineers somewhere, then build something far across the map with nothing selected: the nearest idle team walks there. Parked teams never wander off to far jobs by themselves.
4. Select Engineers and use Mend/Build on a far outline: they go. Move a team into an area: once there and idle it builds what is near.
5. Let a truck get hurt near idle Engineers with no building work: they repair it (a little iron).
6. Move a rifle squad to open ground and wait: after a few seconds the men scrape foxholes in pairs; leave them three minutes and a trench joins them.
7. Make a squad at the ship with fewer than 11 idle workers: the button says how many are idle. Cancel a paid squad: the workers walk out again.

## Questions for the owner
1. **Wrecks:** workers clear only wrecks you mark (Deconstruct or the clear cursor), so wrecks stay until you choose. Should idle workers also clear wrecks near the base by themselves? (Built: only marked ones.)
2. **Workers going home:** Build 4 sends idle workers back into the ship. They now wait there and count as idle for new crews. Fine, or should they stop going home now that they are the manpower pool?
3. **Dig in near a laid line:** a rifle squad with an outline to dig within 40 m digs that instead of foxholes. Fine?
4. **Foxhole cap:** the 300 counts foxholes left behind too, so in a long war new squads stop digging in until old ones are joined or lost. Raise it, or count only foxholes someone is in?

## Review (adversarial pass, wave 2)
Read the whole diff against build5 (stretches, reach and job order, vehicle repair, workers' gangs and take-downs, dig in, crews, ground queries, picture). Found and fixed:
1. **A parked team crossed the map for a far job another team had in reach.** `Choose` let any idle team with nothing in its own reach take a far outline the player placed, even when another team (busy, or just sent there) had it in reach and would take it when free. Now the far pick also needs no team in reach (`TeamReaches`), which is what the plan says (items 3, 34: "Parked teams never wander off").
2. **Anchors were updated in the same loop that chooses,** so a team earlier in the list did not yet see where a later team had just been sent. Every anchor is now set first, then teams choose (`Teams()` in Build.cs).
3. **`SendFar` counted a team working a belt or inserter ghost as idle** and could pull it off that work; a ghost job now counts as busy (a vehicle repair still gives way).
4. **Engineers made at the ship were always 4 men** whatever `crews.engineers` said, so changing that number in settings took more (or fewer) workers than men made. The squad made now has as many men as workers were taken (`CrewOf`: `crews.engineers`, `squads.size`).
Check added to `AFarJobIsTakenOnlyWhenAssignedOrPlaced`: a far outline with another team walking to it is not taken by the idle team. Seen failing with the fix taken out, passing with it. B5BuildersTests (5), SaveTests.EverythingIsSavedOrMarked and the two adjusted Build 4 tests run once: all pass except `WarBuildTests.ResearchGoesOn...` line 75 (5 research entries expected, 28 there since Build 4's tree), the same old failure noted above, not from this track. Whole solution builds, 51 warnings as before.
Looked at and left as is: worker codes and building numbers (from 1000) don't collide; foxhole digging pace matches `digIn.deepen` with trench seconds 6; save is by reflection, so the new fields are saved. Still open (not this track's): the Plough's spoil bank isn't a structure yet (plough W4), so `CoverNear` finds earth banks only until it is; `IsFlooded` true waits on liquid-sim's `Footing.Flooded`.
