# v0310-hangar (issue 77)

Plan 20, 4.5 to 4.8. **Finished: both halves and the fixes after the review.** Code in `War/`: `BattleSim.War.Hangar.cs` (the building), `...HangarBays.cs` (bays, making, the way in), `...HangarLoads.cs` (loading, mending, the labourers, fire), `...StripQueue.cs` (the way out, who goes
first), `...HangarMind.cs` (where the computer puts one).
**Hidden:** airstrip and hangar have `canBuild` false, the five research rows have `hidden` true. The game plays as before. **Built and read, never run.**

## What works
- **Placing:** `Build` near a strip's long side: the rules move it to the nearest piece and side. `CanBuild` answers with that place (`SnapX`, `SnapZ`, `SnapYaw`), also when it says no. Wall to wall, one to a piece, either side.
- **Its ground:** the lane is laid from the home end without a gap, then apron and floor, one Level operation in the strip's plane. The strip's menders fill its holes.
- **Walls:** four blocks from the model; the bays are open in front.
- **Store:** 120 shells, 80 coal, 24 rockets, filled by carriers from behind.
- **Made there:** `sparrow`, `billygoat`, `lifter_mach_1` (queue, repeat, taking back). A paid one holds an empty bay. New ones are empty: they are coaled and loaded first.
- **The way in:** off the plate, along the lane, onto the apron, drawn in backwards. Without a bay: the first free one.
  A hole in the lane before it, also one that opens while it rolls: it makes room (below), and goes on when it is filled. While a strip is made longer at its home end the old lane stays in use.
- **Stranded at another strip** (its own was cut when it came home) with no bay free there: it waits on the shoulder, its crew patch it to 60 %, and when its own strip has its run again it flies over, after everybody else.
  What is too heavy for that strip stays behind. One with no bay at all takes a free one at another strip in the same way.
- **Work in a bay**, one piece at a time, each paid from the store when it begins: mended (15 health a second, engines lit again), coal, clinker boxes, the cannon's belts, the load. **The two bays never wait for each other.**
  With fewer labourers slower, with none nothing is done. What can't be paid is passed over and the rest goes on; the bay then says "No shells", "No coal", "No rockets", "Not enough iron", "No labourers" or "On fire".
- **The clock of a piece of work waits for its men** (v0310-trolley, below).
- **The load:** the one the player fixed; else one a strike asked for; else what hangs there; else the one of the mix there is too little of (`craftLoads` `mix`: bombs 3, small 2, rockets 2, fire 1, smoke 1). The crew never hang the big bomb by themselves.
  A load taken off goes back to the store.
- **Short strip:** one pass under the wings and no big bomb. A strip hit so that 420 m are left: the crew take one pass off. With nothing open at all they leave it as it is until the strip is mended.
- **A Billygoat:** 30 shells fill its gun, then its 12 rockets. A Lifter Mach 1: coal and boxes.
- **The way out** (`SendsOut`): bay, apron, lane, onto the plate at the link, turned, run. The next rolls onto the plate as soon as the one before has begun its run, so they start 8 s apart. One that rises straight up leaves from the apron, strip or no strip.
- **Who goes first:** coming in hurt or out of coal; coming in after 60 s of waiting; leaving for an order of the player's; coming in; leaving for anything else. Lane and link take only one way at a time: nobody leaves its apron while one comes in, nobody
  lands while one is on the lane. One still far out goes round again when the order lets another before it.
- **One ready Sparrow waits beside the strip's head** (plan 3.3), where no lane lies or will lie, nose to the strip, at the nearest metre its run can begin where the ground is level and nothing stands or lies. No such place: it stays in its bay. It goes in when something is to be done to it, when the strip is cut, or when our side
  sees Bomber bugs within 1,500 m.
- **No strip to come home to:** it circles. 180 s: out of coal, it goes first. 60 s later it comes down on the longest whole run if that is half of what it needs (holes after it hurt it), else beside the strip: lost. With a load too heavy for what is whole, it
  drops it, unarmed. The others take the apron of a hangar where nobody lives, or the ground by the ship, and stay there until their own apron is free.
- **Fire:** a full coal store makes it burn twice as fast; the coal burns away; what stands inside loses 30 health a second. Loading stops. Only fire that reaches the store at the back lights it, so a burning aircraft doesn't burn the one in the next bay.
- **Taking down a strip** is refused while a hangar stands beside it, or a Sparrow stands at it or comes home to it: it could never leave again.
- **It falls:** what is inside is hurt (1,200), what is out lives and looks for a bay. Its slot is free at once. Deconstruct is refused with an aircraft in it, on its way in, or being made.
- **A wreck** on lane, apron or floor is marked for the labourers; nobody rolls into it, and that bay is not free.
- **One that set down hit in the field** is patched by its own crew (5 health a second, to 60 %), then flies home.
- **The labourers work:** two at the winch while one is drawn in; a trolley pushed from the store; two men hanging a bomb together; mending. Their job says "Loading an aircraft" or "Mending".
- **Research** (last rows of `makes`): `flying`, `lifters`, `gunships`, `heavy_bombs`, `ground_crews`. Airstrip and hangar need `flying`. Loads have `needs` of their own. The computer's lists have the five and two hangars; it puts one at the piece nearest the home end.

## The clock waits for the men (v0310-trolley, built and read, never run)
A piece of work used to begin when it was chosen, while its man still walked up to 9 s: trolleys rolled to him by themselves, the first hooks filled before he was there.
- **It goes on only while its men are where it is done:** the one who leads at the store, then with the trolley in his hands, then at each hook; where two lift, both. Mending is as it was.
- **Who works where is kept** (`Hand0` leads, `Hand1` lifts with him, `Hand2` helps). They go straight from one piece to the next. Each bay that is worked on has one to lead before anybody goes to the winch or helps.
- **The rules know where each trolley stands** (`Cart0` to `Cart3`). Who needs one that was left somewhere goes there first and draws it back to the store.
- **It never waits for ever:** one who can't get there is replaced at once, others are sent at half of `strip.json` `hangar.waits` (50 s, settings 30 to 180), and at the whole of it the work goes on without them, as before. The wait begins anew only
  after a man has really done some of it. One labourer for two bays: the second bay waits those 50 s once, then goes on at his third of the speed.
- **The seconds told** (`ReadyIn`, so also `HangsFor`, a strike's guess and the bay's own) go through the rest of the work with its walks, from where the man is now. `LeavesIn` has no labourer in it and stays. They rise once if nobody comes.

| From nothing, three labourers, seconds | Before | Now, about |
|---|---|---|
| Sparrow: coal, 2 boxes, 3 belts, 2 passes of bombs | 123 | 165 |
| The same with the big bomb | 97 | 126 |
| One pass hung | 26 | 35 |
| Billygoat: coal, 4 boxes, gun and pods | 97 | 122 |
| Lifter Mach 1: coal, 4 boxes | 35 | 37 |

Worked out from the places and paces, not timed in the game. So nobody gives up for it: `strike.hangs` 240 to 360, `strike.loads` 600 to 900, `asks.leaves` 90 to 130, the computer's `strikeSoon` 120 to 180. Keep up has no limit of its own.
The old times had the walk in them, so the work alone is shorter now: `loadTime` 25 to 14, `beltTime` 15 to 7, `coalTime` 10 to 5, `clinkerTime` 5 to 3 (with those left as they were a full load took 220 s). The owner can set them.
Beside it: a strike that asks for another load no longer begins taking the old one off anew. **Left:** the tile's seconds for a strike stop at 254.

## For the tracks that come after
- **strike, cover, lift, asks: `SendsOut(k, x, z, called)`** is the only way off the ground from a bay. It needs coal, its engines and 60 % health; look at `Load`, `Passes` and `Belts` yourself. False: it can't. Give it its Task too. `CraftStays(k, why)` (a hook to fill, one
  implementation, strike's file) says it could not leave after all; its Task is emptied right after. `called` false: lets all others before it (Keep up).
- **Take passes:** `Belts` (cannon) and `Passes` (under the wings) go down by one a pass; with the last one set `Load` to `Crew`. A Billygoat's `Rounds` and `Rockets` are cover's to take. `LoadOpen(load)`, `PassesFor(c, load)`, `CannonPasses`.
- **strike:** ready is `BayState.Ready` (also the one beside the strip: take it first). `LeavesIn(k)`: seconds to lift-off; `ReadyIn(k, load)`: seconds of loading; `HangsFor(load, begin, out k)`: "Hanging fire bombs, 25 s", and begins it. It counts the one beside the strip too, with its way back to its bay in the seconds.
- **asks (Keep up):** its coal, 4 a minute, comes from the store with `GoodsMove(hangar, (0, coal, 0, 0), 1)`; ask `ShortOf` first. Ready ones leaving when Bomber bugs come is yours; the one beside the strip goes into its bay then.
- **All:** an aircraft that stands outside with Task None goes in by itself within a second. Before you give one your own way over the ground set `Goes` to Nowhere. A flight takes all its coal at lift-off (`OffGround`).
- **lift:** it may rise again in the field without coal; only leaving home asks for it. The crew patch a hurt one there.
- **picture:** `BayNow.Job` and `Part` say what is done. Trolley: before the man while his act is PushTrolley, then where he left it. In the hangar's frame, bay at x = -7.3 or 7.3, s its outer side, v the aircraft's middle (2.5, 3.35, 0.88): his feet end at
  wing load (x - s 2.75, v - 5.6); big bomb (x, v - 5.5), its trolley then goes under the bay by `Part` 0.45 on; belts (x - s 2.2, v + 3.6); coal (x + s 1.6, v - 4.4). Winch: two men behind it; it turns while the aircraft's Speed is over 0 in its bay.
  Don't draw `PlaceView.Holds` beside a hangar. Newest model places: art-field's `build_hangar.py`; carriers still tip on the ground behind the bank, not from the stair (`fillWay` in `hangar.place`: foot 5.3, head 10.9, tips at 11.6, 3.95 m up).
- **hand:** set `canBuild`, page and slot of `airstrip` and `hangar`, and **take `"hidden": true` out of the five research rows**. The ghost could show 5 s more for each piece from the home end. Words for a bay: `Why`. Deconstruct on a held hangar marks nothing: say "Aircraft inside"; on a held strip too: a hangar or a Sparrow is there.
- **Spectate:** `humansKnow` needs `flying` (and `gunships`, `lifters`).
- **bugs and minds:** the strip, what the computer makes there (its `makes` list knows only the ship) and how it flies are yours.
- **icons:** `flying`, `lifters`, `gunships`, `heavy_bombs`, `ground_crews`.

## Report lines (files of others)
- Second half: `CraftSlots.cs` (end of `CraftSlot` and `BaySlot`, `BayWait`). `WarView.cs`: `BayJob`, `BayNow.Job` and `Part`. `View.cs`: `BodyJob.LoadingAircraft`. `V0310Data.cs`, `craft.json`, `strip.json`, `war.json`, `settings.json`, `interface.json`: numbers, rows,
  words (`craft.mend` can no longer be set to 0). `Craft.cs`: `HomeStep` (waiting, out of coal, too heavy). `CraftFly.cs`: one pass counts as light; coal and waiting at lift-off and landing. `CraftDown.cs`: `Passes`. `Burning.cs`: what lights a hangar. `Haul.cs`, `HandJobs.cs`: a
  labourer anywhere in the hangar counts as there; his work. `WarData.cs`, `View.cs` of the war, `Build.cs`, `Research.cs`, `HumanMind.cs`: `hidden`. `HumanPlan.cs`: the place. `docs/ONLINE.md` 16. Protocol stays 9.
- After the review: `AirstripAsk.cs` (`StripHeld`), `AirstripPlace.cs` (`StripUnder`: the lane a hangar's outline still needs is kept free), `Craft.cs` (`AnyStrip`: not one that is coming down), `CraftSlots.cs` (`Over`), `settings.json`, `docs/ONLINE.md` 16 (one line).
- First half: `WarView.cs`, `CraftSlots.cs`, `Airstrip*.cs`, `Craft.cs`, `CraftFly.cs`, `War.cs`, `Husks.cs`, `Build.cs`, `View.cs`, `Haul.cs`, `Supply.cs`, `Influence.cs`, `V0310Data.cs`, `strip.json`, `war.json`, `settings.json`.
- Places from the model are constants in the code, not settings: they go with the model.

## Chosen here
- Clinker boxes cost nothing (it is our own ash). Mending costs labour only.
- A landing holds the strip from when it is booked, about 40 s before it touches: the two would meet head on. So landings cost the strip more than the plan's 20 s.
- One stuck on the lane, before the strip or before its taken apron for 60 s goes back in. The time another has its turn on the strip isn't counted, so a long line is not given up.
- One stranded at another strip flies over with the coal it has left: no coal is asked for.
- `strip.airstrip.piece` can be set from 30 m (was 10): a hangar is 30 m wide.
- At most three labourers work at a bay; with a larger crew the rest stand ready, and all count for the speed.
- If the pieces by the lane are broken but enough is whole further out, it rolls past the hole to get there. No harm is done to it at that pace.

## After the review of the whole release
New file `BattleSim.War.CraftRoom.cs`: one measure (the hull, `long` and the new `wide` of `craft.json`, turned as it stands) for every question of room on the ground.
| Fault | Now |
|---|---|
| A wreck beyond the parking place, or an aircraft parked beside a lane, shut the strip for ever | A place is taken only if the way to it is free by the test that stops aircraft (`RollShut`). Nobody parks beside a lane or within 8 m of its end: a lane-free shoulder, past the strip's end, and only if there is nothing else beside a lane |
| Along, Cross, Lane, Aside had no end | `craft.before` seconds of standing still in all, then it makes room and tries again as long after (`GivesUpIn`). A crossing that is blocked is moved to another metre (`CrossesAt`) |
| Sparrows drove through each other's noses on the lane; a parked Lifter Mach 1 shut it | The whole hull counts. One that can rise does so instead of parking |
| One told to stay on the lane blocked those behind it | It makes room at once if others are on their way out; nobody enters a lane one stands in |
| A wreck on the waiting place: a minute's jam again and again | That place is refused, and wrecks on both shoulders are marked for the labourers |
| It waited inside a building or half on the bank | See "One ready Sparrow" above |
| Set down or landed on strips, walls, wrecks, parked aircraft, trees, in lakes; into what stands before the ship | `OpenSpot` and `PadFree` ask for all of it. After `craft.hold` seconds over the ship any dry free ground will do |
| A lifter of one strip standing on another's plate stayed there | What it is in the way of is found by where it stands (`BlocksWhich`) |
| People who stood on the plate stopped every Sparrow, and it said "Strip in use" | Soldiers, Engineers, medics and driven vehicles leave it while the lamps are red and go back after. Who stays (wounded, a truck without a driver) for the lamps' whole time: "People on the strip", also as the reason no strike can be sent |
| Things were built on standing aircraft, and one hung over a new hole | "In the way"; and it stands on the ground as it is now, looked at once a second |
| A load asked for once stayed on a called-off Sparrow's bay (`BaySlot.Want`) | `StaysHere` empties it |
| An aircraft that lived through its hangar's fall kept the next one from being drawn there | On the apron it doesn't count. Off the old floor it goes by itself within seconds (`OnOldFloor`): a Billygoat or Lifter Mach 1 that is fit flies to the ship, any other rolls straight out onto the old apron, and takes a bay when the new hangar stands. Nothing sets down on such ground |
| "People on the strip" stayed on after those who wouldn't leave were gone | `craft.before` seconds after the lamps went off it is tried again |
| An aircraft in its bay just past another strip's end kept every Sparrow of that strip in | One in its bay is in nobody's way (`MayLane`) |

**Others' files:** `Men.cs` and `Rides.cs` (one line each: leaving the plate), `Craft.cs` (`HomeStep`: `CraftPad` may have sent it down already; a word), `CraftStrike.cs` (`StrikeCount`, `StripWhy`), `WarView.cs` (`CraftWhy.StripPeople`, at the end), `AirBook.cs`, `V0310Data.cs`, `craft.json`, `settings.json` (`wide`).
**Left:** one out of coal still comes down after four minutes whoever lies on the plate, and rolls through him.

## The review's findings
All 14 were real (two were one fault) and are fixed, as above. Left as they are, on purpose: a landing holds the strip from its booking; with a lane on both sides nobody waits beside the head.

## Checked
Release build: 0 errors, 18 warnings, as main. Number check: the same 266 old faults, none about this. Save check: the one old fault (`s_postsFull`). **Not run:** tests and the game. Old saves of the war are refused only if a named list changed: ours grew at their ends.
**Cost a tick:** 32 slots, 64 aircraft while one is on its way. Once a second: each hangar looks through the labourers, each bay at 64 aircraft and 64 bays while a load is chosen, wrecks only if there are any. Nothing is allocated.

## Every new array, and the line that clears it
One new array (`_stripStays`). New fields in slots that are cleared whole:

| What | Kept by | Cleared by |
|---|---|---|
| `HangarSlot` `Strip`, `At`, `X`, `Z`, `Yaw`, `Earth`, `Levelled` | hangar slot | `FreeHangar`: `TakeHangar`, `HangarFell`, `StepHangars` when its building is gone |
| `BaySlot`, all of it (also `Job`, `Done`, `Time`, `Paid`, `Hangs`, `Want`, `Wait`) | bay 2k, 2k + 1 | `FreeHangar`; `BayLeft`, all but its trolleys: `FreeCraft` (its aircraft is lost), `LoseBay` (what was paid goes back first), `GiveBay` |
| `BaySlot` work in hand | bay | `JobStops`: it leaves, the hangar burns or is doomed, the load changes; `BayWorks` when done |
| `BaySlot.Hand0` to `Hand2`, `Holds` | bay, names a labourer's place | `SeatsKept` each second (gone, or can't get there); `HandsPlaced` when the bay isn't worked on; `BayLeft` |
| `BaySlot.Late`, `Sent` | bay | `WorkGoes` when the work goes on; `JobBegins` when nothing is left; `JobStops`; `BayLeft` |
| `BaySlot.Cart0` to `Cart3` | bay, not its aircraft | 0 when the trolley is at the store again; `FreeHangar`. `BayLeft` keeps them |
| `BaySlot.Want` | bay | `BayWorks` once it flies; `CraftFixLoad`; `StaysHere`, when no line waits for it any more |
| `CraftSlot.Hangar`, `Bay` | aircraft | `FreeHangar`, `LoseBay`, `FreeCraft` |
| `CraftSlot.Goes` | aircraft | `StopsHere`, `StaysHere`, `CraftCame`, at its run; `FreeCraft` |
| `CraftSlot.Passes`, `Belts`, `Rounds`, `Rockets` | aircraft | who fires; `CraftHurt`, `LoadTooHeavy` (`Passes`); `FreeCraft` |
| `CraftSlot.Coal`, `Called`, `Beside`, `Held` | aircraft | `OffGround`; `StaysHere`; `Stopped`, `SendsOut`, `LeavesBay` (`Held`); `FreeCraft` |
| `CraftSlot.Over` | aircraft | `BaysGiven` in its first second in the air; `SendsOut`, `StaysHere`; `FreeCraft` |
| `CraftSlot.OutSince`, `RunX`, `RunZ`, `RunBack` | aircraft | written before each use; `FreeCraft` |
| `CraftSlot.InAgain` | aircraft | a tick: over by itself; `FreeCraft` |
| `_stripStays` | strip slot | `StripClears`; `StripStays` when nobody is on the plate |
| `StripSlot.Rolls` and its times | strip, names an aircraft | `StripLeft` through `LetStripGo`: lift-off, `StaysHere`, stopped, lost |
| a labourer's place and work (`Task.Other` from `HangarWork` on) | body | his next Task: `Unwork`, `Toward`, `HandSent`; read only while he works at a hangar (`WorksAt`) |
| a paid make | building | as before |
| its blocks in the Footing (`HangarKeys`) | building slot | `Wreck` and `RuinEnds` through `StandBlock` |

`HangarClears` is not implemented: there is nothing for it to clear.

## For DEV_NOTES
- A building that isn't one box: `StandBlock` (`Hangar.cs`). Every block but the first stands by a key of its own, with the building's place as owner.
- A lane is not always whole from piece 0: after `StripShift` its low bits are empty until that ground is levelled. Ask `LaneRound`, never count from the home end.
- An aircraft at nought health stays in the list until `StepCraft`, which runs after `StepHangars`: look at `Hp` before you give it anything.
- A building that snaps: answer `CanBuild` with `Snapped` and the spot, and move the order in `GiveWar` (`HangarSnapped`).
- `StepCraft` writes `Was` from where an aircraft is, after `StepHangars`: move an aircraft only inside `FlyCraft` (a `CraftAim` of its own), or the picture shows it jumping.
- A make that needs a place at its building: `WhyNot(make, building)`. Without a building it gives only the general reasons.
- `CraftCame` is called after every landing, out in the field too.
- An aircraft leaves with `SendsOut`, never with `RollCraft` straight: the lane is one way at a time, and who goes first is asked there.
- `Laden` is "something hangs under it"; `Heavy` is "it needs the long run".
- A row of `makes` with `"hidden": true` can't be made, learnt or seen by anybody (`MakeInfo.Side` Nobody); its place in the list stays, as orders name makes by place.
- A labourer who should do something special at his works: `HandSent` puts place, way and act in his Task; no list by body is needed. Two who must move together get their code in the same second.
