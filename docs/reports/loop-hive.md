# Track loop/hive: report

Copy E:/Dirtside-data/wt/loop-hive, branch loop/hive, on loop/base c704f64 (merged). **State: built, every proof run once. Not pushed, nothing left running.**
The first run stopped to ask; this run built the whole Hive of LOOP.md.

## What the Hive does now (`War/BattleSim.War.Hive*.cs`, `War/HiveState.cs`)
- **Places.** Place 0 is the Hive. A new place is a burrow (DigBurrow), a dig on the field, a psy tower, two gardens, and its own nests (RaiseHouse(..., burrow)). When every place is full (hive.full) and sap is left, or an ore its nests need is dug nowhere, a nest walks to the richest field within hive.reach of a place, weighed by what it lacks, and founds it. Never a field we hold; in the calm (hive.grace) not within hive.spare of us. A party that can't get there comes home and the field is never chosen again. Lost towers and digs are raised again when it can pay.
- **Paid for.** Each nest costs the "nest" price from the Hive's store (no free waves), one a second at most, at a place with room.
- **Work.** Porters and a share of the others (hive.workers) dig at their place's dig or garden, fill a basket (hive.basket), carry it to their burrow, into the Hive's store. Digs now fill their own store (one-line change in Supply.cs) so carriers matter. Carriers fetch the dead of both sides within hive.fetch; hive.returns of the price comes back.
- **Waking.** Passive until hurt. The nest that is hurt answers whoever hurt it from within hive.hear; all is awake after hive.wake s, for good. In the calm its workers, new nests and new places keep hive.spare from our buildings.
- **The link.** Hive 2 km, tower 500 m (war.json psy_tower reach 250 -> 500, as LOOP.md), a nest with a living Psybug. Cut off: it turns back for hive.waver s, then goes wild (attacks the nearest of ours or wanders, drops loads). Hive fallen: all wild at once.
- **Its eyes.** Only what its bodies see: our people and buildings in a 256 m square where its bugs are or beside it, who stung it, and who is within hive.hear of a hurt building of theirs. Never our state.
- **Its war** (every hive.think s once awake): defends every place (our people within hive.guard, or a hurt building: its home nests go out; at the Hive others come too); attacks what pays (lone depots, roads, mines, works, camps, the ship once it has hive.strong fighters), with the nearest free nests, keeping hive.keep of each place at home, up to hive.most1 nests; gathers hive.gather m off, out of sight of what it knows, by two ways; strikes; calls back at the losses of hive.giveUp or after hive.long s; rests hive.between; scouts further each time when it knows nothing worth attacking.
- **Arms race:** every 10 min, of what killed most of its own (rifles / blasts / other), the shell that lost the smallest share; that share (hive.change) of new nests take it. 0: off. F12 says it.
- **Thoughts:** CopyThoughts, plain words with a place.
- **Cheap sleepers:** a nest asleep at its spot with nothing of ours within 768 m (beyond every gun) is "deep": its bodies (not its workers) are not stepped, copied or put in the table of neighbours until it stirs. Awake idle bugs where no enemy is near are Still (15 of 16 ticks).
- Every number is in hive.json and on F1 (new: grace, spare, home, place, reach, full, dig, basket, fetch, guard, hear, gather, long, strong, scout, change). Changed first numbers: spread 2400 s, between 900 s, most1 24, reach 6 km.

## Measured (Dirtside.Tool hive ..., standard planet seed 1, 4 threads, logs in E:/Dirtside-data/out/hive-*-final.txt)
- **10 quiet hours** (`hive --grow`, 7 min): bugs 4,000 / 4,875 / 7,000 / 8,500 / 11,500 / 13,000 / 15,250 / 17,500 / 19,750 / **20,000**; places 12, burrows 8 + 11 (each its own). Kept MB 185, 325, 330, 337, 341, 356, 359, 360, 362, 362. ms a tick 0.33 ... 0.88 (rises with bugs), 57-153 times as fast. Stuck bugs (cumulative) 348. Stays asleep.
- **Passive** (`--near`): 3 squads 420 m from the Hive (nearest nest 227 m), fire held 10 min: asleep, nobody lost. One told to attack: awake after 21 s; 70 s later 714 bugs out.
- **Awake 2 hours** vs two camps (`--war`): attack 1 (1,666 bugs, 14 nests, two ways) gathered 20 min, struck, **called back** after 20 min (the camp held); rest 20 min; attack 2 (833 bugs) took the camp. Ours lost 121, bugs 723. Stuck (cumulative, mostly crowds) 5,839. 0.6-1.1 ms a tick.
- **Siege** (`--siege`): shells on the Hive and 8 squads 650 m off: 1,785 bugs went out, up to 15 nests defending, 88 of 88 lost.
- **Falls** (`--fall`): every nest wild, 3,980 bugs moving.
- **Same war** (`--hash --minutes 50`): 1 and 4 threads and saved at half time and loaded: F0CE5F3B21D0C4E4 all three.
- **Allocation:** quiet war, 4000 ticks on one thread: **0.0 bytes a tick**. While a nest marches far, the joint's way maps allocate (about 1 KB a tick then; not hive code).
- **planet --age --hours 6 --parts** (11.4 min): Hive awake at 1:20, the war **not lost** in 6 h (before: lost at 3:20). ms a tick 0.82, 1.39, 1.54, 1.59, 1.89, 2.24 as bugs grow 5,000 -> 15,308; every 10 min of the awake phase follows the bug count, no step (bodies 0.6-0.8, table 0.8-1.1 ms). Kept 462 -> 600 MB, ground in limit, a save stands still 12-16 ms.
- **Tests:** 49 (War, Save incl. EverythingIsSavedOrMarked, Far, Planet, Settings, Order, Battle) pass, with 4 new WarHiveTests. **Broken on purpose:** baskets not delivered -> WorkersCarryBasketsHome failed. Old battle `battle --hash --country` 7AF4A401445AFBE1 on 3 and 10 threads (as at the join).

## Shared files changed (small edits, for the joiner)
- `BattleSim.War.cs` (joint): `Still` also for awake idle bugs where no enemy is near.
- `Battle/BattleSim.Table.cs`: in a war, a body that hasn't moved keeps its ground height; deep sleepers left out of the table. `Battle/BattleSim.cs`: deep sleepers not stepped.
- `BattleSim.War.Quiet.cs`: read-only accessors on Squares. `BattleSim.War.Supply.cs` (works): the Hive's digs and gardens fill their own store.
- `WarData.cs` HiveData grew (defaults). war.json psy_tower reach 500. View.cs, WarView.cs, Orders.cs untouched. New: HiveTool.cs (+1 line Program.cs), WarHiveTests.cs.
- Contract notes: nests put down by a cheat away from the Hive belong to no place and are never commanded by the Hive. `HiveSummary` / `Hive()` / `HivePlaces()` are for tools.

## Not done / known
- Stuck counts in crowds (workers through awake crowds, attacks) are high; nobody stays stuck, but it is counted.
- Only two great attacks in the 2-hour test: the Hive knew only the nearer camp. The ship is attacked only after it has been seen and hive.strong fighters are free.
- Wild bugs don't fight each other. The war run's defender is scripted squads, not guns; the siege uses a cheat's shells, which count as fired from the ship.
- Balance (numbers above) is the owner's.
