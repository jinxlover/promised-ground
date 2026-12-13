# v0.3.10 contract (issue 74)

The shared ground for v0.3.10 (aircraft, airstrip, hangars, the Rocket bug, requests), so that online changes once. Plan: `docs/v0310/20-aircraft-plan.md` sections 6.8, 7.1 and 10.
**Nothing is filled: every hook is an empty partial method and every list stays empty. The game plays as v0.3.9**, but for one new line at the end of the F12 list of things to put down: Rocket bugs, which
until their track is in are drawn as a stand-in and fight as plain bugs.

## What each track gets
All hooks are in `Battle/BattleSim.V0310.cs`. A track never edits that file. The structs are in `War/CraftSlots.cs`: the track named there may add fields at the end of its own.

| Track | What is there for it |
|---|---|
| strip | `StripSlot`, `StepStrips`, `StripsOut`, `StripDrawOrder`, `StripCratered` (every hole, the bugs' too), `StripFell`; `GroundLevel`; `StripNow`; `data/battle/strip.json` |
| craft | `CraftSlot`, `TakeCraft`, `FreeCraft`, `CraftAt`; `StepCraft`, `CraftOut`, `CraftDoOrder`; `WhereIs.Aircraft`; `CraftView`; `data/battle/craft.json` |
| hangar | `HangarSlot`, `BaySlot`, `StepHangars`, `HangarsOut`, `HangarFell`; `HangarNow` |
| strike | munitions `CraftShell` to `CraftBigBomb` (22 to 28) with `CraftBlast`, `CraftVs`, `CraftLands`; `Flying.Craft`; `CallKind.Strike`; `CallInfo.Ready`, `CallNow.Load` and `Craft`; `StepStrikes` |
| down | `StepDown` (runs when frozen too); `WreckKind` Sparrow, Billygoat, LifterMach1 |
| Rocket bug | body kind 22 `bug_snuffer`, `Role.Snuffer`, `DartSlot`, munitions 29 and 30; `SnufferTick`, `KilledSnuffer`, `SnufferDoing`, `StepDarts`, `DartBlast`, `DartVs`, `DartLands` |
| cover, lift | `CallKind` Cover and Lift, with the squad in the call's Group; `StepCovers`, `StepTrips`; `Squad.InCraft`, `GroupInfo.Craft` |
| medics' lifter | `StepMedicLifts`; `CraftSlot.Medics`; `CraftView.Medics` and `Wounded` |
| asks | `AskSlot`, `TakeAsk`, `StepAsks`, `AskSendOrder`; `AskNow` |
| bugs and minds | `BurnWood`, `WoodBurnt`, `CopyBurntWoods`, `StepWoods`; `HumanCraftCall` (Strike, Cover and Lift come to it from `HumanCalls`) |

## Things to know before you build on it
- **An aircraft's Number starts at 1,000,000**, so `Body.Within` can hold it without ever being mistaken for a building's.
- **Nought means nothing in every slot struct.** `default` is a free slot; a place in a list that can be 0 is kept + 1 (`Medics`, `Squad1`).
- **A call with a squad in Group does not take that squad back from the AI commander:** `TakeBack(in Told)` (`War/BattleSim.War.Aide.cs`) skips `Call`. Lift and cover must call `TakeBack(o.Group)` themselves.
- **A Rocket bug never changes household** (`Movable`, `War/BattleSim.War.Regroup.cs`), as Hill and Bomber bugs don't, so its darts never have to move with it.
- **"Feeling" was there already** (`BugFeels`, 20, the Listening floor's). Only "Growing" (22) is new.
- **`GroundLevel` works and nobody calls it.** It makes the plane, slopes the sides and closes trenches. The strip track may change how the slope looks, but not the order's numbers (`docs/ONLINE.md` 11).
- A shelter behind an aircraft's wreck is as large as a truck's (`HulkName`, `War/BattleSim.War.Shelter.cs`): for down to set.

## Report lines (shared files)
- `Orders.cs`: `OrderKind` StripDraw, CraftDo, AskSend; `CraftJob`; `GroupInfo.Craft`.
- `WarView.cs`: `CallKind` Strike, Cover, Lift; `WreckKind` three aircraft; `CallInfo.Ready`, `CallNow.Load` and `Craft`; the new views; five `IWar.Copy...` calls.
- `View.cs`: `RoundKind` CraftCannon to Clinker (7).
- `Overhead.cs` and `Labels.cs`: not touched. `HoverLabel.cs`: one word.
- `tools/blender/check_assets.py`: the Rocket bug's triangle budget (12,000, as the Bomber bug's). The models' track may change it.

## Online
Protocol 8 to 9 in the game (`Wire.Protocol`) and the lobby (`server/src/common.ts`); `docs/ONLINE.md` section 16. Issue 65 had not written it yet, so it was written here. **The lobby was not deployed: that belongs to
the release.** Nobody raises the number again for v0.3.10.
- **Aircraft go in every frame, in a section of their own.** Panel lists go 3 times a second, and something flying 120 m/s would jump 40 m each time.
- The gate let no order through with a `Dir` above 3. `Call`, `CraftDo` and `AskSend` may now carry 8.
- A bug guest gets an aircraft only where it watches, and never what is aboard, the hangars or the requests.

## Left to others
- `war.json` rows (strip, hangar, the hangar's `sparrow`, `billygoat`, `lifter_mach_1`: rows of `makes`, not `recipes`; the calls) come with the tracks that make them work. A row now would show a button that does nothing.
- `hive.json`: the Rocket bug's price and how far the bug player sees aircraft (1,200 m, 40 % at night): rocket bug, bugs.
- `data/factory/bug_industry.json` lists the bugs' kinds for the factory game; the Rocket bug isn't in it.
- `look.comments`: lines.

**Saves:** the new lists are saved by themselves. Every list and enum only grew at its end, so nothing here should turn away a war saved in v0.3.9 (by reading `WarSave.Fits`; no old save was tried). A later track
may still do so: the owner allows that, and the patch notes must then say it.
**Checked:** Release build, 0 errors, 18 warnings, as on main. Every new number has its settings line inside its range: the number check names the same 266 old faults with and without this change. The save check
(`Dirtside.Tool save --faults`) finds nothing new; it names one old fault, `s_postsFull` in `Posts.cs`. **Not run:** tests and the game, as the rules say; nothing here was seen in play or online.
**Cost a tick:** none worth naming: the compiler drops the empty hooks, and the list of aircraft is looked through only for a squad or a man aboard one. Nothing is allocated.

## Every new array, and the line that clears it
`Clears` in `Battle/BattleSim.V0310.cs` is the one place. A track that keeps an array of its own clears it in its `...Clears` hook, which is called for every case below.

| What | Kept by | Cleared by |
|---|---|---|
| `_craft` (64) | aircraft slot | `FreeCraft`: when freed, and again by `TakeCraft` before use. It also lets go of whoever names it: squads' `InCraft`, men aboard, darts, bays, the strip |
| `_craft[].Medics` | aircraft slot, names a squad | `Fresh0310(q)`: the squad's place is used again |
| `_strips` (8) | strip slot | `FreeStrip`: `TakeStrip`, and `FreeBuilding0310` when its building's place is given away (`Place`) |
| `_hangars` (32), `_bays` (64) | hangar slot; bay 2k and 2k + 1 | `FreeHangar`: as the strips |
| `_darts` (12) | dart slot | `FreeDart`: `TakeDart`, or the track when it bursts |
| `_ask` (one) | alone, names a squad | `TakeAsk` writes it whole; `Fresh0310(q)` when that squad's place is used again |
| `_burntWoods` (1,024) | a ring of map squares, no slot of anything | never: burnt stays burnt; the oldest goes when it is full |
| `Squad.InCraft` | squad | `Fresh0310(q)` in `RaiseSquad` and `NewSquad`; `FreeCraft` |
| `Flying.Craft` | round in the air | `Launch` writes the whole struct |
| a track's array by body | body slot | `FreeBody0310` in `NewId` (every raise and every move), `TakeOff`, `Vacate`, `PackUp`; `MovedBody0310` in `NewSquad` and `MergeInto` carries it, then clears the old place |
| ... by household | household slot | `FreshHouse0310` in `RaiseHouse` |
| ... by building | building slot | `FreeBuilding0310` in `Place` |
