# v0310-asks (issue 84)

Sergeants ask for aircraft and you answer; Sparrows kept up; ready aircraft leave the ground when Bomber bugs come. Plan 20, sections 5.1, 5.2, 5.3 and 9.
**Built and read, never run.** No test and no game run, as the rules say. First numbers only. **Nothing of it shows yet:** the radio line, the marks, Send and Keep up's buttons are the hand's (90), the bubbles issue 91's.
Files in `src/Dirtside.Sim/War/`: `BattleSim.War.Asks.cs` (who is in trouble, the one request), `...AsksLay.cs` (what would help, the answer), `...CraftKeep.cs` (Keep up, a raid).

## A sergeant asks
**Nothing flies by it.** `AskSendOrder` is the only place here that gives a call, and only an order of kind `AskSend` comes to it: the player's click, or the computer player's where it plays our side.

| Trouble, the worst first | He asks for |
|---|---|
| Pinned, broken or running, and the squad sees 25 bugs within 80 m | Bombs. The same place pressed before within 3 minutes, with 20 s of calm between: a Billygoat, if one can come |
| Told to pull back, 8 bugs within 80 m behind them | Smoke |
| 3 wounded near them waiting to be carried, whom nobody has on his list for 120 s, and no bed within 300 m | A Lifter Mach 1 |
| A Rocket bug our side has marked, a Hill bug or Tunnel bug our men see, a known Warren nobody cleared that a squad of ours sees now, within 400 m | Bombs |
| 40 bugs reported close together within 300 m | Bombs |
| Under a quarter of their ammunition, and no store that reaches them has any or gets any | A Lifter Mach 1 |

- **Who:** the sergeant of a rifle squad or who took over, steady and on his feet. Not while they ride or fly. Each trouble must last 5 s without a break.
- **The line** lies across the way to the bugs, on the row behind where most are and none of ours is in danger, up to four steps of 8 m farther out. No such row for bombs: the cannon. The crew's own load if that spares ours too. On a Rocket bug: a click on its mark, so the strike follows it.
  With fewer Sparrows for that load than its length wants it is laid again, shorter, about the same middle. It is laid afresh each second while he asks, as the bugs move.
- **Smoke** stands 15 m behind where his men will be by then. **A circle** lies round his place.
- **Only what can be done:** the rules are asked the same question as by your own aim, nobody of ours is inside, an aircraft can be off the ground within 90 s. No aircraft: nothing is even counted.
- **A launcher of theirs with a rocket left and in reach** deals with a Rocket bug or Tunnel bug by itself: nobody asks.
- **One at a time.** 30 s of quiet after each, 2 minutes for the same squad and those joined with it, none within 150 m of help that is there or coming. Nothing can help their worst trouble: their next one is looked at, the first again after 10 s. Three let pass on end: the quiet doubles with each, 4 minutes at most, until you answer one.
- **It is over** when the trouble is (5 s), the last aircraft is gone, the man is down or leads the squad no more, your own guns fire there, or after 60 s. A strike, circle or lifter of yours near it: Answered. A lifter counts only if it can help: a route (for wounded: one that lands), or for wounded one with a Medic team on its way. Not one that brings or fetches a squad.
- **A Warren you let stand** after one request isn't asked for again (the last 16). Not in the plan: it never goes away, and would have kept him asking for ever.

## The answer
- `GuessCall` with an order of kind `AskSend` says what Send would do: line, seconds, bugs, ours, or why not. `AskSend` asks the very same again and then flies it. With ours inside: "Ours are there", nothing is sent.
- **He who asked points the line out himself** if he sees the place; `Marker` in the answer says so. Else the nearest who does, as for any line. With the ship's own run in place of his load: the nearest.
- **For wounded and rounds it is one flight.** It is a supply route that the rules end when its lifter is in the air, with the route's own "the player wants no more of it". So it does what it set out for, comes home and stays. A lifter whose route waits may be taken; the route gets it back.
  It can't get off in about 76 s: given up, and the aircraft says why. If you click a route to that very place meanwhile, it becomes one.
- **Wounded are only asked for with a medic near who can bring them to the ramp.** Only medics carry. With none there a lifter would come for nothing; one with a Medic team aboard goes by itself (83).

## Keep up
- `CraftDo` 2, 0 to `craft.keepMost` (2) for each strip. They circle over the ship for 6 minutes with what they carry. The next goes up before the time of the first is over; then the first comes down.
- **Coal:** 4 a minute, for the whole time, is taken from the hangar's store when it leaves. What it didn't burn goes back there when it stands in its bay. Lost with the aircraft, it is lost.
- **They attack nothing.** Your next line takes one of them, also one still on its way out. After that it goes home, and the next goes up. Fewer asked for then: the one a line has is left alone.
- The soonest whose own hangar has the coal goes; "no coal" only when none has.
- A known Rocket bug's ring over the ship: nobody goes up, who is up comes down ("Rocket bug").
- Bomber bugs our side sees within 1,500 m of a strip: whatever is ready there leaves, any kind, circles over the ship, fires at nothing, and lands after 20 s of calm (one still on the ground goes back into its bay then) or when its flight's coal is used (180 s). One with a circle of its own, one kept for a line and a lifter about to leave on a request are left alone.

## For issue 91 (the men's words)
Everything is in `AskNow` (`CopyAsks`, one or none; the last one stays when it is over).
| You need | Read |
|---|---|
| Who | `Who`: his `BodyView.Born`. If he isn't found, nobody speaks |
| What | `What`: Bombs, Smoke, Billygoat, Wounded, Rounds: `AskBombs` to `AskRounds`. `Load`: Cannon means he asked for the cannon; the line for bombs fits |
| When | A new `Number` with State Asking: he says it. Still Asking 12 s after `Since`: once more. Sent or Answered: "They're sending one." Over: silence. `SentBombs`: Sent with What Bombs |

He waves as he asks (act Signal, 1.6 s), unless something is upon him: that is in the rules.

## For hand (90)
- The line's own words are yours. Squad: `Squad` (the first of those joined). It stands from `Since` to `Until`; the mark until `Since + craft.asks.marked`. Send works as long as State is Asking.
- Ask `GuessCall(new Order(OrderKind.AskSend, -1, What: number))` for seconds, mark, ours and why not. **The Number goes in `What` there:** online the question is dropped with it in `Group`. The order itself has it in `Group`.
- For a lifter `Mark` is its landing square; for a Billygoat the circle.
- At 16x and 64x, with the big map or a menu open, or the interface hidden, show nothing: the rules don't know of those. Requests nobody sees count as let pass, so they only get rarer.
- Keep up: `CraftDo` 2 with the strip's Number; `StripNow.KeepUp` is what was asked for. `CraftWhy.NoCoal` on a Sparrow in its bay: not enough coal to keep it up. Task KeptUp on others than Sparrows, or with Keep up 0: out of a raid.
- Requests for a Billygoat or a Lifter Mach 1 begin by themselves once those rows have `canCall` true.

## For bugs and minds (85)
- The computer's humans: `_ask.State == AskState.Asking`, then `HumanDecide` an `AskSend` with the Number in Group. `GuessAsk` says whether it can. Keep up: `CraftDo` 2.

## Report lines (files of others)
- `BattleSim.V0310.cs` (contract): one argument, `_ask.Load`, in `CopyAsks`: the exception the issue allows. `WarView.cs`: `AskNow.Load` at its end, and its comment. `CraftSlots.cs`: fields at the end of `AskSlot`.
- `Battle/BattleSim.V032.cs` (orbit): `GuessCall` by side lets `AskSend` through, or a guest never hears what Send would do. `docs/ONLINE.md`, ask 24, says so.
- `Overhead.cs` (strike): one line at the top of `GuessCall`. `CraftStrike.cs`: `CanFly` lets a line have a Sparrow that is on its way out only to be kept up. `StripQueue.cs` (hangar): `BesideTurn` asks `RaidLeaves` before it sends the waiting one back in.
- `CraftLiftRoute.cs` (lift): `RouteGiven` makes a one-flight trip a route. `Signs.cs`: `Signals` asks `AskWaves`.
- `V0310Data.cs`, `craft.json`, `settings.json`: seven numbers more in `asks`, `raidCalm` in `craft`. Ranges narrowed where an end would have switched a thing off (Keep up at most: 1 to 8; ammunition from 5 %; leaves from 45 s).
- `docs/ONLINE.md` 16, `docs/CONTROLS.md` 1n. Protocol stays 9.

## Every new array, and the line that clears it
| What | Kept by | Cleared by |
|---|---|---|
| `_askWatch` (by squad), an `AskWatch` each | squad slot | `AskClears`, Squad: `= default`. Its counts also each second without a man to ask; all of it while there is no aircraft |
| `_askAgain` (by squad, 7 each) | squad slot | `AskClears`, Squad |
| `_askLook` (one) | alone, names a squad | `AskClears`, Squad; `AskLooks`: found, nothing found, or the trouble or the man is gone; no aircraft left |
| `_ask`, its new fields | alone; names a squad (`Squad1`, `Own1`) and a man by his Born | `TakeAsk` writes it whole; `Fresh0310` when `Squad1`'s place is used again; `AskClears`, Squad, when `Own1`'s is: Over |
| `_kept` (64), a `KeptSlot` each | aircraft slot | `AskClears`, Craft: `= default` (lost, and before the place is used again). By itself: `StepKept` (down; another Task; on its way home), `KeptStays`, `CraftKeepUp` |
| `KeptSlot.Strip` | names a strip by its building's Number, never used again | `KeepEnds`: the strip is gone, it goes home |
| `StripSlot.KeepUp` | strip slot | `FreeStrip` |
| `_onceTrip` (48) | a trip's place, holds the trip's Number, never used again | `OnceTrips`: another Number there, ended, or in the air; `RouteGiven` |
| `_pressedAt` (16) | nobody: places on the map | by age (`asks.twice`); the oldest is written over |
| `_letStand` (16) | nobody: Numbers of Warrens, never used again | the oldest is written over |
| `_hards`, `_hurtNear` | nothing | worked out afresh each second |

A man moved to another squad: `StillAsks` finds him by his Born in the squad he asked for; not there, the request is over. So nothing is kept by body.

## Checked
Release build, whole, with origin/main (lift) merged in: 0 errors, the 18 old warnings. Number check: the same 266 old faults, none about aircraft. Save check: the one old fault (`s_postsFull`). **Not run:** tests, the game, saving with a request standing, anything online.
**Garbage:** none made in a tick, by reading.
**Cost:** as the issue and plan 7.4 want it. Without an aircraft, a look through 64 places. With one, a second is shared out over its ticks: in each of eight an eighth of the squads (their 64 nearest bugs and 24 reports) and, if
something is looked for, one look: one walk over the bodies for up to four rows, and one `GuessCall`. In two others all bodies once for the great ones, our men once for the wounded. A whole search takes a second at most, as a rule.

## The review, put right
| Found | Now |
|---|---|
| An online guest got no answer to "what would Send do" (found twice) | The gate in `BattleSim.V032.cs` lets it through |
| Keep up lowered just after a click on Send called off that strike | Only who is still kept up is counted and called home |
| A trouble nothing could help silenced the squad's others; a Warren nobody saw hid a Hill bug | `_askAgain`, for each trouble; only what a squad sees |
| A line for more Sparrows than have the load was one end of it | Laid again about its middle, ours looked for again |
| Squads joined as one asked one after another | All of them wait |
| The sergeant didn't point | He does, if he sees the place |
| Lifters that can't help counted as help | Only those that can |
| Aircraft still queuing took off after a raid was over | Back into their bays, ready to go again at once |
| Keep up gave up when the soonest one's hangar had no coal | The next one that can goes |
| All squads in one tick, up to eight `GuessCall`s | Shared out, one a look |

## Left
- **Never run:** asking, sending, Keep up, leaving before a raid, saving with a request standing, and online play. The one crash check should walk through a request, a save with it standing, and a raid.
- **It asks at any speed:** see "For hand".
- A lifter that is told to come home while it waits for a request in its bay ends that flight, as a route.
- The comments line "Hurry up" (on its way) needs the aircraft, not `AskNow`: `CraftView.Task` and the place.

## For DEV_NOTES
- **What troubles a squad** is in one place, `_askWatch`, once a second on one thread: use it before counting bugs round a squad again.
- `GuessCall` is there twice: `GuessCall(Side, ..)` in `BattleSim.V032.cs` is what a guest's question comes to, and it has a gate of its own. A new kind of question needs a line in both.
- A dragged line for more Sparrows than have that load is cut short from its START (`PlanStrike`): look at `CallGuess.Sparrows` and lay it again.
- A strike's `Task` changes at once, other tracks' marks only at their next step: in an order, look at `Task`, not at the mark.
- `RoomFor` is 0 for coal at a hangar (coal is a shared good). A hangar's own room: `HangarRoom` less what it has.
- To end a supply route after one flight set `TripSlot.Ends` once its lifter is in the air; on the ground use `RouteStops`.
- An aircraft you send off yourself needs its Task at once after `SendsOut`, or the hangar pulls it back in (`BaysGiven`), and a `...Stays` hook for when it can't leave.
- `AskCache` drops a question whose `Group` isn't one of the guest's groups: put any other Number in `What`.
