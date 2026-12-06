# b4-yards (Build 4, item 8 stages 3-4: belts, arms, electric mines and furnaces, the sim)

Branch `track/b4-yards`, worktree `E:/Dirtside-data/wt/b4-yards`, cut from `build4` after the wave 3 join (66ae099). The game was never run.

## Done
- **Yards.** A yard is a square of 512 x 512 cells of 1.5 m (768 m; `works.yards.cells`, at most `yards.most` 8). The first grid piece founds one centred on it; if that would overlap a yard, the square beside that yard is used; yards never overlap. Inside: the old colony's `Factory.Map` and `Factory.Works`, used as they were (no ore map: the planet keeps the ore).
- **Belts, Factorio's own way.** Works belts unchanged at heart: runs of up to 32 tiles, two lanes, each lane keeps the gaps between items, not their places, so items moving together cost nothing each. Each run now gets its box when it is made, so the picture can skip runs out of view. 4 items a lane on a tile; speed `belt.speed` tiles a second.
- **Arms (inserters).** Works arms on their timing wheel (idle arms cost nothing): from the tile behind to the tile ahead; belts, yard boxes and any war building.
- **War buildings are stores of the yard over their own `Has[]`** (and `Going`, `Coming`): one number, two readers. Electric mine, electric furnace, yard box, hand furnace, boiler, depot, works, the ship: any of ours whose middle is in a yard. Each second its shelves are set by the trucks' rules: what arms may bring (a maker's inputs; depots, boxes, the ship anything) and take (what a mine digs, what a maker makes; stores anything). So later in the chain arms feed furnaces and boilers from belts.
- **Grid kinds face N, E, S, W:** belt, arm, yard box, electric mine, electric furnace snap to the cells and turn by the order's `Dir`. Other buildings keep their free place and angle, may not stand on belts and arms, and are taken in as stores.
- **Electric mine** (no workers): digs the field under it at its row's rate times its power share; in a yard it puts what it digs on the belt in front of it. **Electric furnace** (no workers, no coal): `electricFurnace` ore in, iron out after its seconds, at its power share. Trucks also feed and empty them (and empty yard boxes).
- **Power from the war net only** (never Works' posts): every half second each belt run asks `belt.kw` a tile over its box (belt power by run: one pole touching any of it), each arm `arm.kw`; they move at their grid's share. Electric mine and furnace are counted by the power step (power track).
- **Orders.** `Build` with the belt row: a straight piece from X, Z to ToX, ToZ (a belt there running another way is replaced); the arm row: one cell facing `Dir`. `Remove` with Group -1 and What `BattleSim.TakeUpGrid` (2): belts and arms on the cells from X, Z to ToX, ToZ, price back. Limits 20,000 belt tiles, 2,000 arms.
- **Engineers build each ghost** (belt 1.5 s a tile, arm 6 s), choosing the nearest ghost when it is nearer than an outline (one put first always wins); a ghost's code sits in the squad's Site.
- **Works.Remove** built from the private `Replace`. `[Made]` marks for `Catalog` (its JSON and kinds) and `World` (its delegates); empty constructors for loading. `BreakGridNear` for blasts.
- **Views:** `CopyYards`, `CopyYardThings`, `CopyLanes` (straight strips, speed in m/s, First/Count into riders), `CopyRiders`, and `CopyRidersIn` (a box; whole runs outside are skipped).
- **Why Factory/Blueprint.cs is not used:** it is the colony's town planner, which lays out a whole town by itself on a dense map. The owner lays out his own factory, as in Factorio; the mechanics under it (Works) are what this track reuses. Works' own machines and extractors are not used in the war: the machines stay war buildings (health, Engineers, words, ruins, trucks), and arms reach them through their stores.

## Files outside my list (smallest change each)
- `WarView.cs` (joint): `Purpose.Belt, Arm` at the end; `YardThing` gains `Built = 1, X = 0, Z = 0` at the end; `IWar.CopyRidersIn` (default 0).
- `War/Build4State.cs`: `YardBook` made `partial` (its yard fields live in Yards.cs). `War/Build4Data.cs`: `YardsData.Cell` dropped (the tile is fixed at 1.5 m).
- `War/BattleSim.War.Haul.cs`: three expressions call `Source`, `Homeward`, `GivesIronOnly` (Supply.cs), so trucks know electric mines, electric furnaces and yard boxes.
- `data/battle/war.json`: rows electric_mine, electric_furnace, yard_box, belt, arm at the end (prices, sizes, build seconds live there only). `works.json`: duplicates removed. `settings.json`: name rows, the removed lines; "How fast works run" moves the electric furnace too.

## Checks (`B4YardsTests`, each seen failing once)
1. Mine -> belt -> arm -> furnace makes iron in a minute (no trucks, no start base). Broken by not pushing ore out: failed.
2. No pole: belt still, arm still, furnace gets nothing. Broken by `AskOver` giving 1 without a pole: failed (22 ore reached it).
3. Save and load keep the belt items, things, lanes, riders; both run on. Broken by marking the lanes `[Made]`: failed.
4. 50,000 items, 1,000 yard steps, 0 bytes. Broken by one array a half second: failed (3200 bytes).
5. Engineers build six belt ghosts by themselves. Broken by ignoring their labour: failed.
Also run once: `EverythingIsSavedOrMarked`, `EveryNumberIsDescribed...`, `SettingsTests`, `FactoryTests`, `B4OreFurnaceTests`: pass. Solution builds; no new warnings.

## For other tracks
- **yards-look:** draw from the views above; belt and arm rows never become war buildings (never in `Shown`); ghosts have `Built < 1`. `works.farLod` is the far-strip distance. Build bar: a belt drag sends X, Z, ToX, ToZ; arms and grid buildings send `Dir` (R). Take-up tool: `Remove`, Group -1, What 2, X..ToX.
- **belt-bugs:** `BreakGridNear(x, z, r)` (no price back; loads go to the ship).
- **docs:** CONTROLS: "Works: drag a belt piece; R turns an arm or machine; the take-up tool removes belts and arms".

## Please try this in the game (after yards-look)
1. Research logistics, automation, electric mining and smelting. Put an electric mine on iron facing east, drag a belt east from its front, an arm at the belt's end, an electric furnace after it, and a steam engine with a pole reaching them. Do Engineers lay the belt tile by tile, and does iron come out?
2. Take the pole away: does the belt stop with its ore on it?
3. Fill a long belt, zoom out and back: smooth?

## Questions for the owner
1. Belts can't cross a yard's edge (768 m squares); trucks join yards. Fine?
2. A free building (a hand mine, a depot) standing in a yard also puts what it digs on a belt in front of it, and arms may load or empty any building there, the ship included. Taken as fine.
3. Belt power by run: a pole touching the box round a run that turns a corner powers all of it, even where the box has no belt. Taken as fine.
4. Arms draw their full kW whenever they stand, like the power track's machines.
5. Turning a belt by dragging over it charges the new tile; the old one's iron is not given back.

## Review (wave 4 reviewer)
Read the whole diff against build4. The owner's asks for this track are all there (yards 512 x 512 of 1.5 m, grid kinds N/E/S/W, war buildings as stores over their own `Has[]`, Works belts and arms on the war's power by run and by arm, Engineers build each ghost, run boxes, `Riders` culled, `Works.Remove` from `Replace`, `[Made]` marks, Blueprint.cs reason). No old/new switches, no per-tick allocation found, numbers in data/ with settings lines. Fixed:
1. **Belts and arms could be laid through things not on the yard's grid** (trench and bank lines, Hive buildings): inside a yard only the grid was asked. Now the ground's walls are asked too; a store of the yard (whose walls reach a little past its cells) still lets a belt or arm stand right beside it. New check `BeltsDoNotGoThroughBuildingsOffTheGrid`, seen failing with the old code.
2. **`CopyRidersIn` wrote into the buffer that `CopyLanes`/`CopyRiders` cache for the same tick**, so the picture could draw wrong riders. It now marks that cache stale.
3. **`CopyYards` walked every rider of every yard each time it was asked** (only to count strips). It now counts strips only.
4. **The take-up tool did nothing, silently, on a drag over 129 cells.** It now takes up the first 129 x 129.
Test helper: the chain's mine and furnace are taken into the yard as the Build order does. All 6 `B4YardsTests` pass (run once).
Left as is (noted): a yard's things list never shrinks (a ghost's code fits about a million placements in one yard); free buildings (hand furnace, boiler, depot) keep their free angle in a yard, as reported, while the plan's 3.2 listed them as snapped: question 6 below.
6. (review) Should hand furnaces, boilers and depots also snap to the grid inside a yard, as the plan's 3.2 said? Kept free for now (steam pieces join side by side).
