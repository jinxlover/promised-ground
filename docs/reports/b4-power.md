# b4-power (Build 4, item 8: power like Factorio)

Branch `track/b4-power`, worktree `E:/Dirtside-data/wt/b4-power`, cut from `build4` after the wave 2 join (9d75c80). The game was never run.

## Done
- **Poles** (small, medium, big; war.json rows `small_pole`, `medium_pole`, `big_pole`, Power tab). War-level, in `WarState.Power` (fixed arrays, a bucket hash of 32 m squares), not buildings. Wire reach and supply square from works.json `power` (11.25/7.5, 13.5/10.5, 45/6 m). Two standing poles link when each is in the other's reach; linked poles are one grid. Grids are formed again **only** when a pole stands up or is lost. Wires drawn to at most 5 per pole (picture only; every pole in reach still joins).
- **Placing poles:** click for one, hold left and drag for a line spaced a little under the wire reach (ends included; a spot on an existing pole reuses it). Refused in water, past the longest line, past the pole limit. A placed pole **rises by itself** in its build seconds (a pale stub), then joins. **Take down a pole** button in the Power tab: click near a pole (price back as for a building).
- **Brownout:** every half second each grid's supply (its engines) is weighed against demand; everything on it runs at that share. The share and engine-load rules are now `PowerGrid` in `Factory/Works.Power.cs`, used by the old factory posts **and** the war net (one set of rules, as the owner asked; FactoryTests still pass).
- **Steam chain:** offshore pump (**refused unless it touches a lake or river**: its middle or the ring round it is water), pipe (a line building, Engineers lay it), boiler, steam engine. Pieces join by touching or by pipe; nets formed again only when a piece stands or falls. Water and steam are sums a half second (pump 1200 water/s, boiler 60 steam/s from 1800 kW of coal heat, engine 30 steam/s -> 900 kW). Engines feed the grid of a pole whose supply square touches them, and work as hard as the grid asks; boilers burn coal by that (4000 kJ a piece). **Trucks bring coal to boilers** (a boiler is a "maker" wanting coal).
- **What the rules ask:** `PowerShare(building)` (0 unpowered, 1 for things that need no power), `PowerShareAt(x, z)`, and new `AskPowerAt(x, z, kw, ticks)` for things that are not buildings (belts, arms). Electric mines, electric furnaces and the fence's posts (one demand per post) are asked for by the power step itself at full kW.
- **Words:** amber "!" with "No power: no pole reaches it", "No power: the grid gives nothing", "Too little power: 40%" on powered buildings (only when their own words are empty or power words); boiler "Waiting for coal" / "No water: join an offshore pump by pipe"; engine "No pole reaches it: put a pole beside it" / "No steam"; pump "Join it to a boiler by pipe".
- **Picture (PowerDraw.cs, stand-ins):** poles 6 / 9 / 14 m (heights from their rows; the big one the bible's mast, thicker, two arms), insulators, wires as thin lines with a little hang; pipes as grey runs on trestles; front arrow on pump, boiler and engine, plus the pump's intake, the boiler's chimney, the engine's flywheel.
- **Power view (WarBar.cs):** while a power thing is in hand or chosen, the Power tab is open, the take-down tool is on, or Alt is held: every pole's supply square tinted by its grid (grey: rising or no grid), wire-reach ring round a pole in hand, "Grid: 640 of 900 kW" (and "everything at 50%" when short) over each steam engine.
- **Research:** pump, pipe, boiler, engine, small pole need `steam_power`; medium and big poles need `power_lines` (C0's rows).
- **Saved:** everything is plain fields in `PowerNet`; a boiler's coal heat is its `Structure.Work` (kJ).

## Files outside my list (smallest change each)
- `WarView.cs` (joint): `PowerPoleView` gains `float Built = 1` at the end; `IWar.GridOf(building)` (default -1).
- `War/Build4State.cs` (PowerNet, the power contract's state): fields added. `War/Build4Data.cs`: power records lost their price fields (prices live in war.json rows only).
- `War/BattleSim.War.cs`: pipes are not solid (men step over them). `Places/WarYard.cs`: disposes PowerDraw.
- `data/battle/war.json`: seven building rows; `settings.json`: their name rows and the power lines (price lines removed with the duplicate numbers). `docs/design/GAME_BIBLE.md`: the pipe row's price says what was built.

## Checks (`B4PowerTests`, each seen failing once)
1. Twice the demand runs at half (pump, boiler with coal, engine, pole, a two-post fence asking 1800 of 900 kW). Broken by `PowerGrid.Share` always 1: failed.
2. Cutting the middle pole (the player's order) splits one grid into two. Broken by not marking the net changed: failed.
3. A pump on dry ground is refused with "water's edge". Broken by skipping the shore test: failed.
4. 200 power steps after settling allocate 0 bytes. Broken by one array a step: failed (8000 bytes).
5. A war with a net is saved and loaded and runs on. Broken by not saving pole places: failed.
Also run: `SaveTests.EverythingIsSavedOrMarked`, `EveryNumberIsDescribed...`, `FactoryTests` (I changed Works.Power.cs). All pass. Solution builds, no warnings in any file I touched.

## For other tracks
- **yards:** electric mine / furnace buildings are counted by the power step; belt runs and arms call `AskPowerAt(x, z, kw, ticks)` and use its share. Don't ask again for the electric buildings.
- **fence:** posts are `FencePosts(s)` / `FencePost(s, k, n)` (Power.cs); a post's power is `PowerShareAt` at it. Demand is already counted.
- **belt-bugs:** `CutPolesNear(x, z, r)` breaks poles in a blast (call from BreakWorks).
- **docs:** CONTROLS lines: "Build bar, Power tab: pole click for one, drag for a line; Take down a pole; Alt shows the power view".

## Please try this in the game
1. Research steam power. In the build bar, Power tab: put an offshore pump at a lake (turn it with R so its arrow faces the water); away from water it says why not.
2. Pipe from it to a boiler, a steam engine touching the boiler, a small pole beside the engine. Does a truck bring coal to the boiler? Hold Alt: is there a tinted square and "Grid: 0 of 900 kW" over the engine?
3. Drag a line of small poles: do they rise one by one and wire up? Take one out of the middle with "Take down a pole": do the squares on each side change colour (two grids)?

## Questions for the owner
1. Poles **rise by themselves** in their build time once paid (no Engineers walk to each one). Taken because poles reach the front and Factorio places them at once. Want Engineers to build them instead?
2. Electric machines draw their full kW whenever they stand (not less when idle). Fine as a first version?
3. Bugs don't attack poles yet; blasts will break them once the belt-bugs track calls `CutPolesNear`. Should bugs go for poles too?

## Review (wave 3 reviewer)
Found by reading; fixed and built; only the power checks (and the two settings/save checks) run once.
1. **The offshore pump could almost never be put down.** Placing refuses any water within 1.5 m of a footprint ("In the water"), while the shore test wants water within 3 m: only a thin strip passed. Now `Footing.Fits` takes `wet: true` for the pump (water under it allowed and left out of the level; outside my list, smallest change), and the shore test asks that the ring round it is partly water **and** partly dry land (not out in the lake).
2. **Steam pieces could never join by touching, and pipes barely reached them.** "Too near to another building" (a circle of both sizes + 1.5 m) and the clear ground kept round standing buildings held a boiler 7.5 m from an engine, but they joined only within 1 m. The checks placed them by hand, so this never showed. Now steam pieces may stand side by side (only overlap is refused), and they join when footprints, or a pipe, come within `power.joins` m (works.json, 3; in settings). New check: a boiler put down by order beside a standing engine is allowed and joins it (seen failing once with joins 0).
3. The power view asked `BuildingKinds` (a new list) every frame; it uses the list it already holds.
Checked and fine: brownout share, grids formed only on change, no allocation per step, save of the net, pole line spacing, Power tab, take-down order, research rows, coal by truck, no old/new switches.
