# v0310-strip (issue 76)

Plan 20, 4.1 to 4.4 and 4.6. Code in `War/`: `BattleSim.War.Airstrip.cs` (drawing, building, crossing), `...AirstripPlace.cs` (where it may lie), `...AirstripHurt.cs` (holes, planks, mending, lane, what bugs
know), `...AirstripAsk.cs` (what an aircraft asks).
Two reviews' findings are fixed, and main (craft, down, clips) is merged in: see "After the review".
**Hidden:** its `war.json` row has `canBuild` false and no page, so nobody sees it and no button gives the order. Until the hand track shows it the game plays as before.

## What works
- **Drawing** (`StripDraw`, What -1): whole pieces of 30 m, one to 30 (900 m), on one straight plane with little earth to move, and only where the map leaves an aircraft room to line up before an open end. **Longer** (What = its Number) past either end; piece 0 is always at the home end. Not while a lane it
  has finds no room there.
- **The ghost** (`IWar.GuessStrip`): good pieces, hangar places (only when it can be laid), open ends, the reason, price, time. The order asks the same function. Home end outside our influence: nothing else is looked at.
- **Building:** Engineers, the Construction Vehicle, labourers by themselves. Each piece is paid when it is begun (4 iron, 8 stone): ground levelled, stone, planks. A piece nobody can pay for now is given to nobody, and who holds one is let go. No goods at all: it says what is short. Men dig, then pin planks (`Act.PinPlank`); their job says "Laying the airstrip".
- **Holes:** every hole 1 m or more across breaks the piece it is in, ours or theirs (heard in `GroundCrater`). So does what bugs heap, fill or cut there.
- **Mending:** labourers and the nearest idle Engineers come by themselves. 20 team-seconds, 1 iron, 2 stone; half way the hole is filled and level. A hole in bare ground or a lane costs only work. A new hole in a piece being mended
  begins it again without a new price.
- **Planks carried off:** Chewer bugs strip a laid piece as they strip wrecks (same distances, numbers and limit, `hive.json` `strip`; nobody of ours within 60 m). One carries the piece's 4 iron home. The stone stays; new planks cost
  4 iron and a third of the work.
- **What is done first:** the piece that opens the most strip, of those that can be paid for. A bug hole or bug work standing in a piece: not till it is closed ("Bugs in the way").
- **Longest sound run, state** (Levelling, Laying, Light, Full, Broken): worked out again after every change of a bit, and at no other time.
- **The lane** (14 m, either side): laid piece by piece for the hangar, part of the strip's plane. Nothing is built on it, its holes are mended, and a strip made longer at home takes its lanes along.
- **Crossing:** men and vehicles wait at the part an aircraft needs while the lamps are red. Not men under fire, nor the one the player drives. By night the lamps light that part, only then.
- **Taking it down:** refused while a hangar stands beside it. Else a share comes back of what was paid. A strip has no health: shells break pieces, nothing brings the whole down. Then people take the straight way over it again.
- Builder bugs never heal a hole in it. Men heap no earth on it. Wheels wear no road there, and one worn before ends where the strip is laid; the way maps cross it but never run down it.
- **Trenches, banks and walls** stay 6 m off it (`airstrip.bank`), as levelling closes trenches under its slope; squads' own foxholes too. Everything else as near as 1.5 m when it is drawn, 0.5 m later.
- **A wreck on the plate** keeps aircraft off ("Wreck on the strip") and is marked for the labourers by itself. An aircraft that stands there keeps the others off too.
- **Online:** still protocol 9 (`docs/ONLINE.md` 16). The ship's guest gets everything. A bug guest gets the strip from the first to the last piece his bugs saw, each as they last saw it, and nothing about its real length, state, work, lamps or who rolls;
  one taken down unseen stays until they look again. Where a strip may lie is asked and answered 4 times a second at most (`online.json` `stripsPerSecond`), and tells the ship's guest nothing of bug works he hasn't found. **Saved** by itself, rolls and lamps too.

## For craft, hangar and strike (slot k of `_strips`; all in `AirstripAsk.cs` unless said)
| Ask | Answer |
|---|---|
| `StripFor(x, z, need, longest)` | the nearest strip with that much whole; `longest`: else the one with most (no strip to come home to) |
| `StripAsk(k, craft, landing, need, roll, at, out from, out to)` | may it, and from which metre to which. `need`: `airstrip.full` or `light`. Says Fine, Short, Cut, Blocked (both ends), Bugs, People, Wreck, Taken (or another stands on the plate: wait on the lane, not on it). `ways`: only these ends. It picks the way by the open end. Who is on the plate is looked at only in the last 12 s: ask again when the second has come |
| `StripTaken(k, craft, landing, at, from, to, until)` | it has the strip from second `at`, off the plate at `until`. Asked again it moves its own turn. Lamps 12 s before |
| by itself | free for the next `gap` (8 s) after a take-off begins, `landing` (20 s) after one touches; lamps red until `until` |
| `StripLeft(k, craft)` | off early, or it doesn't come. `FreeCraft` does it too |
| `StripLands(k, s, need)` | a Sparrow's whole landing: the craft's way home calls it each tick, it books the turn and moves it to when it will touch. `CraftMayLand` (hangar: who goes first) is asked in it |
| `StripSound(k, from, to)` | still whole under it while it rolls |
| `StripFree(k, at)` | nobody has it then |
| `LaneGrows(k, side, n)` | one more lane piece a call, true when it reaches piece n (ask `HangarWhy` first) |
| `LaneSound(k, side, a, b)`, `LanePlace` | an aircraft can roll there; a point of it (both in `AirstripHurt.cs`) |
| `StripWhole(number)` | a finished strip for a scene (Spectate), never in play |

- **Keep places, not metres or piece numbers:** a strip made longer at its home end counts from the new end. `StripPlace` and `StripFrom` turn one into the other.
- Set `HangarSlot.Strip` to the strip's Number: that is what refuses Deconstruct. Who goes first (plan 4.5) is the hangar's. Make the `war.json` row's `halfDeep` half of `hangar.deep` (22 m), or drop that number.
- **hand:** set `canBuild`, page, slot (and `needs`) in the row. Give `StripDraw`, not `Build`; ask `GuessStrip` when the snapped line changes, not each frame, and again each frame while it says `Waiting` (online only). `StripNow.Says` is why none can use it, for 2 s after an aircraft asked:
  "Strip cut", "Bugs on the strip", "Wreck on the strip". Deconstruct on a strip with a hangar marks nothing: say "Hangar on it".
- **picture:** `StripNow.Piece(k)` says stage and how far; with its Broken bit set, how far its mending is. Stoned and not Laid: stone without planks. `RedPieces`: whose lamp is red. No trees on levelled pieces and 12 m beside them. By night the lamps of those pieces light.
  `PlacesPart.Queue` would draw an unfinished strip as a plain line in 10 m steps: skip `Purpose.Airstrip` there.

## Not here
- Bombers and attacks choosing a strip on purpose: bugs and minds (plan 6.6).
- "Light draws bugs": the rules dropped bugs seeing our lights from afar (`Night.cs`), so the lamps only light the ground for our men.

## After the review
| Found | Done |
|---|---|
| With craft merged no Sparrow could land: its turn was taken away every tick | `HomeStep` books through `StripLands`; `LetStripGo` calls `StripLeft`; whoever holds a strip without a time keeps it |
| The ghost told a guest of bug buildings, Ridges and dug ground he hadn't found | Left out while the far side asks; the order still checks all |
| Trenches and wall ditches beside it were filled while counted as dug | They stay `airstrip.bank` off, both ways |
| One question could cost the host too much | Influence first, hangar places last, 4 a second for questions and for orders. Not measured |
| Way maps kept a strip that was gone; a worn road stayed a road under it | `StripWays`, `WayMaps.Unworn` |
| Unpaid pieces were handed out (found twice) | `StripCan`, `StripLeaves` |
| A carrier dropped his load each second for nothing | `HandsDig` looks for work first, then for the man (any line) |
| A bug guest learned its share, its new ends and its end | `StripAsSeen`, `_stripGone` |
| No red bit for each piece, no job word, no clip | `RedPieces`, `BodyJob.LayingStrip`, `Act.PinPlank` |

**Not so:** "StripCratered is empty", mending, planks, holes and lamps missing: that list was from the first half; all were there.
**Left to others:** drawing lamps, stages, trees, and `PlacesPart.Queue` (picture); "Hangar on it" and the other words (hand); bugs choosing a strip (bugs and minds); `HangarSlot.Strip` (hangar).

## Report lines (files of others)
- After the review: `Craft.cs`, `CraftFly.cs` (the landing, a strip's own piece length, `LinesUpAt`); `View.cs` (`BodyJob.LayingStrip`); `WarView.cs` (`StripSays.Wreck`, `StripNow.RedPieces`, `StripGuess.Waiting`, each at its end); `interface.json`;
  `Men.cs`, `Haul.cs` (the job word), `War.View.cs`, `SideSight.cs` (what bugs know of it), `DevThink.cs`; `NetHost.cs`, `AskCache.cs`, `OnlineData.cs`, `online.json`.
- `WarView.cs`: `Purpose.Airstrip` (a line), `IWar.GuessStrip`, `StripGuess`, `StripSays`; `StripNow` grew at its end. `V0310Data.cs`, `strip.json`, `settings.json`: `openWide`, `levelWork`, `stoneWork`, `wayCost`, `hangar.deep`;
  `lamp` is 1 s at least. No new number in the second half.
- `Build.cs`, `Stretches.cs`, `Jobs.cs`, `HandJobs.cs`, `Plough.cs`, `Deconstruct.cs`: a strip's own pieces, work, price, order, refusals. `War.cs`: not solid, no worn ground, a mended strip is no new building.
- `Move.cs`, `Drive.cs`: the lamps, no roads or ruts. `Night.cs`: one line, its lamps. `WayMaps.Extra.cs`, `Ages.cs`.
- `BattleSim.Ground.cs`: what bugs heap, fill or cut breaks a strip too. `War.Strip.cs` (Biters and wrecks): finding and sending a Biter are now two small functions, used for wrecks and planks alike. `Heal.cs`: one line.
- `AskCache.cs`, `RemoteWar.War.cs`, `docs/ONLINE.md`: ask 26.

## Checked
Release build: 0 errors, 18 warnings, as main. Number check: the same 266 old faults, none about strips. Save check: the one old fault (`s_postsFull`). **Not run:** tests and the game, so nothing here was seen in play.
**Cost a tick:** eight slots looked at; men and vehicles look at strips only while a lamp is red. Once a second: an unfinished strip goes once through the buildings, Chewer bugs look at four pieces a strip. Every 8 s each strip's two
ends. A Sparrow coming in: one sum each tick, and who is on the plate once a second for the last 12 s. Nothing is allocated. Levelling a piece touches about 48 by 42 m of ground, once.
**For the owner to judge later:** 8 labourers alone are slow on 600 m; Engineers or the Construction Vehicle make it quick.

## Every new array, and the line that clears it
| What | Kept by | Cleared by |
|---|---|---|
| `_strips[]`, every field (bits by piece, what the bugs saw, whose turn it is, the lamps) | strip slot | `FreeStrip` sets the whole slot to default: taken (`TakeStrip`), taken down (`StripFell`), or its building's place used again. `StripShift` moves every bit and metre when the home end grows |
| `Rolls`, `DueAt`, `DueFrom`, `DueTo`, `Until`, `NextAt` | strip slot, name an aircraft | `StripLeft`; `StripTurns` when its time is over; `FreeCraft` clears `Rolls` and `StripTurns` the rest in the next tick. Going round, lifting off, stopping, lost: `LetStripGo` |
| `_stripEarth` (8 x 32) | strip slot and piece | `StripClears`, from `FreeStrip`; `StripShift` moves it |
| `_stripRed` (a bit a strip) | strip slot | worked out every tick; `StripClears` |
| `_stripGone` (8) | nothing: strips that are gone, as a person's bugs last saw them | `StripForgot`: each piece was looked at again, or the list is full and it is the oldest. Their building's `BugKnown` goes with it |
| `_plankTaken` (8) | strip slot and piece | made again each second (`StripErrands`); `PlanksMoved` |
| `_strip[]` (old, by body; from `PlankBase` on it names a piece of a strip) | bug | `EndStrip`, `StripDelivered`, as before; `PlanksMoved` when the strip's slot is freed (`StripClears`) or its pieces move (`StripShift`) |
| `Structure.Got`, `Put`, `Labour`, `Mach`, `Claims`, and `_stretchOf`, `_handStretch` (old, used by the strip) | line, squad, labourer | as before; `StripShift` moves them; `StripLeaves` lets go whoever holds a piece that can't be worked on |
| `Body.Job` LayingStrip | man | `Building` when his work is another, `Man` when he builds no more |

## For DEV_NOTES
- `War/BattleSim.War.Strip.cs` is Biters stripping wrecks; the airstrip is `BattleSim.War.Airstrip*.cs`.
- A new kind of drawn line needs `Purposes.IsLine`, `Solid` (not solid), and a look at every `Long > 0`. Its stretch length and work come from `LineStepOf` and `LinePer` (`Stretches.cs`), never `builders.lineStep` straight. `Wire.cs` has
  a `Lined(Purpose)` of its own: what is in it gets pieces of wire or traps.
- A line can be work again after it was finished: set its stretch's `Got` to 0 and `Built` under 1, and the same teams come. `Finish` would then say "built" and count it again: see `StripMended`.
- The bugs' knowledge of a building is by its middle (`BugSaw`). Something hundreds of metres long needs its own memory by piece, as `StripSeen`.
- Who waits on purpose in `GoTo` must set `WalkOf(i).Since = _tick`, or the stall watch takes him for stuck and sends him round.
- Levelling wipes trench marks out to half its side slope: whatever calls `GroundLevel` must keep dug lines off, or undo them (`UndoStretch`, `FillDitch`).
- A question answered for the far side knows it by `FarAsking` (its eyes, inside `ViewFrom`): leave out `Unfound` buildings and ground that isn't `WatchedAt`.
- `NearestHand` has a price: with nobody free it makes a carrier drop his load. Find the work first.
- `StripSlot.Rolls` alone is no booking: `StripTaken` with a second, metres and an end is. A landing moves its booking each tick.
- `WayMaps` caches cost by 8 m square: tell it (`Changed`) when something that isn't solid comes or goes, too.
- The number check needs no tests: a ten-line console program that loads `Dirtside.Sim.dll` and prints `BattleNumbers.Own(0, 0).Faults`; compare with main's.
