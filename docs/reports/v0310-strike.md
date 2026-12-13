# v0310-strike (issue 78)

A Sparrow flies the line the player drew. Plan 20, sections 2.1, 3, 5.1 and 9. Code in `War/`: `Overhead.cs` (the calls, shared with the ship's), `CraftStrike.cs` (the line: who flies it, how, when), `CraftLoads.cs` (the pass and what falls).
**All of it is in; a second look is what is left** (end of this page). **Built and read, never run.** First numbers only.

## What works
- **One click, one pass each.** `StrikeGiven` is the only place where a Sparrow is told to strike, and only a `Call` comes to it. Nothing flies again by itself. One with a load left goes home with it, and flies the next line if the player draws one while it is in the air.
- **The line:** a drag gives one Sparrow for each 80 m, up to four and up to what is ready, in whole parts of 80 m from where the drag began. A click gives one; the line lies over the click and the crew choose the way: along the most bugs, not over ours, room on the map,
  not through a known Rocket bug's ring, shortest for who comes.
- **The load:** the player's, or the crew's. Ours within 16 m: cannon. Armoured bug or Rocket bug: rockets. Building or hole: bombs. Bugs among trees: fire. Twenty or more, 14 m wide: small bombs. Else bombs. Of what would do, the first that is ready, else the first that can be
  hung. Never smoke, the big bomb or the ship.
- **Nothing ready with that load:** it is hung (`HangsFor`), and the Sparrow leaves by itself when that is done. The seconds count it.
- **The tile:** the row shows from the first Sparrow on and stays. How many are ready with each load, the seconds until one is, why none: counted twice a second.
- **Why not:** "Nobody sees it", "No Sparrow ready", "No shells", "No coal", "No rockets", "No labourers", "Not enough iron", "On fire", "Strip cut", "Strip too short", "Bugs on the strip", "Needs Research", "Too many calls", "Off the map", "Too near the edge" (600 m before the line must be on the map).
- **From the ship:** load 8 is handed on to the Bombing row: its own 300 s, its own price, its own limit of 4. Lines of Sparrows have a limit of 8 and no wait.
- **In time:** the man who sees the place watches with his head down until the first Sparrow is about 16 s off, then stands and points (3 s), the canister falls (2.5 s), the smoke stands, and nothing bursts before it has stood 8 s. Killed: the next who sees it. A Sparrow that is too early circles.
- **Nobody sees it any more** for 18 s, or it can't be pointed out within 60 s: called off, "Nobody could see it".
- **Bugs gone:** bugs stood there when it was drawn and nothing of theirs is there now: home, "Bugs gone", the load still on. Not for smoke and fire.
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
- **A Rocket bug the player knows of:** a click within 60 m of its mark lays the line over it, the crew take rockets. No man has to see it.
- **Darts:** while it breaks away it lets nothing go. Shaken off with a box left: round once more, and it goes on from the bomb it had come to. Half a belt of cannon is a belt gone.
- **Come home** on a Sparrow that is still on the ground for a line: it isn't sent.
- **The bugs' player** sees the line from the smoke on, always as a line of plain bombs.

## Chosen here
- A second pass needs a second click: the owner's words are "never repeated". The plan's "home when its load is spent" is kept by the next click, in the air or from the bay.
- The run in is flown ahead in sums before it begins (`LinesUp`, every 0.2 s in the air), so a Sparrow turns in as soon as it would come onto the line. Summed on paper with `craft.json`'s numbers: from a circle round the start of its run it always finds a way in with 600 m of room.
- Rockets' width is the 80 m they search, so a map click is refused with ours anywhere in it.
- First numbers of mine: `craftLoads` `vsBuildings` (cannon 0.5, bombs 1.5, small 0.5, fire 0.5, smoke 0, rockets 2, big 2), cannon `kg` 0.2. How a pass is flown (170 m, 320 m, 700 m/s) is in the code.

## For the tracks that come after: the hooks
One implementation each, in your own file. A Cover or a Lift never gets a place in `_calls`.

| Hook | When |
|---|---|
| `CoverGuess`, `LiftGuess(in Told o, CallData r, ref CallGuess g)` | `GuessCall`, before the limit, the man who points and the smoke. Fill `g` whole |
| `CoverGiven`, `LiftGiven(in Told o, CallData r, ref string why)` | the order. `why`: the words of a refusal, "" when taken. Call `TakeBack(o.Group)` yourself |
| `CoverWhy`, `LiftWhy(ref string why)` | the tile's why not, asked each frame. `needs` of the row is looked at before it |
| `CoverStays`, `LiftStays`, `KeptStays(int k, CraftWhy why)` | `CraftStays` is strike's: it hands on who wasn't a strike's. Look at the aircraft's Task; it is emptied right after |

- **cover:** `CraftRound(k, muzzle, x, z, by)` is one round of the 30 mm, with its Shot; `CraftRocketAway(k, from, at, by)` one rocket. Take `Rounds` and `Rockets` yourself. `by` is a body's place (0 when nobody pointed), never the aircraft's Number.
- **Rows `cover` and `lift`** go after `strike` at the end of `calls`. A number in a row needs a `who` for it in `settings.json`; a row without numbers needs nothing.
- **asks:** a request sent is `CallOrder` with the Strike row, its line and its load. Look at `GuessCall(...).Ours` yourself: a strike with ours inside is refused by the window, not by the rules. A Sparrow with Task KeptUp is taken for a line by itself (`CanFly`); it goes home after it, not back to its circle.
- **bugs and minds:** `HumanCraftCall` gives a `Call` of the Strike row, `Dir` 0. The computer goes on using the ship's run from the Bombing row meanwhile.
- **picture:** the big bomb is in the ground 2.5 s without being in `CopyRounds`: only a small hole shows. After one of two passes the hooks are drawn empty until it stands at home: the view says the load, not the passes. `Doors` opens for the big bomb.
- **sound:** Shot What 22 (30 mm, one each round, as the Sky gun's), Blast What 23 to 28, clouds of What 26 as a smoke shell's. `PlaySound` still ends a rocket on What 10 only.
- **hand:** the words above are what the rules answer.
- **icons:** `call.strike` and the nine `load.` pictures aren't on the sheet of this branch yet.

## Report lines (files of others)
- `WarView.cs`, `Orders.cs`, `View.cs`: nothing. `V0310Data.cs`, `craft.json`, `settings.json`: `vsBuildings`, the cannon's kg. `war.json`: the row `strike`, last of `calls`.
- `Fight.cs`: a bombed household counts as shelled. `Rockets.cs`: Kind 2, an aircraft's. `Build.cs` (`BlastWalls`): `OnHeart`. `Craft.cs`: come home before it left. `CraftFly.cs`: one line, `StrikeFlies`. `HangarLoads.cs`: `HangsFor` leaves alone who is kept for a line.
- `docs/ONLINE.md` 16, `docs/CONTROLS.md` 1n (one row). Protocol stays 9.

## Every new array, and the line that clears it
| What | Kept by | Cleared by |
|---|---|---|
| `_strike` (64), a `StrikeSlot` each | aircraft slot | `StrikeClears`, Craft: `= default`, from `FreeCraft` (lost, and before the place is used again). Before that by itself: `StepStrikes` (down, home, its line over, its pass flown), `LeavesLine`, `CraftStays`, `StrikeCalledOff` |
| `StrikeSlot.Call` | names a line by its Serial, never used again | a line that is gone isn't found (`LineAt`): as above |
| `StrikeSlot.Target1` | names a bug by its Id + 1 | looked up with `SlotOf` at each rocket; dead or gone: chosen anew |
| `_calls` (16, was 8) and its new fields | a place in the list of calls | `StrikeStage`: `= default` when it is over; `StrikeGiven` writes it whole. `Marker` and `By` are bodies' places, asked again each tick by `StillSignals` as before |
| `_callSeen` (16) | the same place | -1 when a man begins to point |
| `_stripBugs` (a bit a strip) | strip slot | worked out afresh twice a second; `StrikeClears`, Strip |
| `_strikeReady`, `_strikeHangs`, `_strikeNone` | nothing | worked out afresh twice a second |
| `_sparrowHad` | nothing: the war | never: the tile stays |
| `Flying.Craft`, `RocketFlight.Id` (Kind 2) | round, rocket: an aircraft's Number, never used again | the whole struct is written at each launch |

## Checked
Release build, whole: 0 errors, the 18 old warnings. Number check: the same 266 old faults. Save check: the one old fault (`s_postsFull`). **Not run:** tests, the game, saving in mid-pass, anything online.
**Garbage:** none made in a tick or a guess, by reading.
**Cost a tick:** nothing without a Sparrow but a look through 64 places. Each line on its way: the seconds of each of its Sparrows. Twice a second: each Sparrow asked for eight loads. A guess walks all bodies four times at most (it was twice).

## Left
Nothing of the issue is knowingly missing. For the second builder:
1. Read the three files against the plan as somebody who didn't write them; above all who is released when (`StepStrikes`), and the seconds (`GetsTo`, `LineIn`).
2. A line called off because its load couldn't be hung in time says only "Called off": `CraftWhy` has no word for it.
3. Merge with cover and lift: rows of `calls`, the one line each in `CraftFly.cs`, and the three `...Stays` hooks.

## For DEV_NOTES
- A call flown by our own aircraft never goes through the ship's rules: `FliesCall`, and the hooks of `Overhead.cs`.
- Ask the rules about a strike with `GuessCall`: the order asks the very same function (`PlanStrike`), so the ghost and the order agree.
- To send a Sparrow anywhere from a bay: `SendsOut`, then your Task. To take one that is on its way home: `LetStripGo`, `Home` false, `NoTask`, `SendCraft` (`SentTo`).
- A flight of your own making goes in `FlyCraft` as one line that returns when it moved the aircraft (`StrikeFlies`), and must give way while `Home` is set.
- A row of `calls` or `makes` with a number in it needs its `who` in `settings.json`, or the number check names it.
