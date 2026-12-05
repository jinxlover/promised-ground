# Build 3: hive-fair (item 4, the Hive plays fair)

Branch `track/b3-hive-fair`, worktree `E:/Dirtside-data/wt/b3-hive-fair`, cut from `build3` (d6a3ac8).

## Done
- **The seat** (new `War/Seat.cs`): a gate any computer player can reuse. It holds the delay, the hand limit, a fixed ring of 1024 waiting orders and 256 "since" clocks. There is one waiting order per group; a newer order for the same group replaces the older one and keeps its place in the line. It uses fixed arrays only and is saved with its owner. The AI commander (wave 3) can sit in its own `Seat` at the Hive's chosen delay.
- **The Hive's orders go through it** (new `War/BattleSim.War.HiveHand.cs`, `Decide` and `FlushHand`). These orders wait `hive.delay` (default 2.5 s, Normal) and pass the hand limit (22 orders in any 5 s, at every level): `Send`, `GoHome`, attack musters, call-backs, scouts, founding parties, a cut-off nest's walk back, and the answer to a sting. Each order is checked again when it lands: the nest is alive, still the Hive's, and not wild. F12 "command the bugs" clears them all. Wild nests (nobody commands them) never wait.
- **Decisions without an order** wait the same delay through the clocks: raising a nest at a place, mending a place, and digging a new place's burrow.
- **The eight cheats:**
  - C1: `Patch.FoundBugs` (saved). The Hive knows the start fields nearer to it, plus any field its nests come within `planet.fields.finds` of. `ChooseField` skips the rest. When it is short of an ore, every other scouting party looks in a new direction.
  - C2: after the calm, "near our buildings" means near the ones it knows of (`NearKnown`). The 60-minute calm still reads true positions, because the calm is a rule.
  - C3: a shooter is found only within `hive.hear`. From further away it gets a mark `hear` metres along the way the shot came.
  - C4: wild nests look `hive.eyes` (350 m) far, not 600.
  - C5: the 256 m squares are only the first filter. What it sees must be within `hive.eyes` of a nest's spread.
  - C7: new burrows start at built 0 and rise over their 60 s. A new place raises nests only once its burrow stands.
  - C8: it looks every second (`think` 1). It plans a new attack at most every 2 s, and only when it has seen something new, or every 10 s anyway.
  - C9: the hand limit.
- **Kept, as the owner said:** the Hive's starting stock (head start), bug buildings growing without builders, half the dead paying back, and the 60-minute calm.
- **New War page:** a "Hive's quickness (the difficulty)" row: Recruit 10, Easy 5, Normal 2.5, Hard 0.7, Expert 0 s, with a line saying what it means. It sets `hive.hive.delay` only if the player picks a level, so a value set in F1 is not overwritten. The "Hive's stock" slider now says it is a scenario setting, and its tip says it is not the difficulty.
- **Checks:** 4 new ones in `B3HiveFairTests.cs`:
  - delay 0 lands at once, and 2.5 s lands at +50 ticks;
  - never more than 22 orders in 5 s;
  - an unfound rich field is never chosen;
  - a new burrow starts at 0 and stands after a minute.

  All four were broken on purpose at once and seen failing, then put back. WarHiveTests, SaveTests, B3HiveFairTests and WarTests' burrow check: 17 of 17 pass. The whole solution builds with no new warnings.

## Not done
- No timing check of the game with the Hive thinking every second (only the owner can run the game).
- The existing WarHiveTests needed no longer waits: none of them waits for a new place's burrow.

## Joint additions
- None. `WarTests.cs` (not mine) calls `DigBurrow` by name, so the version that also returns the building is named `DigDen`.

## Doc lines
- `docs/design/DESIGN.md:795`, replace the "Fair:" line with: **Fair** *(the owner, item 4)*: it knows only what its own side has seen, pays the same prices and waits the same times. Difficulty is only how long it takes to decide each order: Recruit 10 s, Easy 5, Normal 2.5 (default), Hard 0.7, Expert 0. At every level it may give at most 22 orders in 5 seconds. The Hive keeps its head start in stock (the bugs were here first); that is a scenario setting, not difficulty.
- `docs/TACTICS.md` section 1, add: - **Fair (Build 3):** both computer players use the same gate: they see only what their side has seen, pay what we pay, and wait their delay before every order (at most 22 orders in 5 s). Reflexes (firing back, a bug striking what is beside it) never wait.

## Owner's play list
- Start two short wars on the same planet, one at Expert and one at Recruit (New War page, "Hive's quickness"). Wake the Hive with one shot. Does its answer come at once on Expert, and about 10 s late on Recruit?
- Watch whether it ever goes for a mine or a field it couldn't have seen.
- Shell a nest with a howitzer from far away. The bugs should head the way the shells came from, not straight to the gun.
- At a new Hive place, the burrow should rise over a minute before nests come out of it.
- Its head start is kept: it still lands with its stock.
- Tell me if the game slows down now that the Hive looks every second.

## Questions for the owner
- Its eyes: I let every nest of the Hive see, asleep or awake, just as all our soldiers see. The plan said "awake nests". Should sleeping nests be blind?
- A place whose burrow is destroyed raises no more nests until the place is lost. Is that right, or should it dig a new burrow?

## Review
- Read the whole diff against the owner's item 4 and the plans. The seat, the delay, the hand limit, eyes, found fields, burrows from 0, the quickness row and its F1 lines are all there; numbers are in `data/battle/hive.json` with settings lines; new state is saved or marked; no per-tick allocation.
- **Fixed:** `Seat.Forget` was never called. An order decided for a nest that died could land on a new nest raised into the same slot within the delay (up to 10 s on Recruit). `GrowHive` now forgets the slot's waiting order when it raises a nest there.
- Checked and fine: the "since" clocks cannot collide (places are capped at 60, clocks start at 0, 64, 128); the four checks can fail (each asserts both ways or an exact tick).
- Left as designed: a newer order for the same nest keeps the older one's place in the line, so it may land a little sooner than its own delay.
- Built the tests and the game; B3HiveFairTests 4 of 4 pass.
