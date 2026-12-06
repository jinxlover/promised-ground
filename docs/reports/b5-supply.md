# b5-supply (wave 2): rockets, Rocketry, the repair depot, research tree Find (item 22), supply depot room (item 23)

Branch `track/b5-supply`, worktree `E:/Dirtside-data/wt/b5-supply`, cut from `build5` at d17f693 (after the wave 1 join). The worktree did not exist when this run began; it was made here.

## Done
- [x] **Rockets are their own good.** Made at the ammunition works by the "Rockets" recipe (iron 2, coal 2 makes 4, 20 s; C0's row), which can be chosen only after Rocketry. Before Rocketry nobody keeps rockets (no room anywhere). After it a supply depot's ammunition room is a third each for rounds, shells and rockets (half each before). Made rockets go to the ship, trucks carry them outward to supply depots like shells, and to each repair depot (up to `repairDepot.rocketsRoom` 64) from the nearest supply depot or the ship. Inserters can also fill and empty a repair depot's rockets in a yard.
- [x] **`TakeRockets(x, z, n)`** gives rockets only from a supply depot or repair depot of ours whose walls are within `repairDepot.reach` (25 m). Never from the ship, works or a cargo truck. `RocketsNear(x, z, reach)` finds that store for the Sower track (wave 3) to drive to.
- [x] **Resource strip** shows Rockets once Rocketry gives them room (or some are held). Rockets and the repair depot have their own stand-in colours, and the repair depot's map letter is "R".
- [x] **Research.** C0 wrote `rocketry` (after artillery) and `repair_depot` (after steam power) into war.json. Added their tech icons, drawn by `tools/icons/make_tech_icons.py` like the rest.
- [x] **The repair depot** (`StepRepairDepots`, once a second). It mends the nearest damaged vehicles parked (nearly still) within 25 m of its walls, two at once, at 40 health a second each. It pays 1 iron per 100 health from the ship and supply depots, as Engineers pay. Without iron it says "Mending waits for iron" and mends nothing. Any vehicle parked there is mended (truck, Sower, Ox, howitzer tank, Plough). No Engineers are needed, and nobody mends himself.
  - An idle cargo truck below half health (`driveBelow`) drives to the nearest repair depot by itself, parks in front of its bay and takes no hauling jobs until it is whole. Then it goes back to work.
  - Wrecks are dead bodies, so they are never mended. They are only cleared.
- [x] **Item 22, the research tree.**
  - Cards are closer: 128 x 140 on steps of 150 x 160 (was 152 tall on 196 x 172). The icon is a little smaller, the details column is 300 wide (was 340), and the margin is 12.
  - Opening the tree zooms it so the whole tree fits the window (zoom kept between 0.45 and 1), with the tree centred.
  - A **Find** box at the top of the details column matches cards by name and by what they open, ignoring case. Every word typed must match: "inserter" finds Automation, "rockets" finds Rocketry, "repair dep" finds the repair depot. Matching cards get an amber edge, the rest dim. Enter or **Next** centres the next match, and the row shows how many cards match. While you type, game keys don't fire (Ui takes them). Esc clears the search first, then closes the tree.
- [x] **Item 23.** C0 gave the supply depot its own room for factory goods (`goodsRoom` 200, apart from its ammunition), and rockets don't eat into it. Checked: a depot kept full of rounds, shells and rockets still has room for 200 iron. Inserters already fill and empty the ship, works and supply depots in a yard (b4-yards). Left at 200, because the game can't be run here to see a chain clog.
- Fixed in passing (Haul.cs): an "if nothing is left, say Empty" check had been swallowed into the end of a comment in `Assign`.

## Lines outside my files
- `Play/WarPanels.cs` line 33: Esc first clears the research search (`_tree.ClearFind()`), then closes the tree.
- `tools/icons/make_tech_icons.py` plus `assets/ui/tech/atlas.*`, `rocketry.png` and `repair_depot.png`. Without them, `B4ResearchTreeTests.EveryResearchHasItsIconAndRealNeeds` fails on the two new research rows.
- Joints: none changed. New saved state: `Haulage.MendAt` (by truck, the repair depot it waits for; saved, and SaveTests passes). `Haulage.Extra` grew from 2 to 3 per building (rockets). Old saves may break (allowed).
- Data keys: none new (C0's `repairDepot` block covers it all).

## Checks (each seen failing once, all broken at the same time, then put back and seen passing)
`tests/Dirtside.Sim.Tests/B5SupplyTests.cs` and `tests/Dirtside.Tests/B5ResearchFindTests.cs`, run with `tools/run.py --max 3`, all pass. SaveTests and B4ResearchTreeTests pass too.
- Rockets only after Rocketry (the recipe can't be chosen before, depots have no rocket room, rockets are made after). Broken by `RocketsOpen()` always true: failed.
- The Sower gets nothing from the ship and 16 from a stocked supply depot (5 from a repair depot). Broken by letting the ship give rockets: failed.
- Three parked damaged trucks: two are mended per second, all end whole, iron is paid, and with no iron it waits with the words. Broken by mending three at once: failed.
- A damaged idle truck is sent, drives there, is mended and is let go. Broken by never sending it: failed.
- A supply depot full of ammunition still has 200 room for iron. Broken by ignoring `goodsRoom`: failed.
- Find matches by what a card opens, and clearing it works. Broken by leaving the unlocks out of the search: failed.
- The tree fits the screen with its margin. Broken by dropping the margin, and again by dropping the zoom clamp: failed both times.

## Please try this in the game
1. Research Artillery, then Rocketry. Set an ammunition works to "Rockets" and give it iron and coal. Rockets should appear on the top strip, then in the ship, then in your supply depots.
2. Research Steam power, then the repair depot, and build one. Park a damaged vehicle beside it and watch its health rise while your iron drops. Let a truck fall below half health with nothing to do: it should drive there by itself, then go back to hauling once whole.
3. Open the research tree (I). The whole tree should fit the screen. Type "inserter" into Find and Automation should light up. Press Enter to jump to it, then press Esc once to clear the search and again to close the tree.

## Questions for the owner
1. After Rocketry, a supply depot's ammunition room is split in thirds (rounds, shells, rockets); before, it is half rounds and half shells. Is that right, or should rockets have their own room on top?
2. The repair depot pays its iron from the ship and supply depots, as Engineers do, so trucks bring it only rockets. Should it keep its own iron that trucks must bring?
3. The Find box sits at the top of the details column, right beside the tree, rather than over the tree itself (a panel laid over the tree would hide behind it after a click). Fine?
4. Every vehicle parked at the repair depot is mended, but only cargo trucks drive there by themselves. Should the Ox, the howitzer tank and the Sower also go there by themselves when idle and badly hurt?

## Review
Read the whole diff against build5 for crashes, logic bugs, missing or cut-down items and broken owner rules. All five jobs are there in full (rockets a good behind Rocketry, TakeRockets only at supply and repair depots, the research rows, the repair depot, item 22 Find and fit, item 23 room). Fixed in `BattleSim.War.RepairDepot.cs`:
- **Trucks could lock the base up waiting for iron.** A damaged idle truck sent to the repair depot waited there until mended, and mending waits for iron. If iron ran out, trucks waiting to be mended stopped hauling, including the iron that would pay for them. Now no truck is sent while no iron is stored, and a waiting truck is let go if the iron runs out. It is sent again once iron is back.
- **Two trucks shared one parking place.** Truck places 0 and 1 (and 6 and 7, and so on) were sent to the same spot. Now there are five places side by side in front of the bay.
- A truck the player is driving is never sent or held there. When a squad takes a waiting truck for a ride, the ride's own task is no longer overwritten with "rest".
- New check `A_damaged_truck_is_not_kept_waiting_when_there_is_no_iron`. It failed once when the iron test was taken out, and passes with the fix. All 6 B5Supply checks pass.
