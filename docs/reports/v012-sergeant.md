# v0.1.2 sergeant (wave 5)

Branch `track/v012-sergeant`, worktree `E:/Dirtside-data/wt/v012-sergeant`, cut from `v012` after the Wave 4 join (6bd5d18).
Plans: B18 sections 1 and 3 with the owner's decisions (no rations, no weapon pick-up, no weight, no per-kit buttons; Hold fire lasts, Hold is a one-off).

## Status
Done. Built in code with real models and pictures; never run as a game (testing rule). Release build: no new warnings. Crash checks pass, each seen failing once.

## Done
- **The sergeant** (`War/BattleSim.War.Sergeant.cs`), once a second for each of the player's rifle squads and Engineer teams (not the AI commander's, crews, forced, in a building, on a truck, or the squad of the man you drive):
  - settles each man's place into the best cover within 12 m, inside the area (35 m round where they were sent), 12 men a second, again when the danger swings 60 degrees; never under Hold. Idle-cover hunting is off for his squads (his settle is that step);
  - gives each man a side to watch (by the danger from each side; one on the rear once a fight starts). Hover: "Covering left", "Covering right", "Watching the rear";
  - splits fire: bugs by danger (near, closing, Psybugs first); at most 3 men a small bug; the marksman on the Psybug, the machine gun on the thickest crowd;
  - suppresses: the gun and 2 riflemen fire where a crowd went out of sight, 6 s; never under Hold fire;
  - staggers reloads: with bugs near, a low man tops up only in his turn while fewer than a third of the squad reload; an empty man always reloads. Hover "Reloading";
  - sends the hurt (below 60%) to the rear rank, once an order; rescuers show "Pulling a man back"; the runner "Fetching ammo";
  - falls back before breaking (the squad's nerve below people.shaken with bugs near), then holds there;
  - kits by themselves: grenades only into 4 or more bugs with none of ours near (the 35% dice is gone), never under Hold fire; smoke tins when falling back and when crossing open ground under fire; charges on burrows, and on the Hive's heart once a squad with charges is clearing the Hive; a med kit binds a mate at a medic's speed, and a man down binds himself when no bug is near;
  - no sergeant: the squad thinks every 3 s; after 20 s the first rifleman takes the lead (the chevron);
  - quiet for 10 s: one man at a time takes small things (cartridges that fit, grenades, smoke tins, med kits, his rockets or charges) from our dead within 25 m. Hover "Taking from the dead";
  - a man with no cartridges gets half the spare of the richest mate with his weapon, every 10 s when quiet.
- **Right click on a bug engages**: each squad in hand gets Attack with What = -10 - the bug's Id. In reach (0.8 of its opening range): they stay, turn to it and settle; else they take places that far from it. The bug comes first in the split fire; if it leaves, they follow. Vehicles still chase as before.
- **Any player order clears the plan** (Obey): places, sides, targets, the bug told onto, kit walks.
- **Kit** (`War/BattleSim.War.Inventory.cs`): items.json items (laser cartridges for each weapon, fuel tank, rocket, grenade, smoke tin, charge, med kit, entrenching tool, engineer's tools); 8 slots a man; loadouts by job (today's ammo numbers). Mags, Grenades and Mounds stay the shooting code's quick numbers: Fold adds what that code changed, Restow writes the kit back. Containers: a man, a dead man (his kit lies with him; cleared, it becomes a pile; carried off by bugs, it goes with him), the ship, a supply depot, an ammo crate (cartridges by rounds, rockets, and a stash for other things), a pile on the ground (2048 at most, the oldest goes). Give (walk there, hand over 1.5 s, the things move on one thread) and Share (one squad order, one log line). DealOut no longer fills a full pack. Saved with the war.
- **Window**: `Play/KitPanel.cs`, bottom right beside the command panel: N, or a click on one man's card (a squad: its sergeant). Left his kit, right the other side (the ground, or what a right click chose: a dead man, a pile, a depot, a crate, the ship, a mate). Click moves a stack, Shift one, Ctrl half. Driving a man: N shows his kit and the nearest thing within 3 m; N again takes what he can use. Squad totals strip under the men's cards; a click shares that item out. Direct control's hint names the kit key.
- **Models and pictures**: `tools/blender/items/build_items.py` (13 items, `assets/places/item_*.place`; the laser cartridge as GAME_BIBLE 8.20 has it), drawn where things lie (`Places/GroundItemsDraw.cs`); icons `tools/icons/v012/sergeant.py` ("item.*"); GAME_BIBLE 8.24 rows; `tools/release_needs.d/sergeant.txt`.
- Data: tactics.json `sergeant` (20 numbers) with the settings group "The sergeant"; items.json loadouts.

## Joint files changed (one line each)
- `src/Dirtside.Sim/View.cs`: Act gains `Loot` (kneeling at a body or a pile).
- `src/Dirtside.Sim/Battle/BattleData.cs`: loads tactics.json "sergeant" (the record is in Sergeant.cs).
- `data/battle/settings.json`: group "The sergeant" (track sergeant). `data/interface.json`: jobs.pullingBack "Pulling a man back".
- `src/Dirtside/Places/PlacesPart.cs`: one call, GroundItems(c). `src/Dirtside/Play/CommandsOrders.cs`: AttackBug sends the engage order.
- Owned files changed: Squads, Men, SelfCare, Hands (Obey), Orders (Give/Share, GiveMan), Detach (the kit moves with the man), Cover (IdleNow), Kit (smoke tins as items), Supply (DealOut), CommandPanel, DirectHud.

## Contract notes
- Squad.PlanTarget holds the bug's place in the body list (not its Id): only the sergeant and Look read it; -2 means "suppress".
- Give: Group = the walking man's body Id, What = item (0 with X below 0: everything small he can use), Man = the other side (`KitPlace`: body Id; -2 - building Number; a ground pile; Drop), X = count (more than 0 he gives, less he takes). Share: Group = squad, What = item.
- IWar.CopyKit, CopyKitOf, CopyGround answered.

## Checks (`tests/Dirtside.Sim.Tests/V012SergeantTests.cs`, each `python tools/run.py --max 3`)
1. Give and take keep counts between two men, a dead man, the ship and a pile; Restow after a give; kits and piles the same after save and load. Broken once: the move done twice.
2. Settle keeps places inside the area; no more than perTarget on one small bug; reloads staggered (and some happen); any order clears the plan. Broken once: everyone reloading at once.
3. A right click on a bug in reach: the squad stays put and the bug comes first; quiet men take from the dead and never his tools. Broken once each: Engage running onto the bug; Scavenge taking the entrenching tool.
4. 600 men with sergeants and kits, dead, Give and Share, frozen bugs seen: 2,000 ticks allocate under 2 KB (none of it mine: with the sergeant and the kit off, the war still makes a few hundred bytes now and then; other parts' one-off tables are made in the warm-up). Broken once: a List in Targets.
Also run once: V012ContractsTests settings lines and "no Rounds" (pass).

## Clips for the humans track
- `hand` (Act.Hand, handing a thing to a mate or taking one, standing): Mixamo 0640 "lifting" (pick up object and examine).
- `loot` (Act.Loot, kneeling at a dead man or a pile): Mixamo 0627 "pull plant" (kneeling, pulling up). 0618 "kneeling inspecting" is already the treating clip.
- Until they land: CrowdKind's fallback chains for Hand (Lift, Work, Idle) and Loot (Work, Idle), and StowedFor (rifle slung) for both, are not set (CrowdKind and CrowdPart are the humans track's files this wave); the men play Idle.

## For the join
- Make the icon sheet again (`tools/icons/make_icons.py`) for the item.* pictures.
- release_needs: `tools/release_needs.d/sergeant.txt`.

## Not done
- Nothing of the brief left out. Driving a man, the kit key takes everything he can use from what is near (the mouse aims his weapon, so no clicking in the panel there).
- Pistol cartridges are in items.json; no job carries a pistol, so none are handed out.

## Questions for the owner
1. A man down with a med kit binds himself when no bug is within 15 m (B18 "bandage himself or a mate"). Say if only mates should do it.
2. The sergeant moves a man's place up to 12 m into better cover, inside 35 m of where you sent them, so a drawn line can bend to the cover. Say if lines should stay exact.
3. Told onto a bug under Hold fire, the squad still stands off at its full opening range (and holds its fire).
4. Supply depots and the ship show cartridges as "Laser cartridges" in boxes; a man takes the ones that fit his own weapon.

## Please try (the owner)
1. Send a squad to open ground near cover and watch it settle; hover men for "Covering left", "Watching the rear".
2. Let bugs come from two sides: one man watches the rear, the fire splits, the marksman takes the Psybug.
3. Right-click a bug with a squad picked: they take places in reach and shoot it first.
4. Click one man's card (or press N with a squad picked): the kit panel opens. Right-click a dead man, a depot or a crate; click stacks to move them; Shift one, Ctrl half.
5. Click a total in the strip under the cards: the squad shares it out.
6. After a fight, wait: a man walks to our dead and kneels to take cartridges and grenades.
7. Drive a man (T), walk to a body, press N, then N again.
8. Hold (H) a squad: it doesn't settle. Hold fire: no grenades, no fire where bugs went out of sight.

## Review (wave 5 review)
- Fixed: in Men.cs (the wounded man), the line comment after the self-bandage call had swallowed the next rule, so a wounded man being carried, lying in a trench or inside a building crawled again instead of lying still. The comment is now a block comment and the rule runs again.
- Fixed: a right click on a bug that had already gone kept the squad's old bug as its target (the plain attack went on with the old bug first). It is now cleared.
- Checked and found sound: Hold (no settling, no swapping the hurt) and Hold fire (no suppressing, no grenades) respected; grenades only into a crowd of 4 or more with none of ours near; no weapon pick-up, no weight, no rations; quiet-time taking takes small things only; player text is item names and counts; real item models and icons are in.
- Built (Release, no errors). Sergeant checks run once after the fixes: 4 of 4 pass.
