# loop/build: Engineers who build, defences, two lines, research

**State: done (second run).** The first run built only the gun truck (joined in loop/base; its notes are in this file's history, commit 0a53918). This run built the rest of the build brief. Copy E:/Dirtside-data/wt/loop-build, branch loop/build, on loop/base c704f64. Nothing pushed, nothing left running.

## What is built (rules, every number in war.json and on F1)
- **Engineers build everything.** An outline rises only while somebody works on it. Idle teams go to the outline put first, else the nearest, else the nearest hurt building (mending, 1 iron per 10 s), and ride when far. Three teams on one building count in full, each beyond adds 35% (`builders.afterThree`). A team sent by hand is the player's until it has stood 12 s; told to hold, until another order. `Build` with a team as Group (the window does this when Engineers are chosen) and `Mend` give it that work. With every Engineer dead an outline says "No Engineers left: the ship makes more".
- **Defences:** *trench line*, drawn like banks, dug 2 m at a time on the shared Earth (2 iron and 6 s a metre, priced per 10 m, at most 300 m), and *bunker* (a low box, armour 6, 30 iron, Engineers only). Banks are outlines too now. Price taken when placed, all back while unfinished, half when finished (`builders.takenDown`). The window draws unbuilt lines on the ground.
- **A squad's own engineer** heaps up to 8 banks across its front after it has held 12 s (`builders.kit`, `digAfter`), again once it has moved 30 m on, and helps with banks and trench lines within 40 m at half a team. Nothing else.
- **The ship's two lines:** research one thing at a time; squads, Engineers, workers, trucks, officers and *Fill a squad* (one man for the thinnest squad, who walks a way to it) several queued. Both go on at once.
- **Research, five, spaced by price:** artillery 40 iron; bigger trucks 70 (+50% load); officers 100 (unlocks the officer); listening post 140 (a mast that sees 1.5 km); deeper mines 190 (+50% digging). An entry unlocks what `needs` it, or `raises` a number `by` a share. New ones go at the end of `makes`.
- **Limits said with the count:** "Most squads: 128 of 128", "Most workers: 240 of 240", "Most howitzers: 48 of 48" (trucks: works' "Most trucks: 80 of 80").
- **A pit taken down** gives its gun whole to the nearest store and its crew packs up, so the gun can be dug in elsewhere.
- **Walls:** an attack with no bug in sight fires at the enemy building in reach. Rifles and machine guns count 25% (`builders.smallArms`), then armour: a rifle does 0.14 to the Hive a shot. Howitzers do most. A pit with no store near says "No shells: no depot within 250 m".
- **Mines** keep 25 m apart (`buildings.mine.gap`). No building in water (Footing.Fits, already there; lines are checked every 8 m).

## Proved (each through tools/run.py)
- `WarBuildTests`, 8 tests, all pass. **Standard planet, two teams:** mine, ammunition works, depot and a 30 m trench line ordered beside the ship stand after **4.0 game minutes**; the same ordered 6.2 km out: after 20 s nothing there has risen ("Waiting for Engineers"), all stand **16.1 game minutes** later (they rode). 28 s of PC time.
- No Engineers: a depot stays at 0 for 2 minutes; a new team from the ship builds it. Research and two squads at once (both lines moving); bigger trucks gives 1.5; officers unlock the officer. Gun works by Engineers, a howitzer made, a pit built; taken down, the gun is back in the nearest store (the depot) and a second pit elsewhere gets it. A squad's engineer heaps 8 banks and doesn't touch a depot; alone he heaps a 24 m bank line. A squad short of 3 gets one man who walks to his place. Two howitzers bring down a Hive of 4,000; three squads' rifles a Hive of 1,500 with armour 2. A pit far out says "No shells: no depot within 250 m"; a mine 16 m from another: "Too near another mine: 25 m between them".
- **Save in the middle of digging a trench line** loads as the same war, the same after 600 ticks (`DiffersFrom` empty); **the same hash on 1 and 4 threads.**
- War, Save (`EverythingIsSavedOrMarked`), Order, Battle, Change tests: 39 of 39 after F1 got names for the new kinds. Window: Settings and Tape tests 4 of 4. Whole solution builds.
- **Broken on purpose:** outlines allowed to rise with nobody working: `WithNoEngineersNothingRises` failed (expected 0, was 1). Restored. Also `EveryNumberIsDescribed` failed until the new kinds had F1 names.
- Old battle `battle --hash --country`: **7AF4A401445AFBE1** on 1, 3 and 10 threads, as before.
- `planet --age --depots 8` (10 game hours, depots ordered and taken down every 10 minutes, built by Engineers): AGE_LINE

## Small edits outside this track's files
- `BattleSim.War.cs` (joint): Structure fields (Long, Laid, Hands, Mended, RPart, RPaid); `Solid` leaves trench lines out; `Wreck(s, quiet)` so a building taken down is not reported "Lost".
- `State.cs`: Squad fields for build (Hand, Heaped, HeapWork, HeapX, HeapZ, JoinWay, Wall, SiteAt).
- `BattleSim.Orders.cs`: Engineers given a squad order are the player's; a battery with no shells says why. `BattleSim.Men.cs`: with no bug in sight `Look` still lets an attack fire at walls.
- `Sight.cs`: a listening post sees as far as its reach. `Haul.cs`: truck load times research; **a gun leaves the works as soon as it is made** (fault: one howitzer waited for a load of 25, so 21 piled up in the gun works and none reached a store; that is why the whole war's player made 67). `Supply.cs`: mines times research; a pit says why it has no shells.
- `BattleSim.War.View.cs`: the queue shows both lines' progress; `BuildingNow.Long`. `Footing.cs`: `Trench(...)` digs on the shared Earth.
- Window: `WarBar.cs` (trench lines drawn like banks; unbuilt lines drawn; chosen Engineers get the order), `WarYard`, `WarLabels`, `WarMap`, `WarMarks` (leave trench lines out like banks).
- Contracts: `WarView.cs` grew `Purpose.Trench, Bunker, Post` and `BuildingNow.Long` at the end. `Orders.cs` and `View.cs` unchanged. `CONTRACTS.md` one new line, `DEMO_TABLE.md` rows updated.

## For the joiner and the owner
- Engineers now really must build: the tutorial and `whole` wait for them. Not walked again here: the tutorial in a hidden window, and `Dirtside.Tool whole`. The officer needs research now: the tutorial doesn't make one.
- Fill a squad needs the dead to be gone (4 minutes, `builders.deadLie`), because `RaiseInto` fills only empty places. While the new man walks, the squad's middle counts him where he is.
- Bunkers and trench lines are plain stand-ins: a box, and dug ground. Soldiers in a dug trench stand lower, but the old battle's trench cover (trench nodes) isn't made for war trenches.
