# v0.1.2 economy (wave 1)

Branch `track/v012-economy`, worktree `E:/Dirtside-data/wt/v012-economy`, cut from `v012` at 2c562a6 (after C0). Done; all committed.

## What was built
- **Population is a cap** (`War/BattleSim.War.Crews.cs`). The ship's 30 bunks and every standing home's beds (Home 6, Bunkhouse 24, Block 72 after Steel), at most `population.most`.
  - Everything of ours alive counts. A vehicle with a crew counts its crew; the transport counts its driver.
  - A make, a works raising a vehicle, and a gun pit when it is paid all need room for their row's `pop`. Otherwise: "Needs homes".
  - Room is held from payment until the men stand there. Losing homes kills nobody.
  - Troops never use up labourers. The idle-worker crews are gone.
- **Labourers.** The ship makes 4 at a time (`population.labourersPerMake`).
  - They crew mines, farms, both furnaces and the works, in the order of `crews.priority`. Then they dig lines, Deconstruct and clear wrecks.
  - **They carry every good on foot.** Each man lifts, walks loaded, then sets down or feeds a works (`carry` block).
    - Mines and farms send to the nearest supply depot with room. A works that wants the good nearer gets it first.
    - Works' inputs come from stores, piles and the ship. Works' goods go to depots (ammunition to the emptiest). Rockets go to repair depots.
    - A howitzer is carried by a team of 4 (`carry.howitzerTeam`), a mortar by 1.
  - A carrier taken for a crew or a line sets his load down as a pile.
- **The ship only gives.** Every way in now goes somewhere else:
  - A cancelled make or research, or a refunded kit: the nearest supply depots with room, else lost.
  - Deconstruct salvage, a taken-down building's stock, wreck iron, guns from a taken-down pit: piles where they stood.
- **Piles.** One building kind per good (`pile_<good>`), plus a plain `pile`.
  - A drop joins a pile of the same good within 6 m. At most 60 piles.
  - Piles belong to nobody (Side.Nobody), so nothing targets them, sees by them or counts them for prices. They never block a placement. Empty, they go.
- **Truck hauling is gone.** Removed: Haul, Trucks[], StepTrucks, PlanHauls, Assign, the truck jobs, MendAt, the self-driving to a repair depot, and the automatic squad fetch (Rides.cs). Removed from data and settings: supply.truckCarries, truckLoading, least, handRounds/Shells/Rockets.
  - TruckSlots and Rides stay for every vehicle.
  - The transport goes only where the player sends it (Move/Stop/Hold).
- **3-hour run fixes:**
  - **Issue 1:** a building stalled `crews.freeAfter` (10) s frees its crew. Stalled means full, nothing to make, enough, or waiting for goods nobody is bringing.
    - Idle labourers never vanish: after `works.idleLeave` s they wait by the nearest home or depot.
    - Supply panel: "Labourers N: n at work, n carrying, n idle".
  - **Issue 2:** a mine skips its trip to a depot only when it already has a job this second. A full mine sends a small load.
  - **Issue 6:** works, furnaces, mines and farms stand down at `works.enough` with the words "Enough howitzers (29 waiting)", and their crew is freed. A new gun works starts on "Nothing to make".
  - **Issue 9:** the three wants are kept apart: "No crew (0 of 6)", "Waiting for carriers", "Waiting for diggers". The Supply panel lists them.
  - **Issue 15:** a make tile shows how many wait ("Rifle squad (3)").
  - **Issue 19:** no "/20k" on the goods bar.
- **The Clearing squad** is made from a makeup in data (`makes.clearing.makeup`, "role:kit" per man): a sergeant, 5 short guns, and 2 riflemen with grenade baskets. It needs short_guns and costs pop 8.
- **Starter kit.** A second depot is placed by the mines (`depot:mines`).
  - The kit's homes come first. Then Bunkhouses (`starterKit.more`) are added until the landing fits with `starterKit.room` (6) to spare. A 10-squad landing gets 66+ beds.
- **Window:**
  - Top bar: "Population used / cap", with an icon, orange at the cap. Its hover says Labourers, Soldiers and Room.
  - Home panel: beds and population. Ship panel: bunks and population.
  - Cards show the population a make takes. Pile labels read "Iron 10".
  - "Labourers" on the building panel.
- **Models, all real and in the game now:**
  - Home (the house recoloured: poured grey, black plate roof, amber windows in iron, orange panel), Bunkhouse and Block, each with its own ruin.
  - 12 pile models that fill as they hold more.
  - 11 carried goods (sacks, bar bundles, cartridge box, shell pair, rocket pair, a howitzer on poles, a mortar) are drawn on the labourer by good, replacing the coloured box. A howitzer is drawn in the middle of its team.
  - Cards: building.home, bunkhouse, block, pile*, make.clearing. Icon: population.
  - Homes' windows glow with the population share (an emissive value through Busy).
  - GAME_BIBLE 8.16 register rows. `tools/release_needs.d/economy.txt`.
- **Hover jobs:** labourers set BodyJob Carrying (with the good), Crew (with the building kind), Digging, Waiting, Idle and Running. Drivers set Driving.

## Crash checks (V012EconomyTests, 7, about 8 s together; each broken once and seen to fail)
1. The cap refuses a make; room comes back when men die. Broke it by leaving the cap out of WhyNot.
2. A 10-squad war starts under its cap with homes and two depots. Broke it by stopping the extra homes.
3. Ore reaches a depot on foot, and the ship never takes anything in: carrying, a make taken back, a building taken down, a wreck cleared, a pit taken down. Broke it by refunding into the ship.
4. A carrier killed leaves a pile, and another labourer comes for it. Broke it by dropping the load.
5. A works stands down at enough with its words and frees its crew. Broke it by turning enough off.
6. 200 labourers carry for 2,000 ticks: the economy's step and deeds allocate 0 bytes. This is measured inside the economy (`_economyBytes`). The way maps and the ground they tread on are not this track's and are left out. Broke it with a list in the planner.
7. Save and load mid-carry, with a pile, then 10 s more. Broke it by not saving Hands.

Release build: no new warnings (the old four stay).

## Changed outside my own files (one line each, for the join)
- `View.cs`: nothing changed.
- `BattleSim.War.View.cs`:
  - WarNow fills Population, PopulationCap, Carrying and LabourersIdle.
  - BuildingNow fills Beds and Enough.
  - Recipe and Make Crew are now the `pop`.
- `BattleSim.War.cs`: `Solid()` skips piles. Everything else is inside my regions.
- `Armed.cs` and `Plough.cs` (one line each): their crews check population room (TakePeople) instead of taking idle workers.
- `Rides.cs`: the automatic fetch loop is removed (the brief's item).
- `WarData.cs` SupplyData: the truck numbers and the hand* numbers are removed. MakeData gains Makeup.
- `Build5Data.cs` CrewsData gains FreeAfter. `V011Data.cs` StarterKitData gains Room and More.
- `Crowd/CrowdKind.cs` (bugart's file this wave, one line): fallbacks so Lift, SetDown and Feed play Work, and TeamCarry plays Carry, until their own clips come.
- `Play/HudStrip.cs`: no room on the bar. Count gains Text, Icon, Tip and Warn.
- `Play/WarLabels.cs`: the pile label.
- `Play/NewWar.cs`: the "Price of people" slider named the gone make "worker". It is now "labourers".
- Data:
  - war.json: home sizes corrected to B15 (C0 had halved them); the pile rows; crews.freeAfter; starterKit room and more; clearing makeup; supply truck keys gone.
  - settings.json: lines for the new numbers; the truck lines gone; lift and set seconds were wrongly marked "%".
- Tests changed or removed (removed features only):
  - Deleted: B5BuildersTests.AMakeNeedsIdleWorkersAndACancelGivesThemBack; B4OreFurnaceTests.AnIdleWorkerLeavesAndStaysWhileAnOutlineWaits; B5SupplyTests' two self-driving truck tests.
  - Rewritten:
    - V011SteelTests (labourers take only steel)
    - V011OwedRulesTests start check (population room)
    - B4CrashTests (no labourer vanishes)
    - B4OreFurnaceTests (No crew words, LabourersBring...)
    - V011CrateTests and B5CrashTests (truck lines gone)

## Not done, and why
- **The icon sheet (atlas) was not rebuilt.** `make_icons.py` stops while other tracks' icons are missing: spotlight, wire, traps, and orders entrench/stance/getcrate/... All of mine are drawn or rendered. The join rebuilds it.
- **Windows:** the home's glass goes from half to full brightness with the share. Fully dark windows would need PlacesPart's lamp formula (night W1's file).
- **render_cards.py:** `make_engineers()` calls `make_worker()`, which C0 renamed. That card can't be re-rendered until it is fixed. Not my file.
- **Tiles:** a tile shows "Needs homes"; the population it takes is on its card (the tile's price row is Ui.cs, ui-build W4).
- **docs/design/SUPPLY.md** is not updated (textdocs W6).

## Clips for the humans track (named; wire them in worker.body.json acts)
| Act / name | What | Mixamo (E:/Mixamo/incoming) |
|---|---|---|
| Lift `lift` | bend and lift a load with both hands | 0638 Lifting Object; 0304 Picking Up |
| SetDown `set_down` | bend and set it down | 0724 Dropping (first half); 0304 reversed |
| Feed `feed` | tip a sack into a hopper | 0430 Throw Object (its throw); 0428 Throw |
| Carry `carry_box` | walk with a box at the chest | 0605 Jogging With Box (in place); 0579 Box Walk Arc |
| Carry2 `carry_sack` | walk with a sack on the shoulder (CrowdPart picks Carry2 for sacks and the mortar) | 0550 Walking While Carrying Someone (in place) |
| `carry_idle` | stand holding the load (add to IdleTable.ExtraClips and use it for Carry at rest) | 0635 Box Idle; 0631 Carrying Someone Idle |
| TeamCarry `team_carry` | one of four under a gun's poles | 0550 Walking While Carrying Someone; 0605 |

## Please try (the owner's)
1. Start a New Game. The top bar shows Population (for example 160 / 168). Hover it.
2. Watch the kit: labourers walk ore to the depot by the mines with sacks on their shoulders, and iron to the works with bars at the chest.
3. Make labourers or squads until the tile says "Needs homes". Build a Home and watch the cap rise.
4. Put a gun works up. It says "Nothing to make". Choose howitzers, then build no pit. At 4 it says "Enough howitzers (4 waiting)" and its crew leaves.
5. Kill a carrier (or let bugs do it). A pile is left with its label. Another labourer fetches it.
6. Deconstruct a building: piles appear where it stood. The ship's stock never grows.
7. After Short guns research, make a Clearing squad.

## Questions for the owner
1. **Homes in the starter kit.** With 10 squads at the landing, the kit adds Bunkhouses until everybody fits, with 6 room to spare. Is that right, or should the landing start at its cap?
2. **Refunds.** A cancelled make goes to the nearest supply depots; what doesn't fit is lost. A taken-down building's refund lies as piles where it stood. Is that right?
3. **Lit windows.** Homes glow brighter the fuller the beds are, from half to full. Should empty homes be dark? That needs the light code.

## Review
Read the whole diff against v012 and the owner's newest words. Fixed in the review:
- **The settings contract was broken by this track** (V012ContractsTests.Every_number_has_its_settings_line failed): the 11 `pile_<good>` kinds had no `who` line in settings.json, and two settings lines were both named "Crew of a Sower". Added the `who` lines; `crews.sower` is now "Sower crew if made at the ship"; the Sower's crew line no longer says "Taken from idle labourers" (and war.json's note no longer says idle workers).
- **starterKit.room and starterKit.more were only in code.** Now in war.json (6, "bunkhouse"), as their settings line expects.
- **A howitzer was drawn four times.** Every man of the team held the gun as his load, and the window draws the gun in the middle of the team for each holder. Now only the leader holds it; his mates walk under the poles with the team carry move.
- **"Waiting for a supply depot" (B1 2.1).** A full mine, farm, furnace or works said "Waiting for carriers" even when no supply depot had room. It now says "Waiting for a supply depot" then, and the Supply panel lists it with the other wants.
- Checks run once after the fixes: V012EconomyTests (7) and the settings contract, all pass.

Left as they are (not this track's files, or noted above):
- Kit.cs gives a cancelled kit's price back to the depots nearest the ship, not the fitting hall (Kit.cs is not this track's).
- The tile's price row (Ui.cs, ui-build W4) still shows no population number; the card shows it.
- Rifle squads still send their runner to fill a nearby ammo crate on their own (v0.1.1 A2). The owner's "squads fetch crates only when ordered" is the crates track's.
- The Block costs 40 iron as well as B15's 30 steel (C0's numbers; balance is the owner's).
