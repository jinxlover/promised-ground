# v0310-hangar (issue 77)

Plan 20, 4.5 to 4.8. **First half done; the second half is listed below.** Code: `War/BattleSim.War.Hangar.cs` (the building), `War/BattleSim.War.HangarBays.cs` (bays, making, the way in).
**Hidden:** its `war.json` row has `canBuild` false and no page, so no hangar can stand and no aircraft can be made. The game plays as before. **Built and read, never run.**

## What works
- **Placing:** `Build` with the hangar's kind, anywhere near a strip's long side: the rules move it to the nearest piece and side, front toward the strip. `CanBuild` answers with that place (`Snapped`, `SnapX`, `SnapZ`, `SnapYaw`), also when it says no. Wall to wall, one to a piece, either side.
  Refused: "Put it beside an airstrip", "Lay the airstrip here first", "No room for more", "That is coming down", and the strip's own words ("Too steep", "Ore here", "In the way"...) for its lane, apron and floor. Influence isn't asked and it gives none.
- **Its ground:** when work begins the lane is laid from the home end, a piece every 4 ticks, without a gap; then apron and floor, one Level operation of 30 x 42 m in the strip's plane. Its earth counts as work. Nothing else is built on the apron, no road or rut there.
  A hole on apron or floor counts as a hole in the lane beside that piece: the strip's menders fill it and level it all again.
- **Its walls:** four blocks (between the bays, two sides, the bank behind), from the model. The bays are open in front: men, bugs, shots and looks go in. The walls wait for the ground. Its ruin is the same four, low.
- **Two bays** (0 at -X, one bar on the roof). Each aircraft's place is the model's `parkZ`.
- **Its own store:** 120 shells, 80 coal, 24 rockets (after Rocketry). Labourers fill it from the nearest store, tipping from behind the bank. Nothing is used from it yet.
- **3 labourers** wait before the end of the middle wall. They do nothing yet.
- **Made there:** `sparrow`, `billygoat`, `lifter_mach_1`, the last rows of `makes`. Queue, repeat and taking back as at a Muster hall, one at a time. A paid one holds an empty bay until it is done. "No empty bay", "Needs homes", and "Kept for an aircraft outside": one without a bay goes before a new one.
- **An aircraft with no bay** gets the first free one (its own strip's before others), once a second. One that needs a run only gets one at the strip it stands at; one in the air, or that rises straight up, gets any.
- **It goes there by itself:** off the plate over the link at home (or straight across), along the lane, onto the apron, turned, drawn in backwards by the winch. It stops for another before it; one at a time turns on an apron. While it is on the plate nobody else gets the strip.
  With no bay, or a hole in the lane, it clears the plate and waits on the shoulder, on the side without a lane if there is one; from there it takes the strip to itself to cross. One that rises straight up lands on the apron before its bay; if it stands far off, whole and idle, it flies home.
- **It falls:** what stands in its bays is hurt (`falls` 1,200: a Sparrow is lost, a whole Billygoat or Lifter Mach 1 just lives), what is on the apron or out lives and looks for a bay.
- **Deconstruct** is refused with an aircraft in it, on its way in, or being made. One that is coming down takes nobody in.
- **`CraftFixLoad`** keeps the load for a Sparrow (0 to 7), and it goes with it to another bay. Nothing hangs it yet.

## Left: the second half
1. **Loading and the turn-round:** crew's choice or `BaySlot.Fixed`, prices from `craftLoads`, coal a flight, `loadTime`, `beltTime`, `clinkerTime`, `crews` (fewer labourers slower, none nothing), boxes. Use the store as a gun uses its stack (`Has` less, `Out` more). One bay never waits for the other.
   States Loading and Mending: `BaysNow` sets the state each second and knows only Ready (whole), Waiting (hurt) and Out: extend it there.
2. **Mending** (`craft.mend`), and then `EnginesOut` = 0: nothing else sets it back.
3. **The labourers at work** with the clips (`HangBomb`, `PushTrolley`, `TurnWinch`, places in `hangar.place`) and a `BodyJob` with its word. The winch clip and the model's winch don't agree yet (`v0310-clips.md`): look at the newest `hangar.place`.
4. **Who goes first** (`CraftMayLand`, take-offs), the way out to the strip, `StripSlot.Rolls` through `StripAsk` and `StripTaken`, a wait for one that comes in along the lane.
5. **Burning:** it can burn as any building does (`Burnable`); more with coal and shells in it, and what that does to the aircraft inside, isn't there.
6. **The five researches** and the computer's list (`humanAi.research`), `needs` of the hangar and the three makes. There is no way yet to hide a research card: rows put in now would show.
7. An aircraft that set down hit in the field stays there (it holds a bay, "Hit, setting down"): who mends it there is open.

## For the tracks that come after
- **An aircraft that stands outside its bay with `Task` None goes in by itself, within a second.** Whoever keeps one on the ground outside (a trip, one that waits beside the strip) gives it its Task before it stands. Whoever gives it a way over the ground sets `CraftSlot.Goes` to Nowhere first.
- `InBay(craft, hangar)`: it stands in its bay. `BayPoint(hangar, bay, metres out)`: a point on a bay's line. `GiveBay` and `LoseBay` are the only places that pair an aircraft with a bay.
- `HangarBeside(hangar, out strip, out piece, out side)`: ask it each time; pieces count anew when the strip grows at home.
- **lift:** a Lifter Mach 1 lands through `CraftPad` only when it goes home. After any other landing `CraftCame` does nothing while it has a Task.
- **strike:** a new aircraft stands `Parked`, `Load` Crew, its bay Ready. `CraftSlot.Strip` is the hangar's strip, or the one it landed on.
- **picture:** hangar at the building's place and yaw; apron and lane from the strip; craft inside by their own place. Each bay's heaps: `CopyStore`. One box of goods beside it (`PlaceView.Holds`) must not be drawn. `StripNow.Right` and `Left` are the lane's pieces.
- **hand:** set `canBuild`, page and slot. Draw the ghost at `SnapX`, `SnapZ`, `SnapYaw`. Deconstruct on a held hangar marks nothing: say "Aircraft inside". R does nothing to it. Its panel is the plain one until then.
- **bugs and minds:** its worth as a target is any building's.

## Report lines (files of others)
- `WarView.cs`: `Purpose.Hangar`, `Made.Craft`, `BayNow.Fixed` (each at its end). `CraftSlots.cs`: `CraftSlot.Goes`, fields of `HangarSlot`. `docs/ONLINE.md` 16. Protocol stays 9.
- `AirstripPlace.cs`: hangars of one strip stand wall to wall; aprons are taken ground; lanes laid already aren't asked again; the earth of every missing lane piece counts; a longer strip leaves room for an outline's lane. `Airstrip.cs`, `AirstripHurt.cs`, `AirstripAsk.cs`: holes, roads, bug works and Deconstruct
  know the hangar's ground; an aircraft on its way off the plate keeps others off it.
- `Craft.cs`, `CraftFly.cs`: `CraftAim.Winch`. `War.cs`, `Husks.cs`: `StandBlock` in place of one box (five calls). `Build.cs`: the snap, the question, its work, `WhyNot(make, building)`, `CraftMade`. `View.cs`: the reason in a queue. `Haul.cs`: crewed, where they stand, filling it, from behind only.
  `Supply.cs`: its room. `Influence.cs`: needs none. `V0310Data.cs`, `strip.json`: `snap`, `winch`, `falls`. `war.json`: the rows. `settings.json`: their lines.
- Places from the model (bays, walls, `parkZ`) are constants at the top of `Hangar.cs`, not settings: they go with the model.

## Checked
Release build: 0 errors, 18 warnings, as main. Number check: the same 266 old faults, none about this. Save check: the one old fault (`s_postsFull`). **Not run:** tests and the game. Old saves: the named lists only grew at their ends.
**Cost a tick:** 32 slots looked at, 64 aircraft while one is on its way. Once a second: each aircraft outside looks at the hangars; a store that wants a load goes once through the buildings for each good. Nothing is allocated.

## Every new array, and the line that clears it
No new array. New fields in slots that are cleared whole:

| What | Kept by | Cleared by |
|---|---|---|
| `HangarSlot` `Strip`, `At`, `X`, `Z`, `Yaw`, `Earth`, `Levelled` | hangar slot | `FreeHangar`: `TakeHangar`, `HangarFell` (fallen, taken down, outline cancelled), `StepHangars` when its building is gone |
| `_bays[]` | bay 2k, 2k + 1 | `FreeHangar`; `FreeCraft` (its aircraft is lost); `LoseBay`; `BayIsPaid` and `CraftMade` for State Building |
| `CraftSlot.Hangar`, `Bay` | aircraft | `FreeHangar`, `LoseBay`, `FreeCraft` |
| `CraftSlot.Goes` | aircraft | `StopsHere`, `CraftCame`, `FreeCraft` |
| a paid make (`Structure.Paid`, `Part`, `Queue`) | building | as before: its building's place |
| its blocks in the Footing (`HangarKeys`) | building slot | `Wreck` and `RuinEnds` through `StandBlock` |

`HangarClears` is not implemented: there is nothing for it to clear.

## For DEV_NOTES
- A building that isn't one box: `StandBlock` (`Hangar.cs`). Every block but the first stands by a key of its own (`HangarKeys`), as a wall's cribs do, with the building's place as owner.
- A building that snaps: answer `CanBuild` with `Snapped` and the spot, and move the order in `GiveWar` (`HangarSnapped`), so the ghost, a guest and the rules agree.
- `StepCraft` writes `Was` from where an aircraft is, after `StepHangars`: move an aircraft only inside `FlyCraft` (a `CraftAim` of its own), or the picture shows it jumping.
- A make that needs a place at its building: `WhyNot(make, building)`. Without a building it gives only the general reasons (the list of makes).
- `CraftCame` is called after every landing, out in the field too.
