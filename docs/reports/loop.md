# LOOP: the joined base (loop/base)

**State: joined and running; build, hive and hands joined on 5 December (last section).** The four foundations are one: a war on a generated planet of 32 km begins from the menu, runs, is saved and loaded with the same number, and can be seen from a soldier out to the whole planet. Supply, building, the Hive as an enemy and officers are still the stand-ins of `loop-base.md`. Plan: `../LOOP.md`. Where parts meet: `../CONTRACTS.md`. Every wish and its state: `../DEMO_TABLE.md`.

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

## Join of the armed-vehicle run (4 December 2026)
The user's words for this run: *"Add one armed vehicle"*. **Joined:** pace, works, build, hands, panels, in that order, each merge built and checked. **Not joined: hive.** It built nothing and waits for the owner's answer (see below).

**The armed vehicle is in: the gun truck.** Made at the gun works (artillery must be researched first) from 30 iron and 6 copper in 60 s, brought to the works by trucks. A truck with a machine gun and a crew of three. It takes every squad order, its gunner fires by the soldiers' rules (green fire early, veterans and officers wait), and when it runs low it drives to a store within 250 m and takes a crate. Destroyed: the crew fights on foot. Most 16 (F1). It is a plain stand-in: a supply truck with three people riding on it.

### What I changed while joining
- **works + build:** the gun works pays for a gun truck from its own store (works' rule) and gives the price back there when none fits. A gun truck is never handed hauling jobs. Instead of taking a crate from 250 m away, it now drives to the store and takes it there, as works' `Rearms` hook meant. Its test gives the works workers and time, since ore and workers now really have to arrive.
- **works + panels:** with real supply, the ammunition works carried away the ship's iron and the tutorial's depot couldn't be paid for (31 of 65 checks failed). **New number `supply.shipKeeps` = 100** (F1, "The ship keeps for building"): works get only what the ship has above that.
- **build + hands:** an officer is refused before he is paid for when every squad has one. A comment in `WhyNot` had swallowed the check "No more squads fit into this war"; it works again.
- **build + panels:** the gun truck is on the gun works' recipe list and the build bar's Make row, Ctrl+A takes it, its label says "Gun truck N" with green/seasoned/veterans, and the war's map gives it its own sign (GT).
- `planet --age` keeps pace's `--keep`/`--from` and works' `--depots`.
- View.cs, WarView.cs and Orders.cs: nothing changed at the join.

### Measured
- **Old battle:** `battle --hash --country` gives **7AF4A401445AFBE1** on 1, 3 and 10 threads after every merge, the same as the base before the join. I could not find the settings that gave 152ACD31E475A493 (tried 30, 60, 120 s, seed 4, gathered); the tracks couldn't either. It is compared like for like.
- **Tests after each merge:** pace (Planet, Save), works (Supply, Save), build (Armed, Supply, Save, Order, every number described), hands (Hands, War, Save, Armed): all passed. `EverythingIsSavedOrMarked` passed after every merge. The gun truck test was broken on purpose (no crate handed out): it failed.
- **Tutorial walked again with the real rules,** hidden and silent: all 25 steps to the end (87 s of war), every panel button, fast time stopping at a fight, a New war setting through a save. Then a gun truck in the window: its recipe chosen in the gun works' panel, made, chosen by a click, sent 45 m by a right click (it drove 39 m and stopped 6 m from the spot). **52 checks, 0 wrong.** Pictures: `E:/Dirtside-data/out/loop-join`.
- **Three fights at once** on the standard planet (594 soldiers and 9,950 bugs, plus two of 1,000), 120 s: **4.1 ms a tick** on average, 99 in 100 under 11.4, worst 131 (the first tick). 211 MB kept.

### Waiting for the owner
- **Hive, hands and build each asked the same question:** should this run build only the armed vehicle, or also go on with the whole `LOOP.md` plan? I joined only what was built for the armed vehicle. Not built: the Hive's growth, link, war and arms race (hive); the queue, stop, face, posts, ghosts, formations and key layouts of `CONTROLS.md` (hands); Engineers who build by hand, trench lines and bunkers, research list of five, two lines at the ship, gun pits that give their gun back, water and the mine gap (build).

### Still missing for this demo (honest list)
- The Hive grows nothing, its link does nothing, it doesn't go wild when its headquarters falls, and it makes no war of its own beyond the stand-in (all hive).
- Classic orders beyond move/attack/hold/fall back/hold fire; ghosts and formations (hands).
- Engineers build only by outlines that rise by themselves; no defences beyond earth banks; research has one entry (build).
- Bugs carrying their dead home and living from them (hive).
- The gun truck looks like a supply truck with people on it; its gunner sees from 1 m up, as if on the ground. Its ordinary truck mark also shows on the far map beside its own.
- Labels with 10,000 bugs and 50 squads were not checked again after the panels joined.
- The whole war played once by orders, the breaking test and the new player's check: not started (they come last).
- **planet --age (5 hours asked, 4 threads):** hour 1: 473 MB kept, ground 5,000 pages, save 16 MB (stands still 143 ms), **0.87 ms a tick, 58 times as fast**, 4,634 bytes a tick. Stopped by me after hour 1 when this run had to end; hours 2 to 5 were not measured.
- **Not run at the join:** the whole test suite at once (each merge ran its tracks' tests), the window's own test project, the labels check with 10,000 bugs and 50 squads.

## Join of build, hive and hands (5 December 2026)
**Joined in this order:** loop/build (5e298b1), loop/hive (c6e587f), loop/hands (430afb9). None was skipped. After each: the solution built, the track's tests passed, the old battle stayed **7AF4A401445AFBE1** (`battle --hash --country`, 1, 3 and 10 threads), `EverythingIsSavedOrMarked` passed.

### What I changed while joining
- **war.json:** build's trench line, bunker and listening post kept beside the Hive's psy tower, whose reach is now 500 m (hive, as LOOP.md says).
- **Orders.cs (rules):** build's rule (Engineers given an order are the player's) kept in front of hands' `GiveHands`.
- **Fall back** (hands' `BackTo`) also goes to build's trench lines (they stand in them) and bunkers. Build's `Rear` is gone; nothing called it.
- **Fire at buildings** (build) now lifts with hold fire while an attack order lasts, like hands' rule for bugs.
- **Hands' ghost and face tests** turn off the squad's engineer: 12 s after a squad stands, build's engineer walks 5 m ahead to heap banks, which moved him off his ghost. In the game that still happens (see below).
- **Window:** the order and formation buttons move clear of the F12 panel (they were written under it). Tutorial: two sentences say what Engineers do now (nothing rises without them; idle ones mend). Hidden-window scripts: `tools/labels.smoke.txt` and three new words (`f12`, `labels`, `bugs`). The tutorial script checked hold fire one step too late; it checks before the step that lets go now.
- Already wired by the tracks and checked: the Hive answers damage to its buildings by rifles (reads `HurtAt`), carriers take dead soldiers so "Fill a squad" can come sooner, deeper mines leave the Hive's digs alone, the New war page sets how fast the Hive changes.

### Measured
- **Every test once:** rules 75 of 75 (2 min 17 s), window 462 of 462 (24 s).
- **Tutorial walked again, hidden, with the real rules:** all 25 steps to the goal (Engineers really built the mine and works; squads really held fire until the step that lets go), every panel button, the gun truck made and sent, fast time stopped by a fight, a New war setting through a save: **56 checks, 0 wrong.** Keys in both layouts (`hands.smoke.txt`): 81, 0 wrong. The generic walk: 168, 0 wrong, a recording replayed exactly. Pictures: `E:/Dirtside-data/out/loop-join3`.
- **Labels in a crowd:** 50 squads, 10,000 bugs, every F12 ground box ticked, all selected: at 300 m, 700 m (45 shown of 72 asked), 2.5 km (18 of 96) and the whole planet: **0 overlapping.** Broken on purpose (boxes made wider): it failed.
- **Three fights at once** on the standard planet (687 soldiers, 16,870 bugs in all), 120 s: **4.09 ms a tick**, 99 in 100 under 11.6, worst 138 (the first tick); 212 MB kept; 24 KB allocated a tick; 3,105 stuck-bug events.
- **planet --age, 6 game hours in 11.1 minutes** (seed 7, 4 threads): 0.85, 1.33, 1.46, 1.71, 1.81, 2.02 ms a tick (59, 38, 34, 29, 28, 25 times as fast). The Hive woke in hour 2 and **the war was not lost in 6 hours** (before the hive joined it was lost at 3:20). Memory 466 to 628 MB kept, level from hour 2 within 40 MB; changed ground 5,009 to 5,569 pages, within its limit; save 17 to 18 MB, standing still 11 to 13 ms after the first hour (165 ms cold). The tick still grows slowly while the Hive is awake and grows; not proven why (more bugs, as the hive run showed).

### Still missing for this demo (honest)
- **The whole war was not played again after this join** (`Dirtside.Tool whole`). It must be before the user gets the demo: Engineers now really build and the Hive now defends itself and answers a siege.
- Not built (hands): moving, turning and holding fire for guns; orders on the minimap; hold Alt; gun aiming keys; Ctrl+U does nothing in a war; ghosts are rings, not see-through soldiers; formation Auto is a line; no formation while walking.
- War trenches are dug ground: no trench cover of the old battle. Bunker is a plain box. "Fill a squad" waits until the dead are gone (fetched, or 4 minutes).
- The squad's own engineer leaves his ghost place 12 s after his squad stands, to heap banks 5 m in front of it.
- Wild bugs don't fight each other. Stuck-bug counts are high in crowds. The Hive's siege was tested with a cheat's shells, not real pits.
- `HOW TO PLAY.md` (main folder, not in this copy) still has the old keys: right click moves, A attacks, S stops, T falls back, Ctrl+U, Shift queues, Z X C V formations.
- Small bug-count signs can peek out under a label's plate.
- The breaking test and the new player's check: not started (they come last).
