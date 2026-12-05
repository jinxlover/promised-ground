# LOOP: the joined base (loop/base)

**State: joined and running.** The four foundations are one: a war on a generated planet of 32 km begins from the menu, runs, is saved and loaded with the same number, and can be seen from a soldier out to the whole planet. Supply, building, the Hive as an enemy and officers are still the stand-ins of `loop-base.md`. Plan: `../LOOP.md`. Where parts meet: `../CONTRACTS.md`. Every wish and its state: `../DEMO_TABLE.md`.

**Try it:** menu, *New war*, *Begin*. `Dirtside --play --war`. Without a window: `Dirtside.Tool planet --fight --also | --march --where | --hour | --hash`, `Dirtside.Tool save --bench --fights --half 16000 --apart 18000 --squads 0 --bugs 5000`. The hidden check: `tools/planet.smoke.txt`.

## What I changed while joining
- **Long ways use the planet's own overview:** no way crosses a river but at a ford. Deep water is shut close by too, a goal in a river's square goes to the right bank, and whoever is pushed into the edge finds out again (827 bugs stuck on one march, then 51).
- **One way of saving, not two.** What squads see is kept apart from the ground's pages (`Footing._seen`), ways are `SlowPage`s, SCALE's own `WriteFar` and `ReadFar` are gone.
- **What our side knows belongs to the rules** (`BattleSim.War.Sight.cs`): land seen, nests as last seen, buildings found. Saved with the war. **Bugs and their buildings are drawn only where somebody of ours watches;** F12 has *Show all of the planet*. Distances on F1, *What we see*.
- **128 squads** instead of 64, so a fight of 600 leaves 70 squads for everywhere else.
- **One place for labels** (`Labels.cs`): none overlap, also with everything on F12 ticked, 50 squads and 10,000 bugs. F12 opens quiet.
- A war begins with only the ship; the small base is a tick box. The Hive's link is 2 km. VIEW's planet of fake camps is deleted.
- Contracts for the next tracks: see `CONTRACTS.md`.

## Measured (i5-10600K, 4 threads, other programs running; budget 50 ms a tick)
| | |
|---|---|
| 9,950 bugs and 594 soldiers, two more fights of 1,000 ten km away, 5,000 asleep, 300 s | **4.4 to 4.6 ms** on average, 99 in 100 under 11, worst 307 in the cold first tick of the first run, 57 to 60 in the next two. Quickest of three for each tick: 4.0, 5.6, worst 37 |
| Memory | 258 MB kept, 300 to 550 in all |
| Same number on 1, 4 and 10 threads after 150 s of that | 92C6FFC2975F6C93 |
| Saving in the middle of it | stands still 8 to 13 ms, written in 0.6 s beside the game, 20 MB, loaded in 0.8 s, same war 400 ticks later |
| Window, whole planet in view (153 people) | card 5.5 ms, worst 1% of frames 17 ms; zooming out 18 ms, worst 1% 62 |
| An hour of a quiet war, 5,000 asleep | 29 s: 126 times as fast, 0.40 ms a tick, nothing allocated, 202 MB in all |
| 18 km by truck 33 min, quiet time 41 to 75 times as fast | on planets 7 and 3; nests need 90 to 120 min and more |
- The first tick after cheats put 10,000 bodies down is dear because their ground is made at once. A war that begins or is loaded makes it before.
- The old battle is the same: 152ACD31E475A493 (country), checked after every join.
- Tests: 44 of the rules (all but Factory), 148 of the window's touched parts. Broken on purpose: what squads see not saved, and the save test failed.

## Known and open
- Nests that march two hours arrive strung out and one or two bugs may be left at a ford.
- The first wall of an attack by foot over 16 km is an encounter at the ford: both sides take the same one.
- Earth heaped at burrows is seen where nobody has been.
- Ore has other colours on the war's map than on the preview.
- The strip of squads is unreadable at 50. `PlayApp` doesn't use `Run` yet: 4x is the fastest.
- Never run with the Vulkan checks on, which aren't installed here. A great fight was not measured in the window on the planet.

## Repaired after the review (loop/base, second run)
- **Building places are given back.** When the 1,200 places are full, the oldest outline given up, then the oldest ruin, gives its place; numbers are never used twice. `CanBuild` says "No more buildings fit" and nothing is paid before `Place` can work. Test `BuildingPlacesAreGivenBack` (broken on purpose: it failed at round 1,176).
- **Marks fade in a long war.** Roads that trucks wear and the yards of buildings are like footprints now (`Earth.Wear(..., fades: true)`), and a page of footprints is grass again only when nobody has walked there for 5 minutes (it used to be forgotten while still walked on, over and over: 6 pages a tick in hour 2). Craters, banks and trenches still stay for ever. New: `Dirtside.Tool planet --age`.
- **The Hive's new places have their own burrows:** `DigBurrow` and `RaiseHouse(..., burrow)` in the joint. Test `ANewPlaceHasItsOwnBurrow`.
- **A map of the way that was given to another goal is refused** to whoever still holds its old number (the number carries the map's birth). Test `AWayGivenAwayIsRefused` (broken on purpose: it failed).
- `RaiseInto` (new men into a thin squad), `RearOf` and `Lives` (hooks for hands, already wired into Men.cs and Squads.cs). 48 howitzers and 48 mortars instead of 12 each. Joint edits: `BattleSim.War.cs` (Place, Room, OldestRuin, DigBurrow, RaiseInto, RaiseHouse), `Build.cs` (two lines), `Rides.cs` (one), `Muster.cs` (HeapBurrow split out), `Men.cs` (two), `Squads.cs` (one). View.cs untouched. Old saves of a war no longer open (more places for guns); nobody has one yet.
- Plan, `LOOP.md`, `CONTRACTS.md`, `DEMO_TABLE.md`: defences, two lines at the ship, research that opens things, ore the short way and shells first, a calm start, the smallest arms race, limits shown, the whole war played once before handover, an owner for every shared function.
- **Measured after the repair** (4 threads, a game running on the PC): `planet --age` cut off at hour 5 of 10 (18 min). Changed ground stays at 5,000 to 5,075 pages from hour 1 on (it was 9,442 at hour 14 and rising); memory 447 then 541 MB kept; save 14.8, 27, 37, then 12 and 11 MB; a save stands still 11 to 15 ms from hour 3 (151 ms in hour 1, cold). **Still open:** a tick grows from 1.1 to 4.8 ms by hour 5 as more squads walk the planet at once (fast time 44 to 10 times); the cause isn't proven yet. Three fights 120 s: 5.3 ms a tick, worst 84 (first tick). Same war on 1, 4 and 10 threads: 145BF373B593E9AD. Old battle 152ACD31E475A493. 38 rule tests pass (War, Save, Planet, Far, Battle, Order).

## Join of the armed-vehicle run (in progress)
The user's words for this run: *"Add one armed vehicle"*. Joining pace, works, build, hive (no code: it waited for the owner), hands, panels, in that order. Progress is written here as each merge lands.
