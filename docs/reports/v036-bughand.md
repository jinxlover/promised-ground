# v0.3.6 track: bughand (D23, D24; fixes only)

The bug player's existing idle button, idle keys and Records button now work for the bugs. Nothing new beyond that.

## State
Done 11 Dec 2026. Merged `main-dirtside` (the strip, 8778cc36) first. Release build: 0 errors, 22 warnings (the old ones). No tests run, the game not run (the rule).

| Item | State |
|---|---|
| D23 the idle button counts households; Comma and Ctrl+Comma take them | done |
| D23 the idle building key (Apostrophe) for the bug player: a place raising nothing | done |
| D24 Records opens for the bug player with the Hive's own numbers | done |
| D25 raise repeats (it was in abf91763) | taken out: `BugRepeat`, `HivePlace.Repeats`, `MakeWhy`, `RepeatTopUp`, `QueueNow.Shell` all gone; BugHand.cs, BugView.cs and WarView.cs are main-dirtside's again |
| D26-D28, the end panel's second column | not built (cut) |

## What changed
- `War/BattleSim.War.BugHand036.cs`: `HouseIdle` (the contract hook): a held, able household with nothing left to do (resting, or standing within `tactics.json` bugs.idleNear, 30 m, of its point), not under ground, summoned, regrouping, founding, patrolling, answering, scouting, watching or looking. Swarm households never. `HouseRaisedCount` and `BugsRaised` count households raised and bugs grown (not the landing's at tick 0).
- Counters, one line each: `RaiseHouse` (War.cs), `GrowOne` (BugHand.cs), `StripDelivered` (Strip.cs), crater filled (Heal.cs), place founded and lost (HiveGrow.cs), bugs lost copied from the tally (Records.cs).
- `RecordNow`: the goods lines record the side played here (a war played as the bugs: the Hive's); the Bugs line's B is now bugs grown (the humans' panel never shows B and no longer scales its graph by it).
- `Play/Records.cs`: no longer closed for the bug player. Shows the Hive's goods (gathered, used), Bugs (lost, grown), Men (killed), Buildings (wrecked), no Shells, then the whole war's households raised, loads taken home, places grown and lost, craters healed. Words in `data/bug_names.json` (`records.*`).
- `Play/CommandsRts.cs`, `CommandsOrders.cs`: the idle test reads `GroupInfo.Idle` (squads, vehicles, Engineers: the same test as before, now made by the rules). The bug player sees one button, Idle households (icon `idle.households`, words `idle.households`, `idle.none`); its Engineers button, always 0, is gone.
- `Play/WarPanels.cs`: the idle building key calls `NextIdlePlace` for the bug player: the next standing Great Comb or Burrow with nothing queued.
- `tools/icons/v012/v036bughand.py`: icon `idle.households` (three resting bugs and the clock). Drawn once into scratch to check; the sheet in `assets/ui/icons` was NOT regenerated (to keep tracks from clashing). Until it is, the button shows the letter H.
- `docs/CONTROLS.md` 1l.5.
- No View.cs, WarView.cs or SideView.cs changes (WarView.cs is back to main-dirtside's). One data number: `idleNear` 30 in `data/battle/tactics.json` bugs (read as `BugTactics.IdleNear`), with its line in `data/battle/settings.json` (Bugs: attack). No wire change.

## Choices made (nobody asks the owner)
- No new Records series: changing `WarRecords.Series` changes saved array sizes, and an old save could then load arrays too small and crash. The goods lines follow the side played instead; the Hive's other counts are whole-war lines.
- The Engineers idle button is hidden for the bug player: it could only ever read 0 (a fix, not a feature).
- Records in an online game: WarRecords is not sent (ONLINE.md 14). An online bug guest's Records stays closed, as before; the human guest's opens empty, as before.
- A minute's step in the Records never counts below 0 (`Minuted`): totals only grow, so a drop can only be an old save from before the goods followed the side played. Old bug-war saves then draw no line out of its box.

## Review fixes (11 Dec)
- Nit 1 (game number in code): `IdleNear` moved to data, as above. The household step's own 30 m "ready" ring (BattleSim.Houses.cs) is left as it was, not this track's.
- Nit 2 (online bug guest saw an empty Records): kept closed for the bug guest.
- Nit 3 (old bug-war saves drew negative steps): steps clamped at 0.
- Not changed: the bug player's Period key saying "No idle Engineers" was like that before the track.

## For the joiner and the lead
- Run `python tools/icons/make_icons.py` once after the join so `idle.households` is on the sheet.
- The crash check should touch: a war played as the bugs, the idle households button (click, Ctrl+click), Comma and Ctrl+Comma, Apostrophe, Records opened (all three tabs) and closed; and a war played as the humans with Records and the idle buttons, to see nothing broke there.
- Ideas for the owner (not built): the Records graphs for households raised and places; the bug Records for an online guest.
