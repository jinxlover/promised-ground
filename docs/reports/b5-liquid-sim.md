# b5-liquid-sim: the rules' copy of blood and bug juice (Build 5, wave 2, item 1)

Branch `track/b5-liquid-sim`, worktree `E:/Dirtside-data/wt/b5-liquid-sim`, cut from `build5` after the wave 1 join (d17f693). Done.

## What I did
- **`src/Dirtside.Sim/Earth/Liquid.cs` (new), owned and saved by the Earth (`Earth.Liquid`).** 1 m cells in 32 m tiles, only where wet, at most
  `liquid.mostTiles` (1024); tiles dry for a minute are let go and reused. Each cell: volume (m3 on its square metre), share of bug juice,
  a **kind byte** (0 blood, 1 bug juice, room for more), age. The ground under a cell is **four heights 0.5 m apart**, so a cell on a trench
  edge holds exactly what the trench holds there: liquid finds the floor first and rises by volume (U risk 1 solved, not just noted).
- Flow: from the higher top to the lower, at most a quarter of the difference to each neighbour (no ringing, volume exact), slower as it
  ages (`setsFrom`, `setsAfter`, `setFlow`); a film of `film` mm stays put. Stepped every `stepEvery` ticks on the battle's crew, two passes,
  no allocation once the tiles exist.
- Sinks: soaking (`soakDry` until `soakHolds`, then `soakWet`; pressed earth and trench floors x `pressedSoak`, chalk x `chalkSoak`),
  drying (`dry`, a film 5x faster, **in fire x `fireDries`**), leaving a dried stain (litres a m2, juice share) that fades over `stainFades` h;
  soaked soil dries back at `soilDries`. **Rivers and lakes take it** (counted) and leave a plume record for the picture: `Liquid.CopyPlumes`.
- Sources (`Battle/BattleSim.Liquid.cs`, new): a wound spills at once (`Spilled`, from HurtPerson and the three bug-hit paths in Fight.cs);
  the dead pour out over `bleedSeconds` (torn: `tornSeconds`) where they lie, **followed when thrown or carried** (`Bled`, from Kill; a ring of
  4,096 pourers, so Thrown.cs needed no change); the living who bleed are found by scanning the bodies in my own step: men down and
  unbandaged, **bandaged heavy wounded (slowly, over `medics.heavyBleed`)**, bugs and men with `Bleed`. Men.cs and Bugs.cs untouched.
- Ground changes: `Footing.Crater` throws what lay in the new hole to its rim (kept; it runs back in, so **craters fill**), `Trench`, `Mound`
  and `Settle` take the ground again. Foxholes and the Plough's spoil go through these, so a spoil bank dams by height.
- **Flooded:** `Footing.Flooded(x, z)` = a dug floor under `flooded` (0.5 m). `Footing.DugIn` is now false where flooded (no trench cover
  from hits, flame, blasts; posts, cover scores and bugs' choices treat it as open). New `Footing.Dug(x, z)`: dug, flooded or not.
- **Wading** (Move.cs): `go *= 1 - wade * min(1, depth / 1.2)`, wade = `wadeBlood`..`wadeJuice` by the cell's juice share; vehicles (drivers)
  times `vehicleWade`; bugs `bugsWade`.
- `BuildingNow.Flooded` answered (`FloodedWork`: any 2 m of a dug work flooded).
- API for the picture (liquid-look W3): `Wet` tiles, `Soils`, `Volume`, `Level`, `Depth`, `JuiceShare`, `KindAt`, `SoilAt`, `CopyPlumes`,
  `Seconds`. For later liquid-carrying bugs: **`Liquid.Take(x, z, litres)`**, unused.
- Checks `tests/Dirtside.Sim.Tests/B5LiquidTests.cs`, seconds each, **each seen failing once** (broken on purpose: flow scaling off,
  flooded at any depth, DugIn ignoring flood, no drying, kinds not saved, an allocation in the step): a crater fills from 30 dead and no cell
  goes negative (volume balance kept); a trench floods only with enough volume; Footing agrees with the liquid and a flooded trench is no
  cover while a dry one beside it is; it dries to nothing and the soil is let go; save and load keep volumes, kinds, shares and pourers;
  stepping 1,024 tiles allocates nothing (also on the crew) and tile 1,025 is refused. SaveTests pass. Solution builds, no new warnings.

## Joints and files outside the list
- New files: `Battle/BattleSim.Liquid.cs`, `Earth/Liquid.cs`, the test file.
- **`War/BattleSim.War.View.cs` (fog owns it), one token:** `Flooded: FloodedWork(s)` in `Now(...)`. The join may meet fog's `LastSeen` there.
- **For builders W2 (Cover.cs):** `IsDug` today calls `_g.DugIn`, which is now false where flooded, so `IsFlooded` = IsDug && Flooded
  can't be true until IsDug stops using DugIn. Use the per-piece mask or **`_g.Dug(x, z)`**. The join should check this line.
- View.cs not changed. The liquid ticks from `Land()` in Fight.cs (every tick, steps every `stepEvery`).

## Numbers (all in war.json `liquid`, from C0)
- `hitLitres` reads as: litres a hit that takes a man's whole health spills, times `pour`; bigger bodies in proportion to their litres / 5.
- `loss` is not used by the rules' copy (it keeps no momentum: it levels). Left for the card's pipes (liquid-look).
- `plumeSeconds`, `plumeLong` are the picture's; the rules only record where and how much ran in.

## Could not do / left for others
- Nothing of item 1's rules left out. Drinking is not in Build 5 (owner). Men leaving a flooded spot is self-care (men W2).
- Buildings and wrecks don't stop flow (check-U 11: no footprint blocking in Build 5). Roads and buildings soak nothing (added in review).

## Please try (owner)
1. A big fight on open ground: pools form, run downhill, stop and dry over the following minutes.
2. A fight in front of a trench: it fills from where the dead fall, along the floor to the low end, then up; at 0.5 m men there lose
   trench cover (they leave it only by self-care; under Hold they stay).
3. A Truck bug killed on a slope: a stream.
4. Men wading through bug juice are slower than through blood.

## Questions for the owner
- None open. Reading taken: "pour by scanning bleeding bodies" includes men who lost a limb while still standing (they have `Bleed`).

## Review (wave 2 review pass)
- Read the whole diff against U 3A-C, 4-6, check-U, the critic (C3) and the owner's answers. Volume balance, thread phases (flow then settle,
  each tile writing only its own), saving ([Made] scratch), hit paths, the dead, bleeding living, wading mix, vehicles (all Role.Driver), fire x3,
  rivers and plumes, Take, the settings lines: as asked.
- **Fixed: roads and buildings soaked like open ground** (U 3B "roads and buildings none"; the report had left it out, which is scaling back).
  Now a cell's soak is times (1 - the land's road) and 0 where a building stands (`Liquid.Built` = Footing.Stuck, set by Footing.Stand and
  StepLiquid; `[Made]`, so set again after a load). `Footing.Stand` (Footing.Ways.cs, one line) tells the liquid when a building stands or
  goes, so the ground under it soaks again. New check `RoadsAndBuildingsSoakNothing`, seen failing once; liquid checks and SaveTests pass.
- For the join: Footing.Ways.cs gained that one line. The Build 4 hole rise in HiveDig (`_g.Mound` during tunnel.warn) goes through Footing, so
  it now tells the liquid; C3 says the new moving heave (item 36, fog) is look only and must not call Footing.
