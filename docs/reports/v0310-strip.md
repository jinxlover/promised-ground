# v0310-strip (issue 76), first half

Plan 20, 4.1 to 4.4 and 4.6. Code: `War/BattleSim.War.Airstrip.cs` (drawing, building, crossing, what the aircraft ask) and `War/BattleSim.War.AirstripPlace.cs` (where it may lie).
**Hidden:** its `war.json` row has `canBuild` false and no page, so nobody sees it and no button gives the order. Until the hand track shows it the game plays as before.

## What works now
- **Drawing** (`StripDraw`, What -1): whole pieces of 30 m, one (30 m) to 30 (900 m). The rules lay a straight plane through the ground, at most 1.5 in 100 along, level across, with little earth to move.
- **Longer** (What = its Number): straight on, past the far end or past the home end. The old part stays open. At the home end everything kept by piece moves along, so piece 0 is always at the home end.
- **The ghost's answers** (`IWar.GuessStrip`, a `StripGuess`): the snapped ends and heights, a bit for each good piece, for each hangar place right and left, which end is open, the reason, the building in the way, price
  and time. The order asks the same function. Reasons: Too steep, In the water, Ore here, In the way, On their ridge, Landing here, Block in the way, outside our influence, too near the map's edge.
- **Building:** Engineers, the Construction Vehicle, and labourers by themselves (at most `builders.handsPerLine`, 8). From the home end outward, one team to a piece. Each piece is paid when it is begun (4 iron, 8 stone).
  Three stages: ground levelled (one Level operation for each piece), stone, planks. Without goods the labourers go back to other work and it says what is short.
- **Longest sound run and state** are worked out again whenever a bit changes, broken pieces counted too.
- **Ways:** levelled ground costs the way maps a little more (`wayCost`), so people cross but nobody walks down it. Wheels wear no road and press no rut on it.
- **Crossing:** men and vehicles wait at the edge of the part an aircraft needs while the lamps are red. Not men under fire, nor the man the player drives. Whoever is on it goes on over.
- Nothing of ours is built on a strip ("On the airstrip"); the ship's next section looks for another spot. Taken down: the paid pieces' share comes back.
- **Saved** by itself. **Online:** the guest has the same ghost (ask 26) and strip list. Still protocol 9.

## For the next tracks
- **craft, hangar:** `StripTaken(k, craft, at, from, to)` before a roll or landing (`at` in battle seconds; lamps go red 12 s before), `StripLeft` after it, `PlateClear` (says if bugs are on it), `StripRun` (the longest sound
  run, in metres from the home end), `StripPlace` (a point of the plane and its height). `FreeCraft` gives a strip back by itself.
- **hangar:** `HangarWhy` and `HangarSpot` for a piece and side (1 right, -1 left, looking from the home end). `hangar.deep` (22 m) is new: make the `war.json` row's `halfDeep` half of it, or use the row and drop the number.
  Levelling lane and apron is yours: one `GroundLevel` for each piece, never over 256 m.
- **hand:** set `canBuild`, page, slot (and `needs`, once the research exists) in the row. Give `StripDraw`, not `Build`. Ask `GuessStrip` when the snapped line changes, not each frame: it looks at thousands of points.
- **picture:** `StripNow.Piece(k)` says stage and how far. Drop trees on levelled pieces and 12 m beside them. `PlacesPart.Queue` would draw an unfinished strip as a plain line in 10 m steps: skip `Purpose.Airstrip` there.

## Left for the second half
1. `StripCratered`: a hole 1 m or more across breaks a piece (`crater`), the bugs' too. The hook is still empty, so nothing breaks a strip yet.
2. Mending by itself (`mendWork`, `mendIron`, `mendStone`), the piece that opens the most strip first.
3. Chewer bugs lifting planks; Builder bugs not healing craters in a strip; bug holes coming up under one.
4. Deconstruct refused for a strip with a hangar on it (needs hangar).
5. Lamps at night, "Bugs on the strip" and "Strip cut" in words (with hangar and hand).

## Report lines (files of others)
- `WarView.cs`: `Purpose.Airstrip` (a line), `IWar.GuessStrip`, `StripGuess`; `StripNow` grew at its end. `V0310Data.cs`, `strip.json`, `settings.json`: `openWide`, `levelWork`, `stoneWork`, `wayCost`, `hangar.deep`; `lamp` is 1 s at least.
- `Build.cs`, `Stretches.cs`, `Jobs.cs`, `Plough.cs`, `Deconstruct.cs`: a strip's own piece length, work, price, stages. `Move.cs`, `Drive.cs`: one line each for the lamps; `Drive.cs` roads and ruts. `WayMaps.Extra.cs`, `Ages.cs`,
  `War.cs` (not solid, no worn ground). `AskCache.cs`, `RemoteWar.War.cs`, `docs/ONLINE.md`: ask 26.

## Checked
Release build: 0 errors, 18 warnings, as main. Number check: the same 266 old faults before and after. Save check: the one old fault (`s_postsFull`). **Not run:** tests and the game, so nothing here was seen in play.
**Cost a tick:** eight slots looked at; men and vehicles look at strips only while a lamp is red. Nothing is allocated. Levelling a piece touches about 48 by 42 m of ground, once.
**For the owner to judge later:** 8 labourers alone are slow on 600 m; Engineers or the Construction Vehicle make it quick.

## Every new array, and the line that clears it
| What | Kept by | Cleared by |
|---|---|---|
| `_stripEarth` (8 x 32) | strip slot and piece | `StripClears` (Strip), from `FreeStrip`: taken, taken down or fallen (`StripFell`), or its building's place used again. `StripShift` moves it when the home end grows |
| `_strips[]`: `Levelled`, `Stoned`, `Paid`, `Piece`, `DueAt`, `DueFrom`, `DueTo` | strip slot | `FreeStrip` (the whole slot); the Due ones also by `StripLeft`, and they count only while `Rolls` is set, which `FreeCraft` clears |
| `_stripRed` (a bit a strip) | strip slot | worked out every tick; `StripClears` |
| `Structure.Got`, `Put`, `Labour`, `Mach`, `Claims`, and `_stretchOf`, `_handStretch` (old arrays, used by the strip) | line, squad, labourer | as before; `StripShift` moves them when the home end grows |

## For DEV_NOTES
- `War/BattleSim.War.Strip.cs` is Biters stripping wrecks; the airstrip is `BattleSim.War.Airstrip*.cs`.
- A new kind of drawn line needs `Purposes.IsLine`, `Solid` (not solid), and a look at every `Long > 0`. Its stretch length and work come from `LineStepOf` and `LinePer` (`Stretches.cs`), never `builders.lineStep` straight.
- Who waits on purpose in `GoTo` must set `WalkOf(i).Since = _tick`, or the stall watch takes him for stuck and sends him round.
- The number check needs no tests: a ten-line console program that loads `Dirtside.Sim.dll` and prints `BattleNumbers.Own(0, 0).Faults`; compare with main's.
