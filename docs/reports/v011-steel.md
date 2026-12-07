# v0.1.1 track steel (wave 2): done

Worktree `E:/Dirtside-data/wt/v011-steel`, branch `track/v011-steel`, cut from `v011` 7fcb91e (after the wave 1 join).
Plan: A5 sections 1-2.5 and 2.8, crash checks 1-7, with the owner's answers A5.1-A5.4 (EXEC011 section 0, question 3). C0 had already done the rename, `Good.Steel`, `Purpose.AdvancedFurnace`, `Cost.Steel`, `By("plough")`, the data rows (furnace, research, prices, works.json `advancedFurnace`), the settings lines, the icons and the removed "lost" line.

## Done
- **Steel is made.** `SmeltByPower` is one general routine (machine numbers, what goes in, a fuel, what comes out). The electric furnace calls it with iron ore to iron; the advanced furnace with iron + coal to steel (works.json `advancedFurnace`: 5 iron + 1 coal = 1 steel, 16 s, 360 kW). No power, no steel; short of iron or coal it says "Waiting for iron" / "Waiting for iron and coal".
- **The advanced furnace** is on a yard's grid (`OnGrid`) and on power (`NeedsPower`, `KwOf`), so belts and inserters feed it and take its steel with no new code (`Shelves` uses `Maker`/`InEach`/`MadeBy`). It holds iron, coal and steel (`MostOf`), scorches its ground while working (`Burns`).
- **Steel moves.** In `Bulk` (depots keep it, it goes home), `Maker`, `MadeBy`, `Source`. "Gives only what it made" (`GivesOnlyMade`, was `GivesIronOnly`): trucks take the furnace's steel to the ship, never its iron or coal. Trucks bring steel to a gun works whose recipe needs it (Ox 20, howitzer tank 25); it waits with "Waiting for steel". The ship keeps no reserve of steel back from works (as with iron ore), so a gun works gets steel as soon as the ship has some.
- **The Construction Vehicle** costs steel (30, "Not enough steel"), comes after "Research: steel", builds every kind Engineers build at `plough.buildTeams`/`lineTeams`, still backs off within `keepAway`. Its build menu has the Engineers' Buildings / Power / Works tabs; hint "Pick a building. The Construction Vehicle builds it."
- **Stand-in look:** yellow band, two short dark stacks, a window that glows while it works (`BeltDraw.cs`); map colour beside the electric furnace's (`WarLook.cs`); steel blue-grey (0.36, 0.40, 0.46); the furnace sound (`PlaySound.cs`).
- **Steel on the top strip** once some is held.
- **Tests updated** for the steel price: `B3BuildersTests`, `B5PloughTests`, `B5CrashTests` (steel in the ship, steel researched), `B3CrashTests` (steel in the ship). All pass.

## Not done
- "Waiting for Engineers" on a new outline (`Build.cs:26`) left as C0 set it (a check in `WarBuildTests` expects it). See question 2.
- Docs (`HOW TO PLAY.md`, `CONTROLS.md`) and patch notes: the docs track (W4).

## Joint and outside lines (smallest changes)
- `src/Dirtside/Play/WarBar.cs` (buildbar's): `IsWorks`, `IsGrid`, `IsPowered` + `AdvancedFurnace`; `Shown()` and the tabs block `_for is "engineers" or "plough"`; the plough hint words. May touch the same lines as the buildbar track: keep both.
- `src/Dirtside/Play/HudStrip.cs` (icons'): one line, steel on the strip once held.
- No joint file (View.cs, Orders.cs, WarView.cs, PlayPart.cs) changed. No new data keys (C0 added them).

## Checks (`tests/Dirtside.Sim.Tests/V011SteelTests.cs`, 7, about 13 s) and how each was broken
1. Steel made on power, none without. Broken: power share forced to 1. Failed.
2. Trucks take only the steel. Broken: `GivesOnlyMade` without the advanced furnace. Failed.
3. CV costs steel ("Not enough steel", then made and the steel gone). Broken: `Steel` out of `Cost`'s indexer. Failed.
4. An Ox waits for steel, then starts once the ship has some. Broken: the recipe's steel left out of its cost. Failed.
5. CV may build every Engineer building and finishes a hospital sooner than one Engineers team. Broken: `By` back to its own list; and `buildTeams` 0.5. Failed both times.
6. Research order (CV after steel after electric smelting). Broken: `needs` dropped from the CV research row. Failed.
7. Every word list (`GoodNames`, `NotEnough`, `WaitingFor`, `GoodWords`) and `WreckFell` sized by `WarState.Goods`. Broken: "Waiting for steel" left out. Failed.
Each passes after the break was taken back. No new build warnings.

## Please try this in the game
1. Research electric smelting, then "Research: steel". Build an advanced furnace in a yard, on power. Feed it iron and coal by belt and inserter (or let trucks bring them). Steel should come out and show on the top bar.
2. Research "Research: Construction Vehicle" and make one at the ship (30 steel). Open its build menu: it should have the Buildings, Power and Works tabs. Place a hospital with it and watch it build.
3. Pick the Ox at a gun works with no steel: it should say "Waiting for steel", then start once steel reaches the ship.

## Questions for the owner
1. The ship normally keeps 100 of each good back from works (`supply.shipKeeps`). I let steel go to a gun works without that reserve, so tanks don't need 120+ steel at the ship first. Keep it that way?
2. A new outline says "Waiting for Engineers" even when a Construction Vehicle will build it. Change it to "Waiting for builders"?

## Review (6 Dec 2026)
Read the whole diff against v011, the plan (A5 1-2.5, 2.8, checks 1-7), the critic, EXEC011 0/1/7 and the owner's A5.1-A5.4. Found and fixed:
- `src/Dirtside.Sim/Battle/BattleSim.Steer.cs:23` (one line outside this track, named here): taking direct control of a Construction Vehicle said "Construction Vehicles dig by themselves"; it builds everything now, so "Construction Vehicles build by themselves", and "Scoop stowed: it works only when let go". No check reads these words. Sim builds clean.
Checked and fine: steel made only on power (5 iron + 1 coal), "gives only what it made", steel in Bulk/Maker/MadeBy/Source/MostOf, arms feed and empty the furnace (Shelves), Ox 20 / howitzer tank 25 / CV 30 steel paid, every per-good table sized by `WarState.Goods` (WreckFell, catalog from `Enum.GetNames<Good>()`), no per-tick allocation added, stand-in body drawn by WarYard's default box (no model), icons `good.steel`, `small.good.steel`, `card.building.advanced_furnace` on the sheet, the top strip has room for steel (10 cells).
Question for the owner (added): 3. "Research: battle tank" and "Research: howitzer tank" don't need "Research: steel", but both tanks cost steel, so a gun works can sit at "Waiting for steel" until steel is researched. Make the tank research need steel too?
