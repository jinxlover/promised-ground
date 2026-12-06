# b4-ore-furnace (Build 4, item 8 stage 1): iron ore, the hand furnace, workers going home

Branch `track/b4-ore-furnace`, worktree `E:/Dirtside-data/wt/b4-ore-furnace`, cut from `build4` after the wave 1 join (0ad0ae5). Plan Q steps 1-2.

## Done
- **Iron ore.** Our mines on iron fields now dig **iron ore** (`Good.IronOre`), not iron (`Patch.Dug`, Planet.cs). Copper and coal come out as before. The Hive's digs still take iron straight (bugs don't smelt).
- **Hand furnace** (`hand_furnace`, Purpose `HandFurnace`): a war building like the others (health, Engineers build it, label, hover, ruin). Crew 3. Its workers put in 5 iron ore and 1 coal and get 5 iron after 16 s (Factorio's stone furnace pace). Fewer workers: slower. **No workers: nothing** ("Waiting for workers"). Also says "Waiting for iron ore", "Waiting for coal", "The store is full: waiting for a truck". It scorches its ground like a works.
- **Trucks feed it by themselves** (PlanHauls): ore and coal from the nearest mine, depot or ship; its iron goes to the ship, or straight to an ammunition or gun works that wants iron. The homeward loop is now an **explicit goods list** (iron, copper, coal, food, iron ore), so iron ore is hauled. The ship keeps no iron ore back (nothing is built of it); a furnace only gives away the iron it made.
- **40 iron ore at the start** in the ship's store (`works.startIronOre`, times the starting-stock slider).
- **Start base** (the "works" start): a hand furnace beside the ship, crewed before the ammunition works. Start workers 4 -> **5 groups of four** so the base is still fully crewed.
- **Workers go home.** A worker with no work (his building gone, replaced, or never given any) who stands idle `works.idleLeave` (180 s) walks back to the ship and is gone there: no corpse, **no food back**, his slot is free for a new worker (`Act.Dead` + `Gone`). News: "N workers went back to the ship" when the last of a group is in. Leaving is human `Duty.Leave`, walked in `Hand()`; the vanish is in `Workers()` (once a second, one thread).
- **Addition to the owner's words (named as one):** nobody leaves, and the idle clock stands, **while an outline of a building that wants workers waits to be built**. A worker already walking home stops where he is when such an outline appears. Workers bought ahead of building are safe.
- Numbers: `war.json` `hand_furnace` row (size, price, crew, build time, room); `works.json handFurnace` keeps only the smelting numbers (ore, coal, makes, seconds); the duplicate cells/iron/copper/crew/build there were removed with their settings lines, so each number lives in one place. "How fast works run" also moves the furnace's seconds. Settings name rows for the hand furnace.

## Why Factory/Blueprint.cs is not used
Blueprint is the old colony's **town planner**: it lays out a whole town by itself on the dense colony `Map` (a belt road, columns of works, mines led in) for the `--live factory` mode. The player places nothing. SUPPLY.md and VEHICLES_SUPPLY_BUILD.md 2 ask for the opposite in the war: carriers are real trucks, counts not objects, and the factory joins the battle through **one kind of store** (here `Structure.Has[]`), with trucks as the factory's hauling. Stage 1 is exactly that: the furnace is a store the existing truck planner feeds, no grid needed. The owner wants to lay out his factory himself, like Factorio, so an automatic planner would take that away; and it needs a dense map a 32 km planet can't have. The mechanics it sits on (Works, belts, arms, machines, power) are what the yards track (wave 4) reuses; Blueprint only automates layout.

## Files
Mine: `War/BattleSim.War.Supply.cs`, `War/BattleSim.War.Haul.cs`, `War/BattleSim.War.cs`, `War/Planet.cs`, `data/battle/war.json` (hand_furnace row, start.workers), `data/battle/works.json` (handFurnace), `data/battle/settings.json` (hand furnace lines only), `tests/Dirtside.Sim.Tests/B4OreFurnaceTests.cs`. No joint file changed. New saved state: `Haulage.Idle[]`, `Haulage.WentHome` (plain fields, saved; an older save gets a fresh `Idle`).

## Checks (each seen failing once)
`B4OreFurnaceTests`: (1) a hand furnace makes iron only with crew. Broken by forcing its share to 1: failed. (2) an idle worker leaves, the news says so and his slot is given again; with a crewed outline waiting nobody leaves. Broken by ignoring the outline: failed. (3) trucks bring the start's iron ore to the furnace. Broken by the furnace asking for nothing: failed. All restored and passing; `EverythingIsSavedOrMarked` and `EveryNumberIsDescribedAndEveryDescriptionMeansANumber` pass. Solution builds; no new warnings.

## Not done / for other tracks
- The hand furnace is drawn as the plain default box (WarYard `default`). A readable stand-in (chimney, glow when busy) belongs to the picture side (yards-look). Iron and iron ore crates look alike (both match "iron" in CrowdPart's load looks).
- `WarLabels.cs:81` says a mine on iron "Digs iron"; it digs iron ore now (picture side).
- **Tutorial** (`Play/Tutorial.cs:54-58`, PlaySmoke) still teaches mine on iron, mine on coal, ammunition works: it now needs a hand furnace step (gaps or docs track).
- Iron ore is not in the resource strip (`data/interface.json` goods); it shows in the ship's store panel.

## Please try this in the game
1. New standard war. Build a mine on iron and a **Hand furnace**. Do trucks carry ore and coal to it, and iron home? Do three workers stand at the furnace?
2. Take the workers away (e.g. a war with no works) and wait 3 minutes: do idle workers walk to the ship and vanish, and does the news say "N workers went back to the ship"?
3. Place an outline of a mine or furnace, don't build it, and wait 3 minutes: workers should stay.

## Questions for the owner
1. Should workers who are **replaced** leave at once, or after the same 180 s as any idle worker? Taken: the same 180 s (your words read "replaced after idle long enough").
2. The pause while a crewed outline waits is my addition. Keep it?
3. Start workers went from 16 to 20 so the start base (now with a furnace) is fully crewed. Fine?

## Review (wave 2 reviewer)
Read the whole diff against build4: iron ore from our iron fields, the hand furnace (crew-only smelting, trucks with an explicit goods list), 40 ore at the start, idle workers going home (Duty.Leave in Hand(), vanish in Workers() with Dead + Gone, slot reused, news, no food back), the named outline addition, numbers in data with settings lines, saved state. No switches, no per-tick allocation, no joint files.
- **Fixed:** a worker walking home was "there" within the ship's longer half-side + 4 m (28 m). The hull's corners reach 27.8 m, so one coming in at a slant near a corner could meet the hull before 27 m and stand there forever, never vanishing, and holding back the "went back to the ship" news for everyone after him. Now "there" is past the corners (hull diagonal + 4 m). Built; the three checks here pass.
- Left as noted above (other tracks' files): the mine label "Digs iron", the plain box look, the tutorial step for a furnace, iron ore missing from the resource strip.
- A worker the player has walked somewhere himself (Duty.Go) never counts as idle, so never goes home. Small; left.
