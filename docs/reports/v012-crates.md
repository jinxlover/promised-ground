# v0.1.2 crates (wave 2)

Branch `track/v012-crates`, worktree `E:/Dirtside-data/wt/v012-crates`, cut from `v012` at dc3a79a (after the W1 join). Done; all committed.

## What was built (B2 with the owner's decisions)
- **Crates are fetched, never built** (`War/BattleSim.War.Crates.cs`, new). Get crate, then a click on a supply depot of ours (supply depots only; a crate lying on the ground can be fetched too).
  - A team of `supply.crateTeam` (4) men goes: never the leader, machine gunner, engineer or medic, nor the runner.
  - They walk to the four rope handles, lift together (`crateLift` s), and carry it after their squad at `cratePace` of a walk. They never fire while carrying. Rifles are slung.
  - A new crate is filled from the depot with the kinds switched on, as much as is there. The depot's promise is made at the order and freed on every path.
  - A fetch starts only when ordered. Two squads sent for one crate: one team gets it. Crates are never set on one spot.
- **Unload**, then a click: the team walks there, lowers it and goes back to its squad. On a supply depot: it is emptied into the depot first; the rest stays as a crate beside it.
- **Set down at once, everything kept:** a carrier killed, wounded, broken, knocked down, in a bug's jaws, split off (K), made a new squad (Ctrl+number), taken in direct control (T), or told an order alone; Stop to the squad; stuck `crateStuck` s with no progress.
- **Into a building or onto a transport:** the team sets it down at the door or tailgate, then follows (watched from Crates.cs; Garrison.cs untouched).
- **A crate destroyed while carried is lost**, with what was in it. It stays a building while carried, so blasts and bugs can hit it; its ruin falls where it was.
- **Where a crate may stand:** open ground its box fits (no water, too steep, trench or foxhole, another building or line, map edge). Else the nearest allowed spot within `crateSetFrom`; none: its contents go into piles. Nothing is lost by a set-down.
- **10x inside, same outside** (1.6 x 1.0 x 0.8 m): 240 cartridges, 400 shells, 120 rockets (C0's numbers). Hands at `crateCorners` [1.15, 0.85] from the real size.
- **A switch per kind** (Cartridges, Shells, Rockets) on the crate panel, and beside Get crate on the squad panel (they also switch the crate the squad carries). Off: never put in, by a fetch or a runner; what is in it stays and can be drawn.
- **Runners** top up only switched-on kinds, never a carried crate. A runner's load falls as a pile when his trip ends with it in his arms (his crate destroyed, he dies). A kind switched off on his way is set down by the crate. He sets his load down with the set-down move.
- **Window:** Get crate and Unload work (buttons and keys W, D; grey: "Too few men", "Already carrying", "Nothing carried"); the three switches light while on; the crate panel shows each kind "has / most" with its switch, no Deconstruct.
- **Picture** (`Crowd/CrateDraw.cs`, new, a part of PlacesPart): every crate is warart's open box plus three bays, each filled by its own kind, so a switched-off kind shows empty. A carried crate is drawn in its team's hands from `CopyLifts`, at `crateHigh` (0.35 m) when held, rising and falling with the lift.
- **Icons** (`tools/icons/v012/crates.py`): order.getcrate; crate.takes.ammo, .shells, .rockets. Unload uses the shared order.unload.
- **Data:** `supply.crateHigh` 0.35 added with its settings line; `crateTeam` range 1-4 (a team holds four handles).

## Crash checks (V012CrateTests, 7, about 20 s together; each broken once and seen to fail)
1. Fetch, carry, Unload, back in the squad; Unload refused when not carrying. Broken: set-down without standing the crate.
2. A carrier killed sets it down, all kept; two squads for one crate get one team; the whole squad killed mid-carry frees every promise. Broken: carry on with three.
3. 500 pick-ups and set-downs: no ruin, no place used, footing once each time. Broken: a set-down that left a ruin and placed a new crate.
4. A switched-off kind is never refilled (fetch and runner). Broken: MostOf ignoring the switches.
5. Set-down inside another building goes beside it; with no spot allowed, into piles, nothing lost. Broken: contents dropped instead of piled.
6. Save and load mid-carry, then Unload. Broken: the lifts not saved.
7. 30 squads carrying for 1,000 ticks allocate nothing (way maps and footing left out). Broken: a list made in StepLift.
- Also run once because their behaviour changed: V011CrateTests (one line rewritten: a dead runner's load is now a pile, not spent) and V012ContractsTests. All pass.
- Debug build of the solution: no new warnings.

## Changed outside my own files (one line each, for the join)
- `View.cs`: nothing.
- `WarView.cs`: LiftNow gains Crate, Cartridges, Shells, Rockets (init properties, my own record).
- `WarData.cs` SupplyData: CrateHigh.
- `Battle/BattleSim.Orders.cs`: Give calls CrateHeard (Fetch, Unload, Takes; Stop or an order to a carrier alone sets a crate down); squads' GroupInfo fills Carrying.
- `Battle/BattleSim.Bands.cs`: a band's GroupInfo fills Carrying (Unload and the switches reach every member's team).
- `Battle/BattleSim.Men.cs`: one line, a carrier's tick (Carrier) before the soldier's own.
- `War/BattleSim.War.View.cs`: ShowWar leaves out a carried crate (drawn in the team's hands).
- `Play/Commands.cs`, `CommandsOrders.cs`, `CommandsDraw.cs`: the getcrate and unload keys; the armed click goes to CrateClick; two aim hints.
- `Play/CommandPanel.cs`: the switch's word is "Cartridges"; switches lit; grey reasons; switch clicks through TakesClick.
- `Places/PlacesPart.cs`: made partial; three hook lines for CrateDraw.
- `Crowd/CrowdKind.cs`: fallbacks CrateLift to Lift, CrateLower to SetDown, CrateCarry to TeamCarry/Carry; CrateCarry gets ground speed.
- `Crowd/CrowdPart.cs`: rifle slung for the three crate acts.
- `tests/V011CrateTests.cs`: the runner line above.

## Clips for the humans track (named acts; add to each carrier body's acts: rifle and flame soldier bodies)
| Act / clip name | What | Mixamo (E:/Mixamo/incoming) |
|---|---|---|
| CrateLift `crate_lift` | crouch at a handle, lift with the others | 0638 Lifting Object; 0304 Picking Up |
| CrateCarry `crate_carry` | walk holding one handle low, the weight to one side | 0550 Walking While Carrying Someone (in place); 0605 Jogging With Box |
| CrateCarry held still `crate_carry_idle` | stand holding it | 0635 Box Idle; 0631 Carrying Someone Idle |
| CrateLower `crate_lower` | stoop, set it down, let go | 0638 reversed; 0304 reversed |
| SetDown `set_down` (runner, gun crew) | set a box or shells down | 0304 reversed (economy's 0724 Dropping, first half) |
| Lift / Carry (runner, gun crew) | already on the soldier bodies (lift, carry, carry_idle) | kept |
Until then the crate acts fall back to lift, team carry and set-down.

## Not done, and why
- **Unload's aim doesn't turn red** where a crate can't stand: the window has no question for it. The rules use the nearest allowed spot.
- **Docs** (CONTROLS, HOW TO PLAY, CONTRACTS, patch notes): textdocs W6. New names: order.getcrate, crate.takes.ammo/shells/rockets; deeds getcrate W, unload D.
- **The icon sheet** is rebuilt at the join (make_icons stops while other tracks' icons are missing). Mine draw.
- No new files the game opens, so no `tools/release_needs.d/crates.txt` (the crate pieces are in warart's list).

## Please try (the owner's)
1. Select a rifle squad, click Get crate (or W), then a supply depot. Four men go, lift together and follow the squad slowly.
2. Move the squad: the team follows. Click Unload (or D), then a spot near a trench: they set it down and rejoin.
3. Let bugs kill a carrier: the crate is set down there. Send a squad to get it with Get crate.
4. Select a crate, switch Shells off. Watch the runner bring only cartridges.
5. Send a carrying squad into a bunker: the crate is set down at the door.

## Questions for the owner
1. **Fetching a dropped crate.** You said crates come from supply depots only. A crate set down in the field (a carrier fell) can also be fetched with Get crate, so it isn't stranded. Is that right?
2. **Who carries.** Never the leader, machine gunner, engineer or medic. Should the medic carry too?
3. **"A new squad only if theirs is gone."** The carriers stay in their squad all the while; if everyone else in it dies, they are the squad. Is that what you meant?

## Review (wave 2 review, 7 December)
Read the whole track against B2, its critic, the owner's decisions and the brief. Found and fixed:
1. **Unload's aim never turned red** where a crate can't stand (B2 2.2; listed above as not done). Built: `IWar.CrateStands(squad, x, z)` (WarView.cs, default true) answered in Crates.cs (`DepotUnder` shared with Unload); the aim ring is red there (CommandsDraw.cs, CommandsCrates.cs `CrateStandsAt`). Check 5 asks it too (broken once: answering true always).
2. **A runner already on his way kept going to a crate a team had picked up**, and put his load into the carried crate (a gun crew's runner could also draw from one). Haul.cs: a picked-up crate ends the trip; a loaded runner sets his load down as a pile.
3. **The Sower took rockets from a carried crate** (RepairDepot.cs `RocketsNear` had no `Lifted`). Fixed (one line, outside my own files).
4. **The Unload key did nothing with a transport selected** (the key went to the crate path, which gave up on a transport). One key, two meanings: with a transport in hand it now does the transport's Unload, as its button.
- Ran once: V012CrateTests and V011CrateTests, 15 pass. Debug build: no new warnings.
- Left as is: the squad panel's three switches show the window's own choice for the next Get crate, not the carried crate's (the crate's own panel shows that). Switching one while carrying sets the carried crate to the panel's choice.
