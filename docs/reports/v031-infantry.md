# v0.3.1 track: infantry (plans 01 and 05)

Branch `track/v031-infantry` from `c13d6a56`. Worktree `E:/Dirtside-data/wt/v031-infantry`. Builds in Release, 0 errors, no new warnings.
No tests written or run, the game not run (the lead's one crash check after the join). Nothing downloaded.

## Plan 01 (smaller squads, trench room, idle cover)
- Squads of 9 (`tactics.json squads.size`), the squad make pop 9 / food 18 (`war.json`), trench places 1.25 m (`weapons.json commands.trenchSpace`). `docs/CONTROLS.md`: 11 -> 9.
- New `War/BattleSim.War.PostGrid.cs`: one grid of every man's post and self-care spot, all squads, made each tick at the start of Queues. Squads laid or settled this tick are read live. Trench places a man takes for himself are claimed by compare-and-swap. Taken, Held, Snap and Best ask it.
- FillTrench: places 0.75 x trenchSpace apart (joints keep both places). Men a full trench can't hold go to our other trench lines and foxholes within 60 m of its end (`overflowReach`), nearest first, then behind it. Never into gas or a landing shell.
- The sergeant settles on the one thread (`SergeantTick`). He snaps trench spots to even places, leaves a man in his trench place, and settles again when bugs are first seen, when men come under fire in poor cover, or when a trench post is filled in or flooded.
- Idle cover is back for the sergeant's squads, inside the area they were sent to, bunkers too (owner's Q2). Engineer teams too (Q5). It never moves squads at a fitting hall, lifting a crate, on an ammo run, looting, on a computer errand, or carrying a man. Bands stay in the head's area. Cover changes trigger a look at most once every `idleWait` seconds. Squads that know nothing else face the nearest known bug building.

## Plan 05 (one base of soldier behaviour)
- New `Battle/BattleSim.FootBase.cs`, the base layer for every man on foot, before his job:
  - Two blast rings from `weapons.json burst`, the same numbers Fight.cs and Rooms.cs now use.
  - Men sidestep on the move, walk along the trench (M-d, M-r) or duck. Under Hold (H) they only duck.
  - Our own fire missions count as dangers (M-l).
  - A pinned man stops work. Men at a job defend themselves.
  - Men go back to work `jobBack` seconds after a danger passes.
- New `War/BattleSim.War.FootCrews.cs`:
  - Gun crews see bugs with the side's eyes. They break and run (`breakAt` 40) to a sound squad or cover, and come back after `quietBack` 20. While calm they pull out their wounded. A tube with no unbroken gunner stops.
  - Labourers drop their load and job and run from seen bugs or danger (`handsFlee`, `handsBack`).
  - Crate teams set their crate down for bugs or a shell, and take it up again when it is quiet.
- The sergeant runs every squad on foot (H5). The commander's squads settle at most 4 m. A hopeless commander squad is sent back through the commander's seat, which keeps it off its lines for `selfCare.rest` (new `AideState.BackUntil`).
- Hopeless counts only seen bugs. Early pull-out (6 to 1, nearest past 30 m, clear way back) happens only when every neighbour within 60 m that sees bugs agrees. They all go together. The gunner and leader cover for 3 s.
- Bounding uses teams by role (`teamA`/`teamB`), and only on a move toward the enemy under fire (decided once per order). Movers rush to cover within `rushMost`. The halted half takes cover within `boundCover`, never standing, and covers the rush. A move away sends everyone at once.
- Squads keep together on a move (`travelGap`). A man who stops to shoot first takes cover. Pinned men crawl to cover (`pinnedCrawl`).
- Fall back by the thinnest of 8 bearings. BackTo avoids gas, shells and ways past seen bugs, and prefers bunkers when Glue bugs are seen (`roofBonus`). Broken men run to a rally point in cover.
- Other items:
  - Engineers get a leader (M-c); leader hand-over is 8 s green to 2 s veteran.
  - Wrecked Sower, howitzer tank and Plough crews fight on foot.
  - Men off a truck take an ordinary hold, spread `postGap`.
  - Base defence sends only the nearest free squads.
  - Rescues drag to cover away from the bugs, with a rifleman covering. They don't repeat a failed try, and stay out of Glue or Flame reach.
  - Fear: big waves drain nerve, mates steady it, and covering fire frees the pinned. A bug's burst shakes men as ours does.
  - Only marksmen pick out Psybugs. Medbug weights `pickChrism` -20 / -250. Bugs at our hulls come first.
  - Fire into smoke at heard bugs. Shelled spots are avoided and open gaps widen to `squads.spacing`.
  - Bug holes: a grenade from the sergeant, and Engineers' charges.
  - Computer wire goes out at 50 m.
  - The Ox never fires among our men and waits up to 15 s for its escort ("Waiting" in the strip). Escorts ring its hull.
  - Builders under fire work slower. Squads crouch when a wave is in range.
  - The machine gun is scored across the front and shifts post after 6 bursts under fire.
  - Remnants of 1-2 join the nearest squad after their own fall back. Cover is scored on every side watched. The halted half keeps out of lanes.
  - Gun pits, the Sower and the howitzer tank hold fire near every man of ours, the wounded too (Q16).
- No flares (owner's Q8).

## Review fixes (after the review of 250a0c82)
- Base defence: a squad already defending stays free while in contact, so it keeps after intruders still inside the base (Defend.cs `FreeToDefend`).
- Gun pits: a broken crewman no longer counts as crew for the player's fire missions either (`Fires.cs` `Crewed`, one line). Fewer than 2 unbroken: the tube waits.
- Broken gun crews: "away" is worked out from the gun and the bugs they see (`ThinnestAway`, shared with `Lives`), not from a flee point crews never get. `BackTo` gains an overload taking a place and a way.
- Rally points are kept while they still hold (out of gas and danger, way clear), so they don't move on ahead of the running men.
- The commander's squads: the covering pair's time starts when the fall back order lands (`GiveAide` -> `CoverOnLanding`), not when it was decided.
- Early pull-out: a neighbour on a move (plain right-click too), forced, told Hold, resting from its last fall back, or with the man you drive, never agrees and is never swept along (`FreeToLeave`).
- Bug-hole grenades: a throw not made is forgotten after `holeEvery` or when its man can't make it, and on a new order.
- Nits: numbers moved to data and settings (`selfCare.shelledNear, duckFor, sidestepMost, armsLength, runnerShoots, crawlSpeed, coverKeep, crawlLook`; `gunCrew.dragBack, rescueCalm`; `squads.fileAt`; `escort.ringShare`). Remnants merge only the owner's squads. An officer who merges keeps his post if the squad has none; the lookout mark is cleared. A new order gets new bound stops. `HumanTarget` now calls `KnownBugWorkNear`.
- Rejected: none.

## Files touched outside my own (minimal hunks, per contract guest rows)
- `Battle/BattleSim.Fight.cs` (melee's), in `Blast`/`BlastBody`:
  - burst numbers from data;
  - the duck shield also applies in a trench (M-d, L3);
  - one condition so a bug's burst costs nerve like ours (M-h step 2, beside the listed hunk).
- `Battle/Rooms.cs`: burst numbers.
- `War/BattleSim.War.Rides.cs`: DownBehind gaps and wreck crews in `Thrown()`.
- `War/BattleSim.War.Build.cs`: the pressed rate in `Building()`.
- `War/BattleSim.War.Armed.cs`, `GunTank.cs`: the friend check counts the wounded (Q16).
- `Battle/BattleSim.Fires.cs` (bugmove's): `Crewed` skips broken men (review fix).
- Data records (`Build5Data.cs` SelfCareData, `V016CrewData.cs`, `BattleData.cs` SquadsData, `V031Data.cs` EscortData): new numbers added at the end, with their lines in `tactics.json`, `war.json` and `settings.json` (infantry's groups only).
- No contract file touched. View.cs, SideView.cs and WarView.cs are untouched; nothing new goes to the picture or the wire.

## For the joiner and lead
- `MergeInto` (remnants, Detach.cs) moves men between squads: it sets `Body.Born` and calls `NoteMoved(oldId, newId)`, so regroup's window re-key covers it.
- New saved arrays are guarded by length checks (`_sgLeadId`, `_sgLeadTeam`, `_sgHoleAt`, `_rescueBan`, `_crateBack`, `AideState.BackUntil`). Everything else new is `[Save.Made]`.
- Patch-note lines:
  - A squad holding fire never leaves early; it hides and waits.
  - Hold (H) still means hold in gas; men only duck.
  - Short guns plus another swap kit no longer fit a squad of 9.
- The crash check should cover plan 01's and plan 05's lists (section 4 of each).

## Needs the owner
Nothing.
