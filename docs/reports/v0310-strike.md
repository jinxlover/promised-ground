# v0310-strike (issue 78)

A Sparrow flies the line the player drew. Plan 20, sections 2.1, 3, 5.1 and 9. Code in `War/`: `Overhead.cs` (the calls, shared with the ship's), `CraftStrike.cs` (the line: who flies it, how, when), `CraftLoads.cs` (the pass and what falls).
**Finished: built, read through by a second builder, then reviewed and put right** (both below). **Never run.** First numbers only.

## What works
- **One click, one pass each.** `StrikeGiven` is the only place where a Sparrow is told to strike, and only a `Call` comes to it. Nothing flies again by itself. One with a load left goes home with it, and flies the next line if the player draws one while it is in the air.
- **The line:** a drag gives one Sparrow for each 80 m, up to four and up to what is ready, in whole parts of 80 m from where the drag began. A click gives one; the line lies over the click and the crew choose the way: along the most bugs, not over ours, room on the map,
  not through a known Rocket bug's ring, shortest for who comes.
- **The load:** the player's, or the crew's. Ours within 16 m: cannon. Armoured bug or Rocket bug: rockets. Building or hole: bombs. Bugs among trees: fire. Twenty or more, 14 m wide: small bombs. Else bombs. Of what would do, the first that is ready, else the first that can be
  hung. Never smoke, the big bomb or the ship.
- **Nothing ready with that load:** it is hung (`HangsFor`), and the Sparrow leaves by itself when that is done. The seconds count it.
- **The tile:** the row shows from the first Sparrow on and stays. How many are ready with each load, the seconds until one is, why none: counted twice a second.
- **Why not:** "Nobody sees it", "No Sparrow ready", "No shells", "No coal", "No rockets", "No labourers", "Not enough iron", "On fire", "Strip cut", "Strip too short", "Ends blocked", "No strip", "Bugs on the strip", "Needs Research", "Too many calls", "Off the map", "Too near the edge" (600 m before the line must be on the map).
- **What can't be done is refused at the click,** not begun and dropped later: a load is offered as "hanging" only if it can be hung and the Sparrow could leave with it then (`Grounded`: its strip, its labourers, its coal, the load's goods).
- **Called off after that: the Sparrow says why over the line:** "Strip cut", "Strip in use" (its turn didn't come in 2 minutes), "Bugs on the strip", "No labourers", "No shells", "No coal", "No rockets", "Not enough iron", "On fire", "No load" (its hangar fell, or you fixed another load), "Couldn't line up" (round three times, or too late for the smoke).
- **From the ship:** load 8 is handed on to the Bombing row: its own 300 s, its own price, its own limit of 4. Lines of Sparrows have a limit of 8 and no wait.
- **In time:** the man who sees the place watches with his head down until the first Sparrow is about 16 s off, then stands and points (3 s), the canister falls (2.5 s), the smoke stands, and nothing bursts before it has stood 8 s. Killed: the next who sees it. A Sparrow that is too early circles.
- **Nobody sees it any more** for 18 s, or it can't be pointed out within 60 s: called off, "Nobody could see it".
- **Bugs gone:** bugs stood there when it was drawn and nothing of theirs is there now: home, "Bugs gone", the load still on. The crew look for themselves: a place our men lost sight of isn't empty. Not for smoke and fire.
- **The pass:** 70 m/s, 45 m up, cannon and rockets 25 m. Off the line, or before the smoke has stood: round again, three times at most. Those of one line keep 3 s apart.
- **Every bomb leaves the aircraft when its turn comes:** one that is lost first takes the rest with it.

| Load | What falls |
|---|---|
| Cannon | 24 rounds a second on a strip 6 m wide, about 27 in a pass. No holes |
| Bombs, small bombs | evenly along the line; bombs dig holes and burn the ground round them, small bombs scatter over 30 m |
| Fire bombs, smoke | four fires of 10 m for 40 s, ours burn too; six clouds for 30 s |
| Rockets | all at the greatest armoured bug within 40 m of the line that our side or the crew can see; it is dead: the next one; there is none: the line |
| Big bomb | one, on the click (a drag gives only the way). It buries itself and goes off 2.5 s later |

- **The bugs:** they run out of the line from the smoke on, as for the ship's calls. A household that is bombed counts as shelled. Their dead on the line are burnt to ash after bombs, fire and the big bomb; cannon, rockets and smoke leave them to the carriers.
- **Ours:** they run clear from the smoke on (not from smoke bombs). Against a headquarters an aircraft does a fifth.
- **A Rocket bug the player knows of:** a click within 60 m of its mark lays the line over it, the crew take rockets. No man has to see it. It walks 80 m after each missile, so **the line goes with it** until the run begins, as our side sees or hears it anew;
  never so that more of ours are in danger. Smoke that stood already and lies 25 m off: pointed out again, with its full 8 s. Its mark gone and nothing there: "Bugs gone".
- **Darts:** while it breaks away it lets nothing go. Shaken off with a box left: round once more, from another side if the way was the crew's own choice (a plain click); a way the player drew stays. It goes on from the bomb it had come to. Half a belt of cannon is a belt gone.
- **Come home** on a Sparrow that is still on the ground for a line: it isn't sent. One that rolls already can't stop: it lets the line go at once, takes off and comes round to land.
- **The bugs' player** sees the line from the smoke on, always as a line of plain bombs.

## Chosen here
- A second pass needs a second click: the owner's words are "never repeated". The plan's "home when its load is spent" is kept by the next click, in the air or from the bay.
- The run in is flown ahead in sums before it begins (`LinesUp`, every 0.2 s in the air), so a Sparrow turns in as soon as it would come onto the line. Summed on paper with `craft.json`'s numbers: from a circle round the start of its run it always finds a way in with 600 m of room.
- A click with smoke: the wall stands across the way to the bugs our men see within 250 m.
- Rockets' width is the 80 m they search, so a map click is refused with ours anywhere in it.
- First numbers of mine: `craftLoads` `vsBuildings` (cannon 0.5, bombs 1.5, small 0.5, fire 0.5, smoke 0, rockets 2, big 2), cannon `kg` 0.2. How a pass is flown, the waits and the crew's own choice are `craft.json` `strike`.

## For the tracks that come after: the hooks
One implementation each, in your own file. A Cover or a Lift never gets a place in `_calls`.

| Hook | When |
|---|---|
| `CoverGuess`, `LiftGuess(in Told o, CallData r, ref CallGuess g)` | `GuessCall`, before the limit, the man who points and the smoke. Fill `g` whole |
| `CoverGiven`, `LiftGiven(in Told o, CallData r, ref string why)` | the order. `why`: the words of a refusal, "" when taken. Call `TakeBack(o.Group)` yourself |
| `CoverWhy`, `LiftWhy(ref string why)` | the tile's why not, asked each frame. `needs` of the row is looked at before it |
| `CoverStays`, `LiftStays`, `KeptStays(int k, CraftWhy why)` | `CraftStays` is strike's: it hands on who wasn't a strike's. Look at the aircraft's Task; it is emptied right after |

- **cover:** `CraftRound(k, muzzle, x, z, by)` is one round of the 30 mm, with its Shot; `CraftRocketAway(k, from, at, by)` one rocket. Take `Rounds` and `Rockets` yourself. `by` is a body's place, **-1 when nobody pointed**, never the aircraft's Number. With -1 the bugs are stung and it counts as ours, but they learn nobody's place from it.
- **Rows `cover` and `lift`** go after `strike` at the end of `calls`. A number in a row needs a `who` for it in `settings.json`; a row without numbers needs nothing.
- **asks:** a request sent is `CallOrder` with the Strike row, its line and its load. Look at `GuessCall(...).Ours` yourself: a strike with ours inside is refused by the window, not by the rules. A Sparrow with Task KeptUp is taken for a line by itself (`CanFly`); it goes home after it, not back to its circle.
- **bugs and minds:** `HumanCraftCall` gives a `Call` of the Strike row, `Dir` 0. The computer goes on using the ship's run from the Bombing row meanwhile.
- **picture:** the big bomb is in the ground 2.5 s without being in `CopyRounds`: only a small hole shows. After one of two passes the hooks are drawn empty until it stands at home: the view says the load, not the passes. `Doors` opens for the big bomb.
- **sound:** Shot What 22 (30 mm, one each round, as the Sky gun's), Blast What 23 to 28, clouds of What 26 as a smoke shell's. `PlaySound` still ends a rocket on What 10 only.
- **hand:** the words above are what the rules answer. `AirBook.ForNothing` knows the new reasons (a change of mine in your file: below). `CraftView.Call` is set from the click on, also while the load is being hung (Task is still None then). A line over a Rocket bug, and a click's line after a dart, can move under the same Serial: draw it from `CallNow` each frame, as now.
- `CraftWhy.OursThere` is given by nobody here: the rules let the player bomb his own. It is for a request that is sent (asks).
- **icons:** `call.strike` and the `load.` pictures came with the aircraft's art (#121) and are on the sheet.

## Report lines (files of others)
- `WarView.cs`, `Orders.cs`, `View.cs`: nothing. `V0310Data.cs`, `craft.json`, `settings.json`: `vsBuildings`, the cannon's kg. `war.json`: the row `strike`, last of `calls`.
- `SelfCare.cs`: our men don't run from a falling smoke can (one name in a list). `Fight.cs`: a bombed household counts as shelled. `Rockets.cs`: Kind 2, an aircraft's. `Build.cs` (`BlastWalls`): `OnHeart`. `Craft.cs`: come home before it left. `CraftFly.cs`: one line, `StrikeFlies`. `HangarLoads.cs`: `HangsFor` leaves alone who is kept for a line.
- After the review. `WarView.cs`: twelve values at the end of `CraftWhy` (13 to 24); `Craft.cs`: their words. **Cover and lift, if you add values too: after these.** `Play/AirBook.cs` (hand): those reasons stand over the line; "Strip cut" and
  "No strip" only from one on the ground, as in the air they say why it isn't down yet. `Sight.cs` (`Hides`): a Shot or Blast whose Body is an aircraft's Number is hidden from the bugs where none of them watches. `Fires.cs`: `LeaveFire(..., ours)`, `Blaze.Ours`.
  `CraftDown.cs` (`Nobodys`), `Mourner.cs` (`FarKilled`), `Rockets.cs`: rounds no man pointed out. `StripQueue.cs`: `LeavesIn` also takes an aircraft as it will be. `HangarLoads.cs`: `HangsFor` asks `Grounded`.
- `docs/ONLINE.md` 16, `docs/CONTROLS.md` 1n (one row). Protocol stays 9.

## Every new array, and the line that clears it
| What | Kept by | Cleared by |
|---|---|---|
| `_strike` (64), a `StrikeSlot` each | aircraft slot | `StrikeClears`, Craft: `= default`, from `FreeCraft` (lost, and before the place is used again). Before that by itself: `StepStrikes` (down, home, its line over, its pass flown), `LeavesLine`, `GivenUp`, `CraftStays`, `StrikeCalledOff` |
| `StrikeSlot.Call` | names a line by its Serial, never used again | a line that is gone isn't found (`LineAt`): as above. -1: told home while it rolled; no line has that, so `StepStrikes` sends it home in its first second in the air |
| `CraftSlot.Call`, `TaskX` to `TaskToZ`, set while its load is hung (`ShowsLine`) | aircraft slot | `GivenUp`, `StaysHere`, `HomeCraft` (`NoTask`), `FreeCraft` |
| `BaySlot.Want`, set by a click | bay | `GivenUp` when the line is over first; else as before: when it flies |
| `StrikeSlot.Target1` | names a bug by its Id + 1 | looked up with `SlotOf` at each rocket; dead or gone: chosen anew |
| `_calls` (16, was 8) and its new fields | a place in the list of calls | `StrikeStage`: `= default` when it is over; `StrikeGiven` writes it whole. `Marker` and `By` are bodies' places, asked again each tick by `StillSignals` as before |
| `CallSlot.CrewWay`, `Bug` (a Rocket bug's Id, never used again) | a place in the list of calls | with the rest of `_calls`; looked up among the marks each time (`Follows`) |
| `_callSeen` (16) | the same place | -1 when a man begins to point |
| `_stripBugs` (a bit a strip), `_noHands` (a bit a hangar) | strip slot, hangar slot | worked out afresh twice a second; `StrikeClears`, Strip and Hangar |
| `_unpointed`, `_fromCraft` | one burst | `CraftBurst`, right after it |
| `Blaze.Ours` | a fire | the whole struct is written when it is lit |
| `_strikeReady`, `_strikeHangs`, `_strikeNone` | nothing | worked out afresh twice a second |
| `_sparrowHad` | nothing: the war | never: the tile stays |
| `Flying.Craft`, `RocketFlight.Id` (Kind 2) | round, rocket: an aircraft's Number, never used again | the whole struct is written at each launch |

## Checked
Release build, whole: 0 errors, the 18 old warnings. Number check: the same 266 old faults. Save check: the one old fault (`s_postsFull`). **Not run:** tests, the game, saving in mid-pass, anything online.
**Garbage:** none made in a tick or a guess, by reading.
**Cost a tick:** nothing without a Sparrow but a look through 64 places. Each line on its way: the seconds of each of its Sparrows. Twice a second: each Sparrow asked for eight loads. A guess walks all bodies four times at most (it was twice).

## The second look
Every file read against the plan, the issue and its comments. Found and put right:
1. Our men losing sight of the line after the smoke stood sent the Sparrow home with "Bugs gone" while the bugs stood there.
2. A line over a Rocket bug stayed where its mark had been; the bug moves 80 m after its first missile, the rockets look 40 m round. Now it goes along.
3. After a dart it came round from the same side (plan 6.4: another side).
4. Lost in the middle of its pass, its wreck went up with bombs it had already dropped.
5. The crew's choice with nothing to be had said "Needs Research" where "No Sparrow ready" or "No shells" was the reason.
6. Our men ran from falling smoke cans.
7. A clicked wall of smoke could stand along the way to the bugs, hiding nobody.
8. The seconds on a line under way could fall below what the smoke still needs.
9. A load that took over 240 s to hang (few labourers) was given up while they worked on it; now 600 s.

Summed on paper once more with `craft.json`'s numbers: from every side, with 600 m, 900 m and full room, cannon, rockets and bombs, a Sparrow 700 m from the start of its run always finds its way onto the line, in 20 to 32 s.

## The review
Every finding was looked up in the code; all were real (two named the same fault). Put right:
1. **Nobody pointed** (a known Rocket bug): its bombs went by body 0, so the Hive learnt where the first man of the list stood, a false reach that is never forgotten, and he got the kills. Now `By` is -1: the household is stung, the "sky" lesson still counts, and nobody is given away or rewarded.
2. A person playing the bugs was told of each cannon round and rocket of a Sparrow where no bug watched. The same would have held for its fires: they name a man now.
3. A Sparrow on its apron whose turn never came kept its line for minutes and flew it late. 2 minutes now; and once others have bombed, nobody comes more than 20 s after the smoke is gone.
4. "Strip cut", "Bugs on the strip", "No labourers", "No coal" were accepted and dropped later. Refused now. The seconds of a Sparrow that must lose a pass first (a strip cut to a short one) said 600 more than it takes.
5. Dropped on the ground or after three tries: a reason each, over the line.
6. After a dart the line could turn onto other ground with the old smoke's 8 s long over. They begin again; smoke that stands over 25 m aside is laid again.
7. Come home on one that rolls was lost.

Found on the way: a line that had begun stayed on the map, and kept our men off it, for as long as a Sparrow that then never came would have taken (`CallSlot.Falls`: the last burst); a bay went on wanting a load whose line was over; a load being hung from the last goods in the store counted as "can't be had".
Not done as proposed: the reason isn't kept on the line, as nothing reads it there; the window takes it from the aircraft (`CraftView.Why`), which says it from the click on.

## Left
Nothing of the issue is knowingly missing. **None of it has been run:** the flight, the timing, a save in mid-pass and online play are unproven.
- A line has one load. With mixed loads ready and the crew choosing, only those with that load come: the ghost shows how many.
- `CraftView.Why` gives Wait before Why. At great speed the window may look only after the aircraft has begun to wait for the strip: then no reason stands over the line, only "Called off".
- Merge with cover and lift: rows of `calls`, the one line each in `CraftFly.cs`, the three `...Stays` hooks, the end of `CraftWhy`.

## After the whole-release review
All eight faults it found here are mended, each at its cause. **Not run.**
1. **Who pointed a line out** was kept by his place in the list, and nobody told it when he moved. Lines, what falls, rockets and fires now go with him to his new place, and with the place freed nobody pointed (`PointerMoves`, from
   `StrikeClears`). `Stung` learns nothing from a place that is empty. So the Hive no longer notes a man in the middle of the map.
2. **A fire put out by a missile** is told to the picture and the sound (`Happening.PutOut`, Other -3 of a Fire): the flames die down in 3 s, the crackle ends. Only where the viewer watches.
3. **Clinker** goes on with the aircraft's own speed. It fell straight down: the way flown was read before the aircraft had flown that tick.
4. **Bugs burnt by fire bombs** count as killed from the air, so the Hive learns it was bombed.
5. A Rocket bug that boils over as it dies is hidden from us where nobody of ours watches.
6. A burst that does buildings no harm leaves them alone (`BlastWalls`): a missile beside a half ruined building set it alight.
7. Fire bombs do a fifth to the Hive's headquarters, as bombs do, and their own `vsBuildings` (0.5) counts now. It did nothing before: they burnt buildings with the flamer's 0.8.
8. A burst nobody pointed out carries its aircraft's Number, not body 0's. So does a load that goes up in a wreck.

Lines in others' files: `View.cs` (`PutOut`), `Sight.cs` (`Hides`, 2 and 5), `Build.cs` (6), `BugRules.cs` (7), `CraftDown.cs` (8), `Hive.cs` (1), `EffectsPart.cs`, `LiveVolumes.cs`, `FxParticles.cs`, `PlaySound.cs`, `WarGround.cs`,
`CommentPart.Happens.cs`, `SettingsCounts.cs` (2). No new array: `StrikeClears` now answers for bodies too.

## For DEV_NOTES
- A call flown by our own aircraft never goes through the ship's rules: `FliesCall`, and the hooks of `Overhead.cs`.
- Ask the rules about a strike with `GuessCall`: the order asks the very same function (`PlanStrike`), so the ghost and the order agree.
- To send a Sparrow anywhere from a bay: `SendsOut`, then your Task. To take one that is on its way home: `LetStripGo`, `Home` false, `NoTask`, `SendCraft` (`SentTo`).
- A flight of your own making goes in `FlyCraft` as one line that returns when it moved the aircraft (`StrikeFlies`), and must give way while `Home` is set.
- `Inside(mark, extra, Side.Bugs)` counts only bugs our men see now. Nought doesn't mean the place is empty.
- A Rocket bug's mark moves; find it again by its Id (`_rocketMarks[].Id`), never by the place in the list.
- A new munition that does no harm must be left out of the list at the top of `Dangers` (`SelfCare.cs`), or our men run from it.
- A row of `calls` or `makes` with a number in it needs its `who` in `settings.json`, or the number check names it.
- Rounds no man of ours stands behind: `By` -1 (`CraftBurst`). Never 0: body 0 is a man, and the Hive hears from `Stung` where he is.
- A happening with a Body below nought is an aircraft's (its Number). Any filter by `ManBody` must know that (`Hides`).
- Why a Sparrow couldn't take a load or leave with it: `Grounded`, one function for the click, the tile and the wait. `LeavesIn` gives `float.MaxValue` for "no way": never clamp it before you have looked.
- An aircraft in its bay with a Task isn't drawn in again (`GoIn`). To show what it is kept for, set `Call` only.
