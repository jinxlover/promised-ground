# v0.3.10 small fixes: three faults left over from v0.3.9 (issue 66)

Release build only: 0 errors, 18 warnings, as before. No tests and no game runs, so nobody has seen these in play. No numbers in `data/` were added or changed.

## 1. An online guest's labourers go back to the ship
The gate for a far player's orders (`Fits`, `War/BattleSim.War.Online.cs`) dropped every order whose `Dir` was over 3 before it looked at what kind of order it was. "Back to the ship" is a `Labour` order with `Dir` 4.
- The highest `Dir` now depends on the kind: `MostDir`, just above `Fits`. Labour 4, the rest 3. **The contract adds its kinds there.**
- Every place that sends or reads a `Dir` was searched for. Only `Labour` and `Mend` (1) use `Dir` for anything but the four ways to face, and only `Labour` needs more than 3.

## 2. The crate team that walked to and fro along a wall
**What the trace found.** The guess in the issue was near, but the gap is wider than 55 to 60 m:
- The way map stops leading within 64 m of the **middle of its goal's 64 m square**. That middle can be 45 m from the goal, so the map may stop up to 109 m from the goal.
- The near finder was asked only inside 60 m.
- Between the two nobody led: the man went straight at the goal. So one whom the near finder led along a wall towards its end was turned straight back the moment that took him past 60 m. Back inside 60 m he was led out again.

**The cure**, in `LongWay` (`War/BattleSim.War.cs`), so it serves everybody on a long walk:
- Where the map doesn't lead, the near finder is asked, out to 150 m (as far as it looks).
- Once the near finder gets there, he keeps to it until his goal changes or it no longer gets there. Passing 60 m outwards changes nothing.
- Where the near finder finds no way (a wall longer than it looks), he keeps to the map inside 60 m, as long as the map's end is nearer the goal than he is. The crate team keeps asking for its map for as long as that is so (`NoNearWay`, `War/BattleSim.War.Crates.cs`).
- Cost: as before, worked out twice a second for each walker, and on reaching a corner. Between 60 and about 109 m that is now the near finder where it was a straight line; over open ground it answers at once.
- A squad's lanes side by side are left out only beside a corner somebody is led round.

**Not changed:** the near finder doesn't know rivers. Somebody within 60 m of his goal with deep water between still goes straight at it, as before.

## 3. Thoughts: "Because nothing is noted" for attacking bugs
- A nest now has a reason from the moment it is raised (`Settled`), and none is left from the nest that had its place before.
- The Spectate battle's waves never wrote one. Now: "the battle's plan says so" when sent at the line or the ship, "it is the nearest" when they press on to a man or a building.
- A nest gone wild that goes for somebody near: "it is the nearest".
- A bug with a target whose nest has no other reason: "the enemy is near".
- In a war played as the bugs, a nest the player sent to attack said the Hive had sent it. It now says the player did.

## New arrays, and the line that clears each
No new arrays. One new field:

| Field | Kept by | Cleared |
|---|---|---|
| `Body.WayFine` | the body itself, beside `WayAt` | It moves with the body, and a new body starts with it off. `LongWay` sets it at each look, and reads it only while `WayAt` is over 0 and the goal is the same, so every place that sets `WayAt` to 0 also ends it |

A save from before loads it as off.

## For the crash check at the join
A crate team fetching from a depot behind a long wall about 58 m off. An online guest's "Back to the ship". A Spectate wave with Thoughts asked of its bugs.
