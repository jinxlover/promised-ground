# v0.3.5 track: shipai (the ship's computer player)

Items: C01 stone (quarry), C02 counts what its own outlines are owed, C03 walls round its base, C04 gun towers at its wall's ends.
Plan: `E:/Dirtside-data/v035-prep/plan-v035-shipai.md`. Contract: `E:/Dirtside-data/v035-prep/contract.md`. Branch `track/v035-shipai` from 9b10f077.

## Status
Done. Release build: 0 errors, 22 warnings (all old, none in these files). No tests written or run, the game not run (the owner's rule).

## Done
- **C01 stone.** `HumanDepotToward` returns true/false and steps back toward the ship (`humanAi.depotBack` 10 m, `depotTries` 4) when a depot won't fit;
  a failed depot no longer ends the mine look, the next ore is tried; one war-log line "The ship's computer: no room for a supply depot toward the stone" (once per field, for each good). A field only
  just inside the edge where its mine fits nowhere counts as far (a depot toward it). `humanAi.mines`: Iron, Stone, Coal, Copper.
- **C02 what it owes.** `HumanAfford` = store less the price of every waiting outline of ours (`PriceOf`, as PayWaiting) and every building order still waiting
  in its seat; counted once a thought into a fixed array, kept current by `HumanDecide` (a replaced order is taken off). Every pay test of the computer uses it:
  HumanPlan (homes, works, depots, mines, guns, HumanPlace, HumanPlaceOut), Walls (wall, gate, towers), HumanStores (all five), HumanSky (both), Muster (plated bunker).
- **C03 walls.** One bearing (`HumanWallDir`: known bug building or orbit guess, never a passing bug), kept in `HumanMindState.WallYaw` from the first wall.
  Walls go round the ring from it, middle first then each side, a wall's width round with a tenth of a wall between (v0.3.4's 2.2-halves spacing). A spot whose
  cribs would fall under a building of ours (finished or rising) is passed over. The computer's wall has the ship inside (`WallPlaced`; a person's wall unchanged).
  `HumanRoom` keeps its other buildings off its own wall lines. Every wall line counts (plated too; plating outlines don't, via `IsWallLine`).
- **C04 gun towers.** Once a wall is half laid, a gun tower (any onWall 1 kind in its defences list) goes on a free end (keys 10961, 10962), snapped by CanGate.
  `HumanDefences` skips it while such an end exists; with no wall or no free end, as before.
- Docs: CONTROLS 1k.1; the humanAi `_` note in war.json.

## Review fixes (all three findings confirmed and fixed)
- **1. Seat orders and the wall clearance.** `WallLineCrowded` (Walls.cs) now also reads building orders still waiting in the seat (no box yet, so their whole round
  reach), and `HumanRoom` (HumanPlan.cs) keeps buildings off wall lines still waiting in the seat (plating, Force, skipped). A spotlight and a wall decided close
  together now see each other.
- **2. Price of a plating order in the seat.** `OrderPrice` prices a Force order on a wall as the plated line less the wall under it (`PlatingOver`, same sum as
  siege's `PlatePrice`), not the whole plated line. Joiner: nothing to change; it can call `PlatePrice` instead if wanted, the numbers are the same.
- **3. Depot log line.** Spaced per good (a small array), so two failing ores no longer write every thought; the words start "The ship's computer:" (as HumanMind's
  war.json warning does) so they aren't read as the Hive's.
- Build after the fixes: 0 errors, 22 old warnings.

## Choices (nobody asked the owner)
- The second wall goes round the ring (a bearing step) instead of v0.3.4's straight sideways shift of 110 m: "round its base" (the brief), and a shifted wall at the
  same distance falls outside influence and slides inward into the base. Same spacing number, no new number.
- Seat orders are counted by `HumanAfford` (critic 1). Plating orders (siege, Force on a wall) are priced as the plated line less the wall under them (review 2).
- Muster.cs (no v0.3.5 owner): one word in `HumanGarrison`'s pay test (CanPay to HumanAfford), so "every pay test" holds. BattleSim.War.HumanMind.cs: one call in `HumanDecide`.

## For the joiner and the crash check
- View.cs / WarView.cs / SideView.cs: not touched. No wire change. No icons or models (nothing new to build or hold).
- Crash check should run a bug war (computer ship) at 4x for 10 minutes, then save, load, draw; and with siege joined, a plated wall in its list.

## Parked
- The AI commander's L0/L1 through the base and its side tie-break (`Commander.cs:194-208`, `Commander.Base.cs:77`): AI-commander work is parked (owner).
