# loop/build: the gun truck (one armed vehicle)

**Scope of this run.** The user's request for this run was *"Add one armed vehicle"*. So this run built only item 10 of the build brief: the gun truck. Items 1 to 9 (Engineers who build, defences, two lines at the ship, research, gun pits that give their gun back, buildings hurt by what hits them, water and the mine gap) were **not started**. They wait for a run that asks for them.

**State: done for the gun truck.** Rules, data, F1 and tests. Nothing in the window yet: that is PANELS' part (below).

## What it is
A truck with a machine gun and three crew (sergeant, gunner, loader). It is made at the gun works, which needs artillery research. It is a plain stand-in: the ordinary truck body with three people riding on it. The gunner turns his own gun and fires by the soldiers' rules: hold fire, opening range, green or veteran. The truck goes where its squad is told: move, attack, hold or fall back. It is as fast as a truck and faster on roads. On an attack it stops while the gunner has something to shoot at, then drives on. When the gunner runs low and a store with rounds is within 250 m, it takes one crate every 10 s.
- When the truck is destroyed, its crew is thrown off and hurt, and fights on foot as a small squad. When the whole crew is gone, it becomes an ordinary truck again.
- Limits: at most `war.armed.most` (16) at once. Each one also uses one of the 128 squads and one of the 80 trucks. When a limit is reached, the gun works waits and says why, with the count: "Most gun trucks: 16 of 16", "No more squads fit into this war" or "Most trucks: 80 of 80". If something else uses up the room while one is being made, its price is given back.
- F1, *War, Gun trucks*: most at once, crew, health (2,400; an ordinary truck has 900), seconds between crates. Price and time are under *Prices* (30 iron, 6 copper, 60 s). First numbers only.

## Files
- New: `src/Dirtside.Sim/War/BattleSim.War.Armed.cs`, `tests/Dirtside.Sim.Tests/WarArmedTests.cs`.
- Small edits, one line each unless said: `State.cs` (`Trade.Armed` added at the end) · `Rides.cs` (`Ride.Armed`, `Ride.CrateAt`; `StepRides` hands an armed ride to `Armed`) · `Men.cs` (a riding gunner of a gun truck mans his gun) · `Supply.cs` (the works raises a vehicle instead of goods, waits when it doesn't fit, and a gun truck is never an idle truck: three lines) · `BattleSim.Orders.cs` (`GroupKind.Vehicle`, what it is doing) · `WarData.cs`, `BattleData.cs` (`ArmedData`, `RecipeData.Raises`) · `war.json`, `settings.json`.
- Contracts: `Orders.cs` grew `GroupKind.Vehicle` at the end. The joint `BattleSim.War.cs`, `View.cs` and `WarView.cs` are untouched. `CONTRACTS.md` has one new line, and the `DEMO_TABLE.md` row is updated.

## Proved (each through `tools/run.py`)
- `WarArmedTests`, on 1 and on 4 threads with the same number. The gun works makes one and all three get on. It says "Most gun trucks: 1 of 1". The gunner, run dry, gets a crate from the ship. Told to move 220 m, it arrives with nobody left behind. It is saved halfway there, loads as the same war and stays the same for 200 ticks after. Told to attack the Hive, it brings down 5 bugs with its gun, with no squads or mortars in the war. 18 to 22 s.
- **Broken on purpose:** with the gunner not firing, the test failed with "0 bugs with 0 rounds". An earlier version also passed when broken, because mortars were doing the killing; the test was tightened. With a line missing on F1, `EveryNumberIsDescribed…` failed.
- War, Save (`EverythingIsSavedOrMarked` included), Order and Battle tests: 26 of 26 passed. Change tests 3 of 3. Settings tests 2 of 2. The whole solution builds.
- Old battle (`battle --hash --country`, default seconds): 7AF4A401445AFBE1 on 1, 3 and 10 threads, the same before and after this work (checked on d1f91c3). That command does not give the 152ACD31E475A493 in the brief, so that number must come from other settings.
- Not run: `planet --age`. Its check is for buildings going up over 10 hours, and those (items 1 to 9) weren't built here.

## For the other tracks
- **PANELS:** the "Gun truck" recipe is on the gun works' recipe list (`Makes` = none). The strip and labels can use `GroupKind.Vehicle`: today `WarMarks` shows it as a squad and Ctrl+A doesn't pick it. The tutorial may mention it in one line.
- **WORKS:** trucks you give work must have `Rides[t].Armed == false`. Its crate comes straight from the store; you may give it a runner instead (`Armed` in Armed.cs).
- **HANDS:** move, attack, hold, fall back, hold fire and the rules for opening fire already work through the squad. Formations and posts mean nothing to it.
- **Fill a squad:** skip `Trade.Armed`, or put the men within 15 m of the truck and they get on.

## Open
- It looks like a supply truck with three people on its bed. Only the label can tell them apart until PANELS makes one.
- The gunner's eye and shots start 1 m above the ground, as if he were standing on the ground, not up on the truck.
