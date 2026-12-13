# v0310-medics (issue 83)

A Lifter Mach 1 with a Medic team aboard fetches wounded by itself. The owner: *"No only when crewed by medics"*. Plan 20, section 5.7. Branch `upstairs/v0310-medics`, on main with lift (#125) in.
**Built and read, never run.** No test and no game run, as the rules say. First numbers only.
Files in `src/Dirtside.Sim/War/`: `BattleSim.War.CraftMedics.cs` (aboard and off, which wounded, whose they are), `...CraftMedicsTrip.cs` (one flight), `...CraftMedicsRack.cs` (the stretchers, and the way round its hull).

## What happens
| When | What |
|---|---|
| **Aboard** | Medic team, right click on a Lifter Mach 1: a Move with What 2, as onto a truck. They walk to its bay, wait there if it is out, and go up the ramp. They keep name, number and row, and stay aboard in the hangar. One team to an aircraft |
| **Why not** | "Use Lift" (any other squad), "Has a Medic team", "They are aboard", "Get them out first" (aboard another one), "Nobody left to go in" |
| **Off** | "Medics out", or any order to the team: they get out the next time it stands at home, and then do what they were told. None of them aboard yet: at once. Told aboard again meanwhile: they stay |
| **A click on a wounded man** with that team | Not an order to get out: its aircraft takes him next, however near a bed he lies |
| **Whom it goes for** | Men down with a heavy wound, or asleep from gas, with no bearer on his way for 10 s and the nearest free bed over 300 m off. The nearest first, with everybody like that round him: four lying, two sitting. From then on they are its own; a squad's medic near by still binds them. Light wounds are left out: those men are bound and get up by themselves before it could be there |
| **What keeps it at home** | Its panel says why: "Too far" (over 4,000 m from its strip, or too far for one coal), "Rocket bug near them" (in a known ring, or no way round one, there or back), "Bugs near them" (any within 80 m that ours see), "Our fire there" (a strike, a call, shells, fire, gas), "No room to land". Also: under 60 in 100 health, no coal, one of its medics just coming in |
| **There** | It lands, never ropes. The team gets out by the side doors, binds, and carries them up the ramp two to a stretcher and onto a rack; then out again, or to their seats. An odd medic drags. With the racks full the next go to a seat. Doors open 60 s at most; at 52 s the team is called in. It leaves sooner when all are in |
| **Bugs over the landing place** | It waits high for 60 s, then goes home and leaves the place alone for 180 s |
| **Bugs while it stands** | 5 within 60 m, or it is hurt: all are called in, 8 s, then it goes with whoever is aboard. Only who has a man nearly at the ramp brings him |
| **Medics left behind** | A Medic team on foot there: they bind and carry. After the 180 s it comes back for them as for wounded |
| **Medics who fall** | Are wounded like any other. With fewer than two on their feet, stretchers roll on the floor's rollers, as with any lifter. Nobody of the team alive: an ordinary Lifter Mach 1 again |
| **Where to** | The nearest hospital with a free bed for each of them and room to land within 40 m of its door; else the ship's bay. Full or fallen on the way: another. **No bed free anywhere: the ship's bay,** which takes any number. The team takes them off the racks, carries them in, and gets back aboard |
| **Then** | To the next group if there is one and its coal lasts; else home |
| **Whose order first** | The player's Lift: it breaks off a flight on which nobody lies aboard yet. Then his route: a route that waits with empty crates lends its lifter. Then this. "Come home": it brings in whoever is aboard, or turns home, and leaves that place alone for 180 s |
| **A Rocket bug fires at it** | On the way out: home at once, the place left alone for 180 s or until the bug is gone. With wounded aboard: the same dodge, then on to a bed outside the ring |
| **Hit** | An engine out, or under craft.hurtHome: with nobody aboard home; with wounded on to their beds, unless home is nearer. Hurt so badly that it sets down: they stay in it, its crew patch it up, and it goes on; a bed within 300 m: they are carried in from there |
| **Lost** | In the air everybody aboard dies. On the ground they get out hurt. Medics who were out live. Whoever lay there and was its job calls again at once. A new team is put aboard by the player |

It attacks nothing. Without a team aboard nothing flies by itself (`SeeksWounded` is the only place that begins such a flight, and asks for that first; the one exception is its own medics left in the field).

## Chosen here
- **At the rack** the clips made for it are used: `StretcherOnLow`, `OnHigh`, `OffLow`, `OffHigh`, `StretcherHeld`, `BearWait`. Out on the ground they turn the stretcher about before they go on, so the man on it doesn't flip end for end.
- **Medics go round the hull** of any lifter that stands between them and a man or a door (`RoundHull`). Before, bearers on a route walked through it.
- One stretcher at a time on the ramp. Four take about 45 s with two pairs.
- A hospital needs a bed for each of those aboard, or it isn't chosen: one flight doesn't go to two hospitals.
- It flies at `craft.cruise`, as every lifter does, not at the plan's 25 m.

## Numbers
`craft.json` `medicLift`: the plan's twelve, and six more: `comes`, `bayNear`, `stays`, `rackPace`, `rackTurn`, `swing`. Each has its settings line ("The medics' Lifter Mach 1"). **Nine older ranges are narrower now,** so that none switches a rule off: reach, bedFar, doors, waits, clear, leaveBugs, again, health, door.
Left in code, each with a name: places of the model and the hangar, lengths of the clips and the poles' heights in them, guards, sizes of lists.

## Report lines (files of others)
| File | What |
|---|---|
| `Garrison.cs` | `CanEnter`, `Enter`, `EnterPosts`, `EnterTarget`: where `EnterAt` finds nothing, an aircraft gets an answer and a branch of its own. `EnterAt` itself is as it was, so nobody reads a building that isn't there |
| `Rescue.cs` | `CareToOf` for `CareTo` (two places); who may carry whom (`TeamCarries`), when such a team is free (`TeamWorks`), that it doesn't drop a man for a few bugs (`TeamStays`); round the hull; `TendOrder` |
| `CraftLift.cs` | Two kinds of trip; fields at the end of `TripSlot`; `FreeLifter`, `LifterGoes` and `LiftStops` know this trip; "who else is aboard" (`OthersAboard`) where `AboardCraft` counted the team too; a team that lives aboard can't be called by Lift |
| `CraftLiftMen.cs` | Five things a man may do, at the end of `TripDoes`; `Queues` taken out of `Fetched`; one who sits rolls out from his seat; `FliesHer` is false for a wounded medic |
| `CraftLiftRoute.cs` | `RollsDown`, `RollsNext` taken out of `Unloads`; `RampAsks`; room for two sitting beside a team; stretchers that are carried, in the list |
| `Craft.cs` | Four words; `MedicShown` |
| `WarView.cs`, `Orders.cs` | `CraftWhy` 32 to 35; what Task 6 means; `EnterGuess.Craft`, the same line as in hand's branch. Protocol stays 9 |
| `BattleSim.Orders.cs`, `BattleSim.Men.cs` | `TeamTold` beside `LiftTold`; who binds goes round the hull |
| `ONLINE.md` 16, `CONTROLS.md` 1n | What is sent; one row more, one longer |

**hand (90):** everything it asks is answered (`EnterGuess.Craft`). While Task is 6, `TaskReach` is how many are still to be brought in: "Fetching 3 wounded"; after that `Wounded` is how many are aboard: "Bringing 3 in". Its panel says only "Fetching wounded" now.
**asks (84):** a man a lifter has taken has `_medMen[v].Trip` over nought; a flight is Task 6, as its code already reads.
**minds (85):** its order works as it is. Only a person's order makes the team get out, so the computer may give that team no others: they would be done, but only by medics who stand on the ground.
**picture (89):** nothing needed. `Doors` open in the bay while a team goes in or out.

## Left
1. **Read it once more in the joined code,** and look at the first flight in play: nothing was ever seen moving. Most likely to be off: the seconds at the ramp, two men passing in the hold, the place the team holds behind the ramp.
2. The ship's bay has no limit, so "no bed" never keeps it at home. With the ship lost there is nowhere, and the war is over.
3. No bug aims at an aircraft on the ground until minds (85) is in. Then 5 bugs within 60 m may prove too many or too few to wait for.
4. Three or more lifters with medics look one after another, one a second.

## Checked
Release build: 0 errors, 18 warnings, as main. Number check: the same 266 old faults. Save check: the one old fault (`s_postsFull`). Nothing is allocated in a tick, by reading. **Not run:** tests and the game, saving in the middle of a flight, anything online.
**Cost:** nothing without a team aboard but one pass over our men a second. With one: once a second the wounded among our men, for one lifter, and places near the first three groups at most (one search of some hundred places). While it stands open: our men a few times a tick. A medic on his way asks whether a lifter stands near.

## Every new array, and the line that clears it
| What | Kept by | Cleared by |
|---|---|---|
| `_team` (On, Off, Left) | squad; names an aircraft by its Number, never used again | `Unlinks`, the only place: from `MedicLiftClears` Squad (raised, split off, used again) and Craft (lost, taken down, its place used again), an order or "Medics out" with nobody aboard, `TeamStep` when the last is out, once a second if none of them lives |
| `CraftSlot.Medics` (the contract's) | aircraft; names a squad, + 1 | `Unlinks`; once a second when nobody of it is aboard or at work round it; `Fresh0310`; `FreeCraft` |
| `_tendTo` (v0.3.9's) | squad | `MedicLiftClears` Squad too, now; `BoardsLifter`; as before once he is up, dead or in a bed |
| `_medMen[].Trip` | body of ours; names a trip by its Number, never used again | `LetsGoOf`: the flight is over, breaks off, turns home, leaves, or its aircraft is gone; once a second when he is up, dead, in a bed, or that trip is no more; `MedicLiftClears` Body (raised, freed), carried with him when he moves |
| `_medMen[].Alone` | body of ours | once a second, when a bearer is on his way or he needs none; `MedicLiftClears` Body; `LetsGoOf` |
| `_trips[]` Team1 | trip; names a squad, + 1 | `Unlinks`; with the trip (`p = default`) |
| `_trips[]` Ward | trip; a building's Number | `BedFor` and `BackWithThem` write it; with the trip |
| `_trips[]` Op, OpFront, OpBack, OpMan | trip; three men by their Ids + 1 | `RackStep`, when that part is done or one of them is gone; with the trip |
| `_trips[]` Calls, CallsAt, Placed, OpAt | trip | `RescueGoes`, at each stage; with the trip |
| `_tripMan[]` with the five new doings, `Turn` | body of ours | as before (`LiftClears` Body); `TeamSettles` and `RackStep` when he sits or is out |
| `_medBans` (16) | places, no slot of anything | by time (`Until`); the oldest is written over |
| `_medSay` (64) | aircraft | `MedicLiftClears` Craft; once a second when it has no team, or flies |
| `_medicFor`, `_medicJob`, `_medicWard`, `_carer`, `_bearer` (v0.3.9's) | medic, wounded man | as before: `DropCare`, also when a medic goes aboard (`StepsIn`, `Bears`) or is called in (`CallsIn`). `RackStep` hands the man over by `Take`, as `CallBearer` does |

A team partly aboard is `Carried`, so it is neither split nor merged there. One whose men are all on the ground may be: `CareMoves` lets a medic's job go, and whoever is in another squad afterwards isn't of the team.

## For DEV_NOTES
- **`AboardCraft` counts the Medic team that lives in a lifter.** To ask whether anybody must be brought or let out use `OthersAboard`; `FliesHer` says who lives there (a wounded one of them doesn't).
- **A squad partly aboard is `Carried`, also for those on the ground.** Ask `LivesAboard(q)` and `TeamWorks(q)` before you skip its men.
- Whose a wounded man is: `_medMen[v].Trip`. Ask `CareToOf`, not `CareTo`, where a certain man is meant.
- Three men move as one in `MedicMoves`: each works out his place from the same seconds (`TripMan.T`) and the same start, on his own thread. Begin all three in one tick, and give them the same `FromF`, `FromR` and `Turn`.
- On foot the front bearer is always the way the stretcher faces (`Lies`). Whoever hands a stretcher to `Take` must give the man it faces as the front one, or the man on it flips.
- `TripStage` says where, whatever the kind of trip: From in Comes, Lands and Boards, To in Goes to Unloads. `PadsNow` and `TripPlaceWhy` go by that.
- The scratch folder is shared by all agents of a session: make a folder named after your track, never `numcheck`.
