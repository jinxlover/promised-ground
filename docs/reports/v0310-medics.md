# v0310-medics (issue 83)

A Lifter Mach 1 with a Medic team aboard fetches wounded by itself. The owner: *"No only when crewed by medics"*. Plan 20, section 5.7. Branch `upstairs/v0310-medics`, on main with lift (#125), the hand's third part (#127) and minds (#128) in.
**Built, read twice, the second reading's faults put right; never run.** No test and no game run, as the rules say. First numbers only.
Files in `src/Dirtside.Sim/War/`: `BattleSim.War.CraftMedics.cs` (aboard and off, which wounded, whose they are), `...CraftMedicsTrip.cs` (one flight), `...CraftMedicsRack.cs` (the stretchers, and the way round its hull).

## What happens
| When | What |
|---|---|
| **Aboard** | Medic team, right click on a Lifter Mach 1: a Move with What 2, as onto a truck. They walk to its bay, wait there if it is out, and go up the ramp. They keep name, number and row, and stay aboard in the hangar. One team to an aircraft |
| **Why not** | "Use Lift" (any other squad), "Has a Medic team", "They are aboard", "Get them out first" (aboard another one or at work round it; or aboard this one as a Lift's passengers), "Nobody left to go in" |
| **Off** | "Medics out", or any order to the team: they get out the next time it stands at home, and then do what they were told. Out in the field with it: they are called in and go home with it first. None of them aboard or at work round it: at once. Told aboard again meanwhile: they stay |
| **A click on a wounded man** with that team | Not an order to get out: its aircraft goes for him next, however near a bed he lies. With a light wound he is bound where he lies, and they go home without him |
| **Whom it goes for** | Men down with a heavy wound, or asleep from gas, with no bearer on his way for 10 s and the nearest free bed over 300 m off. The nearest first, with everybody like that round him: four lying, two sitting. From then on they are its own; a squad's medic near by still binds them. Light wounds are left out: those men are bound and get up by themselves before it could be there |
| **What keeps it at home** | Its panel says why: "Too far" (over 4,000 m from its strip, or too far for one coal), "Rocket bug near them" (in a known ring, or no way round one, there or back), "Bugs near them" (any within 80 m that ours see), "Our fire there" (a strike, a call, shells, fire, gas), "No room to land". Also: under 60 in 100 health, no coal, one of its medics just coming in |
| **There** | It lands, never ropes. The team gets out by the side doors, binds, and carries them up the ramp two to a stretcher and onto a rack; then out again, or to their seats. An odd medic drags. With the racks full the next go to a seat. Doors open 60 s at most; at 52 s the team is called in. It leaves sooner when all are in |
| **Bugs over the landing place** | It waits high for 60 s, then goes home and leaves the place alone for 180 s |
| **Bugs while it stands** | 5 within 60 m, or it is hurt: all are called in, 8 s, then it goes with whoever is aboard. Only who has a man nearly at the ramp brings him |
| **Medics left behind** | Each of them is a medic on foot where he is: he binds and carries. After the 180 s it comes back for them as for wounded. So near its bay that they can walk (bedFar, 300 m), they walk |
| **A medic healed in a bed** | Walks to its bay, wherever that is now, and gets in there; or at the hospital's door, if it stands there just then. He takes no job on his way |
| **Medics who fall** | Are wounded like any other. With fewer than two on their feet, stretchers roll on the floor's rollers, as with any lifter. Nobody of the team alive: an ordinary Lifter Mach 1 again |
| **Where to** | The nearest hospital with a free bed for each of them and room to land within 40 m of its door; else the ship's bay. Full or fallen on the way: another. **No bed free anywhere: the ship's bay,** which takes any number. The team takes them off the racks, carries them in, and gets back aboard |
| **Then** | To the next group if there is one, its coal lasts and no supply route needs a lifter; else home |
| **Whose order first** | The player's Lift: it breaks off a flight on which nobody lies aboard yet. Then his route: one that has just got its lifter back looks first whether its place needs anything, and lends it only if not (or while it can't fly: no goods, bugs there, its 30 s between trips). Then this. "Come home": with wounded aboard it goes on to their beds and home from there; else it turns home. It leaves that place alone for 180 s |
| **A Rocket bug fires at it** | On the way out: home at once, the place left alone for 180 s or until the bug is gone. With wounded aboard: the same dodge, then on to a bed outside the ring |
| **Hit** | An engine out, or under craft.hurtHome: with nobody aboard home; with wounded on to their beds, unless home is nearer. Hurt so badly that it sets down: they stay in it, its crew patch it up, and it goes on; a bed within 300 m: they are carried in from there |
| **Lost** | In the air everybody aboard dies. On the ground they get out hurt. Medics who were out live. Whoever lay there and was its job calls again at once. A new team is put aboard by the player |

It attacks nothing. Without a team aboard nothing flies by itself (`SeeksWounded` is the only place that begins such a flight, and asks for that first; the one exception is its own medics left in the field).
Its panel says "Fetching 3 wounded", "Bringing 3 in", and in its bay what keeps it from wounded men now, before why its last flight ended.

## Chosen here
- **At the rack** the clips made for it are used: `StretcherOnLow`, `OnHigh`, `OffLow`, `OffHigh`, `StretcherHeld`, `BearWait`. Out on the ground they turn the stretcher about before they go on, so the man on it doesn't flip end for end.
- **Medics go round the hull** of any lifter that stands between them and a man or a door (`RoundHull`). Before, bearers on a route walked through it.
- One stretcher at a time on the ramp, about 10 s up and 3 s for the two to come out again. Four take about 50 s, so four lying men are what one landing brings. With six in the group the last two usually wait for its next flight, which comes at once: nothing is left alone for that. "Doors open at most" (60 s, the plan's) is the number for it.
- A hospital needs a bed for each of those aboard, or it isn't chosen: one flight doesn't go to two hospitals.
- **It flies at 25 m to the wounded and to their beds** (`medicLift.high`, the plan's), and that high over any hill before it, so it clears the trees there (the tallest is 17 m). Empty on its way home it flies as every other lifter does (`craft.cruise`, 60 m).

## Numbers
`craft.json` `medicLift`: the plan's twelve, and seven more: `comes`, `bayNear`, `stays`, `rackPace`, `rackTurn`, `swing`, `high`. Each has its settings line ("The medics' Lifter Mach 1"). **Nine older ranges are narrower now,** so that none switches a rule off: reach, bedFar, doors, waits, clear, leaveBugs, again, health, door; `comes` from 20 m, or a man at his place in the hangar would be too far off to be let in.
Left in code, each with a name: places of the model and the hangar, lengths of the clips and the poles' heights in them, guards, sizes of lists.

## Report lines (files of others)
| File | What |
|---|---|
| `Garrison.cs` | `CanEnter`, `Enter`, `EnterPosts`, `EnterTarget`: where `EnterAt` finds nothing, an aircraft gets an answer and a branch of its own. `EnterAt` itself is as it was, so nobody reads a building that isn't there |
| `Rescue.cs` | `CareToOf` for `CareTo` (two places); who may carry whom (`TeamCarries`), when such a team is free (`TeamWorks`), that it doesn't drop a man for a few bugs (`TeamStays`); round the hull; `TendOrder` |
| `CraftLift.cs` | Two kinds of trip; fields at the end of `TripSlot`; `FreeLifter`, `LifterGoes` and `LiftStops` know this trip; "who else is aboard" (`OthersAboard`) where `AboardCraft` counted the team too; a team that lives aboard can't be called by Lift |
| `CraftLiftMen.cs` | Five things a man may do, at the end of `TripDoes`; `Queues` taken out of `Fetched`; one who sits rolls out from his seat; `FliesHer` is false for a wounded medic |
| `CraftLiftRoute.cs` | `Spare` in `AtHome` and `StaysIn`; a man who rolls in is counted as rescued once, in his bed, not at the ramp too (a route's as well); `RollsDown`, `RollsNext` taken out of `Unloads`; `RampAsks`; room for two sitting beside a team; stretchers that are carried, in the list |
| `Craft.cs` | Four words; `MedicShown` |
| `CraftFly.cs` | Its height while its Task is 6 (`FlyCraft`, `FlyHeight`) |
| `WarView.cs`, `Orders.cs` | `CraftWhy` 32 to 35; what Task 6 means; `EnterGuess.Craft`, the same line as in hand's branch. Protocol stays 9 |
| `BattleSim.Orders.cs`, `BattleSim.Men.cs` | `TeamTold` beside `LiftTold`; who binds goes round the hull |
| `WarPanels.Craft.cs`, `WarPanels.Hangar.cs` (hand's) | Three words: how many it fetches or brings; in its bay "Too far" and the like instead of "Ready". The words are in `WarPanels.CraftMedics.cs` |
| `ONLINE.md` 16, `CONTROLS.md` 1n | What is sent; one row more, one longer |

**hand (90):** everything it asks is answered (`EnterGuess.Craft`). Its panel counts now (above).
**asks (84):** a man a lifter has taken has `_medMen[v].Trip` over nought; a flight is Task 6, as its code already reads.
**minds (85):** its order works as it is. Only a person's order makes the team get out, so the computer may give that team no others: they would be done, but only by medics who stand on the ground.
**picture (89):** nothing needed. `Doors` open in the bay while a team goes in or out.

## Left
1. **Look at the first flight in play:** nothing was ever seen moving. Most likely to be off: the seconds at the ramp, two men passing in the hold, the place the team holds behind the ramp.
2. The ship's bay has no limit, so "no bed" never keeps it at home. With the ship lost there is nowhere, and the war is over.
3. Bugs go for an aircraft on the ground now (minds, 85): 5 bugs within 60 m may prove too many or too few to wait for.
4. Three or more lifters with medics look one after another, one a second.
5. While a route's place is short and our stores have nothing to send, a medics' lifter goes home between two groups (it can't know that in the air), and then flies on.
6. A medic who ran farther than 80 m from where it stood isn't waited for; it comes back for him as for the others.

## Checked
Release build: 0 errors, 18 warnings, as main. Number check: the same 266 old faults. Save check: the one old fault (`s_postsFull`). Nothing is allocated in a tick, by reading. **Not run:** tests and the game, saving in the middle of a flight, anything online.
**Cost:** nothing without a team aboard but one pass over our men a second. With one: once a second the wounded among our men, for one lifter, and places near the first three groups at most (one search of some hundred places). While it stands open: our men a few times a tick. A medic on his way asks whether a lifter stands near.

## Every new array, and the line that clears it
| What | Kept by | Cleared by |
|---|---|---|
| `_team` (On, Off) | squad; names an aircraft by its Number, never used again | `Unlinks`, the only place: from `MedicLiftClears` Squad (raised, split off, used again) and Craft (lost, taken down, its place used again), an order or "Medics out" with nobody aboard or at work round it, `BoardsLifter` for another aircraft, `TeamStep` when the last is out, once a second if none of them lives |
| `CraftSlot.Medics` (the contract's) | aircraft; names a squad, + 1 | `Unlinks`; once a second when nobody of it is aboard or at work round it; `Fresh0310`; `FreeCraft` |
| `_tendTo` (v0.3.9's) | squad | `MedicLiftClears` Squad too, now; `BoardsLifter`; as before once he is up, dead or in a bed |
| `_medMen[].Trip` | body of ours; names a trip by its Number, never used again | `LetsGoOf`: the flight is over, breaks off, turns home, leaves, or its aircraft is gone; once a second when he is up, dead, in a bed, or that trip is no more; `MedicLiftClears` Body (raised, freed), carried with him when he moves |
| `_medMen[].Alone` | body of ours | once a second, when a bearer is on his way or he needs none; `MedicLiftClears` Body; `LetsGoOf` |
| `_medMen[].Out` | body of ours: a medic who got out on a flight | `Unlinks`, for all of the team; once a second when he is in an aircraft, in a bed, dead, or of a squad without one, or (`NotAtBay`) so near its bay that he walks; `MedicLiftClears` Body, also when he moves: he is in another squad then |
| `_trips[].Spare` | trip (a route) | `TripGoes`, at each stage; `AtHome`, at each look; with the trip |
| `_trips[]` Team1 | trip; names a squad, + 1 | `Unlinks`; with the trip (`p = default`) |
| `_trips[]` Ward | trip; a building's Number | `BedFor` and `BackWithThem` write it; with the trip |
| `_trips[]` Op, OpFront, OpBack, OpMan | trip; three men by their Ids + 1 | `RackStep`, when that part is done or one of them is gone; with the trip |
| `_trips[]` Calls, CallsAt, Placed, OpAt | trip | `RescueGoes`, at each stage; with the trip |
| `_tripMan[]` with the five new doings, `Turn` | body of ours | as before (`LiftClears` Body); `TeamSettles` and `RackStep` when he sits or is out |
| `_medBans` (16) | places, no slot of anything | by time (`Until`); the oldest is written over |
| `_medSay` (64) | aircraft | `MedicLiftClears` Craft; once a second when it has no team, or flies |
| `_medicFor`, `_medicJob`, `_medicWard`, `_carer`, `_bearer` (v0.3.9's) | medic, wounded man | as before: `DropCare`, also when a medic goes aboard (`StepsIn`, `Bears`) or is called in (`CallsIn`). `RackStep` hands the man over by `Take`, as `CallBearer` does |

A team partly aboard is `Carried`, so it is neither split nor merged there. One whose men are all on the ground may be: `CareMoves` lets a medic's job go, and whoever is in another squad afterwards isn't of the team.

## The whole-release review's faults, mended (13 December)
- **A save made while two medics carry a man off a lifter** crashed within a second of loading: `_carer` and `_bearer` aren't saved, and only `StepCare`, once a second, made them again. `CareAgain` (from `Warm`, right after a load) makes them from the medics' own books.
- **The second bearer** isn't taken back aboard as the two step off the ramp: `TeamIn` takes nobody who carries or goes for a man.
- **A medic of the team in direct control** isn't waited for or fetched until he is let go; at the foot of the open ramp he gets in.

## For DEV_NOTES
- **`AboardCraft` counts the Medic team that lives in a lifter.** To ask whether anybody must be brought or let out use `OthersAboard`; `FliesHer` says who lives there (a wounded one of them doesn't).
- **A squad partly aboard is `Carried`, also for those on the ground.** Ask `LivesAboard(q)` and `TeamWorks(i)` before you skip its men.
- **A team may be in three places at once:** aboard, round its aircraft, and one on his way from a hospital far off. Never ask its squad what a man does there: `WorkOf(q)` is the aircraft's work, `WorkAt(i)` whether this man has a part in it.
- **Whoever sends such a squad moves all its posts.** `ToBay` and `ToRamp` keep the posts of those it isn't meant for.
- `Settling` is true for any man aboard who is half way. Every `TripDoes` needs somebody who ends it on every trip the aircraft may be on, or its doors never shut.
- Whose a wounded man is: `_medMen[v].Trip`. Ask `CareToOf`, not `CareTo`, where a certain man is meant.
- Three men move as one in `MedicMoves`: each works out his place from the same seconds (`TripMan.T`) and the same start, on his own thread. Begin all three in one tick, and give them the same `FromF`, `FromR` and `Turn`.
- On foot the front bearer is always the way the stretcher faces (`Lies`). Whoever hands a stretcher to `Take` must give the man it faces as the front one, or the man on it flips.
- `TripStage` says where, whatever the kind of trip: From in Comes, Lands and Boards, To in Goes to Unloads. `PadsNow` and `TripPlaceWhy` go by that.
- The scratch folder is shared by all agents of a session: make a folder named after your track, never `numcheck`.
